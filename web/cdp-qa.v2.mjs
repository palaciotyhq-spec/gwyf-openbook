// Headless Edge QA for the OpenBook v2 panel. Requires an Edge instance on :9333.
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
const list=await (await fetch('http://127.0.0.1:9333/json/list')).json();
const page=list.find(p=>p.type==='page' && p.url.includes('127.0.0.1:18765'));
if(!page) throw new Error('OpenBook page not found in CDP target list: '+JSON.stringify(list.map(p=>p.url)));
const ws=new WebSocket(page.webSocketDebuggerUrl);
await new Promise((res,rej)=>{ws.onopen=res;ws.onerror=e=>rej(new Error('ws error'));});
let seq=0; const pending=new Map(); const errors=[];
ws.onmessage=ev=>{
  const m=JSON.parse(ev.data);
  if(m.id){ const p=pending.get(m.id); if(!p)return; pending.delete(m.id); m.error?p.reject(new Error(JSON.stringify(m.error))):p.resolve(m.result); return; }
  if(m.method==='Runtime.exceptionThrown'){ errors.push('EXCEPTION: '+m.params.exceptionDetails.text+' '+(m.params.exceptionDetails.exception?.description||'')); }
  if(m.method==='Log.entryAdded' && m.params.entry.level==='error'){ errors.push('LOG: '+m.params.entry.text); }
  if(m.method==='Runtime.consoleAPICalled' && m.params.type==='error'){ errors.push('CONSOLE: '+m.params.args.map(a=>a.value||a.description||'').join(' ')); }
};
const send=(method,params={})=>new Promise((resolve,reject)=>{const id=++seq; pending.set(id,{resolve,reject}); ws.send(JSON.stringify({id,method,params}));});
const ev=async expr=>{const r=await send('Runtime.evaluate',{expression:expr,awaitPromise:true,returnByValue:true}); if(r.exceptionDetails) throw new Error('eval failed: '+JSON.stringify(r.exceptionDetails)); return r.result.value;};
await send('Runtime.enable'); await send('Log.enable'); await send('Page.enable');
let booted=false; for(let i=0;i<50;i++){ try{ const st=await ev(`(document.getElementById('statusText')?.textContent==='实时同步中' && document.querySelectorAll('#grid > .card').length>0)`); if(st===true){booted=true;break;} }catch{} await sleep(300); }
if(!booted) throw new Error('panel did not become ready');
const summary=`(()=>{const q=s=>document.querySelector(s);return {title:document.title,online:q('#dot').className,status:q('#statusText').textContent,scene:q('#scenePill').textContent,stats:[...document.querySelectorAll('.hero-stats .stat')].map(x=>x.innerText.replace(/\s+/g,' ').trim()),cards:q('#grid').querySelectorAll(':scope > .card').length,spotVisible:!q('#spotlight').classList.contains('hidden'),spots:q('#spotList').childElementCount,spotTexts:[...q('#spotList').children].slice(0,4).map(x=>(x.querySelector('.spot-main')||x).innerText.replace(/\s+/g,' ').slice(0,90)),machineCount:q('#machineCount').textContent,filters:[...q('#filters').querySelectorAll('.chip')].map(x=>x.innerText.trim()),liveHidden:q('#liveSection').classList.contains('hidden'),liveCards:q('#liveGrid').childElementCount,scrollWidth:document.documentElement.scrollWidth,innerWidth:innerWidth,scrollHeight:document.documentElement.scrollHeight,cols:getComputedStyle(q('#grid')).gridTemplateColumns.split(' ').length,titles:[...q('#grid').querySelectorAll('.card')].map(c=>(c.querySelector('.card-title')?.textContent||'').trim())};})()`;
console.log('INITIAL '+JSON.stringify(await ev(summary)));
// A. DOM diff stability: a marker on the first card must survive several polls.
await ev(`(()=>{window.__mut=0;window.__mobs=new MutationObserver(m=>window.__mut+=m.length);['grid','spotList','filters','heroSub'].forEach(id=>window.__mobs.observe(document.getElementById(id),{childList:true,subtree:true,characterData:true}));document.querySelector('#grid .card').dataset.probe='alive';return 1})()`);
await sleep(1800);
const stab=await ev(`(()=>{const r={mutations:window.__mut,probeSurvived:document.querySelector('#grid .card').dataset.probe==='alive',cards:document.querySelectorAll('#grid > .card').length};window.__mobs.disconnect();return r})()`);
console.log('STABILITY '+JSON.stringify(stab));
const setInput=async value=>{await ev(`(()=>{const i=document.getElementById('searchInput');i.value=${JSON.stringify(value)};i.dispatchEvent(new Event('input',{bubbles:true}));return 1})()`);await sleep(180);return await ev(`(()=>({value:document.getElementById('searchInput').value,cards:document.querySelectorAll('#grid > .card').length,machineCount:document.getElementById('machineCount').textContent,noResults:!!document.querySelector('#grid .no-results'),titles:[...document.querySelectorAll('#grid .card-title')].map(x=>x.textContent.trim())}))()`);};
console.log('SEARCH Roulette '+JSON.stringify(await setInput('Roulette')));
console.log('SEARCH 扫雷 '+JSON.stringify(await setInput('扫雷')));
console.log('SEARCH none '+JSON.stringify(await setInput('zzz-no-such-table')));
await ev(`(()=>{const i=document.getElementById('searchInput');i.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}));return 1})()`); await sleep(180);
console.log('ESC CLEAR '+JSON.stringify(await ev(`(()=>({value:document.getElementById('searchInput').value,cards:document.querySelectorAll('#grid > .card').length}))()`)));
await ev(`(()=>{document.getElementById('searchInput').blur();const e=new KeyboardEvent('keydown',{key:'/',bubbles:true,cancelable:true});document.body.dispatchEvent(e);return 1})()`); await sleep(120);
console.log('SLASH FOCUS '+JSON.stringify(await ev(`(()=>({active:document.activeElement&&document.activeElement.id}))()`)));
await ev(`(()=>{const i=document.getElementById('searchInput');i.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}));return 1})()`); await sleep(160);
const clickChip=async label=>{await ev(`(()=>{const b=[...document.querySelectorAll('#filters .chip')].find(x=>x.textContent.includes(${JSON.stringify(label)}));if(!b)return 'missing';b.click();return b.textContent.trim()})()`);await sleep(180);return await ev(`(()=>({machineCount:document.getElementById('machineCount').textContent,cards:document.querySelectorAll('#grid > .card').length,titles:[...document.querySelectorAll('#grid .card-title')].map(x=>x.textContent.trim())}))()`);};
console.log('FILTER 扫雷 '+JSON.stringify(await clickChip('扫雷')));
console.log('FILTER 全部 '+JSON.stringify(await clickChip('全部')));
// Export button roundtrip.
await ev(`document.getElementById('exportBtn').click()`); await sleep(1100);
console.log('EXPORT '+JSON.stringify(await ev(`(()=>({toast:document.getElementById('toast').textContent,toastClass:document.getElementById('toast').className,live:document.getElementById('liveGrid').innerText.slice(0,220).replace(/\s+/g,' ')}))()`)));
// Responsive checks, restored to desktop afterwards.
for(const [w,h] of [[1600,1000],[1100,1000],[820,1000],[430,932]]){
  await send('Emulation.setDeviceMetricsOverride',{width:w,height:h,deviceScaleFactor:1,mobile:false}); await sleep(380);
  const r=await ev(`(()=>({w:innerWidth,scrollW:document.documentElement.scrollWidth,cols:getComputedStyle(document.getElementById('grid')).gridTemplateColumns.split(' ').length,heroCols:getComputedStyle(document.querySelector('.hero-inner')).gridTemplateColumns.split(' ').length,searchVisible:!!document.querySelector('.search-box')&&getComputedStyle(document.querySelector('.search-box')).display!=='none',spotCols:getComputedStyle(document.getElementById('spotList')).gridTemplateColumns.split(' ').length}))()`);
  console.log('RESPONSIVE '+JSON.stringify(r));
}
await send('Emulation.clearDeviceMetricsOverride');
console.log('ERRORS '+JSON.stringify(errors));
ws.close();