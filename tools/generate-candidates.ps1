[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$GodotPath,
    [Parameter(Mandatory=$true)][string]$FontDirectory,
    [string]$Definitions,
    [string]$ImageRoot,
    [switch]$ReplaceExisting
)
$ErrorActionPreference='Stop'
if (!$Definitions) { $Definitions=Join-Path $PSScriptRoot 'candidate-assets.json' }
if (!$ImageRoot) { $ImageRoot=Join-Path (Split-Path $PSScriptRoot -Parent) 'FoolMelodyReplacer/images' }
$ImageRoot=[IO.Path]::GetFullPath($ImageRoot)
$FontDirectory=[IO.Path]::GetFullPath($FontDirectory)
$Definitions=[IO.Path]::GetFullPath($Definitions)
$parsed=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($Definitions))
$entries=@($parsed)
$catalogPath=Join-Path $ImageRoot 'catalog.json'
$parsed=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($catalogPath))
$catalog=@($parsed)
$seen=@{}
foreach($entry in $entries){
    if($entry.id -notmatch '^[a-z0-9][a-z0-9-]*$' -or $seen.ContainsKey($entry.id)){throw "Invalid/duplicate ID: $($entry.id)"}
    $seen[$entry.id]=$true
    if($entry.font -and !(Test-Path -LiteralPath (Join-Path $FontDirectory $entry.font))){throw "Font not found: $($entry.font)"}
    if(!$ReplaceExisting -and (($catalog.id -contains $entry.id) -or (Test-Path -LiteralPath (Join-Path $ImageRoot "source/candidates/$($entry.id).png")))){throw "Existing ID: $($entry.id). Use -ReplaceExisting explicitly."}
}
$stage=Join-Path ([IO.Path]::GetTempPath()) ('FoolMelodyCandidates-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $stage | Out-Null
[IO.File]::WriteAllText((Join-Path $stage 'project.godot'),'config_version=5')
$output=Join-Path $stage 'output'
# One shell end-to-end; paths quoted for Start-Process (including installed Godot paths).
$renderArgs=@('--headless','--path',('"'+$stage+'"'),'--script',('"'+(Join-Path $PSScriptRoot 'render-candidates.gd')+'"'),'--',('"'+$Definitions+'"'),('"'+$FontDirectory+'"'),('"'+(Join-Path $PSScriptRoot 'candidate-vectors')+'"'),('"'+$output+'"'))
$process=Start-Process -FilePath $GodotPath -ArgumentList $renderArgs -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput (Join-Path $stage 'render.log') -RedirectStandardError (Join-Path $stage 'render-error.log')
Get-Content (Join-Path $stage 'render.log')
if($process.ExitCode -ne 0 -or (Select-String -Path (Join-Path $stage 'render-error.log') -Pattern '^ERROR|^SCRIPT ERROR')){Get-Content (Join-Path $stage 'render-error.log');throw "Candidate render failed. Staged at: $stage"}
foreach($entry in $entries){if(!(Test-Path -LiteralPath (Join-Path $output "$($entry.id).png"))){throw "Missing rendered ID: $($entry.id)"}}
$updated=[Collections.Generic.List[object]]::new()
foreach($entry in $catalog){if(!$seen.ContainsKey($entry.id)){$updated.Add($entry)}}
foreach($entry in $entries){$updated.Add([pscustomobject][ordered]@{id=$entry.id;label=$entry.label;category=$entry.category;tags=@($entry.tags);source="candidates/$($entry.id).png";inlineFit='ink';logicalSize=64})}
$json=ConvertTo-Json -InputObject @($updated.ToArray()) -Depth 8
$verified=ConvertFrom-Json -InputObject $json
foreach($entry in $catalog){if(@($verified|Where-Object {$_.id -eq $entry.id}).Count -ne 1){throw "Existing ID lost: $($entry.id)"}}
$backup=Join-Path $stage 'backup'
New-Item -ItemType Directory -Force $backup | Out-Null
Copy-Item -LiteralPath $catalogPath -Destination (Join-Path $backup 'catalog.json')
New-Item -ItemType Directory -Force (Join-Path $ImageRoot 'source/candidates') | Out-Null
foreach($entry in $entries){
    $destination=Join-Path $ImageRoot "source/candidates/$($entry.id).png"
    if(Test-Path -LiteralPath $destination){Copy-Item -LiteralPath $destination -Destination (Join-Path $backup "$($entry.id).png")}
    Copy-Item -LiteralPath (Join-Path $output "$($entry.id).png") -Destination $destination
}
[IO.File]::WriteAllText($catalogPath,$json+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
Write-Output "Registered $($entries.Count) candidates. All previous IDs retained. Renders and backup: $stage"
