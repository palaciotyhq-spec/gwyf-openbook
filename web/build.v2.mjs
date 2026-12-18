import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here=path.dirname(fileURLToPath(import.meta.url));
const target=path.join(here,'index.html');
const legacy=path.join(here,'index.v1.html');
if(!fs.existsSync(legacy)) fs.copyFileSync(target,legacy);

const base=fs.readFileSync(legacy,'utf8');
const sm=base.match(/<script>([\s\S]*?)<\/script>/);
if(!sm) throw new Error('legacy script block not found');
let js=sm[1];

// Cosmetic palette refinements on the original renderers.
const paletteBefore="var cmap={Green:'#22c55e',Blue:'#3b82f6',Red:'#ef4444',Orange:'#f97316',Yellow:'#eab308',Purple:'#a855f7'};";
const paletteAfter="var cmap={Green:'#27c281',Blue:'#3f8cff',Red:'#ef4765',Orange:'#ff8a3d',Yellow:'#f3c64e',Purple:'#a879ff'};";
if(!js.includes(paletteBefore)) throw new Error('moneywheel palette anchor missing');
js=js.replace(paletteBefore,paletteAfter);
const rouletteBefore="var col=n===0?'#16a34a':'#334155';";
const rouletteAfter="var col=n===0?'#1f9d6b':'#334155';";
if(!js.includes(rouletteBefore)) throw new Error('roulette palette anchor 1 missing');
js=js.replace(rouletteBefore,rouletteAfter);
const redBefore="if(steadyM){ if(/(^|、)Red/.test(steadyM[1])) col='#dc2626'; else if(/(^|、)Black/.test(steadyM[1])) col='#1f2937'; }";
const redAfter="if(steadyM){ if(/(^|、)Red/.test(steadyM[1])) col='#d43d51'; else if(/(^|、)Black/.test(steadyM[1])) col='#2d3b55'; }";
if(!js.includes(redBefore)) throw new Error('roulette palette anchor 2 missing');
js=js.replace(redBefore,redAfter);

const override=fs.readFileSync(path.join(here,'panel.v2.js'),'utf8');
const anchor='var busy=false;';
if(!js.includes(anchor)) throw new Error('poll anchor missing');
js=js.replace(anchor,override+'\n'+anchor);
if(js.includes('function setOnline(on){')) { /* legacy declaration remains above our assignment; harmless. */ }

const css=fs.readFileSync(path.join(here,'panel.v2.css'),'utf8');
const body=[
'<body>',
'<header class="topbar">',
'  <div class="brand">',
'    <div class="logo"><span class="logo-suit">♠</span></div>',
'    <div>',
'      <div class="brand-line"><h1>OPENBOOK</h1><span class="brand-edition">PRIVATE TABLE</span></div>',
'      <p class="tagline"><strong>开卷考</strong><i>·</i>Gamble With Your Friends 实时预测终端</p>',
'    </div>',
'  </div>',
'  <div class="status"><span id="dot" class="dot"></span><span id="statusText">连接中…</span><span class="status-sep"></span><span id="scenePill" class="scene-pill">—</span></div>',
'</header>',
'',
'<section class="hero">',
'  <div class="hero-inner">',
'    <div class="hero-copy">',
'      <div class="kicker"><span class="kicker-line"></span>Intelligence before the bet</div>',
'      <div class="hero-title">下注之前，<em>答案已在手边。</em></div>',
'      <div class="hero-sub" id="heroSub">正在连接游戏插件…</div>',
'      <div class="hero-meta"><span>只在本机回环运行</span><span>每 0.25 秒同步预测</span><span>直接对应每台真实牌桌</span></div>',
'    </div>',
'    <div class="hero-side">',
'      <div class="hero-stats">',
'        <div class="stat"><span class="stat-label">牌桌总数</span><b id="statTotal">0</b><small>台</small></div>',
'        <div class="stat ready"><span class="stat-label">可预测</span><b id="statReady">0</b><small>台</small></div>',
'        <div class="stat live"><span class="stat-label">对局中</span><b id="statLive">0</b><small>台</small></div>',
'        <div class="stat stat-time"><span class="stat-label">最近同步</span><b id="statTime">—</b></div>',
'      </div>',
'      <button class="export-btn" id="exportBtn" type="button"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3v12"/><path d="m7 10 5 5 5-5"/><path d="M5 20h14"/></svg>导出机器参数</button>',
'    </div>',
'  </div>',
'</section>',
'',
'<section class="spotlight hidden" id="spotlight">',
'  <div class="spot-shell">',
'    <div class="spot-head">',
'      <div class="spot-heading"><div class="spot-icon">✦</div><div class="spot-title">本桌速报</div><div class="spot-badge">SMART PICKS</div></div>',
'      <div class="spot-note" id="spotNote">从牌桌预测中自动提炼</div>',
'    </div>',
'    <div class="spot-list" id="spotList"></div>',
'  </div>',
'</section>',
'',
'<div class="board-head">',
'  <div>',
'    <span class="board-eyebrow">TABLE MAP · LIVE PREDICTIONS</span>',
'    <div class="board-title-row"><h2 class="board-title">牌桌预测</h2><span class="machine-count" id="machineCount">0</span></div>',
'    <div class="board-sub">每张卡片对应一台真实机器 · 按编号与房间中的位置辨认</div>',
'  </div>',
'  <label class="search-box" for="searchInput">',
'    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="7"></circle><path d="m20 20-3.5-3.5"></path></svg>',
'    <input id="searchInput" type="search" placeholder="搜索牌桌名称、编号或关键词" autocomplete="off" spellcheck="false">',
'    <span class="search-key">/</span>',
'  </label>',
'</div>',
'<nav class="filters hidden" id="filters"></nav>',
'<main class="grid hidden" id="grid"></main>',
'<section class="empty" id="emptyBox"><div class="empty-inner"><div class="empty-icon">🎲</div><div class="empty-title" id="emptyTitle">等待游戏进入赌场…</div><div class="empty-sub" id="emptySub">启动游戏后这里会自动刷新；无需切回游戏窗口。</div></div></section>',
'<section class="live-wrap hidden" id="liveSection"><h2>实时动态</h2><div class="live-grid" id="liveGrid"></div></section>',
'<footer><div class="foot-brand">♠ OPENBOOK <span>·</span> 开卷考</div><div class="foot-meta">实时预测面板 · 只监听本机回环 127.0.0.1 · 数据每 0.25 秒由游戏插件直接生成</div></footer>',
'<div class="toast" id="toast"></div>',
'',
'<script>',
js.trimEnd(),
'</script>',
'</body>',
'</html>',
''
].join('\n');

const html=[
'<!doctype html>',
'<html lang="zh-CN">',
'<head>',
'<meta charset="utf-8">',
'<meta name="viewport" content="width=device-width, initial-scale=1">',
'<meta name="theme-color" content="#070b14">',
'<title>OpenBook 开卷考 · 实时预测终端</title>',
'<style>',
css.trim(),
'</style>',
'</head>',
body
].join('\n');

if(!html.includes('id="spotlight"')||!html.includes('id="searchInput"')||!html.includes('renderSpots(items)')) throw new Error('v2 composition check failed');
fs.writeFileSync(target,html,'utf8');
console.log('built',target,'bytes='+Buffer.byteLength(html),'chars='+html.length,'scriptChars='+js.length,'cssChars='+css.length);
