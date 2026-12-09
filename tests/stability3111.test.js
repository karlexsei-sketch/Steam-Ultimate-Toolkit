const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const policy=read('Store3111.cs'),live=read('StoreLive222.cs'),core=read('StoreCompare221.cs'),diag=read('Stability130.cs');
const checks=[
()=>assert.match(policy,/shop=="GGsel"\?Math.Min\(12,ordinary\):ordinary/),
()=>assert.match(policy,/Code:403 or 429 or 503/),
()=>assert.match(policy,/shop=="KupiKod"&&error is StoreCompare221.StoreHttpException \{Code:502 or 504\}/),
()=>assert.match(policy,/Store3110.StopTransport\(shop,error\)/),
()=>assert.equal((live.match(/allowFallback=!Store3111.StopSearch\(shop.Name,e\)/g)||[]).length,2),
()=>assert.equal((live.match(/if\(Store3111.StopSearch\(shop.Name,e\)\)break;/g)||[]).length,2),
()=>assert.match(live,/Store3111.TimeoutSeconds\(shop.Name,Store307.CatalogSeconds\(shop.Name\)\)/),
()=>assert.match(core,/timeoutSeconds:Store3111.TimeoutSeconds\(shop.Name,40\)/),
()=>assert.match(core,/unavailable.Add\(u.AbsoluteUri\)/),
()=>assert.match(core,/CatalogUnique\(rows.Where\(x=>!unavailable.Contains\(x.Url\)\)\)/),
()=>assert.match(core,/504=>"тайм-аут шлюза магазина"/),
()=>assert.equal((live.match(/!kupiAttempted.Add\(Store3111.KupiKey\(uri\)\)/g)||[]).length,2),
()=>assert.match(policy,/GetLeftPart\(UriPartial.Path\).TrimEnd\('\/'\)\+uri.Query\+uri.Fragment/),
()=>assert.match(live,/ct.ThrowIfCancellationRequested\(\);var unique=Store309.Unique/),
()=>assert.match(diag,/IsVisibleChanged\+=.*DiagnosticInterval\(IsVisible\)/),
()=>assert.match(policy,/TimeSpan.FromMinutes\(visible\?1:5\)/),
()=>assert.match(read('SelfTests.cs'),/Check\("Store3111.Tests",Store3111.Tests\)/),
()=>assert.match(read('SteamCardProfitScanner.csproj'),/<Version>4\.0\.0<\/Version>/)
];for(const check of checks)check();console.log(`PASS: ${checks.length}/${checks.length} stability wiring assertions (static; Windows runtime not executed)`);
