// Execute the actual guest detection JavaScript; synthetic DOM, no real accounts.
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),assert=require('node:assert/strict');
const source=fs.readFileSync(path.join(__dirname,'..','SteamIdentity142.cs'),'utf8');
const script=source.match(/internal const string GuestScript154 = """\s*([\s\S]*?)\s*""";/)[1];
function test({host='steamcommunity.com',protocol='https:',pathname='/market/',globals={},config=null,login=false}={}){
 return vm.runInNewContext(script,{location:{hostname:host,protocol,pathname},document:{getElementById:()=>config===null?null:{getAttribute:()=>JSON.stringify(config)},querySelector:()=>login?{}:null},...globals},{timeout:1000});
}
const cases=[
 ['market without globals',{},false],['store account',{host:'store.steampowered.com',pathname:'/account/'},false],['community login',{pathname:'/login/home/'},true],['store login',{host:'store.steampowered.com',pathname:'/login/'},true],['zero account',{globals:{g_AccountID:0}},true],['string zero account',{globals:{g_AccountID:'0'}},true],['false SteamID',{globals:{g_steamID:false}},true],['explicit config logout',{config:{logged_in:false}},true],['login link',{login:true},true],['foreign hostname',{host:'steamcommunity.com.example.org'},true],['insecure HTTP',{protocol:'http:'},true],['signed-in config',{config:{logged_in:true}},false]
];
for(const [name,input,result] of cases)assert.equal(test(input),result,name);
console.log(`PASS: ${cases.length}/${cases.length} guest detection DOM fixtures`);
