'use strict';
// Offline release gate. Output is category/count only; no paths or matched values.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const fixtureIds=new Set(['76561197960265728','76561202255233023','76561198000000000','76561198000000001','76561198000000002','76561198000000100','76561198000000101','76561198000000110','76561198000000111']);
const forbiddenDir=/^(?:\.git|\.vs|__pycache__|obj|bin|dist|profiles?|accounts?|diagnostics|cache|WebView2|EBWebView|User Data|sessions?|backups?|inventory|audit-results-.*|global-results-.*)$/i;
const forbiddenFile=/(?:\.(?:db(?:-wal|-shm)?|sqlite3?(?:-wal|-shm)?|log|pdb|cookies?|jsonl|bak|tmp|zip|rar|7z|dmp|pfx|key|pyc|pyo)$|^(?:Cookies|Login Data|Local State|Preferences|loginusers\.vdf|config\.vdf|\.env(?:\..*)?)$)/i;
function findings(text){
 const out=new Set();
 if(/(?:[a-z]:[\\/]+(?:Users|Documents and Settings)[\\/]+[^\\/\r\n\x00"\x27<>:|?*]+[\\/]|(?:^|[\s"'\x00])\/(?:home|Users)\/[^/\r\n\x00"\x27<>:|?*]+\/)/im.test(text))out.add('PERSONAL_PATH');
 for(const m of text.matchAll(/(?<!\d)(?:7656119|7656120)\d{10}(?!\d)/g))if(!fixtureIds.has(m[0]))out.add('STEAM_ID');
 if(/(?:steamLoginSecure|steamMachineAuth\d*|steamRefresh_steam)\s*[=:]\s*["']?[^\s"';]{24,}|eyJ[A-Za-z0-9_-]{12,}\.[A-Za-z0-9_-]{12,}\.[A-Za-z0-9_-]{12,}/i.test(text))out.add('SESSION_SECRET');
 // JSON-escaped paths and URL-encoded secrets can be present in binary resources or metadata.
 if(/(?:[a-z]:%5c(?:Users|Documents%20and%20Settings)%5c[^%\s]+%5c|%2f(?:home|Users)%2f[^%\s]+%2f)/i.test(text))out.add('PERSONAL_PATH');
 for(const m of text.matchAll(/steamcommunity\.com\/id\/([A-Za-z0-9_-]{2,64})(?=[/?#\s"'\x00]|$)/gi))if(!['example','test'].includes(m[1].toLowerCase()))out.add('PROFILE_ALIAS');
 if(/(?:\[U:1:[1-9][0-9]{0,9}\]|\bSTEAM_[0-5]:[01]:[1-9][0-9]{0,9}\b)/.test(text))out.add('STEAM_SHORT_ID');
 if(/(?:[?&]|&amp;)(?:access_token|refresh_token|api_key|sessionid|steamLoginSecure)=[A-Za-z0-9_%+./-]{20,}/i.test(text))out.add('SESSION_SECRET');
 if(/(?:"(?:accountName|loginName|machineName|computerName|userName|email)"\s*:\s*"[^"\r\n\x00]{2,100}")/i.test(text))out.add('IDENTITY_METADATA');
 if(/-----BEGIN (?:RSA |EC |OPENSSH |DSA |ENCRYPTED )?PRIVATE KEY-----|(?:ghp_|github_pat_|gho_)[a-zA-Z0-9_]{24,}/.test(text))out.add('PRIVATE_KEY_OR_TOKEN');
 if(/\b(?:api[_-]?key|access[_-]?token|refresh[_-]?token|password|client[_-]?secret)\s*[=:]\s*["'][A-Za-z0-9_+\/-]{24,}["']/i.test(text))out.add('EMBEDDED_CREDENTIAL');
 // Emails in plaintext source/metadata are not limited to JSON fields. Exact adversarial URL fixtures are not addresses.
 const synthetic=new Set(['steamlvlup.com'+'@evil.example','steamcommunity.com'+'@evil.example','user'+'@store.steampowered.com']);
 for(const m of text.matchAll(/(?<![A-Za-z0-9._%+-])[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)+(?=[^A-Za-z0-9._-]|$)/g))if(!synthetic.has(m[0].toLowerCase())&&/[.][A-Za-z]{2,}$/.test(m[0]))out.add('EMAIL_ADDRESS');
 if(/(?:"(?:personaName|steamAccountName|accountLogin|realName|deviceName|machineId)"\s*:\s*"[^"\r\n\x00]{2,100}")/i.test(text))out.add('IDENTITY_METADATA');
 return out;
}
function localIdentity(text,env=process.env){
 const norm=s=>s.toLowerCase().replace(/%5c|%2f/gi,'/').replace(/\\+/g,'/').replace(/\/+/g,'/');
 const t=norm(text);const profile=norm(env.USERPROFILE||'');
 if(profile.length>5&&t.includes(profile+'/'))return true;
 const user=norm(env.USERNAME||'');if(user.length&&['/users/','/home/','/documents and settings/'].some(p=>t.includes(p+user+'/')))return true;
 return false;
}
function scanRoot(root,proof={},diagnostics=false){
 const counts={},add=k=>counts[k]=(counts[k]||0)+1;let files=0;const details=[];let verifiedMetadata=0;
 if(!fs.lstatSync(root).isDirectory()||fs.lstatSync(root).isSymbolicLink())throw Error('Invalid scan root');
 function walk(dir){for(const entry of fs.readdirSync(dir,{withFileTypes:true})){
  const full=path.join(dir,entry.name);
  if(entry.isSymbolicLink()){add('LINK');continue;}
  if(entry.isDirectory()){for(const k of findings(entry.name))add(k);if(forbiddenDir.test(entry.name)){add('RUNTIME_OR_VCS_DIRECTORY');continue;}walk(full);continue;}
  if(!entry.isFile()){add('UNSUPPORTED_FILE');continue;}
  files++;
  if(forbiddenFile.test(entry.name))add('RUNTIME_OR_PRIVATE_FILE');
  for(const k of findings(entry.name))add(k);
  // Fail closed on unreadable/oversized files; inspect ASCII/UTF-8 and both UTF-16 alignments.
  if(fs.statSync(full).size>256*1024*1024){add('FILE_TOO_LARGE');continue;}
  const buf=fs.readFileSync(full),tags=new Set();
  const texts=[buf.toString('utf8'),buf.toString('utf16le'),buf.subarray(1).toString('utf16le')];
  for(const t of texts)for(const k of findings(t))tags.add(k);
  if(tags.size){
   const relative=path.relative(root,full).split(path.sep).join('/');
   const local=texts.some(t=>localIdentity(t));
   const eligible=/^app\/(?:[^/]+\/)*[^/]+\.(dll|exe)$/i.test(relative)&&!/^SteamCardProfitScanner\./i.test(entry.name)&&!local&&[...tags].every(k=>['PERSONAL_PATH','EMAIL_ADDRESS'].includes(k));
   const digest=crypto.createHash('sha256').update(buf).digest('hex');
   // Exact public copyright contact from SteamRE/SteamKit tag 3.5.0, Git blob 4e5946e8d80f26064e21198fdf7a291fa2937e76.
   // No wildcard exception: only this notice, exact bytes, and the sole EMAIL_ADDRESS finding.
   if(relative==='LICENSES/SteamKit2-3.5.0-THIRD-PARTY.txt'&&digest==='b010160fc5599708e19f8642aa44e92e6afbfb6342914e8b3e19c4fa4556d212'&&!local&&tags.size===1&&tags.has('EMAIL_ADDRESS')){continue;}
   // Exact upstream .NET notice bytes, observed in restored packages; do not exempt modified files or other findings.
   if((relative==='LICENSES/NETCore-10.0.15-THIRD-PARTY-NOTICES.txt'||relative==='LICENSES/System.IO.Hashing-10.0.12-THIRD-PARTY-NOTICES.txt')&&digest==='6d15e10a101c6bfff2ab4429ed061bf76c456fc4b23ad6b03e0d0f8377148a21'&&!local&&tags.size===1&&tags.has('EMAIL_ADDRESS')){continue;}
   if(eligible&&Object.hasOwn(proof,relative)&&proof[relative]===digest){verifiedMetadata++;continue;}
   if(local)tags.add('CURRENT_USER_PATH');
   details.push({file:findings(relative).size||! /^[a-zA-Z0-9_.\/-]+$/.test(relative)?'[redacted filename]':relative,categories:[...tags],localIdentity:local});
   for(const k of tags)add(k);
  }
 }}
 walk(root);return {files,findings:counts,pass:Object.keys(counts).length===0&&files>0,...(diagnostics?{details,verifiedMetadata}:{})};
}
if(require.main===module){try{
 if(process.argv[2]==='--prove'){const root=process.argv[3],assets=process.argv[4];const r=scanRoot(root,{},true);const proof=require('./PrivacyProvenance406').prove(root,assets,r.details);console.log(Buffer.from(JSON.stringify(proof)).toString('base64'));}
 else{const proof=process.argv[3]?JSON.parse(Buffer.from(process.argv[3],'base64').toString('utf8')):{};const r=scanRoot(process.argv[2],proof,true);console.log(JSON.stringify(r));process.exitCode=r.pass?0:1;}
 }catch{console.error('PRIVACY_SCAN_FAILED');process.exitCode=1;}}
module.exports={findings,scanRoot,localIdentity};
