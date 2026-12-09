const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const root = path.join(__dirname, '..');
const read = name => fs.readFileSync(path.join(root, name), 'utf8');
const release = read('SteamCardProfitScanner.csproj').match(/<InformationalVersion>([^<]+)<\/InformationalVersion>/)?.[1];
const checks = [
  () => assert.match(read('Analytics120.cs'), /File\.Exists\(System\.IO\.Path\.Combine\(LocalState\.Folder,WatchFile120\)\)/),
  () => {
    // Guard the known class of namespace collision in files importing both types.
    // This is a conservative source check, not a C# compiler.
    const globalImports = read('GlobalUsings.cs');
    for (const name of fs.readdirSync(root).filter(n => n.endsWith('.cs'))) {
      const source = read(name), imports = globalImports + '\n' + source;
      if (!/^\s*(?:global\s+)?using\s+System\.IO\s*;/m.test(imports) || !/^\s*(?:global\s+)?using\s+System\.Windows\.Shapes\s*;/m.test(imports)) continue;
      assert.doesNotMatch(source, /(?<![\w.])Path\s*\./, `${name}: qualify filesystem Path`);
      assert.doesNotMatch(source, /\bnew\s+Path\b/, `${name}: qualify shape Path`);
    }
  },
  () => assert.match(release ?? '', /^\d+\.\d+\.\d+-RC[1-9]\d*$/),
  () => assert.match(read('AuditTray307.cs'), /AssemblyInformationalVersionAttribute/ ),
  () => assert.ok(read('Audit-Windows.ps1').includes("release=[string]$release")),
  () => assert.ok(read('Audit-Windows.ps1').includes('markerData.release -ne $release'))
];
for (const check of checks) check();
console.log(`PASS: ${checks.length}/${checks.length} RC4 static build guards (not a C# build)`);
