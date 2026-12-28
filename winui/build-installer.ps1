param(
    [string]$OutputDir = '',
    [string]$Compiler = (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$OutputDir) { $OutputDir = Join-Path $root 'out\winui-install' }
$OutputDir = [IO.Path]::GetFullPath($OutputDir)
$payload = Join-Path $OutputDir 'payload'
if (Test-Path $payload) { throw 'Use a fresh output folder.' }
if (!(Test-Path -LiteralPath $Compiler)) { throw 'Inno Setup 6 compiler not found.' }
& (Join-Path $root 'build\check-version.ps1') -RepoRoot $root
$version = (Get-Content (Join-Path $root 'package.json') -Raw -Encoding UTF8 | ConvertFrom-Json).version
$project = Join-Path $PSScriptRoot 'WTSkinManager.WinUI.csproj'
if (!(Test-Path (Join-Path $PSScriptRoot 'obj\project.assets.json'))) {
    dotnet restore $project -p:Platform=x64 -r win-x64 -p:SelfContained=true
    if ($LASTEXITCODE -ne 0) { throw 'WinUI restore failed.' }
}
dotnet publish $project --no-restore -c Release -p:Platform=x64 -r win-x64 --self-contained true -o $payload -v:q -clp:ErrorsOnly
if ($LASTEXITCODE -ne 0) { throw 'WinUI publish failed.' }
foreach ($file in 'WTSkinManager.WinUI.exe','WTSkinManager.WinUI.pri','MainWindow.xbf','App.xbf','Microsoft.ui.xaml.dll','coreclr.dll','Assets\app.ico') {
    if (!(Test-Path (Join-Path $payload $file))) { throw "Missing $file" }
}
# A manual install has no publishedAt marker. Check the actual published DLL.
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $payload 'WTSkinManager.WinUI.dll')))
$stamp = $assembly.GetManifestResourceStream('build-info.dat')
if (!$stamp) { throw 'Missing embedded build-info.dat in the WinUI assembly.' }
$reader = [IO.StreamReader]::new($stamp)
try { $line = $reader.ReadToEnd().Trim() } finally { $reader.Dispose() }
if ($line -notmatch '^buildUtc=(.+Z)$') { throw 'Missing UTC build time.' }
$utc = [DateTime]::ParseExact($Matches[1], 'o', [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::RoundtripKind)
Write-Host "Verified embedded build time: $($utc.ToString('o'))"
# The guard must not load CLR files from the app being replaced.
$guardCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $guardCompiler /nologo /target:winexe /platform:x64 /optimize+ "/out:$payload\SetupGuard.exe" (Join-Path $root 'build\SetupGuard.cs')
if ($LASTEXITCODE -ne 0 -or !(Test-Path "$payload\SetupGuard.exe")) { throw 'Setup guard compilation failed.' }
$packages = (dotnet nuget locals global-packages --list) -replace '^[^:]+:\s*',''
$runtime = (Get-Content (Join-Path $payload 'WTSkinManager.WinUI.runtimeconfig.json') -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks
$dotnet = Join-Path $packages ('microsoft.netcore.app.runtime.win-x64\' + $runtime[0].version)
$windows = Join-Path $packages ('microsoft.windowsappsdk\' + ([xml](Get-Content $project -Raw)).Project.ItemGroup.PackageReference.Version)
$licenses = Join-Path $payload 'Licenses'
New-Item -ItemType Directory -Path $licenses | Out-Null
Copy-Item -LiteralPath (Join-Path $dotnet 'LICENSE.TXT') -Destination (Join-Path $licenses 'dotnet-license.txt')
Copy-Item -LiteralPath (Join-Path $dotnet 'THIRD-PARTY-NOTICES.TXT') -Destination (Join-Path $licenses 'dotnet-notices.txt')
Copy-Item -LiteralPath (Join-Path $windows 'license.txt') -Destination (Join-Path $licenses 'windows-app-sdk-license.txt')
Copy-Item -LiteralPath (Join-Path $windows 'NOTICE.txt') -Destination (Join-Path $licenses 'windows-app-sdk-notices.txt')
& $Compiler /Q "/DAppVersion=$version" "/DPayload=$payload" "/O$OutputDir" /FWTSkinManager (Join-Path $PSScriptRoot 'setup.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed.' }
$installer = Join-Path $OutputDir 'WTSkinManager.exe'
$hash = (Get-FileHash $installer -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$installer.sha256", "$hash  WTSkinManager.exe`n", [Text.Encoding]::ASCII)
Copy-Item (Join-Path $root 'assets\data\updates.dat') -Destination $OutputDir
& (Join-Path $root 'build\release-notes.ps1') -Tag "v$version" -OutputDir $OutputDir
Write-Host "$installer  $hash"
