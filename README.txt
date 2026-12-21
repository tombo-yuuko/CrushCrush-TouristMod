TOURIST MOD  v1.7.0  -  a mod for Crush Crush (Steam, Windows)
=====================================================================

Relationships in Crush Crush only go forward. This mod lets you look back:
view any girl at any relationship level you've already reached, with that
level's look, poses, dialogue and voice lines, without resetting anything.

It's view-only. Your save, hearts, money and progress are never changed.


FEATURES
--------
On the girl screen, around the Affection Meter:

* Drag / click along the meter    View her at that level. Only levels you've
  (or mouse wheel over it)        already reached can be picked (faded ticks
                                  are locked). She greets you as she did then,
                                  and Talk/Poke/Gift/Date use that level's lines.
                                  Outfits are Lover-only, so below Lover she's
                                  shown without one; Live puts it back. Your
                                  outfit choice is never changed.

* Live (under the meter, left)    Back to her real, current level.

* Level up (under Live)           Replays the level-up into the level you're
                                  viewing, like the game: part 1 with its voice
                                  and the game's Level Up button, which shows
                                  part 2, then the level-up banner at the top
                                  of the screen and the milestone picture
                                  (Awkward Besties, Girlfriend, Lover). It's
                                  only a replay: the button never levels her up
                                  and no achievement is unlocked.

* Line selectors (right of meter) Up/down arrows (or mouse wheel on the
  [ ^ ] [ 3/7 ] [ v ]             number) pick a specific line.
                                  Top (gold):    Talk/Flirt/Seduce lines.
                                  Middle (blue): poke lines.
                                  Bottom (green): greetings, played with the
                                  Greet button under it (see below).
                                  0 = normal game behaviour (random line,
                                  hearts, cooldown). 1+ = the Talk button /
                                  clicking her plays that exact line as a
                                  preview: no hearts, no cooldown. While a
                                  poke line is selected, clicking her doesn't
                                  add hearts; set it back to 0 for that.
                                  Nude outfits have their own lines.

* Greet (under the bottom         Replays a greeting at the level you're
  selector)                       viewing. 0 = a random one, like selecting
                                  her. The list holds her level greetings,
                                  then the reactions that normally depend on
                                  which girl you had open before her; the
                                  Greet button names the trigger, e.g.
                                  "after Ayano" or "about Cassie".

* F8                              Show / hide the controls.

* SFW (top bar, by the X)         With NSFW mode on, switch the DIALOGUE
  or F9                           (text + voice) to the SFW writing, plus the
                                  Phone Fling pictures (chat + gallery). The
                                  girls' own pictures and outfits stay as they
                                  are, and the game's NSFW setting isn't
                                  changed. Covers girl dialogue, phone flings
                                  and the newer dialogue scenes. Hidden while
                                  NSFW is off. An open Transcript updates
                                  straight away; the phone chat and gallery
                                  change the next time you open that fling.

* Transcript (phone, top bar)     A scrollable, read-only log of the open
                                  Phone Fling, up to where you've got. Where you
                                  had to pick a reply, both options are shown
                                  side by side with your pick highlighted, and
                                  her lines that change with your pick are
                                  shown both ways. Scroll with the mouse wheel
                                  or the scrollbar. Never changes the fling.
                                  Phone calls (Renee, Nova, Mallory): each
                                  voiced line has a play button, and each run
                                  of voiced lines up to the next reply has a
                                  "Play call" button (one per reply path where
                                  her lines differ). Click it again, start
                                  another line, or close the transcript to
                                  stop. Replays never change fling timers.

* Safe quit                       Closing the game (its X button, the window's
                                  close button, Alt+F4) saves and closes
                                  without the crash report BepInEx otherwise
                                  causes (see NOTES). Nothing to click.

* Dark One & Q-Pernikiss          Normally locked once their storyline ends.
                                  With this mod you can select them again and
                                  view them up to Girlfriend (their "Lover"
                                  stage is the departure, so it's skipped).
                                  Nothing about the ending is undone.


INSTALL
-------
1. Find your game folder: in Steam, right-click Crush Crush > Manage >
   Browse local files.
2. Extract this zip INTO that folder, so that winhttp.dll and the BepInEx
   folder end up next to CrushCrush.exe.
3. Start the game. The first launch takes a few seconds longer.

Check it worked: BepInEx\LogOutput.log should contain
"Tourist Mod 1.7.0 loaded."

Upgrading from "Love Level Viewer" (this mod's old name, v1.5.1 or older)?
Delete BepInEx\plugins\LoveLevelViewer\ first. While it's there, the new
version won't load. Your old settings are in
BepInEx\config\local.crushcrush.lovelevelviewer.cfg; rename it to
local.touristmod.cfg to keep them.

Already use BepInEx 5 (x86) for other mods? Just copy
BepInEx\plugins\TouristMod\ into your existing plugins folder.


SETTINGS
--------
After the first launch, edit (with the game closed):
    BepInEx\config\local.touristmod.cfg

  LeftButtonsX, LiveY, LevelUpY   Move the Live / Level up buttons.
  SelectorX, TalkSelectorY,       Move the line selectors and the Greet
  PokeSelectorY, GreetSelectorY,  button.
  GreetButtonOffsetY
  UnlockFinishedGirls             false = keep Dark One / Q-Pernikiss locked
                                  after their storyline, like the base game.
  ToggleKey                       Key that shows/hides the controls.
  SfwDialogue / SfwToggleKey      SFW switch on/off and its key.
  SfwPhoneArt                     false = the SFW switch changes fling text
                                  only, not fling pictures.
  SfwToggleOffsetX / Y            Move the SFW switch.
  TranscriptButtonNudgeX / Y      Nudge the phone's Transcript button.
  TranscriptFontSize              Transcript text size.
  SafeQuit                        false = use the game's normal quit.


UNINSTALL
---------
Delete winhttp.dll, doorstop_config.ini, .doorstop_version and the
BepInEx folder from the game folder. No game files are modified.

To keep BepInEx for other mods, delete only
BepInEx\plugins\TouristMod\.


NOTES
-----
* Unofficial fan mod, not affiliated with Sad Panda Studios. Use at your
  own risk.
* A game update can break it. If the controls disappear or the game acts
  strangely, remove the mod and check for a newer version.
* Crash report when closing the game: with BepInEx installed, this game
  crashes at the very end of a normal quit (inside Mono's shutdown), and
  Steam files a crash report. It happens with BepInEx alone, without this
  mod, and the stock game doesn't do it. It's harmless: the game has
  already saved by then. The mod's safe quit avoids it: when you close the
  game it runs the game's own save, then closes before the crashing step.
  (Ending the game from Steam's Stop button skips this.)
* The SFW switch doesn't change girl intros/cutscenes whose text is packed
  with their NSFW pictures.
* Bundled loader: BepInEx 5.4.23.6 (x86), https://github.com/BepInEx/BepInEx
  (LGPL-2.1).
