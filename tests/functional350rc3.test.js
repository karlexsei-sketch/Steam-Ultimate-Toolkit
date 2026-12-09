const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const b=read('Backup240.cs'),m=read('MarketPlus280.cs');
const checks=[
()=>assert.match(b,/ArrayPool<byte>\.Shared\.Rent\(128\*1024\)/),
()=>assert.match(b,/finally\{System\.Buffers\.ArrayPool<byte>\.Shared\.Return\(b,clearArray:true\)/),
()=>assert.match(b,/internal static Difference\[\] CompareVersions/),
()=>assert.match(b,/baselineId==selectedId/),
()=>assert.match(b,/baseline\.Keys\.Union\(selected\.Keys,StringComparer\.OrdinalIgnoreCase\)/),
()=>assert.match(b,/backup350RC3 version diff/),
()=>assert.match(b,/backup350RC3 cancellation/),
()=>assert.match(b,/Сравнить две версии/),
()=>assert.match(b,/Backup240\.CompareVersions\(root,previous\.Id,v\.Id,ct\)/),
()=>assert.match(b,/ct\.ThrowIfCancellationRequested\(\);return folder;/),
()=>assert.match(m,/void InvalidateDepth\(\)\{if\(op!=null\|\|closed\)return;Clear\(\)/),
()=>assert.match(m,/hash\.TextChanged\+=\(_,_\)=>InvalidateDepth\(\)/),
()=>assert.match(m,/displayedLinks=linked\.ToDictionary\(a=>a\.Id\);records\.ItemsSource=/),
()=>assert.match(m,/displayedLinks\.TryGetValue\(e\.Id,out var a\)/)
];for(const c of checks)c();console.log(`PASS: ${checks.length}/${checks.length} RC3 wiring checks (static)`);
