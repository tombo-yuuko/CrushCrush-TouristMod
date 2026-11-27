"""Makes the release zips in dist/ from the built LoveLevelViewer.dll.

Usage:  python package.py <version> [path-to-CrushCrush-folder]

The game folder (which must have BepInEx 5 x86 installed) can also come from
$CRUSHCRUSH_DIR. If neither is given, the repo is assumed to live in
<game>/_mods_src/LoveLevelViewer. BepInEx's loader files are copied from it into
the "with_BepInEx" zip.
"""
import os
import sys
import zipfile

here = os.path.dirname(os.path.abspath(__file__))
if len(sys.argv) < 2:
    sys.exit(__doc__)
ver = sys.argv[1]
game = sys.argv[2] if len(sys.argv) > 2 else os.environ.get("CRUSHCRUSH_DIR", os.path.join(here, "..", ".."))
game = os.path.normpath(game)
out = os.path.join(here, "dist")

dll = os.path.join(here, "LoveLevelViewer.dll")
readme = os.path.join(here, "README.txt")
core = os.path.join(game, "BepInEx", "core")
for path in (dll, readme, core, os.path.join(game, "winhttp.dll")):
    if not os.path.exists(path):
        sys.exit("Missing: " + path + "  (build first, and check the game folder has BepInEx installed)")

os.makedirs(out, exist_ok=True)
plug = "BepInEx/plugins/LoveLevelViewer/"

full = os.path.join(out, f"LoveLevelViewer_v{ver}_with_BepInEx.zip")
with zipfile.ZipFile(full, "w", zipfile.ZIP_DEFLATED) as z:
    for f in ("winhttp.dll", "doorstop_config.ini", ".doorstop_version"):
        z.write(os.path.join(game, f), f)
    for f in sorted(os.listdir(core)):
        z.write(os.path.join(core, f), "BepInEx/core/" + f)
    z.write(dll, plug + "LoveLevelViewer.dll")
    z.write(readme, plug + "README.txt")
    z.write(readme, "LoveLevelViewer_README.txt")

only = os.path.join(out, f"LoveLevelViewer_v{ver}_plugin_only.zip")
with zipfile.ZipFile(only, "w", zipfile.ZIP_DEFLATED) as z:
    z.write(dll, plug + "LoveLevelViewer.dll")
    z.write(readme, plug + "README.txt")

for p in (full, only):
    print(p, os.path.getsize(p))
    for n in zipfile.ZipFile(p).namelist():
        print("   ", n)
