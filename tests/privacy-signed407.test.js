'use strict';
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),os=require('node:os'),crypto=require('node:crypto'),zlib=require('node:zlib');
const {contentHash,prove,zipIndex}=require('../PrivacyProvenance406');
const {scanRoot}=require('../PrivacyScan400');
const hash=(b,a='sha256',e='hex')=>crypto.createHash(a).update(b).digest(e);
// Build independent ZIP fixtures including deflated content and a signature entry.
function zip(entries){let off=0;const locals=[],centrals=[];
 for(const [name,bytes,method=0,descriptor=false] of entries){const n=Buffer.from(name),d=method===8?zlib.deflateRawSync(bytes):bytes,l=Buffer.alloc(30),c=Buffer.alloc(46),tail=descriptor?Buffer.alloc(16):Buffer.alloc(0);l.writeUInt32LE(0x04034b50);l.writeUInt16LE(20,4);l.writeUInt16LE(descriptor?8:0,6);l.writeUInt16LE(method,8);if(!descriptor){l.writeUInt32LE(d.length,18);l.writeUInt32LE(bytes.length,22);}else{tail.writeUInt32LE(0x08074b50);tail.writeUInt32LE(d.length,8);tail.writeUInt32LE(bytes.length,12);}l.writeUInt16LE(n.length,26);c.writeUInt32LE(0x02014b50);c.writeUInt16LE(20,4);c.writeUInt16LE(20,6);c.writeUInt16LE(descriptor?8:0,8);c.writeUInt16LE(method,10);c.writeUInt32LE(d.length,20);c.writeUInt32LE(bytes.length,24);c.writeUInt16LE(n.length,28);c.writeUInt32LE(off,42);const local=Buffer.concat([l,n,d,tail]);locals.push(local);centrals.push(c,n);off+=local.length;}
 const central=Buffer.concat(centrals),e=Buffer.alloc(22);e.writeUInt32LE(0x06054b50);e.writeUInt16LE(entries.length,8);e.writeUInt16LE(entries.length,10);e.writeUInt32LE(central.length,12);e.writeUInt32LE(off,16);return Buffer.concat([...locals,central,e]);}
const data=Buffer.from('author'+'@example.invalid '+['C:','Users','synthetic-vendor','src','a.cs'].join('\\'));
const entries=[['lib/net10.0/One.dll',data,8,true],['runtimes/win-x64/lib/net10.0/Two.dll',data,0,false]];
const unsigned=zip(entries),want=hash(unsigned,'sha512','base64'),sig=['.signature.p7s',Buffer.from('synthetic signature placeholder, NOT a signed certificate')];
const variants=[zip([...entries,sig]),zip([sig,...entries]),zip([entries[0],sig,entries[1]])];
for(const b of variants){assert.notEqual(hash(b,'sha512','base64'),want);assert.equal(contentHash(b),want);}
assert.equal(contentHash(unsigned),want);
const tampered=zip([['lib/net10.0/One.dll',Buffer.concat([data,Buffer.from('tamper')]),8,true],sig,entries[1]]);assert.notEqual(contentHash(tampered),want);
const malformed=Buffer.from(variants[0]);malformed.writeUInt32LE(0,zipIndex(malformed).get('.signature.p7s').offset);assert.throws(()=>contentHash(malformed));
const root=fs.mkdtempSync(path.join(os.tmpdir(),'scps-signed-proof-'));try{
 const app=path.join(root,'app'),cache=path.join(root,'cache-outside'),pkg=path.join(cache,'synthetic','1.0.0'),out=path.join(root,'payload'),outApp=path.join(out,'app');fs.mkdirSync(pkg,{recursive:true});fs.mkdirSync(outApp,{recursive:true});
 const packageFile=path.join(pkg,'synthetic.1.0.0.nupkg'),assets=path.join(root,'assets.json'),dll=path.join(outApp,'One.dll');fs.writeFileSync(dll,data);
 fs.writeFileSync(assets,JSON.stringify({libraries:{'Synthetic/1.0.0':{type:'package',path:'synthetic/1.0.0',sha512:want,files:entries.map(e=>e[0])}},packageFolders:{[cache]:{}}}));
 for(const b of variants){fs.writeFileSync(packageFile,b);const proof=prove(out,assets,scanRoot(out,{},true).details);assert.equal(proof['app/One.dll'],hash(data));assert.equal(scanRoot(out,proof).pass,true);}
 fs.writeFileSync(packageFile,tampered);assert.deepEqual(prove(out,assets,scanRoot(out,{},true).details),{});fs.writeFileSync(packageFile,variants[0]);fs.appendFileSync(dll,'tamper');assert.deepEqual(prove(out,assets,scanRoot(out,{},true).details),{});
 const source=fs.readFileSync(path.join(__dirname,'../AutoUpdate404.cs'),'utf8');assert.match(source,/new UriBuilder\("https","example\.invalid"\)\{UserName="user"\}/);assert.doesNotMatch(source,/@example\.invalid/);
 console.log('PASS: unsigned/signed content hashes, signature offsets, compressed records, malformed ZIP, tampered package and DLL, safe fixture.');
}finally{fs.rmSync(root,{recursive:true,force:true});}
