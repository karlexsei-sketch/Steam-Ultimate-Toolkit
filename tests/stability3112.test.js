const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const store=read('Store3112.cs'),live=read('StoreLive222.cs'),tray=read('AuditTray307.cs'),audit=read('Audit-Windows.ps1');
const checks=[
()=>assert.match(store,/nonempty.Length>0&&nonempty.All/),
()=>assert.match(store,/Descendants\("img"\).Where\(Store318.Visible\)/),
()=>assert.match(live,/Store3112.CardVisible\(card,title,price,link\)/),
()=>assert.match(live,/Money\(Store318.Text\(price\)\)/),
()=>assert.match(live,/Store318.Text\(title\),Money/),
()=>assert.match(live,/!Store3110.UniqueJson\(doc.RootElement\)/),
()=>assert.match(live,/!Store3110.UniqueJson\(d.RootElement\)/),
()=>assert.match(read('Store318.cs'),/raw.Split\(new\[\]\{',',';'\}/),
()=>assert.match(tray,/int seconds=soak\?900:DurationSeconds/),
()=>assert.match(tray,/int expected=seconds\/IntervalSeconds\+1/),
()=>assert.match(tray,/privateDeltaBytes=/),
()=>assert.match(tray,/peakPrivateBytes=/),
()=>assert.match(read('Program.cs'),/if\(args\[0\]=="--audit-tray-soak"\)\{AuditTray307.Run\(true\);return;\}/),
()=>assert.match(audit,/if\(\$TraySoak\)\{\$required\+=@\('--audit-tray-soak'\)\}/),
()=>assert.match(audit,/Run-AppAudit \$exe '--audit-tray-soak' 'tray-soak.json' 1020/),
()=>assert.match(audit,/\$m.expectedSamples -ne 181/),
()=>assert.match(audit,/\$m.overall.ElapsedSeconds -lt 899/),
()=>assert.match(audit,/\$OfflineOnly -and \$TraySoak/),
()=>assert.match(read('Audit-Soak.cmd'),/-PublicServices -TraySoak/),
()=>assert.match(read('SelfTests.cs'),/Check\("Store3112.Tests",Store3112.Tests\)/)
];for(const check of checks)check();console.log(`PASS: ${checks.length}/${checks.length} stability wiring assertions (static; Windows runtime not executed)`);
