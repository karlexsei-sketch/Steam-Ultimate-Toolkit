'use strict';
// Strict, version-bound offline evidence gate, independent of PowerShell JSON array enumeration.
const fs = require('node:fs');
const assert = require('node:assert/strict');
const read = file => fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, '');
function verify(source, raw, summary, version) {
  if (!/^\d+\.\d+\.\d+$/.test(version)) throw Error('VERSION_INVALID');
  const names = [...source.matchAll(/^\s*Check\("([^"\r\n]+)"/gm)].map(m=>m[1]);
  const expected = new Set(names);
  if (names.length < 90 || expected.size !== names.length) throw Error('EXPECTED_GROUPS_INVALID');
  const rows = JSON.parse(raw);
  if (!Array.isArray(rows)) throw Error('GROUPS_NOT_ARRAY');
  const seen = new Set();
  let invalid = 0, failed = 0, duplicates = 0, unexpected = 0;
  for (const row of rows) {
    if (!row || typeof row !== 'object' || Array.isArray(row) || typeof row.name !== 'string' || typeof row.pass !== 'boolean') { invalid++; continue; }
    if (!row.pass) failed++;
    if (seen.has(row.name)) duplicates++;
    if (!expected.has(row.name)) unexpected++;
    seen.add(row.name);
  }
  const missing = names.filter(name=>!seen.has(name)).length;
  if (rows.length !== names.length || invalid || failed || duplicates || unexpected || missing)
    throw Error(`GROUPS_MISMATCH expected=${names.length} actual=${rows.length} invalid=${invalid} failed=${failed} duplicates=${duplicates} unexpected=${unexpected} missing=${missing}`);
  const firstLine=summary.split(/\r?\n/, 1)[0];
  if (firstLine !== `PASS: ${names.length}/${names.length} offline groups v${version}`) throw Error('SUMMARY_MISMATCH');
  return names.length;
}
function selftest(source) {
  const names=[...source.matchAll(/^\s*Check\("([^"\r\n]+)"/gm)].map(m=>m[1]);
  const rows=names.map(name=>({name,pass:true,error:''}));
  const version='4.0.0', summary=`PASS: ${names.length}/${names.length} offline groups v${version}\r\n`;
  const check=(r,s=summary,v=version)=>verify(source,JSON.stringify(r),s,v);
  assert.equal(check(rows),names.length);
  assert.equal(check([...rows].reverse()),names.length);
  assert.throws(()=>check(rows.slice(1)),/GROUPS_MISMATCH/);
  assert.throws(()=>check([rows[1],...rows.slice(1)]),/GROUPS_MISMATCH/);
  assert.throws(()=>check([{...rows[0],name:'UNKNOWN'},...rows.slice(1)]),/GROUPS_MISMATCH/);
  assert.throws(()=>check([{...rows[0],pass:false},...rows.slice(1)]),/GROUPS_MISMATCH/);
  assert.throws(()=>check([{...rows[0],pass:'true'},...rows.slice(1)]),/GROUPS_MISMATCH/);
  assert.throws(()=>check([rows]),/GROUPS_MISMATCH/);
  assert.throws(()=>check(rows,summary,'4.0.1'),/SUMMARY_MISMATCH/);
  assert.throws(()=>check(rows,summary.replace('PASS','FAIL')),/SUMMARY_MISMATCH/);
  console.log(`PASS: 10 evidence gate tests; ${names.length} expected groups`);
}
if (require.main === module) {
  try {
    if (process.argv[2]==='--selftest' && process.argv.length===4) selftest(read(process.argv[3]));
    else {
      if (process.argv.length!==6) throw Error('ARGUMENTS_INVALID');
      const count=verify(read(process.argv[2]),read(process.argv[3]),read(process.argv[4]),process.argv[5]);
      console.log(`PASS: ${count}/${count} offline groups verified`);
    }
  } catch (error) {
    // Never print raw reports, names or paths: the diagnostic contains counts only.
    const message=String(error.message);
    console.error(/^(?:VERSION_INVALID|EXPECTED_GROUPS_INVALID|GROUPS_NOT_ARRAY|GROUPS_MISMATCH [a-z=0-9 ]+|SUMMARY_MISMATCH|ARGUMENTS_INVALID)$/.test(message)?message:'EVIDENCE_READ_OR_TEST_FAILED');
    process.exitCode=1;
  }
}
module.exports={verify,selftest};
