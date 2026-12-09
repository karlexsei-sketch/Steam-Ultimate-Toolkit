'use strict';
const assert=require('node:assert/strict');
const {inspect}=require('../HistoryPrivacy410');
const secret='steamLoginSecure'+'='+ 'x'.repeat(40);
assert.ok(inspect(Buffer.from(secret,'utf8')).includes('SESSION_SECRET'));
assert.ok(inspect(Buffer.concat([Buffer.from([1]),Buffer.from(secret,'utf16le')])).includes('SESSION_SECRET'));
assert.deepEqual(inspect(Buffer.from('safe example')),[]);
console.log('PASS: history privacy scanner encoding fixtures');
