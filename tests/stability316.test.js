const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const store=read('Store316.cs'),compare=read('StoreCompare221.cs'),live=read('StoreLive222.cs'),kupi=read('Store313.cs'),ledger=read('Ledger316.cs'),ui=read('MarketHistoryUi170.cs'),self=read('SelfTests.cs');
const checks=[
()=>assert.match(compare,/hits.Count==0&&!explicitOffer&&steamBuyPage&&Store316.SteamBuyCard/),
()=>assert.match(live,/ParseProduct\(html,game,steamBuyPage:shop.Name=="SteamBuy"\)/),
()=>assert.match(store,/headings.Length!=1/),
()=>assert.match(store,/Clean\(n.InnerText\)=="Активация:"/),
()=>assert.match(store,/card.Descendants\(\).Any\(n=>!scope.Contains\(n\)\)/),
()=>assert.match(store,/if\(!foundCard\)\{[^}]*return null;\}/),
()=>assert.match(store,/cards==prices.Count&&prices.Distinct\(\).Count\(\)==1/),
()=>assert.match(store,/schema.org\/Product/),
()=>assert.match(kupi,/data.GetArrayLength\(\)>100/),
()=>assert.match(kupi,/ids.Distinct\(\).Count\(\)>1/),
()=>assert.match(kupi,/app>0&&ids.Count>0&&ids\[0\]!=app/),
()=>assert.match(kupi,/verified.Count==1\?verified.Single\(\):null/),
()=>assert.match(ledger,/page.SteamId!=account/),
()=>assert.match(ledger,/page.CapturedAt>now.AddMinutes\(5\)/),
()=>assert.match(ledger,/Ledger310.Parse\(JsonSerializer.Serialize/),
()=>assert.match(ledger,/files.Length is <1 or >16/),
()=>assert.match(ledger,/total>LedgerSync170.MaxBytes/),
()=>assert.match(ledger,/if\(r.TransactionId is string receipt\)/),
()=>assert.match(ledger,/conflicts.Contains\(receipt\)/),
()=>assert.doesNotMatch(ledger.split('internal static void Tests')[0],/File\.Write|LedgerFiles311\.Commit|new LedgerEntry\(/),
()=>assert.match(ui,/Ledger316.Read\(picker.FileNames,id,DateTimeOffset.UtcNow\);Ensure\(\)/),
()=>assert.match(self,/Check\("Store316.Tests",Store316.Tests\)/),
()=>assert.match(self,/Check\("Ledger316.Tests",Ledger316.Tests\)/)
];for(const check of checks)check();console.log(`PASS: ${checks.length}/${checks.length} stability wiring assertions (static; Windows runtime not executed)`);
