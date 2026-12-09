const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const source = fs.readFileSync(require('node:path').join(__dirname,'../Farm104.cs'),'utf8');
const script = name=>source.match(new RegExp('const string '+name+'="""([\\s\\S]*?)""";'))[1];
const a=href=>({href});
const txt=textContent=>({textContent});
function row(id,name,drops,foil=false){const l=a('https://steamcommunity.com/profiles/76561198000000000/gamecards/'+id+'/?'+(foil?'border=1':''));return {querySelectorAll(sel){return sel.includes('a[')?[l]:[txt(drops)]},querySelector(){return {childNodes:[{nodeType:3,textContent:name}],textContent:name}}};}
const rows=[row(42,'Alpha','3 card drops remaining'),row(43,'Beta','Осталось собрать 2 карточки'),row(44,'Foil','5 card drops remaining',true),row(45,'No drops','No card drops remaining')];
const pageLinks=[a('https://steamcommunity.com/id/example/badges/?p=12'),a('https://steamcommunity.com/market/?p=99'),a('https://evil.example/id/example/badges/?p=500')];
const document={querySelectorAll(sel){return sel.startsWith('.badge_row')?rows:pageLinks},querySelector(){return {}}};
const ctx={document,window:{g_steamID:'76561198000000000'},location:{href:'https://steamcommunity.com/profiles/76561198000000000/badges/'},URL};
const got=JSON.parse(JSON.stringify(vm.runInNewContext(script('ListScript'),ctx)));
assert.deepEqual(got.rows.map(x=>x.appId),[42,43,45]);
assert.equal(got.rows[0].name,'Alpha');assert.equal(got.rows[1].dropLabel,'Осталось собрать 2 карточки');assert.equal(got.pages,12);assert.equal(got.rawRows,4);assert.equal(got.sheet,true);
const card=vm.runInNewContext(script('CardScript'),{document:{querySelector:()=>null,querySelectorAll:()=>[txt('2 card drops remaining')]},window:ctx.window});assert.equal(card.dropLabel,'2 card drops remaining');assert.equal(card.drops,'2 card drops remaining');
console.log('PASS: 8/8 badge DOM assertions (synthetic fixtures)');
