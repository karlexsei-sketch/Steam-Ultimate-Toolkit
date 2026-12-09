const assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm'),path=require('node:path');
const script=fs.readFileSync(path.join(__dirname,'../Ledger310.cs'),'utf8').match(/internal const string Script="""\r?\n([\s\S]*?)\r?\n""";/)[1];
function run(hrefs=[],onclick=''){
 const item={'.wht_date':'1 Dec','.wht_items':'Game','.wht_type':'Purchase','.wht_total':'$1.00'};
 const r={getAttribute:n=>n==='onclick'?onclick:'',querySelectorAll:s=>s==='a[href]'?hrefs.map(h=>({getAttribute:()=>h})):item[s]?[{innerText:item[s]}]:[]};
 const result=vm.runInNewContext(script,{URL,location:{protocol:'https:',host:'store.steampowered.com',pathname:'/account/history/',href:'https://store.steampowered.com/account/history/'},document:{querySelector:()=>({querySelectorAll:()=>[r]})}});
 return result.Rows[0].TransactionId;
}
const url='https://help.steampowered.com/en/wizard/HelpWithTransaction?transid=1234567890123456789';
assert.equal(run([url]),'1234567890123456789');
assert.equal(run([],`location.href='${url}'`),'1234567890123456789');
assert.equal(run([url,url]),'1234567890123456789');
assert.equal(run([url,url.replace('1234567890123456789','2')]),undefined);
assert.equal(run([url+'&transid=2']),undefined);
assert.equal(run([url.replace('help.steampowered.com','evil.example')]),undefined);
assert.equal(run([url.replace('https:','http:')]),undefined);
assert.equal(run([url.replace('HelpWithTransaction','Other')]),undefined);
assert.equal(run([url.replace('1234567890123456789','0')]),undefined);
assert.equal(run([url.replace('1234567890123456789','123456789012345678901')]),undefined);
assert.equal(run([],`console.log('ignored')`),undefined);
assert.equal(run(['/account/receipt?transid=25']),'25');
console.log('PASS: 12/12 optional receipt ID synthetic DOM assertions');
