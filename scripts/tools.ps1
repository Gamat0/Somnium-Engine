$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
# O tar do w64devkit interpreta apenas tar. O do Windows aceita ZIP e tar.gz.
$SomniumTar = Join-Path $env:SystemRoot 'System32/tar.exe'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
[void][IO.Directory]::CreateDirectory("$pwd/.deps")
function Get-SomniumDigest([string]$File,[switch]$Long) {
    $stream=[IO.File]::OpenRead((Resolve-Path -LiteralPath $File).Path)
    $sha=if($Long){[Security.Cryptography.SHA512]::Create()}else{[Security.Cryptography.SHA256]::Create()}
    try {return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','')}
    finally {$sha.Dispose(); $stream.Dispose()}
}
function Get-SomniumDependency([string]$Url,[string]$File,[string]$Sha){
    if ((Test-Path -LiteralPath $File) -and ((Get-SomniumDigest $File -Long:($Sha.Length -eq 128)) -eq $Sha)) {return}
    & curl.exe --fail --location --retry 3 --output "$File.part" $Url
    if ($LASTEXITCODE -or (Get-SomniumDigest "$File.part" -Long:($Sha.Length -eq 128)) -ne $Sha) {throw "Falha ao verificar $File"}
    Move-Item -LiteralPath "$File.part" -Destination $File -Force
}
function Test-SomniumExit {
    if ($LASTEXITCODE) {throw "Comando falhou ($LASTEXITCODE)."}
}
