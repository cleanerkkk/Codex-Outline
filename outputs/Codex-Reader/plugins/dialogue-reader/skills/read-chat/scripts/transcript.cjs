'use strict';
// Only ordinary user text, explicit project instructions, public assistant
// phases and correlated tool pairs are eligible. No raw records reach the UI.
const fs=require('node:fs'), path=require('node:path'), os=require('node:os');
const {StringDecoder}=require('node:string_decoder');
function findFile(id,home=process.env.CODEX_HOME||path.join(os.homedir(),'.codex')){
  if(!/^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(id||''))throw Error('请在一个本机 Codex 对话里打开阅读目录。');
  const root=fs.realpathSync(path.join(home,'sessions'));
  const date=new Date(parseInt(id.replace(/-/g,'').slice(0,12),16));
  function inspect(d){
    let files;
    try{files=fs.readdirSync(d,{withFileTypes:true})}catch{return null}
    const f=files.find(e=>e.isFile()&&e.name.startsWith('rollout-')&&e.name.endsWith('-'+id+'.jsonl'));
    if(f){
      const abs=fs.realpathSync(path.join(d,f.name));
      const rel=path.relative(root,abs);
      if(rel.startsWith('..')||path.isAbsolute(rel))throw Error('会话路径无效。');
      return abs;
    }
    return null;
  }
  for(const off of [0,-1,1]){
    const d=new Date(date.getTime()+off*86400000);
    const a=inspect(path.join(root,String(d.getFullYear()),String(d.getMonth()+1).padStart(2,'0'),String(d.getDate()).padStart(2,'0')));
    if(a)return a;
  }
  // Older import dates may not correspond to the timestamp in the UUID.
  const dirs=(d)=>fs.readdirSync(d,{withFileTypes:true}).filter(e=>e.isDirectory()&&/^\d{2,4}$/.test(e.name)).map(e=>path.join(d,e.name)).sort().reverse();
  for(const y of dirs(root))for(const m of dirs(y))for(const d of dirs(m)){const f=inspect(d);if(f)return f}
  throw Error('当前聊天没有可用的本机 Codex 记录。');
}
const str=v=>typeof v==='string'?v:'';
const markdown=t=>str(t).replace(/\r\n/g,'\n').replace(/:codex-annotation\{[^}\n]*\}/g,'').replace(/<oai-mem-citation>[\s\S]*?<\/oai-mem-citation>/g,'').trim();
function question(t,userText=false){
  let text=str(t).trim().replace(/^(?:&#x20;)+/i,'').trim();
  if(!text || /^<(?:environment_context|permissions instructions|turn_aborted|skills_instructions|INSTRUCTIONS|user_instructions|subagent_notification|developer_instructions|image\b|\/image|app-context|skill>|system-reminder|memory|collaboration_mode|codex_apps_client_time_context|user_shell_command|agent_message)/i.test(text))return '';
  if(!userText&&/^<context>/.test(text))return '';
  if(text.startsWith('<send_user_message_question_reply>')){
    try{return JSON.parse(text.replace(/^<[^>]+>|<\/[^>]+>$/g,'')).map(a=>str(a.answer)).filter(Boolean).join('\n\n')}catch{return ''}
  }
  let quoted=[];
  if(text.startsWith('# Response annotations:')){
    let m=text.match(/<response-annotations>([\s\S]*?)<\/response-annotations>/);
    if(m)try{quoted=JSON.parse(m[1]).map(a=>str(a.annotation).trim()).filter(Boolean)}catch{}
    text=text.split(/## My request(?: for Codex)?:\s*/i).slice(1).join('\n');
  }
  if(/^#\s*(?:Files mentioned by the user|Context from my IDE setup|Context from my IDE|File paths mentioned by the user|IDE context)/i.test(text)){
    const after=text.split(/## My request(?: for Codex)?:\s*/i);
    text=after.length>1?after.slice(1).join('\n'):'';
  }
  return [...quoted,text.trim()].filter(Boolean).join('\n\n');
}
function safeToolName(p){
  let n=str(p.name);
  if(!/^[a-z0-9_.:-]{1,160}$/i.test(n))return 'tool';
  return n;
}
function outputText(v){
  if(typeof v==='string')return v;
  if(Array.isArray(v))return v.map(o=>typeof o==='string'?o:
    ['input_text','output_text','text'].includes(o?.type)?str(o.text):'〔非文本附件〕').join('\n');
  if(v&&typeof v==='object'&&typeof v.text==='string')return v.text;
  return '';
}
function mask(t){
  return str(t)
    .replace(/(\b(?:set-)?cookie\s*:\s*)[^\n\r]*/gi,'$1••••••')
    .replace(/(\b(?:password|passwd|cookie|secret|authorization|access_token|api[_-]?key|token)(?:\\+["']|["'])?\s*[:=]\s*\\+["'])([^\\\n"']+)/ig,'$1••••••')
    .replace(/\b(sk-(?:proj-|svcacct-)?[\w-]{15,}|gh[pousr]_[\w]{20,}|github_pat_[\w]{20,}|AKIA[A-Z0-9]{16}|xox[a-z]-[\w-]{12,}|eyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]{5,})/g,'••••••')
    .replace(/(\b(?:bearer|basic)\s+)[a-z0-9_./+=:-]{8,}/ig,'$1••••••')
    .replace(/((?:^|[\s"'?&;,({\\])(?:cookie|set-cookie|authorization|(?:[\w-]*[_-])?(?:api[_-]?key|secret|password|passwd|access[_-]?token|refresh[_-]?token|token|credential|private[_-]?key|session[_-]?id|signature|sig))["']?\s*[:=]\s*["']?)([^\s"',;&}]{4,})/gim,'$1••••••')
    .replace(/(https?:\/\/)[^/@\s]+:[^/@\s]+@/ig,'$1••••@')
    .replace(/(https?:\/\/(?:127\.0\.0\.1|localhost):\d+\/#)[\w-]{24,}/g,'$1••••••')
    .replace(/-----BEGIN [^-\n]*PRIVATE KEY-----[\s\S]*?-----END [^-\n]*PRIVATE KEY-----/g,'••••••');
}
class Conversation {
  constructor(){this.turns=[];this.rules=[];this.logs=new Map;this.calls=new Map;this.cur=null;this.next=0;this.version=0}
  start(id){
    this.cur={id:'t'+(this.turns.length+1),items:[],talk:[],tools:[],rules:[],legacy:[],status:'active'};
    this.turns.push(this.cur);
    this.version++;
  }
  ensure(){if(!this.cur)this.start()}
  push(role,text,time){
    if(!text)return;
    if(role==='user'&&this.cur&&this.cur.status!=='active')this.start();
    this.ensure();
    const item={role,text,id:this.cur.id+'m'+this.cur.items.length,time};
    this.cur.items.push(item);this.version++;
  }
  handle(r){
    if(!r||!r.payload)return;
    const p=r.payload,time=str(r.timestamp);
    if(r.type==='event_msg'){
      if(p.type==='task_started')this.start(p.turn_id);
      if(p.type==='user_message'&&str(p.message)){
        this.ensure();
        const legacy=question(p.message,true);
        if(legacy){this.cur.legacy.push({role:'user',text:legacy,id:this.cur.id+'q'+this.cur.legacy.length,time});this.version++;}
      }
      if(p.type==='thread_rolled_back'&&Number.isSafeInteger(p.num_turns)&&p.num_turns>0){
        for(const t of this.turns.splice(Math.max(0,this.turns.length-p.num_turns))){
          for(const x of t.tools)this.logs.delete(x.id);
        }
        this.cur=null;this.calls.clear();this.rules=[...new Set(this.turns.flatMap(t=>t.rules))];this.version++;
      }
      if(this.cur&&(p.type==='task_complete'||p.type==='turn_aborted')){
        if(p.type==='task_complete'&&str(p.last_agent_message)&&!this.cur.items.some(k=>k.role==='assistant'))
          this.push('assistant',markdown(p.last_agent_message),time);
        this.cur.status=p.type==='task_complete'?'done':'stopped';this.version++;
      }
      return;
    }
    if(r.type!=='response_item')return;
    if(p.type==='message'&&Array.isArray(p.content)){
      if(p.role==='user'){
        const kinds=p.internal_chat_message_metadata_passthrough?.content_item_kinds||[];
        const parts=[];let hasImage=false;
        p.content.forEach((c,i)=>{
          if(c.type==='input_image'){hasImage=true;return}
          if(c.type!=='input_text')return;
          const txt=str(c.text);
          if(kinds[i]==='agents_md.instructions'||(!kinds[i]&&/^# AGENTS\.md instructions/.test(txt))){
            const visible=txt.match(/<INSTRUCTIONS>([\s\S]*?)<\/INSTRUCTIONS>/)?.[1]?.trim();
            if(visible){this.ensure();if(!this.cur.rules.includes(visible))this.cur.rules.push(visible);if(!this.rules.includes(visible)){this.rules.push(visible);this.version++}}
            return;
          }
          if(kinds[i]&&kinds[i]!=='user.text')return;
          let body=question(txt,kinds[i]==='user.text');if(body)parts.push(body);
        });
        if(hasImage)parts.push('〔附图〕');
        if(parts.length)this.push('user',parts.join('\n\n'),time);
      }else if(p.role==='assistant'&&['final_answer','commentary'].includes(p.phase)){
        const txt=markdown(p.content.filter(c=>c.type==='output_text').map(c=>str(c.text)).join('\n'));
        if(!txt)return;
        if(p.phase==='final_answer')this.push('assistant',txt,time);
        else{this.ensure();this.cur.talk.push({text:txt,time});this.version++}
      }
      return;
    }
    if(['function_call','custom_tool_call'].includes(p.type)&&p.call_id){
      this.ensure();
      const name=safeToolName(p);
      const id='l'+(++this.next);
      const details={id,name,time,done:false};
      this.cur.tools.push(details);
      this.calls.set(p.call_id,id);
      this.logs.set(id,{details,input:str(p.input)||str(p.arguments),output:''});this.version++;return;
    }
    if(['function_call_output','custom_tool_call_output'].includes(p.type)){
      const id=this.calls.get(p.call_id),log=this.logs.get(id);
      if(!log)return;
      const chunk=outputText(p.output);
      log.output+=(log.output?'\n':'')+chunk;
      const d=log.details;d.done=true;d.length=log.output.length;
      d.clipped=/output truncated|tokens truncated|truncated output|output has been truncated/i.test(log.output);
      d.error=/^Script (?:failed|errored)|^Process exited with (?:exit )?code [1-9]|^Error: .+/m.test(log.output.slice(0,1100));
      const delta=Date.parse(time)-Date.parse(d.time);
      if(delta>=0)d.duration=delta;
      this.version++;
    }
  }
  summary(){
    return {version:this.version,turns:this.turns.filter(t=>t.items.length||t.legacy.length).map(({id,items,legacy,talk,tools,status})=>{
      const visible=items.some(x=>x.role==='user')?items:[...legacy,...items];
      return {id,items:visible,status,toolCount:tools.length,progressCount:talk.length};
    }),ruleCount:this.rules.length};
  }
  extra(name){
    if(name==='rules')return this.rules.map(mask);
    if(name==='tools'||name==='talk')return Object.fromEntries(this.turns.filter(t=>t.items.length||t.legacy.length).map(t=>[t.id,name==='talk'?t.talk.map(x=>({...x,text:mask(x.text)})):t.tools]));
    return null;
  }
  getLog(id,raw=false){
    const log=this.logs.get(id);
    if(!log)return null;
    const input=mask(log.input),output=mask(log.output);
    return {input:raw?log.input:input,output:raw?log.output:output,masked:input!==log.input||output!==log.output,clipped:!!log.details.clipped};
  }
}
class Tail{
  constructor(file){this.file=file;this.reset()}
  reset(){this.size=0;this.decoder=new StringDecoder('utf8');this.rest='';this.data=new Conversation}
  read(){
    const stat=fs.statSync(this.file);
    if(stat.size<this.size||this.ino!==stat.ino){this.reset();this.ino=stat.ino}
    if(stat.size===this.size)return this.data;
    let fd=fs.openSync(this.file,'r');
    try{
      const buf=Buffer.allocUnsafe(256*1024);
      while(this.size<stat.size){
        const n=fs.readSync(fd,buf,0,Math.min(buf.length,stat.size-this.size),this.size);if(!n)break;
        this.size+=n;
        const lines=(this.rest+this.decoder.write(buf.subarray(0,n))).split('\n');
        this.rest=lines.pop();
        for(const line of lines){
          if(!line||!(line.includes('"response_item"')||line.includes('"event_msg"')))continue;
          let o;try{o=JSON.parse(line)}catch{continue}
          this.data.handle(o);
        }
      }
    }finally{fs.closeSync(fd)}
    return this.data;
  }
}
module.exports={Conversation,Tail,findFile,mask};

