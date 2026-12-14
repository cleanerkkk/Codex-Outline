(()=>{
'use strict';
const icons={
 list:'M4 5h16M4 12h11M4 19h7',
 side:'M5 4h14a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2ZM9 4v16',
 more:'M3 7h6m4 0h8M3 17h10m4 0h4M9 5v4h4V5zM13 15v4h4v-4z',
 close:'M6 6l12 12M18 6 6 18',back:'m9 5-6 6 6 6M3 11h11a6 6 0 0 1 6 6v2',
 search:'M17 10a7 7 0 1 1-14 0 7 7 0 0 1 14 0Zm-2 5 6 6',
 arrow:'m9 6 6 6-6 6',dock:'m6 4 12 0 0 4-2 2 0 3 3 3H5l3-3v-3L6 8ZM12 16v5',
 down:'m6 9 6 6 6-6',copy:'M10 8h9a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2h-9a2 2 0 0 1-2-2v-9a2 2 0 0 1 2-2ZM5 15H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1h10a1 1 0 0 1 1 1v1',
 pin:'M6 3h12a1 1 0 0 1 1 1v17l-7-5-7 5V4a1 1 0 0 1 1-1Z',
 book:'M12 6C9 4 6 4 2 4v15c4 0 7 0 10 2 3-2 6-2 10-2V4c-4 0-7 0-10 2Zm0 0v15',
 expand:'M4 9V4h5m6 0h5v5m0 6v5h-5m-6 0H4v-5'
};
const el=(tag,cl,txt)=>{const x=document.createElement(tag);if(cl)x.className=cl;if(txt!==undefined)x.textContent=txt;return x};
function icon(name,size=18){
  const ns='http://www.w3.org/2000/svg',s=document.createElementNS(ns,'svg'),p=document.createElementNS(ns,'path');
  for(const [k,v] of Object.entries({width:size,height:size,viewBox:'0 0 24 24',fill:'none',stroke:'currentColor','stroke-linecap':'round','stroke-linejoin':'round','stroke-width':1.8,'aria-hidden':'true'}))s.setAttribute(k,v);
  p.setAttribute('d',icons[name]);s.append(p);return s;
}
function button(label,ico,fn,cls='iconbtn'){
  const b=el('button',cls);b.type='button';b.title=label;b.setAttribute('aria-label',label);
  if(ico)b.append(icon(ico));b.onclick=fn;return b
}
const clean=t=>String(t||'').replace(/\s+/g,' ').trim();
function ensureVisible(box,b){
  if(!b||!box.clientHeight)return;
  const r=box.getBoundingClientRect(),p=b.getBoundingClientRect();
  if(p.top<r.top)box.scrollTop+=p.top-r.top-10;
  else if(p.bottom>r.bottom)box.scrollTop+=p.bottom-r.bottom+10;
}
const active=(b,on)=>{if(!b)return;b.classList.toggle('on',on);if(on)b.setAttribute('aria-current','location');else b.removeAttribute('aria-current')};
class Rail{
  constructor(root,actions){
    this.root=root;this.actions=actions;this.items=[];this.buttons=new Map();
    const head=el('div','railhead'),brand=el('h2','railname','对话目录');
    this.count=el('span','counter');head.append(brand,this.count);
    if(actions.back)head.append(button('返回上次位置','back',actions.back));
    if(actions.options)head.append(button('扩展','more',actions.options));
    if(actions.close)head.append(button('收起目录','close',actions.close));
    const search=el('div','filterbox'),f=this.filter=el('input');
    f.type='search';f.placeholder='搜索提问、回答和小标题';f.setAttribute('aria-label',f.placeholder);f.autocomplete='off';f.spellcheck=false;
    search.append(icon('search',15),f);
    const index=this.index=el('nav','navlist');index.setAttribute('aria-label','所有提问和回答');
    const toc=this.toc=el('section','outline'),oh=el('div','outhead');
    oh.append(icon('list',16),this.outtitle=el('h3',null,'回答目录'),this.ocount=el('span','counter'));
    this.ob=el('nav','outbody');this.ob.setAttribute('aria-label','当前回答的小标题');toc.append(oh,this.ob);
    const extra=this.extra=el('div','rail-extra');extra.hidden=true;
    root.classList.add('rail');root.replaceChildren(head,search,extra,index,toc);
    f.addEventListener('input',()=>this.draw());
    f.addEventListener('keydown',e=>{if(e.key==='Enter'){e.preventDefault();this.index.querySelector('button')?.click()}if(e.key==='Escape'){e.stopPropagation();if(f.value){f.value='';this.draw()}else actions.close?.()}});
  }
  update(items){
    this.items=items;this.byId=new Map(items.map((m,i)=>[m.id,{...m,n:i+1}]));
    this.outKey=null;
    this.draw();this.setCurrent(this.current,this.heading,true);
  }
  draw(){
    const prev=this.index.scrollTop,query=clean(this.filter.value).toLocaleLowerCase(),frag=document.createDocumentFragment();
    this.buttons.clear();let hits=0;
    for(const m of this.items){
      const q=m.role==='user',label=q?'问':'答',t=clean(m.label)|| (q?'提问':'回答');
      const hi=query?m.headings.find(h=>h.text.toLocaleLowerCase().includes(query)):null;
      if(query&&!hi&&!t.toLocaleLowerCase().includes(query)&&!(m.text||'').toLocaleLowerCase().includes(query))continue;
      const b=el('button','entry '+(q?'question':'answer'));b.type='button';b.dataset.to=m.id;
      const tag=el('span','kind',label),text=el('span','summary',hi?hi.text:t);
      b.title=(q?'提问':'回答')+' · '+t.slice(0,360);b.setAttribute('aria-label',b.title);
      b.append(tag,text);
      if(!q&&m.headings.length)b.append(el('span','badge',String(m.headings.length)));
      b.onclick=()=>this.actions.go(m.id,hi?.i??-1);
      active(b,m.id===this.current);
      frag.append(b);this.buttons.set(m.id,b);hits++;
    }
    this.count.textContent=query?hits+' / '+this.items.length:this.items.length+' 条';
    if(!hits)frag.append(el('p','empty',query?'没找到匹配的内容':'发出第一条消息后，目录会在这里出现。'));
    this.index.replaceChildren(frag);this.index.scrollTop=query?0:prev;
  }
  setCurrent(id,h=-1,force=false,outlineId=id){
    if(!force&&this.current===id&&this.heading===h&&this.outKey===outlineId)return;
    const was=this.current;
    active(this.buttons.get(was),false);this.current=id;this.heading=h;
    const b=this.buttons.get(id);active(b,true);
    if((was!==id||force)&&!this.filter.value)ensureVisible(this.index,b);
    const item=this.byId?.get(outlineId),a=item?.role==='assistant'?item:null;
    if(this.outKey!==outlineId||force){
      const last=this.outKey===outlineId?this.ob.scrollTop:0;
      this.outKey=outlineId;this.ob.replaceChildren();this.headingButtons=[];
      const headings=a?.headings||[];
      this.ocount.textContent=headings.length?headings.length+' 节':'';
      this.outtitle.textContent=a?(outlineId===id?'本条回答':'回答 '+a.n+' 的目录'):'回答目录';
      this.toc.classList.toggle('short',!headings.length);
      if(!headings.length)this.ob.append(el('p','empty',a?'这条回答没有小标题。':'读到回答时，这里会显示它的小标题。'));
      const base=Math.min(6,...headings.map(x=>x.level));
      headings.forEach((x,j)=>{
        const btn=el('button','section-link');
        btn.type='button';btn.title=x.text;btn.dataset.h=String(j);
        const depth=Math.min(4,Math.max(0,x.level-base));
        btn.style.setProperty('--depth',depth);btn.classList.toggle('child',depth>0);
        btn.append(el('span','marker'),el('span','section-title',x.text));btn.onclick=()=>this.actions.go(a.id,j);
        this.headingButtons.push(btn);this.ob.append(btn);
      });
      this.ob.scrollTop=last;
    }
    (this.headingButtons||[]).forEach((b,j)=>active(b,j===h));
    ensureVisible(this.ob,this.headingButtons?.[h]);
  }
  reflow(){ensureVisible(this.index,this.buttons.get(this.current));ensureVisible(this.ob,this.headingButtons?.[this.heading])}
}
// Compare top edges to one reading line so a tall reply never loses focus.
function locate(items,line){
  let lo=0,hi=items.length-1;
  while(lo<hi){const mid=(lo+hi+1)>>1;if(items[mid].node.getBoundingClientRect().top<=line)lo=mid;else hi=mid-1}
  const m=items[lo];if(!m)return {};
  let h=-1;
  for(const x of m.headings){if(x.node.getBoundingClientRect().top<=line)h=x.i;else break}
  return {m,h};
}
function getHeadings(node){
  return [...node.querySelectorAll('h1,h2,h3,h4,h5,h6')].filter(h=>!h.closest('pre,code,[aria-hidden="true"],[hidden],nav,details:not([open]),.katex')&&clean(h.textContent))
    .map((h,i)=>({i,node:h,text:clean(h.innerText||h.textContent),level:Number(h.tagName.slice(1))}));
}
function outlineFor(items,item,start,height){
  if(!item||item.role==='assistant')return item;
  const lower=start+height,cutoff=start+height*.47;
  const vis=r=>Math.max(0,Math.min(lower,r.bottom)-Math.max(r.top,start));
  const q=vis(item.node.getBoundingClientRect());
  for(let j=items.indexOf(item)+1;j<items.length;j++){
    const x=items[j],rect=x.node.getBoundingClientRect();
    if(rect.top>=cutoff)break;
    if(x.role==='assistant'&&x.headings.length&&vis(rect)>Math.min(q,105))return x;
  }
  return item;
}
globalThis.ConvoReaderNav={el,icon,button,clean,Rail,locate,getHeadings,outlineFor};
})();
