// Run with Node.js: node tests/identity142.test.js
// Exercises the actual embedded identity script, no Steam login or network.
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const source = fs.readFileSync(path.join(__dirname, '..', 'SteamIdentity142.cs'), 'utf8');
const script = source.match(/internal const string Script = """\s*([\s\S]*?)\s*""";/)[1];
const base = 76561197960265728n;
const id = String(base + 123456789n), other = String(base + 123456790n);
const ok = { status: 'ok', id }, missing = { status:'missing', id:'' }, conflict = { status:'conflict', id:'' };
const cases = [
  ['community SteamID64', {g_steamID:id}, null, ok],
  ['store AccountID numeric', {g_AccountID:123456789}, null, ok],
  ['store AccountID string', {g_AccountID:'123456789'}, null, ok],
  ['store data-userinfo', {}, {steamid:id,logged_in:true}, ok],
  ['store accountid data-userinfo', {}, {accountid:123456789}, ok],
  ['consistent sources', {g_steamID:id,g_AccountID:123456789}, {steamid:id,logged_in:true}, ok],
  ['conflicting IDs', {g_steamID:id,g_AccountID:123456790}, null, conflict],
  ['conflicting data-userinfo', {g_steamID:id}, {steamid:other}, conflict],
  ['guest', {g_AccountID:0}, null, missing],
  ['explicit logged out', {}, {logged_in:false}, missing],
  ['stale ID in guest page', {g_AccountID:0,g_steamID:id}, null, conflict],
  ['profile owner is not logged-in identity', {g_rgProfileData:{steamid:id}}, null, missing],
  ['unsafe numeric SteamID64', {g_steamID:Number(id)}, null, missing],
  ['invalid account ID', {g_AccountID:4294967296}, null, missing],
  ['wrong account must remain actual', {g_steamID:other}, null, {status:'ok',id:other}],
  ['external hostname rejected', {g_steamID:id}, null, missing, 'steamcommunity.com.example.org'],
  ['HTTP rejected', {g_steamID:id}, null, missing, 'steamcommunity.com', 'http:'],
  ['max unsigned account ID', {g_AccountID:4294967295}, null, {status:'ok',id:String(base+4294967295n)}],
  ['numeric guest SteamID conflicts with stale account',{g_steamID:0,g_AccountID:123456789},null,conflict],
  ['false guest SteamID conflicts with stale account',{g_steamID:false,g_AccountID:123456789},null,conflict],
  ['string zero guest SteamID conflicts with stale account',{g_steamID:'0',g_AccountID:123456789},null,conflict],
  ['login path with stale ID',{g_steamID:id},null,conflict,'steamcommunity.com','https:','/login/home/'],
  ['login path with no ID',{},null,missing,'steamcommunity.com','https:','/login/'],
  ['malformed user config ignored', {}, 'bad-json', missing],
];
for (const [name,globals,user,expected,hostname='steamcommunity.com',protocol='https:',pathname='/market/'] of cases) {
  const env = { ...globals, location:{hostname,protocol,pathname}, document:{getElementById:key=>key==='application_config'&&user!==null?{getAttribute:attr=>attr==='data-userinfo'?(typeof user==='string'?user:JSON.stringify(user)):null}:null} };
  const actual = JSON.parse(JSON.stringify(vm.runInNewContext(script, env, {timeout:1000})));
  assert.deepEqual(actual,expected,name);
}
console.log(`PASS: ${cases.length}/${cases.length} identity script fixtures`);
