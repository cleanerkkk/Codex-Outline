'use strict';
const a = require('node:assert/strict');
const {index} = require('../outputs/Codex-Reader/plugins/dialogue-reader/skills/read-chat/scripts/margin-data.cjs');
function run(text){return index({turns:[{items:[{id:'q',role:'assistant',text}]}]})[0].heads.map(h=>[h.title,h.level]);}
const cases=[
 ['## 上节\n\n\\[\n\\operatorname{Attention}(Q,K,V)\n=\n\\frac{x}{y}\n\\]\n\n### 下节',[['上节',2],['下节',3]]],
 ['$$\nA\n=\nB\n$$\n\n# 证明',[['证明',1]]],
 ['正常的一级标题\n===\n\n正常的二级标题\n---',[['正常的一级标题',1],['正常的二级标题',2]]],
 ['> \\[\n> abc\n> =\n> xyz\n> \\]\n\n## 嵌套',[['嵌套',2]]],
 ['\\begin{align*}\nQ\n=\nK\n\\end{align*}\n\n# 结果',[['结果',1]]],
 ['~~~md\n# 不能显示\n\\[\nQ\n=\nK\n\\]\n~~~\n# 正常标题',[['正常标题',1]]],
 ['# 公式 \\(QK^T\\) 的推导\n\n\\[X=Y\\]\n\n## 小结',[['公式 QK^T 的推导',1],['小结',2]]],
 ['\\[\n\\operatorname{Attention}(a)\n=\n\n### 下一节',[['下一节',3]]],
 ['## 矩阵\n\n\\[\n\\underbrace{X}_x\n\\times\n\\underbrace{W}_w\n=\nY\n\\]\n\n---\n\n#### 形状',[['矩阵',2],['形状',4]]],
 ['## Attention\n\n| A | B |\n|---|---|\n| x | = |\n\n# 第二节',[['Attention',2],['第二节',1]]],
 ['\\[\nX\n=\nY\n\\]\n\n\\[\nW\n=\nZ\n\\]',[]]
];
for(const [text,wanted] of cases)a.deepEqual(run(text),wanted);
console.log('PASS '+cases.length+' Markdown and math cases');
