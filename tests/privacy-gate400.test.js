'use strict';
const assert=require('node:assert/strict'),fs=require('node:fs'),os=require('node:os'),path=require('node:path');
const {findings,scanRoot}=require('../PrivacyScan400');
const root=fs.mkdtempSync(path.join(os.tmpdir(),'scps-privacy-'));
try{
 const write=(n,v)=>fs.writeFileSync(path.join(root,n),v);
 write('safe.cs','public class Example {}');assert.equal(scanRoot(root).pass,true);
 const id='7656119'+'1234567890';assert.ok(findings(id).has('STEAM_ID'));
 const highId='7656120'+'1234567890';assert.ok(findings(highId).has('STEAM_ID'));
 fs.mkdirSync(path.join(root,highId));assert.equal(scanRoot(root).findings.STEAM_ID,1);fs.rmdirSync(path.join(root,highId));
 const unicodePath=['C:', 'Users','Пример','файл'].join(String.fromCharCode(92));assert.ok(findings(unicodePath).has('PERSONAL_PATH'));
 write('test.dll',Buffer.from('x'+id,'utf16le'));assert.equal(scanRoot(root).findings.STEAM_ID,1);
 fs.unlinkSync(path.join(root,'test.dll'));
 const secret='steamLoginSecure'+'='+ 'x'.repeat(40);assert.ok(findings(secret).has('SESSION_SECRET'));
 const personal='C:'+String.fromCharCode(92)+'Users'+String.fromCharCode(92)+'Example'+String.fromCharCode(92)+'file';assert.ok(findings(personal).has('PERSONAL_PATH'));
 write('token.dat',Buffer.concat([Buffer.from([1]),Buffer.from(secret,'utf16le')]));assert.equal(scanRoot(root).findings.SESSION_SECRET,1);
 fs.unlinkSync(path.join(root,'token.dat'));
 fs.mkdirSync(path.join(root,'cache'));assert.equal(scanRoot(root).findings.RUNTIME_OR_VCS_DIRECTORY,1);fs.rmdirSync(path.join(root,'cache'));
 write('wallet.sqlite','');assert.equal(scanRoot(root).findings.RUNTIME_OR_PRIVATE_FILE,1);fs.unlinkSync(path.join(root,'wallet.sqlite'));
 assert.equal(scanRoot(root).pass,true);
 assert.ok(findings('https://steamcommunity.com/id/'+'synthetic-alias/').has('PROFILE_ALIAS'));
 assert.ok(findings('[U:1:'+ '123456789]').has('STEAM_SHORT_ID'));
 assert.ok(findings('https://example.invalid/?access_token='+ 'x'.repeat(40)).has('SESSION_SECRET'));
 assert.ok(findings(JSON.stringify({computerName:'SYNTHETIC-HOST'})).has('IDENTITY_METADATA'));
 assert.ok(findings('C:'+ '%5c'+'Users'+ '%5c'+'Synthetic'+ '%5c'+'File').has('PERSONAL_PATH'));
 assert.ok(findings("synthetic.person"+"@example.invalid").has("EMAIL_ADDRESS"));
 assert.ok(findings(JSON.stringify({personaName:"SYNTHETIC"})).has("IDENTITY_METADATA"));
 // Even an approved notice filename must not exempt arbitrary content, paths or credentials.
 fs.mkdirSync(path.join(root,'LICENSES'));
 for(const name of ['NETCore-10.0.15-THIRD-PARTY-NOTICES.txt','System.IO.Hashing-10.0.12-THIRD-PARTY-NOTICES.txt','SteamKit2-3.5.0-THIRD-PARTY.txt']){
   const file=path.join('LICENSES',name);
   write(file,'synthetic.person'+'@example.invalid');
   assert.equal(scanRoot(root).findings.EMAIL_ADDRESS,1);
   write(file,secret);
   assert.equal(scanRoot(root).findings.SESSION_SECRET,1);
   fs.unlinkSync(path.join(root,file));
 }
 fs.rmdirSync(path.join(root,'LICENSES'));
 const build=fs.readFileSync(path.join(__dirname,'../Build-Release.ps1'),'utf8');assert.match(build,/Assert-PrivacyScan400 \$clean/);assert.match(build,/Assert-PrivacyScan400 \$out/);
 assert.ok(build.indexOf('ExtractToDirectory($pending,$verify)')<build.indexOf('Assert-PrivacyScan400 $verify'));
 assert.ok(build.indexOf('Assert-IdenticalReleaseTrees400 $out $verify')<build.indexOf('Move-Item -LiteralPath $pending -Destination $zip'));
 assert.match(build,/Remove-Item -LiteralPath \$pending -Force/);
}finally{fs.rmSync(root,{recursive:true,force:true});}
