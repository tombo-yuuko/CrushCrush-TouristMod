#!/bin/sh
# Builds LoveLevelViewer.dll against the game's assemblies + BepInEx core.
#
# Usage:  sh build.sh [path-to-CrushCrush-folder]
#
# The game folder can also come from $CRUSHCRUSH_DIR. If neither is given, the repo is
# assumed to live in <game>/_mods_src/LoveLevelViewer. BepInEx must be installed in the
# game folder (BepInEx/core). The C# compiler comes from $CSC, or is looked up in the usual
# Visual Studio / Build Tools locations.
set -e
HERE="$(cd "$(dirname "$0")" && pwd)"
GAME="${1:-${CRUSHCRUSH_DIR:-$HERE/../..}}"
MANAGED="$GAME/CrushCrush_Data/Managed"
CORE="$GAME/BepInEx/core"

[ -d "$MANAGED" ] || { echo "Game not found: $MANAGED (pass the CrushCrush folder as an argument)"; exit 1; }
[ -f "$CORE/BepInEx.dll" ] || { echo "BepInEx not found: $CORE (install BepInEx 5 x86 into the game first)"; exit 1; }

if [ -z "$CSC" ]; then
  for c in "/c/Program Files/Microsoft Visual Studio"/*/*/MSBuild/Current/Bin/Roslyn/csc.exe \
           "/c/Program Files (x86)/Microsoft Visual Studio"/*/*/MSBuild/Current/Bin/Roslyn/csc.exe; do
    [ -f "$c" ] && { CSC="$c"; break; }
  done
fi
[ -n "$CSC" ] && [ -f "$CSC" ] || { echo "C# compiler not found. Install Visual Studio or Build Tools, or set CSC=path/to/csc.exe"; exit 1; }

REFS=""
for f in "$MANAGED"/*.dll; do REFS="$REFS -r:$(cygpath -w "$f")"; done
"$CSC" -nologo -noconfig -nostdlib+ -target:library -optimize+ -langversion:7.3 \
  -out:"$(cygpath -w "$HERE/LoveLevelViewer.dll")" $REFS \
  -r:"$(cygpath -w "$CORE/BepInEx.dll")" -r:"$(cygpath -w "$CORE/0Harmony.dll")" \
  "$(cygpath -w "$HERE/LoveLevelViewer.cs")"
echo "Built $HERE/LoveLevelViewer.dll"
