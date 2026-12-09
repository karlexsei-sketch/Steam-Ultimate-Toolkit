const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const market=read('MarketPlus280.cs'),inv=read('Inventory210.cs'),lib=read('LibraryPlus270.cs'),backup=read('Backup240.cs'),ach=read('Achievement230.cs');
const checks=[
()=>assert.match(market,/g\.Where\(q=>q\.At==latest\)\.Distinct\(\)\.Take\(2\)/),
()=>assert.match(market,/candidates\.Length==1\?candidates\[0\]:null/),
()=>assert.match(market,/entryIds\.Contains\(a\.Id\)/),
()=>assert.match(inv,/if\(reload\|\|snapshotApp!=selectedApp\)/),
()=>assert.match(inv,/CheckAccount\(\);Draw\(true\)/),
()=>assert.match(inv,/Перечитать локальный снимок/),
()=>assert.match(lib,/old\.AppId==id&&old\.Items!=null/),
()=>assert.match(lib,/timer\.Stop\(\);watch=0;newsTable\.ItemsSource/),
()=>assert.match(lib,/ct\.IsCancellationRequested\|\|app\.Text\.Trim\(\)!=id\.ToString/),
()=>assert.match(backup,/internal static Verification Verify/),
()=>assert.match(backup,/Digest\(input,null,ct,out length\)!=f\.Sha256/),
()=>assert.match(backup,/if\(length!=f\.Bytes\)/),
()=>assert.match(backup,/Проверить целостность версии/),
()=>assert.match(backup,/backup350 corrupted blob/),
()=>assert.match(ach,/keys\.Count!=rows\.Length\|\|keys\.Any\(string\.IsNullOrWhiteSpace\)/),
()=>assert.match(ach,/Achievement350 duplicate keys/)
];for(const check of checks)check();console.log(`PASS: ${checks.length}/${checks.length} v3.5.0 wiring assertions (static; C# not executed)`);
