const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const i=read('Inventory210.cs'),m=read('MarketPlus280.cs');
const checks=[
()=>assert.match(i,/ValidAsk350Rc5\(Quote120 q\)=>q\.Sell>0&&q\.SellCount>0&&q\.Sell<=1_000_000_000m/),
()=>assert.match(i,/q\.Sell\*100==decimal\.Truncate\(q\.Sell\*100\)/),
()=>assert.match(i,/wanted\.Contains\(q\.Hash\)/),
()=>assert.match(m,/wanted\.Contains\(q\.Hash\)/),
()=>assert.match(m,/!Inventory210\.ValidAsk350Rc5\(q\)/),
()=>assert.match(i,/Inventory350RC5 unrelated or excessive quote/),
()=>assert.match(m,/Market350RC5 invalid latest or unrelated quote/),
()=>assert.match(i,/token\.Token\.ThrowIfCancellationRequested\(\);CheckAccount\(\);if\(o\.Currency/),
()=>assert.match(i,/if\(closed\|\|steamId!=id\)return;if\(table\.SelectedItem/),
()=>assert.match(m,/if\(snap==null\)\{table\.ItemsSource=Array\.Empty<MarketPlus280\.Valuation>\(\);chart\.Children\.Clear\(\)/)
];for(const c of checks)c();console.log(`PASS: ${checks.length}/${checks.length} RC5 wiring checks (static)`);
