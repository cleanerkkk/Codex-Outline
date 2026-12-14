# 对话阅读

**长对话按提问定位，长回答按章节跳转。**

对话阅读是为 Windows 版 Codex 设计的桌面浮层。它用自定义短线覆盖 Codex 左侧原有的问答跳转区，在短线与正文之间的留白里显示当前回答的目录。所有跳转都在原对话中完成，无需修改 Codex 客户端。

<table>
  <tr>
    <th width="50%">回答目录</th>
    <th width="50%">问答短线</th>
  </tr>
  <tr>
    <td align="center"><img src="docs/images/answer-outline.png" width="326" alt="回答目录列出五个小标题，第一节「重新设计右键菜单」以绿色高亮"></td>
    <td align="center"><img src="docs/images/question-rail.png" width="116" alt="问答短线显示第 58 至 72 问，第 65 问对应的短线更长、颜色更深"></td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <p>图中这条回答分为五节。绿色的<strong>「一、重新设计右键菜单」</strong>标出了当前阅读位置。即使正文只显示第一节，其余四节也都在目录里。</p>
      <p>目录按完整回答中的 Markdown 小标题分层。滚动时，高亮跟着当前章节移动。换到另一条回答，目录也随之切换。没有小标题时，目录自动隐藏。</p>
    </td>
    <td width="50%" valign="top">
      <p>每条短线对应一次提问。图中底部的 <strong>58–72</strong> 表示当前列出了第 58 到第 72 问，中间那条深色长线对应<strong>第 65 问</strong>。</p>
      <p>短线从第一问起就会出现，连续追问也各占一条。短线区可以独立滚动，悬停时会显示问题原文。翻找旧问题时，正文仍停在原处。</p>
    </td>
  </tr>
</table>

## 右键菜单

<table>
  <tr>
    <td width="24%" align="center"><img src="docs/images/context-menu.png" width="174" alt="右键菜单中的目录复位、刷新、扩展记录、批注避让和外观设置"></td>
    <td>
      <p>回答目录可以单独移动或复位，左侧短线留在原处。也可以保留 Codex 原有的问答导航，只让浮层显示回答目录。</p>
      <p>菜单还提供批注时自动避让、深色外观和暂停显示等选项。「扩展记录」会在独立窗口中展示当前对话的工具日志、项目规则和公开进度。</p>
    </td>
  </tr>
</table>
