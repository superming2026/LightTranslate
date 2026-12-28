const vm=require('vm'),fs=require('fs'),url=new URL(process.argv[2]),base=url.origin;
const {strict:assert}=require('assert');
(async()=>{
 const page=await (await fetch(base+'/')).text();
 const script=page.split('<script>')[1].split('</script>')[0];
 for (const [origin,key] of [['https://example.invalid',url.hash.slice(1)],[base,'bogus']]) {
  const res=await fetch(base+'/take',{method:'POST',headers:{'Origin':origin,'X-Light':key},body:'{}'});
  assert.equal(res.status,403)
 }
 fs.writeFileSync("authok","test");
 const elements={};
 const context={performance,location:url,history:{replaceState(){}},setTimeout,clearTimeout,AbortSignal,AbortController,
 document:{getElementById(id){return elements[id]??={removeAttribute(){}}}},
 fetch:(path,opts)=>fetch(base+path,{...opts,headers:{...opts.headers,Origin:base}}),
 Translator:{async availability(){return 'available'},async create(opts){return {async translate(s){
   if(s==="慢")await new Promise(r=>setTimeout(r,200));
   if(s==="超时")await new Promise(r=>setTimeout(r,14000));
   if(s==="失败")throw Error("test error");
   return opts.targetLanguage==='en'?'Hello':'你好'
 },destroy(){}}}}};
 context.window=context;
 vm.runInNewContext(script,context);
})().catch(e=>{console.error(e);process.exit(1)});
