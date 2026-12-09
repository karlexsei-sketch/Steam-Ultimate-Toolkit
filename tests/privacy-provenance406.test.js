'use strict';
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),assert=require('node:assert/strict'),crypto=require('node:crypto');
const {scanRoot,localIdentity}=require('../PrivacyScan400'),{prove,packageRefs}=require('../PrivacyProvenance406');
const root=fs.mkdtempSync(path.join(os.tmpdir(),'scps-provenance-'));
const hash=(b,alg='sha256',enc='hex')=>crypto.createHash(alg).update(b).digest(enc);
function crc32(b){let crc=-1;for(const x of b){crc^=x;for(let i=0;i<8;i++)crc=(crc>>>1)^((crc&1)?0xedb88320:0);}return (crc^-1)>>>0;}
function zip(name,data){const n=Buffer.from(name),l=Buffer.alloc(30),c=Buffer.alloc(46),e=Buffer.alloc(22);l.writeUInt32LE(0x04034b50);l.writeUInt16LE(20,4);l.writeUInt32LE(crc32(data),14);l.writeUInt32LE(data.length,18);l.writeUInt32LE(data.length,22);l.writeUInt16LE(n.length,26);c.writeUInt32LE(0x02014b50);c.writeUInt16LE(20,4);c.writeUInt16LE(20,6);c.writeUInt32LE(crc32(data),16);c.writeUInt32LE(data.length,20);c.writeUInt32LE(data.length,24);c.writeUInt16LE(n.length,28);e.writeUInt32LE(0x06054b50);e.writeUInt16LE(1,8);e.writeUInt16LE(1,10);e.writeUInt32LE(c.length+n.length,12);e.writeUInt32LE(l.length+n.length+data.length,16);return Buffer.concat([l,n,data,c,n,e]);}
try{
 const out=path.join(root,'out'),app=path.join(out,'app'),cache=path.join(root,'packages'),pkg=path.join(cache,'synthetic.lib','1.0.0');fs.mkdirSync(app,{recursive:true});fs.mkdirSync(pkg,{recursive:true});
 const data=Buffer.from('author'+'@example.invalid '+['C:','Users','vendor-build','src','file.c'].join('\\'));
 const file=path.join(app,'Synthetic.dll'),p=path.join(pkg,'synthetic.lib.1.0.0.nupkg'),asset=path.join(root,'assets.json');fs.writeFileSync(file,data);
 const b=zip('lib/net10.0/Synthetic.dll',data);fs.writeFileSync(p,b);
 const a={libraries:{'Synthetic.Lib/1.0.0':{type:'package',path:'synthetic.lib/1.0.0',sha512:hash(b,'sha512','base64'),files:['lib/net10.0/Synthetic.dll']}},packageFolders:{[cache]:{}}};fs.writeFileSync(asset,JSON.stringify(a));
 const raw=scanRoot(out,{},true);assert.equal(raw.pass,false);assert.equal(raw.findings.EMAIL_ADDRESS,1);assert.equal(raw.findings.PERSONAL_PATH,1);
 const proof=prove(out,asset,raw.details);assert.equal(proof['app/Synthetic.dll'],hash(data));assert.equal(scanRoot(out,proof,true).pass,true);assert.equal(scanRoot(out,proof,true).verifiedMetadata,1);
 fs.appendFileSync(file,'modified');assert.equal(scanRoot(out,proof).pass,false);assert.deepEqual(prove(out,asset,scanRoot(out,{},true).details),{});
 fs.writeFileSync(file,data);fs.writeFileSync(p,Buffer.concat([b,Buffer.from('tamper')]));assert.deepEqual(prove(out,asset,raw.details),{});fs.writeFileSync(p,b);
 fs.writeFileSync(path.join(app,'SteamCardProfitScanner.dll'),data);assert.equal(scanRoot(out,{'app/Synthetic.dll':hash(data),'app/SteamCardProfitScanner.dll':hash(data)}).pass,false);fs.unlinkSync(path.join(app,'SteamCardProfitScanner.dll'));
 const secret=Buffer.from('steamLoginSecure'+'='+'x'.repeat(40));fs.writeFileSync(file,secret);assert.equal(scanRoot(out,{'app/Synthetic.dll':hash(secret)}).pass,false);
 const winPath=(...parts)=>parts.join(String.fromCharCode(92)),profile=winPath('C:','Users','DemoUser');assert.equal(localIdentity(winPath(profile,'src','file.cs'),{USERNAME:'DemoUser',USERPROFILE:profile}),true);assert.equal(localIdentity(['C:','Users','DemoUser','src'].join('%5c'),{USERNAME:'DemoUser'}),true);assert.equal(localIdentity(winPath('C:','Users','vendor','src'),{USERNAME:'DemoUser'}),false);
 const old=process.env.USERNAME;try{process.env.USERNAME='vendor-build';fs.writeFileSync(file,data);assert.equal(scanRoot(out,proof,true).pass,false);assert.ok(scanRoot(out,proof,true).findings.CURRENT_USER_PATH);assert.deepEqual(prove(out,asset,scanRoot(out,{},true).details),{});}finally{if(old===undefined)delete process.env.USERNAME;else process.env.USERNAME=old;}
 const refs=packageRefs({project:{frameworks:{net:{downloadDependencies:[{name:'Microsoft.NETCore.App.Runtime.win-x64',version:'[10.0.1, 10.0.1]'},{name:'Unrelated',version:'[1.0.0]'}]}}}});assert.equal(refs.length,1);
 console.log('PASS: exact archive provenance, altered package/binary, first-party and secret blocks, current-user path block.');
}finally{fs.rmSync(root,{recursive:true,force:true});}
