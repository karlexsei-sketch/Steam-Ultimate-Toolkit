const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const store=read('StoreLive222.cs'), helper=read('Store313.cs'), lease=read('LedgerLease313.cs'), files=read('LedgerFiles311.cs'), self=read('SelfTests.cs');
const checks=[
()=>assert.match(store,/Undecorate\(b\)\.TrimStart\(' ','\$'\)/),
()=>assert.match(store,/if\(!directOnly&&shop.Name=="KupiKod"&&directCandidate is string firstDirect\)/),
()=>assert.doesNotMatch(store,/shop.Name is "GabeStore" or "KupiKod"/),
()=>assert.ok(store.indexOf('if(!directOnly&&shop.Name=="KupiKod"&&directCandidate is string firstDirect)')<store.indexOf('if(Store313.MaySearchCatalog(directOnly,allowFallback,rows.Count,url)')),
()=>assert.match(store,/if\(!directOnly&&rows.Count==0&&allowFallback&&!directTried&&directCandidate is string direct\)\{await Direct\(direct\);if\(rows.Count>0&&string.Equals\(discoveredRoute,direct,StringComparison.Ordinal\)\)problems.Remove\(pendingRoute\);\}/),
()=>assert.match(store,/Store313.MaySearchCatalog\(directOnly,allowFallback,rows.Count,url\)/),
()=>assert.match(helper,/!directOnly&&allowFallback&&quotes==0&&url!=null/),
()=>assert.match(store,/var discovered=Store313.KupiCandidate\(shop,game,raw,app\)/),
()=>assert.match(store,/directCandidate=discovered;directTried=false/),
()=>assert.match(helper,/matches.Count==1\?matches.Single\(\):null/),
()=>assert.match(helper,/StoreLive222.Matches\(game,n.GetString\(\)\?\?""\)/),
()=>assert.match(helper,/StoreCompare221.ProductUri\(shop,/),
()=>assert.doesNotMatch(helper.split('internal static void Tests')[0],/min_price|JsonMoney/),
()=>assert.match(store,/Store304.KupiTable\(shop,app,game,html,direct,region,out var diagnostic\)/),
()=>assert.match(read("Store3111.cs"),/Code:403 or 429 or 503/),
()=>assert.match(files,/using var lease=LedgerLease313.Acquire\(path\);\s*if\(!LedgerSync170.ReadStrict/),
()=>assert.match(lease,/FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None/),
()=>assert.match(files,/LedgerLease313.RequireUnchanged\(path,expected\);\s*WriteAtomic\(path,next\)/),
()=>assert.match(lease,/ReadStrict\(path\).SequenceEqual\(expected\)/),
()=>assert.doesNotMatch(lease.split('internal static void Tests')[0],/File.Delete/),
()=>assert.match(self,/Check\("Store313.Tests",Store313.Tests\)/),
()=>assert.match(self,/Check\("LedgerLease313.Tests",LedgerLease313.Tests\)/)
];
for(const check of checks)check();
console.log(`PASS: ${checks.length}/${checks.length} stability wiring assertions (static; Windows runtime not executed)`);
