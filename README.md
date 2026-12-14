# 对话阅读

Windows 桌面插件在 Codex 聊天旁显示问答短线和可拖动的章节目录。浏览器扩展在 ChatGPT 网页内提供导航。日常操作请看[使用说明](outputs/对话阅读-使用说明.md)。

| 位置 | 内容 |
| --- | --- |
| [Codex-Reader](outputs/Codex-Reader) | 桌面插件的本地市场、C# 源码、技能与阅读面板 |
| [ChatGPT-Outline](outputs/ChatGPT-Outline) | 可直接在 Chrome / Edge 中加载的网页版扩展 |
| [tests](tests) | 独立测试，使用合成数据 |

## 从源码构建

桌面端使用 Windows x64、.NET Framework 4.8 和 Node.js。打开 [native 目录](outputs/Codex-Reader/plugins/dialogue-reader/native) 中的 PowerShell，运行 `.\build.ps1`。构建结果在插件的 `skills/read-chat/scripts` 目录中。然后按照使用说明注册本地插件。网页版不需要编译。

## 查看历史

前 8 个版本标签由保存的安装包还原。提交时间是导入时间，每个版本提交的说明里保留了原安装包的 SHA-256 校验值。

- `git log --oneline` 查看历次改动。
- `git tag` 查看版本标签。
- `git diff --stat v1.4.2 v1.4.3` 查看两个版本之间改了哪些文件。
- `git status` 检查尚未提交的改动。

Git 保留源码、资源和构建脚本。编译结果与安装包留在本机，切换源码版本不会自动替换正在运行的程序。需要试用旧版时，建议在单独目录中构建，避免影响正在使用的插件。

## 开发检查

在仓库根目录运行 `.\tests\check.ps1`。默认检查布局、拖动、问答定位、章节对齐、交互表格和 Markdown 标题提取。临时文件放在已忽略的 `work` 下。

可选的 `.\tests\check.ps1 -Menus` 还会打开透明的测试菜单，测试期间短暂启用菜单的鼠标和 Esc 处理。测试不会读取你的真实对话。
