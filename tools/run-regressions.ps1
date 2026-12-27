$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$refs = 'System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll' | ForEach-Object { "/r:$_" }
$sources = (Get-ChildItem (Join-Path $root 'src') -Filter '*.cs').FullName
$out = Join-Path $root 'out\regression'
New-Item -ItemType Directory -Force $out | Out-Null
foreach ($test in @('ImporterTests', 'UpdateDateTests')) {
    $name = if ($test -eq 'ImporterTests') { 'importer-tests.cs' } else { 'update-date-tests.cs' }
    $exe = Join-Path $out "$test.exe"
    & $csc /nologo /codepage:65001 /target:exe "/main:$test" "/out:$exe" $refs $sources (Join-Path $PSScriptRoot $name)
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed: $test" }
    & $exe
    if ($LASTEXITCODE -ne 0) { throw "Regression failed: $test" }
}
