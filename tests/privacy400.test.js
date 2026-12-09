'use strict';
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),crypto=require('node:crypto');
const root=path.join(__dirname,'..'),read=n=>fs.readFileSync(path.join(root,n),'utf8');
const manifest=JSON.parse(read('CleanSource400.json'));
assert.equal(manifest.schema,1);const names=new Set();
for(const e of manifest.files){assert.ok(!names.has(e.path));names.add(e.path);assert.ok(!e.path.includes('..'));assert.equal(crypto.createHash('sha256').update(fs.readFileSync(path.join(root,e.path))).digest('hex'),e.sha256);}
assert.match(read('Build-Release.ps1'),/New-CleanBuildSource400 \$PSScriptRoot/);
assert.match(read('Build-Release.ps1'),/dotnet publish \(Join-Path \$clean/);
assert.match(read('Build-Release.ps1'),/Assert-CleanPayload400/);
assert.match(read('ReleasePrivacy400.ps1'),/Get-FileHash -LiteralPath \$target/);
assert.match(read('Global-Acceptance.ps1'),/if\(\$Live -and \$offlineExit -eq 0\)/);
const base=require('../acceptance390').template(read('ACCEPTANCE_RESULTS_V390.csv'));
assert.ok(base.rows.every(r=>r[3]==='NOT_TESTED'&&!r[4]&&!r[5]));
console.log('PASS: pinned clean inputs, empty acceptance baseline and opt-in live audit (static, not a Windows build).');
