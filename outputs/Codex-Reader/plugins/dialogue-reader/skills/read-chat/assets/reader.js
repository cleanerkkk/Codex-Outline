(()=>{
'use strict';
const {Rail,el,button,icon,clean,getHeadings,locate}=globalThis.ConvoReaderNav;
const $=id=>document.getElementById(id);
const root=$('reader'),scroll=$('scroll'),pages=$('pages'),foot=$('foot'),options=$('options'),modal=$('log');
const narrow=matchMedia('(max-width:675px)');
const get=(key,otherwise)=>{try{return JSON.parse(localStorage.getItem(key))??otherwise}catch{return otherwise}};
const put=(k,x)=>{try{localStorage.setItem(k,JSON.stringify(x))}catch{}};
let token=location.hash.slice(1);
try{if(token.length===64){sessionStorage.setItem('reading.session',token);if(sessionStorage.getItem('reading.session')===token)history.replaceState(null,'',location.pathname)}else token=sessionStorage.getItem('reading.session')||''}catch{}
let data=null,items=[],ready=false,sticky=null,paused=false,stamp=0,noticeEnd,logSerial=0,goingBack=[],refreshing=false;
let anchor=null,saveTimer,size=get('reader.font',16);
const stored=new Map(),modes={tools:0,talk:0,rules:0};
const extras={tools:null,talk:null,rules:null};
let navVisible=!narrow.matches;
const labels={exec:'执行任务',wait:'等待结果',exec_command:'运行命令',apply_patch:'文件修改',request_user_input_async:'询问偏好',send_message_to_user_async:'发送进度',web_run:'查询资料',web_search:'查找资料',view_image:'查看图片',write_stdin:'查看执行结果'};
function formatTime(s,second=false){const d=new Date(s);return isNaN(+d)?'':d.toTimeString().slice(0,second?8:5)}
function note(t){clearTimeout(noticeEnd);$('notice').textContent=t;$('notice').hidden=false;noticeEnd=setTimeout(()=>$('notice').hidden=true,3600)}
const endpoint=async(p)=>{
  const r=await fetch('/api/'+p,{headers:{'X-Reader-Key':token},cache:'no-store',referrerPolicy:'no-referrer',signal:AbortSignal.timeout(15000)});
  if(!r.ok)throw Error(String(r.status));
  return r.status===204?null:r.json();
};
const nav=new Rail($('rail'),{go:jump});
function showNav(yes){
  navVisible=yes;root.classList.toggle('nonav',!yes);$('veil').hidden=!(yes&&narrow.matches);
  $('showNav').setAttribute('aria-expanded',String(yes));
  if(yes)nav.reflow();
}
function switchNav(){preserve(()=>showNav(!navVisible))}
$('showNav').append(icon('side',19));$('showNav').onclick=switchNav;$('veil').onclick=()=>showNav(false);
showNav(navVisible);
$('more').append(icon('more',15),'扩展');$('back').append(icon('back',17));$('closeLog').append(icon('close'));
function openOptions(yes){options.hidden=!yes;$('more').setAttribute('aria-expanded',String(yes));if(yes&&narrow.matches)showNav(false)}
$('more').onclick=()=>openOptions(options.hidden);
document.addEventListener('pointerdown',e=>{if(!options.contains(e.target)&&!$('more').contains(e.target))openOptions(false)});
document.addEventListener('keydown',e=>{
  if(modal.open)return;
  if(e.key==='Escape'){if(!options.hidden)openOptions(false);else if(narrow.matches)showNav(false)}
  if(e.altKey&&e.key.toLowerCase()==='q'){e.preventDefault();switchNav()}
});
$('small').onclick=()=>change(-1);$('large').onclick=()=>change(1);
function change(delta){
  size=Math.min(23,Math.max(13,size+delta));put('reader.font',size);
  preserve(()=>{root.style.setProperty('--fs',size+'px');$('small').disabled=size<=13;$('large').disabled=size>=23});
  if(delta)note('正文字号 '+size);
}
change(0);
function renderMD(node,source){
  const math=[];
  const key='MATH'+crypto.getRandomValues(new Uint32Array(1))[0]+'Q';
  const prepared=source.replace(/(^\x60{3,}|^~{3,})[^\n]*\n[\s\S]*?^\1[ \t]*(?=\n|$)|\x60+[^\x60\n]*\x60+|\\\[[\s\S]*?\\\]|\\\([^\n]*?\\\)|\$\$[\s\S]*?\$\$|(?<![\w$\\])\$(?![ $\n])[^$\n]{1,800}?(?<!\s)\$(?!\d)/gm,m=>{
    if(m[0]==='\x60'||m[0]==='~')return m;
    const i=math.push(m)-1;return key+i+'Z';
  });
  try{
    const raw=marked.parse(prepared,{gfm:true,breaks:true,async:false});
    const safe=DOMPurify.sanitize(raw,{ALLOWED_TAGS:['p','br','em','strong','del','s','b','i','blockquote','ul','ol','li','table','td','th','thead','tbody','tr','a','code','pre','hr','h1','h2','h3','h4','h5','h6','sub','sup','mark','kbd','div','span'],ALLOWED_ATTR:['href','start','colspan','rowspan'],ALLOW_DATA_ATTR:false,ALLOW_ARIA_ATTR:false,RETURN_DOM_FRAGMENT:true});
    node.append(safe);
    for(const a of node.querySelectorAll('a')){
      const href=a.getAttribute('href')||'';
      if(!/^https?:\/\/[^\s]+$/i.test(href)){a.replaceWith(...a.childNodes);continue}
      a.target='_blank';a.rel='noreferrer noopener';
    }
    for(const t of node.querySelectorAll('table')){const wrapper=el('div','tablewrap');t.before(wrapper);wrapper.append(t)}
    if(math.length){
      const walker=document.createTreeWalker(node,NodeFilter.SHOW_TEXT);
      const re=new RegExp(key+'(\\d+)Z','g');
      while(walker.nextNode()){
        const n=walker.currentNode;
        if(n.data.includes(key))n.data=n.data.replace(re,(_,i)=>math[i]||'');
      }
      renderMathInElement(node,{delimiters:[{left:'$$',right:'$$',display:true},{left:'\\[',right:'\\]',display:true},{left:'\\(',right:'\\)',display:false},{left:'$',right:'$',display:false}],throwOnError:false,trust:false,maxExpand:500,maxSize:20,strict:'ignore'});
    }
  }catch{node.textContent=source}
}
function buildArticle(m,no){
  const box=el('article');box.dataset.mid=m.id;box.dataset.role=m.role;
  const header=el('div','byline'),body=el('div','body');
  header.append(el('span','mark'),el('span','who',m.role==='user'?'提问':'回答'),el('span','id',String(no).padStart(2,'0')),el('time','time',formatTime(m.time)));
  if(m.role==='user')body.textContent=m.text;else renderMD(body,m.text);
  box.append(header,body);
  const first=clean(body.firstElementChild?.innerText||body.firstElementChild?.textContent||body.textContent);
  return {node:box,body,role:m.role,text:m.text,label:first.slice(0,160),id:m.id,headings:m.role==='user'?[]:getHeadings(body)};
}
function render(){
  if(!data)return;
  const snapshot=position(),oldTop=scroll.scrollTop;
  const open=new Set([...pages.querySelectorAll('details[open]')].map(d=>d.dataset.fold));
  const want=[];let n=0;const nodes=[];
  if(extras.rules?.length){
    const r=fold('rules','项目规则 · AGENTS.md',true);
    for(const t of extras.rules)r.append(el('div','talkrow',t));
    r.classList.add('rulesGroup');nodes.push(r);
  }
  for(const t of data.turns){
    for(const m of t.items){
      n++;
      let record=stored.get(m.id);
      if(!record||record.text!==m.text||record.role!==m.role){record=buildArticle(m,n);stored.set(m.id,record)}
      want.push(record);nodes.push(record.node);
    }
    if(extras.talk?.[t.id]?.length||extras.tools?.[t.id]?.length){
      const x=el('section','extras');x.dataset.extra=t.id;
      const talks=extras.talk?.[t.id]||[],tools=extras.tools?.[t.id]||[];
      if(talks.length){
        const d=fold(t.id+'talk','公开进度 · '+talks.length+' 条',open.has(t.id+'talk'));
        for(const msg of talks){
          const row=el('div','talkrow');row.append(el('span','timechip',formatTime(msg.time,true)),msg.text);d.append(row);
        }
        x.append(d);
      }
      if(tools.length){
        const d=fold(t.id+'tools','工具日志 · '+tools.length+' 条',open.has(t.id+'tools'));
        for(const log of tools){
          const b=button(log.name,null,()=>showLog(log),'logrow');
          b.append(el('span','timechip',formatTime(log.time,true)),el('strong',null,labels[log.name]||log.name),el('small',null,!log.done?'等待中':log.error?'有错误':log.clipped?'原记录已截断':log.duration!=null?(log.duration/1000).toFixed(1)+' 秒':'已返回'),icon('arrow',14));d.append(b)
        }
        x.append(d);
      }
      nodes.push(x);
    }
  }
  for(let i=0;i<nodes.length;i++)if(pages.children[i]!==nodes[i])pages.insertBefore(nodes[i],pages.children[i]||null);
  while(pages.children.length>nodes.length)pages.lastElementChild.remove();
  const valid=new Set(want.map(x=>x.id));for(const id of stored.keys())if(!valid.has(id))stored.delete(id);
  items=want;
  const state=data.turns.at(-1)?.status;
  foot.textContent=items.length?(state==='active'?'对话进行中，回答完成后自动更新':state==='stopped'?'本轮已中断':'已经读到最后'):'暂时没有可显示的消息';
  if(!ready){
    ready=true;nav.update(items);
    const saved=get('reader.'+data.tid,null);
    if(saved&&stored.has(saved.id)){restore(saved);note('已回到上次阅读的位置')}
    else scroll.scrollTop=0;
  }else{
    if(nav.items.length!==items.length||nav.items.some((v,i)=>v!==items[i]))nav.update(items);
    if(snapshot)restore(snapshot);else scroll.scrollTop=oldTop;
  }
  update();
}
function fold(id,title,open){const d=el('details','fold');d.dataset.fold=id;d.open=open;d.append(el('summary',null,title));d.addEventListener('toggle',requestUpdate);return d}
function where(){return locate(items,scroll.getBoundingClientRect().top+Math.min(105,Math.max(48,scroll.clientHeight*.16)))}
function position(){
  if(!ready||!items.length||!scroll.clientHeight||!scroll.clientWidth)return null;
  const {m,h}=where();if(!m)return null;
  const top=scroll.getBoundingClientRect().top;
  let block=-1,node=m.node;
  const blocks=m.body.children;
  for(let i=0;i<blocks.length;i++){if(blocks[i].getBoundingClientRect().top>top+3)break;block=i;node=blocks[i]}
  return {id:m.id,block,h,y:node.getBoundingClientRect().top-top,st:scroll.scrollTop};
}
function align(node,offset=14){
  if(!node)return;
  const top=scroll.getBoundingClientRect().top;
  const aim=Math.max(0,scroll.scrollTop+node.getBoundingClientRect().top-top-offset);
  const without=scroll.scrollHeight-foot.clientHeight+72;
  foot.style.minHeight=Math.max(72,Math.ceil(aim+scroll.clientHeight-without+72))+'px';
  scroll.scrollTop=aim;
}
function restore(a){
  const m=stored.get(a?.id);
  if(!m)return;
  const node=a.block>=0?m.body.children[a.block]:null;
  align(node||m.node,a.y);
}
function preserve(f){
  const before=position();f();
  if(before){restore(before);update()}
}
function jump(id,i=-1){
  const m=stored.get(id);if(!m)return;
  const prev=position();if(prev)goingBack.push(prev);
  if(goingBack.length>30)goingBack.shift();$('back').disabled=!goingBack.length;
  if(narrow.matches)showNav(false);
  const target=m.headings[i]?.node||m.node;
  align(target,i>-1?21:6);
  sticky={id,i,y:scroll.scrollTop};
  if(!matchMedia('(prefers-reduced-motion:reduce)').matches)target.animate?.([{backgroundColor:'var(--spot)'},{backgroundColor:'transparent'}],{duration:850});
  update();
}
$('back').onclick=()=>{const prev=goingBack.pop();sticky=null;if(prev)restore(prev);$('back').disabled=!goingBack.length;update()};
let scheduled=false;
function requestUpdate(){if(!scheduled){scheduled=true;requestAnimationFrame(()=>{scheduled=false;update()})}}
function remember(){if(!paused&&anchor&&data)put('reader.'+data.tid,anchor)}
function update(){
  if(!ready||paused||!scroll.clientHeight||!items.length)return;
  const loc=where();
  if(sticky&&Math.abs(scroll.scrollTop-sticky.y)>2)sticky=null;
  const m=(sticky&&stored.get(sticky.id))||loc.m,h=sticky?sticky.i:loc.h;
  if(!m)return;
  const outline=globalThis.ConvoReaderNav.outlineFor(items,m,scroll.getBoundingClientRect().top,scroll.clientHeight);
  nav.setCurrent(m.id,h,false,outline.id);
  $('where').textContent=(m.role==='user'?'提问':'回答')+' '+(items.indexOf(m)+1)+' / '+items.length+(m.headings[h]?'   ·   '+m.headings[h].text:'');
  const bottom=pages.offsetHeight-scroll.clientHeight;
  $('bar').style.width=Math.min(100,Math.max(0,100*scroll.scrollTop/Math.max(1,bottom)))+'%';
  anchor=position();clearTimeout(saveTimer);saveTimer=setTimeout(remember,300);
}
scroll.addEventListener('scroll',requestUpdate,{passive:true});
narrow.addEventListener('change',()=>{showNav(!narrow.matches);if(anchor)restore(anchor)});
let oldW=scroll.clientWidth;
new ResizeObserver(()=>{if(!scroll.clientHeight||paused)return;if(scroll.clientWidth!==oldW){oldW=scroll.clientWidth;if(anchor)restore(anchor)}requestUpdate()}).observe(scroll);
document.addEventListener('visibilitychange',()=>{
  if(document.hidden){remember();paused=true;modal.close();return}
  const a=anchor;paused=false;requestAnimationFrame(()=>{if(a)restore(a);update();refresh()})
});
window.addEventListener('pagehide',remember);
async function loadExtras(){
  const m=++stamp;
  const fields=Object.keys(modes).filter(key=>$(key).checked);
  const reply=await Promise.all(fields.map(key=>endpoint(key)));
  if(stamp!==m)return false;
  for(const key in extras)extras[key]=null;
  fields.forEach((key,i)=>extras[key]=reply[i]);return true
}
for(const name of Object.keys(modes)){
  $(name).onchange=async()=>{
    try{
      if(await loadExtras()){
        render();openOptions(false);
        if($(name).checked){
          const turn=data.turns.find(t=>t.items.some(m=>m.id===nav.current));
          const target=name==='rules'?pages.querySelector('[data-fold="rules"]'):
            (turn&&pages.querySelector('[data-fold="'+turn.id+name+'"]')||pages.querySelector('[data-fold$="'+name+'"]'));
          if(target){const previous=position();if(previous){goingBack.push(previous);$('back').disabled=false}target.open=true;align(target,12);requestUpdate()}
          else note('本次对话暂无此类内容')
        }
      }
    }catch{note('读取失败，请重新打开对话阅读。')}
  }
}
$('closeLog').onclick=()=>modal.close();
modal.addEventListener('close',()=>{logSerial++;$('rawView').replaceChildren();$('logMsg').replaceChildren()});
modal.addEventListener('click',e=>{if(e.target===modal){const r=modal.getBoundingClientRect();if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)modal.close()}});
async function showLog(log,raw=false){
  const serial=++logSerial;
  modal.querySelector('h3').textContent=(labels[log.name]||'工具调用')+' · '+log.name;
  modal.querySelector('small').textContent=formatTime(log.time,true)+'  ·  '+(log.done?'已记录 '+(log.length||0).toLocaleString()+' 字符':'等待返回');
  if(!modal.open)modal.showModal();
  const v=$('rawView'),msg=$('logMsg');msg.replaceChildren();v.textContent='正在读取…';
  try{
    const result=await endpoint('log/'+log.id+(raw?'/raw':''));
    if(serial!==logSerial||!modal.open)return;
    v.replaceChildren();
    if(result.clipped)msg.append(el('div',null,'客户端保存时已截断。下方是记录里现存的全部文字。'));
    if(!raw)msg.append(el('div',null,'仅限本机阅读。自动遮挡可能遗漏凭据，复制或分享前请检查。'));
    if(result.masked){
      const reveal=button(raw?'重新隐藏':'仅本条显示原文',null,()=>showLog(log,!raw),'rawtoggle');
      reveal.textContent=reveal.title;
      msg.append(raw?'本条原文可能含凭据，关闭后会重新遮挡。':'已遮挡疑似凭据。',reveal)
    }
    for(const [title,body] of [['调用原文',result.input],['返回内容',result.output]]){
      const cap=el('div','logcap'),pre=el('pre','rawblock',body||'（没有文本记录）');
      const copy=button('复制'+title,null,async()=>{
        try{await navigator.clipboard.writeText(body);copy.textContent='已复制'}catch{const range=document.createRange();range.selectNodeContents(pre);window.getSelection().removeAllRanges();window.getSelection().addRange(range);copy.textContent='按 Ctrl+C 复制'}
      },'copy');copy.textContent='复制';cap.append(el('b',null,title),copy);v.append(cap,pre)
    }
    modal.scrollTop=0;
  }catch{v.textContent='暂时无法读取这条记录。'}
}
let failures=0;
async function refresh(){
  if(refreshing||paused)return;refreshing=true;
  try{
    const next=await endpoint('thread'+(data?'?v='+data.version:''));
    if(failures){note('已重新连接');failures=0}
    if(next){
      const before=data;
      data=next;
      $('rules').disabled=!data.ruleCount;$('tools').disabled=!data.turns.some(t=>t.toolCount);$('talk').disabled=!data.turns.some(t=>t.progressCount);
      const changed=!before||before.turns.length!==data.turns.length||data.turns.some((t,i)=>{const p=before?.turns[i];return !p||t.status!==p.status||t.items.length!==p.items.length||t.items.some((x,j)=>x.text!==p.items[j]?.text)});
      if(Object.keys(extras).some(k=>$(k).checked)){if(await loadExtras())render()}
      else if(changed)render();
    }
  }catch{
    failures++;
    if(!ready||failures===2)foot.textContent='连接已断开，请在本机 Codex 对话中重新说“打开阅读目录”。';
    if(failures===2)note('本机服务已断开，已显示的内容仍可阅读。')
  }finally{refreshing=false}
}
foot.textContent='正在整理对话…';
refresh();setInterval(refresh,3000);
})();
