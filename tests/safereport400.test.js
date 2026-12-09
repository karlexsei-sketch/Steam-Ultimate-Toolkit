'use strict';
const {project}=require('../SafeReport400'),fs=require('node:fs'),os=require('node:os'),path=require('node:path'),assert=require('node:assert/strict');
const {currentRelease}=require('../acceptance390');
const d=fs.mkdtempSync(path.join(os.tmpdir(),'scps-safe-test-'));
try{const put=(n,x)=>fs.writeFileSync(path.join(d,n),JSON.stringify(x));
const secret='PRIVATE_ACCOUNT_TOKEN_123';
put('audit-manifest.json',{release:currentRelease()});
put('results.json',[{name:'build',state:'PASS',details:secret},{name:secret,state:'PASS'}]);
put('authorized-readonly.json',{release:currentRelease(),completed:true,results:[{Scenario:'История покупок Steam',State:'FAIL',Evidence:'InvalidDataException',token:secret},{Scenario:'Сессия Steam',State:'PASS',Evidence:secret},{Scenario:'Структурированная история рынка',State:'FAIL',Evidence:'MARKET_ROWS_MISSING'},{Scenario:'Библиотека Steam',State:'FAIL',Evidence:'PURCHASE_ROWS_MISSING'+secret},{Scenario:secret,State:'PASS'}]});
put('offline-groups.json',[{name:'LedgerSync170.Tests',pass:true,details:secret},{name:secret,pass:true}]);
put('public-services.json',{checks:[{Source:secret,State:'PASS'},{Source:'Steam Store (782330 / KZ)',State:'PASS',Evidence:secret}]});
fs.writeFileSync(path.join(d,'build.log'),`${["C:","Users",secret].join(String.fromCharCode(92))}\\HistoryImport401.cs(35,17): error CS0136: ${secret} [C:\\${secret}\\app.csproj]\n${["C:","Users",secret].join(String.fromCharCode(92))}.cs(1,1): error CS1002: ${secret}\n`);
put('global-summary.json',{release:currentRelease(),authorizedState:'COMPLETED',details:secret});
const r=project(d);assert.equal(r.authorizedState,'COMPLETED');assert.deepEqual(r.buildDiagnostics,[{stage:'build',severity:'error',code:'CS0136',file:'HistoryImport401.cs',line:35},{stage:'build',severity:'error',code:'CS1002',file:null,line:null}]);assert.equal(r.requirements.length,82);assert.equal(r.requirements.find(x=>x.id==='B05').status,'FAIL');assert.equal(r.live[0].code,'InvalidDataException');assert.equal(r.live[1].code,null);assert.equal(r.live[2].code,'MARKET_ROWS_MISSING');assert.equal(r.live[3].code,null);assert.equal(r.live.length,4);assert.equal(r.stages.length,1);assert.equal(r.offline.length,1);assert.equal(r.public.length,1);assert.ok(!JSON.stringify(r).includes(secret));
put('authorized-readonly.json',{release:currentRelease(),completed:false,results:[]});assert.equal(project(d).authorizedState,'UNKNOWN');
put('global-summary.json',{release:currentRelease(),authorizedState:'TIMEOUT'});assert.equal(project(d).authorizedState,'TIMEOUT');
put('global-summary.json',{release:currentRelease(),authorizedState:secret});assert.equal(project(d).authorizedState,'UNKNOWN');

// Fixed categories/aggregate metrics only. Never leak arbitrary strings or per-process rows.
put('public-services.json',{checks:[{Source:'IGM.GG',State:'BLOCKED',Count:0,ComparableCount:0,ElapsedMs:123,Details:'igm.gg: HTTP 403 — сайт отклонил запрос '+secret,Quotes:[{Product:secret}]},{Source:'GabeStore',State:'PARTIAL',Count:1,ComparableCount:0,ElapsedMs:42,Details:'Прямая страница проверена первой; каталог не проверялся '+secret}]});
put('tray-soak.json',{release:currentRelease(),pass:true,completed:true,expectedSamples:181,expectedSeconds:900,samples:Array(181).fill({token:secret}),treeSamples:Array(181).fill({path:secret}),memorySamples:Array(181).fill({pid:999}),overall:{ElapsedSeconds:901,AverageCpuPercent:0.2,PeakCpuPercent:1.5,PeakWorkingSetBytes:123456},logicalProcessors:4,privateDeltaBytes:-1024,peakPrivateBytes:222222,treeObservedAverageCpuPercent:0.3,treeObservedPeakCpuPercent:2,treePeakWorkingSetBytes:345678,treePeakPrivateBytes:456789,treePrivateDeltaBytes:120,treePeakProcessCount:5,treeUnreadableTotal:0,raw:secret});
const rich=project(d);assert.deepEqual(rich.public[0].reasons,['ACCESS_RESTRICTED','HTTP_403']);assert.deepEqual(rich.public[1].reasons,['DIRECT_LINK_OR_FALLBACK']);assert.equal(rich.public[0].elapsedMs,123);assert.equal(rich.resources.length,1);assert.equal(rich.resources[0].averageCpuPercent,0.2);assert.equal(rich.resources[0].privateDeltaBytes,-1024);assert.equal(rich.resources[0].treePeakProcessCount,5);assert.ok(!JSON.stringify(rich).includes(secret));assert.equal(rich.resources[0].samples,181);assert.equal(typeof rich.resources[0].samples,'number');assert.ok(!('treeSamples' in rich.resources[0]));assert.ok(!('memorySamples' in rich.resources[0]));assert.ok(!('raw' in rich.resources[0]));
put('public-services.json',{checks:[{Source:'Steam-account.ru',State:'BLOCKED',Details:'Точное название ключа Steam не подтверждено '+secret},{Source:'Playerok',State:'BLOCKED',Details:'Товар недоступен '+secret}]});const classified=project(d);assert.deepEqual(classified.public[0].reasons,['OFFER_UNCONFIRMED']);assert.deepEqual(classified.public[1].reasons,['OFFER_UNAVAILABLE']);assert.ok(!JSON.stringify(classified).includes(secret));
put('tray-soak.json',{release:currentRelease(),pass:true,completed:true,expectedSamples:181,expectedSeconds:900,samples:[{}]});assert.equal(project(d).resources.length,0);

put('audit-manifest.json',{release:'0.0.0'});put('authorized-readonly.json',{release:'0.0.0',completed:true,results:[]});
const stale=project(d);assert.equal(stale.stages.length,0);assert.equal(stale.offline.length,0);assert.equal(stale.public.length,0);assert.equal(stale.buildDiagnostics.length,0);assert.equal(stale.liveCompleted,false);assert.equal(stale.resources.length,0);
}finally{fs.rmSync(d,{recursive:true,force:true});}
