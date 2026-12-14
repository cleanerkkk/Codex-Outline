'use strict';
const fs=require('node:fs'),path=require('node:path'),http=require('node:http'),crypto=require('node:crypto');
const {Tail,findFile}=require('./transcript.cjs');
const base=path.join(__dirname,'..','assets');
const types={'.css':'text/css; charset=utf-8','.html':'text/html; charset=utf-8','.js':'text/javascript; charset=utf-8','.woff2':'font/woff2','.svg':'image/svg+xml'};
function serve(thread,fixture){
  const tail=new Tail(fixture||findFile(thread));
  tail.read();
  const tid=crypto.createHash('sha256').update(thread).digest('hex').slice(0,20);
  const key=crypto.randomBytes(32).toString('hex');
  let last=Date.now(),seen=false;
  const web=http.createServer((req,res)=>{
    const port=web.address()?.port;
    const host='127.0.0.1:'+port;
    res.setHeader('Content-Security-Policy',"default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; font-src 'self'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'; object-src 'none'");
    res.setHeader('X-Content-Type-Options','nosniff');
    res.setHeader('Referrer-Policy','no-referrer');
    res.setHeader('Cross-Origin-Resource-Policy','same-origin');
    res.setHeader('Cache-Control','no-store');
    const reply=(status,body,type='application/json; charset=utf-8')=>{res.writeHead(status,{'Content-Type':type});res.end(body)};
    const refuse=(code)=>reply(code,'{}');
    if(req.headers.host!==host||req.method!=='GET'||(req.headers.origin&&req.headers.origin!=='http://'+host))return refuse(403);
    const url=req.url;
    try{
      if(url.startsWith('/api/')){
        if(req.headers['x-reader-key']!==key||!['same-origin','none',undefined].includes(req.headers['sec-fetch-site']))return refuse(403);
        const db=tail.read();last=Date.now();seen=true;
        const hit=url.match(/^\/api\/thread(?:\?v=(\d+))?$/);
        const extra=url.match(/^\/api\/(rules|talk|tools)$/);
        const log=url.match(/^\/api\/log\/(l\d+)(\/raw)?$/);
        if(hit){
          if(Number(hit[1])===db.version)return reply(204,'');
          return reply(200,JSON.stringify({tid,...db.summary()}));
        }
        if(extra)return reply(200,JSON.stringify(db.extra(extra[1])));
        if(log){
          const result=db.getLog(log[1],!!log[2]);
          return result?reply(200,JSON.stringify(result)):refuse(404);
        }
        return refuse(404);
      }
      const name=url==='/'?'index.html':url.slice(1);
      const mime=types[path.extname(name)];
      if(!mime||!/^(?:lib\/(?:fonts\/)?)?[A-Za-z0-9_-]+(?:\.[\w-]+)*$/.test(name))return refuse(404);
      const file=path.join(base,name);if(!fs.existsSync(file))return refuse(404);
      const stream=fs.createReadStream(file);stream.on('error',()=>res.destroy());res.writeHead(200,{'Content-Type':mime});stream.pipe(res);
    }catch{if(!res.headersSent)refuse(503);else res.destroy()}
  });
  web.requestTimeout=10000;web.headersTimeout=8000;web.keepAliveTimeout=3000;
  const release=setInterval(()=>{if(Date.now()-last>(seen?90*60_000:12*60_000)){clearInterval(release);web.close();web.closeAllConnections()}},30000);
  release.unref();
  web.on('close',()=>clearInterval(release));
  return new Promise((resolve,reject)=>{
    let tried=false;
    web.on('error',e=>{
      if(!tried&&['EADDRINUSE','EACCES'].includes(e.code)){tried=true;web.listen(0,'127.0.0.1')}
      else{clearInterval(release);reject(e)}
    });
    web.once('listening',()=>resolve({web,url:'http://127.0.0.1:'+web.address().port+'/#'+key}));
    web.listen(34000+parseInt(tid.slice(0,4),16)%12000,'127.0.0.1');
  });
}
module.exports={serve};
if(require.main===module){
  serve(process.env.CODEX_THREAD_ID||process.env.CODEX_SESSION_ID).then(({url})=>{
    if(process.send){process.send({url},()=>process.disconnect())}
    else console.log(JSON.stringify({url}))
  }).catch(e=>{const message=e.code==='EACCES'?'本机端口不可用':e.code?'无法启动，请检查本机 Codex 会话和端口权限。':e.message;if(process.send)process.send({error:message},()=>process.exit(1));else{console.error(message);process.exitCode=1}});
}

