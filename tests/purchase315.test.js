const assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm'),path=require('node:path');
const script=fs.readFileSync(path.join(__dirname,'../Ledger310.cs'),'utf8').match(/internal const string Script="""\r?\n([\s\S]*?)\r?\n""";/)[1];
function run(items=[],other=[]){
 const links=arr=>arr.map(h=>({getAttribute:()=>h}));
 const values={'.wht_date':'1 Dec','.wht_items':'Game','.wht_type':'Purchase','.wht_total':'$1.00'};
 const row={querySelectorAll:s=>s==='a[href]'?links(other):values[s]?[{innerText:values[s],querySelectorAll:()=>links(s==='.wht_items'?items:[])}]:[]};
 return JSON.parse(JSON.stringify(vm.runInNewContext(script,{URL,location:{protocol:'https:',host:'store.steampowered.com',pathname:'/account/history/',href:'https://store.steampowered.com/account/history/'},document:{querySelector:()=>({querySelectorAll:()=>[row]})}})));
}
const base='https://store.steampowered.com/app/';const ids=(...links)=>run(links).Rows[0].AppIds;
assert.deepEqual(ids(base+'42/Game/'),[42]);
assert.deepEqual(ids(base+'730/',base+'42/',base+'42/'),[42,730]);
assert.deepEqual(ids('/app/42/'),[42]);
assert.equal(ids('http://store.steampowered.com/app/42/'),undefined);
assert.equal(ids('https://store.steampowered.com.evil.example/app/42/'),undefined);
assert.equal(ids('https://store.steampowered.com:444/app/42/'),undefined);
assert.equal(ids('https://user@store.steampowered.com/app/42/'),undefined);
assert.equal(ids('https://steamcommunity.com/app/42/'),undefined);
assert.equal(ids(base+'42wrong'),undefined);
assert.equal(ids(base+'0'),undefined);
assert.equal(ids(base+'2147483648'),undefined);
assert.equal(ids('https://store.steampowered.com/sub/42/'),undefined);
assert.equal(run([], [base+'42/']).Rows[0].AppIds,undefined);
assert.equal(run(Array(101).fill(base+'42/')).Truncated,true);
assert.equal(run(Array(101).fill(base+'42/')).Rows[0].AppIds,undefined);
console.log('PASS: 15/15 purchase AppID hint synthetic DOM assertions');
