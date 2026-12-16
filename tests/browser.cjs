const {chromium} = require('playwright');
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const temp=fs.mkdtempSync(path.resolve('vpn-test-'));
const ext=path.join(temp,'extension');
fs.cpSync(path.join(__dirname,'../extension'),ext,{recursive:true});
const worker=path.join(ext,'worker.js');
fs.writeFileSync(worker, String.raw`
let responses=[], fixture={enabled:true,stable:true,ready:'direct',up:false,vpn:['secure.test'],direct:['plain.test'],ask:true};
let fake = {onDisconnect:{addListener(){}},onMessage:{addListener(fn){fake.emit=fn}}, postMessage(m){
 if(m.action!=='status') responses.push(m);
 fake.emit({...fixture});
}};
`+fs.readFileSync(worker,'utf8').replace("chrome.runtime.connectNative('org.zapret.vpnswitch')","fake"));
(async()=>{
 const context=await chromium.launchPersistentContext(path.join(temp,'profile'),{
  channel:'chromium',headless:true,args:['--disable-extensions-except='+ext,'--load-extension='+ext]});
 try{
 const worker=context.serviceWorkers()[0] || await context.waitForEvent('serviceworker');
 console.log(worker.url());
 assert(worker.url().includes('jihpmjfcgffcodakndjigcmhajehippc'));
 worker.on('console',m=>console.log(m.text()));
 const page=context.pages()[0];page.setDefaultTimeout(6500);
 const hits=[];
 await context.route(/^https?:\/\//,route=>{hits.push(route.request().url());return route.fulfill({contentType:'text/html',body:'<h2>Success</h2>'})});
 const wait=t=>page.waitForTimeout(t);
 await wait(900);
 const debug=async()=>console.log(page.url(),await page.locator('body').innerText(),hits, await worker.evaluate(()=>({responses,issue,state})));
 try{
 await page.goto('https://notsecure.test/');await page.waitForSelector('h2');
 await page.goto('https://sub.secure.test/a?q=1').catch(()=>{});
 await wait(1300);
 assert.deepEqual(hits,['https://notsecure.test/']);
 assert.equal((await worker.evaluate(()=>responses[0]?.action)),'vpn');
 await worker.evaluate(()=>Object.assign(fixture,{ready:'vpn',up:true}));
 await page.waitForSelector('h2');
 assert.equal(page.url(),'https://sub.secure.test/a?q=1');
 await page.goto('https://plain.test/').catch(()=>{});
 await page.getByText('Отключить VPN',{exact:true}).click();
 await wait(900);
 assert.equal(await worker.evaluate(()=>responses[1]?.action),'direct');
 assert.equal(hits.length,2);
 await worker.evaluate(()=>Object.assign(fixture,{ready:'direct',up:false}));
 await page.waitForSelector('h2');
 assert.equal(page.url(),'https://plain.test/');
 await worker.evaluate(()=>Object.assign(fixture,{ask:false}));
 await wait(950);
 const tab=await context.newPage();
 await tab.goto('https://secure.test/').catch(()=>{});
 await wait(1050);
 assert.equal(await worker.evaluate(()=>responses[2]?.action),'vpn');
 await worker.evaluate(()=>Object.assign(fixture,{ready:'vpn',up:true}));
 await tab.waitForSelector('h2');
 await page.bringToFront();
 await wait(1200);
 assert.equal(await worker.evaluate(()=>responses[3]?.action),'direct');
 await worker.evaluate(()=>Object.assign(fixture,{ready:'direct',up:false}));
 await wait(950);
 await tab.bringToFront();
 await wait(1100);
 assert.equal(await worker.evaluate(()=>responses[4]?.action),'vpn');
 await worker.evaluate(()=>Object.assign(fixture,{ready:'vpn',up:true,held:'vpn'}));
 await wait(1000);
 await tab.goto('https://plain.test/blocked').catch(()=>{});
 await tab.getByText(/действует правило приложения/).waitFor();
 await wait(1000);
 assert.equal(await worker.evaluate(()=>responses.length),5);
 await worker.evaluate(()=>Object.assign(fixture,{held:''}));
 await wait(1800);
 assert.equal(await worker.evaluate(()=>responses[5]?.action),'direct');
 console.log('PASS application priority, release');
 console.log('PASS browser navigation, confirmed disconnect, automatic switching between tabs',hits);
 } catch(e){await debug();throw e}
 } finally{await context.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
