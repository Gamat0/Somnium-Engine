# SPDX-License-Identifier: MIT
param([switch]$Warp,[switch]$EditorOnly,[string]$Output,[string]$Exports)
. "$PSScriptRoot/tools.ps1"
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
if (!$Output) { $Output="reports\Windows-$stamp" }
if (!$Exports) { $Exports="build\jogos-$stamp" }
$Output=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
$Exports=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Exports)
if (Test-Path -LiteralPath $Output) { throw "Escolha uma pasta de relatorio nova: $Output" }
if (!$EditorOnly -and (Test-Path -LiteralPath $Exports)) { throw "A pasta ja existe: $Exports" }
function Invoke-SomniumCheck([string]$Exe,[string]$Report,[string]$Extra='') {
    $options='--test "'+$Report+'" '+$Extra
    if ($Warp) { $options+=' --warp' }
    $p=Start-Process -FilePath $Exe -WorkingDirectory (Split-Path -Parent $Exe) -WindowStyle Hidden -ArgumentList $options -PassThru -Wait
    if ($p.ExitCode -ne 0 -or !(Test-Path -LiteralPath "$Report\result.json")) {
        if(Test-Path -LiteralPath "$Report\error.txt"){Get-Content -LiteralPath "$Report\error.txt" -Encoding UTF8 | Write-Host}
        throw "Falha em $Exe ($($p.ExitCode))"
    }
    $result=Get-Content -LiteralPath "$Report\result.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($result.api -ne 'Direct3D 12' -or $result.kernel -ne 'C++ x64' -or !$result.resizePauseRestart -or ($Warp -and $result.adapter -notlike 'WARP*')) { throw "Backend incorreto em $Exe" }
    return $result
}
$extra=''
if (!$EditorOnly) { $extra='--exports "'+$Exports+'"' }
$productVersion=(Get-Content -Raw -LiteralPath package.json -Encoding UTF8 | ConvertFrom-Json).version
$editor=Invoke-SomniumCheck "$pwd\dist\Windows-$productVersion\Somnium.exe" $Output $extra
Write-Host ("Direct3D 12 / " + $editor.adapter)
if ($editor.games.Count -ne 8) { throw 'Numero incorreto de jogos' }
foreach ($key in 'prism','stars','doors','archipelago','orbit','boreal','tides','lookout') {
    $run=$editor.games | Where-Object key -eq $key
    if ($run.status -ne 'won') { throw "Falha no editor em $key" }
    Write-Host ("Editor / " + $run.name + " / " + $run.status)
    if ($EditorOnly){continue}
    $game=Join-Path $Exports $key
    if (!(Test-Path -LiteralPath "$game\Runtime\Somnium.Core.node")) {throw "Nucleo x64 ausente em $game"}
    $payload=Get-Content -Raw -Encoding UTF8 -LiteralPath "$game\Jogo.json" | ConvertFrom-Json
    if ($payload.project.editorTools -or $payload.project.unityImports -or $payload.project.materials -or ($payload.project.scenes | Where-Object { $_.editorView -or $_.director })) {throw "Dados do editor em $game"}
    foreach ($file in 'Runtime\compiler.bin','Library','Manual','index.html','WebView2Loader.dll','Somnium.exe','Somnium.Hub.exe','Somnium.Editor.exe','Somnium.Fbx.dll') {
        if (Test-Path -LiteralPath "$game\$file") { throw "Dependencia inesperada: $file" }
    }
    $player=Invoke-SomniumCheck "$game\Jogar.exe" "$Output\Player\$key"
    $play=$player.games[0]
    if ($play.key -ne $key -or $play.status -ne 'won' -or $play.framesRendered -ne $run.framesRendered -or $play.scenes -ne $run.scenes -or
        $play.beginSHA256 -ne $run.beginSHA256 -or $play.playSHA256 -ne $run.playSHA256 -or $play.winSHA256 -ne $run.winSHA256) {
        throw "Divergencia do Player em $key"
    }
    Write-Host ("Jogar.exe / " + $play.name + " / " + $play.status)
}
if (!$EditorOnly) {
    & node.exe scripts/windows-report.mjs $Output
    Test-SomniumExit
}
Write-Host ("Resultados e capturas: " + $Output)
