const assert=require('node:assert/strict');
const fs=require('node:fs');const vm=require('node:vm');const path=require('node:path');
const script=fs.readFileSync(path.join(__dirname,'../Ledger310.cs'),'utf8').match(/internal const string Script="""\r?\n([\s\S]*?)\r?\n""";/)[1];
const item={'.wht_date':['1 Dec'],'.wht_items':['Game'],'.wht_type':['Purchase'],'.wht_total':['$1.00']};
const row=fields=>({querySelectorAll:s=>(fields[s]||[]).map(innerText=>({innerText}))});
function run(rows,loc={protocol:'https:',host:'store.steampowered.com',pathname:'/account/history/'},table=true){return JSON.parse(JSON.stringify(vm.runInNewContext(script,{location:loc,document:{querySelector:()=>table?{querySelectorAll:()=>rows.map(row)}:null}})));}
assert.deepEqual(run([item]),{Rows:[{Date:'1 Dec',Items:'Game',Type:'Purchase',Total:'$1.00'}],Truncated:false});
assert.equal(run([item],{protocol:'https:',host:'evil.example',pathname:'/account/history/'}),null);
assert.equal(run([item],{protocol:'http:',host:'store.steampowered.com',pathname:'/account/history/'}),null);
assert.equal(run([item],{protocol:'https:',host:'store.steampowered.com',pathname:'/account/'}),null);
assert.equal(run([item],undefined,false),null);
assert.deepEqual(run([{...item,'.wht_total':[]}]),{Rows:[],Truncated:true});
assert.deepEqual(run([{...item,'.wht_total':['1','2']}]),{Rows:[],Truncated:true});
assert.deepEqual(run([{...item,'.wht_items':['x'.repeat(4001)]}]),{Rows:[],Truncated:true});
assert.equal(run(Array(1001).fill(item)).Rows.length,1000);
assert.equal(run(Array(1001).fill(item)).Truncated,true);
assert.deepEqual(run([]),{Rows:[],Truncated:false});
console.log('PASS: 11/11 purchase evidence synthetic DOM assertions');
