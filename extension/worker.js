'use strict';
const dnr = chrome.declarativeNetRequest;
const base = chrome.runtime.getURL('wait.html');
let port, timer, state, lastDomains, lastAllow, pending, issue = 'Связь с приложением…';
let queue = Promise.resolve();
const modes = ['vpn', 'direct'];

function siteMode(host, s) {
  host = host.toLowerCase().replace(/\.$/, '');
  return modes.find(m => s[m].some(d => host === d || host.endsWith('.' + d)));
}

async function apply(s) {
  const domains = [...s.vpn,...s.direct];
  const key = JSON.stringify(domains);
  const allowed = s.enabled && s.ready ? s[s.ready] : [];
  const allowKey = JSON.stringify(allowed);
  if (key !== lastDomains || allowKey !== lastAllow) {
    // Persistent gate, with a temporary permission only while the corresponding mode is ready.
    await dnr.updateSessionRules({removeRuleIds:[2]});
    lastAllow = null;
    if (key !== lastDomains) {
      await dnr.updateDynamicRules({removeRuleIds:[1], addRules:domains.length ? [{
        id:1, priority:1, action:{type:'redirect',redirect:{regexSubstitution:base+'#\\0'}},
        condition:{regexFilter:'^https?://.*',requestDomains:domains,resourceTypes:['main_frame'],requestMethods:['get']}
      }] : []});
      lastDomains = key;
    }
    if (allowed.length) await dnr.updateSessionRules({addRules:[{
      id:2, priority:2, action:{type:'allow'}, condition:{requestDomains:allowed,resourceTypes:['main_frame']}
    }]});
    lastAllow = allowKey;
  }
  state = s;
  issue = s.error || '';
  if (s.held) pending = null;
  if (pending && (s.ready === pending.mode || Date.now() > pending.until)) pending = null;
  if (pending && s.error) pending.error = s.error;
  chrome.action.setBadgeText({text:!s.enabled ? 'Ⅱ' : s.ready === 'vpn' ? 'VPN' : s.ready === 'direct' ? 'Z' : '…'});
  chrome.action.setBadgeBackgroundColor({color:s.ready === 'direct' ? '#13734b' : '#075985'});
}

function offline(msg) {
  state = null;
  issue = msg || 'Нет связи с приложением Windows.';
  lastAllow = null;
  dnr.updateSessionRules({removeRuleIds:[2]}).catch(()=>{});
  chrome.action.setBadgeText({text:'!'});
}

function connect() {
  if (port) return;
  port = chrome.runtime.connectNative('org.zapret.vpnswitch');
  port.onDisconnect.addListener(() => {
    const error = chrome.runtime.lastError?.message;
    clearInterval(timer);
    port = null;
    queue = queue.then(()=>offline('Проверьте установку приложения. ' + (error || '')));
    setTimeout(connect,5000);
  });
  port.onMessage.addListener(s => {
    queue = queue.then(()=>s.failure ? offline(s.failure) : apply(s)).catch(e=>offline(e.message));
  });
  port.postMessage({action:'status'});
  timer = setInterval(()=>port?.postMessage({action:'status'}), 750);
}

function request(mode,confirmed=false,retry=false) {
  if (!mode || state?.held || !state?.enabled || !state.stable || state.ready === mode) return;
  if (state.up === (mode === 'vpn') || (mode === 'direct' && state.ask && !confirmed)) return;
  if (pending && !retry && (pending.mode===mode || (!pending.error && pending.until>Date.now()+35000))) return;
  pending = {mode,until:Date.now()+45000,error:''};
  port?.postMessage({action:mode,confirmed});
}

async function foreground(tab) {
  if (!tab?.active) return false;
  const w = await chrome.windows.get(tab.windowId);
  return w.focused;
}

async function activeSite(id) {
  const tab = await chrome.tabs.get(id);
  if (!state || !/^https?:\/\//.test(tab.url) || !(await foreground(tab))) return;
  const mode = siteMode(new URL(tab.url).hostname,state);
  if (!state.held && mode && mode !== state.ready && mode === 'direct' && state.ask && state.up) {
    chrome.action.setBadgeText({tabId:id,text:'?'});
    chrome.action.setTitle({tabId:id,title:'Нажмите для отключения VPN по правилу сайта'});
    return;
  }
  request(mode);
}

chrome.tabs.onActivated.addListener(({tabId})=>setTimeout(()=>activeSite(tabId).catch(()=>{}),400));
chrome.tabs.onUpdated.addListener((id,change)=>{
  if (change.url) {
    chrome.action.setBadgeText({tabId:id,text:null});
    chrome.action.setTitle({tabId:id,title:''});
  }
});

async function handle(message,sender) {
  const popup = sender.url === chrome.runtime.getURL('popup.html');
  if (!popup && (!sender.tab || sender.frameId !== 0 || !sender.url?.startsWith(base+'#'))) return {};
  const tab = popup ? (await chrome.tabs.query({active:true,lastFocusedWindow:true}))[0] : await chrome.tabs.get(sender.tab.id);
  const raw = popup ? tab?.url : sender.url;
  const waiting = raw?.startsWith(base+'#');
  let url;
  try { url = new URL(waiting ? raw.slice(base.length+1) : raw); } catch {}
  const host = url && /^https?:$/.test(url.protocol) ? url.hostname : '';
  if (!port) connect();
  if (!state) return {host,error:issue};
  const mode = siteMode(host,state);
  const active = popup || (tab.url === raw && await foreground(tab));
  if (popup && !waiting && mode === state.ready) chrome.action.setBadgeText({tabId:tab.id,text:null});
  const blocked = !!mode && !!state.held && mode !== state.held;
  const confirm = !blocked && mode === 'direct' && state.ask && state.up && !message.confirmed && pending?.mode!=='direct';
  if (active && (!popup || message.confirmed)) request(mode,!!message.confirmed,!!message.retry);
  return {mode,host,active,confirm,blocked,ready:state.enabled ? state.ready : '',
    release:waiting && !!host && (!mode || (state.enabled && mode===state.ready)),
    error:blocked ? 'Сейчас действует правило приложения. Дождитесь его завершения или отключите правило в трее.' : issue || pending?.error || '' ,count:state.vpn.length+state.direct.length};
}

chrome.runtime.onMessage.addListener((message,sender,reply)=>{
  handle(message,sender).then(reply).catch(e=>reply({error:e.message}));
  return true;
});
chrome.alarms.onAlarm.addListener(connect);
chrome.alarms.create('bridge',{periodInMinutes:1});
connect();
