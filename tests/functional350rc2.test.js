const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const m=read('MarketPlus280.cs'),b=read('Backup240.cs'),i=read('Inventory210.cs');
const checks=[
()=>assert.match(m,/if\(batch\.Skip\(1\)\.Any\(\)\)uncertain=true/),
()=>assert.match(m,/Market350RC2 tied sales/),
()=>assert.match(b,/ValidatePaths\(v\.Files\.Select/),
()=>assert.match(b,/ValidatePaths\(files\.Select/),
()=>assert.match(b,/seen\.Contains\(rel\[\.\.i\]\)/),
()=>assert.match(b,/internal static Difference\[\] CompareVersion/),
()=>assert.match(b,/current\.TryAdd\(f\.Rel/),
()=>assert.match(b,/a\.Bytes==b\.Bytes&&a\.Sha256==b\.Sha256/),
()=>assert.match(b,/Сравнить версию с текущими файлами/),
()=>assert.match(b,/backup350RC2 missing file/),
()=>assert.match(i,/DispatcherTimer\{Interval=TimeSpan\.FromMilliseconds\(250\)\}/),
()=>assert.match(i,/searchDelay\.Stop\(\);if\(!closed&&steamId==id\)Draw\(\)/),
()=>assert.match(i,/closed=true;searchDelay\.Stop\(\);op\?\.Cancel\(\)/)
];for(const c of checks)c();console.log(`PASS: ${checks.length}/${checks.length} RC2 wiring checks (static)`);
