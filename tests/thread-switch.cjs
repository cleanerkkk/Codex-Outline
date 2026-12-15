'use strict';
const path=require('node:path'), fs=require('node:fs'), assert=require('node:assert/strict');
const {spawn}=require('node:child_process');
const {once}=require('node:events');
const {createInterface}=require('node:readline');
const file=path.resolve(__dirname,'../outputs/Codex-Reader/plugins/dialogue-reader/skills/read-chat/scripts/margin-data.cjs');
const {matchingId,dotPage}=require(file);
const dir=path.resolve(__dirname,'../work/regression/isolated-threads');
const folder=path.join(dir,'sessions','2026','12','15');
fs.mkdirSync(folder,{recursive:true});
const threads=['甲对话','乙对话','Dot','了解 Dot 怎么用','同名','同名','ChatGPT','记录缺失'].map((thread_name,i)=>({
  id:'01000000-1234-7890-abcd-'+String(i+1).padStart(12,'0'),thread_name
}));
const records=threads.slice(0,-1).map(({id},i)=>{
  const log=path.join(folder,'rollout-test-'+id+'.jsonl');
  const data=[
    {type:'event_msg',payload:{type:'task_started'}},
    {type:'response_item',payload:{type:'message',role:'user',content:[{type:'input_text',text:'问题'+i}]}},
    {type:'response_item',payload:{type:'custom_tool_call',call_id:'sample',name:'test',input:'sample'}},
    {type:'response_item',payload:{type:'custom_tool_call_output',call_id:'sample',output:'sample '+i}},
    {type:'response_item',payload:{type:'message',role:'assistant',phase:'final_answer',content:[{type:'output_text',text:'## 章节'+i}]}}
  ];
  fs.writeFileSync(log,data.map(x=>JSON.stringify(x)).join('\n')+'\n');return log;
});
fs.writeFileSync(path.join(dir,'session_index.jsonl'),threads.map(t=>JSON.stringify(t)).join('\n')+'\n');
for(const t of ['Dot',' DOT ','Dot - ChatGPT','ChatGPT — Dot','\u200bＤｏｔ'])assert(dotPage(t));
assert(!dotPage('了解 Dot 怎么用'));
assert.equal(matchingId(threads,['ChatGPT','Dot','甲对话']),'');
assert.equal(matchingId(threads,['ChatGPT','甲对话','乙对话']),'');
assert.equal(matchingId(threads,['ChatGPT','了解 Dot 怎么用','Dot']),threads[3].id);
async function run(){
 const c=spawn(process.execPath,[file],{windowsHide:true,env:{...process.env,CODEX_HOME:dir,CODEX_THREAD_ID:threads[0].id},stdio:['pipe','pipe','inherit']});
 const lines=createInterface({input:c.stdout})[Symbol.asyncIterator]();
 const send=obj=>c.stdin.write(JSON.stringify(obj)+'\n');
 let seq=0;
 const header=async values=>{
    send({cmd:'header',values,binding:++seq});
    const m=JSON.parse((await lines.next()).value);
    assert.equal(m.binding,seq);return m;
 };
 const empty=m=>{assert(!m.matched);assert.deepEqual(m.items,[])};
 const check=(m,n)=>{assert(m.matched);assert.equal(m.items[0].label,'问题'+n);assert.equal(m.items[1].heads[0].title,'章节'+n)};
 const timer=setTimeout(()=>{c.kill();process.exitCode=1;console.error('timeout '+seq)},6000);
 try{
    empty(await header(['ChatGPT','Dot','甲对话']));
    const a=await header(['ChatGPT','甲对话']);check(a,0);
    empty(await header([]));
    fs.appendFileSync(records[0],JSON.stringify({type:'event_msg',payload:{type:'task_complete'}})+'\n');
    send({cmd:'extra',mode:'list',seq:1,serial:a.serial});
    send({cmd:'header',values:['ChatGPT','甲对话'],binding:seq-1});
    await new Promise(r=>setTimeout(r,145));
    const b=await header(['ChatGPT','乙对话']);check(b,1);assert.notEqual(a.serial,b.serial);
    send({cmd:'extra',mode:'list',seq:2,serial:b.serial});
    const extra=JSON.parse((await lines.next()).value).extra;
    assert.equal(extra.seq,2);assert.equal(extra.serial,b.serial);assert.equal(extra.logs.length,1);
    for(const title of ['未匹配','同名','记录缺失','Dot'])empty(await header(['ChatGPT',title]));
    check(await header(['ChatGPT','了解 Dot 怎么用']),3);
    empty(await header(['ChatGPT','Dot']));
    check(await header(['ChatGPT','甲对话']),0);
    console.log('PASS isolated reader: startup in Dot, revoked watcher, stale logs, no fallback, missing and duplicate chats, verified return.');
 }finally{c.stdin.end();clearTimeout(timer);if(c.exitCode===null)await once(c,'exit')}
}
run().catch(err=>{console.error(err);process.exitCode=1});
