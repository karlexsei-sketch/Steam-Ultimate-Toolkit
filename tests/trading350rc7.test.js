const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const t=read('Trading350Rc7.cs'),r=read('Trading350.cs'),m=read('MarketPlus280.cs'),s=read('SelfTests.cs');
const checks=[
()=>assert.match(s,/Check\("Trading350Rc7.Tests",Trading350Rc7.Tests\)/),
()=>assert.match(t,/packet\.SteamId!=account/),
()=>assert.match(t,/!ids\.Contains\(a\.Id\)/),
()=>assert.match(t,/previous!=a/),
()=>assert.match(t,/current\.Concat\(added\)/),
()=>assert.match(r,/if\(!known\.Contains\(\(app,item\)\)\)linked\.Add\(new\(app,item,null,quantity,null/),
()=>assert.match(m,/if\(!confirmed\)return;/),
()=>assert.match(m,/!LedgerSync170\.ReadStrict\(path\)\.SequenceEqual\(entries\)\|\|!MarketPlus280\.Strict<MarketPlus280\.Allocation>\(key\)\.SequenceEqual\(existing\)/),
()=>assert.match(m,/LocalState\.Write\(key,plan\.Combined\)/),
()=>assert.match(m,/reconciliationRows\.Where\(r=>r\.Difference!=0\)/),
()=>assert.match(m,/SCPS-Reconciliation-1/),
()=>assert.match(m,/LedgerSafety312\.ExportOutsideProfile\(LocalState\.Folder,picker\.FileName/),
];for(const c of checks)c();console.log(`PASS: ${checks.length}/${checks.length} Trading RC7 wiring checks (static)`);
