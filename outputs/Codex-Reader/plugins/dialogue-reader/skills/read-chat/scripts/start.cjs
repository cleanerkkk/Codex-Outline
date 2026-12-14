'use strict';
const path=require('node:path');
const {fork}=require('node:child_process');
const {findFile}=require('./transcript.cjs');
const id=process.env.CODEX_THREAD_ID||process.env.CODEX_SESSION_ID;
try{findFile(id)}catch{console.error('没有找到当前本机 Codex 聊天，请在该对话中打开阅读目录。');process.exit(2)}
const env={CODEX_THREAD_ID:id};
for(const key of ['HOME','USERPROFILE','SystemRoot','SYSTEMROOT','PATH','Path','CODEX_HOME','TMP','TEMP'])if(process.env[key])env[key]=process.env[key];
const child=fork(path.join(__dirname,'server.cjs'),[],{cwd:__dirname,execArgv:[],detached:true,windowsHide:true,env,stdio:['ignore','ignore','ignore','ipc']});
let sent=false;
const timeout=setTimeout(()=>{if(!sent){child.kill();console.error('启动超时。');process.exitCode=1}},30000);
child.on('message',msg=>{
  sent=true;clearTimeout(timeout);
  if(msg.error||!/^http:\/\/127\.0\.0\.1:\d+\/#[a-f0-9]{64}$/.test(msg.url)){console.error(msg.error||'启动失败。');process.exitCode=1}
  else console.log(JSON.stringify({url:msg.url}));
  child.unref();
});
child.on('exit',()=>{clearTimeout(timeout);if(!sent){console.error('本机服务未能启动。');process.exitCode=1}});

