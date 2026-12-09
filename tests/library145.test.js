const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const src = fs.readFileSync(path.join(__dirname, '..', 'LibraryHttp145.cs'), 'utf8');
const script = src.match(/GamesConfigScript\s*=\s*"""([\s\S]*?)""";/)[1];
let passed = 0;
function run(raw) { return JSON.parse(JSON.stringify(vm.runInNewContext(script, {document: {getElementById: id => id === 'gameslist_config' && raw !== undefined ? {getAttribute: () => raw} : null}}))); }
function test(actual, expected) { assert.deepStrictEqual(actual, expected); passed++; }
test(run(undefined),null);
test(run('not json'),null);
test(run('{}'),null);
test(run('{"rgGames":{}}'),null);
test(run('{"rgGames":[]}'),[]);
test(run(JSON.stringify({rgGames:[{appid:42,name:'Игра',token:'not exported'}]})),[{appid:42,name:'Игра'}]);
test(run(JSON.stringify({rgGames:[null,{appID:43,Name:'旧タイトル'}]})),[{appid:43,name:'旧タイトル'}]);
const games = Array.from({length:30000},(_,i)=>({appid:i+1,name:`Game ${i+1}`,ignored:'secret'}));
test(run(JSON.stringify({rgGames:games})),games.map(({appid,name})=>({appid,name})));
console.log(`${passed}/${passed} game configuration extraction tests passed`);
