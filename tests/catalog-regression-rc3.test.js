 'use strict';
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
for(const name of ['Modules140.cs','ProfileDiscount153.cs']){
 const s=fs.readFileSync(path.join(__dirname,'..',name),'utf8');
 assert.doesNotMatch(s,/NameFromRow\s*\(/);
 assert.match(s,/validate:d=>\{_=StoreContract404\.Parse\(d\.RootElement,start\);\}/);
 assert.match(s,/foreach\(var row in contract\.Rows\)/);
 assert.match(s,/page\[row\.AppId\]=row\.Name/);
 assert.match(s,/contract\.Total/);
}
console.log('PASS: both discount scanners use validated catalogue adapter (static).');
