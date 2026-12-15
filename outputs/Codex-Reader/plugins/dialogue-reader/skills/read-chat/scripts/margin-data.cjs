'use strict';
const {Tail,findFile}=require('./transcript.cjs');
const {lexer}=require('../assets/lib/marked.js');
const id=process.env.CODEX_THREAD_ID||process.env.CODEX_SESSION_ID;
const text=s=>String(s||'').replace(/!\[.*?\]\(.*?\)/g,'').replace(/\[(.*?)\]\([^\n]+?\)/g,'$1').replace(/[\x60*~]/g,'').replace(/^\s*(?:#+|[-•>])\s*/gm,'').replace(/\s+/g,' ').trim();
// Used only to bring a virtualized question back into the host's loaded range.
// The final landing point is measured from the question's own text.
function estimateRows(text,role) {
 let rows=role==='user'?3:4;
 for(const line of text.split('\n')){
   if(!line.trim()){rows+=0.35;continue}
   const width=line.replace(/[^\x00-\xff]/g,'xx').length;
   rows+=Math.max(1,Math.ceil(width/(role==='user'?57:92)));
   if(/^#{1,6}\s/.test(line))rows+=1.15;
 }
 return Math.round(rows*10)/10;
}
// Keep multiline math out of Markdown heading detection. For example a
// display equation split at "=" must not turn its left side into a title.
// Fences are left intact, and no user/assistant text on disk is rewritten.
function outlineSource(src) {
 if(!/\\\[|\$\$|\\begin\s*\{|\\\(/.test(src))return src;
 const lines=src.split('\n');
 let close='',fence='',start=-1;
 for(let i=0;i<lines.length;i++){
   const q=lines[i].replace(/^(?: {0,3}> ?)+/,'').trim();
   const run=/^(\x60{3,}|~{3,})(.*)$/.exec(q);
   if(fence){
     if(run&&run[1][0]===fence[0]&&run[1].length>=fence.length&&!run[2].trim())fence='';
     continue;
   }
   if(run&&!close){fence=run[1];continue;}
   if(!close){
     const open=/^(?:(?:[-+*]|\d+\.)\s+)?(\\\[|\$\$|\\\(|\\begin\s*\{(?:equation|align|aligned|alignat|gather|gathered|split|multline|displaymath|math|flalign|cases|[bpvV]?matrix)\*?\})/.exec(q);
     if(!open)continue;
     const mark=open[1];
     close=mark==='\\['?'\\]':mark==='\\('? '\\)':mark==='$$'?'$$':mark.replace('begin','end');
     start=i;
     if(q.indexOf(close,open[0].length)<0)continue;
   }else if(q.indexOf(close)<0){
     // Incomplete streaming math must never swallow a later real heading.
     if(/^#{1,6}\s+/.test(q)||run){start=-1;close='';if(run)fence=run[1];}
     continue;
   }
   for(let j=start;j<=i;j++)lines[j]='';
   close='';start=-1;
 }
 return lines.join('\n');
}
function headingLabel(token){
 const setext=!/^ {0,3}#{1,6}(?:\s|$)/.test(token.raw||'');
 if(setext&&/(?:\\\[|\$\$|\\(?:begin|operatorname|underbrace|overbrace|frac|boxed|left|right)\b)/.test(token.text))return '';
 return text(token.text).replace(/\\\((.*?)\\\)/g,'$1').replace(/\\(?:mathrm|text|operatorname|mathbf)\{([^{}]+)\}/g,'$1');
}
function index(data){
  const items=[];
  for(const turn of data.turns){
    for(const it of turn.items){
      const row={id:it.id,role:it.role,label:it.role==='user'?it.text:text(it.text).slice(0,95),heads:[],cues:[],units:estimateRows(it.text,it.role)};
      if(it.role==='assistant'){
        let idx=-1;const keys=new Set();
        const cue=t=>{
          for(const piece of [t,...String(t).split(/\n|(?:\*\*|\x60|\]\([^)]*\))/)]){
            const s=text(piece).slice(0,86);
            if(s.length>=5&&!keys.has(s)){row.cues.push({text:s,h:idx});keys.add(s)}
          }
        };
        function walk(tokens){
          for(const t of tokens){
            if(t.type==='heading'){
              const plain=headingLabel(t);if(plain){idx=row.heads.length;row.heads.push({title:plain.slice(0,230),level:t.depth});cue(t.text)}
            }else if(t.type==='list')t.items.forEach(e=>walk(e.tokens));
            else if(t.type==='blockquote')walk(t.tokens);
            else if(t.type==='table')for(const body of [t.header,...t.rows])body.forEach(c=>cue(c.text));
            else if(t.type!=='html'&&t.text)cue(t.text);
          }
        }
        try{walk(lexer(outlineSource(it.text)))}catch{}
        if(row.cues.length>850){const step=row.cues.length/850;row.cues=Array.from({length:850},(_,i)=>row.cues[Math.floor(i*step)])}
      }
      items.push(row);
    }
  }
  return items;
}

const fs=require('node:fs'),path=require('node:path'),os=require('node:os');
const titleKey=s=>String(s||'').normalize('NFKC').replace(/[\u200b-\u200f\ufffc]/g,'').replace(/\s+/g,' ').trim().toLowerCase();
const dotPage=name=>/^(?:(?:codex|chatgpt)\s*[-–—|·]\s*)?dot(?:\s*[-–—|·]\s*(?:codex|chatgpt))?$/.test(titleKey(name));
function matchingId(index,candidates){
  if(!candidates.length||dotPage(candidates[candidates.length>1?1:0]))return '';
  const exact=new Map();
  for(const x of index){
    if(!x.id||!x.thread_name)continue;
    const key=titleKey(x.thread_name);if(key.length<2)continue;
    if(!exact.has(key))exact.set(key,new Set());
    exact.get(key).add(x.id);
  }
  const matches=new Set();
  for(const text of candidates){
    const key=titleKey(text).replace(/^(?:codex|chatgpt)\s+[-—|]\s+/,'').replace(/\s+[-—|]\s+(?:codex|chatgpt)$/,'');
    if(!key||/^(?:dot|codex|chatgpt)$/.test(key))continue;
    const found=exact.get(key);
    if(found&&found.size>1)return '';
    if(found)matches.add([...found][0]);
  }
  return matches.size===1?[...matches][0]:'';
}
if(require.main===module){
  const home=process.env.CODEX_HOME||path.join(os.homedir(),'.codex');
  const idx=path.join(home,'session_index.jsonl');
  let active='',reader,prev='',threadNames=[],stamp=0,hints=[],matched=false,serial=0,binding=0;
  const completed=new Map();
  let watcher=null,timer=null;
  function watchActive(file){
    if(watcher)watcher.close();
    watcher=null;
    try{
      watcher=fs.watch(file,{persistent:false},()=>{if(!timer)timer=setTimeout(()=>{timer=null;refresh()},85)});
      watcher.on('error',()=>{});
    }catch{}
  }
  let dirty=true,lastBytes=-1,lastFile='';
  function pollIndex(){
    try{
      const stat=fs.statSync(idx);
      if(stamp===stat.mtimeMs)return;
      const latest=new Map();
      for(const l of fs.readFileSync(idx,'utf8').split('\n')){
        if(!l.trim())continue;
        try{const row=JSON.parse(l);if(row.id&&row.thread_name)latest.set(row.id,row)}catch{}
      }
      threadNames=[...latest.values()];stamp=stat.mtimeMs;dirty=true;
    }catch{}
  }
  function clear(){
    if(watcher)watcher.close();
    watcher=null;clearTimeout(timer);timer=null;
    if(reader)serial++;
    active='';reader=null;matched=false;prev='';lastFile='';lastBytes=-1;
    completed.clear();
  }
  function select(target){
    if(!target){clear();return}
    if(target!==active){
      try{reader=new Tail(findFile(target,home));}catch{clear();return}
      active=target;serial++;prev='';completed.clear();watchActive(reader.file);
    }
    matched=true;
  }
  const empty=()=>process.stdout.write(JSON.stringify({items:[],matched:false,primary:false,serial,binding})+'\n');
  function refresh(){
    if(!binding||!hints.length)return;
    try{
      pollIndex();
      if(dirty){
        select(matchingId(threadNames,hints));
        dirty=false;
        if(!reader){empty();return}
      }
      if(!reader)return;
      const bytes=fs.statSync(reader.file).size;
      if(reader.file===lastFile&&bytes===lastBytes&&prev)return;
      const db=reader.read();lastFile=reader.file;lastBytes=reader.size;
      const keys=db.turns.map(t=>(t.status||'')+':'+(t.items.length?t.items:t.legacy).map(m=>m.id+'-'+m.text.length).join(',')).join(':')+'|'+matched;
      if(keys!==prev){
        prev=keys;
        const items=[];
        for(const turn of db.summary().turns)for(const it of turn.items){
          const cached=completed.get(it.id);
          if(cached&&cached.original===it.text){items.push(cached.row);continue}
          const row=index({turns:[{items:[it]}]})[0];
          completed.set(it.id,{original:it.text,row});items.push(row);
        }
        const tail=items[items.length-1];
        if(tail&&tail.role==='user'&&db.cur&&['active','stopped'].includes(db.cur.status)){
          items[items.length-1]={...tail,pending:true};
        }
        process.stdout.write(JSON.stringify({items,matched,primary:active===id,serial,binding})+'\n');
      }
    }catch{clear();dirty=true;empty()}
  }
  const input=require('node:readline').createInterface({input:process.stdin});
  input.on('line',line=>{try{
    const obj=JSON.parse(line);
    if(obj.cmd==='header'&&Array.isArray(obj.values)){
      if(!Number.isSafeInteger(obj.binding)||obj.binding<=binding)return;
      binding=obj.binding;
      hints=obj.values.slice(0,22).map(v=>typeof v==='string'&&v.length<250?v:'');
      if(!hints.length||dotPage(hints[hints.length>1?1:0])){
        hints=[];clear();empty();return;
      }
      dirty=true;prev='';refresh();
    }
    if(obj.cmd==='extra'&&reader&&obj.serial===serial&&Number.isSafeInteger(obj.seq)){
      const db=reader.read(), send=(a)=>process.stdout.write(JSON.stringify({extra:{seq:obj.seq,serial,...a}})+'\n');
      if(obj.mode==='list'){
        const logs=Object.values(db.extra('tools')).flat().map((x,i)=>({id:x.id,label:(i+1)+'   '+x.name+'   '+(x.done?(x.length||0)+' 字符':'进行中')}));
        send({logs});
      }else if(obj.mode==='rules')send({body:db.extra('rules').join('\n\n')||'当前对话没有附带项目规则。'});
      else if(obj.mode==='talk')send({body:Object.values(db.extra('talk')).flat().map((x,j)=>(j+1)+'  '+x.text).join('\n\n')||'当前对话没有公开进度记录。'});
      else if(obj.mode==='log'&&/^l[0-9]+$/.test(obj.id)){
        const log=db.getLog(obj.id,obj.raw===true);
        if(log)send({body:'调用原文\r\n\r\n'+log.input+'\r\n\r\n────────\r\n\r\n返回内容\r\n\r\n'+log.output,masked:log.masked,clipped:log.clipped});
      }
    }
  }catch{}});
  input.on('close',()=>process.exit(0));process.stdout.on('error',()=>process.exit(0));
  // The active file watcher drives quick updates. This fallback also handles
  // imported files and machines where file notifications are unavailable.
  // A launch thread is not evidence of which document is being viewed.
  // Do not open any session until the active chat is uniquely identified.
  setInterval(refresh,1000);
}
module.exports={index,matchingId,dotPage};
