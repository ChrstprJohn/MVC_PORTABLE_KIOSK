// Requires Playwright and a running MVC instance backed by a seeded test database.
const assert = require('node:assert/strict');
const { chromium } = require(process.env.KIOSK_TEST_PLAYWRIGHT || 'playwright');

const baseURL = process.env.KIOSK_TEST_URL || 'http://127.0.0.1:53219';

async function navigate(page, selector) {
    await Promise.all([
        page.waitForEvent('domcontentloaded'),
        page.locator(selector).first().click()
    ]);
}

async function assertFitsViewport(page) {
    const overflow = await page.evaluate(() =>
        document.documentElement.scrollWidth - document.documentElement.clientWidth);
    assert.ok(overflow <= 1, `${page.url()} has ${overflow}px horizontal overflow`);
}

async function verify(viewport, browser) {
    const context = await browser.newContext({ baseURL, viewport });
    const page = await context.newPage();
    const errors = [];
    page.on('pageerror', error => errors.push(error.message));
    try {
        assert.equal((await page.goto('/')).status(), 200);
        await page.locator('.kiosk-attract-art img').evaluate(image => image.decode());
        await assertFitsViewport(page);
        await navigate(page, 'input[value="Start order"]');
        await assertFitsViewport(page);
        await navigate(page, 'button[name="orderType"][value="DINE_IN"]');
        await assertFitsViewport(page);

        await page.locator('[data-confirm-cancel]').click();
        const cancel = page.getByRole('dialog').getByRole('button', { name: 'Keep order' });
        await cancel.click();
        assert.match(page.url(), /\/Kiosk\/Menu$/);

        await navigate(page, '.home-category-card');
        await navigate(page, '.product-card-link');
        await assertFitsViewport(page);
        const sizes = page.locator('input[name="variantId"]');
        assert.ok(await sizes.first().isChecked(), 'A size must be preselected');
        if (await sizes.count() > 1) await sizes.nth(1).check();
        await page.getByRole('button', { name: 'Increase quantity' }).click();
        assert.equal(await page.locator('#txtQuantity').inputValue(), '2');
        await navigate(page, 'input[value="Add to cart"]');
        const added = page.getByRole('dialog');
        assert.match(await added.textContent(), /× 2 was added successfully/);
        await added.locator('[data-add-success-dismiss]').click();
        assert.equal(await added.isVisible(), false);

        await navigate(page, 'a[aria-label="Checkout"]');
        await assertFitsViewport(page);
        await navigate(page, 'a:text-is("Proceed to checkout")');
        await assertFitsViewport(page);
        await navigate(page, 'button[value="CASH_COUNTER"]');
        await navigate(page, 'button[value="TABLE_SERVICE"]');
        await assertFitsViewport(page);
        for (const key of ['8', 'clear', '0', '4', 'backspace', '7']) {
            await page.locator(`[data-table-key="${key}"]`).click();
        }
        assert.equal(await page.locator('#txtTableNumber').inputValue(), '07');
        await navigate(page, 'input[value="Go"]');
        await assertFitsViewport(page);
        assert.match(await page.locator('.complete-order-number').textContent(), /^#\d+$/);
        const timer = page.getByRole('timer');
        const initial = await timer.textContent();
        await page.waitForFunction(value => document.querySelector('#completeExpiryTime').textContent !== value, initial);
        await navigate(page, 'input[value="Done — Start New Order"]');
        assert.equal(new URL(page.url()).pathname, '/');
        assert.deepEqual(errors, []);
        console.log(`Kiosk browser interactions passed at ${viewport.width}×${viewport.height}.`);
    } finally {
        await context.close();
    }
}

async function main() {
    if (!['localhost', '127.0.0.1', '[::1]'].includes(new URL(baseURL).hostname)) {
        throw new Error('Run this workflow against a local test database.');
    }
    const browser = await chromium.launch({ executablePath: process.env.KIOSK_TEST_BROWSER_PATH });
    try {
        await verify({ width: 390, height: 844 }, browser);
        await verify({ width: 1366, height: 900 }, browser);
    } finally {
        await browser.close();
    }
}

main().catch(error => {
    console.error(error);
    process.exitCode = 1;
});
