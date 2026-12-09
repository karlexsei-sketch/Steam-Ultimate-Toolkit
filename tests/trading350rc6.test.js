const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const t=read('Trading350.cs'),m=read('MarketPlus280.cs'),i=read('Inventory210.cs'),s=read('SelfTests.cs');
const checks=[
()=>assert.match(s,/Check\("Trading350.Tests",Trading350.Tests\)/),
()=>assert.match(t,/level\.Cumulative!=cumulative/),
()=>assert.match(t,/Math\.Min\(quantity-filled,level\.Quantity\)/),
()=>assert.match(t,/sell\?Rules150\.Net\(level\.Price,minFee\)\/100m:level\.Price/),
()=>assert.match(t,/report\.Unassigned!=0\|\|report\.OrphanLinks!=0/),
()=>assert.match(t,/now-snapshot\.At>TimeSpan\.FromHours\(24\)/),
()=>assert.match(m,/uncertain\?null:queue\.Sum\(l=>l\.Cost\)/),
()=>assert.match(m,/Trading350\.Reconcile\(result,Inventory210\.Games\.ToDictionary\(g=>g\.AppId,g=>SteamParser\.ReadInventory151\(id,g\.AppId\)\)/),
()=>assert.match(m,/DateTimeOffset\.UtcNow-loadedAt>TimeSpan\.FromMinutes\(5\)/),
()=>assert.match(m,/void Clear\(\)\{loaded=null;/),
()=>assert.match(i,/MarketDepthWindow280\(row\.Hash,App\(\),row\.Quantity\)/),
()=>assert.match(t,/currency-separated cost, quantity combined/)
];for(const c of checks)c();console.log(`PASS: ${checks.length}/${checks.length} Trading RC6 wiring checks (static)`);
