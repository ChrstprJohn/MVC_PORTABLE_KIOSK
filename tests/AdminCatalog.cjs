// Run against a disposable MVC test database with Playwright installed.
const assert = require('node:assert/strict');
const { randomBytes } = require('node:crypto');
const { chromium } = require(process.env.KIOSK_TEST_PLAYWRIGHT || 'playwright');

const baseURL = process.env.KIOSK_TEST_URL || 'http://127.0.0.1:53219';
const adminEmail = process.env.KIOSK_TEST_EMAIL;
const adminPassword = process.env.KIOSK_TEST_PASSWORD;
const suffix = randomBytes(5).toString('hex');
const categoryName = 'Browser category ' + suffix;
const sizeName = 'Browser size ' + suffix;
const productName = 'Browser product ' + suffix;
const staffEmail = suffix + '@example.test';
const staffPassword = randomBytes(16).toString('hex');
const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGNg+M8AAAICAQB7CYF4AAAAAElFTkSuQmCC', 'base64');

async function navigate(page, path, status = 200) {
    const response = await page.goto(path);
    assert.equal(response?.status(), status, path);
}

async function submit(page, selector) {
    await Promise.all([
        page.waitForEvent('domcontentloaded'),
        page.locator(selector).click()
    ]);
}

async function login(page, mode, email, password) {
    await navigate(page, '/Account/Login?mode=' + mode);
    await page.locator('#Email').fill(email);
    await page.locator('#Password').fill(password);
    await submit(page, 'button[type="submit"]');
}

async function flash(page, type, message) {
    const alert = page.locator('#adminFlash');
    assert.equal(await alert.getAttribute('data-type'), type);
    assert.match(await alert.getAttribute('data-message'), message);
    await page.locator('#adminAlertConfirm').click();
}

async function catalog(page) {
    await navigate(page, '/Admin/CatalogConfig');
    assert.equal((await page.request.post('/Admin/AddCategory', {
        form: { 'AddCategory.Name': categoryName }
    })).status(), 400, 'category POST requires antiforgery token');

    await page.locator('[data-modal-target="#addCategoryModal"]').click();
    await page.locator('#txtCategoryName').fill(categoryName);
    await submit(page, '#btnAddCategory');
    await flash(page, 'success', /Category added\./);

    await page.locator('[data-modal-target="#addCategoryModal"]').click();
    await page.locator('#txtCategoryName').fill(categoryName);
    await submit(page, '#btnAddCategory');
    assert.equal(await page.locator('#addCategoryModal').getAttribute('aria-hidden'), 'false');
    assert.match(await page.locator('#addCategoryModal [role="alert"]').textContent(), /already exists/i);

    await navigate(page, '/Admin/CatalogConfig');
    const category = page.locator('#gridCategories tbody tr').filter({ hasText: categoryName });
    await category.getByRole('button', { name: 'Edit category' }).click();
    assert.equal(await page.locator('#txtEditCategoryName').inputValue(), categoryName);
    await page.locator('#txtEditCategoryName').fill(categoryName + ' updated');
    await page.locator('#chkEditCategoryIsAvailable').uncheck();
    await submit(page, '#btnUpdateCategory');
    await flash(page, 'success', /Category updated\./);
    assert.match(await category.textContent(), /Hidden/);

    await page.locator('[data-modal-target="#addSizeModal"]').click();
    await page.locator('#txtSizeName').fill(sizeName);
    await submit(page, '#btnAddSize');
    await flash(page, 'success', /Size added\./);
    const size = page.locator('#gridSizes tbody tr').filter({ hasText: sizeName });
    await size.getByRole('button', { name: 'Edit serving size' }).click();
    assert.equal(await page.locator('#txtEditSizeName').inputValue(), sizeName);
    await page.locator('#txtEditSizeName').fill(sizeName + ' updated');
    await submit(page, '#btnUpdateSize');
    await flash(page, 'success', /Size updated\./);
    assert.match(await size.textContent(), /updated/);
}

async function products(page) {
    await navigate(page, '/Admin/Products');
    await page.locator('[data-modal-target="#addProductModal"]').click();
    await page.locator('#ddlCategory').selectOption({ label: categoryName + ' updated' });
    await page.locator('#txtProductName').fill(productName);
    await submit(page, '#btnAddProduct');
    await flash(page, 'success', /Product added\./);

    const card = page.locator('[data-product-id]').filter({ hasText: productName });
    await page.locator('#productSearch').fill('no match ' + suffix);
    assert.equal(await page.locator('#noProductMatches').isVisible(), true);
    await page.locator('#resetProductFilters').click();
    assert.equal(await card.isVisible(), true);
    await card.getByRole('button', { name: 'Edit product' }).click();
    await page.locator('#txtEditProductDescription').fill('Browser verification');
    await page.locator('#chkEditProductIsAvailable').uncheck();
    await submit(page, '#btnUpdateProduct');
    await flash(page, 'success', /Product updated\./);
    await card.getByRole('button', { name: 'View product' }).click();
    assert.equal(await page.locator('#viewProductDescription').textContent(), 'Browser verification');
    assert.equal(await page.locator('#viewProductAvailability').textContent(), 'Unavailable');
    await page.locator('#viewProductModal button[data-modal-dismiss]').first().click();

    await card.getByRole('button', { name: 'Add Variant' }).click();
    await page.locator('#bulkVariantSize-0').selectOption({ label: sizeName + ' updated' });
    await page.locator('#bulkVariantPrice-0').fill('12.50');
    await page.locator('.bulk-variant-image').first().setInputFiles({
        name: 'variant.png', mimeType: 'image/png', buffer: Buffer.from('not an image file')
    });
    await submit(page, '#btnSaveModalVariant');
    assert.match(await page.locator('#addVariantModal [role="alert"]').textContent(), /supported image/);
    assert.match(await page.locator('#modalDisplayProductName').textContent(), /Browser product/);
    assert.equal(await page.locator('#bulkVariantPrice-0').inputValue(), '12.50');

    await page.locator('.bulk-variant-image').first().setInputFiles({
        name: 'variant.png', mimeType: 'image/png', buffer: png
    });
    await page.locator('#btnAddAnotherVariant').click();
    await page.locator('#bulkVariantSize-1').selectOption('NONE');
    await page.locator('#bulkVariantPrice-1').fill('8');
    await page.locator('.bulk-variant-image').nth(1).setInputFiles({
        name: 'standard.png', mimeType: 'image/png', buffer: png
    });
    await submit(page, '#btnSaveModalVariant');
    await flash(page, 'success', /Variants added successfully\./);
    const sizeRow = card.locator('tbody tr').filter({ hasText: sizeName });
    const imageUrl = await sizeRow.locator('img').getAttribute('src');
    const standardImageUrl = await card.locator('tbody tr').filter({ hasText: 'Regular / Standard' })
        .locator('img').getAttribute('src');
    assert.equal((await page.request.get(imageUrl)).status(), 200);
    assert.equal(await sizeRow.locator('img').evaluate(async image => {
        await image.decode();
        return image.naturalWidth;
    }), 1);
    assert.match(await sizeRow.textContent(), /12\.50/);

    await sizeRow.getByRole('button', { name: 'Edit ' + sizeName + ' updated' }).click();
    await page.locator('#uploadEditVariantImage').setInputFiles({
        name: 'replacement.png', mimeType: 'image/png', buffer: png
    });
    await page.locator('#txtEditVariantPrice').fill('19.75');
    await submit(page, '#btnUpdateVariant');
    await flash(page, 'success', /Variant updated successfully\./);
    assert.match(await sizeRow.textContent(), /19\.75/);
    const replacementUrl = await sizeRow.locator('img').getAttribute('src');
    assert.notEqual(replacementUrl, imageUrl);
    assert.equal((await page.request.get(imageUrl)).status(), 404);
    assert.equal((await page.request.get(replacementUrl)).status(), 200);

    await sizeRow.getByRole('button', { name: 'Edit ' + sizeName + ' updated' }).click();
    await page.locator('#txtEditVariantPrice').fill('20.00');
    await submit(page, '#btnUpdateVariant');
    await flash(page, 'success', /Variant updated successfully\./);
    assert.match(await sizeRow.textContent(), /20\.00/);
    assert.equal(await sizeRow.locator('img').getAttribute('src'), replacementUrl);

    await sizeRow.getByRole('button', { name: 'Delete ' + sizeName + ' updated' }).click();
    await submit(page, '#btnDeleteVariant');
    await flash(page, 'success', /Variant deleted successfully\./);
    assert.equal(await sizeRow.count(), 0);
    assert.equal((await page.request.get(replacementUrl)).status(), 404);
    await card.getByRole('button', { name: 'Add Variant' }).click();
    assert.equal(await page.locator('#bulkVariantSize-0 option[value="NONE"]').isDisabled(), true);
    await page.locator('#addVariantModal button[data-modal-dismiss]').first().click();

    await navigate(page, '/Admin/CatalogConfig');
    const category = page.locator('#gridCategories tbody tr').filter({ hasText: categoryName });
    await category.getByRole('button', { name: 'Delete category' }).click();
    await submit(page, '#btnDeleteCategory');
    await flash(page, 'error', /still contains products/);

    await navigate(page, '/Admin/Products');
    await card.getByRole('button', { name: 'Delete product' }).click();
    await submit(page, '#btnDeleteProduct');
    await flash(page, 'success', /Product deleted\./);
    assert.equal(await card.count(), 0);
    assert.equal((await page.request.get(standardImageUrl)).status(), 404);

    await navigate(page, '/Admin/CatalogConfig');
    await category.getByRole('button', { name: 'Delete category' }).click();
    await submit(page, '#btnDeleteCategory');
    await flash(page, 'success', /Category deleted\./);
    const size = page.locator('#gridSizes tbody tr').filter({ hasText: sizeName });
    await size.getByRole('button', { name: 'Delete serving size' }).click();
    await submit(page, '#btnDeleteSize');
    await flash(page, 'success', /Size deleted\./);
    assert.equal(await size.count(), 0);
}

async function staff(page, crew) {
    await navigate(page, '/Admin/StaffAccounts');
    await page.locator('[data-modal-target="#addStaffModal"]').click();
    await page.locator('#txtFirstName').fill('Browser');
    await page.locator('#txtLastName').fill('Verification');
    await page.locator('#txtEmail').fill(staffEmail);
    await page.locator('#txtPassword').fill(staffPassword);
    await page.locator('#txtConfirmPassword').fill(staffPassword + 'wrong');
    await submit(page, '#btnCreateStaff');
    assert.match(await page.locator('#addStaffModal [role="alert"]').textContent(), /Passwords do not match/);
    assert.equal(await page.locator('#txtPassword').inputValue(), '');
    await page.locator('#txtPassword').fill(staffPassword);
    await page.locator('#txtConfirmPassword').fill(staffPassword);
    await submit(page, '#btnCreateStaff');
    await flash(page, 'success', /Browser Verification added\./);

    await page.locator('#staffSearch').fill(staffEmail);
    assert.match(await page.locator('#staffResultCount').textContent(), /Showing 1 of/);
    const entry = page.locator('#gridStaff tbody tr').filter({ hasText: staffEmail });
    await submit(page, '#gridStaff tr:has-text("' + staffEmail + '") a[aria-label="View staff account"]');
    assert.match(await page.locator('#viewStaffModal').textContent(), new RegExp(staffEmail));
    await page.locator('#viewStaffModal button[data-modal-dismiss]').first().click();

    await login(crew, 'pos', staffEmail, staffPassword);
    assert.match(crew.url(), /\/Pos(?:\/Index)?$/i);
    await navigate(crew, '/Admin/StaffAccounts', 403);

    await Promise.all([
        page.waitForEvent('domcontentloaded'),
        entry.getByRole('link', { name: 'Edit staff account' }).click()
    ]);
    assert.equal(await page.locator('#txtEditStaffEmail').inputValue(), staffEmail);
    await page.locator('#chkEditStaffIsActive').uncheck();
    await submit(page, '#btnUpdateStaff');
    await flash(page, 'success', /Browser Verification updated\./);
    assert.match(await entry.textContent(), /Inactive/);

    await navigate(crew, '/Pos');
    assert.match(crew.url(), /\/Account\/Login/);
}

async function run() {
    assert.ok(adminEmail && adminPassword, 'Set KIOSK_TEST_EMAIL and KIOSK_TEST_PASSWORD.');
    const browser = await chromium.launch({
        headless: true,
        ...(process.env.KIOSK_TEST_BROWSER_PATH ? { executablePath: process.env.KIOSK_TEST_BROWSER_PATH } : {})
    });
    try {
        const admin = await browser.newPage({ baseURL });
        const crew = await browser.newPage({ baseURL });
        const browserErrors = [];
        admin.on('pageerror', error => browserErrors.push(error.message));
        await login(admin, 'admin', adminEmail, adminPassword);
        assert.match(admin.url(), /\/Admin\/CatalogConfig$/);
        await catalog(admin);
        await products(admin);
        await staff(admin, crew);
        await admin.setViewportSize({ width: 390, height: 844 });
        for (const path of ['/Admin/CatalogConfig', '/Admin/Products', '/Admin/StaffAccounts']) {
            await navigate(admin, path);
            assert.equal(await admin.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1),
                true, path + ' fits the mobile viewport');
        }
        assert.deepEqual(browserErrors, [], 'admin browser script errors');
        console.log('Admin category, size, product, variant, upload, and staff workflows passed.');
    } finally {
        await browser.close();
    }
}

run().catch(error => {
    console.error(error);
    process.exitCode = 1;
});
