'use strict';
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),test=require('node:test');
const {currentRelease}=require('../acceptance390');
const root=path.join(__dirname,'..'); const read=n=>fs.readFileSync(path.join(root,n),'utf8');
test('release identity and fail-closed release runner (source wiring only)',()=>{
  assert.equal(currentRelease(),'4.0.0-RC4');
  assert.match(read('GlobalAudit400.cs'),/release=SignedRelease390\.Current\(\)/);
  assert.match(read('Global-Acceptance.ps1'),/\$data\.release -ceq \$release/);
  assert.match(read('Global-Acceptance.ps1'),/\$app\.WaitForExit\(30000\)/);
  const runner=read('Finish-Release.ps1');
  assert.match(runner,/\$auditExit -ne 2/);
  assert.match(runner,/\$buildExit -ne 0/);
  assert.match(runner,/NOT ACCEPTED FOR PUBLIC RELEASE/);
  assert.match(runner,/exit 2/);
  assert.doesNotMatch(runner,/Remove-Item|Install\.ps1|Invoke-WebRequest|Stop-Process/);
});
