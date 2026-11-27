param(
    [Parameter(Mandatory=$true)][string]$SourceRoot,
    [switch]$VerifyOnly
)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$sourcePath=(Resolve-Path -LiteralPath $SourceRoot).Path
$sourceParent=Split-Path $sourcePath -Parent
$leaf=Split-Path $sourcePath -Leaf
if($leaf -notmatch '^original_(\d+\.\d+\.\d+)$'){throw 'SourceRoot must be a GDRE directory named original_<version>.'}
$incomingVersion=$Matches[1]
$manifest=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText((Join-Path $projectRoot 'FoolMelodyReplacer/images/localization-rules.json')))
$versions=@(@($manifest.sources | ForEach-Object {$_.version}) + @($incomingVersion) | Sort-Object -Unique | Sort-Object {[version]$_})
$roots=@($versions | ForEach-Object {
    $path=Join-Path $sourceParent ('original_'+$_)
    if(!(Test-Path -LiteralPath $path -PathType Container)){throw "Previously used source directory is unavailable: $path"}
    $path
})
& (Join-Path $PSScriptRoot 'sync-melody-localization.ps1') -SourceRoots $roots -VerifyOnly:$VerifyOnly
