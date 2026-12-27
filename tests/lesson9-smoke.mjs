import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
const base=process.env.NEP_API_URL;
const d=n=>new Date(Date.now()+(7+24*n)*3600000).toISOString().slice(0,10);
async function call(token,path,method='GET',body) {
  const r=await fetch(base+path,{method,headers:{'Content-Type':'application/json',...(token?{Authorization:`Bearer ${token}`}:{})},...(body===undefined?{}:{body:JSON.stringify(body)})});
  return {status:r.status,data:await r.json().catch(()=>null)};
}
async function ok(p,status,code) {
  const r=await p; assert.equal(r.status,status,JSON.stringify(r));
  if(code) assert.equal(r.data?.code,code);
  return r.data;
}
async function register() {
  const data=await ok(call(null,'/api/auth/register','POST',{email:`l9-${randomUUID()}@example.test`,password:`Test-${randomUUID()}!`,displayName:'Test'}),200);
  return data.accessToken;
}
const a=await register(), b=await register(), cats='/api/books/me/categories';
await ok(call(a,'/api/books/me/opening-balance','PUT',{operationId:randomUUID(),openingAmountVnd:1000000,trackingStartOn:d(0)}),200);
const cat=await ok(call(a,cats,'POST',{operationId:randomUUID(),kind:'Expense',name:'Ăn uống'}),201);
const item=await ok(call(a,'/api/books/me/transactions','POST',{operationId:randomUUID(),categoryId:cat.id,amountVnd:45000,occurredOn:d(0),note:'Ăn'}),201);
await ok(call(b,cats+'/'+cat.id,'PUT',{expectedName:cat.name,name:'Khác'}),404);
await ok(call(b,cats+'/'+cat.id+'/archive','POST',{expectedName:cat.name}),404);
const renamed=await ok(call(a,cats+'/'+cat.id,'PUT',{expectedName:cat.name,name:'Ăn trưa'}),200);
assert.equal(renamed.name,'Ăn trưa');
await ok(call(a,cats+'/'+cat.id,'PUT',{expectedName:cat.name,name:'Sai'}),409,'category_conflict');
await ok(call(a,cats+'/'+cat.id,'PUT',{expectedName:renamed.name,name:'Khác'}),409,'category_name_exists');
await ok(call(a,cats+'/'+cat.id+'/archive','POST',{expectedName:renamed.name}),204);
assert.equal((await ok(call(a,cats),200)).some(x=>x.id===cat.id),false);
assert.equal((await ok(call(a,cats+'/all'),200)).find(x=>x.id===cat.id).name,'Ăn trưa');
assert.ok((await ok(call(a,cats+'/all'),200)).find(x=>x.id===cat.id).archivedAt);
await ok(call(a,'/api/books/me/transactions','POST',{operationId:randomUUID(),categoryId:cat.id,amountVnd:1,occurredOn:d(0)}),409,'invalid_category');
await ok(call(a,'/api/books/me/transactions/'+item.id,'PUT',{version:item.version,categoryId:cat.id,amountVnd:50000,occurredOn:d(0),note:'Sửa ghi chú'}),200);
let dash=await ok(call(a,'/api/dashboard'),200);
assert.equal(dash.currentBalanceVnd,950000);
assert.equal((await ok(call(a,'/api/books/me/transactions'),200)).items.length,1);
const route='/api/books/me/opening-balance/edit';
await ok(call(null,route,'PUT',{}),401);
await ok(call(b,route,'PUT',{expectedAmount:1000000,expectedStartOn:d(0),amount:2000000,startOn:d(0)}),409,'opening_balance_missing');
await ok(call(a,route,'PUT',{expectedAmount:1000000,expectedStartOn:d(0),amount:-1,startOn:d(0)}),400,'invalid_opening_amount');
await ok(call(a,route,'PUT',{expectedAmount:1000000,expectedStartOn:d(0),amount:2000000,startOn:d(1)}),400,'tracking_start_future');
await ok(call(a,route,'PUT',{expectedAmount:1000000,expectedStartOn:d(0),amount:2000000,startOn:d(-1)}),200);
dash=await ok(call(a,'/api/dashboard'),200); assert.equal(dash.currentBalanceVnd,1950000);
await ok(call(a,route,'PUT',{expectedAmount:1000000,expectedStartOn:d(0),amount:3000000,startOn:d(0)}),409,'balance_conflict');
const race=await Promise.all([2100000,2200000].map(amount=>call(a,route,'PUT',{expectedAmount:2000000,expectedStartOn:d(-1),amount,startOn:d(0)})));
assert.deepEqual(race.map(x=>x.status).sort(),[200,409]);
dash=await ok(call(a,'/api/dashboard'),200);
assert.equal(dash.currentBalanceVnd,race.find(x=>x.status===200).data.openingAmountVnd-50000);
console.log('PASS category rename/archive, isolation, historical references, validation, opening balance and race');
