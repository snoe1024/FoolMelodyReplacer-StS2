param([switch]$ValidateOnly, [string]$ImageRoot, [switch]$BuildPreviews)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -Path (Join-Path $PSScriptRoot 'ValidateMelodySources.cs') -ReferencedAssemblies System.Drawing
$projectRoot=Split-Path $PSScriptRoot -Parent
if (!$ImageRoot) { $ImageRoot=Join-Path $projectRoot 'FoolMelodyReplacer/images' }
$imageRoot=[IO.Path]::GetFullPath($ImageRoot)
$sourceRoot=[IO.Path]::GetFullPath((Join-Path $imageRoot 'source'))+[IO.Path]::DirectorySeparatorChar
$parsed=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText((Join-Path $imageRoot 'catalog.json')))
$catalog=@($parsed)
$parsed=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText((Join-Path $imageRoot 'palette.json')))
$palette=@($parsed)
$seen=@{}
foreach($entry in $catalog) {
    if($entry.id -notmatch '^[a-z0-9][a-z0-9-]*$' -or $seen.ContainsKey($entry.id)){throw "Invalid/duplicate image ID: $($entry.id)"}
    $seen[$entry.id]=$true
    $path=[IO.Path]::GetFullPath((Join-Path $sourceRoot $entry.source))
    if(!$path.StartsWith($sourceRoot,[StringComparison]::OrdinalIgnoreCase)){throw "Source outside images/source: $($entry.source)"}
    if([IO.Path]::GetExtension($path) -ne '.png' -or !(Test-Path -LiteralPath $path -PathType Leaf)){throw "Missing PNG source: $path"}
    if($entry.inlineFit -and $entry.inlineFit -notin @('ink','canvas')){throw "Invalid inlineFit: $($entry.id)"}
    if($entry.logicalSize -and ($entry.logicalSize -lt 1 -or $entry.logicalSize -gt 2048)){throw "Invalid logicalSize: $($entry.id)"}
    if($entry.tags -is [string]){throw "tags must be an array: $($entry.id)"}
    [MelodySourceValidator]::Check($path)
}
foreach($id in @('original-wah','original-cho','original-ki')){if(!$seen.ContainsKey($id)){throw "Required image ID missing: $id"}}
$seen=@{}
foreach($entry in $palette){
    if($entry.id -eq 'original' -or $entry.id -notmatch '^[a-z0-9][a-z0-9-]*$' -or $seen.ContainsKey($entry.id) -or $entry.hex -notmatch '^#[0-9a-fA-F]{6}$'){throw "Invalid/duplicate color: $($entry.id)"}
    $seen[$entry.id]=$true
}
foreach($id in @('native-wah','native-cho','native-ki')){if(!$seen.ContainsKey($id)){throw "Required color missing: $id"}}
Write-Output "Validated $($catalog.Count) white sources and $($palette.Count) colors. Colored textures are generated only at runtime."
if($BuildPreviews){
    Add-Type -Path (Join-Path $PSScriptRoot 'BuildPreviewAtlas.cs') -ReferencedAssemblies System.Drawing
    $previewRoot=Join-Path $imageRoot 'previews'
    New-Item -ItemType Directory -Force $previewRoot | Out-Null
    $entries=[Collections.Generic.List[object]]::new();$pages=[Collections.Generic.List[string]]::new()
    for($offset=0;$offset -lt $catalog.Count;$offset+=225){
        $page=[int]($offset/225);$count=[Math]::Min(225,$catalog.Count-$offset);$paths=[Collections.Generic.List[string]]::new()
        for($i=0;$i -lt $count;$i++){
            $entry=$catalog[$offset+$i];$paths.Add((Join-Path $sourceRoot $entry.source))
            $entries.Add([pscustomobject][ordered]@{id=$entry.id;page=$page;x=($i%15)*132+2;y=[int][Math]::Floor($i/15)*132+2})
        }
        $file="page-$page.png";$pages.Add($file)
        [MelodyPreviewAtlasBuilder]::SavePage($paths.ToArray(),(Join-Path $previewRoot $file))
    }
    $layout=[ordered]@{size=128;pages=@($pages.ToArray());entries=@($entries.ToArray())}
    [IO.File]::WriteAllText((Join-Path $previewRoot 'atlas.json'),(ConvertTo-Json -InputObject $layout -Depth 8)+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
    Write-Output "Built $($pages.Count) preview atlas pages for $($catalog.Count) icons."
}
