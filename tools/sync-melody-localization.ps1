param(
    [Parameter(Mandatory=$true)][string[]]$SourceRoots,
    [switch]$VerifyOnly,
    [string]$MissingKeysReport
)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$assetRoot=Join-Path $projectRoot 'FoolMelodyReplacer/images'
$languages=@('eng','jpn','deu','fra','esp','rus','kor','zhs','zht')
$targets=Get-Content (Join-Path $assetRoot 'targets.json') -Raw | ConvertFrom-Json
$tokens=@('MelodyWa','MelodyCho','MelodyKi')
$rules=[ordered]@{}; $sources=[Collections.Generic.List[object]]::new()
$missing=[Collections.Generic.List[object]]::new()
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
        # Russian melody spellings changed in 0.114.0. Read their names from
        # dedicated source titles instead of guessing aliases in arbitrary prose.
        if($language -eq 'rus'){
            $tags=@('WAH','CHO','KI')
            for($i=0;$i -lt 3;$i++){
                $heading=$tables['static_hover_tips'].PSObject.Properties[($tags[$i]+'_MELODY.title')].Value
                if($null -ne $heading){
                    $match=[regex]::Match($heading,'^\u041C\u0435\u043B\u043E\u0434\u0438\u044F\s+([\p{L}-]+)$')
                    if(!$match.Success){throw "Unrecognized Russian melody title: $version/$heading"}
                    $names[$i]=$match.Groups[1].Value
                }
            }
        }
        foreach($target in $targets){
            $table,$key=$target.Split('/')
            $raw=$tables[$table].PSObject.Properties[$key].Value
            $sourceLanguage=$language
            if($null -eq $raw){
                $raw=$english[$table].PSObject.Properties[$key].Value;$sourceLanguage='eng'
                $missing.Add([ordered]@{version=$version;language=$language;table=$table;key=$key;fallbackLanguage=$(if($null -eq $raw){$null}else{'eng'})})
            }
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
# Retaining older source roots is mandatory: a new patch must not silently drop
# rules that still serve users on an older game version.
if(Test-Path -LiteralPath $destination){
    $previous=ReadTable $destination
    foreach($entry in $previous.entries){
        $id="$($entry.table)/$($entry.key)/$($entry.sha256)"
        if(!$rules.Contains($id)){throw "Existing source rule would be lost: $id. Include all previously used source roots."}
        $before=ConvertTo-Json -InputObject @($entry.spans) -Depth 4 -Compress
        $after=ConvertTo-Json -InputObject @($rules[$id].spans) -Depth 4 -Compress
        if($before -cne $after){throw "Existing melody spans changed: $id. Review before regenerating."}
    }
}
$latestVersion=@($sources | ForEach-Object {$_.version} | Sort-Object -Unique | Sort-Object {[version]$_})[-1]
if(!$MissingKeysReport){$MissingKeysReport=Join-Path $projectRoot ("docs/localization-missing-keys-"+$latestVersion+".json")}
$latestMissing=@($missing | Where-Object {$_.version -eq $latestVersion})
$missingOutput=(ConvertTo-Json -InputObject ([ordered]@{schema=1;version=$latestVersion;missingKeys=$latestMissing}) -Depth 6).Replace("`r`n","`n")+"`n"
foreach($language in $languages){foreach($table in @('cards','powers','relics','potions','static_hover_tips')){
    $overrides=ReadTable (Join-Path $projectRoot "FoolMelodyReplacer/localization/$language/$table.json")
    if(@($overrides.PSObject.Properties).Count -ne 0){throw "Static vanilla overrides must be empty: $language/$table"}
}}
if($VerifyOnly){
    $existing=(ConvertTo-Json -InputObject (ReadTable $destination) -Depth 12).Replace("`r`n","`n")
    if($existing -cne $output.TrimEnd("`n")){throw 'Localization rules differ; regenerate and review.'}
    if(!(Test-Path -LiteralPath $MissingKeysReport)){throw 'Missing-key report is absent; regenerate and review.'}
    $existingMissing=(ConvertTo-Json -InputObject (ReadTable $MissingKeysReport) -Depth 6).Replace("`r`n","`n")
    if($existingMissing -cne $missingOutput.TrimEnd("`n")){throw 'Missing-key report differs; regenerate and review.'}
}
else{
    # Private reports are not tracked; a public-source checkout may have no docs directory.
    $reportParent=[IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($MissingKeysReport))
    [IO.Directory]::CreateDirectory($reportParent) | Out-Null
    [IO.File]::WriteAllText($destination,$output,[Text.UTF8Encoding]::new($false))
    [IO.File]::WriteAllText($MissingKeysReport,$missingOutput,[Text.UTF8Encoding]::new($false))
}
Write-Output "Validated $($rules.Count) distinct source texts; $($sources.Count) source tables; $($SourceRoots.Count) versions x 9 languages."
Write-Output "Recorded $($latestMissing.Count) missing localized keys for $latestVersion."
