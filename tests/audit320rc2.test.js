const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const a=read('AuditTray307.cs'), l=read('AuditLifecycle320Rc2.cs'), ps=read('Audit-Windows.ps1');
const checks=[
()=>assert.match(l,/FirstFailure\?\?=/),
()=>assert.match(l,/attempt<4/),
()=>assert.match(l,/e.HResult&0xffff/),
()=>assert.match(l,/count>=128/),
()=>assert.doesNotMatch(l,/error\?\.Message|error\.Message/),
()=>assert.match(a,/app.DispatcherUnhandledException/),
()=>assert.match(a,/app.SessionEnding/),
()=>assert.match(a,/AppDomain.CurrentDomain.UnhandledException/),
()=>assert.match(a,/w.Closing\+=/),
()=>assert.match(a,/lifecycle.Note\("sampling",e,true\)/),
()=>assert.match(a,/if\(!finished\|\|lifecycle.FirstFailure!=null/),
()=>assert.match(a,/AuditLifecycle320Rc2.Publish/),
()=>assert.match(ps,/\[IO.FileShare\]::ReadWrite -bor \[IO.FileShare\]::Delete/),
()=>assert.match(ps,/tray-soak-lifecycle.jsonl/),
()=>assert.match(ps,/Release tray marker mismatch/),
()=>assert.match(read('Account110.cs'),/Session320.RequireLibrarySnapshot\(LocalState.Read<int\[\]>\("library-"\+due.Account/),
()=>assert.match(read('SelfTests.cs'),/Check\("AuditLifecycle320Rc2.Tests",AuditLifecycle320Rc2.Tests\)/)
];for(const check of checks)check();console.log(`PASS: ${checks.length}/${checks.length} RC2 wiring assertions (static; Windows runtime not executed)`);
