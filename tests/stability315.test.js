const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const read=n=>fs.readFileSync(path.join(__dirname,'..',n),'utf8');
const store=read('Store304.cs'),helper=read('Store315.cs'),ledger=read('Ledger310.cs'),self=read('SelfTests.cs'),review=read('Ledger315.cs');
const checks=[
()=>assert.match(store,/Store315.Cells\(row\)/),
()=>assert.match(helper,/n.Name is "td" or "th"/),
()=>assert.match(store,/cells.Length!=headCells.Length/),
()=>assert.match(helper,/GetAttributeValue\("colspan","1"\)=="1"/),
()=>assert.match(helper,/GetAttributeValue\("rowspan","1"\)=="1"/),
()=>assert.match(store,/badShape\+\+;invalid.Add\(\(kind,region\)\)/),
()=>assert.match(store,/Store315.ExactCountry\(reg,region\)/),
()=>assert.match(helper,/info.TwoLetterISORegionName==region/),
()=>assert.match(helper,/labels.Contains\(s\)/),
()=>assert.match(store,/labels.Count<16/),
()=>assert.match(store,/th-строки: \{thRows\}/),
()=>assert.match(store,/неподдерживаемая геометрия: \{badShape\}/),
()=>assert.match(ledger,/Ledger315.Validate\(capture.Rows\)/),
()=>assert.match(review,/ids.Distinct\(\).Count\(\)!=ids.Length/),
()=>assert.match(self,/Check\("Store315.Tests",Store315.Tests\)/),
()=>assert.match(self,/Check\("Ledger315.Tests",Ledger315.Tests\)/),
()=>assert.match(read("Modules140.cs"),/ParseProgress\(string text\)=>Achievement315.Parse\(text\)/),
()=>assert.match(read("Achievement315.cs"),/if\(found.Count>1\)throw Invalid\(\)/),
()=>assert.match(self,/Check\("Achievement315.Tests",Achievement315.Tests\)/)
];for(const check of checks)check();console.log(`PASS: ${checks.length}/${checks.length} stability wiring assertions (static; Windows runtime not executed)`);
