/* OpenBook Web v2 enhancements — loaded right after the original renderers. */
var searchQuery='';
var uiCache={filters:'',grid:'',entries:'',spots:'',spotNote:''};

function setText(sel,val){
  var e=$(sel); if(!e)return; val=String(val); if(e.textContent!==val)e.textContent=val;
}
function setHidden(el,hide){ if(!el)return; if(el.classList.contains('hidden')!==!!hide)el.classList.toggle('hidden',!!hide); }

cardHtml=function(it){
  var meta=it.meta;
  var sub=meta.label;
  if(it.disp) sub+=' · '+it.disp;
  if(it.idx) sub+=' · #'+it.idx;
  var foot='';
  if(it.pos){
    var ps=it.pos.split(',');
    foot='<div class="card-foot"><span>TABLE POSITION</span><code>x '+esc(String(ps[0]).trim())+' · z '+esc(String(ps[1]||'').trim())+'</code></div>';
  }
  return '<article class="card state-'+it.state+'" style="--accent:'+meta.color+'">'+
    '<div class="card-head"><div class="card-icon">'+meta.icon+'</div><div class="card-title-wrap"><div class="card-title">'+esc(it.title)+'</div><div class="card-sub">'+esc(sub)+'</div></div><span class="badge badge-'+it.state+'">'+(STATE_LABEL[it.state]||'提示')+'</span></div>'+
    '<div class="card-body">'+bodyHtml(it)+'</div>'+foot+'</article>';
};

function spotName(it){ return (it.title||it.meta.label)+(it.idx?' #'+it.idx:''); }

function extractSpot(it){
  if(!it||it.state==='live'||it.state==='warn'||it.state==='info') return null;
  var b=it.body||'',k=it.meta.key,name=spotName(it);
  if(k==='slots'){
    var w=b.match(/预计中奖\s*([^。]+)/); if(!w) return null;
    return {tone:'good',emoji:'🎰',kicker:name+' · SLOT PAY',main:'三轴对上中奖线 <strong>'+esc(w[1].trim())+'</strong>',sub:'在机台直接下注开转 · 对照三列符号即可',rank:1};
  }
  if(k==='moneywheel'){
    var p=b.match(/预测定格[=:：]\s*([A-Za-z]+)/); if(!p) return null;
    var pred=p[1];
    var rec=b.match(/应选颜色\s*([A-Za-z]+)（([^）]+)）/);
    var cur=b.match(/当前所选[=:：]\s*([A-Za-z]+)/);
    var cmap={Green:'#27c281',Blue:'#3f8cff',Red:'#ef4765',Orange:'#ff8a3d',Yellow:'#f3c64e',Purple:'#a879ff'};
    var orb='<span class="inline-orb" style="background:'+(cmap[pred]||'#e9c46a')+'"></span>';
    var cname=rec?rec[1]:pred, mult=rec?rec[2]:'';
    if(cur&&cur[1]!==pred){
      return {tone:'warn',emoji:'💰',kicker:name+' · 需要改选',main:'把颜色改选为 '+orb+'<strong>'+esc(cname)+'</strong>',sub:'当前所选 '+cur[1]+' 与预测不一致'+(mult?' · 改好后下注可拿 '+mult:''),rank:0};
    }
    if(cur){
      return {tone:'good',emoji:'💰',kicker:name+' · 已就绪',main:'直接下注 '+orb+'<strong>'+esc(cname)+'</strong>',sub:'当前所选 '+cur[1]+' 已对上预测'+(mult?' · 预测派彩 '+mult:''),rank:1};
    }
    return {tone:'gold',emoji:'💰',kicker:name+' · 预测定格',main:'在机台选 '+orb+'<strong>'+esc(cname)+'</strong>',sub:'颜色对上才派彩'+(mult?' · '+mult:''),rank:2};
  }
  if(k==='roulette'){
    var nm=b.match(/预测出号[=:：]\s*(\d+)/); if(!nm) return null;
    var n=parseInt(nm[1],10);
    var st=b.match(/稳押[:：]\s*([^。]+)/);
    if(n===0) return {tone:'gold',emoji:'🎡',kicker:name+' · 轮盘',main:'出 0 · 只押单号 <strong>0</strong>',sub:'其他区域全部通吃 · 单号 36x',rank:2};
    return {tone:'gold',emoji:'🎡',kicker:name+' · 轮盘',main:'押单号 <strong>'+n+'</strong><span class="mult" style="margin-left:8px">36x</span>',sub:st?('稳押备选：'+st[1].trim()):'预测出号 '+n+' · 单号 36x',rank:2};
  }
  if(k==='keno'){
    var h=b.match(/共命中\s*(\d+)\s*个[^。]*?预计派彩\s*([^。]+)/);
    if(h){
      var hn=parseInt(h[1],10);
      return {tone:hn>0?'good':'cool',emoji:'🔢',kicker:name+' · 已选号预测',main:hn>0?('命中 <strong>'+hn+'</strong> 个 · '+esc(h[2].trim())):'已选号码命中 <strong>0</strong> 个',sub:hn>0?'已选号码与预测揭示序列一致':'按预测序列调整选号后再下注',rank:hn>0?1:3};
    }
    var sg=b.match(/建议先点选这些按钮[^:：]*[:：]\s*([0-9,\s]+)/);
    if(sg){
      var list=sg[1].trim().split(',').map(function(x){return x.trim();}).filter(Boolean).join(' · ');
      return {tone:'cool',emoji:'🔢',kicker:name+' · 尚未选号',main:'先点选 <strong>'+esc(list)+'</strong>',sub:'这些按钮都在预测揭示序列中，选满后即可靠命中派彩',rank:3};
    }
    return null;
  }
  if(k==='duck'){
    var dm=b.match(/应押鸭子索引\s*\[(\d+)\]/); if(!dm) return null;
    var win=dm[1], wt='';
    var all=b.match(/鸭\d+\s+[\d.]+s/g)||[];
    all.forEach(function(x){var q=x.match(/鸭(\d+)\s+([\d.]+)s/);if(q&&q[1]===win)wt=q[2];});
    return {tone:'cool',emoji:'🦆',kicker:name+' · 鸭王预测',main:'押鸭子 <strong>['+win+']</strong><span class="mult" style="margin-left:8px">4x</span>',sub:'预计最先到达终点'+(wt?' · 预测用时 '+wt+'s':''),rank:2};
  }
  if(k==='dragon'){
    var df=b.match(/第\s*1\s*层按\[(\d+)\]/); if(!df) return null;
    var fn=b.match(/共\s*(\d+)\s*层/);
    return {tone:'cool',emoji:'🐉',kicker:name+' · 安全路线',main:'首层按 <strong>['+df[1]+']</strong>',sub:(fn?fn[1]+' 层安全按钮已算出 · ':'')+'逐层对照下方卡片，随时可 CASH OUT',rank:3};
  }
  if(k==='mines'){
    var mm=b.match(/预测下一局雷格索引[:：]\s*([0-9,\s]+)/); if(!mm) return null;
    var ms=mm[1].split(',').map(function(s){return s.trim();}).filter(Boolean);
    var bad={}; ms.forEach(function(x){bad[x]=true;});
    var info=b.match(/当前\s*(\d+)\s*颗\s*\/\s*(\d+)\s*格/);
    var total=info?parseInt(info[2],10):25, safe='';
    for(var i=0;i<total;i++){ if(!bad[String(i)]){safe=String(i);break;} }
    return {tone:'cool',emoji:'💣',kicker:name+' · 雷区地图',main:safe!==''?'可先点 <strong>'+esc(safe)+' 号格</strong> · 安全':'避开这 <strong>'+ms.length+'</strong> 个雷格',sub:'雷格：'+ms.join(' · '),rank:3};
  }
  if(k==='crossy'){
    var cm=b.match(/预测(可安全走满|最多安全)\s*(\d+)\s*步/); if(!cm) return null;
    var full=cm[1]==='可安全走满', fail=b.match(/第\s*(\d+)\s*步会摔/);
    return {tone:full?'good':'gold',emoji:'🐧',kicker:name+' · 过马路',main:(full?'可安全走满 <strong>':'最多安全走 <strong>')+esc(cm[2])+'</strong> 步',sub:fail?('第 '+fail[1]+' 步会摔 · 走完 '+cm[2]+' 步就 CASH OUT'):'可一路走满到顶 · 自动兑现',rank:full?1:2};
  }
  if(k==='hilo'){
    var hm=b.match(/本轮点数[=:：]\s*([\d.]+)%.*?阈值[=:：]\s*([\d.]+)%.*?应(押[大小])/); if(!hm) return null;
    return {tone:'gold',emoji:'🎲',kicker:name+' · HiLo',main:'应<strong>'+esc(hm[3])+'</strong>',sub:'本轮点数 '+hm[1]+'% · 阈值 '+hm[2]+'%',rank:2};
  }
  if(k==='crash'){
    var cp=b.match(/本轮预测爆点[=:：]\s*([^，。]+)/); if(!cp) return null;
    return {tone:'good',emoji:'📈',kicker:name+' · Crash',main:'预测爆点 <strong>'+esc(cp[1].trim())+'</strong>',sub:'在爆点前 CASH OUT · 先下注再开始',rank:1};
  }
  return null;
}

function renderSpots(items){
  var sec=$('#spotlight'),list=$('#spotList'),note=$('#spotNote');
  var spots=[];
  (items||[]).forEach(function(it,idx){var s=extractSpot(it);if(s){s._i=idx;spots.push(s);}});
  spots.sort(function(a,b){return (a.rank-b.rank)||(a._i-b._i);});
  var show=spots.slice(0,4);
  if(!show.length){ setHidden(sec,true); if(uiCache.spots!==''){if(list)list.innerHTML='';uiCache.spots='';} return; }
  setHidden(sec,false);
  var h=show.map(function(s){
    return '<div class="spot-card '+s.tone+'"><div class="spot-emoji">'+s.emoji+'</div><div class="spot-body"><div class="spot-kicker">'+esc(s.kicker)+'</div><div class="spot-main">'+s.main+'</div><div class="spot-sub">'+esc(s.sub)+'</div></div></div>';
  }).join('');
  if(list&&uiCache.spots!==h){list.innerHTML=h;uiCache.spots=h;}
  var nt=spots.length>show.length?('优先展示 '+show.length+' 条 · 共 '+spots.length+' 条可执行提示，完整预测见下方牌桌'):('从 '+(items||[]).length+' 台牌桌自动提炼 · 随预测实时更新');
  if(note&&uiCache.spotNote!==nt){note.textContent=nt;uiCache.spotNote=nt;}
}

renderEntries=function(data){
  var sec=$('#liveSection'),wrap=$('#liveGrid');
  var entries=(data&&data.ready&&data.entries)?data.entries.filter(function(e){return e&&e.title&&e.body;}):[];
  if(!entries.length){setHidden(sec,true);if(uiCache.entries!==''){wrap.innerHTML='';uiCache.entries='';}return;}
  setHidden(sec,false);
  var h='';
  entries.forEach(function(e){h+='<div class="live-card"><div class="live-title">'+esc(e.title)+'</div><div class="live-body">'+highlight(e.body)+'</div></div>';});
  if(uiCache.entries!==h){wrap.innerHTML=h;uiCache.entries=h;}
};

render=function(data){
  if(!data)return;
  var items=parseHints(data.hints);
  var readyCount=0,liveCount=0,counts={};
  items.forEach(function(it){ if(it.state==='ready')readyCount++; if(it.state==='live')liveCount++; counts[it.meta.key]=(counts[it.meta.key]||0)+1; });
  setText('#scenePill',data.scene||'—');
  setText('#statTime',data.time||'—');
  setText('#statTotal',items.length);
  setText('#statReady',readyCount);
  setText('#statLive',liveCount);
  var empty=$('#emptyBox'),grid=$('#grid'),filters=$('#filters');
  renderEntries(data);
  if(!data.ready){
    renderSpots([]);
    setHidden(empty,false);setHidden(grid,true);setHidden(filters,true);
    if(uiCache.grid!==''){grid.innerHTML='';uiCache.grid='';}
    setText('#emptyTitle','等待进入赌场…');
    setText('#emptySub','当前场景：'+(data.scene||'加载中')+'。插件已连接，进入赌场后会自动列出每台机器的预测。');
    setText('#heroSub','游戏当前在 '+(data.scene||'加载中')+'，尚未进入赌场。');
    setText('#machineCount','0');
    return;
  }
  if(!items.length){
    renderSpots([]);
    setHidden(empty,false);setHidden(grid,true);setHidden(filters,true);
    if(uiCache.grid!==''){grid.innerHTML='';uiCache.grid='';}
    setText('#emptyTitle','正在读取赌场机器…');
    setText('#emptySub','插件正在生成下注前预测，请稍等片刻。');
    setText('#heroSub','已进入 CasinoScene，等待机器数据…');
    setText('#machineCount','0');
    return;
  }
  setHidden(empty,true);setHidden(grid,false);setHidden(filters,false);
  setText('#heroSub','已同步 '+items.length+' 台牌桌 · 预测为下注前结果；机器开局后请查看下方「实时动态」。');
  if(activeFilter!=='all'&&!counts[activeFilter])activeFilter='all';
  var fh='<button class="chip'+(activeFilter==='all'?' active':'')+'" data-f="all">全部 <em>'+items.length+'</em></button>';
  Object.keys(TYPE_META).forEach(function(k){
    if(!counts[k])return; var m=TYPE_META[k];
    fh+='<button class="chip'+(activeFilter===k?' active':'')+'" data-f="'+k+'" style="--dot:'+m.color+'"><span class="chip-dot"></span>'+m.label+' <em>'+counts[k]+'</em></button>';
  });
  if(uiCache.filters!==fh){filters.innerHTML=fh;uiCache.filters=fh;}
  if(!filters._v2Bound){
    filters.addEventListener('click',function(e){
      var t=e.target;
      while(t&&t!==filters&&!(t.classList&&t.classList.contains('chip')))t=t.parentNode;
      if(!t||t===filters)return;
      activeFilter=t.getAttribute('data-f'); if(lastData)render(lastData);
    });
    filters._v2Bound=true;
  }
  renderSpots(items);
  var q=searchQuery.trim().toLowerCase();
  var list=items.filter(function(it){
    if(activeFilter!=='all'&&it.meta.key!==activeFilter)return false;
    if(!q)return true;
    var hay=[it.title,it.body,it.meta.label,it.disp||'',it.idx?('#'+it.idx):'',it.prefix||''].join(' ').toLowerCase();
    return hay.indexOf(q)>=0;
  });
  list.sort(function(a,b){
    var order={slots:0,keno:1,moneywheel:2,roulette:3,duck:4,dragon:5,mines:6,crossy:7,hilo:8,crash:9};
    var oa=order[a.meta.key]==null?99:order[a.meta.key],ob=order[b.meta.key]==null?99:order[b.meta.key];
    if(oa!==ob)return oa-ob; return String(a.prefix||'').localeCompare(String(b.prefix||''));
  });
  var gh=list.length?list.map(cardHtml).join(''):'<div class="no-results"><div class="no-results-icon">♠</div><div class="no-results-title">没有符合条件的牌桌</div><small>换个关键词试试，例如「老虎机」「轮盘」「Green」或机器编号 #3</small></div>';
  if(uiCache.grid!==gh){grid.innerHTML=gh;uiCache.grid=gh;}
  setText('#machineCount',list.length===items.length?String(items.length):list.length+' / '+items.length);
};

setOnline=function(on){
  var d=$('#dot'),t=$('#statusText'),box=d.parentNode;
  d.className='dot '+(on?'on':'off');
  if(box&&box.classList)box.classList.toggle('offline',!on);
  var txt=on?'实时同步中':'连接已断开 · 重试中';
  if(t.textContent!==txt)t.textContent=txt;
  if(!on&&!lastData){
    setText('#emptyTitle','还没连上插件…');
    setText('#emptySub','请确认游戏已启动，并且 OpenBook.dll 已部署到 BepInEx/plugins。');
  }
};

(function initSearchV2(){
  var s=$('#searchInput');
  if(s){
    var sync=function(){searchQuery=s.value||'';if(lastData)render(lastData);};
    s.addEventListener('input',sync);
    s.addEventListener('search',sync);
    s.addEventListener('keydown',function(e){if(e.key==='Escape'&&s.value){e.preventDefault();s.value='';sync();s.blur();}});
  }
  document.addEventListener('keydown',function(e){
    if(e.key!=='/'||!s||e.ctrlKey||e.metaKey||e.altKey)return;
    var tag=(document.activeElement&&document.activeElement.tagName)||'';
    if(/^(INPUT|TEXTAREA|SELECT)$/.test(tag))return;
    e.preventDefault();s.focus();
  });
})();
