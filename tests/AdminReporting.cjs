// Run after Verify-Kiosk.ps1 against a disposable MVC test database.
const assert = require('node:assert/strict');
const { chromium } = require(process.env.KIOSK_TEST_PLAYWRIGHT || 'playwright');

const baseURL = process.env.KIOSK_TEST_URL || 'http://127.0.0.1:53219';
const email = process.env.KIOSK_TEST_EMAIL;
const password = process.env.KIOSK_TEST_PASSWORD;

async function goto(page, path) {
    assert.equal((await page.goto(path)).status(), 200, path);
}

async function submit(page, button) {
    await Promise.all([page.waitForEvent('domcontentloaded'), button.click()]);
}

async function checkWorkbook(response) {
    assert.equal(response.status(), 200);
    assert.match(response.headers()['content-type'], /spreadsheetml\.sheet/);
    assert.match(response.headers()['content-disposition'], /\.xlsx/);
    const content = await response.body();
    assert.equal(content.readUInt32LE(0), 0x04034b50, 'Excel download is a ZIP workbook');
    assert.ok(content.includes(Buffer.from('xl/workbook.xml')));
}

async function analyticsDetails(page, kind, key) {
    const params = new URLSearchParams({ kind, period: 'today' });
    if (key) params.set('key', key);
    const response = await page.request.get('/Admin/AnalyticsDetails?' + params);
    assert.equal(response.status(), 200, kind);
    return response.json();
}

async function reporting(page) {
    await goto(page, '/Admin/Orders?paymentStatus=PAID&paymentMethod=CASHLESS');
    const order = page.getByRole('link', { name: /View details for order #/ }).first();
    await order.waitFor();
    await submit(page, order);
    const modal = page.getByRole('dialog', { name: 'Order details' });
    assert.equal(await modal.isVisible(), true);
    assert.match(await modal.textContent(), /Cashless/);
    assert.match(await modal.textContent(), /TOTAL AMOUNT/);
    await modal.getByRole('button', { name: 'Close', exact: true }).click();
    assert.equal(await modal.isVisible(), false);
    const filter = page.locator('#ddlKitchenStatus');
    await Promise.all([page.waitForEvent('domcontentloaded'), filter.selectOption('EXPIRED')]);
    assert.equal(await page.getByText('No orders found', { exact: true }).isVisible(), true);

    for (const period of ['today', 'week', 'month', 'year']) {
        await goto(page, '/Admin/Analytics?period=' + period);
        assert.ok((await page.locator('main nav [aria-current="page"]').textContent()).length > 0);
        assert.equal(await page.getByRole('heading', { name: 'Payment methods' }).isVisible(), true);
    }
    await goto(page, '/Admin/Analytics?period=today');
    await page.getByRole('button', { name: /Total revenue/ }).click();
    await page.locator('#analyticsDetailModal table').waitFor({ state: 'visible' });
    assert.match(await page.locator('#analyticsDetailModal table').textContent(), /Total revenue/);
    for (const kind of ['popular', 'categories', 'payments', 'trend', 'placed', 'conversion']) {
        const breakdown = await analyticsDetails(page, kind);
        const target = breakdown.RowTargets[0];
        assert.ok(target, kind);
        const records = await analyticsDetails(page, target.Kind, target.Key);
        assert.ok(records.Rows.length > 0, kind);
    }
    for (const kind of ['paid-orders', 'average', 'least', 'converted', 'expired', 'awaiting', 'cashless'])
        assert.ok(Array.isArray((await analyticsDetails(page, kind)).Rows), kind);
    assert.equal((await page.request.get('/Admin/AnalyticsDetails?kind=invalid')).status(), 400);
    await checkWorkbook(await page.request.get('/Admin/ExportAnalytics?period=today'));
    await checkWorkbook(await page.request.get('/Admin/AnalyticsDetails?kind=revenue&period=today&export=xlsx'));

    await goto(page, '/Admin/Analytics?period=today');
    await page.getByRole('button', { name: 'Export data' }).click();
    const exportModal = page.getByRole('dialog', { name: 'Export analytics' });
    const start = exportModal.getByLabel('Start date');
    assert.equal(await start.isVisible(), false);
    await exportModal.getByLabel('Choose a period').selectOption('custom');
    const today = new Intl.DateTimeFormat('en-CA', {
        timeZone: 'Asia/Manila', year: 'numeric', month: '2-digit', day: '2-digit'
    }).format(new Date());
    await start.fill(today);
    await exportModal.getByLabel('End date').fill(today);
    const [download] = await Promise.all([
        page.waitForEvent('download'),
        exportModal.getByRole('button', { name: 'Download Excel' }).click()
    ]);
    const date = today.replaceAll('-', '');
    assert.equal(download.suggestedFilename(), `analytics-${date}-to-${date}.xlsx`);
    assert.equal(await download.failure(), null);
    assert.equal((await page.request.get('/Admin/ExportAnalytics?period=custom&startDate=2026-09-03&endDate=2026-05-16')).status(), 400);
}

async function settingsAndQr(page, guest) {
    await goto(page, '/Admin/WebsiteQr');
    const url = page.locator('#txtWebsiteUrl');
    const generate = page.getByRole('button', { name: 'Save and generate QR code' });
    if (await generate.isVisible()) {
        assert.equal(await url.inputValue(), baseURL + '/');
        await submit(page, generate);
    } else {
        await url.fill(baseURL + '/');
        await submit(page, page.getByRole('button', { name: 'Save changes' }));
    }
    await page.locator('#websiteQrImage svg').waitFor({ state: 'visible' });
    assert.equal(await page.locator('#lnkWebsite').getAttribute('href'), baseURL + '/');
    await page.evaluate(() => { window.print = () => { window.printInvoked = true; }; });
    await page.getByRole('button', { name: 'Print QR code' }).click();
    assert.equal(await page.evaluate(() => window.printInvoked), true);
    await page.locator('#txtWebsiteUrl').fill(baseURL + '/Default.aspx');
    await submit(page, page.getByRole('button', { name: 'Save changes' }));
    assert.equal(await page.locator('#lnkWebsite').getAttribute('href'), baseURL + '/Default.aspx');

    await goto(page, '/Admin/Settings');
    await page.getByLabel('Accept orders').uncheck();
    const expiry = page.getByLabel('Time to pay at the counter in minutes');
    await expiry.fill('1');
    await submit(page, page.getByRole('button', { name: 'Save settings' }));
    assert.equal(await expiry.inputValue(), '1');
    assert.equal(await page.getByLabel('Accept orders').isChecked(), false);
    await goto(guest, '/');
    assert.equal(await guest.getByText('Kiosk temporarily unavailable').isVisible(), true);

    await goto(page, '/Admin/Settings');
    await page.getByLabel('Accept orders').check();
    await expiry.fill('30');
    await submit(page, page.getByRole('button', { name: 'Save settings' }));
    await goto(guest, '/');
    assert.equal(await guest.getByRole('button', { name: 'Start order' }).isVisible(), true);
}

async function verify() {
    if (!email || !password) throw new Error('Set KIOSK_TEST_EMAIL and KIOSK_TEST_PASSWORD.');
    if (!['localhost', '127.0.0.1', '[::1]'].includes(new URL(baseURL).hostname))
        throw new Error('Run these workflows against a local test database.');
    const browser = await chromium.launch({ executablePath: process.env.KIOSK_TEST_BROWSER_PATH });
    try {
        const staff = await browser.newPage({ baseURL, viewport: { width: 1366, height: 900 } });
        const guest = await browser.newPage({ baseURL, viewport: { width: 390, height: 844 } });
        staff.setDefaultTimeout(12000);
        const errors = [];
        staff.on('pageerror', error => errors.push(error.message));
        guest.on('pageerror', error => errors.push(error.message));
        assert.equal((await guest.request.get('/Admin/AnalyticsDetails?kind=revenue')).status(), 401);
        await goto(guest, '/Default.aspx');
        assert.equal(new URL(guest.url()).pathname, '/');
        await goto(staff, '/Account/Login?mode=admin');
        await staff.getByLabel('Email address').fill(email);
        await staff.getByLabel('Password', { exact: true }).fill(password);
        await submit(staff, staff.getByRole('button', { name: 'Sign in', exact: true }));
        await reporting(staff);
        console.log('Admin order filters, order detail, analytics periods, drill-down, and Excel downloads passed.');
        await settingsAndQr(staff, guest);
        console.log('Saved QR link, QR rendering and print action, kiosk availability, and expiration settings passed.');
        assert.deepEqual(errors, []);
    } finally {
        await browser.close();
    }
}

verify().catch(error => {
    console.error(error);
    process.exitCode = 1;
});
