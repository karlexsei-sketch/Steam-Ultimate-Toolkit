// Local acceptance journal. Never infers PASS from smoke tests.
'use strict';
const fs=require('node:fs'),path=require('node:path'),readline=require('node:readline/promises');
const assert=require('node:assert/strict');
const states=['NOT_TESTED','PASS','PARTIAL','FAIL','BLOCKED'];
function csvParse(input){
  input=input.replace(/^\uFEFF/,'');let rows=[],row=[],cell='',quote=false;
  for(let i=0;i<input.length;i++){
    let c=input[i];
    if(quote){if(c==='"'){if(input[i+1]==='"'){cell+='"';i++;}else quote=false;}else cell+=c;}
    else if(c==='"'&&cell==='')quote=true;
    else if(c===';'){row.push(cell);cell='';}
    else if(c==='\n'){row.push(cell.replace(/\r$/,''));rows.push(row);row=[];cell='';}
    else cell+=c;
  }
  if(quote)throw Error('Unclosed CSV quote');
  if(row.length||cell){row.push(cell.replace(/\r$/,''));rows.push(row);}
  return rows;
}
const csvWrite=rows=>'\uFEFF'+rows.map(row=>row.map(x=>'"'+String(x).replace(/"/g,'""')+'"').join(';')).join('\r\n')+'\r\n';
function template(s){
  const rows=csvParse(s),h=rows.shift();
  if(h.length!==6||rows.length!==82||new Set(rows.map(r=>r[0])).size!==82||rows.some(r=>r.length!==6||!/^[AB]\d{2}$/.test(r[0])||r[3]!=='NOT_TESTED'))throw Error('Invalid baseline checklist');
  return {h,rows};
}
function record(db,id,status,evidence,comment=''){
  if(!Object.hasOwn(db.results,id)||!states.includes(status))throw Error('Invalid ID or status');
  evidence=evidence.trim();comment=comment.trim();
  if((status!=='NOT_TESTED'&&!evidence)||evidence.length>2000||comment.length>2000||/[\r\n]/.test(evidence+comment))throw Error('Provide short sanitized evidence for every tested status');
  if(/(?:\b7656\d{13}\b|steamLoginSecure|sessionid\s*=|api[_ -]?key\s*[:=])/i.test(evidence+' '+comment))throw Error('Remove private identifiers or secrets');
  db.results[id]={status,evidence,comment,at:new Date().toISOString()};
}
function load(file,release,rows){
  const results=Object.fromEntries(rows.map(r=>[r[0],{status:'NOT_TESTED',evidence:'',comment:'',at:null}]));
  if(!fs.existsSync(file))return {release,results};
  const db=JSON.parse(fs.readFileSync(file,'utf8'));
  if(db.release!==release||!db.results||Object.keys(db.results).length!==82||Object.keys(results).some(k=>!Object.hasOwn(db.results,k)))throw Error('Journal release or checklist mismatch');
  for(const k of Object.keys(results)){const r=db.results[k];if(!r||!states.includes(r.status)||typeof r.evidence!=='string'||typeof r.comment!=='string'||(r.status!=='NOT_TESTED'&&!r.evidence.trim()))throw Error('Invalid journal entry '+k);}
  return db;
}
function summary(db){return Object.fromEntries(states.map(s=>[s,Object.values(db.results).filter(r=>r.status===s).length]));}
function save(file,db,base){
  const temp=file+'.'+process.pid+'.tmp';
  fs.writeFileSync(temp,JSON.stringify(db,null,2),{flag:'wx'});
  try{fs.renameSync(temp,file);}finally{if(fs.existsSync(temp))fs.unlinkSync(temp);}
  const csv=file.replace(/\.json$/,'.csv');
  const safe=x=>/^[\s]*[=+\-@]/.test(x)?"'"+x:x;
  fs.writeFileSync(csv,csvWrite([base.h,...base.rows.map(r=>{let a=db.results[r[0]];return [...r.slice(0,3),a.status,safe(a.evidence),safe(a.comment)];})]),'utf8');
}
function currentRelease(){
  const xml=fs.readFileSync(path.join(__dirname,'SteamCardProfitScanner.csproj'),'utf8');
  const versions=[...xml.matchAll(/<InformationalVersion>([0-9]+\.[0-9]+\.[0-9]+(?:-RC[1-9][0-9]*)?)<\/InformationalVersion>/g)];
  if(versions.length!==1)throw Error('Missing or ambiguous release version');
  return versions[0][1];
}
async function main(){
  const base=template(fs.readFileSync(path.join(__dirname,'ACCEPTANCE_RESULTS_V390.csv'),'utf8'));
  const release=currentRelease(),file=path.resolve('acceptance-'+release+'.json'),lock=file+'.lock';
  if(process.argv.includes('--summary')){console.log(summary(load(file,release,base.rows)));return;}
  let fd=fs.openSync(lock,'wx');const rl=readline.createInterface({input:process.stdin,output:process.stdout});
  try{
    const db=load(file,release,base.rows);
    console.log('Приёмка '+release+'. Не вводите SteamID, ключи, cookies или историю сделок.');
    console.log('ID: '+base.rows.map(r=>r[0]).join(' '));console.log(summary(db));
    while(true){
      const id=(await rl.question('ID требования (Enter = выход): ')).trim().toUpperCase();if(!id)break;
      const row=base.rows.find(r=>r[0]===id);if(!row){console.log('Неизвестный ID');continue;}
      console.log(row[1]+'\n'+row[2]);console.log(db.results[id]);
      const status=(await rl.question('PASS / PARTIAL / FAIL / BLOCKED / NOT_TESTED: ')).trim().toUpperCase();
      if(!states.includes(status)){console.log('Запись не изменена');continue;}
      const evidence=await rl.question('Обезличенное доказательство (что проверено и результат): ');
      const comment=await rl.question('Комментарий: ');
      try{record(db,id,status,evidence,comment);save(file,db,base);console.log(summary(db));}catch(e){console.log('Ошибка: '+e.message);}
    }
    console.log('Журнал: '+file);
  }finally{rl.close();fs.closeSync(fd);fs.unlinkSync(lock);}
}
module.exports={csvParse,csvWrite,template,record,load,summary,currentRelease};
if(require.main===module)main().catch(e=>{console.error(e.message);process.exitCode=1;});
