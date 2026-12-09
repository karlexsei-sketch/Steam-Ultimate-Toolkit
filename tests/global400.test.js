const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const a=read('SteamAutomation111.cs'),lib=a.split('OwnedStore400(CoreWebView2')[1].split('internal static bool Page')[0];
assert.match(lib,/Probe154\(c,"store.steampowered.com",ct\)/);assert.equal((lib.match(/CookieIdentity154/g)||[]).length,2);assert.match(lib,/ParseStoreExport/);assert.match(lib,/c.Source!=source/);assert.match(a,/if\(preferStore&&!namesOnly&&fresh==null/);assert.match(a,/fresh=storeGames;storeVerified=true;sourceWarning=null/);
assert.match(read('Program.cs'),/Browser111.OwnedStore400/);assert.match(read('Navigation140.cs'),/NavButton141\("Market PRO"/);assert.match(read('Pro150.cs'),/RefreshGames111\(refreshPicker400/);
const g=read('GlobalAudit400.cs');assert.match(g,/if\(!Audit301.Active\)/);assert.match(g,/Enumerable.Range\(1,30000\)/);assert.match(g,/InventoryFor152\(parser,id!,ct,true\)/);assert.match(g,/book.Top.Currency!=currency/);assert.match(g,/NOT_TESTED/);assert.match(read('Global-Acceptance.ps1'),/all82Accepted=\$false/);console.log('15 source wiring assertions; C# runtime not executed');
