const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const store=read('Store304.cs'),live=read('StoreLive222.cs'),ledger=read('LedgerFiles311.cs'),guard=read('Ledger314.cs'),browser=read('SteamBrowser.cs'),self=read('SelfTests.cs');
const checks=[
()=>assert.match(store,/out string diagnostic/),
()=>assert.match(store,/h.Length==0\|\|h.Any/),
()=>assert.match(store,/ids.Length!=1\|\|ids\[0\]!=app.ToString/),
()=>assert.match(store,/ReferenceEquals\(r.Ancestors\(\).FirstOrDefault\(a=>a.Name=="table"\),t\)/),
()=>assert.match(store,/string canonical=exact\?region:reg/),
()=>assert.match(store,/invalid.Add\(\(kind,canonical\)\)/),
()=>assert.match(store,/!invalid.Contains/),
()=>assert.match(store,/g.Select\(x=>x.Price\).Distinct\(\).Count\(\)==1/),
()=>assert.match(store,/DeclaredRegion=exact\?region:null/),
()=>assert.match(live,/regional.Length==0\)throw new InvalidDataException\(diagnostic\)/),
()=>assert.match(live,/if\(rows.Count>0\)problems.Add\("Прямая страница проверена первой/),
()=>assert.match(ledger,/Ledger314.RequireSeparateBackup\(path,backupPath\)/),
()=>assert.match(guard,/path\+"\.commit.lock",target,comparison/),
()=>assert.match(browser,/LedgerSafety312.ExportOutsideProfile\(LocalState.Folder,save.FileName,JsonSerializer.SerializeToUtf8Bytes\(page/),
()=>assert.match(self,/Check\("Store314.Tests",Store314.Tests\)/),
()=>assert.match(self,/Check\("Ledger314.Tests",Ledger314.Tests\)/)
];for(const check of checks)check();console.log(`PASS: ${checks.length}/${checks.length} stability wiring assertions (static; Windows runtime not executed)`);
