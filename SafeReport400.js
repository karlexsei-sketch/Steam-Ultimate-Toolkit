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
function project(d){const coverage=build(d),release=currentRelease(),raw=read(d,'authorized-readonly.json'),live=raw?.release===release?raw:null,summaryRaw=read(d,'global-summary.json'),summary=summaryRaw?.release===release?summaryRaw:null,auditMatches=read(d,'audit-manifest.json')?.release===release;const authorizedState=['NOT_REQUESTED','BLOCKED','COMPLETED','TIMEOUT','PROCESS_EXITED','LAUNCH_FAILED','RELEASE_MISMATCH','PROCESS_STILL_RUNNING'].includes(summary?.authorizedState)?summary.authorizedState:'UNKNOWN';return {schema:2,release,authorizedState:['RELEASE_MISMATCH','PROCESS_STILL_RUNNING'].includes(authorizedState)?authorizedState:live?.completed===true?'COMPLETED':authorizedState==='COMPLETED'?'UNKNOWN':authorizedState,scope:'Status-only diagnostic export',buildDiagnostics:auditMatches?buildDiagnostics(d):[],requirements:coverage.rows.map(r=>({id:r.id,status:r.status})),counts:coverage.counts,all82Accepted:coverage.all82Accepted,stages:rows(auditMatches?read(d,'results.json'):null).filter(r=>r&&stageSet.has(r.name)&&states.has(r.state)).map(r=>({name:r.name,state:r.state})),offline:rows(auditMatches?read(d,'offline-groups.json'):null).filter(r=>r&&groups.has(r.name)&&typeof r.pass==='boolean').map(r=>({name:r.name,pass:r.pass})),liveCompleted:live?.completed===true,live:rows(live?.results).filter(r=>r&&scenarios.has(r.Scenario)&&states.has(r.State)).map(r=>({scenario:r.Scenario,state:r.State,code:['InvalidDataException','JsonException','IOException','InvalidOperationException','TimeoutException','PURCHASE_NAVIGATION','PURCHASE_TABLE_MISSING','PURCHASE_CAPTURE_INVALID','PURCHASE_ROWS_MISSING','PURCHASE_UNSTABLE','PURCHASE_IDENTITY','PURCHASE_SAVE','MARKET_NAVIGATION','MARKET_RENDER','MARKET_TAB_MISSING','MARKET_TABLE_MISSING','MARKET_CAPTURE_INVALID','MARKET_ROWS_MISSING','MARKET_UNSTABLE','MARKET_IDENTITY','MARKET_SAVE'].includes(r.Evidence)?r.Evidence:null})),public:rows(auditMatches?read(d,'public-services.json')?.checks:null).filter(r=>r&&publicSources.has(r.Source)&&states.has(r.State)).map(r=>({source:r.Source,state:r.State}))};}
if(require.main===module){const [source,target]=process.argv.slice(2);if(!source||!target)throw Error('Input directory and output file required');fs.writeFileSync(target,JSON.stringify(project(source),null,2),{flag:'wx'});}
module.exports={project};
