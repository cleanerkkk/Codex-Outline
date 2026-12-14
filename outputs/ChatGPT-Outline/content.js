(()=>{
'use strict';
if(window!==window.top||document.getElementById('dialogue-reader-host'))return;
const {Rail,el,button,icon,getHeadings,clean,locate}=globalThis.ConvoReaderNav;
const host=el('div');host.id='dialogue-reader-host';
const shadow=host.attachShadow({mode:'open'});
const css=el('style',null,globalThis.ConvoReaderStyles);
const root=el('div','cr webshell'),box=el('aside'),notice=el('div','stepnote');
notice.hidden=true;notice.setAttribute('role','status');
box.setAttribute('aria-label','对话阅读');
const launch=button('对话目录 · Alt + Q','list',()=>setOpen(true),'launch');
launch.append('目录');
shadow.append(css,root);root.append(box,launch,notice);document.documentElement.append(host);
const narrow=()=>innerWidth<1110;
let entries=[],route='',scroll=null,lastY=0,manual=null,anchor=null,restorePending=null,history=[],tick=0,frame=0,saveTimer=0,noteEnd=0,lastRun=0,globalPin=null,expanded=!narrow(),shouldTrack=true,storeName='',skipStore=false,misses=0,scheduledRestore=false;
const options={tools:false,talk:false,rules:false};
const nav=new Rail(box,{go:jump,close:()=>setOpen(false),options:()=>{nav.extra.hidden=!nav.extra.hidden;if(!nav.extra.hidden)drawExtras()},back:back});
const read=async name=>{try{return (await chrome.storage.local.get(name))[name]}catch{return null}};
const write=(name,v)=>{try{chrome.storage.local.set({[name]:v}).catch(()=>{})}catch{}};
const marks=el('nav','marks'),fly=el('div','bubble'),questionLabel=button('全部问答',null,()=>full(true),'q-label');questionLabel.textContent='问答';
marks.setAttribute('aria-label','问答刻度');fly.hidden=true;root.append(marks,fly);
const viewToggle=button('切换问答与标题',null,()=>full(!box.classList.contains('full')),'show-all');
nav.count.after(viewToggle);
let gutter=200,picked=null;
function full(flag){
  box.classList.toggle('full',flag);viewToggle.textContent='标题';viewToggle.hidden=!flag;
  box.querySelector('.railname').textContent=flag?'全部问答':'回答目录';
  if(flag){nav.count.textContent=entries.length+' 条';setOpen(true,false);nav.reflow()}
  else{nav.filter.value='';nav.draw();nav.count.textContent=nav.headingButtons?.length?nav.headingButtons.length+' 节':'';}
}
function geometry(){
  const r=document.querySelector('main')?.getBoundingClientRect();
  const origin=Math.max(0,r?.left||0);
  const n=entries.find(m=>m.role==='assistant')?.node;
  const body=n?.querySelector('.markdown')||n;
  const edge=body?.getBoundingClientRect().left??(origin+Math.max(0,((r?.width||innerWidth)-750)/2));
  const start=origin+(innerWidth<730?9:52);
  gutter=Math.min(282,edge-start-22);
  const width=gutter>=182?gutter:Math.min(270,innerWidth-66);
  root.style.setProperty('--panel-left',Math.round(start+Math.max(0,gutter>=182?edge-start-width-32:0))+'px');
  root.style.setProperty('--panel-width',Math.round(width)+'px');
  root.style.setProperty('--panel-top',Math.min(170,Math.max(68,innerHeight*.16))+'px');
  root.style.setProperty('--ticks-left',Math.round(origin+14)+'px');
  root.style.setProperty('--ticks-top',Math.min(120,Math.max(58,innerHeight*.11))+'px');
  box.classList.toggle('floating',gutter<182);
}
function drawTicks(){
  const frag=document.createDocumentFragment(),prev=marks.scrollTop;frag.append(questionLabel);
  for(const m of entries.filter(item=>item.role==='user')){
    const msg=m.text||m.label;
    const b=button(msg,null,()=>{fly.hidden=true;jump(m.id)},'tick '+(m.role==='user'?'question':'answer'));
    b.removeAttribute('title');b.dataset.msgid=m.id;b.append(el('i'));
    const show=()=>{const r=b.getBoundingClientRect();fly.textContent=msg;fly.hidden=false;fly.style.left=(r.right+6)+'px';fly.style.top=Math.max(5,Math.min(innerHeight-115,r.top-13))+'px'};
    b.onpointerenter=show;b.onfocus=show;b.onpointerleave=b.onblur=()=>fly.hidden=true;
    frag.append(b);
  }
  marks.replaceChildren(frag);marks.scrollTop=prev;picked=null;geometry();
}
function nativeAvailable(){
   const main=document.querySelector('main')||document.body;
   return [...main.querySelectorAll('nav[aria-label="用户消息"],nav[aria-label="User messages"],[data-thread-user-message-navigation-item-id],button[aria-label^="跳转到用户消息 "],button[aria-label^="Jump to user message "]')].some(visible);
}
function focusReading(m,h){
  if(!m)return;
  if(m.role==='assistant'&&m.headings.length&&h<0)h=0;
  const start=offset(),a=globalThis.ConvoReaderNav.outlineFor(entries,m,start,scroll?.clientHeight||innerHeight);
  nav.setCurrent(m.id,h,false,a.id);
  box.classList.toggle('noheads',!a.headings.length);
  if(!box.classList.contains('full'))nav.count.textContent=a.headings.length?a.headings.length+' 节':'';
  if(picked===m.id)return;
  picked=m.id;const index=entries.slice(0,entries.indexOf(m)+1).filter(item=>item.role==='user').length;
  for(let j=1;j<marks.children.length;j++){
    const b=marks.children[j];b.classList.toggle('on',j===index);b.classList.toggle('near',Math.abs(j-index)===1);
    if(j===index){b.setAttribute('aria-current','location');if(b.offsetTop<marks.scrollTop||b.offsetTop>marks.scrollTop+marks.clientHeight-13)marks.scrollTop=Math.max(0,b.offsetTop-marks.clientHeight*.48)}
    else b.removeAttribute('aria-current');
  }
}
full(false);


const visible=n=>n.isConnected&&!n.closest('template,script,style,[hidden],[aria-hidden="true"],[inert]')&&n.getClientRects().length>0;
function setOpen(flag,remember=true){
  expanded=flag;box.hidden=!flag;launch.hidden=flag;nav.extra.hidden=true;
  if(remember&& !narrow()){globalPin=flag;write('reader.expand',flag)}
  if(flag)nav.reflow();
}
setOpen(expanded,false);
function message(s){clearTimeout(noteEnd);notice.textContent=s;notice.hidden=false;noteEnd=setTimeout(()=>notice.hidden=true,2400)}
function pageScroll(n){
  for(let p=n?.parentElement;p&&p!==document.body&&p!==document.documentElement;p=p.parentElement){
    if(/auto|scroll|overlay/.test(getComputedStyle(p).overflowY)&&p.clientHeight>80)return p;
  }
  return document.scrollingElement||document.documentElement;
}
const offset=()=>scroll===document.scrollingElement?0:Math.max(0,scroll?.getBoundingClientRect().top||0);
function line(){return offset()+Math.min(138,Math.max(76,(scroll?.clientHeight||innerHeight)*.20))}
function aligned(node,y){
  if(!scroll||!node||!visible(node))return;
  const next=scroll.scrollTop+node.getBoundingClientRect().top-offset()-y;
  scroll.scrollTo({top:Math.max(0,next),behavior:'instant'});
}
function pulse(node){
  if(!matchMedia('(prefers-reduced-motion:reduce)').matches)
    node.animate?.([{backgroundColor:'rgba(78,186,145,.21)'},{backgroundColor:'transparent'}],{duration:900});
}
function remember(){
  if(!scroll||!entries.length)return null;
  const focus=locate(entries,line());
  const m=(manual&&entries.find(x=>x.id===manual.id))||focus.m;
  const h=manual?.i??focus.h;
  if(!m)return null;
  const n=m.headings[h]?.node||m.node;
  return {id:m.id,h,y:Math.round(n.getBoundingClientRect().top-offset()),st:Math.round(scroll.scrollTop)};
}
function save(){
  if(!anchor||!shouldTrack||!storeName||skipStore||restorePending)return;
  // Only message identifiers, geometry and a local expiry are persisted.
  write(storeName,{...anchor,at:Date.now()});
}
function goToSaved(a){
  if(!a||!scroll)return false;
  const m=entries.find(x=>x.id===a.id);if(!m)return false;
  if(a.h>=0&&!m.headings[a.h])return false;
  aligned(m.headings[a.h]?.node||m.node,a.y);
  manual={id:m.id,i:a.h,y:scroll.scrollTop};
  return true;
}
function back(){
  if(!history.length){message('还没有跳转记录');return}
  restorePending=null;
  if(!goToSaved(history.pop()))message('原消息暂未加载');
  if(narrow())setOpen(false,false);requestUpdate();
}
function jump(id,i=-1){
  const m=entries.find(x=>x.id===id);
  if(!m||!visible(m.node)){message('这条消息暂未加载，请向上滚动加载历史');schedule();return}
  const n=m.headings[i]?.node||m.node;
  const old=remember();if(old)history.push(old);if(history.length>40)history.shift();
  restorePending=null;
  if(box.classList.contains('full'))full(false);
  if(narrow()||gutter<182)setOpen(false,false);
  const y=Math.max(18,Math.min(90,line()-offset()-16));
  aligned(n,y);pulse(n);manual={id,i,y:scroll.scrollTop};
  focusReading(m,i);requestUpdate();
}
function update(){
  frame=0;if(!scroll||document.hidden||!entries.length)return;
  if(manual&&Math.abs(scroll.scrollTop-manual.y)>3)manual=null;
  const {m,h}=locate(entries,line());if(!m)return;
  if(!manual&&scroll.scrollHeight>scroll.clientHeight+80&&scroll.scrollHeight-scroll.clientHeight-scroll.scrollTop<3){
    const last=entries.at(-1);
    if(last.node.getBoundingClientRect().top<line()+80&&last.headings.length)focusReading(last,h>=0&&last===m?h:-1);
    else focusReading(m,h);
  }else focusReading((manual&&entries.find(e=>e.id===manual.id))||m,manual?.i??h);
  if(shouldTrack&&!skipStore&&!restorePending){anchor=remember();clearTimeout(saveTimer);saveTimer=setTimeout(save,480)}
}
function requestUpdate(){if(!frame)frame=requestAnimationFrame(update)}
function getRole(n){return n.getAttribute('data-message-author-role')||n.getAttribute('data-turn')||n.dataset.authorRole}
function scan(){
  tick=0;lastRun=performance.now();
  if(!host.isConnected)document.documentElement.append(host);
  const path=location.pathname.replace(/\/$/,'')||'/';
  if(route!==path){enter(path);return}
  const main=document.querySelector('main')||document.body;
  if(!main)return;
  const hasNative=nativeAvailable();
  marks.hidden=hasNative;
  root.classList.toggle('has-native',hasNative);
  viewToggle.hidden=hasNative||!box.classList.contains('full');
  if(hasNative&&box.classList.contains('full'))full(false);
  const primary='[data-message-author-role="user"],[data-message-author-role="assistant"]';
  const alternatives='article[data-turn="user"],article[data-turn="assistant"],section[data-turn="user"],section[data-turn="assistant"],[data-testid^="conversation-turn-"][data-turn],[data-author-role="user"],[data-author-role="assistant"]';
  const raw=[...main.querySelectorAll(primary+','+alternatives)].filter(n=>{
    if(!visible(n)||!['user','assistant'].includes(getRole(n))||n.closest('pre,code,nav,form,aside,[contenteditable="true"]'))return false;
    if(!n.matches(primary)&&n.querySelector(primary))return false;
    return !n.parentElement?.closest(primary);
  });
  const used=new Set(),updated=[];
  for(const n of raw){
    const role=getRole(n),owner=n.closest('[data-testid^="conversation-turn-"],[data-turn-id]');
    const id=String(n.getAttribute('data-message-id')||n.getAttribute('data-turn-id')||owner?.getAttribute('data-turn-id')||owner?.getAttribute('data-testid')||'n'+(updated.length+1))+'-'+role;
    const actual=used.has(id)?id+'-'+updated.length:id;used.add(actual);
    const body=n.querySelector('.markdown, .whitespace-pre-wrap')||n;
    const text=clean(body.textContent);
    if(!text&&!n.querySelector('img,video,canvas,svg')&&!n.offsetHeight)continue;
    const heading=role==='assistant'?getHeadings(n):[];
    const label=clean(body.querySelector('p,h1,h2,h3,h4,h5,h6')?.textContent||text|| (role==='user'?'附件':'正在回答…')).slice(0,180);
    updated.push({id:actual,node:n,role,text,label,headings:heading});
  }
  if(!updated.length&&entries.length&&misses++<3){schedule(350);return}
  if(updated.length)misses=0;
  const changed=updated.length!==entries.length||updated.some((m,j)=>{const old=entries[j];return m.id!==old.id||m.node!==old.node||m.label!==old.label||m.headings.length!==old.headings.length||m.headings.some((h,i)=>h.text!==old.headings[i].text||h.node!==old.headings[i].node||h.level!==old.headings[i].level)||!!nav.filter.value&&m.text!==old.text});
  entries=updated;
  if(changed){nav.update(entries);drawTicks();if(gutter<182&&globalPin!==true)setOpen(false,false);if(!nav.extra.hidden)drawExtras()}
  else for(let i=0;i<entries.length;i++)nav.items[i].text=entries[i].text;
  const target=pageScroll(entries[0]?.node);
  if(target!==scroll){scroll=target;manual=null}
  host.hidden=!entries.length;
  if(restorePending&&shouldTrack&&!scheduledRestore){
    const previous=restorePending;
    if(entries.some(e=>e.id===previous.id)){
      scheduledRestore=true;const here=route;
      setTimeout(()=>{
        scheduledRestore=false;
        if(route===here&&previous===restorePending&&goToSaved(previous))restorePending=null;
        requestUpdate();
      },200);
    }
  }
  requestUpdate();
}
function schedule(delay=130){
  if(tick)return;tick=setTimeout(scan,Math.max(delay,170-(performance.now()-lastRun)));
}
async function enter(path){
  save();route=path;clearTimeout(saveTimer);history=[];manual=null;restorePending=null;anchor=null;scroll=null;storeName='';entries=[];host.hidden=true;skipStore=true;
  nav.filter.value='';full(false);nav.update([]);nav.extra.hidden=true;
  const prefs=await read('reader.expand'),track=await read('reader.follow');
  if(route!==path)return;
  globalPin=typeof prefs==='boolean'?prefs:null;shouldTrack=track!==false;
  setOpen(!narrow()&&(globalPin??true),false);
  if(/\/(?:c|share)\/[^/]+/.test(route)){
    const bytes=await crypto.subtle.digest('SHA-256',new TextEncoder().encode(location.origin+path));
    const key='reader.pos.'+Array.from(new Uint8Array(bytes).slice(0,12),v=>v.toString(16).padStart(2,'0')).join('');
    const a=await read(key);if(route!==path)return;
    storeName=key;if(a&&shouldTrack&&Date.now()-a.at<30*86400000)restorePending=a;
  }
  skipStore=false;scan();
}
function extras(){
  const main=document.querySelector('main')||document.body;
  const result={tools:[],rules:[],talk:[]};
  if(!main)return result;
  const choices=main.querySelectorAll('[data-message-author-role="tool"], [data-testid*="tool-call"], [data-testid*="tool-output"],[data-testid*="reasoning-summary"],[data-testid*="thought-summary"],[data-message-author-role="assistant"] details>summary');
  for(const n of choices){if(!visible(n)||n.closest('pre,code'))continue;
    const kind=/thought|reasoning|思考|思路|分析|thinking/i.test((n.dataset.testid||'')+' '+n.innerText.slice(0,70))?'talk':'tools';
    if(!result[kind].some(b=>b.contains(n)))result[kind].push(n);
  }
  return result;
}
function drawExtras(){
  const found=extras();nav.extra.replaceChildren();
  function toggle(label,value,fn,disabled=false){
    const row=el('label','switchrow'),cb=el('input');cb.type='checkbox';cb.checked=value;cb.disabled=disabled;cb.onchange=()=>fn(cb.checked);
    row.append(cb,label);nav.extra.append(row);
  }
  toggle('记住阅读位置',shouldTrack,flag=>{shouldTrack=flag;write('reader.follow',flag);if(!flag){anchor=null;restorePending=null;if(storeName)write(storeName,null)}else requestUpdate()});
  for(const [key,label] of Object.entries({tools:'工具记录',talk:'公开进度'})){
    toggle(label+' · '+found[key].length,!!options[key],v=>{options[key]=v;drawExtras()},!found[key].length);
    if(options[key])for(const n of found[key]){
      const b=el('button','ref',clean(n.innerText).slice(0,65)||label);
      b.onclick=()=>{const old=remember();if(old)history.push(old);aligned(n,80);pulse(n);if(narrow())setOpen(false,false)};
      nav.extra.append(b);
    }
  }
  nav.extra.append(el('p','hint','只索引网页已加载的内容。工具记录与进度需由网页公开显示。'));
}
let before=null;
document.addEventListener('visibilitychange',()=>{
  if(document.hidden){before=shouldTrack?anchor:null;save();skipStore=true}
  else{
    const here=route;
    setTimeout(()=>{
      if(route!==here)return;
      if(before&&scroll&&before.st>90&&scroll.scrollTop<16&&shouldTrack)goToSaved(before);
      skipStore=false;before=null;schedule(0);requestUpdate()
    },240);
  }
});
window.addEventListener('pagehide',save);
window.addEventListener('scroll',requestUpdate,{capture:true,passive:true});
for(const event of ['wheel','touchstart','pointerdown'])window.addEventListener(event,ev=>{
  if(ev.composedPath().includes(host))return;
  restorePending=null;before=null;if(event!=='pointerdown')manual=null;
},{capture:true,passive:true});
window.addEventListener('resize',()=>{geometry();if(narrow()&&expanded)setOpen(false,false);else if(!narrow()&&gutter>=182&&globalPin!==false)setOpen(true,false);requestUpdate()},{passive:true});
window.addEventListener('keydown',e=>{
 if(e.altKey&&!e.ctrlKey&&!e.metaKey&&e.code==='KeyQ'&&entries.length){e.preventDefault();setOpen(!expanded)}
 if(e.key==='Escape'&&expanded&&narrow()&&!e.composedPath().some(n=>n?.tagName==='INPUT'))setOpen(false,false)
});
new MutationObserver(()=>schedule()).observe(document.body,{subtree:true,childList:true,characterData:true,attributes:true,attributeFilter:['data-message-author-role','data-message-id','data-turn','hidden','aria-hidden']});
setInterval(()=>{if(!document.hidden&&route!==(location.pathname.replace(/\/$/,'')||'/'))schedule(0)},650);
let annotationTimer;
document.addEventListener('selectionchange',()=>{
  clearTimeout(annotationTimer);
  const selection=window.getSelection();
  if(selection&&!selection.isCollapsed&&(document.querySelector('main')||document.body).contains(selection.anchorNode)){
    root.classList.add('reading-selection');
  }else annotationTimer=setTimeout(()=>root.classList.remove('reading-selection'),410);
});
scan();
})();
