[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Destination)
$ErrorActionPreference='Stop'
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
$sources=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'candidate-sources.json')))
New-Item -ItemType Directory -Force $Destination | Out-Null
foreach($font in $sources.fonts){
    $path=Join-Path $Destination $font.file
    if(!(Test-Path -LiteralPath $path)){Invoke-WebRequest -UseBasicParsing -Uri $font.url -OutFile $path}
    if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $font.sha256){throw "Font hash mismatch: $path"}
    Write-Output "Verified $($font.file)"
}
