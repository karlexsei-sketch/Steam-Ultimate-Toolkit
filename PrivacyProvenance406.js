'use strict';
// Recognize only byte-identical binaries from packages selected by the current restore.
// No account data is collected, no network requests are made, no binary is modified.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto'),zlib=require('node:zlib');
const sha=(b,algorithm='sha256',encoding='hex')=>crypto.createHash(algorithm).update(b).digest(encoding);
const safeRel=p=>typeof p==='string'&&p.split('/').every(s=>s&&s!=='.'&&s!=='..'&&!/[\\:\x00]/.test(s));
function zipIndex(b){
 let e=-1;for(let i=b.length-22;i>=Math.max(0,b.length-65557);i--)if(b.readUInt32LE(i)===0x06054b50&&i+22+b.readUInt16LE(i+20)===b.length){e=i;break;}
 if(e<0||b.readUInt16LE(e+4)||b.readUInt16LE(e+6))throw Error('Unsupported package ZIP');
 const count=b.readUInt16LE(e+10),len=b.readUInt32LE(e+12),start=b.readUInt32LE(e+16);if(count===65535||start+len!==e || b.readUInt16LE(e+8)!==count)throw Error('Invalid package directory');
 const index=new Map();let o=start;
 for(let i=0;i<count;i++){if(o+46>e||b.readUInt32LE(o)!==0x02014b50)throw Error('Invalid package entry');const n=b.readUInt16LE(o+28),x=b.readUInt16LE(o+30),c=b.readUInt16LE(o+32);if(o+46+n+x+c>e)throw Error('Invalid package entry length');const name=b.toString('utf8',o+46,o+46+n);const entry={central:o,centralSize:46+n+x+c,method:b.readUInt16LE(o+10),flags:b.readUInt16LE(o+8),compressed:b.readUInt32LE(o+20),size:b.readUInt32LE(o+24),offset:b.readUInt32LE(o+42)};if(index.has(name))throw Error('Duplicate package entry');index.set(name,entry);o+=46+n+x+c;}
 if(o!==start+len)throw Error('Invalid package directory length');index.start=start;index.end=e;return index;
}
function entryBytes(b,e){const o=e.offset;if(o+30>b.length||b.readUInt32LE(o)!==0x04034b50||e.flags&1||e.size>256*1024*1024)throw Error('Invalid package entry');const start=o+30+b.readUInt16LE(o+26)+b.readUInt16LE(o+28);if(start+e.compressed>b.length)throw Error('Invalid package bounds');const compressed=b.subarray(start,start+e.compressed);const bytes=e.method===0?compressed:e.method===8?zlib.inflateRawSync(compressed,{maxOutputLength:e.size||1}):null;if(!bytes||bytes.length!==e.size)throw Error('Invalid package content');return bytes;}
// NuGet lock/restore SHA512 hashes the ZIP content with .signature.p7s removed.
// Reconstruct the unsigned bytes, not the CMS certificate data. The restored
// package hash must match exactly; this is not a replacement for NuGet trust checks.
function contentHash(b,index=zipIndex(b)){
 const sig=index.get('.signature.p7s');if(!sig)return sha(b,'sha512','base64');
 const ordered=[...index.entries()].sort((a,c)=>a[1].offset-c[1].offset);
 if(!ordered.length||ordered[0][1].offset!==0||sig.method!==0||sig.flags&9)throw Error('Unsupported signed ZIP layout');
 const h=crypto.createHash('sha512');let offset=0,removed=0;const newOffsets=new Map();
 for(let i=0;i<ordered.length;i++){
  const [name,e]=ordered[i],next=i+1<ordered.length?ordered[i+1][1].offset:index.start;
  if(e.offset+30>next||b.readUInt32LE(e.offset)!==0x04034b50)throw Error('Invalid local header');
  const n=b.readUInt16LE(e.offset+26),x=b.readUInt16LE(e.offset+28),data=e.offset+30+n+x;
  if(data>next||b.toString('utf8',e.offset+30,e.offset+30+n)!==name||data+e.compressed>next)throw Error('Invalid local record');
  const tail=next-data-e.compressed;
  if((e.flags&8)?![12,16].includes(tail):tail!==0)throw Error('Unsupported record boundary');
  if(name==='.signature.p7s'){if(e.size!==e.compressed)throw Error('Invalid signature record');removed=next-e.offset;continue;}
  newOffsets.set(name,offset);h.update(b.subarray(e.offset,next));offset+=next-e.offset;
 }
 if(!removed||offset!==index.start-removed)throw Error('Invalid signed content size');
 let centralSize=0;
 for(const [name,e] of index){if(name==='.signature.p7s')continue;const c=Buffer.from(b.subarray(e.central,e.central+e.centralSize));c.writeUInt32LE(newOffsets.get(name),42);h.update(c);centralSize+=c.length;}
 const end=Buffer.from(b.subarray(index.end));end.writeUInt16LE(index.size-1,8);end.writeUInt16LE(index.size-1,10);end.writeUInt32LE(centralSize,12);end.writeUInt32LE(offset,16);h.update(end);
 return h.digest('base64');
}
function packageRefs(a){const refs=[];
 for(const [id,lib] of Object.entries(a.libraries||{}))if(lib.type==='package'&&safeRel(lib.path)&&typeof lib.sha512==='string')refs.push({id,rel:lib.path,hash:lib.sha512.replace(/^sha512-/i,''),files:lib.files||[]});
 // Runtime packs may be represented as exact downloadDependencies rather than target libraries.
 for(const f of Object.values(a.project?.frameworks||{}))for(const d of f.downloadDependencies||[]){const m=/^\[([^,\]\s]+)(?:,\s*\1)?\]$/.exec(d.version||'');if(!m||!/^Microsoft\.(?:NETCore|WindowsDesktop)\.App\.(?:Runtime|Host)\.win-x64$/i.test(d.name||''))continue;const rel=`${d.name.toLowerCase()}/${m[1].toLowerCase()}`;if(safeRel(rel)&&!refs.some(r=>r.rel===rel))refs.push({id:`${d.name}/${m[1]}`,rel,hash:null,files:null});}
 return refs;
}
function prove(root,assets,details){const a=JSON.parse(fs.readFileSync(assets,'utf8').replace(/^\uFEFF/,'')),refs=packageRefs(a),folders=Object.keys(a.packageFolders||{}),proof={};
 const candidates=details.filter(d=>/^app\/(?:[^/]+\/)*[^/]+\.(dll|exe)$/i.test(d.file)&&!/^SteamCardProfitScanner\./i.test(path.basename(d.file))&&safeRel(d.file)&&d.categories.every(k=>['EMAIL_ADDRESS','PERSONAL_PATH'].includes(k))&&!d.localIdentity).map(d=>({file:d.file,name:path.basename(d.file).toLowerCase(),hash:sha(fs.readFileSync(path.join(root,d.file)))}));
 for(const ref of refs){const pending=candidates.filter(c=>!proof[c.file]&&(!ref.files||ref.files.some(f=>path.posix.basename(f).toLowerCase()===c.name)));if(!pending.length)continue;
 for(const folder of folders){try{const dir=path.resolve(folder,...ref.rel.split('/')),filename=ref.rel.replace('/','.')+'.nupkg',p=path.join(dir,filename);if(!fs.existsSync(p))continue;
 const expected=ref.hash||fs.readFileSync(p+'.sha512','utf8').trim();if(!/^[A-Za-z0-9+/]{86}==$/.test(expected))continue;const b=fs.readFileSync(p);const index=zipIndex(b);if(sha(b,'sha512','base64')!==expected&&contentHash(b,index)!==expected)continue;
 for(const c of pending){for(const [name,e] of index){if(!safeRel(name)||! /^(?:lib|runtimes|native|tools|build|buildTransitive|contentFiles)\//i.test(name)||path.posix.basename(name).toLowerCase()!==c.name)continue;if(sha(entryBytes(b,e))===c.hash){proof[c.file]=c.hash;break;}}}break;
 }catch{/* Unverified package remains blocked. */}}
 }return proof;}
module.exports={prove,zipIndex,entryBytes,packageRefs,contentHash};
