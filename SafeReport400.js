'use strict';
// Allowlist projection, not regex redaction: no original messages, paths, amounts, IDs or cookies.
const fs=require('node:fs'),path=require('node:path');
const {build,map}=require('./GlobalCoverage400');
const {currentRelease}=require('./acceptance390');
const states=new Set(['PASS','PARTIAL','FAIL','BLOCKED','NOT_TESTED','SKIPPED','INFO','MANUAL']);
const stages=['sdk','restore','build','app-audit','--audit-offline','--audit-sqlite','--audit-ui','--audit-webview','--audit-tray','--audit-public','--audit-tray-soak','release-integrity','dom','audit-runner','live-steam','live-stores-discord','tray-soak'];
const stageSet=new Set([...stages,...stages.filter(x=>x.startsWith('--audit-')).map(x=>x+'-cleanup')]);
const scenarios=new Set(['Сессия Steam','Библиотека Steam','Игровое время','Валюта и баланс кошелька','Inventory PRO — свежий полный снимок','Market PRO — стакан','Личный прогресс достижений','История покупок Steam','Структурированная история рынка','Локальный финансовый журнал','Финансовые отчёты и экспорт','Проверка резервных копий','Локальная библиотека','Операции с изменениями аккаунта','Два реальных аккаунта','Остальные требования 82','Выполнение']);
const groups=new Set(Object.values(map).flat());
const publicSources=new Set(['Steam rarity (1091500)','Steam Store (782330 / KZ)','SteamBuy','Zaka-Zaka','Steam-account.ru','IGM.GG','GabeStore','Playerok','SteamPay','KupiKod','GGsel','Plati.Market','CheapShark']);
function read(d,n){try{return JSON.parse(fs.readFileSync(path.join(d,n),'utf8').replace(/^\uFEFF/,''));}catch{return null;}}
function rows(x){return Array.isArray(x)?x:[];}
function buildDiagnostics(d){
    const known=new Set(fs.readdirSync(__dirname).filter(n=>/^[A-Za-z0-9_.-]+\.(?:cs|csproj|xaml)$/.test(n)));
    const seen=new Set(),out=[];
    for(const stage of ['restore','build']){
        let log;try{log=fs.readFileSync(path.join(d,stage+'.log'),'utf8');}catch{continue;}
        if(log.length>8_000_000)continue;
        for(const line of log.split(/\r?\n/)){
            const match=line.match(/\b(error|warning)\s+((?:CS|MSB|NETSDK|NU|MC)\d{3,5})\s*:/i);
            if(!match)continue;
            const loc=line.slice(0,match.index).match(/([A-Za-z0-9_.-]+\.(?:cs|csproj|xaml))\((\d{1,7}),(\d{1,5})\)\s*:\s*$/i);
            const entry={stage,severity:match[1].toLowerCase(),code:match[2].toUpperCase(),file:loc&&known.has(loc[1])?loc[1]:null,line:loc&&known.has(loc[1])?Number(loc[2]):null};
            const key=JSON.stringify(entry);if(!seen.has(key)&&out.length<100){seen.add(key);out.push(entry);}
        }
    }
    return out;
}
// Export only enumerated failure categories and bounded aggregate resource numbers.
// Never export Details, Quotes, URLs, prices, process IDs, paths or exception messages.
function publicReasons(r) {
    const detail=typeof r.Details==='string'?r.Details.slice(0,16384):'';
    const reasons=new Set();
    for(const hit of detail.matchAll(/\bHTTP\s+(400|401|403|404|408|410|429|500|502|503|504)\b/g))reasons.add('HTTP_'+hit[1]);
    if(/timeout|timed out|time limit|время ожидания|тайм-аут/i.test(detail))reasons.add('TIMEOUT');
    if(/HttpRequestException|SocketException|Connection refused|connection reset|DNS/i.test(detail))reasons.add('TRANSPORT');
    if(/JsonException|формат каталога|InvalidDataException|слишком (?:большая|сложная) страница товара/i.test(detail))reasons.add('RESPONSE_FORMAT');
    if(/прямая страница|direct.link|сохранённая ссылка|каталог не проверялся/i.test(detail))reasons.add('DIRECT_LINK_OR_FALLBACK');
    if(/нет новой однозначной ссылки|совпадение не найдено|автопоиск не подтверждён|нет подтверждённого API автопоиска/i.test(detail))reasons.add('DISCOVERY_UNCONFIRMED');
    if(/однозначная цена|точное название(?: товара| ключа Steam)|неподтверждённый путь товара|заголовок игры не подтверждён|steam appid не подтверждён|конфликт цены|неоднозначные поля/i.test(detail))reasons.add('OFFER_UNCONFIRMED');
    if(/товар недоступен|товар закончился|нет в наличии/i.test(detail))reasons.add('OFFER_UNAVAILABLE');
    if(/challenge|captcha|сайт отклонил запрос/i.test(detail))reasons.add('ACCESS_RESTRICTED');
    if(r.State!=='PASS'&&reasons.size===0)reasons.add('UNCLASSIFIED');
    return [...reasons].sort();
}
function bounded(n,min,max,integer=false){return typeof n==='number'&&Number.isFinite(n)&&n>=min&&n<=max&&(!integer||Number.isSafeInteger(n))?n:null;}
function publicEvidence(r){return {source:r.Source,state:r.State,reasons:publicReasons(r),offerCount:bounded(r.Count,0,100000,true),comparableCount:bounded(r.ComparableCount,0,100000,true),elapsedMs:bounded(r.ElapsedMs,0,420000,true)};}
function resourceEvidence(d,release,mode,samples,seconds){
    const x=read(d,mode+'.json');if(x?.release!==release||x?.pass!==true||x?.completed!==true||x.expectedSamples!==samples||x.expectedSeconds!==seconds||rows(x.samples).length!==samples||rows(x.treeSamples).length!==samples||rows(x.memorySamples).length!==samples)return null;
    const overall=x.overall;if(!overall||bounded(overall.ElapsedSeconds,seconds-1,seconds+120)===null)return null;
    const cpu=n=>bounded(n,0,100),bytes=n=>bounded(n,0,2**50,true),delta=n=>bounded(n,-(2**50),2**50,true);
    const out={mode,samples,elapsedSeconds:overall.ElapsedSeconds,logicalProcessors:bounded(x.logicalProcessors,1,4096,true),averageCpuPercent:cpu(overall.AverageCpuPercent),peakCpuPercent:cpu(overall.PeakCpuPercent),peakWorkingSetBytes:bytes(overall.PeakWorkingSetBytes),privateDeltaBytes:delta(x.privateDeltaBytes),peakPrivateBytes:bytes(x.peakPrivateBytes),treeObservedAverageCpuPercent:cpu(x.treeObservedAverageCpuPercent),treeObservedPeakCpuPercent:cpu(x.treeObservedPeakCpuPercent),treePeakWorkingSetBytes:bytes(x.treePeakWorkingSetBytes),treePeakPrivateBytes:bytes(x.treePeakPrivateBytes),treePrivateDeltaBytes:delta(x.treePrivateDeltaBytes),treePeakProcessCount:bounded(x.treePeakProcessCount,1,10000,true),treeUnreadableTotal:bounded(x.treeUnreadableTotal,0,10000000,true),scope:'Isolated empty profile; observed process-tree CPU lower bound'};
    return out;
}
function project(d){const coverage=build(d),release=currentRelease(),raw=read(d,'authorized-readonly.json'),live=raw?.release===release?raw:null,summaryRaw=read(d,'global-summary.json'),summary=summaryRaw?.release===release?summaryRaw:null,auditMatches=read(d,'audit-manifest.json')?.release===release;const authorizedState=['NOT_REQUESTED','BLOCKED','COMPLETED','TIMEOUT','PROCESS_EXITED','LAUNCH_FAILED','RELEASE_MISMATCH','PROCESS_STILL_RUNNING'].includes(summary?.authorizedState)?summary.authorizedState:'UNKNOWN';return {schema:2,release,authorizedState:['RELEASE_MISMATCH','PROCESS_STILL_RUNNING'].includes(authorizedState)?authorizedState:live?.completed===true?'COMPLETED':authorizedState==='COMPLETED'?'UNKNOWN':authorizedState,scope:'Status-only diagnostic export',buildDiagnostics:auditMatches?buildDiagnostics(d):[],requirements:coverage.rows.map(r=>({id:r.id,status:r.status})),counts:coverage.counts,all82Accepted:coverage.all82Accepted,stages:rows(auditMatches?read(d,'results.json'):null).filter(r=>r&&stageSet.has(r.name)&&states.has(r.state)).map(r=>({name:r.name,state:r.state})),offline:rows(auditMatches?read(d,'offline-groups.json'):null).filter(r=>r&&groups.has(r.name)&&typeof r.pass==='boolean').map(r=>({name:r.name,pass:r.pass})),liveCompleted:live?.completed===true,live:rows(live?.results).filter(r=>r&&scenarios.has(r.Scenario)&&states.has(r.State)).map(r=>({scenario:r.Scenario,state:r.State,code:['InvalidDataException','JsonException','IOException','InvalidOperationException','TimeoutException','PURCHASE_NAVIGATION','PURCHASE_TABLE_MISSING','PURCHASE_CAPTURE_INVALID','PURCHASE_ROWS_MISSING','PURCHASE_UNSTABLE','PURCHASE_IDENTITY','PURCHASE_SAVE','MARKET_NAVIGATION','MARKET_RENDER','MARKET_TAB_MISSING','MARKET_TABLE_MISSING','MARKET_CAPTURE_INVALID','MARKET_ROWS_MISSING','MARKET_UNSTABLE','MARKET_IDENTITY','MARKET_SAVE'].includes(r.Evidence)?r.Evidence:null})),public:rows(auditMatches?read(d,'public-services.json')?.checks:null).filter(r=>r&&publicSources.has(r.Source)&&states.has(r.State)).map(publicEvidence),resources:auditMatches?[resourceEvidence(d,release,'tray-smoke',25,120),resourceEvidence(d,release,'tray-soak',181,900)].filter(Boolean):[]};}
if(require.main===module){const [source,target]=process.argv.slice(2);if(!source||!target)throw Error('Input directory and output file required');fs.writeFileSync(target,JSON.stringify(project(source),null,2),{flag:'wx'});}
module.exports={project};
