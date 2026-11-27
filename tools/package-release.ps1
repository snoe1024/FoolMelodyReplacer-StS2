param(
    [Parameter(Mandatory=$true)][string]$BuildOutput,
    [Parameter(Mandatory=$true)][string]$DestinationDirectory
)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$source=(Resolve-Path -LiteralPath $BuildOutput).Path
$manifestPath=Join-Path $source 'FoolMelodyReplacer.json'
$manifest=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($manifestPath))
if($manifest.id -ne 'FoolMelodyReplacer' -or $manifest.version -notmatch '^v?\d+\.\d+\.\d+(?:[-+][A-Za-z0-9.-]+)?$'){
    throw 'Unexpected mod manifest or version.'
}
$files=[ordered]@{}
foreach($name in @('FoolMelodyReplacer.dll','FoolMelodyReplacer.json','FoolMelodyReplacer.pck')){
    $path=Join-Path $source $name
    if(!(Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path).Length -eq 0){throw "Missing or empty release file: $name"}
    $files[$name]=$path
}
$files['THIRD_PARTY_NOTICES.txt']=Join-Path $projectRoot 'THIRD_PARTY_NOTICES.txt'
$destination=[IO.Path]::GetFullPath($DestinationDirectory)
[IO.Directory]::CreateDirectory($destination) | Out-Null
$archivePath=Join-Path $destination ('FoolMelodyReplacer-'+$manifest.version+'.zip')
if(Test-Path -LiteralPath $archivePath){throw "Archive already exists: $archivePath"}
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::Open($archivePath,[IO.Compression.ZipArchiveMode]::Create)
try{
    foreach($name in $files.Keys){
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$files[$name],('FoolMelodyReplacer/'+$name),[IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally{$archive.Dispose()}
$hash=(Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()
$checksum=$hash+'  '+[IO.Path]::GetFileName($archivePath)+"`n"
[IO.File]::WriteAllText(($archivePath+'.sha256'),$checksum,[Text.UTF8Encoding]::new($false))
Write-Output "Packaged $($files.Count) allowed files (no PDB, logs, saves or local settings)."
Write-Output $archivePath
Write-Output $hash
