'use strict';
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const root=path.join(__dirname,'..'),read=n=>fs.readFileSync(path.join(root,n),'utf8');
for(const name of ['README.md','README.ru.md','USER_GUIDE.md','USER_GUIDE.ru.md','FAQ.md','PRIVACY.md','PRIVACY.ru.md','SECURITY.md','CHANGELOG.md','LICENSE-NOTICE.md']){
 assert.ok(fs.statSync(path.join(root,name)).size>300);
 assert.ok(JSON.parse(read('CleanSource400.json')).files.some(e=>e.path===name));
 for(const script of ['ReleasePrivacy400.ps1','Build-Release.ps1','Install.ps1'])assert.ok(read(script).includes("'"+name+"'"));
}
assert.match(read('Program.cs'),/--audit-screenshots/);
assert.match(read('Audit301.cs'),/RenderTargetBitmap/);
assert.match(read('Audit301.cs'),/!Audit301\.Active \|\| Content/);
assert.match(read('Capture-Screenshots.ps1'),/Remove-IsolatedAudit400 \$id/);
assert.match(read('Capture-Screenshots.ps1'),/\$images\.Count -ne 17/);
assert.match(read('Build-Setup.ps1'),/Assert-IdenticalReleaseTrees400 \$payload \$verify/);
assert.match(read('Build-Setup.ps1'),/Test-ReleaseManifest390/);
assert.match(read('installer/Setup.iss'),/PrivilegesRequired=lowest/);
assert.doesNotMatch(read('installer/Setup.iss'),/\[UninstallDelete\]|\[InstallDelete\]/);
assert.match(read('Test-Setup.ps1'),/RUNNER_ENVIRONMENT -ne 'github-hosted'/);
assert.match(read('.github/workflows/windows-ci.yml'),/Build-Setup\.ps1/);
assert.match(read('.github/workflows/windows-ci.yml'),/Test-Setup\.ps1/);
assert.match(read('.github/workflows/windows-ci.yml'),/Capture-Screenshots\.ps1/);
assert.doesNotMatch(read('.github/workflows/windows-ci.yml'),/gh release create|contents: write/);
console.log('PASS: repository preparation wiring (static, not Windows execution).');
