param([switch]$Menus,[switch]$Editors,[switch]$Benchmark)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$plugin = Join-Path $repo 'outputs\Codex-Reader\plugins\dialogue-reader'
$native = Join-Path $plugin 'native'
$clr = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$refs = @('WPF\UIAutomationClient.dll', 'WPF\UIAutomationTypes.dll', 'WPF\WindowsBase.dll', 'System.Web.Extensions.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll', 'System.Core.dll') | ForEach-Object { '/r:'+(Join-Path $clr $_) }
$sources = Get-ChildItem -LiteralPath $native -File -Filter '*.cs' | ForEach-Object { $_.FullName }
$area = Join-Path $repo 'work\regression'
[IO.Directory]::CreateDirectory($area) | Out-Null
$cases = [ordered]@{
    'PlacementTests' = 'PlacementTests'
    'RailTests' = 'RailTests'
    'SelectionTests' = 'SelectionTests'
    'AnnotationTests' = 'SideRead.AnnotationTests'
    'ViewportTests' = 'SideRead.ViewportTests'
    'DotTests' = 'SideRead.DotTests'
    'AlignTests' = 'SideRead.AlignTests'
}
if ($Menus) { $cases['TestDismiss'] = 'SideRead.TestDismiss' }
if ($Editors) { $cases['EditorTests'] = 'SideRead.EditorTests' }
if ($Benchmark) { $cases['NavigateBench'] = 'SideRead.NavigateBench' }
foreach ($name in $cases.Keys) {
    $exe = Join-Path $area ($name+'.exe')
    $caseFile = Join-Path $PSScriptRoot ($name+'.cs')
    & "$clr\csc.exe" /nologo /utf8output /optimize+ /platform:x64 /codepage:65001 "/main:$($cases[$name])" $refs "/out:$exe" $sources $caseFile
    if ($LASTEXITCODE) { throw "Compilation failed for $name." }
    & $exe
    if ($LASTEXITCODE) { throw "$name failed." }
}
& node (Join-Path $PSScriptRoot 'headings.cjs')
if ($LASTEXITCODE) { throw 'Markdown regression failed.' }
& node (Join-Path $PSScriptRoot 'thread-switch.cjs')
if ($LASTEXITCODE) { throw 'Thread switch regression failed.' }
