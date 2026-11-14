[CmdletBinding()]
param(
    [string]$FontName,
    [string]$FontFile,
    [ValidateSet('Regular','Bold','Italic','BoldItalic')][string]$Style = 'Regular',
    [ValidateRange(24,1024)][int]$Size = 512,
    [ValidateRange(0,128)][int]$Padding = 0,
    [ValidatePattern('^[a-z0-9][a-z0-9-]*$')][string]$Prefix = 'letter',
    [string]$Category,
    [switch]$ReplaceExisting,
    [switch]$ListFonts,
    [string]$ImageRoot
)
$ErrorActionPreference = 'Stop'
if ($Padding -eq 0) { $Padding=[Math]::Max(1,[int][Math]::Round($Size/32.0)) }
if (!$ImageRoot) { $ImageRoot = Join-Path (Split-Path $PSScriptRoot -Parent) 'FoolMelodyReplacer/images' }
Add-Type -AssemblyName System.Drawing
if (!('MelodyFontProbe' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class MelodyFontProbe {
    [DllImport("gdi32.dll", CharSet=CharSet.Unicode)] public static extern int AddFontResourceEx(string file, uint flags, IntPtr reserved);
    [DllImport("gdi32.dll", CharSet=CharSet.Unicode)] public static extern bool RemoveFontResourceEx(string file, uint flags, IntPtr reserved);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr value);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr value);
    [DllImport("gdi32.dll", CharSet=CharSet.Unicode, EntryPoint="GetGlyphIndicesW")]
    public static extern uint GetGlyphIndices(IntPtr dc, string text, int length, [Out] ushort[] glyphs, uint flags);
}
'@
}
$privateFontPath = $null
if ($FontFile) {
    $privateFontPath = [IO.Path]::GetFullPath($FontFile)
    if ([MelodyFontProbe]::AddFontResourceEx($privateFontPath,16,[IntPtr]::Zero) -eq 0) { throw "Could not load private font: $privateFontPath" }
    $fonts = [Drawing.Text.PrivateFontCollection]::new()
    $fonts.AddFontFile($privateFontPath)
    $FontName = $fonts.Families[0].Name
} else { $fonts = [Drawing.Text.InstalledFontCollection]::new() }
try {
    if ($ListFonts) { $fonts.Families.Name | Sort-Object -Unique; return }
    if ([string]::IsNullOrWhiteSpace($FontName)) { throw 'Specify -FontName "Installed font family", or use -ListFonts.' }
    if ($Padding * 2 -ge $Size) { throw 'Padding must be less than half the image size.' }
    $family = $fonts.Families | Where-Object { $_.Name -ieq $FontName -or $_.GetName(1033) -ieq $FontName } | Select-Object -First 1
    if ($null -eq $family) { throw "Font family '$FontName' is not installed. Use -ListFonts. No substitute font was used." }
    $fontStyle = switch ($Style) {
        'Regular' { [Drawing.FontStyle]::Regular }
        'Bold' { [Drawing.FontStyle]::Bold }
        'Italic' { [Drawing.FontStyle]::Italic }
        'BoldItalic' { [Drawing.FontStyle]::Bold -bor [Drawing.FontStyle]::Italic }
    }
    if (!$family.IsStyleAvailable($fontStyle)) { throw "Font '$($family.Name)' does not support $Style." }
    $probeImage = [Drawing.Bitmap]::new(1,1)
    $probeGraphics = [Drawing.Graphics]::FromImage($probeImage)
    $probeFont = [Drawing.Font]::new($family,64,$fontStyle,[Drawing.GraphicsUnit]::Pixel)
    $fontHandle = $probeFont.ToHfont()
    $dc = $probeGraphics.GetHdc()
    $previousFont = [MelodyFontProbe]::SelectObject($dc,$fontHandle)
    try {
        $alphabet='ABCDEFGHIJKLMNOPQRSTUVWXYZ'
        $glyphs=[uint16[]]::new(26)
        $result=[MelodyFontProbe]::GetGlyphIndices($dc,$alphabet,26,$glyphs,1)
        if($result -eq [uint32]::MaxValue) { throw "Could not inspect glyphs in '$FontName'." }
        $missing=@(for($i=0;$i -lt 26;$i++){if($glyphs[$i] -eq 65535){$alphabet[$i]}})
        if($missing.Count -gt 0) { throw "Font '$FontName' has no glyphs for: $($missing -join ', '). No substitute font was used." }
    } finally {
        $null=[MelodyFontProbe]::SelectObject($dc,$previousFont)
        $probeGraphics.ReleaseHdc($dc)
        $null=[MelodyFontProbe]::DeleteObject($fontHandle)
        $probeFont.Dispose(); $probeGraphics.Dispose(); $probeImage.Dispose()
    }
    $ImageRoot = [IO.Path]::GetFullPath($ImageRoot)
    $catalogPath = Join-Path $ImageRoot 'catalog.json'
    if (!(Test-Path -LiteralPath $catalogPath -PathType Leaf)) { throw "Catalog not found: $catalogPath" }
    # Windows PowerShell 5.1 emits a JSON array as one pipeline object.
    # Do not wrap that pipeline directly in @(), which nests the entire catalog.
    $parsedCatalog = ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($catalogPath, [Text.Encoding]::UTF8))
    $catalog = @($parsedCatalog)
    $sourceRoot = Join-Path $ImageRoot 'source'
    $letters = [char[]]'ABCDEFGHIJKLMNOPQRSTUVWXYZ'
    $seen = @{}
    foreach ($entry in $catalog) {
        if ($seen.ContainsKey($entry.id)) { throw "Duplicate existing catalog ID: $($entry.id)" }
        $seen[$entry.id] = $true
    }
    # Preflight all conflicts before generating or registering anything.
    foreach ($letter in $letters) {
        $id = "$Prefix-$letter".ToLowerInvariant()
        $destination = Join-Path $sourceRoot "$id.png"
        if (!$ReplaceExisting -and ($seen.ContainsKey($id) -or (Test-Path -LiteralPath $destination))) {
            throw "'$id' already exists. Use -ReplaceExisting to replace this alphabet, or choose another -Prefix."
        }
    }
    if (!$Category) { $Category = "Alphabet / $($family.Name) ($Style)" }
    $paths = @()
    $format = [Drawing.StringFormat]::GenericTypographic.Clone()
    $format.FormatFlags = $format.FormatFlags -bor [Drawing.StringFormatFlags]::NoClip
    try {
        $minY = [double]::PositiveInfinity; $maxY = [double]::NegativeInfinity; $maxWidth = 0.0
        foreach ($letter in $letters) {
            $path = [Drawing.Drawing2D.GraphicsPath]::new()
            $path.AddString([string]$letter, $family, [int]$fontStyle, 1000.0, [Drawing.PointF]::new(0,0), $format)
            $bounds = $path.GetBounds()
            if ($path.PointCount -eq 0 -or $bounds.Width -le 0 -or $bounds.Height -le 0) { $path.Dispose(); throw "No outline for '$letter' in '$FontName'." }
            $paths += @{letter=[string]$letter;path=$path;bounds=$bounds}
            $minY = [Math]::Min($minY,$bounds.Top); $maxY = [Math]::Max($maxY,$bounds.Bottom)
            $maxWidth = [Math]::Max($maxWidth,$bounds.Width)
        }
        $scale = [Math]::Min(($Size-2*$Padding)/$maxWidth, ($Size-2*$Padding)/($maxY-$minY))
        $top = ($Size-($maxY-$minY)*$scale)/2
        # Stage all 26 outputs first. Validation/render failures leave the source catalog untouched.
        $stage = Join-Path ([IO.Path]::GetTempPath()) ('FoolMelodyAlphabet-' + [Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $stage | Out-Null
        foreach ($glyph in $paths) {
            $ss = 4
            $large = [Drawing.Bitmap]::new($Size*$ss,$Size*$ss,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
            $small = [Drawing.Bitmap]::new($Size,$Size,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
            $g = [Drawing.Graphics]::FromImage($large)
            $resizer = [Drawing.Graphics]::FromImage($small)
            $matrix = [Drawing.Drawing2D.Matrix]::new([single]($scale*$ss),0,0,[single]($scale*$ss),
                [single](($Size/2-($glyph.bounds.Left+$glyph.bounds.Width/2)*$scale)*$ss), [single](($top-$minY*$scale)*$ss))
            $outline = $glyph.path.Clone()
            try {
                $outline.Transform($matrix)
                $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
                $g.FillPath([Drawing.Brushes]::White,$outline)
                $resizer.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceCopy
                $resizer.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $resizer.DrawImage($large, [Drawing.Rectangle]::new(0,0,$Size,$Size))
                for ($y=0;$y -lt $Size;$y++) { for ($x=0;$x -lt $Size;$x++) {
                    $small.SetPixel($x,$y,[Drawing.Color]::FromArgb($small.GetPixel($x,$y).A,255,255,255))
                } }
                $id = "$Prefix-$($glyph.letter)".ToLowerInvariant()
                $small.Save((Join-Path $stage "$id.png"),[Drawing.Imaging.ImageFormat]::Png)
            } finally { $outline.Dispose(); $matrix.Dispose(); $g.Dispose(); $resizer.Dispose(); $large.Dispose(); $small.Dispose() }
        }
        $updated = [Collections.Generic.List[object]]::new()
        foreach ($entry in $catalog) { $updated.Add($entry) }
        foreach ($letter in $letters) {
            $id = "$Prefix-$letter".ToLowerInvariant()
            $replacement = [pscustomobject][ordered]@{id=$id;label=[string]$letter;category=$Category;source="$id.png";inlineFit='canvas';logicalSize=64}
            $found = -1
            for($i=0;$i -lt $updated.Count;$i++) { if($updated[$i].id -eq $id) { $found=$i; break } }
            if($found -lt 0) { $updated.Add($replacement) } else { $updated[$found]=$replacement }
        }
        $catalogJson = ConvertTo-Json -InputObject @($updated.ToArray()) -Depth 6
        $verifiedCatalog = ConvertFrom-Json -InputObject $catalogJson
        foreach ($entry in $catalog) {
            if (@($verifiedCatalog | Where-Object { $_.id -eq $entry.id }).Count -ne 1) {
                throw "Catalog preservation failed for ID: $($entry.id)"
            }
        }
        # Keep a complete backup when replacing existing registrations or source files.
        $backup = $null
        if ($ReplaceExisting) {
            $backup = Join-Path $ImageRoot ('alphabet-backups/' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
            New-Item -ItemType Directory -Force $backup | Out-Null
            Copy-Item -LiteralPath $catalogPath -Destination (Join-Path $backup 'catalog.json')
            foreach ($letter in $letters) {
                $filename = "$Prefix-$letter.png".ToLowerInvariant()
                $existing = Join-Path $sourceRoot $filename
                if(Test-Path -LiteralPath $existing) { Copy-Item -LiteralPath $existing -Destination (Join-Path $backup $filename) }
            }
            [IO.File]::WriteAllText((Join-Path $backup '.gdignore'), '', [Text.UTF8Encoding]::new($false))
        }
        New-Item -ItemType Directory -Force $sourceRoot | Out-Null
        foreach ($letter in $letters) {
            $filename = "$Prefix-$letter.png".ToLowerInvariant()
            Copy-Item -LiteralPath (Join-Path $stage $filename) -Destination (Join-Path $sourceRoot $filename)
        }
        [IO.File]::WriteAllText($catalogPath, $catalogJson + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
        Write-Output "Registered A-Z: font='$($family.Name)', style=$Style, canvas=${Size}x${Size}, padding=$Padding, prefix=$Prefix"
        Write-Output "White PNGs: $sourceRoot"
        Write-Output "Catalog: $catalogPath"
        if($backup) { Write-Output "Backup: $backup" }
        Write-Output 'Run build_with_assets_renew.bat to validate and publish white sources (this places the mod in the game).'
        Write-Output "Temporary renders retained at: $stage"
    } finally { foreach($glyph in $paths) { $glyph.path.Dispose() }; $format.Dispose() }
} finally {
    $fonts.Dispose()
    if ($privateFontPath) { $null=[MelodyFontProbe]::RemoveFontResourceEx($privateFontPath,16,[IntPtr]::Zero) }
}
