const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),os=require('node:os');
const a=require('../acceptance390.js');
const root=path.join(__dirname,'..'),base=a.template(fs.readFileSync(path.join(root,'ACCEPTANCE_RESULTS_V390.csv'),'utf8'));
test('82 independent results, evidence required',()=>{
 const dir=fs.mkdtempSync(path.join(os.tmpdir(),'scps-accept-'));
 try{
 const file=path.join(dir,'journal.json'),db=a.load(file,'3.9.0-RC2',base.rows);
 assert.equal(a.summary(db).NOT_TESTED,82);
 assert.throws(()=>a.record(db,'A01','PASS',''));
 assert.throws(()=>a.record(db,'A01','PASS','76561198000000000'));
 a.record(db,'A01','PARTIAL','Fixture passed, live test pending');
 a.record(db,'A02','PASS','Observed session restored on test profile');
 assert.equal(a.summary(db).PASS,1);assert.equal(a.summary(db).PARTIAL,1);
 fs.writeFileSync(file,JSON.stringify(db));
 assert.throws(()=>a.load(file,'3.9.0-RC1',base.rows));
 assert.equal(a.summary(a.load(file,'3.9.0-RC2',base.rows)).PASS,1);
 assert.deepEqual(a.csvParse(a.csvWrite([['a;b','quote"','line\nbreak']])),[['a;b','quote"','line\nbreak']]);
 }finally{fs.rmSync(dir,{recursive:true,force:true});}
});
test('release integration wiring',()=>{
 const read=n=>fs.readFileSync(path.join(root,n),'utf8');
 assert.match(read('Build-Release.ps1'),/ArgumentList @\('--audit-offline',\$auditId\)/);
 for(const f of ['Install.ps1','Uninstall.ps1']){assert.match(read(f),/FileShare\]::None/);assert.match(read(f),/finally \{ \$installLock.Dispose\(\) \}/);}
 assert.match(read('PluginCenter260.cs'),/SignedRelease390\.Inspect/);
 assert.match(read('SelfTests.cs'),/SignedRelease390\.Tests/);
});
