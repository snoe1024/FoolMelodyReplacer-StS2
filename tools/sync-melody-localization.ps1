param(
    [Parameter(Mandatory=$true)][string[]]$SourceRoots,
    [switch]$VerifyOnly
)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$assetRoot=Join-Path $projectRoot 'FoolMelodyReplacer/images'
$languages=@('eng','jpn','deu','fra','esp','rus','kor','zhs','zht')
$targets=Get-Content (Join-Path $assetRoot 'targets.json') -Raw | ConvertFrom-Json
$tokens=@('MelodyWa','MelodyCho','MelodyKi')
$rules=[ordered]@{}; $sources=[Collections.Generic.List[object]]::new()
$sha=[Security.Cryptography.SHA256]::Create()
function HashText([string]$value){-join ($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($value)) | ForEach-Object {$_.ToString('x2')})}
function ReadTable($path){ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($path))}
foreach($sourceRoot in $SourceRoots){
    $sourceRoot=[IO.Path]::GetFullPath($sourceRoot)
    $version=(Split-Path $sourceRoot -Leaf) -replace '^original_',''
    $localization=Join-Path $sourceRoot 'localization'
    $english=@{}
    foreach($table in @('cards','powers','relics','potions','static_hover_tips')){$english[$table]=ReadTable (Join-Path $localization "eng/$table.json")}
    foreach($language in $languages){
        $settings=ReadTable (Join-Path $projectRoot "FoolMelodyReplacer/localization/$language/settings_ui.json")
        $names=@('WAH','CHO','KI') | ForEach-Object {$settings."FOOLMELODYREPLACER-NAME_$_.title"}
        $tables=@{}
        foreach($table in @('cards','powers','relics','potions','static_hover_tips')){
            $path=Join-Path $localization "$language/$table.json"
            $tables[$table]=ReadTable $path
            $sources.Add([ordered]@{version=$version;language=$language;table=$table;sha256=(Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash.ToLowerInvariant()})
        }
        foreach($target in $targets){
            $table,$key=$target.Split('/')
            $raw=$tables[$table].PSObject.Properties[$key].Value
            $sourceLanguage=$language
            if($null -eq $raw){$raw=$english[$table].PSObject.Properties[$key].Value;$sourceLanguage='eng'}
            if($null -eq $raw){continue} # Do not invent entries absent from the game and its fallback.
            $entryNames=$names
            if($sourceLanguage -ne $language){$engSettings=ReadTable (Join-Path $projectRoot 'FoolMelodyReplacer/localization/eng/settings_ui.json');$entryNames=@('WAH','CHO','KI') | ForEach-Object {$engSettings."FOOLMELODYREPLACER-NAME_$_.title"}}
            $spans=[Collections.Generic.List[object]]::new()
            for($i=0;$i -lt 3;$i++){
                $name=[regex]::Escape($entryNames[$i])
                if($sourceLanguage -eq 'jpn' -and !$key.EndsWith('.title')){$pattern="(?<=\u300C)$name(?=\u300D)|$name(?=\u306E\u65CB\u5F8B)"}
                elseif($sourceLanguage -in @('zhs','zht') -and !$key.EndsWith('.title')){$pattern=$name+'(?=\s*\u65CB\u5F8B|[\u201D"\u300D])'}
                elseif($sourceLanguage -eq 'kor' -and !$key.EndsWith('.title')){$pattern='(?<=[\u201C"\u300C])'+$name+'(?=[\u201D"\u300D])|(?<=\[gold\])'+$name+'(?= \uC120\uC728)'}
                elseif($sourceLanguage -in @('jpn','zhs','zht')){$pattern=$name}
                else{$pattern="(?<![\p{L}\p{N}_])$name(?![\p{L}\p{N}_])"}
                foreach($match in [regex]::Matches($raw,$pattern)){$spans.Add([ordered]@{start=$match.Index;length=$match.Length;melody=$i})}
            }
            if($spans.Count -eq 0){throw "No melody span: $version/$language/$target : $raw"}
            $orderedSpans=@($spans | Sort-Object { $_.start })
            $previousEnd=0
            foreach($span in $orderedSpans){if($span.start -lt $previousEnd){throw "Overlapping spans: $target"};$previousEnd=$span.start+$span.length}
            # Round-trip with exact substrings: all non-melody text, tags and format expressions stay byte-for-byte identical.
            $rewritten=$raw
            foreach($span in @($orderedSpans | Sort-Object { $_.start } -Descending)){$token=$tokens[$span.melody];if($key.EndsWith('.title')){$token+='Text'};$rewritten=$rewritten.Remove($span.start,$span.length).Insert($span.start,"{$token}")}
            $restored=$rewritten
            for($i=0;$i -lt 3;$i++){$restored=$restored.Replace('{'+$tokens[$i]+'Text}',$entryNames[$i]).Replace('{'+$tokens[$i]+'}',$entryNames[$i])}
            if($restored -cne $raw){throw "Round-trip failure: $version/$language/$target"}
            $hash=HashText $raw;$id="$target/$hash"
            $origin=[ordered]@{version=$version;language=$language;sourceLanguage=$sourceLanguage}
            if(!$rules.Contains($id)){$rules[$id]=[ordered]@{table=$table;key=$key;sha256=$hash;spans=$orderedSpans;origins=[Collections.Generic.List[object]]::new()}}
            $rules[$id].origins.Add($origin)
        }
    }
}
$manifest=[ordered]@{schema=1;sources=@($sources.ToArray());entries=@($rules.Values)}
$output=(ConvertTo-Json -InputObject $manifest -Depth 12).Replace("`r`n","`n")+"`n"
$destination=Join-Path $assetRoot 'localization-rules.json'
foreach($language in $languages){foreach($table in @('cards','powers','relics','potions','static_hover_tips')){
    $overrides=ReadTable (Join-Path $projectRoot "FoolMelodyReplacer/localization/$language/$table.json")
    if(@($overrides.PSObject.Properties).Count -ne 0){throw "Static vanilla overrides must be empty: $language/$table"}
}}
if($VerifyOnly){$existing=(ConvertTo-Json -InputObject (ReadTable $destination) -Depth 12).Replace("`r`n","`n");if($existing -cne $output.TrimEnd("`n")){throw 'Localization rules differ; regenerate and review.'}}
else{[IO.File]::WriteAllText($destination,$output,[Text.UTF8Encoding]::new($false))}
Write-Output "Validated $($rules.Count) distinct source texts; $($sources.Count) source tables; $($SourceRoots.Count) versions x 9 languages."
