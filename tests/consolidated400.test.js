const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
assert.match(read('Program.cs'),/LibraryData400.MergeTitles/);
assert.match(read('SteamAutomation111.cs'),/LibraryData400.MergeTitles/);
assert.match(read('WalletCapture390.cs'),/g_rgWalletInfo\?\.wallet_currency/);
assert.match(read('WalletCapture390.cs'),/explicitCurrency!=null&&currencies\[0\]!=explicitCurrency/);
const metadata=read('Pro150.cs');assert.match(metadata,/LibraryMetadata401.Pending/);assert.match(metadata,/Task.Delay\(4000,token\)/);assert.match(metadata,/catch\(MetadataUnavailable400\)/);assert.match(metadata,/SteamLimits121.ThrowIfBlocked\("store.steampowered.com"\)/);
const g=read('GlobalAudit400.cs');assert.match(g,/Backup240.VerifyLatest400/);assert.match(g,/VerifyReports\(ledgerPath,ct\)/);assert.match(g,/rows.SequenceEqual\(decoded\)/);
assert.match(read('Backup240.cs'),/if\(\+\+checkedVersions>=8\)/);
