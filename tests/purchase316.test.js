const assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm'),path=require('node:path');
const script=fs.readFileSync(path.join(__dirname,'../Ledger310.cs'),'utf8').match(/internal const string Script="""\r?\n([\s\S]*?)\r?\n""";/)[1];
function run(links,handler=''){
 const item={'.wht_date':'1 Dec','.wht_items':'Game','.wht_type':'Purchase','.wht_total':'$1.00'};
 const row={getAttribute:n=>n==='onclick'?handler:'',querySelectorAll:s=>s==='a[href]'?links.map(h=>({getAttribute:()=>h})):item[s]?[{innerText:item[s]}]:[]};
 return JSON.parse(JSON.stringify(vm.runInNewContext(script,{URL,location:{protocol:'https:',host:'store.steampowered.com',pathname:'/account/history/',href:'https://store.steampowered.com/account/history/'},document:{querySelector:()=>({querySelectorAll:()=>[row]})}})));
}
const u='https://help.steampowered.com/en/wizard/HelpWithTransaction?transid=';const a=u+'1234567890123456789';
const checks=[
()=>assert.equal(run([a]).Rows[0].TransactionId,'1234567890123456789'),
()=>assert.equal(run([a]).Truncated,false),
()=>assert.equal(run(Array(30).fill(a)).Rows[0].TransactionId,'1234567890123456789'),
()=>assert.equal(run(Array(31).fill(a)).Rows[0].TransactionId,undefined),
()=>assert.equal(run(Array(31).fill(a)).Truncated,true),
()=>assert.equal(run([...Array(30).fill(a),u+'2']).Rows[0].TransactionId,undefined),
()=>assert.equal(run([a,u+'2']).Truncated,true),
()=>assert.equal(run([a,u+'bad']).Rows[0].TransactionId,undefined),
()=>assert.equal(run([a,u+'bad']).Truncated,true),
()=>assert.equal(run([a,a+'&transid=2']).Truncated,true),
()=>assert.equal(run([a],`location.href='${u}2'`).Rows[0].TransactionId,undefined),
()=>assert.equal(run([]).Truncated,false),
()=>assert.equal(run([a.replace('HelpWithTransaction','Other')]).Truncated,false),
()=>assert.equal(run([a,u+'0']).Rows[0].TransactionId,undefined),
()=>assert.equal(run([a]).Rows.length,1),
];for(const check of checks)check();console.log(`PASS: ${checks.length}/${checks.length} receipt completeness synthetic DOM assertions`);
