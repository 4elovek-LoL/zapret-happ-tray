'use strict';
const popup = location.pathname === '/popup.html';
const button = document.querySelector('button');
let confirmed=false, retry=false, start=Date.now(), timeout;
button.onclick=()=>{ confirmed=true; retry=true; start=Date.now(); clearTimeout(timeout); poll(); };
async function poll(){
  let s;
  try { s=await chrome.runtime.sendMessage({confirmed,retry}); }
  catch { s={error:'Перезагрузите расширение и эту страницу.'}; }
  retry=false;
  if (!popup && s.release) {
    const url=new URL(location.hash.slice(1));
    if (/^https?:$/.test(url.protocol) && url.hostname===s.host) { location.replace(url.href); return; }
  }
  if(s.blocked) start=Date.now();
  const expired=Date.now()-start>45000;
  const ask=s.confirm && s.active;
  const title=popup ? (s.ready==='vpn'?'VPN подключён':s.ready==='direct'?'Zapret работает':'Проверка подключения') :
    s.mode==='vpn'?'Подключение VPN':s.mode==='direct'?'Переход на zapret':'Проверка подключения';
  document.querySelector('h1').textContent=title;
  document.querySelector('strong').textContent=s.host || '';
  document.querySelector('p').textContent=s.error || (ask ? 'Отключить VPN для всех приложений и включить zapret?' :
    popup ? 'Доменов в списках — '+s.count : !s.active ? 'Перейдите на эту вкладку, чтобы продолжить.' :
    expired ? 'Проверьте состояние VPN-клиента и службы zapret.' : 'Страница откроется после переключения.');
  button.hidden=s.blocked || !(ask || (!popup && (expired || s.error)));
  button.textContent=ask ? 'Отключить VPN' : 'Повторить попытку';
  if (!expired || popup) timeout=setTimeout(poll,650);
}
poll();
