$ErrorActionPreference = 'Stop'
$clr = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$out = Join-Path $PSScriptRoot '..\skills\read-chat\scripts\CodexMargin.exe'
$files = @('SideCore.cs','ChatViewport.cs','Outline.cs','Scroll.cs','Ticks.cs','Margin.cs','RecordHost.cs','RecordProtocol.cs','Annotation.cs','Section.cs','RailLayout.cs','QuestionMap.cs','ScrollIndex.cs','Placement.cs','ReaderMenu.cs','PopupDismiss.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
$viewer = Join-Path $PSScriptRoot '..\skills\read-chat\scripts\DialogueRecords.exe'
$viewerFiles = @('RecordProtocol.cs','Extra.cs','RecordsApp.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
$refs = @('WPF\UIAutomationClient.dll','WPF\UIAutomationTypes.dll','WPF\WindowsBase.dll','System.Web.Extensions.dll','System.Windows.Forms.dll','System.Drawing.dll','System.Core.dll') | ForEach-Object { '/r:'+(Join-Path $clr $_) }
& "$clr\csc.exe" /nologo /utf8output /codepage:65001 /target:winexe /platform:x64 /optimize+ $refs "/win32icon:$PSScriptRoot\reader.ico" "/out:$viewer" $viewerFiles
if ($LASTEXITCODE) {throw "Records viewer build failed."}
& "$clr\csc.exe" /nologo /utf8output /codepage:65001 /target:winexe /platform:x64 /optimize+ $refs "/win32icon:$PSScriptRoot\reader.ico" "/out:$out" $files
if ($LASTEXITCODE) {throw "Build failed. Close the margin app from its tray icon and retry."}
