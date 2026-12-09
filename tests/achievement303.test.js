const assert=require('node:assert/strict');
const fs=require('node:fs');
const vm=require('node:vm');
const path=require('node:path');
const source=fs.readFileSync(path.join(__dirname,'../Achievement303.cs'),'utf8');
const literal=source.match(/using var proof=await Browser111\.Read\(c,("(?:[^"\\]|\\.)*"),ct\);/)[1];
const proof=JSON.parse(literal);
function run(window,links){return JSON.parse(JSON.stringify(vm.runInNewContext(proof,{window,document:{querySelectorAll:()=>links.map(href=>({href}))},location:{href:'https://steamcommunity.com/id/example/stats/test/'},URL})));}
assert.deepEqual(run({g_nAppID:1091500},[]),['1091500']);
assert.deepEqual(run({},['https://store.steampowered.com/app/1091500/Cyberpunk/']),['1091500']);
assert.deepEqual(run({g_nAppID:'1091500'},['https://store.steampowered.com/app/1091500/']),['1091500']);
assert.deepEqual(run({},['https://store.steampowered.com.evil.example/app/1091500/']),[]);
assert.deepEqual(run({},['http://store.steampowered.com/app/1091500/']),[]);
assert.deepEqual(run({g_nAppID:42},['https://store.steampowered.com/app/1091500/']),['42','1091500']);
assert.deepEqual(run({},[]),[]);
console.log('PASS: 7/7 achievement AppID proof fixtures (synthetic DOM)');
