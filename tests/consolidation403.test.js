'use strict';
const assert=require('node:assert/strict'),fs=require('node:fs'),os=require('node:os'),path=require('node:path');
const {build}=require('../GlobalCoverage400');
const {currentRelease}=require('../acceptance390');
const root=path.join(__dirname,'..'),read=n=>fs.readFileSync(path.join(root,n),'utf8');
const d=fs.mkdtempSync(path.join(os.tmpdir(),'scps403-'));
try {
 fs.writeFileSync(path.join(d,'audit-manifest.json'),JSON.stringify({release:currentRelease()}));
 const names=['build','--audit-offline','--audit-ui','--audit-webview','dom'];
 fs.writeFileSync(path.join(d,'results.json'),JSON.stringify([...names.map(name=>({name,state:'PASS'})),{name:'build',state:'FAIL'}]));
 assert.equal(build(d).rows.find(x=>x.id==='A26').status,'FAIL');
 assert.equal(build(d).all82Accepted,false);
 const pro=read('Pro150.cs');assert.match(pro,/SaveBatch\(cc,batch\)/);assert.match(pro,/finally\{try\{FlushMetadata\(\)/);assert.match(pro,/\(loaded\+misses\)%16==0/);
 assert.match(read('LibraryMetadata401.cs'),/OrderByDescending\(x=>x.At\)/);
 assert.match(read('UiState.cs'),/lock\(writeGate\)return PublicCache402.Read/);
 const live=read('GlobalAudit400.cs');
 assert.match(live,/if\(!Same\(\)\|\|!verified\)throw new InvalidDataException\("Ownership not verified"\)/);
 assert.match(live,/named==games\.Length\?"":"PARTIAL: "/);
 assert.match(live,/ParseStoreExport\(Make\(Array\.Empty<int>\(\)\),verifiedIdentity:true\)\.Count!=0/);
 assert.match(live,/Unverified empty ownership accepted/);
 assert.match(read('StoreLive222.cs'),/Steam-account\.ru"=>"https:\/\/steam-account\.ru\/oplata\/"/);
 assert.match(read('Store402.cs'),/Товар закончился/);assert.match(read('Store402.cs'),/ParseProduct\(html,game\)/);
}finally{fs.rmSync(d,{recursive:true,force:true});}
console.log('PASS: aggregation fixture and source wiring only');
