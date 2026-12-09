// Fixtures execute the actual JavaScript embedded in SteamIdentity142.cs.
// No cookies, credentials, network requests or real Steam account are used.
const fs=require('node:fs'), path=require('node:path'), vm=require('node:vm'), assert=require('node:assert/strict');
const source=fs.readFileSync(path.join(__dirname,'..','SteamIdentity142.cs'),'utf8');
const script=source.match(/internal const string Script = """\s*([\s\S]*?)\s*""";/)[1];
const header=source.match(/internal const string HeaderScript = """\s*([\s\S]*?)\s*""";/)[1];
const id='76561198000000000',other='76561198000000001';
const ok={status:'ok',id}, missing={status:'missing',id:''}, conflict={status:'conflict',id:''};
function run(code,{globals={},links=[],signed=false,login=false,user=null,hostname='steamcommunity.com',protocol='https:',pathname='/market/'}={}){
 const location={hostname,protocol,pathname,href:`${protocol}//${hostname}${pathname}`};
 const document={getElementById:k=>k==='application_config'&&user!==null?{getAttribute:()=>JSON.stringify(user)}:null,querySelectorAll:()=>links.map(href=>({href})),querySelector:s=>s.includes('#login_form')?(login?{}:null):(signed?{}:null)};
 return JSON.parse(JSON.stringify(vm.runInNewContext(code,{URL,location,document,...globals},{timeout:1000})));
}
const identityCases=[
 ['own header profile link', {links:[`https://steamcommunity.com/profiles/${id}/`]},ok],
 ['foreign hostname rejected',{links:[`https://example.com/profiles/${id}/`]},missing],
 ['other account stays other',{links:[`https://steamcommunity.com/profiles/${other}/`]}, {status:'ok',id:other}],
 ['header conflicts with global',{globals:{g_steamID:id},links:[`https://steamcommunity.com/profiles/${other}/`]},conflict],
 ['explicit guest and stale header',{globals:{g_AccountID:0},links:[`https://steamcommunity.com/profiles/${id}/`]},conflict],
 ['non-profile link not accepted',{links:[`https://steamcommunity.com/profiles/${id}/games`]},missing],
 ['profile owner data not accepted',{globals:{g_rgProfileData:{steamid:id}}},missing]
];
const headerCases=[
 ['signed-in header',{signed:true},true], ['no signed-in header',{},false], ['login form',{signed:true,login:true},false], ['login path',{signed:true,pathname:'/login/home/'},false], ['zero AccountID',{signed:true,globals:{g_AccountID:0}},false], ['logged-out steamID',{signed:true,globals:{g_steamID:false}},false], ['numeric zero SteamID',{signed:true,globals:{g_steamID:0}},false], ['logged-out user config',{signed:true,user:{logged_in:false}},false], ['store header',{signed:true,hostname:'store.steampowered.com'},true], ['non-Steam host',{signed:true,hostname:'example.com'},false], ['insecure origin',{signed:true,protocol:'http:'},false]
];
for(const [name,input,expected] of identityCases)assert.deepEqual(run(script,input),expected,name);
for(const [name,input,expected] of headerCases)assert.equal(run(header,input),expected,name);
console.log(`PASS: ${identityCases.length+headerCases.length}/${identityCases.length+headerCases.length} shared-session DOM fixtures`);
