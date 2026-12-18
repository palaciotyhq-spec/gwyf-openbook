import fs from 'node:fs';
const h=fs.readFileSync(new URL('./index.html',import.meta.url),'utf8');
const m=h.match(/<script>([\s\S]*?)<\/script>/);
if(!m) throw new Error('script missing');
const s=m[1];
new Function(s);
console.log('JS syntax OK, script chars='+s.length);
for(const id of ['spotlight','spotList','spotNote','searchInput','machineCount','grid','filters','liveGrid','exportBtn','toast']){if(!h.includes('id="'+id+'"'))throw new Error('missing id '+id);}
console.log('all required DOM ids present');
const src=fs.readFileSync(new URL('../src/OpenBookPlugin.cs',import.meta.url),'utf8');
if(/f10Key|TestDriver/.test(src))throw new Error('F10 leftovers in plugin source');
console.log('plugin source: no F10/TestDriver leftovers');