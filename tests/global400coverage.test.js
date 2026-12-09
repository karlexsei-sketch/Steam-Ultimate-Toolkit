const assert=require('node:assert/strict'),fs=require('node:fs'),os=require('node:os'),path=require('node:path');
const {build}=require('../GlobalCoverage400');
const {currentRelease}=require('../acceptance390');
const d=fs.mkdtempSync(path.join(os.tmpdir(),'scps-coverage-'));
try{
 const save=(f,x)=>fs.writeFileSync(path.join(d,f),JSON.stringify(x));
 save('audit-manifest.json',{release:currentRelease()});
 save('offline-groups.json',[{name:'Session320.Tests',pass:true},{name:'MarketPlus280.Tests',pass:true}]);
 save('authorized-readonly.json',{release:currentRelease(),completed:true,results:[{Scenario:'Сессия Steam',State:'BLOCKED'},{Scenario:'Библиотека Steam',State:'BLOCKED'},{Scenario:'Market PRO — стакан',State:'FAIL'}]});
 const required=['sdk','restore','build','--audit-offline','--audit-sqlite','--audit-ui','--audit-webview','release-integrity','dom'];
 const audit=required.map(name=>({name,state:'PASS'}));
 save('results.json',audit);
 let r=build(d),status=id=>r.rows.find(x=>x.id===id).status;
 assert.equal(r.rows.length,82);assert.equal(new Set(r.rows.map(x=>x.id)).size,82);assert.equal(status('A02'),'BLOCKED');assert.equal(status('A08'),'FAIL');assert.equal(status('A26'),'PASS');assert.equal(status('A27'),'NOT_TESTED');assert.equal(r.all82Accepted,false);
 save('results.json',audit.filter(x=>x.name!=='--audit-sqlite'));r=build(d);assert.equal(status('A26'),'PARTIAL');assert.ok(r.rows.find(x=>x.id==='A26').missingFixtures.includes('--audit-sqlite'));
 save('results.json',[...audit,{name:'--audit-ui-cleanup',state:'FAIL'}]);r=build(d);assert.equal(status('A26'),'FAIL');
 save('results.json',[...audit,{name:'audit-runner',state:'FAIL'}]);r=build(d);assert.equal(status('A26'),'FAIL');
 save('public-services.json',{checks:[null,{Source:'Unrecognized',State:'FAIL'},{Source:'SteamBuy',State:'PASS'},{Source:'Steam rarity (1091500)',State:'PASS'}]});r=build(d);assert.equal(status('B22'),'PARTIAL');assert.equal(status('B30'),'PARTIAL');
 save('audit-manifest.json',{release:'0.0.0'});r=build(d);assert.equal(status('A26'),'NOT_TESTED');
 save('authorized-readonly.json',{release:'0.0.0',completed:true,results:[{Scenario:'Сессия Steam',State:'PASS'}]});r=build(d);assert.equal(status('A02'),'NOT_TESTED');assert.equal(r.all82Accepted,false);
 const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
 assert.match(read('Program.cs'),/await main.EnsureStartupSession400\(\);main.OpenGlobal400/);
 assert.match(read('Stability130.cs'),/restoreTask400\?\?=RestoreStartupSession400/);
 assert.match(read('GlobalAudit400.cs'),/Achievement303.BrowserProgress/);
 assert.match(read('Features10.cs'),/WalletCapture390.Capture\(core,id,token\)/);
}finally{fs.rmSync(d,{recursive:true,force:true});}
