# 从 CHANGELOG.md 抽取指定版本的说明，生成 out/release-notes.md 供 GitHub Release 使用。
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File build/release-notes.ps1 -Tag v0.3.9.1
#
# 未指定 Tag 时读取环境变量 GITHUB_REF_NAME；找不到对应版本时输出兜底说明。

param(
    [string]$Tag = '',
    [string]$OutputDir = ''
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($Tag)) { $Tag = $env:GITHUB_REF_NAME }
if ([string]::IsNullOrWhiteSpace($Tag)) { throw '缺少 -Tag（例如 v0.3.9.1）' }

$version = $Tag.TrimStart('v', 'V')
$changelogPath = Join-Path $Root 'CHANGELOG.md'
if (-not (Test-Path $changelogPath)) { throw "缺少 $changelogPath" }

$text = Get-Content -Raw -Encoding UTF8 $changelogPath
$pattern = '(?ms)^##\s+([0-9]+(?:\.[0-9]+){2,3})[^\r\n]*\r?\n(.*?)(?=^##\s|\z)'
$found = [regex]::Matches($text, $pattern)
$body = $null
$matchedVersion = $null
foreach ($m in $found) {
    $v = $m.Groups[1].Value
    if ($v -eq $version -or $version.StartsWith($v + '.')) {
        $body = $m.Groups[2].Value.Trim()
        $matchedVersion = $v
        break
    }
}

$outDir = if ($OutputDir) { $OutputDir } else { Join-Path $Root 'out' }
New-Item -ItemType Directory -Force $outDir | Out-Null
$outFile = Join-Path $outDir 'release-notes.md'

if ($null -eq $body) {
    $fallback = @(
        "## WTSkinManager $Tag",
        '',
        '本版本未在 CHANGELOG 中找到对应段落，完整变更请查看仓库根目录的 CHANGELOG.md。'
    ) -join "`n"
    [IO.File]::WriteAllText($outFile, $fallback, (New-Object Text.UTF8Encoding($false)))
    Write-Host "RELEASE NOTES 兜底输出：未找到版本 $version"
    exit 0
}

$header = @(
    "## WTSkinManager $Tag",
    '',
    "> 版本 $matchedVersion 的变更，数据文件与安装包见下方附件。",
    ''
) -join "`n"
$footer = @(
    '',
    '## 下载与安装',
    '',
    '- `WTSkinManager.exe`：WinUI 3 安装包，Windows 10 2004 及以上或 Windows 11 x64，包含运行时。',
    '- `WTSkinManager.exe.sha256`：下载后核对，命令 `certutil -hashfile WTSkinManager.exe SHA256`。',
    '- `updates.dat`：更新日志数据，供程序内「历史版本」使用。',
    '',
    '3.9.36 可按发布日期检测并下载更新，3.9.35 及更早版本请手动运行安装包。安装器会优先选择已识别的旧版目录，原地升级保留配置。运行时位于 app，用户数据默认位于 data。',
    '',
    '## 反馈',
    '',
    '- 问题反馈：https://github.com/Nchoneko/WTSkinManager/issues',
    '- 使用说明：https://github.com/Nchoneko/WTSkinManager#readme',
    ''
) -join "`n"
[IO.File]::WriteAllText($outFile, $header + "`n" + $body + "`n" + $footer, (New-Object Text.UTF8Encoding($false)))
Write-Host "RELEASE NOTES 已生成：$outFile（版本 $matchedVersion）"
