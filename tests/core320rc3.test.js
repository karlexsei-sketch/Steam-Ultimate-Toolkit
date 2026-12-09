const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const tray=read('AuditTray307.cs'),memory=read('AuditMemory320Rc3.cs'),audit=read('Audit-Windows.ps1'),restore=read('Stability130.cs');
const checks=[
()=>assert.match(memory,/count>0&&count%12==0/),
()=>assert.match(tray,/if\(AuditMemory320Rc3.Checkpoint\(rows.Count\)\)Save\(false,false\)/),
()=>assert.match(tray,/AuditMemory320Rc3.Append\(journal,rows\[\^1\],tree\[\^1\],memory\[\^1\]\)/),
()=>assert.match(tray,/memorySamples=memory.ToArray\(\)/),
()=>assert.match(tray,/memory.Count!=expected/),
()=>assert.match(memory,/GC.GetTotalMemory\(false\)/),
()=>assert.match(memory,/GC.GetTotalAllocatedBytes\(false\)/),
()=>assert.doesNotMatch(memory,/GC.Collect\(/),
()=>assert.match(audit,/\$count=\[int\]\$probe.count/),
()=>assert.match(audit,/tray-soak-samples.jsonl/),
()=>assert.match(audit,/\$m.memorySamples\).Count -ne \$m.expectedSamples/),
()=>assert.match(restore,/try\{using var lease=SessionCoordinator160.Enter\(\);identity.Text/),
()=>assert.ok(restore.indexOf('LocalState.Write("last-session130.json",expected)')<restore.indexOf('steamId=expected')),
()=>assert.match(read('Session320.cs'),/received.Distinct\(\).Count\(\)!=received.Count/),
()=>assert.match(read('Store320.cs'),/GetAttributeValue\("itemprop",""\).Equals\("name",StringComparison.Ordinal\)/),
()=>assert.match(read('Account110.cs'),/if\(!File.Exists\(Path.Combine\(LocalState.Folder,"tasks-v110.json"\)\)\)return;/),
()=>assert.match(read('Analytics120.cs'),/if\(!File.Exists\(System\.IO\.Path\.Combine\(LocalState.Folder,WatchFile120\)\)\)return;/),
()=>assert.match(read('SelfTests.cs'),/Check\("AuditMemory320Rc3.Tests",AuditMemory320Rc3.Tests\)/)
];for(const check of checks)check();console.log(`PASS: ${checks.length}/${checks.length} RC3 wiring assertions (static; C# and Windows not executed)`);
