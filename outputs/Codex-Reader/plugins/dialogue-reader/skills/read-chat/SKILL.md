---
name: read-chat
description: 在 Windows 的本地 Codex 对话里打开左侧小标题目录或查看单条对话的问答和日志。用于“打开左侧目录”“打开阅读目录”“读这条聊天”“打开详细阅读面板”。普通写作、摘要和文档目录请求无需启用。
---

# 对话阅读

用户说“打开阅读目录”“显示小标题”时，默认打开原聊天旁边的左侧标题浮层。查看工具记录可以直接用浮层标题右侧的“扩展”。只在用户明确要求详细阅读面板或独立阅读时打开另一个带正文的右侧面板。无需同时启动两种视图。

用当前技能目录下的 scripts，保留 CODEX_THREAD_ID。脚本自动定位本机当前对话，不要写死会话编号。左侧浮层会根据用户在前台选中的对话标题和本机索引精确匹配，再用对应的 Markdown 构造完整目录。找不到或有重名时，不要擅自打开其他聊天代替。在 Windows 受限环境里，启动需要持续运行的本机进程应使用正常的 require_escalated 流程，避免进程随命令退出而被回收。在确认已有运行实例时可按用户意图更新绑定。

## 左侧目录

在 PowerShell 中将 $scripts 设为本技能实际的 scripts 目录，使用以下启动步骤。

```powershell
$env:DIALOGUE_NODE = (Get-Command node.exe).Source
$exe = Join-Path $scripts 'CodexMargin.exe'
$app = Start-Process -FilePath $exe -WorkingDirectory $scripts -WindowStyle Hidden -PassThru
Start-Sleep -Milliseconds 1200
if ($app.HasExited) { throw '目录未能保持运行' }
```

这是用户使用的本机浮层，不需要接管鼠标键盘。它仅在支持的官方 Windows 桌面客户端处于前台、正文左边留白足够时显示，有标题才显示标题区。使用插件自己的问答短线，不设提问次数上限。已识别的聊天中，一个问题一条刻度。悬停显示原问题，点击定位。只在位置可用时覆盖原生短线。可在托盘关闭“使用自定义问答短线”。交互表格的下拉菜单与普通选区不应触发批注避让。右键托盘图标可暂停、切换深色和退出，不设置开机自启。进程在运行不能证明用户当前看到标题。用户要求关闭左侧目录时运行同一程序的 --stop 参数，它只通知本工具退出。

## 详细阅读面板

通过 shell 工具运行随附的 `node "<本技能实际路径>\scripts\start.cjs"`。仅在同一次工具编排中解析标准输出最后一行 JSON，把 url 原样传给 Codex 桌面工具 open_in_codex，使用 `{placement:"right",target:{type:"browser",url}}`。不要在回复里输出地址、临时访问凭据或工具日志原文。若返回 queued，说明切回对话后再显示。服务仅监听本机，停止访问 90 分钟后退出。按需在面板右上角“扩展”查看工具日志、AGENTS.md 项目规则或公开进度，不向用户呈现系统消息或私有推理。