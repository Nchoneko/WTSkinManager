param([string]$Exe = "out/names-legacy/WTSkinManager.exe")
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFile((Resolve-Path $Exe).Path)
$map = $assembly.GetType('WtSkin.NameMap')
$short = $map.GetMethod('Short',[type[]]@([string],[string],[string]))
$display = $map.GetMethod('DisplaySymbols',[Reflection.BindingFlags]'Static,NonPublic')
$count = 0
$marks = 0
foreach ($line in Get-Content "$PSScriptRoot/../assets/data/tree-zh.tsv" -Encoding UTF8) {
    $id,$raw = $line.Split([char]9)
    $expected = $display.Invoke($null,@($raw))
    $actual = $short.Invoke($null,@($id,'',''))
    if ($actual -cne $expected) { throw "$id $actual <> $expected" }
    if ($raw -cne $expected) { $marks++ }
    $count++
}
foreach ($case in @(@('f_35a_germany','✠F-35A'),@('f_35a','F-35A'),@('fiat_cr42','✛C.R.42'),@('mirage_2000_5ei','★⋆⋆⋆⋆幻影 2000-5Ei'),@('f_14a_iriaf','⦿F-14A (伊朗)'),@('us_merkava_mk_1','✪梅卡瓦 Mk.1'),@('us_m1a1_abrams_yt_cup_2019','🏆M1A1'),@('us_m1a1_hc_usmc_sm','🌩M1A1 HC'))) {
    if ($short.Invoke($null,@($case[0],'','')) -cne $case[1]) { throw $case[0] }
}
"PASS $count tree names, $marks prefix translations"
