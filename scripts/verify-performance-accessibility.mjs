// Limited, reproducible checks; this is not a complete WCAG audit. Use the PS wrapper for isolated SQL.
import assert from 'node:assert/strict';
import { pathToFileURL } from 'node:url';
import { execFileSync } from 'node:child_process';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import path from 'node:path';
const { chromium } = await import(pathToFileURL(process.env.PLAYWRIGHT_MODULE).href);
const base = process.env.QUALITY_TEST_URL;
const database = process.env.QUALITY_TEST_DATABASE;
assert.match(database || '', /^MotoRent_Quality_[a-f0-9]{32}$/);
assert.match(base || '', /^http:\/\/127\.0\.0\.1:\d+$/);
const output = path.resolve('TestResults/performance-accessibility');
await mkdir(output, {recursive:true});
const sqlServer = process.env.QUALITY_TEST_SQLSERVER || '.\\SQLEXPRESS01';
function scalar(sql) { return Number(execFileSync('sqlcmd',['-S',sqlServer,'-E','-C','-b','-d',database,'-h','-1','-W','-Q','SET NOCOUNT ON; '+sql],{encoding:'utf8',windowsHide:true}).trim()); }
const seed={vehicles:scalar('SELECT COUNT(*) FROM Vehicles'), customers:scalar('SELECT COUNT(*) FROM Users WHERE Role=0'), orders:scalar('SELECT COUNT(*) FROM RentalOrders')};
assert.deepEqual(seed,{vehicles:20,customers:30,orders:60});
const vehicleId=scalar('SELECT MIN(Id) FROM Vehicles WHERE Status=0');
const orderId=scalar('SELECT MIN(Id) FROM RentalOrders WHERE Status=2');
const tests=[]; const performanceResults=[]; const pageAudits=[];
const browser=await chromium.launch({headless:true});
const toolVersions={node:process.version,playwright:JSON.parse(await readFile(path.join(path.dirname(process.env.PLAYWRIGHT_MODULE),'package.json'),'utf8')).version,chromium:browser.version()};
const contexts=[];
async function newPage(viewport={width:1440,height:1000}) {
  const context=await browser.newContext({viewport}); contexts.push(context);
  await context.route('**/*',r=>r.request().url().startsWith(base)?r.continue():r.abort());
  const page=await context.newPage(); page.setDefaultTimeout(10000); return page;
}
async function go(page,route) { const r=await page.goto(base+route,{waitUntil:'networkidle'}); assert.equal(r.status(),200,route); }
async function check(name,fn) { try {const detail=await fn(); tests.push({name,status:'passed',detail});console.log('PASS '+name);}catch(e){tests.push({name,status:'failed',detail:e.message});console.log('FAIL '+name+': '+e.message.slice(0,220));} }
async function login(page,email,password) {
  await go(page,'/Account/Login'); await page.locator('#Email').fill(email); await page.locator('#Password').fill(password);
  await Promise.all([page.waitForNavigation({waitUntil:'networkidle'}),page.locator('form[action="/Account/Login"] button[type=submit]').click()]);
  assert.ok(!new URL(page.url()).pathname.includes('/Account/Login'));
}
async function audit(page,route,label=route) {
  await go(page,route);
  const result=await page.evaluate(()=>{
    const visible=e=>e.getClientRects().length>0 && getComputedStyle(e).visibility!=='hidden';
    const name=e=>(e.getAttribute('aria-label') || (e.getAttribute('aria-labelledby')||'').split(/\s+/).map(id=>document.getElementById(id)?.textContent||'').join(' ') || [...(e.labels||[])].map(x=>x.textContent).join(' ') || e.getAttribute('title') || ((e.matches('button,a')||/^(submit|button)$/.test(e.type))?e.textContent||e.value:'')).trim();
    const identify=e=>({tag:e.tagName,id:e.id,name:e.getAttribute('name'),text:e.textContent?.trim().slice(0,80)});
    const unlabeled=[...document.querySelectorAll('input:not([type=hidden]),select,textarea,button,a[href]')].filter(e=>visible(e)&&!e.disabled&&!name(e)&&!(e.matches('a')&&e.querySelector('img[alt]')?.alt)).map(identify);
    const imagesWithoutAlt=[...document.images].filter(e=>visible(e)&&!e.hasAttribute('alt')).map(e=>e.src);
    function rgb(s){const m=s.match(/[\d.]+/g);return m?m.map(Number):null;}
    function luminance(c){const v=c.slice(0,3).map(n=>{n/=255;return n<=0.04045?n/12.92:((n+0.055)/1.055)**2.4;});return .2126*v[0]+.7152*v[1]+.0722*v[2];}
    let contrastChecked=0,contrastSkipped=0; const contrastFailures=[];
    for(const e of document.querySelectorAll('body *')) {
      if(!visible(e)||e.matches('script,style,svg,i,option')||![...e.childNodes].some(n=>n.nodeType===3&&n.textContent.trim()))continue;
      const cs=getComputedStyle(e); let bg=null,skip=false;
      for(let p=e;p;p=p.parentElement){const ps=getComputedStyle(p);if(Number(ps.opacity)<1){skip=true;break;}if(!bg){if(ps.backgroundImage!=='none'){skip=true;break;}const c=rgb(ps.backgroundColor);if(c&&(c[3]===undefined||c[3]===1))bg=c;else if(c&&c[3]>0){skip=true;break;}}}
      const fg=rgb(cs.color); if(skip||!fg){contrastSkipped++;continue;} bg??=[255,255,255];
      const alpha=fg[3]??1;const effective=fg.slice(0,3).map((v,i)=>v*alpha+bg[i]*(1-alpha));
      const a=luminance(effective),b=luminance(bg);const ratio=(Math.max(a,b)+.05)/(Math.min(a,b)+.05);
      const large=parseFloat(cs.fontSize)>=24||(parseFloat(cs.fontSize)>=18.66&&parseInt(cs.fontWeight)>=700);const required=large?3:4.5;
      contrastChecked++;if(ratio+0.01<required)contrastFailures.push({...identify(e),ratio:Math.round(ratio*100)/100,required,foreground:cs.color,background:bg});
    }
    const overflowElements=[...document.querySelectorAll('body *')].filter(e=>visible(e)&&e.getBoundingClientRect().right>innerWidth+1).slice(0,10).map(e=>({...identify(e),right:Math.round(e.getBoundingClientRect().right)}));
    return {lang:document.documentElement.lang,title:document.title,h1Count:document.querySelectorAll('h1').length,unlabeled,imagesWithoutAlt,overflow:document.documentElement.scrollWidth>innerWidth+1,overflowElements,contrastChecked,contrastSkipped,contrastFailures};
  });
  pageAudits.push({route:label,...result});
}
try {
  // App has completed initialization and GET / readiness; cold means first request to this route, not process startup.
  for(const route of ['/Vehicles','/Vehicles?MaxPrice=150000&PageSize=5']) {
    const samples=[];for(let i=0;i<11;i++){const t=performance.now();const r=await fetch(base+route);const body=await r.text();assert.equal(r.status,200);assert.ok(body.includes('</html>'));samples.push(Math.round((performance.now()-t)*100)/100);}
    const warm=samples.slice(1),sorted=[...warm].sort((a,b)=>a-b);const entry={route,firstRouteRequestMs:samples[0],warmSamplesMs:warm,warmMedianMs:Math.round((sorted[4]+sorted[5])*50)/100,warmP95Ms:sorted[9],thresholdMs:2000};performanceResults.push(entry);
    await check('NFR10 '+route,()=>{assert.ok(samples.every(x=>x<2000),JSON.stringify(entry));return entry;});
  }
  const page=await newPage();
  for(const route of ['/','/Vehicles',`/Vehicles/Details/${vehicleId}`,'/Home/Policies','/Account/Login','/Account/Register']) await audit(page,route);
  await check('Keyboard login fields and visible focus style',async()=>{
    await go(page,'/Account/Login');let found=false;for(let i=0;i<60;i++){await page.keyboard.press('Tab');if(await page.locator('#Email').evaluate(e=>e===document.activeElement)){found=true;break;}}
    assert.ok(found,'Email cannot be reached using Tab');
    const style=await page.locator('#Email').evaluate(e=>{const s=getComputedStyle(e);return {outline:s.outlineStyle,width:s.outlineWidth,shadow:s.boxShadow};});
    assert.ok(style.shadow!=='none'||(style.outline!=='none'&&parseFloat(style.width)>0),'Focused Email lacks visible outline/box-shadow');
    await page.keyboard.press('Tab');assert.ok(await page.locator('#Password').evaluate(e=>e===document.activeElement));return style;
  });
  await check('Chat opens and returns keyboard focus on close',async()=>{
    await go(page,'/');await page.locator('#mrChatToggleBtn').focus();await page.keyboard.press('Enter');
    await page.waitForFunction(()=>document.activeElement?.id==='mrChatInput');
    await page.locator('#mrChatCloseBtn').focus();await page.keyboard.press('Enter');
    assert.equal(await page.evaluate(()=>document.activeElement?.id),'mrChatToggleBtn','Focus must return to visible toggle after hiding chat');
  });
  await check('Chat response arriving after close does not move keyboard focus',async()=>{
    await go(page,'/');
    let release,received;
    const pending=new Promise(resolve=>{release=resolve;});
    const started=new Promise(resolve=>{received=resolve;});
    await page.route('**/Chat/Ask',async route=>{received();await pending;await route.fulfill({status:200,contentType:'application/json',body:JSON.stringify({success:true,isFallback:false,reply:'Controlled focus test reply.'})});});
    try {
      await page.locator('#mrChatToggleBtn').focus();await page.keyboard.press('Enter');
      await page.waitForFunction(()=>document.activeElement?.id==='mrChatInput');
      await page.locator('#mrChatInput').fill('Focus test');await page.keyboard.press('Enter');
      await Promise.race([started,new Promise((_,reject)=>setTimeout(()=>reject(new Error('Chat request did not start')),10000))]);
      await page.locator('#mrChatCloseBtn').focus();await page.keyboard.press('Enter');
      release();
      await page.waitForFunction(()=>!document.querySelector('#mrChatSendBtn').disabled);
      assert.equal(await page.evaluate(()=>document.activeElement?.id),'mrChatToggleBtn','Delayed response moved focus away from visible toggle');
    } finally { release();await page.unroute('**/Chat/Ask'); }
  });
  await login(page,'nguyenvana@gmail.com','Khach@123');
  for(const route of ['/Account/Profile','/MyOrders',`/Booking/Create?vehicleId=${vehicleId}`])await audit(page,route);
  const admin=await newPage();await login(admin,'admin@motorent.vn','Admin@123');
  for(const route of ['/Admin/Dashboard','/Admin/Vehicles','/Admin/VehicleTypes','/Admin/Orders',`/Admin/Orders/Details/${orderId}`,'/Admin/Reports','/Admin/PolicyFaqs'])await audit(admin,route);
  await check('Settlement preview fails closed for negative ledger and network error, recovers without confirmation',async()=>{
    let mode='negative';
    const routePattern='**/Admin/Orders/PreviewSettlement**';
    const negativeMessage='Số dư cọc âm; cần kiểm tra sổ giao dịch trước khi quyết toán.';
    await admin.route(routePattern,async route=>{
      if(mode==='network')return route.abort('failed');
      const body=mode==='negative'?{isValid:false,message:negativeMessage,depositCollected:-100000}:
        {isValid:true,message:null,expectedRentalAmount:300000,alreadyPaidRental:0,depositCollected:2000000,suggestedLateFee:0,lateDays:0,lateMinutes:0,graceMinutes:30};
      await route.fulfill({status:mode==='negative'?400:200,contentType:'application/json',body:JSON.stringify(body)});
    });
    const checkbox=admin.locator('#settleConfirmIrreversible');
    const submit=admin.locator('#btnSubmitSettlement');
    async function assertBlocked(){
      assert.ok(await checkbox.isDisabled(),'Confirmation must be disabled');
      assert.ok(!(await checkbox.isChecked()),'Confirmation must be cleared');
      assert.ok(await submit.isDisabled(),'Settlement submit must be disabled');
      assert.equal(await admin.locator('#settlementForm').evaluate(form=>form.dispatchEvent(new Event('submit',{bubbles:true,cancelable:true}))),false,'Submit event must be prevented');
    }
    try {
      await go(admin,`/Admin/Orders/Details/${orderId}`);
      await admin.waitForFunction(message=>document.querySelector('#settlementPreviewError')?.textContent===message,negativeMessage);
      assert.ok(await admin.locator('#settlementPreviewError').isVisible());await assertBlocked();
      mode='network';await admin.locator('#settleReturnActualAt').dispatchEvent('change');
      await admin.waitForFunction(()=>document.querySelector('#settlementPreviewError')?.textContent.includes('Không kết nối'));
      assert.ok(await admin.locator('#settlementPreviewError').isVisible());await assertBlocked();
      mode='valid';await admin.locator('#settleReturnActualAt').dispatchEvent('change');
      await admin.waitForFunction(()=>!document.querySelector('#settleConfirmIrreversible').disabled);
      assert.ok(!(await checkbox.isChecked()),'Recovered preview must require fresh confirmation');
      assert.ok(await submit.isDisabled(),'Recovery must not automatically enable settlement');
      assert.ok(!(await admin.locator('#settlementPreviewError').isVisible()));
      await checkbox.check();assert.ok(await submit.isEnabled());
      return {negativeHttp400Blocked:true,networkFailureBlocked:true,recoveryRequiresFreshConfirmation:true,interceptedOnly:true};
    } finally {await admin.unroute(routePattern);}
  });
  const mobile=await newPage({width:390,height:844});
  for(const route of ['/','/Vehicles','/Account/Login'])await audit(mobile,route,route+' [390px]');
  await go(mobile,'/');await mobile.screenshot({path:path.join(output,'home-390.png'),fullPage:true});
  await go(admin,`/Admin/Orders/Details/${orderId}`);await admin.screenshot({path:path.join(output,'admin-details.png'),fullPage:true});
  for(const a of pageAudits)await check('A11y subset '+a.route,()=>{
    assert.ok(a.lang.startsWith('vi'),'Document language missing');assert.ok(a.title.trim(),'Document title missing');assert.equal(a.h1Count,1,'Expected one main heading');assert.equal(a.overflow,false,'Horizontal document overflow');
    assert.equal(a.unlabeled.length,0,'Missing accessible names: '+JSON.stringify(a.unlabeled));assert.equal(a.imagesWithoutAlt.length,0,'Images missing alt');assert.equal(a.contrastFailures.length,0,'Solid-background text contrast failures: '+JSON.stringify(a.contrastFailures));
    return {contrastChecked:a.contrastChecked,contrastSkipped:a.contrastSkipped};
  });
} catch(e) { tests.push({name:'Harness execution',status:'failed',detail:e.stack}); }
finally {
  for(const c of contexts)await c.close();await browser.close();
  const result={verifiedAt:new Date().toISOString(),databaseName:database,seed,toolVersions,environment:'Chromium headless / Kestrel localhost / isolated SQL Server',performanceMethod:'Full HTTP HTML response; first route request after app readiness, then 10 warm sequential requests. No artificial network latency or load; not cold process startup.',accessibilityMethod:'Custom subset: document language/title/h1, visible control names, image alt, overflow, sampled solid-background text contrast, three keyboard/focus scenarios. Gradients/transparency/ancestor opacity skipped. No axe-core installed.',limitations:['Not a full WCAG conformance assessment or screen-reader audit.','No real phone, IIS, LAN network or concurrent load measurement.','Contrast checks exclude backgrounds with gradients/images/partial opacity; manual visual verification remains.','No live AI calls; external browser network blocked and Gemini endpoint points to unavailable loopback.'],performance:performanceResults,pageAudits,tests,passed:tests.filter(x=>x.status==='passed').length,failed:tests.filter(x=>x.status==='failed').length};
  await writeFile(path.join(output,'results.json'),JSON.stringify(result,null,2));
  console.log(JSON.stringify({passed:result.passed,failed:result.failed,pages:pageAudits.length}));
  if(result.failed)process.exitCode=1;
}
