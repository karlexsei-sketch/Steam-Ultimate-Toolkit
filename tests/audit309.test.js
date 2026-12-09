// Static regression checks for audit wiring. Runtime PowerShell execution still requires Windows.
const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const runner=read('Audit-Windows.ps1');
for(const cmd of ['Audit-Windows.cmd','Audit-Stability.cmd']){
  assert.match(read(cmd),/-InstallSdk -PublicServices/);
  assert.doesNotMatch(read(cmd),/-OfflineOnly/);
}
assert.match(read('Audit-Offline.cmd'),/-InstallSdk -OfflineOnly/);
assert.match(read('.github/workflows/windows-ci.yml'),/-OfflineOnly -OutputDirectory/);
assert.match(runner,/\$fullAudit = !\$OfflineOnly/);
assert.match(runner,/if\(\$fullAudit\)\{Run-AppAudit \$exe '--audit-tray' 'tray-smoke.json' 180;Run-AppAudit \$exe '--audit-public' 'public-services.json' 420\}/);
assert.match(runner,/Add-Result \$stage 'BLOCKED' 'Required stage did not run.'/);
assert.match(runner,/Add-Result '--audit-public' 'SKIPPED'/);
assert.match(runner,/audit-manifest\.json/);
assert.match(runner,/Result marker version mismatch/);
assert.match(runner,/\$partial=Get-OfflineCheckpoint \$root/);
assert.match(runner,/Get-ChildItem -LiteralPath \$Root -File -Filter 'offline-progress-\*\.json'/);
assert.match(runner,/if\(!\$finalGroupsPresent -or \$offlineExpected/);
assert.match(runner,/Copy-Item -LiteralPath \$evidence -Destination \(Join-Path \$OutputDirectory 'offline-groups.json'\) -Force/);
const self=read('SelfTests.cs');
assert.match(self,/Audit301.PathFor\("offline-progress-"\+results.Count.ToString\("D3"/);
assert.match(self,/File.Move\(path\+"\.tmp",path\);/);
assert.doesNotMatch(self,/File.Move\(path\+"\.tmp",path,true\)/);
assert.match(runner,/publicResultsAreNotAcceptance/);
console.log('PASS: audit wiring and immutable checkpoint assertions (static; not PowerShell runtime)');
