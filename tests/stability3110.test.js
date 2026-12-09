const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const helper=read('Store3110.cs'),live=read('StoreLive222.cs'),core=read('StoreCompare221.cs'),paths=read('Store308.cs'),player=read('Store318.cs'),kupi=read('Store304.cs'),ledger=read('LedgerRecovery309.cs'),batch=read('LedgerBatch306.cs'),review=read('Ledger316.cs');
const checks=[
()=>assert.match(helper,/nodes.Length>30000/),
()=>assert.match(helper,/Store318.Visible\(n\)/),
()=>assert.match(helper,/Store320.RetailLinkTitle\(shop,a,game\)/),
()=>assert.match(helper,/u.Query.Length==0&&u.Fragment.Length==0/),
()=>assert.match(helper,/links.Count==1\?links.Values.Single\(\):null/),
()=>assert.match(paths,/Store3110.RetailPath\(shop,uri\)/),
()=>assert.match(live,/Store3110.RetailCandidate\(shop,game,raw\)/),
()=>assert.match(live,/!Store3111.StopSearch\(shop.Name,e\)/),
()=>assert.match(helper,/shop=="GGsel"&&\(e is TimeoutException or HttpRequestException or SocketException\)/),
()=>assert.match(live,/Region="Проверить регион",DeclaredRegion=null/),
()=>assert.match(core,/!Store3110.UniqueJson\(p\)/),
()=>assert.match(core,/!conflictingStock&&hits.Count==1/),
()=>assert.match(core,/!Store3110.InStock\(availability\)/),
()=>assert.match(helper,/https:\/\/schema.org\/InStock/),
()=>assert.match(read('Store313.cs'),/!Store3110.UniqueJson\(x\)/),
()=>assert.match(player,/"Купить" or "Купить сейчас" or "Купить товар"/),
()=>assert.match(player,/"Способ получения:"\?"Способ получения"/),
()=>assert.match(player,/aria-hidden",""\).Trim\(\).Equals\("true",StringComparison.OrdinalIgnoreCase\)/),
()=>assert.match(kupi,/Where\(Store318.Visible\)/),
()=>assert.match(kupi,/!Store318.Visible\(t\)/),
()=>assert.match(kupi,/Store318.Text\(doc.DocumentNode\)/),
()=>assert.match(kupi,/Store318.Visible\(r\)&&ReferenceEquals/),
()=>assert.match(kupi,/var raw=Store318.Text\(cells\[columns.Price\]\)/),
()=>assert.match(ledger,/length>maxBytes/),
()=>assert.ok(ledger.indexOf('length>maxBytes')<ledger.indexOf('new byte[(int)length]')),
()=>assert.match(batch,/ReadBounded\(path,LedgerSync170.MaxBytes-bytes\)/),
()=>assert.match(review,/ReadBounded\(file,Math.Min\(8_000_000L,LedgerSync170.MaxBytes-total\)\)/),
()=>assert.match(read('SelfTests.cs'),/Check\("Store3110.Tests",Store3110.Tests\)/),
()=>assert.match(read('SteamCardProfitScanner.csproj'),/<Version>4\.0\.0<\/Version>/)
];for(const check of checks)check();console.log(`PASS: ${checks.length}/${checks.length} stability wiring assertions (static; Windows runtime not executed)`);
