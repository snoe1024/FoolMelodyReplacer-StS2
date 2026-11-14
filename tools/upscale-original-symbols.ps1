param([Parameter(Mandatory=$true)][string]$InputDirectory,[string]$OutputDirectory,[int]$Size=512)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -Path (Join-Path $PSScriptRoot 'UpscaleOriginalSymbols.cs') -ReferencedAssemblies System.Drawing
if(!$OutputDirectory){$OutputDirectory=Join-Path (Split-Path $PSScriptRoot -Parent) 'FoolMelodyReplacer/images/source'}
if($Size -lt 64 -or $Size -gt 2048){throw 'Size must be 64..2048'}
$stage=Join-Path ([IO.Path]::GetTempPath()) ('FoolMelodyOriginals-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $stage | Out-Null
foreach($id in @('wah','cho','ki')){
    $input=Join-Path $InputDirectory "original-$id.png"
    $output=Join-Path $stage "original-$id.png"
    [OriginalSymbolUpscaler]::Save([IO.Path]::GetFullPath($input),$output,$Size)
}
foreach($id in @('wah','cho','ki')){Copy-Item -LiteralPath (Join-Path $stage "original-$id.png") -Destination (Join-Path $OutputDirectory "original-$id.png")}
Write-Output "Upscaled original alpha silhouettes to $Size pixels. Intermediate output: $stage"
