Fool Melody Replacer
===================

A client-side Slay the Spire 2 mod that lets you customize the Fool's melody
names, symbols and colors. It does not change card effects or network behavior.
Requires BaseLib. The Fool features are intended for the Public Beta branch.

Manual release installation
---------------------------
Close the game. Extract the release archive into the game's mods directory,
so that mods/FoolMelodyReplacer/ contains these three files:
  FoolMelodyReplacer.dll
  FoolMelodyReplacer.json
  FoolMelodyReplacer.pck

Keep BaseLib installed. Check the Mods screen to make sure the intended version
is selected when a Workshop copy is also present. To return to the Workshop copy,
close the game and remove the manually installed FoolMelodyReplacer folder.

Compatibility
-------------
The mod only rewrites descriptions whose original text matches a known rule.
New or changed descriptions are preserved until the rules are updated.
Runtime textures remain mod-owned across room transitions.
Anonymous hover tips from other mods are left unchanged.

The anonymous-hover fix has passed isolated before/after tests. A full comparison
with the Steam Workshop build of Relic Stats on Linux is still pending.

Building from source
--------------------
Install the .NET 9 SDK and the compatible Godot/MegaDot C# editor required by
Slay the Spire 2 mod development. The game and BaseLib must be available locally.

Set Sts2Path, GodotPath and ModsPath for your machine. These can be passed as
MSBuild properties or stored in a local Directory.Build.props (ignored by Git).
Use a separate ModsPath when checking a build to avoid replacing installed mods.

Build the DLL:
  dotnet build FoolMelodyReplacer.sln -p:ModsPath=<output-directory-with-trailing-slash>

Build the complete release, including the required PCK:
  dotnet publish FoolMelodyReplacer.sln -c ExportRelease -p:Optimize=true -p:GodotPath=<editor-executable> -p:ModsPath=<output-directory-with-trailing-slash>

The export output directory contains the mod DLL, manifest and PCK.
Do not include development PDBs, logs, saves or local configuration in releases.

Updating localization rules
---------------------------
Keep GDRE extraction folders named original_<version> together under one parent.
Previously used versions must remain available so their rules can be preserved.
After extracting a new version, run from PowerShell:
  .\tools\update-melody-localization.ps1 -SourceRoot <extraction-folder>
  .\tools\update-melody-localization.ps1 -SourceRoot <extraction-folder> -VerifyOnly

The generator preserves old rules and records missing localized keys separately.
It uses the game's English fallback without inventing translations.

Assets and notices
------------------
Image sources and catalogs are under FoolMelodyReplacer/images/.
See THIRD_PARTY_NOTICES.txt and FoolMelodyReplacer/licenses/ for asset notices.
Original game artwork remains the property of its respective rights holders.
