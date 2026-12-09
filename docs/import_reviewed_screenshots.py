import hashlib, json, pathlib, shutil, sys
root=pathlib.Path.cwd()
source=pathlib.Path(sys.argv[1])
records=json.loads((root/'docs/reviewed-screenshots.json').read_text(encoding='utf-8'))
expected={r['file'] for r in records}
assert len(records)==17 and len(expected)==17
assert {p.name for p in source.glob('*.png')}==expected
for r in records:
    p=source/r['file']
    data=p.read_bytes()
    assert hashlib.sha256(data).hexdigest()==r['sha256'], 'Reviewed screenshot mismatch: '+r['file']
    assert data[:8].hex()=='89504e470d0a1a0a'
report=json.loads((source/'ui-smoke.json').read_text(encoding='utf-8-sig'))
assert report['pass'] is True and len(report['pages'])==17 and report['version']=='4.0.0'
dst=root/'docs/assets/screenshots'
dst.mkdir(parents=True,exist_ok=True)
for r in records:
    shutil.copyfile(source/r['file'],dst/r['file'])
manifest_path=root/'CleanSource400.json'
m=json.loads(manifest_path.read_text(encoding='utf-8-sig'))
for name,lang,start,end in [('README.md','en','## Screenshots','## Designed around local data'),('README.ru.md','ru','## Скриншоты','## Локальные данные и безопасность')]:
    p=root/name
    old=p.read_text(encoding='utf-8')
    s=old.index(start); e=old.index(end,s)
    titles={'en':'Actual Windows CI captures (signed-out, isolated profile).','ru':'Реальные снимки Windows CI (изолированный профиль, без входа в Steam).'}
    links={'en':'View all 17 screenshots','ru':'Смотреть все 17 скриншотов'}
    block=start+'\n\n'+titles[lang]+'\n\n'
    for idx in (0,3,4,13):
        r=records[idx]; block+='!['+r[lang]+'](docs/assets/screenshots/'+r['file']+')\n\n'
    block+='[**'+links[lang]+'**](docs/GALLERY.md)\n\n'
    p.write_bytes((old[:s]+block+old[e:]).encode('utf-8'))
    found=[r for r in m['files'] if r['path']==name]
    assert len(found)==1
    found[0]['sha256']=hashlib.sha256(p.read_bytes()).hexdigest()
manifest_path.write_bytes((json.dumps(m,ensure_ascii=False,indent=2)+'\n').encode('utf-8'))
print('17 reviewed image hashes verified; gallery links and source hashes updated.')
