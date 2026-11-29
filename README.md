# Tourist Mod

A [BepInEx](https://github.com/BepInEx/BepInEx) mod for **Crush Crush** (Steam, Windows) that lets you revisit content you've already reached, without resetting or changing your save.

Relationships in Crush Crush only go forward. This mod lets you look back.

## Features

- **View any level you've reached.** Drag along the Affection Meter to see a girl as she was at an earlier level: her look, poses, greetings, and the Talk/Poke/Gift/Date lines and voice for that level. **Live** returns to her real level. Outfits are Lover-only, so they're hidden below Lover and come back on Live.
- **Replay a level-up.** **Level up** plays the level-up into the level you're viewing, like the game does: part 1, the game's Level Up button, part 2, then the level-up banner and the milestone picture (Awkward Besties, Girlfriend, Lover). It's only a replay: it can't level her up or unlock achievements.
- **Pick a specific line.** Selectors next to the meter choose an exact Talk/Flirt/Seduce line or poke line instead of a random one. Selected lines play as previews, with no hearts and no cooldown. At 0 the game behaves normally.
- **SFW switch.** With NSFW mode on, switch dialogue (text and voice) and Phone Fling pictures to their SFW versions. The game's own NSFW setting is unchanged. Only shown if NSFW mode is on.
- **Phone Fling transcript.** A read-only log of a fling up to where you've got, with both reply options side by side and your pick highlighted, plus a scrollbar.
- **Safe Exit.** An Exit button in the top bar that saves and closes the game without the crash report BepInEx otherwise causes on quit (see below).
- **Dark One & Q-Pernikiss.** Can be selected again after their storyline ends (viewable up to Girlfriend).

**View-only by design:** the mod never changes saved progress, hearts, money or outfits, and never unlocks content you haven't reached.

## Install

Download the latest zip from [Releases](../../releases):

- `TouristMod_vX_with_BepInEx.zip`: extract into the game folder (Steam > right-click Crush Crush > Manage > Browse local files), so `winhttp.dll` sits next to `CrushCrush.exe`.
- `TouristMod_vX_plugin_only.zip`: if you already use BepInEx 5 (x86), copy `BepInEx/plugins/TouristMod/` into your plugins folder.

**Upgrading from Love Level Viewer** (this mod's old name, v1.5.1 or older): delete `BepInEx/plugins/LoveLevelViewer/` first. The new version won't load while it's there. To keep your settings, rename `BepInEx/config/local.crushcrush.lovelevelviewer.cfg` to `local.touristmod.cfg`.

`BepInEx/LogOutput.log` should show `Tourist Mod <version> loaded.` Controls, settings and uninstall steps are in [README.txt](README.txt).

## Building

Requirements:
- Crush Crush with **BepInEx 5 (x86)** installed (the build compiles against the game's and BepInEx's DLLs, which aren't in this repo).
- A C# compiler: Visual Studio or the VS Build Tools (Roslyn `csc.exe`). Set `CSC=path/to/csc.exe` if it isn't found automatically.
- Git Bash (or another `sh` with `cygpath`) for `build.sh`, and Python 3 for `package.py`.

```sh
# Build TouristMod.dll (pass the game folder, or set CRUSHCRUSH_DIR)
sh build.sh "/d/SteamLibrary/steamapps/common/CrushCrush"

# Make the release zips in dist/
python package.py 1.6.0 "D:/SteamLibrary/steamapps/common/CrushCrush"
```

To test, copy `TouristMod.dll` into the game's `BepInEx/plugins/` with the game closed.

If the repo is cloned to `<game>/_mods_src/TouristMod`, the game folder argument can be left out.

## How it works

Everything is in [TouristMod.cs](TouristMod.cs), using Harmony patches:

- A girl's level (and outfit) fields are swapped to the viewed values **only** while the game is picking a sprite or line, and swapped back for anything that saves or checks progress.
- The SFW switch and the Dark One / Q-Pernikiss unlock are small IL transpilers that change one specific check each.
- The transcript reads a fling's saved choices without writing anything.

A game update can break the patches. If it does, the log will usually say which one.

### Crash report on exit (BepInEx, not this mod)

With BepInEx loaded, a normal quit crashes inside Mono's shutdown (`mono_jit_cleanup` → `mono_domain_free`) and Steam files a crash report. Tested: the stock game exits cleanly, BepInEx alone crashes, and the `HarmonyBackend` setting doesn't change it. It happens after the game has saved, so progress is safe. The **Exit** button runs the game's own quit-time save (`GameState.StoreState(force)` + `PlayerPrefs.Save()`, including the Steam Cloud write), shuts Steam down, then ends the process before Mono's cleanup. For testing, building with `CSC_FLAGS=-define:TM_TEST` adds an automatic Exit trigger (only when `BepInEx/config/tm_test_exit` exists).

## License

MIT for this mod's source (see [LICENSE](LICENSE)). Crush Crush and its content belong to Sad Panda Studios; this is an unofficial fan mod. Release zips bundle BepInEx, which is LGPL-2.1.
