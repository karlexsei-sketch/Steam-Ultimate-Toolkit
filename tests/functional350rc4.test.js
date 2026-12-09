const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const i=read('Inventory210.cs'),b=read('Backup240.cs'),s=read('SelfTests.cs');
const checks=[
()=>assert.match(i,/DataGridSelectionMode\.Extended/),
()=>assert.match(i,/table\.SelectedItems\.OfType<InventoryEntry151>\(\)/),
()=>assert.match(i,/q\.Country==country&&q\.Currency==currency&&q\.At<=now&&now-q\.At<=TimeSpan\.FromHours\(24\)/),
()=>assert.match(i,/candidates\.Length!=1/),
()=>assert.match(i,/Rules150\.Net\(q\.Sell,fee\)\/100m\*quantity/),
()=>assert.match(i,/priced\.Length==0\?"нет данных"/),
()=>assert.match(i,/Inventory210\.EstimateSelection\(selected,quotes,cc,cur,fee/),
()=>assert.match(s,/Check\("Inventory350RC4.SelectionTests",Inventory210.SelectionTests350Rc4\)/),
()=>assert.match(i,/Inventory350RC4 conflicting latest/),
()=>assert.match(i,/Inventory350RC4 scope and freshness/),
()=>assert.match(b,/backup350RC4 cloud cancellation/),
()=>assert.match(b,/backup350RC4 verify cancellation/),
()=>assert.match(b,/compare\.ItemsSource=Array\.Empty<Backup240\.Difference>\(\);var diff=await Task\.Run\(\(\)=>Backup240\.Compare\(path,other,ct\)/),
()=>assert.match(read('SteamCardProfitScanner.csproj'),/InformationalVersion>4\.0\.0-RC[1-9]\d*</)
];for(const c of checks)c();console.log(`PASS: ${checks.length}/${checks.length} RC4 wiring checks (static)`);
