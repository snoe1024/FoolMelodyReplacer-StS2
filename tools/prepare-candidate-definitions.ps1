param([Parameter(Mandatory=$true)][string]$LucideRoot)
$ErrorActionPreference='Stop'
$groups=[ordered]@{
geometry='circle square triangle diamond pentagon hexagon octagon star asterisk circle-dot circle-dashed circle-dotted square-dashed square-dot triangle-right rectangle-horizontal rectangle-vertical diamond-minus diamond-plus shapes circle-small squircle'
faces='face-slightly-smiling face-slightly-smiling-plus face-grinning face-slightly-frowning face-neutral face-angry face-expressionless baby ghost skull bot drama heart-handshake hand-metal'
nature='sun moon cloud cloud-rain cloud-snow cloud-lightning cloud-sun cloud-moon snowflake wind tornado rainbow umbrella droplet droplets flame leaf trees tree-pine tree-deciduous flower flower-2 clover sprout mountain mountain-snow waves shell eclipse sun-moon orbit'
animals='cat dog bird fish rabbit squirrel turtle snail bug ant worm butterfly bee fish-symbol paw-print birdhouse rat panda shark'
food='apple cherry banana citrus grape carrot corn egg egg-fried bean nut cookie candy candy-cane lollipop ice-cream-cone cake pizza sandwich hamburger croissant pretzel popcorn coffee cup-soda milk beer wine utensils soup drumstick beef'
'music-games'='music music-2 music-3 music-4 audio-lines audio-waveform headphones mic volume-2 bell drum guitar piano trumpet radio disc disc-2 cassette-tape gamepad-2 dice-1 dice-2 dice-3 dice-4 dice-5 dice-6 puzzle spade club heart trophy medal target swords sword shield bow axe wand-sparkles sparkles rocket joystick ticket'
objects='key lock lock-open anchor anvil hammer wrench pickaxe shovel paintbrush paint-roller scissors pencil pen-tool ruler compass magnet lightbulb flashlight lantern watch alarm-clock hourglass timer battery battery-charging plug cable cog settings glasses binoculars telescope microscope test-tube flask-conical atom dna fingerprint eye ear hand foot-prints bone feather'
travel='car bike bus truck train-front tram-front plane sailboat ship boat train-track map-pin tent backpack luggage signpost traffic-cone steering-wheel ferris-wheel roller-coaster cable-car forklift'
everyday='house house-building castle school store factory building building-2 university lamp-desk armchair bed bath shower-head sofa door-open window bell-ring book book-open bookmark notebook graduation-cap briefcase shopping-bag shopping-cart gift package box boxes mail send inbox paperclip pin tag tags crown gem donut camera image film video clapperboard monitor smartphone tablet laptop printer keyboard mouse satellite dish wifi bluetooth qr-code scan barcode cctv vault fan washing-machine refrigerator kettle kettle-electric'
arrows='arrow-up arrow-down arrow-left arrow-right arrow-up-left arrow-up-right arrow-down-left arrow-down-right move move-horizontal move-vertical chevron-up chevron-down chevron-left chevron-right chevrons-up chevrons-down chevrons-left chevrons-right rotate-cw rotate-ccw refresh-cw repeat shuffle corner-down-right corner-up-left undo-2 redo-2'
}
$definitions=[Collections.Generic.List[object]]::new()
foreach($region in @('SC','TC','KR','JP')){
    $texts=switch($region){SC{@('哇','啾','叽')} TC{@('哇','啾','嘰')} KR{@('와','초','키')} JP{@('ワー','チョ','キ')}}
    $locale=switch($region){SC{'zh-hans'} TC{'zh-hant'} KR{'ko'} JP{'ja'}}
    for($idx=0;$idx -lt 3;$idx++){
        $name=@('wah','cho','ki')[$idx]
        $definitions.Add([ordered]@{id="glyph-$($region.ToLowerInvariant())-$name";label=$texts[$idx];category="Text / $region";tags=@('letters',$locale);text=$texts[$idx];font="NotoSans$region-Bold.otf"})
    }
}
$missing=[Collections.Generic.List[string]]::new()
$vectors=Join-Path $PSScriptRoot 'candidate-vectors'
New-Item -ItemType Directory -Force $vectors | Out-Null
foreach($group in $groups.Keys){foreach($icon in $groups[$group].Split(' ',[StringSplitOptions]::RemoveEmptyEntries)){
    $svg=Join-Path $LucideRoot "icons/$icon.svg"
    if(!(Test-Path -LiteralPath $svg)){$missing.Add($icon);continue}
    if($definitions.id -contains "mark-$icon"){continue}
    $definitions.Add([ordered]@{id="mark-$icon";label=$icon;category=$group;tags=@('marks',$group);svg="$icon.svg"})
    Copy-Item -LiteralPath $svg -Destination (Join-Path $vectors "$icon.svg")
}}
[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'candidate-assets.json'),(ConvertTo-Json -InputObject @($definitions.ToArray()) -Depth 6)+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
Write-Output "Candidates=$($definitions.Count); omitted unavailable icons: $($missing -join ', ')"
