'use strict';
// Read-only, private repository audit. Never emit raw content, author names, paths or secrets.
const {spawn,spawnSync}=require('node:child_process');
const fs=require('node:fs');
const {findings}=require('./PrivacyScan400');
const MAX=64*1024*1024;
const oid=/^[a-f0-9]{40,64}$/;
function git(args,input){
 const r=spawnSync('git',args,{input,maxBuffer:MAX,encoding:'utf8',windowsHide:true});
 if(r.error||r.status!==0)throw Error('Git enumeration failed');
 return r.stdout;
}
function inspect(bytes){
 const tags=new Set();
 for(const t of [bytes.toString('utf8'),bytes.toString('utf16le'),bytes.subarray(1).toString('utf16le')])
  for(const k of findings(t))tags.add(k);
 return [...tags].sort();
}
function classify(bytes,type){
 const all=inspect(bytes);
 if(type!=='commit'&&type!=='tag')return {categories:all,emailLocations:all.includes('EMAIL_ADDRESS')?['FILE_CONTENT']:[]};
 const text=bytes.toString('utf8'),boundary=text.indexOf('\n\n');
 if(boundary<0)return {categories:all,emailLocations:all.includes('EMAIL_ADDRESS')?['UNPARSED_METADATA']:[]};
 const addresses=[],other=[];
 for(const line of text.slice(0,boundary).split('\n')){
  const m=/^(?:author|committer|tagger) .* <([^<>\r\n]+)> \d+ [+-]\d{4}$/.exec(line);
  if(m)addresses.push(m[1]);else other.push(line);
 }
 const locations=new Set();
 for(const address of addresses)if(findings(address).has('EMAIL_ADDRESS'))locations.add(/@(?:users\.noreply\.github\.com|noreply\.github\.com)$/i.test(address)?'GITHUB_NOREPLY_IDENTITY':'OTHER_GIT_IDENTITY');
 if(inspect(Buffer.from(other.join('\n'))).includes('EMAIL_ADDRESS'))locations.add('OTHER_HEADER');
 if(inspect(Buffer.from(text.slice(boundary+2))).includes('EMAIL_ADDRESS'))locations.add('COMMIT_OR_TAG_MESSAGE');
 if(all.includes('EMAIL_ADDRESS')&&!locations.size)locations.add('UNPARSED_METADATA');
 return {categories:all,emailLocations:[...locations].sort()};
}
async function run(output){
 if(git(['rev-parse','--is-shallow-repository']).trim()!=='false')throw Error('Shallow checkout');
 const ids=[...new Set(git(['rev-list','--objects','--all','--no-object-names']).trim().split(/\r?\n/).filter(Boolean))];
 if(!ids.length||ids.some(x=>!oid.test(x)))throw Error('Invalid object list');
 const info=git(['cat-file','--batch-check=%(objectname) %(objecttype) %(objectsize)'],ids.join('\n')+'\n').trim().split(/\r?\n/).map(line=>{
  const [id,type,size]=line.split(' ');if(!oid.test(id)||!['commit','tree','blob','tag'].includes(type)||!/^\d+$/.test(size))throw Error('Invalid object metadata');
  return {id,type,size:Number(size)};
 });
 if(info.length!==ids.length||info.some((x,i)=>x.id!==ids[i]||!Number.isSafeInteger(x.size)))throw Error('Incomplete object enumeration');
 const report={schema:1,scope:'Fetched reachable Git objects only; image pixels and compressed content require separate review',objects:info.length,scanned:0,oversized:0,visualOrArchiveObjects:0,findings:[],pathCategories:{},status:'REVIEW_REQUIRED'};
 const paths=git(['log','--all','--format=','--name-only','--no-renames','-z']).split('\0');
 for(const name of new Set(paths.map(x=>x.replace(/^\n+/,'')).filter(Boolean))){
  for(const category of findings(name))report.pathCategories[category]=(report.pathCategories[category]||0)+1;
  if(/(?:^|\/)(?:\.env(?:\.[^/]*)?|Cookies|Login Data|Local State|loginusers\.vdf|config\.vdf|[^/]+\.(?:pfx|key|sqlite3?|db|log|dmp|bak|zip|7z|rar))$/i.test(name))
   report.pathCategories.RUNTIME_OR_PRIVATE_FILE=(report.pathCategories.RUNTIME_OR_PRIVATE_FILE||0)+1;
  if(/\.(?:png|jpe?g|webp|gif|bmp|ico|pdf|zip|7z|rar|gz|exe|dll|docx|xlsx)$/i.test(name))report.visualOrArchiveObjects++;
 }
 const selected=info.filter(x=>x.type!=='tree'&&x.size<=MAX);
 report.oversized=info.filter(x=>x.type!=='tree'&&x.size>MAX).length;
 const child=spawn('git',['cat-file','--batch'],{stdio:['pipe','pipe','ignore'],windowsHide:true});
 const done=new Promise((resolve,reject)=>{child.once('error',reject);child.once('close',code=>code===0?resolve():reject(Error('Git batch failed')));});
 // Attach rejection handlers before sending input; no raw stderr.
 done.catch(()=>{});
 child.stdin.on('error',()=>{});
 child.stdin.end(selected.map(x=>x.id).join('\n')+'\n');
 let buffer=Buffer.alloc(0),index=0,expected=null;
 for await(const chunk of child.stdout){
  buffer=Buffer.concat([buffer,chunk]);
  while(true){
   if(!expected){
    const nl=buffer.indexOf(10);if(nl<0)break;
    const header=buffer.subarray(0,nl).toString('ascii');buffer=buffer.subarray(nl+1);
    const x=selected[index];if(!x||header!==x.id+' '+x.type+' '+x.size)throw Error('Object header mismatch');
    expected=x;
   }
   if(buffer.length<expected.size+1)break;
   if(buffer[expected.size]!==10)throw Error('Invalid object terminator');
   const result=classify(buffer.subarray(0,expected.size),expected.type);
   if(result.categories.length)report.findings.push({object:expected.id,type:expected.type,...result});
   buffer=buffer.subarray(expected.size+1);expected=null;index++;report.scanned++;
  }
 }
 await done;
 if(index!==selected.length||expected||buffer.length)throw Error('Truncated object stream');
 const counts={};for(const row of report.findings)for(const category of row.categories)counts[category]=(counts[category]||0)+1;
 report.counts=counts;
 const emailLocations={},emailObjectTypes={};
 for(const row of report.findings){
  if(!row.categories.includes('EMAIL_ADDRESS'))continue;
  emailObjectTypes[row.type]=(emailObjectTypes[row.type]||0)+1;
  for(const location of row.emailLocations)emailLocations[location]=(emailLocations[location]||0)+1;
 }
 report.emailLocations=emailLocations;report.emailObjectTypes=emailObjectTypes;
 report.status=report.findings.length||Object.keys(report.pathCategories).length||report.oversized||report.visualOrArchiveObjects?'REVIEW_REQUIRED':'NO_PATTERN_MATCHES';
 fs.writeFileSync(output,JSON.stringify(report,null,2),{flag:'wx'});
 console.log(JSON.stringify({status:report.status,objects:report.objects,scanned:report.scanned,oversized:report.oversized,visualOrArchivePaths:report.visualOrArchiveObjects,categories:counts,emailLocations,emailObjectTypes,pathCategories:report.pathCategories}));
}
if(require.main===module)run(process.argv[2]).catch(()=>{console.error('HISTORY_AUDIT_INCOMPLETE');process.exitCode=1;});
module.exports={inspect,classify};
