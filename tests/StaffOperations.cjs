// Requires Playwright and a running MVC instance backed by a disposable test database.
const assert = require('node:assert/strict');
const { chromium } = require(process.env.KIOSK_TEST_PLAYWRIGHT || 'playwright');

const baseURL = process.env.KIOSK_TEST_URL || 'http://127.0.0.1:53219';
const email = process.env.KIOSK_TEST_EMAIL;
const password = process.env.KIOSK_TEST_PASSWORD;

const navigate = (page, click) => Promise.all([
    page.waitForEvent('domcontentloaded'),
    click()
]);

async function goto(page, path) {
    const response = await page.goto(path);
    assert.equal(response?.status(), 200, path);
}

async function submit(page, selector) {
    await navigate(page, () => page.locator(selector).click());
}

async function orderFromKiosk(page) {
    await goto(page, '/');
    await submit(page, 'input[value="Start order"]');
    await submit(page, 'button[name="orderType"][value="DINE_IN"]');
    await submit(page, '.home-category-card >> nth=0');
    await submit(page, '.product-card a >> nth=0');
    await submit(page, 'input[value="Add to cart"]');
    await goto(page, '/Kiosk/Cart');
    const productName = await page.locator('.cart-fluid-product-name').first().textContent();
    await submit(page, 'a:text-is("Proceed to checkout")');
    await submit(page, 'button[value="CASH_COUNTER"]');
    await submit(page, 'button[value="COUNTER_PICKUP"]');
    const orderNumber = (await page.locator('.complete-order-number').textContent()).trim();
    assert.match(orderNumber, /^#\d+$/);
    return { orderNumber, productName: productName.trim() };
}

function columnOrder(page, heading, orderNumber) {
    return page.locator(`section[aria-labelledby="${heading}"]`)
        .getByText(orderNumber, { exact: true });
}

async function updateKitchen(page, orderNumber, status, expectedHeading) {
    const card = page.locator('details.kitchen-card').filter({
        has: page.getByText(orderNumber, { exact: true })
    });
    if (await card.getAttribute('open') === null)
        await card.locator('summary').click();
    await navigate(page, () => card.locator('select.kitchen-status').selectOption(status));
    await columnOrder(page, expectedHeading, orderNumber).waitFor({ state: 'visible' });
}

async function verify() {
    if (!email || !password) throw new Error('Set KIOSK_TEST_EMAIL and KIOSK_TEST_PASSWORD.');
    if (!['localhost', '127.0.0.1', '[::1]'].includes(new URL(baseURL).hostname))
        throw new Error('Run this workflow against a local test database.');

    const browser = await chromium.launch({ executablePath: process.env.KIOSK_TEST_BROWSER_PATH });
    try {
        const customer = await browser.newContext({ baseURL, viewport: { width: 390, height: 844 } });
        const customerPage = await customer.newPage();
        const staff = await browser.newContext({ baseURL, viewport: { width: 1366, height: 900 } });
        const staffPage = await staff.newPage();
        const pageErrors = [];
        for (const page of [customerPage, staffPage])
            page.on('pageerror', error => pageErrors.push(error.message));
        staffPage.setDefaultTimeout(12000);
        customerPage.setDefaultTimeout(12000);

        const { orderNumber, productName } = await orderFromKiosk(customerPage);
        console.log('Customer cash-counter order created', orderNumber);

        await goto(staffPage, '/Pos/Index');
        assert.equal(new URL(staffPage.url()).searchParams.get('mode'), 'pos');
        await staffPage.locator('#Email').fill(email);
        await staffPage.locator('#Password').fill(password);
        await submit(staffPage, '#loginForm button[type="submit"]');

        const csrf = await staff.request.post('/Pos/Submit', { form: { command: 'new-sale' } });
        assert.equal(csrf.status(), 400, 'Missing antiforgery token');

        await submit(staffPage, '#btnOpenKiosk');
        await staffPage.locator('#txtOrderSearch').fill(orderNumber);
        await navigate(staffPage, () => staffPage.locator('#txtOrderSearch').press('Enter'));
        assert.match(await staffPage.locator('section[aria-labelledby="saleReceiptHeading"]').innerText(),
            new RegExp(productName.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')));
        assert.equal(await staffPage.locator('#btnDineIn').count(), 0, 'Keep kiosk order type');

        const existingLine = '[data-pos-line-action="increase"]';
        await submit(staffPage, existingLine);
        assert.ok((await staffPage.getByLabel('Quantity controls').first().innerText()).includes('2'));
        await submit(staffPage, '[data-pos-line-action="decrease"]');

        await submit(staffPage, '#btnProceed');
        await submit(staffPage, '#btnChooseCash');
        const total = Number(await staffPage.locator('#posChangePreview').getAttribute('data-total'));
        assert.ok(total > 0);
        await staffPage.locator('#txtTendered').fill('');
        await submit(staffPage, '#btnCompletePayment');
        assert.match(await staffPage.locator('#lblError').innerText(), /enter the cash amount/i);
        await staffPage.locator('#txtTendered').fill((total + 20).toFixed(2));
        assert.equal(await staffPage.locator('#posChangePreview').textContent(), '₱20.00');
        await navigate(staffPage, () => staffPage.locator('#txtTendered').press('Enter'));
        const receipt = await staffPage.locator('section.receipt-paper pre').textContent();
        assert.ok(receipt.includes(`Receipt: ${orderNumber}`));
        assert.match(receipt, /Change +PHP 20\.00/);

        const pdfPath = await staffPage.locator('#btnDownloadReceipt').getAttribute('href');
        const pdf = await staff.request.get(pdfPath);
        assert.equal(pdf.headers()['content-type'], 'application/pdf');
        const pdfText = (await pdf.body()).toString('ascii');
        assert.ok(pdfText.startsWith('%PDF-1.4') && pdfText.includes(`Receipt: ${orderNumber}`));
        await submit(staffPage, '#btnCloseReceipt');
        console.log('POS kiosk-order lookup, quantity adjustment, cash payment, change, and PDF verified');

        await goto(staffPage, '/Kitchen/Board?completed=all');
        await columnOrder(staffPage, 'queuedHeading', orderNumber).waitFor({ state: 'visible' });
        await updateKitchen(staffPage, orderNumber, 'PREPARING', 'preparingHeading');
        await goto(customerPage, '/Status/Index');
        const publicNumber = orderNumber.slice(1);
        await columnOrder(customerPage, 'preparingHeading', publicNumber).waitFor({ state: 'visible' });
        await updateKitchen(staffPage, orderNumber, 'SERVING', 'servingHeading');
        await goto(customerPage, '/Status/Index');
        await columnOrder(customerPage, 'servingHeading', publicNumber).waitFor({ state: 'visible' });
        await updateKitchen(staffPage, orderNumber, 'COMPLETED', 'completedHeading');
        assert.equal(new URL(staffPage.url()).searchParams.get('completed'), 'all');
        await goto(customerPage, '/Status/Index');
        assert.equal(await customerPage.getByText(publicNumber, { exact: true }).count(), 0);
        await goto(staffPage, '/Kitchen/Board?completed=custom&from=2000-01-01&to=2000-01-02');
        assert.equal(await columnOrder(staffPage, 'completedHeading', orderNumber).count(), 0);
        await goto(staffPage, '/Kitchen/Board?completed=custom&from=2000-01-02&to=2000-01-01');
        assert.match(await staffPage.locator('#completedFilterError').innerText(), /end date must be on or after/i);
        console.log('Kitchen transition chain, public display, and completed date filters verified');

        await goto(staffPage, '/Pos/Index');
        await submit(staffPage, '#btnNewSale');
        assert.equal(await staffPage.locator('#btnProceed').isDisabled(), true);
        await submit(staffPage, '#btnDineIn');
        assert.equal(await staffPage.locator('#btnDineIn').getAttribute('aria-pressed'), 'true');
        const categories = staffPage.locator('[data-pos-category]');
        assert.ok(await categories.count() > 1, 'Catalog categories are seeded');
        await categories.nth(1).click();
        const category = await categories.nth(1).getAttribute('data-pos-category');
        assert.equal(await staffPage.locator('#hdnCategory').inputValue(), category);
        const tileSelector = `[data-pos-add-product][data-pos-category-id="${category}"] >> nth=0`;
        await submit(staffPage, tileSelector);
        await submit(staffPage, '[data-pos-line-action="remove"]');
        assert.equal(await staffPage.locator('#btnProceed').isDisabled(), true);
        await submit(staffPage, tileSelector);
        await submit(staffPage, '#btnProceed');
        await submit(staffPage, '#btnChooseCashless');
        await staffPage.getByRole('img', { name: 'Example payment QR code' }).waitFor({ state: 'visible' });
        await submit(staffPage, '#btnSimulatePayment');
        const qrReceipt = await staffPage.locator('section.receipt-paper pre').textContent();
        assert.match(qrReceipt, /Payment: Cashless \(simulated\)/);
        const qrOrderNumber = qrReceipt.match(/Receipt: (#\d+)/)?.[1];
        assert.ok(qrOrderNumber);
        await goto(staffPage, '/Kitchen/Board');
        await columnOrder(staffPage, 'queuedHeading', qrOrderNumber).waitFor({ state: 'visible' });
        console.log('New POS order, category filter, line removal, and mock QR payment verified', qrOrderNumber);

        await staffPage.locator('#kitchenProfile summary').click();
        await submit(staffPage, '#kitchenProfile button[type="submit"]');
        await staffPage.getByRole('heading', { name: 'Choose your workspace' }).waitFor();
        await goto(staffPage, '/Kitchen/Board');
        assert.equal(new URL(staffPage.url()).searchParams.get('mode'), 'kitchen');
        assert.deepEqual(pageErrors, []);
    } finally {
        await browser.close();
    }
}

verify().catch(error => {
    console.error(error);
    process.exitCode = 1;
});
