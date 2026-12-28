const vm=require('vm'),fs=require('fs'),assert=require('node:assert/strict');
const script=fs.readFileSync('engine.html','utf8').split('<script>')[1].split('</script>')[0];
async function check(label,states,clicks,forceGesture=false,failOnce=false){
 const dom={},calls=[],ready=[],next=()=>new Promise(r=>setImmediate(r));
 let gesture=false,reverseFailed=false,active=0,peak=0;
 const context={performance,location:{hash:'#test'},history:{replaceState(){}},AbortSignal,AbortController,setTimeout,clearTimeout,
 document:{getElementById(id){return dom[id]??={hidden:true,removeAttribute(){}}}},
 fetch:async path=>{if(path==='/take')return new Promise(()=>{});if(path==='/ready')ready.push(1);return {ok:true,json:async()=>({key:'F8'})}},
 Translator:{availability:async opts=>states[opts.sourceLanguage==='zh'?0:1],async create(o){
 const i=o.sourceLanguage==='zh'?0:1;calls.push(i);const has=gesture;gesture=false;
 if((states[i]!=='available'||(forceGesture&&i))&&!has)throw Object.assign(Error('User gesture required'),{name:'NotAllowedError'});
 if(i===1&&failOnce&&!reverseFailed){reverseFailed=true;throw Error('retry')}
 peak=Math.max(peak,++active);await next();active--;states[i]='available';
 return {async translate(){return i?'你好':'Hello'},destroy(){}}
 }}};
 context.window=context;vm.runInNewContext(script,context);
 const wait=async()=>{for(let j=0;j<6;j++)await next()};await wait();
 for(let i=0;i<clicks;i++){
  assert.equal(dom.go.hidden,false);assert.equal(ready.length,0);
  gesture=true;const task=dom.go.onclick();gesture=false;await task;await wait()
 }
 assert.equal(peak,1);assert.equal(ready.length,1);assert.equal(calls.filter(i=>i===0).length,1);
 assert.equal(dom.practice.hidden,false);console.log('PASS',label,'clicks',clicks,'calls',calls)
}
(async()=>{
 await check('installed',['available','available'],0);
 await check('shared model',['downloadable','available'],1);
 await check('both require clicks',['downloadable','downloadable'],2);
 await check('already downloading',['downloading','downloading'],2);
 await check('reverse only',['available','downloadable'],1);
 await check('stale availability returns NotAllowedError',['downloadable','available'],2,true);
 await check('reverse retry retains first',['downloadable','downloadable'],3,false,true)
})().catch(e=>{console.error(e);process.exitCode=1})
