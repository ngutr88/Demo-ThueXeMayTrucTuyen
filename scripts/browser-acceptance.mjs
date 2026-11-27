// Real Chromium acceptance checks. Run through browser-acceptance.ps1 to isolate SQL data.
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { pathToFileURL } from 'node:url';
import { execFileSync } from 'node:child_process';
import { mkdir, writeFile } from 'node:fs/promises';
import { writeFileSync, readFileSync, existsSync, unlinkSync } from 'node:fs';
import path from 'node:path';

const require = createRequire(import.meta.url);
const modulePath = process.env.PLAYWRIGHT_MODULE || require.resolve('playwright');
const { chromium } = await import(pathToFileURL(modulePath).href);
const base = process.env.BROWSER_TEST_URL || 'http://127.0.0.1:5197';
const database = process.env.BROWSER_TEST_DATABASE;
assert.match(database || '', /^MotoRent_Browser_[a-f0-9]{32}$/);
const sqlServer = process.env.BROWSER_TEST_SQLSERVER || '.\\SQLEXPRESS01';
const output = path.resolve('TestResults/browser-acceptance');
await mkdir(output, { recursive: true });
const results = [];
const consoleErrors = [];
const contexts = [];
const browser = await chromium.launch({ headless: true });
const vnNow = new Date(Date.now() + 7 * 3600000);
const vnDay = Date.UTC(vnNow.getUTCFullYear(), vnNow.getUTCMonth(), vnNow.getUTCDate());
const date = (days, hours = 9, minutes = 0) => new Date(vnDay + days * 86400000 + hours * 3600000 + minutes * 60000).toISOString().slice(0, 16);
const quote = value => "N'" + String(value).replaceAll("'", "''") + "'";
function sql(statement) {
  const input = path.join(output, `${database}-query.sql`);
  const result = path.join(output, `${database}-query.txt`);
  writeFileSync(input, '\uFEFFSET NOCOUNT ON; ' + statement, 'utf16le');
  try {
    execFileSync('sqlcmd', ['-S', sqlServer, '-E', '-C', '-b', '-d', database, '-h', '-1', '-W', '-w', '65535', '-u', '-i', input, '-o', result], { windowsHide: true });
    return readFileSync(result, 'utf16le').replace(/^\uFEFF/, '').trim();
  } catch (error) {
    throw new Error(`SQL fixture/assertion failed: ${existsSync(result) ? readFileSync(result, 'utf16le') : error.message}`);
  } finally { unlinkSync(input); if (existsSync(result)) unlinkSync(result); }
}
const scalar = statement => Number(sql(statement));
const rows = statement => JSON.parse(sql(`${statement} FOR JSON PATH`) || '[]');
async function newPage(options = {}) {
  const context = await browser.newContext({ viewport: { width: 1440, height: 1000 }, ...options });
  contexts.push(context);
  await context.route('**/*', route => route.request().url().startsWith(base) ? route.continue() : route.abort());
  const page = await context.newPage();
  page.setDefaultTimeout(10000);
  page.on('dialog', dialog => dialog.accept());
  page.on('pageerror', error => consoleErrors.push(error.message));
  return page;
}
async function go(page, url) {
  const response = await page.goto(base + url, { waitUntil: 'networkidle' });
  assert.ok(response.status() < 500, `${url}: HTTP ${response.status()}`);
  return response;
}
async function submit(page, form, button = 'button[type=submit]') {
  await Promise.all([page.waitForNavigation({ waitUntil: 'networkidle' }), form.locator(button).first().click()]);
}
async function login(page, email, password = 'Khach@123') {
  await go(page, '/Account/Login');
  const form = page.locator('form[action="/Account/Login"]');
  await form.locator('[name=Email]').fill(email);
  await form.locator('[name=Password]').fill(password);
  await submit(page, form);
  assert.ok(!new URL(page.url()).pathname.includes('/Account/Login'), `Login failed for ${email}`);
}
async function screenshot(page, name) { await page.screenshot({ path: path.join(output, `${name}.png`), fullPage: true }); }
async function check(code, name, fn, page) {
  const started = Date.now();
  try {
    const detail = await fn();
    results.push({ code, name, status: 'passed', detail: detail || 'Browser actions and assertions passed.', durationMs: Date.now() - started });
    console.log(`PASS ${code}: ${name}`);
  } catch (error) {
    if (page) await screenshot(page, `${code}-failure`).catch(() => {});
    results.push({ code, name, status: 'failed', detail: error.message, durationMs: Date.now() - started });
    console.log(`FAIL ${code}: ${error.message}`);
  }
}
async function token(page) { return page.locator('input[name=__RequestVerificationToken]').first().inputValue(); }
async function post(page, url, data) {
  return page.context().request.post(base + url, { form: { ...data, __RequestVerificationToken: await token(page) } });
}
let sequence = 0;
let vehicleId, userId;
function fixtureOrder({ day = 30, endDay = day + 2, startHour = 9, endHour = startHour, status = 0, customer = userId, vehicle = vehicleId } = {}) {
  const code = `MR-BROWSER-${++sequence}`;
  const rentalDays = Math.ceil(((endDay - day) * 24 + endHour - startHour) / 24);
  sql(`INSERT RentalOrders (OrderCode,UserId,VehicleId,PickupExpectedAt,ReturnExpectedAt,RentalDays,UnitPriceSnapshot,ExpectedRentalAmount,RequiredDeposit,Status,CancelSubType,HasUnreadCustomerUpdate,CreatedAt)
    SELECT ${quote(code)},${customer},Id,${quote(date(day,startHour)+':00')},${quote(date(endDay,endHour)+':00')},${rentalDays},DailyPrice,DailyPrice*${rentalDays},DepositAmount,${status},0,0,${quote(date(day-1)+':00')} FROM Vehicles WHERE Id=${vehicle}`);
  return scalar(`SELECT Id FROM RentalOrders WHERE OrderCode=${quote(code)}`);
}
async function booking(page, day, endDay = day + 2, note = '') {
  await go(page, `/Booking/Create?vehicleId=${vehicleId}`);
  await page.locator('#bookingPickupAt').fill(date(day));
  await page.locator('#bookingReturnAt').fill(date(endDay));
  await page.locator('#bookingReturnAt').blur();
  await page.waitForFunction(() => !document.querySelector('#btnSubmitBooking').disabled);
  if (note) await page.locator('[name=CustomerNote]').fill(note);
  await submit(page, page.locator('#bookingCreateForm'));
  assert.match(new URL(page.url()).pathname, /^\/MyOrders\/Details\/\d+$/);
  return Number(new URL(page.url()).pathname.split('/').at(-1));
}
async function cancel(page, id) {
  await go(page, `/MyOrders/Details/${id}`);
  await submit(page, page.locator('form[action*="/MyOrders/SelfCancel/"]'));
  assert.equal(scalar(`SELECT Status FROM RentalOrders WHERE Id=${id}`), 5);
}
const anon = await newPage();
const customer = await newPage();
const admin = await newPage();
const sampleEmail = 'browser.acceptance@example.test';
try {
  await login(customer, 'nguyenvana@gmail.com');
  await login(admin, 'admin@motorent.vn', 'Admin@123');
  userId = scalar("SELECT Id FROM Users WHERE Email=N'nguyenvana@gmail.com'");

  await check('TC-01', 'Registration creates a signed-in customer with a password hash', async () => {
    await go(anon, '/Account/Register');
    const form = anon.locator('form[action="/Account/Register"]');
    for (const [key, value] of Object.entries({ FullName: 'Khách kiểm thử trình duyệt', Email: sampleEmail, PhoneNumber: '0900999555', Password: 'Browser@123', ConfirmPassword: 'Browser@123' })) await form.locator(`[name=${key}]`).fill(value);
    await submit(anon, form);
    assert.ok(!anon.url().includes('Register'));
    const user = rows(`SELECT Role,PasswordHash FROM Users WHERE Email=${quote(sampleEmail)}`)[0];
    assert.equal(user.Role, 0);
    assert.ok(user.PasswordHash.length > 50 && user.PasswordHash !== 'Browser@123');
  }, anon);
  await check('TC-02', 'Duplicate email and phone are rejected in registration', async () => {
    const page = await newPage();
    for (const [email, phone, field] of [[sampleEmail, '0900999556', 'Email'], ['different@example.test', '0900999555', 'PhoneNumber']]) {
      await go(page, '/Account/Register');
      const form = page.locator('form[action="/Account/Register"]');
      for (const [key, value] of Object.entries({ FullName: 'Khách trùng', Email: email, PhoneNumber: phone, Password: 'Browser@123', ConfirmPassword: 'Browser@123' })) await form.locator(`[name=${key}]`).fill(value);
      await submit(page, form);
      assert.ok((await page.locator(`[data-valmsg-for=${field}]`).innerText()).length > 0);
    }
    assert.equal(scalar(`SELECT COUNT(*) FROM Users WHERE Email=${quote(sampleEmail)}`), 1);
  }, anon);
  await check('TC-03', 'Five invalid logins lock the account and a correct password remains blocked', async () => {
    const page = await newPage();
    for (let i = 0; i < 6; i++) {
      await go(page, '/Account/Login');
      const form = page.locator('form[action="/Account/Login"]');
      await form.locator('[name=Email]').fill('khach30@motorent.vn');
      await form.locator('[name=Password]').fill(i === 5 ? 'Khach@123' : 'Wrong@123');
      await submit(page, form);
      assert.ok(page.url().includes('/Account/Login'));
    }
    const row = rows("SELECT FailedLoginCount,LockoutEnd FROM Users WHERE Email=N'khach30@motorent.vn'")[0];
    assert.ok(row.LockoutEnd);
    assert.match(await page.locator('.validation-summary-errors').innerText(), /khóa|khoá|tạm/i);
  }, anon);
  await check('TC-04', 'Profile and password changes work through the account UI', async () => {
    await go(anon, '/Account/Profile');
    await anon.locator('[name=FullName]').fill('Khách Browser Đã Cập Nhật');
    await anon.locator('[name=DriverLicenseNo]').fill('200188887777');
    await submit(anon, anon.locator('form[action="/Account/Profile"]'));
    assert.equal(rows(`SELECT FullName FROM Users WHERE Email=${quote(sampleEmail)}`)[0].FullName, 'Khách Browser Đã Cập Nhật');
    const form = anon.locator('form[action="/Account/ChangePassword"]');
    for (const [key, value] of Object.entries({ CurrentPassword: 'Browser@123', NewPassword: 'BrowserNew@123', ConfirmNewPassword: 'BrowserNew@123' })) await form.locator(`[name=${key}]`).fill(value);
    await submit(anon, form);
    const page = await newPage();
    await login(page, sampleEmail, 'BrowserNew@123');
  }, anon);

  // Create a deterministic test vehicle through the admin UI, independent from seed ordering.
  await go(admin, '/Admin/Vehicles/Create');
  const vehicleForm = admin.locator('form[action="/Admin/Vehicles/Create"]');
  for (const [key, value] of Object.entries({ LicensePlate: '20B9-987.65', Brand: 'Honda', ModelName: 'Browser Acceptance 150', ManufactureYear: '2025', Color: 'Đen', DailyPrice: '150000', DepositAmount: '2000000' })) await vehicleForm.locator(`[name=${key}]`).fill(value);
  await submit(admin, vehicleForm);
  assert.equal(new URL(admin.url()).pathname, '/Admin/Vehicles');
  vehicleId = scalar("SELECT Id FROM Vehicles WHERE LicensePlate=N'20B9-987.65'");
  assert.ok(vehicleId > 0);

  await check('TC-05', 'Catalog filters and pagination preserve query parameters', async () => {
    await go(anon, '/Vehicles');
    const typeId = scalar("SELECT Id FROM VehicleTypes WHERE Name LIKE N'%tay ga%'");
    await anon.locator('[name=VehicleTypeId]').selectOption(String(typeId));
    await anon.locator('[name=MaxPrice]').fill('160000');
    await submit(anon, anon.locator('form[action="/Vehicles"]'));
    const ids = await anon.locator('.mr-vehicle-img-wrap').evaluateAll(elements => elements.map(el => Number(new URL(el.href).pathname.split('/').at(-1))));
    assert.ok(ids.length > 0);
    const bad = scalar(`SELECT COUNT(*) FROM Vehicles WHERE Id IN (${ids.join(',')}) AND (VehicleTypeId<>${typeId} OR DailyPrice>160000 OR Status<>0)`);
    assert.equal(bad, 0);
    await go(anon, '/Vehicles?MaxPrice=220000&PageSize=5');
    const next = anon.locator('a.page-link').filter({ hasText: /^2$/ });
    assert.ok(await next.count() > 0);
    assert.match(await next.getAttribute('href'), /MaxPrice=220000/i);
    await next.click();
    await anon.waitForLoadState('networkidle');
    assert.match(anon.url(), /page=2/i);
  }, anon);
  await check('TC-06', 'Date filtering hides a vehicle with a confirmed overlapping order', async () => {
    fixtureOrder({ day: 40, status: 1 });
    await go(anon, `/Vehicles?PickupAt=${date(41)}&ReturnAt=${date(42,17)}&PageSize=50`);
    assert.equal(await anon.locator(`.mr-vehicle-img-wrap[href^="/Vehicles/Details/${vehicleId}?"]`).count(), 0);
    assert.ok((await anon.locator('body').innerText()).includes('Còn trống khoảng bạn chọn'));
  }, anon);
  await check('TC-07', 'Public plates are masked, confirmed owner sees the full plate', async () => {
    const guest = await newPage();
    const vision = scalar("SELECT Id FROM Vehicles WHERE LicensePlate=N'20B1-123.45'");
    await go(guest, `/Vehicles/Details/${vision}`);
    assert.ok((await guest.locator('body').innerText()).includes('20B1-***.45'));
    assert.ok(!(await guest.locator('body').innerText()).includes('20B1-123.45'));
    const id = fixtureOrder({ day: 44, status: 1, vehicle: vision });
    await go(customer, `/MyOrders/Details/${id}`);
    assert.ok((await customer.locator('body').innerText()).includes('20B1-123.45'));
  }, customer);
  for (const [code, hours, days, amount] of [['TC-08', 48, 2, '300.000'], ['TC-09', 50, 3, '450.000']]) {
    await check(code, `Booking JS calculates ${hours} hours as ${days} days`, async () => {
      await go(customer, `/Booking/Create?vehicleId=${vehicleId}`);
      await customer.locator('#bookingPickupAt').fill(date(50,8));
      await customer.locator('#bookingReturnAt').fill(date(52,hours === 48 ? 8 : 10));
      await customer.locator('#bookingReturnAt').blur();
      await customer.waitForFunction(d => document.querySelector('#summaryRentalDays').textContent.includes(String(d)) && !document.querySelector('#btnSubmitBooking').disabled, days);
      assert.ok((await customer.locator('#summaryExpectedRental').innerText()).includes(amount));
      await screenshot(customer, code);
    }, customer);
  }
  await check('TC-10', 'Invalid hours and occupied times disable the booking button via AJAX', async () => {
    await customer.locator('#bookingPickupAt').fill(date(50,22,30));
    await customer.locator('#bookingPickupAt').blur();
    await customer.waitForFunction(() => document.querySelector('#btnSubmitBooking').disabled && /chưa hợp lệ/.test(document.querySelector('#bookingAvailabilityTitle').textContent));
    await customer.locator('#bookingPickupAt').fill(date(40));
    await customer.locator('#bookingReturnAt').fill(date(41));
    await customer.locator('#bookingReturnAt').blur();
    await customer.waitForFunction(() => document.querySelector('#btnSubmitBooking').disabled && /Trùng lịch/.test(document.querySelector('#bookingAvailabilityTitle').textContent));
  }, customer);
  await check('TC-11', 'Changing vehicle price preserves the existing order price snapshot', async () => {
    const id = await booking(customer, 54);
    await go(admin, `/Admin/Vehicles/Edit/${vehicleId}`);
    await admin.locator('[name=DailyPrice]').fill('180000');
    await submit(admin, admin.locator('form[action*="/Admin/Vehicles/Edit"]'));
    assert.equal(scalar(`SELECT UnitPriceSnapshot FROM RentalOrders WHERE Id=${id}`), 150000);
    await go(customer, `/MyOrders/Details/${id}`);
    assert.ok((await customer.locator('body').innerText()).includes('300.000'));
    await cancel(customer, id);
    await go(admin, `/Admin/Vehicles/Edit/${vehicleId}`);
    await admin.locator('[name=DailyPrice]').fill('150000');
    await submit(admin, admin.locator('form[action*="/Admin/Vehicles/Edit"]'));
  }, customer);
  await check('TC-12', 'Different customers can request the same slot; duplicate and fourth pending are blocked', async () => {
    const pageA = await newPage(); const pageB = await newPage();
    await login(pageA, sampleEmail, 'BrowserNew@123'); await login(pageB, 'tranthib@gmail.com');
    const a = await booking(pageA, 60); const b = await booking(pageB, 60);
    const sampleId = scalar(`SELECT Id FROM Users WHERE Email=${quote(sampleEmail)}`);
    await go(pageA, `/Booking/Create?vehicleId=${vehicleId}`);
    const duplicate = await post(pageA, '/Booking/Create', { VehicleId: vehicleId, PickupAt: date(60), ReturnAt: date(62) });
    const duplicateMessage = await pageA.evaluate(html => new DOMParser().parseFromString(html, 'text/html').body.textContent, await duplicate.text());
    assert.match(duplicateMessage, /đã có|trùng/);
    assert.equal(scalar(`SELECT COUNT(*) FROM RentalOrders WHERE UserId=${sampleId} AND Status=0`),1);
    await booking(pageA,64); await booking(pageA,68);
    await go(pageA, `/Booking/Create?vehicleId=${vehicleId}`);
    const fourth = await post(pageA, '/Booking/Create', {VehicleId:vehicleId,PickupAt:date(72),ReturnAt:date(74)});
    assert.equal(scalar(`SELECT COUNT(*) FROM RentalOrders WHERE UserId=${sampleId} AND Status=0`),3);
    assert.match(await fourth.text(), /3/);
    for(const row of rows(`SELECT Id FROM RentalOrders WHERE UserId=${sampleId} AND Status=0`)) await cancel(pageA,row.Id);
    await cancel(pageB,b);
  }, customer);
  await check('TC-13', 'Sequential admin confirmation rejects the overlapping second order', async () => {
    const a = fixtureOrder({day:80}); const b=fixtureOrder({day:80,customer:scalar("SELECT Id FROM Users WHERE Email=N'tranthib@gmail.com'")});
    await go(admin, `/Admin/Orders/Details/${a}`); await submit(admin, admin.locator('form[action*="/Orders/Confirm/"]'));
    await go(admin, `/Admin/Orders/Details/${b}`); await submit(admin, admin.locator('form[action*="/Orders/Confirm/"]'));
    assert.equal(scalar(`SELECT COUNT(*) FROM RentalOrders WHERE Id IN (${a},${b}) AND Status=1`),1);
    assert.equal(scalar(`SELECT CAST(HasUnreadCustomerUpdate AS int) FROM RentalOrders WHERE Id=${a}`),1);
    assert.ok((await admin.locator('body').innerText()).includes(rows(`SELECT OrderCode FROM RentalOrders WHERE Id=${a}`)[0].OrderCode));
    // Remove this fixture's remaining Pending state so later booking-limit cases are isolated.
    sql(`UPDATE RentalOrders SET Status=4 WHERE Id=${b} AND Status=0`);
  }, admin);
  await check('TC-14', 'Five concurrent authenticated HTTP confirmations allow exactly one', async () => {
    const ids=Array.from({length:5},()=>fixtureOrder({day:90}));
    await go(admin,`/Admin/Orders/Details/${ids[0]}`);
    const csrf=await token(admin);
    const responses=await Promise.all(ids.map(id=>admin.context().request.post(`${base}/Admin/Orders/Confirm/${id}`,{form:{__RequestVerificationToken:csrf},maxRedirects:0})));
    assert.ok(responses.every(r=>r.status()===302));
    assert.equal(scalar(`SELECT COUNT(*) FROM RentalOrders WHERE Id IN (${ids.join(',')}) AND Status=1`),1);
    sql(`UPDATE RentalOrders SET Status=4 WHERE Id IN (${ids.join(',')}) AND Status=0`);
    return '5 parallel authenticated HTTP POST requests; database has exactly one Confirmed row.';
  }, admin);
  await check('TC-15', 'Half-open adjacent slots both confirm through admin forms', async()=>{
    const a=fixtureOrder({day:100,startHour:10,endDay:101,endHour:10});
    const b=fixtureOrder({day:101,startHour:10,endDay:102,endHour:10});
    for(const id of [a,b]) {await go(admin,`/Admin/Orders/Details/${id}`);await submit(admin,admin.locator('form[action*="/Orders/Confirm/"]'));}
    assert.equal(scalar(`SELECT COUNT(*) FROM RentalOrders WHERE Id IN (${a},${b}) AND Status=1`),2);
  },admin);
  await check('TC-16', 'Pending cancellation is immediate, free and creates no cancel request',async()=>{
    const id=await booking(customer,110); await cancel(customer,id);
    assert.equal(scalar(`SELECT CancelSubType FROM RentalOrders WHERE Id=${id}`),1);
    assert.equal(scalar(`SELECT COUNT(*) FROM Payments WHERE RentalOrderId=${id}`),0);
    assert.equal(scalar(`SELECT COUNT(*) FROM CancelRequests WHERE RentalOrderId=${id}`),0);
  },customer);
  await check('TC-17', 'Confirmed cancellation request is approved, with warning only below 24 hours',async()=>{
    const before=scalar(`SELECT LateCancelOrNoShowCount FROM Users WHERE Id=${userId}`);
    const near = new Date(Date.now() + 9 * 3600000); // Vietnam now plus two hours.
    near.setUTCMinutes(0,0,0);
    if (near.getUTCHours() < 7) near.setUTCHours(7);
    else if (near.getUTCHours() > 21) { near.setUTCDate(near.getUTCDate()+1); near.setUTCHours(7); }
    const nearDay = Math.floor((near.getTime()-vnDay)/86400000);
    for(const [day,hour] of [[nearDay,near.getUTCHours()],[120,20]]) {
      const id=fixtureOrder({day,startHour:hour,endHour:hour,status:1});
      await go(customer,`/MyOrders/Details/${id}`);
      await customer.locator('[data-bs-target="#requestCancelModal"]').click();
      await customer.locator('#cancelReasonInput').fill('Kiểm thử yêu cầu hủy miễn phí');
      await submit(customer,customer.locator('#requestCancelModal form'));
      await go(admin,`/Admin/Orders/Details/${id}`);
      await submit(admin,admin.locator('form[action*="/Orders/ProcessCancel/"]'),'button[value=true]');
      assert.equal(scalar(`SELECT Status FROM RentalOrders WHERE Id=${id}`),5);
      assert.equal(scalar(`SELECT COUNT(*) FROM Payments WHERE RentalOrderId=${id}`),0);
    }
    assert.equal(scalar(`SELECT LateCancelOrNoShowCount FROM Users WHERE Id=${userId}`),before+1);
  },admin);
  await check('TC-18', 'Overdue pending expires and admin can cancel a no-show',async()=>{
    const pending=fixtureOrder({day:-5,endDay:-3}); const confirmed=fixtureOrder({day:-4,endDay:-2,status:1});
    await go(admin,'/Admin/Orders');
    assert.equal(scalar(`SELECT CancelSubType FROM RentalOrders WHERE Id=${pending}`),4);
    await go(admin,`/Admin/Orders/Details/${confirmed}`); await submit(admin,admin.locator('form[action*="/Orders/MarkNoShow/"]'));
    assert.equal(scalar(`SELECT CancelSubType FROM RentalOrders WHERE Id=${confirmed}`),5);
  },admin);
  await check('TC-19', 'Admin creates vehicle/type, duplicate plate is rejected, and unused type can be removed',async()=>{
    assert.equal(scalar(`SELECT COUNT(*) FROM Vehicles WHERE Id=${vehicleId}`),1);
    await go(admin,'/Admin/Vehicles/Create');
    const form=admin.locator('form[action="/Admin/Vehicles/Create"]');
    for(const [key,value] of Object.entries({LicensePlate:'20B9-987.65',Brand:'Honda',ModelName:'Duplicate',ManufactureYear:'2025',Color:'Đen',DailyPrice:'150000',DepositAmount:'2000000'}))await form.locator(`[name=${key}]`).fill(value);
    await submit(admin,form);
    assert.ok((await admin.locator('[data-valmsg-for=LicensePlate]').innerText()).length>0);
    await go(admin,'/Admin/VehicleTypes/Create');
    await admin.locator('[name=Name]').fill('Loại xe Browser'); await admin.locator('[name=DefaultDeposit]').fill('1000000');
    await submit(admin,admin.locator('form[action="/Admin/VehicleTypes/Create"]'));
    const type=scalar("SELECT Id FROM VehicleTypes WHERE Name=N'Loại xe Browser'");assert.ok(type>0);
    await go(admin,`/Admin/VehicleTypes/Edit/${type}`);await admin.locator('[name=Name]').fill('Loại xe Browser Đổi');await submit(admin,admin.locator('form[action*="/Admin/VehicleTypes/Edit"]'));
    await post(admin,`/Admin/VehicleTypes/Delete/${type}`,{});
    assert.equal(scalar(`SELECT COUNT(*) FROM VehicleTypes WHERE Id=${type}`),0);
  },admin);
  let completedCash, completedOffset;
  async function pickup(id) {
    await go(admin,`/Admin/Orders/Details/${id}`);
    const form=admin.locator('form[action*="/Orders/Pickup/"]');
    await form.locator('[name=HandoverAt]').fill(date(-2));
    await form.locator('[name=OdometerKm]').fill('1000');
    await form.locator('[name=VehicleCondition]').fill('Xe nguyên vẹn, đầy đủ phụ kiện');
    assert.equal(await form.locator('[name=DepositCollected]').evaluate(el => el.checkValidity()), true, 'A whole-VND deposit must pass native browser validation');
    assert.equal(await admin.locator('input[name=Amount]').evaluate(el => { el.value='100000'; return el.checkValidity(); }), true, 'A whole-VND manual payment must pass native browser validation');
    await submit(admin,form);
    assert.equal(scalar(`SELECT Status FROM RentalOrders WHERE Id=${id}`),2);
  }
  await check('TC-21', 'Pickup form records handover and two-million deposit',async()=>{
    completedCash=fixtureOrder({day:-2,endDay:0,status:1});await pickup(completedCash);
    assert.equal(scalar(`SELECT SUM(Amount) FROM Payments WHERE RentalOrderId=${completedCash} AND PaymentType=1`),2000000);
    assert.equal(scalar(`SELECT COUNT(*) FROM HandoverRecords WHERE RentalOrderId=${completedCash} AND HandoverType=0`),1);
  },admin);
  async function settle(id,{hour=9,damage=0,offset=false}={}) {
    await go(admin,`/Admin/Orders/Details/${id}`);
    const preview = () => admin.waitForResponse(r=>r.url().includes('/Orders/PreviewSettlement')&&r.ok());
    let refreshed=preview();
    await admin.locator('#settleReturnActualAt').fill(date(0,hour)); await admin.locator('#settleReturnActualAt').blur();
    await refreshed;
    if(damage) { refreshed=preview(); await admin.locator('#settleDamageFee').fill(String(damage)); await admin.locator('#settleDamageFee').blur(); await refreshed; }
    const offsetControl=admin.locator('#settleUseDepositOffset');
    if(await offsetControl.isChecked() !== offset) { refreshed=preview(); await offsetControl.setChecked(offset); await refreshed; }
    await admin.locator('#settlementForm [name=VehicleCondition]').fill('Đã kiểm tra và đối chiếu cùng khách');
    await admin.locator('#settleConfirmIrreversible').check();
    await screenshot(admin,offset?'TC-23-settlement':'TC-22-settlement');
    await submit(admin,admin.locator('#settlementForm'));
    assert.equal(scalar(`SELECT Status FROM RentalOrders WHERE Id=${id}`),3);
  }
  const finances=id=>rows(`SELECT SUM(CASE WHEN PaymentType=1 THEN Amount WHEN PaymentType=3 THEN -Amount WHEN PaymentMethod=2 AND PaymentType IN(0,2) THEN -Amount ELSE 0 END) DepositHeld,SUM(CASE WHEN PaymentType IN(0,2) THEN Amount WHEN PaymentType=4 THEN -Amount ELSE 0 END) NetRevenue FROM Payments WHERE RentalOrderId=${id}`)[0];
  await check('TC-22','On-time cash settlement refunds all deposit and records rental revenue',async()=>{
    assert.ok(completedCash);await settle(completedCash);assert.deepEqual(finances(completedCash),{DepositHeld:0,NetRevenue:300000});
    assert.equal(scalar(`SELECT SUM(Amount) FROM Payments WHERE RentalOrderId=${completedCash} AND PaymentType=0 AND PaymentMethod=0`),300000);
    assert.equal(scalar(`SELECT SUM(Amount) FROM Payments WHERE RentalOrderId=${completedCash} AND PaymentType=3`),2000000);
    assert.equal(scalar(`SELECT COUNT(*) FROM Payments WHERE RentalOrderId=${completedCash} AND PaymentMethod=2`),0);
  },admin);
  await check('TC-23','Late return plus damage offsets deposit and refunds 1,450,000',async()=>{
    completedOffset=fixtureOrder({day:-2,endDay:0,status:1});await pickup(completedOffset);await settle(completedOffset,{hour:13,damage:100000,offset:true});
    assert.deepEqual(finances(completedOffset),{DepositHeld:0,NetRevenue:550000});
    assert.equal(scalar(`SELECT SUM(Amount) FROM Payments WHERE RentalOrderId=${completedOffset} AND PaymentType=3`),1450000);
    assert.equal(scalar(`SELECT SUM(Amount) FROM Payments WHERE RentalOrderId=${completedOffset} AND PaymentMethod=2 AND PaymentType IN(0,2)`),550000);
  },admin);
  await check('TC-24','Day/month reports reconcile to SQL payment revenue excluding deposits',async()=>{
    const from=date(-60).slice(0,10),to=date(1).slice(0,10);
    const total=scalar(`SELECT COALESCE(SUM(CASE WHEN PaymentType IN(0,2) THEN Amount WHEN PaymentType=4 THEN -Amount ELSE 0 END),0) FROM Payments WHERE PaidAt>=${quote(from)} AND PaidAt<DATEADD(DAY,1,${quote(to)})`);
    for(const group of ['day','month']) {
      await go(admin,`/Admin/Reports?FromDate=${from}&ToDate=${to}&GroupBy=${group}`);
      const shown=await admin.locator('.mr-card').filter({hasText:'Tổng Thực thu ròng'}).locator('.fs-4').first().innerText();
      assert.equal(Number(shown.replace(/\D/g,'')),total);
    }
    await screenshot(admin,'TC-24-report');
  },admin);
  await check('TC-20','Used vehicle cannot be deleted; retired vehicle disappears without losing orders',async()=>{
    await go(admin,'/Admin/Vehicles');await post(admin,`/Admin/Vehicles/Delete/${vehicleId}`,{});
    assert.equal(scalar(`SELECT COUNT(*) FROM Vehicles WHERE Id=${vehicleId}`),1);
    const count=scalar(`SELECT COUNT(*) FROM RentalOrders WHERE VehicleId=${vehicleId}`);
    await post(admin,`/Admin/Vehicles/ChangeStatus/${vehicleId}`,{newStatus:'Retired'});
    const guest=await newPage();const response=await go(guest,`/Vehicles/Details/${vehicleId}`);assert.equal(response.status(),404);
    assert.equal(scalar(`SELECT COUNT(*) FROM RentalOrders WHERE VehicleId=${vehicleId}`),count);
    await post(admin,`/Admin/Vehicles/ChangeStatus/${vehicleId}`,{newStatus:'Available'});
  },admin);
  await check('TC-25','Anonymous and customer access to admin is blocked',async()=>{
    const guest=await newPage();await go(guest,'/Admin/Orders');assert.match(guest.url(),/Account\/Login/);
    await go(customer,'/Admin/Orders');assert.match(customer.url(),/Error\/403/);
  },customer);
  await check('TC-26','Customer cannot read or cancel another customer order',async()=>{
    const other=scalar("SELECT TOP 1 o.Id FROM RentalOrders o JOIN Users u ON u.Id=o.UserId WHERE u.Email=N'tranthib@gmail.com' AND o.Status=0 ORDER BY o.Id");assert.ok(other);
    await go(customer,`/MyOrders/Details/${other}`);assert.match(customer.url(),/Error\/403/);
    await go(customer,'/MyOrders');const response=await post(customer,`/MyOrders/SelfCancel/${other}`,{});assert.ok(response.url().includes('/Error/403'));
    assert.equal(scalar(`SELECT Status FROM RentalOrders WHERE Id=${other}`),0);
  },customer);
  await check('TC-27','Stored note/chat render script as text and missing CSRF receives400',async()=>{
    const payload='<script>window.browserXss=true</script>';
    const id=await booking(customer,130,132,payload);
    assert.ok((await customer.locator('body').innerText()).includes(payload));assert.equal(await customer.evaluate(()=>window.browserXss),undefined);
    await customer.locator('#mrChatToggleBtn').click();await customer.locator('#mrChatInput').fill(payload);
    const chatCompleted=customer.waitForResponse(r=>r.url().endsWith('/Chat/Ask'));await customer.locator('#mrChatSendBtn').click();
    await chatCompleted;assert.equal(await customer.evaluate(()=>window.browserXss),undefined);
    assert.ok((await customer.locator('#mrChatMessages').innerText()).includes(payload));
    const csrf=await customer.context().request.post(base+'/Chat/Ask',{data:{question:'Tiền cọc?'}});assert.equal(csrf.status(),400);await cancel(customer,id);
  },customer);
  await check('TC-28','External network blocked: local CSS/JS/images and fallback booking still work',async()=>{
    const page=await newPage();await login(page,sampleEmail,'BrowserNew@123');await go(page,'/');
    assert.equal(await page.evaluate(()=>typeof bootstrap.Modal),'function');
    assert.ok(await page.evaluate(()=>Array.from(document.images).every(image=>image.complete&&image.naturalWidth>0)));
    await page.locator('#mrChatToggleBtn').click();await page.locator('#mrChatInput').fill('Tiền cọc bao nhiêu?');
    const chatResponse=page.waitForResponse(r=>r.url().endsWith('/Chat/Ask'));await page.locator('#mrChatSendBtn').click();assert.equal((await (await chatResponse).json()).isFallback,true);
    await screenshot(page,'TC-28-offline');const id=await booking(page,140);await cancel(page,id);
    return 'All non-local browser requests aborted; server AI endpoint forced unreachable locally; localhost/LAN preserved.';
  },customer);
  await check('TC-29','FAQ added and edited in admin is immediately available to fallback chat',async()=>{
    await go(admin,'/Admin/PolicyFaqs/Create');const form=admin.locator('form[action="/Admin/PolicyFaqs/Create"]');
    await form.locator('[name=Question]').fill('Mã ưu đãi browserkiemdinh là gì?');await form.locator('[name=Answer]').fill('Mã browserkiemdinh áp dụng cho kiểm thử nội bộ.');await form.locator('[name=Keywords]').fill('browserkiemdinh');await form.locator('[name=IsActive][type=checkbox]').check();await submit(admin,form);
    const faq=scalar("SELECT Id FROM PolicyFaqs WHERE Keywords=N'browserkiemdinh'");assert.ok(faq);
    await go(admin,`/Admin/PolicyFaqs/Edit/${faq}`);await admin.locator('[name=Answer]').fill('browserkiemdinh đã cập nhật chính sách mới.');await submit(admin,admin.locator('form[action*="/Admin/PolicyFaqs/Edit"]'));
    await go(customer,'/');await customer.locator('#mrChatToggleBtn').click();await customer.locator('#mrChatInput').fill('browserkiemdinh');const response=customer.waitForResponse(r=>r.url().endsWith('/Chat/Ask'));await customer.locator('#mrChatSendBtn').click();const answer=await(await response).json();
    assert.ok(JSON.stringify(answer).includes('đã cập nhật chính sách mới'));assert.ok(!answer.reply.includes('**'));
  },customer);
  await check('TC-30-mobile', '390px mobile viewport keeps layout, chat and admin navigation usable',async()=>{
    const mobile=await newPage({viewport:{width:390,height:844},isMobile:true,hasTouch:true});
    for(const url of ['/','/Vehicles','/Account/Login']) {
      await go(mobile,url);assert.ok(await mobile.evaluate(()=>document.documentElement.scrollWidth<=window.innerWidth+1),`Overflow at ${url}`);
    }
    await mobile.locator('#mrChatToggleBtn').click();assert.ok(await mobile.locator('#mrChatPanel').isVisible());await screenshot(mobile,'TC-30-mobile-chat');
    await login(mobile,'admin@motorent.vn','Admin@123');
    await mobile.locator('[data-bs-toggle=offcanvas]').first().click();await mobile.locator('.offcanvas.show').waitFor({state:'visible'});await screenshot(mobile,'TC-30-mobile-admin');
    return 'Chromium device emulation390x844 only. Physical phone and IIS/LAN verification remain pending.';
  },customer);
} finally {
  results.sort((a,b)=>a.code.localeCompare(b.code));
  const summary={verifiedAt:new Date().toISOString(),browser:'Chromium headless',baseUrl:base,databaseScope:'New temporary MotoRent_Browser_GUID database',externalNetwork:'Blocked in browser; server Gemini endpoint deliberately unavailable',results,consoleErrors,passed:results.filter(r=>r.status==='passed').length,failed:results.filter(r=>r.status==='failed').length,pending:['Physical phone on IIS/LAN (TC-30)','Live Gemini evaluation is a separate suite'],screenshots:'TestResults/browser-acceptance/*.png'};
  summary.databaseName=database;
  summary.expectedCases=30;
  summary.temporaryDatabaseRemoved=false; // The PowerShell wrapper confirms cleanup afterward.
  await writeFile(path.join(output,'results.json'),JSON.stringify(summary,null,2));
  await mkdir('docs/verification',{recursive:true});
  await writeFile(`docs/verification/browser-acceptance-${new Date(vnDay).toISOString().slice(0,10)}.json`,JSON.stringify(summary,null,2));
  await browser.close();
  console.log(JSON.stringify({passed:summary.passed,failed:summary.failed,consoleErrors:consoleErrors.length}));
  if(summary.failed || results.length !== 30 || consoleErrors.length)process.exitCode=1;
}
