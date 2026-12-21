// Tourist Mod - a BepInEx 5 plugin for Crush Crush.
//
// For players who have reached content already: revisit it without changing progress.
// * View a girl at any relationship level she has reached (sprite/mood, pose, dialogue
//   and voice). Outfits are Lover-only, so they're hidden below Lover.
// * Pick a specific Talk/Flirt/Seduce or poke line instead of a random one.
// * Replay a level-up (both parts, the game's Level Up button, milestone picture).
// * Dark One / Q-Pernikiss can be selected again after their storyline.
// * SFW switch: SFW dialogue + Phone Fling pictures while NSFW mode is on.
// * Phone Fling transcript: read-only log with both reply options side by side.
// * Greeting replay, including reactions to the previously selected girl.
// * Safe quit: avoids the crash report BepInEx causes when the game closes.
//
// SAFETY: this never changes saved progress. The girl's private `love` (and outfit) fields
// are swapped to the viewed values ONLY for the duration of purely visual methods
// (Greeting/Talk/Poke/Date/Gift/GetBundles/GetSprite), and swapped back to the real values
// for any nested call that saves or evaluates game logic (StoreState, requirements, hearts,
// AdvanceRelationship, ...). Selected lines play as previews (no hearts, no cooldown, no
// save), the level-up replay can't trigger a real level-up, and the transcript only reads
// the fling. View overrides live in memory only.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TouristMod
{
    [BepInPlugin(Guid, "Tourist Mod", Version)]
    // The same mod was called "Love Level Viewer" up to v1.5.1. If that old plugin is still installed,
    // BepInEx won't load this one, so the two never patch the game twice.
    [BepInIncompatibility("local.crushcrush.lovelevelviewer")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "local.touristmod";
        public const string Version = "1.7.0";

        internal static ManualLogSource Log;

        // All positions are in the affection meter's local units (same space as the game's
        // pointer: -210 = Adversary, 16 = Lover, y 79 = meter centre; +y is up).
        internal static ConfigEntry<float> TrackStartX;
        internal static ConfigEntry<float> TrackEndX;
        internal static ConfigEntry<float> TrackY;
        internal static ConfigEntry<float> LeftButtonsX;
        internal static ConfigEntry<float> LiveY;
        internal static ConfigEntry<float> LevelUpY;
        internal static ConfigEntry<float> SelectorX;
        internal static ConfigEntry<float> TalkSelectorY;
        internal static ConfigEntry<float> PokeSelectorY;
        internal static ConfigEntry<bool> UnlockFinishedGirls;
        internal static ConfigEntry<KeyboardShortcut> ToggleKey;
        internal static ConfigEntry<bool> ShowControls;
        internal static ConfigEntry<bool> SfwDialogue;
        internal static ConfigEntry<bool> SfwPhoneArt;
        internal static ConfigEntry<KeyboardShortcut> SfwToggleKey;
        internal static ConfigEntry<float> SfwToggleOffsetX;
        internal static ConfigEntry<float> SfwToggleOffsetY;
        internal static ConfigEntry<bool> SafeQuit;
        internal static ConfigEntry<float> GreetSelectorY;
        internal static ConfigEntry<float> GreetButtonOffsetY;
        internal static ConfigEntry<float> TranscriptButtonNudgeX;
        internal static ConfigEntry<float> TranscriptButtonNudgeY;
        internal static ConfigEntry<int> TranscriptFontSize;

        private void Awake()
        {
            SfwDialogue = Config.Bind("SFW Dialogue", "SfwDialogue", false, "Use the SFW dialogue (text + voice) even while NSFW mode is on. Girl images and outfits are not affected.");
            SfwPhoneArt = Config.Bind("SFW Dialogue", "SfwPhoneArt", true, "When SfwDialogue is on, Phone Fling pictures (chat + gallery) use the SFW versions too.");
            SfwToggleKey = Config.Bind("SFW Dialogue", "SfwToggleKey", new KeyboardShortcut(KeyCode.F9), "Key that flips SfwDialogue.");
            SfwToggleOffsetX = Config.Bind("SFW Dialogue", "SfwToggleOffsetX", -70f, "Top-bar switch position, X offset from the game's X close button.");
            SfwToggleOffsetY = Config.Bind("SFW Dialogue", "SfwToggleOffsetY", 0f, "Top-bar switch position, Y offset from the game's X close button.");
            SafeQuit = Config.Bind("Safe Exit", "SafeQuit", true, "Quitting the game (its X button, the window's close button, Alt+F4) saves and closes without the crash report BepInEx otherwise causes. false = the game's normal quit.");
            TranscriptButtonNudgeX = Config.Bind("Phone Transcript", "TranscriptButtonNudgeX", -5f, "Transcript button: X nudge from its spot centred between the back arrow and the contact picture.");
            TranscriptButtonNudgeY = Config.Bind("Phone Transcript", "TranscriptButtonNudgeY", 0f, "Transcript button: Y nudge from that spot.");
            TranscriptFontSize = Config.Bind("Phone Transcript", "TranscriptFontSize", 13, "Font size of the transcript text.");
            Log = Logger;
            TrackStartX = Config.Bind("Layout", "TrackStartX", -210f, "X of the Adversary end of the affection meter.");
            TrackEndX = Config.Bind("Layout", "TrackEndX", 16f, "X of the Lover end of the affection meter.");
            TrackY = Config.Bind("Layout", "TrackY", 79f, "Y of the affection meter.");
            LeftButtonsX = Config.Bind("Layout", "LeftButtonsX", -185f, "X (centre) of the Live and Level up buttons, under the left end of the meter.");
            LiveY = Config.Bind("Layout", "LiveY", 49f, "Y (centre) of the Live button.");
            LevelUpY = Config.Bind("Layout", "LevelUpY", 30f, "Y (centre) of the Level up button.");
            SelectorX = Config.Bind("Layout", "SelectorX", 50f, "X (centre) of the two line selectors, right of the meter.");
            TalkSelectorY = Config.Bind("Layout", "TalkSelectorY", 117f, "Y (centre) of the Talk/Flirt/Seduce line selector (level with that button).");
            PokeSelectorY = Config.Bind("Layout", "PokeSelectorY", 35f, "Y (centre) of the poke line selector.");
            GreetSelectorY = Config.Bind("Layout", "GreetSelectorY", -47f, "Y (centre) of the greeting selector.");
            GreetButtonOffsetY = Config.Bind("Layout", "GreetButtonOffsetY", -30f, "Greet button position, Y offset from the greeting selector.");
            UnlockFinishedGirls = Config.Bind("General", "UnlockFinishedGirls", true, "Let Dark One and Q-Pernikiss be selected again after their storyline ends (viewable up to Girlfriend).");
            ToggleKey = Config.Bind("General", "ToggleKey", new KeyboardShortcut(KeyCode.F8), "Show/hide the viewer controls.");
            ShowControls = Config.Bind("General", "ShowControls", true, "Whether the viewer controls are shown.");

            new Harmony(Guid).PatchAll(typeof(Plugin).Assembly);
            SafeExit.Install();
            Log.LogInfo("Tourist Mod " + Version + " loaded.");
        }

        private void Update()
        {
            if (ToggleKey.Value.IsDown())
            {
                ShowControls.Value = !ShowControls.Value;
                ViewerUI.ApplyVisibilityAll();
            }
            if (SfwToggleKey.Value.IsDown()) SfwText.Toggle();
            SfwText.TickTopBarSwitch();
            SafeExit.Tick();
        }

    }

    // ---------------------------------------------------------------------
    // View state + love-field swapping
    // ---------------------------------------------------------------------
    internal static class ViewState
    {
        public const int MaxLevel = 9;

        private static readonly Dictionary<Girl, int> overrides = new Dictionary<Girl, int>();
        private static readonly AccessTools.FieldRef<Girl, Girl.LoveLevel> loveField =
            AccessTools.FieldRefAccess<Girl, Girl.LoveLevel>("love");

        // Outfits are Lover-only (their sprites, poses and the Nude dialogue only exist at Lover),
        // so while a lower level is viewed the outfit is swapped to None in the same scopes.
        private static readonly AccessTools.FieldRef<Girl, Requirement.OutfitType> clothingField =
            AccessTools.FieldRefAccess<Girl, Requirement.OutfitType>("clothing");

        private static Girl swapped;            // girl whose fields currently hold the viewed values
        private static Girl.LoveLevel savedReal; // her real level while swapped
        private static Requirement.OutfitType savedClothing; // her real outfit while swapped
        private static int swappedValue;
        private static bool stripOutfit;         // viewed level is below Lover
        private static bool inReal;              // inside a "real" scope that temporarily restored the fields

        public static int SetGirlInternalDepth;

        /// When ForcedLine > 0, GirlModel.GetText returns that (1-based) line of the forced types.
        public static int ForcedLine;
        public static GirlModel.TextType ForcedType;
        public static GirlModel.TextType ForcedNudeType;

        /// When set, Girl.Greeting() speaks this line instead of the one it picked.
        public static GirlModel.GirlText ForcedGreet;

        public static bool InVisualScope { get { return swapped != null && !inReal; } }

        public static int RealLove(Girl g)
        {
            if (g == null) return 0;
            if (g == swapped && !inReal) return Mathf.Clamp((int)savedReal, 0, MaxLevel);
            return g.Love;
        }

        public static bool TryGetOverride(Girl g, out int level)
        {
            level = 0;
            return g != null && overrides.TryGetValue(g, out level);
        }

        public static bool HasOverride(Girl g) { return g != null && overrides.ContainsKey(g); }

        /// Dark One / Q-Pernikiss after their storyline ended (real Love 9 = "gone").
        public static bool IsFinishedStoryGirl(Girl g)
        {
            return g != null && !Universe.PES &&
                   (g.GirlName == Balance.GirlName.DarkOne || g.GirlName == Balance.GirlName.QPiddy) &&
                   RealLove(g) >= MaxLevel;
        }

        /// Highest level that can be viewed. Finished story girls stop at Girlfriend:
        /// their "Lover" stage is the departure and has no normal dialogue.
        public static int MaxView(Girl g)
        {
            return IsFinishedStoryGirl(g) ? MaxLevel - 1 : RealLove(g);
        }

        public static int ViewedLevel(Girl g)
        {
            int lvl;
            return TryGetOverride(g, out lvl) ? lvl : RealLove(g);
        }

        public static void SetOverride(Girl g, int level)
        {
            if (g == null) return;
            level = Mathf.Clamp(level, 0, MaxView(g)); // only levels she has actually reached
            if (level == RealLove(g)) overrides.Remove(g);
            else overrides[g] = level;
        }

        /// Force an override even when it equals the real level.
        public static void SetOverrideRaw(Girl g, int level)
        {
            if (g == null) return;
            overrides[g] = Mathf.Clamp(level, 0, MaxView(g));
        }

        public static void ClearOverride(Girl g) { if (g != null) overrides.Remove(g); }
        public static void ClearAll() { overrides.Clear(); }

        // ---- visual scope: field = viewed level ----
        public static bool BeginVisual(Girl g)
        {
            int level;
            if (swapped != null || inReal || !TryGetOverride(g, out level)) return false;
            savedReal = loveField(g);
            swapped = g;
            swappedValue = level;
            loveField(g) = (Girl.LoveLevel)level;
            stripOutfit = level < MaxLevel;
            if (stripOutfit)
            {
                savedClothing = clothingField(g);
                clothingField(g) = Requirement.OutfitType.None;
            }
            return true;
        }

        public static void EndVisual(bool began)
        {
            if (!began || swapped == null) return;
            loveField(swapped) = savedReal;
            if (stripOutfit) clothingField(swapped) = savedClothing;
            swapped = null;
        }

        // ---- real scope: fields = real values (nested inside a visual scope) ----
        public static bool BeginReal(Girl g)
        {
            if (swapped == null || inReal || g != swapped) return false;
            loveField(g) = savedReal;
            if (stripOutfit) clothingField(g) = savedClothing;
            inReal = true;
            return true;
        }

        public static void EndReal(bool began)
        {
            if (!began) return;
            inReal = false;
            if (swapped == null) return;
            savedReal = loveField(swapped); // keep any legitimate change made by the real code
            loveField(swapped) = (Girl.LoveLevel)swappedValue;
            if (stripOutfit)
            {
                savedClothing = clothingField(swapped);
                clothingField(swapped) = Requirement.OutfitType.None;
            }
        }
    }

    // ---------------------------------------------------------------------
    // Dialogue line lookup (mirrors GirlModel.GetText's filter, in the same order)
    // ---------------------------------------------------------------------
    internal static class DialogueLines
    {
        private static readonly MethodInfo getTimeline = AccessTools.Method(typeof(GirlModel), "GetTimeline");

        public static List<GirlModel.GirlText> Matches(GirlModel model, GirlModel.TextType type, int level)
        {
            List<GirlModel.GirlText> list = new List<GirlModel.GirlText>();
            if (model == null || model.Text == null) return list;
            int timeline = 0;
            try { timeline = (int)getTimeline.Invoke(model, null); } catch (Exception) { }
            foreach (GirlModel.GirlText item in model.Text)
            {
                if (item.IsMatch(type) && (item.MinLevel == -1 || (item.MinLevel <= level && item.MaxLevel >= level)) && item.Timeline == timeline)
                    list.Add(item);
            }
            return list;
        }
    }

    // ---------------------------------------------------------------------
    // Harmony patches
    // ---------------------------------------------------------------------

    /// Methods that only choose sprites / dialogue: they see the viewed level.
    [HarmonyPatch]
    internal static class VisualScopePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            Type t = typeof(Girl);
            yield return AccessTools.Method(t, "Greeting");
            yield return AccessTools.Method(t, "Talk");
            yield return AccessTools.Method(t, "Poke");
            yield return AccessTools.Method(t, "Date");
            yield return AccessTools.Method(t, "Gift", Type.EmptyTypes);
            yield return AccessTools.Method(t, "Gift", new[] { typeof(Requirement.OutfitType) });
            yield return AccessTools.Method(t, "GetBundles");
            yield return AccessTools.Method(t, "GetSprite"); // outfit sprite / pose (async callbacks re-enter it)
        }

        private static void Prefix(Girl __instance, out bool __state)
        {
            __state = ViewState.BeginVisual(__instance);
        }

        private static Exception Finalizer(Exception __exception, bool __state)
        {
            ViewState.EndVisual(__state);
            return __exception;
        }
    }

    /// Girls.SetSprite (the GetSprite callback) shows the animated or static pose based on the
    /// girl's outfit, so it must see the same (stripped) outfit as GetSprite did.
    [HarmonyPatch(typeof(Girls), "SetSprite")]
    internal static class SetSpriteScopePatch
    {
        private static void Prefix(Girl girl, out bool __state)
        {
            __state = girl != null && ViewState.BeginVisual(girl);
        }

        private static Exception Finalizer(Exception __exception, bool __state)
        {
            ViewState.EndVisual(__state);
            return __exception;
        }
    }

    /// Methods that save or evaluate progress: they always see the real level.
    [HarmonyPatch]
    internal static class RealScopePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            Type t = typeof(Girl);
            string[] names =
            {
                "CheckCachedRequirements", "MeetsRequirements", "ResetRequirements",
                "StoreState", "StoreStateFast", "SetLove", "SetHearts",
                "AdvanceRelationship", "RequestClothing", "SetIcon", "PerformUpdate",
            };
            foreach (string n in names)
            {
                MethodInfo m = AccessTools.Method(t, n);
                if (m != null) yield return m;
                else Plugin.Log.LogWarning("RealScope: method not found: " + n);
            }
            yield return AccessTools.PropertySetter(t, "Love");
            yield return AccessTools.PropertySetter(t, "Hearts");
        }

        private static void Prefix(Girl __instance, out bool __state)
        {
            __state = ViewState.BeginReal(__instance);
        }

        private static Exception Finalizer(Exception __exception, bool __state)
        {
            ViewState.EndReal(__state);
            return __exception;
        }
    }

    /// Every greeting a girl can say at a level, in the order the selector shows them:
    /// her level greetings, then the reactions that depend on which girl was selected before her
    /// (mirrors the choices in Girl.Greeting()).
    internal static class GreetingLines
    {
        internal struct Entry
        {
            public GirlModel.GirlText Text;
            public string Caption; // null for a plain level greeting
        }

        public static List<Entry> For(Girl g)
        {
            List<Entry> list = new List<Entry>();
            if (g == null || g.Data == null || g.Data.Text == null) return list;
            GirlModel model = g.Data;
            int level = ViewState.ViewedLevel(g);
            bool nude = g.Clothing == Requirement.OutfitType.Nude && !ViewState.HasOverride(g);

            foreach (GirlModel.GirlText t in DialogueLines.Matches(model, nude ? GirlModel.TextType.GreetNude : GirlModel.TextType.Greet, level))
                Add(list, t, null);

            // At Lover she reacts to the girl you came from; below Lover, a jealous line on a repeat visit.
            GirlModel.TextType character = level >= ViewState.MaxLevel ? GirlModel.TextType.GreetCharacterGood : GirlModel.TextType.GreetCharacterBad;
            foreach (GirlModel.GirlText t in model.Text)
                if (t.Type == character && !string.IsNullOrEmpty(t.TargetGirl)) Add(list, t, "after " + t.TargetGirl);

            if (level > 1)
            {
                // Remarks about the girl you came from ("idle<Name>Talk"), or about anyone ("idleAny").
                if (model.OtherText != null)
                {
                    List<string> keys = new List<string>(model.OtherText.Keys);
                    keys.Sort(StringComparer.OrdinalIgnoreCase);
                    foreach (string key in keys)
                    {
                        if (key == "idleAny" || !key.StartsWith("idle") || !key.EndsWith("Talk") || key.Length <= 8) continue;
                        foreach (GirlModel.GirlText t in model.OtherText[key]) Add(list, t, "about " + key.Substring(4, key.Length - 8));
                    }
                    List<GirlModel.GirlText> any;
                    if (model.OtherText.TryGetValue("idleAny", out any))
                        foreach (GirlModel.GirlText t in any) Add(list, t, "about anyone");
                }
                if (g.GirlName != Balance.GirlName.Ayano)
                    foreach (GirlModel.GirlText t in DialogueLines.Matches(model, GirlModel.TextType.Ayano, level))
                        Add(list, t, "after Ayano");
            }
            return list;
        }

        private static void Add(List<Entry> list, GirlModel.GirlText t, string caption)
        {
            if (t != null) list.Add(new Entry { Text = t, Caption = caption });
        }
    }

    /// Girl.Greeting() ends with GetDialogueTranslationAndPlay(chosenLine, ..., "Greeting<level>").
    /// While a greeting is forced, swap in the selected line there, so the game still sets her mood
    /// and plays that line's voice.
    [HarmonyPatch(typeof(Girl), "GetDialogueTranslationAndPlay")]
    internal static class GreetingTextPatch
    {
        private static void Prefix(ref GirlModel.GirlText text, string type)
        {
            if (ViewState.ForcedGreet == null || type == null || !type.StartsWith("Greeting")) return;
            text = ViewState.ForcedGreet;
            ViewState.ForcedGreet = null;
        }
    }

    /// Return the selected line instead of a random one.
    [HarmonyPatch(typeof(GirlModel), "GetText", new[] { typeof(GirlModel.TextType), typeof(int) })]
    internal static class GetTextPatch
    {
        private static bool Prefix(GirlModel __instance, GirlModel.TextType type, int level, ref GirlModel.GirlText __result)
        {
            int pick = ViewState.ForcedLine;
            if (pick <= 0 || (type != ViewState.ForcedType && type != ViewState.ForcedNudeType)) return true;
            List<GirlModel.GirlText> lines = DialogueLines.Matches(__instance, type, level);
            if (pick > lines.Count) return true;
            __result = lines[pick - 1];
            return false;
        }
    }

    /// Talk/Flirt/Seduce button: with a line selected, play it as a preview instead.
    [HarmonyPatch(typeof(Girls), "BumpAffection")]
    internal static class BumpAffectionPatch
    {
        private static bool Prefix(Girls __instance)
        {
            ViewerUI ui = __instance.GetComponent<ViewerUI>();
            return ui == null || !ui.TryPlaySelectedTalk();
        }
    }

    /// Clicking / poking the girl: with a poke line selected, play it as a preview instead
    /// (also skips the click-for-hearts behaviour while a line is selected).
    [HarmonyPatch]
    internal static class PokePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Girls), "ClickGirl");
            yield return AccessTools.Method(typeof(Girls), "PokeGirl");
        }

        private static bool Prefix(Girls __instance)
        {
            ViewerUI ui = __instance.GetComponent<ViewerUI>();
            return ui == null || !ui.TryPlaySelectedPoke();
        }
    }

    /// Girls.SetGirl / SetGirlInternal start with
    ///   if (!PES && (girl == DarkOne || girl == QPiddy) && girl.Love == 9) return;
    /// Swap that one `girl.Love` read (the first after the DarkOne constant) for a helper,
    /// so finished story girls can be selected again. Nothing else in the methods changes.
    [HarmonyPatch]
    internal static class UnblockStoryGirlsPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Girls), "SetGirl", new[] { typeof(Girl) });
            yield return AccessTools.Method(typeof(Girls), "SetGirlInternal");
        }

        public static int LoveForBlockCheck(Girl g)
        {
            if (Plugin.UnlockFinishedGirls.Value && ViewState.IsFinishedStoryGirl(g)) return 0;
            return g.Love;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            MethodInfo getLove = AccessTools.PropertyGetter(typeof(Girl), "Love");
            MethodInfo helper = AccessTools.Method(typeof(UnblockStoryGirlsPatch), "LoveForBlockCheck");
            long darkOne = Convert.ToInt64(Balance.GirlName.DarkOne);
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);

            bool sawDarkOne = false, patched = false;
            for (int i = 0; i < code.Count; i++)
            {
                if (!sawDarkOne && code[i].LoadsConstant(darkOne)) { sawDarkOne = true; continue; }
                if (sawDarkOne && code[i].Calls(getLove))
                {
                    code[i] = new CodeInstruction(OpCodes.Call, helper) { labels = code[i].labels, blocks = code[i].blocks };
                    patched = true;
                    break;
                }
            }
            if (!patched) Plugin.Log.LogWarning("Could not find the Dark One / Q-Pernikiss block in " + original.Name + "; they stay locked.");
            return code;
        }
    }

    /// Selecting a finished story girl: open at her last real stage, and don't save her
    /// as the current girl (so the save still loads fine if the mod is removed).
    [HarmonyPatch(typeof(Girls), "SetGirl", new[] { typeof(Girl) })]
    internal static class SetGirlStoryGirlPatch
    {
        private const string Key = "CurrentGirl";

        private static void Prefix(Girl girl, out int __state)
        {
            __state = global::PlayerPrefs.GetInt(Key, 0);
            if (girl != null && ViewState.IsFinishedStoryGirl(girl) && !ViewState.HasOverride(girl))
                ViewState.SetOverrideRaw(girl, ViewState.MaxView(girl));
        }

        private static void Postfix(Girl girl, int __state)
        {
            if (girl != null && ViewState.IsFinishedStoryGirl(girl) && global::PlayerPrefs.GetInt(Key, 0) != __state)
                global::PlayerPrefs.SetInt(Key, __state);
        }
    }

    /// A real level-up or a full reset drops any override for that girl.
    [HarmonyPatch(typeof(Girl), "AdvanceRelationship")]
    internal static class AdvancePatch
    {
        private static void Postfix(Girl __instance) { ViewState.ClearOverride(__instance); }
    }

    [HarmonyPatch(typeof(Girl), "Reset")]
    internal static class ResetPatch
    {
        private static void Postfix() { ViewState.ClearAll(); }
    }

    /// Track when we're inside Girls.SetGirlInternal (any real interaction cancels a level-up
    /// replay), and refresh the meter afterwards.
    [HarmonyPatch(typeof(Girls), "SetGirlInternal")]
    internal static class SetGirlInternalPatch
    {
        private static void Prefix(Girls __instance, Girl girl, bool poke, bool talk, bool gift, bool greeting,
                                   bool date, bool outfit, bool followup)
        {
            ViewState.SetGirlInternalDepth++;
            // The game also calls this as a plain background refresh (GameState.UpdatePanelsInternal,
            // every time money/jobs/hobbies tick). Only a real interaction or a girl switch cancels a replay.
            // While the replay's Level Up bubble is up, the game itself ignores interactions with the same
            // girl (SetGirlInternal returns early when InteractionBox.LevelUp), so keep the replay then.
            bool girlSwitch = girl != Girls.CurrentGirl;
            bool interaction = poke || talk || gift || greeting || date || outfit || followup;
            ViewerUI ui = __instance.GetComponent<ViewerUI>();
            if (ui == null || !ui.ReplayActive) return;
            bool levelUpBoxUp = __instance.InteractionBox != null && __instance.InteractionBox.LevelUp;
            if (girlSwitch || (interaction && !levelUpBoxUp)) ui.CancelReplay();
        }

        private static Exception Finalizer(Exception __exception, Girls __instance)
        {
            ViewState.SetGirlInternalDepth--;
            ViewerUI ui = __instance.GetComponent<ViewerUI>();
            if (ui != null) ui.OnGirlRefreshed();
            return __exception;
        }
    }

    /// The game's Level Up button while a level-up REPLAY is showing: advance the replay and never
    /// run the real level-up (whichever way the button is wired: OnClose or OnClickAccept).
    [HarmonyPatch(typeof(Girls), "OnClickAccept")]
    internal static class OnClickAcceptPatch
    {
        private static bool Prefix(Girls __instance)
        {
            ViewerUI ui = __instance.GetComponent<ViewerUI>();
            if (ui != null && ui.ReplayActive)
            {
                ui.AdvanceReplay();
                return false;
            }
            return true;
        }
    }

    /// SetGirlInternal forces the "LikesYouLots" sprite when a *real* Lover is greeted.
    /// While viewing a lower level, keep the mood picked by the (overridden) greeting instead.
    [HarmonyPatch(typeof(Girl), "SetSpriteType")]
    internal static class SetSpriteTypePatch
    {
        private static bool Prefix(Girl __instance, Girl.SpriteType type)
        {
            if (ViewState.SetGirlInternalDepth > 0 && !ViewState.InVisualScope &&
                type == Girl.SpriteType.LikesYouLots && ViewState.HasOverride(__instance) &&
                ViewState.RealLove(__instance) == ViewState.MaxLevel)
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Girls), "UpdateAffectionPointerPosition")]
    internal static class PointerPositionPatch
    {
        private static void Postfix(Girls __instance, Girl girl)
        {
            ViewerUI ui = __instance.GetComponent<ViewerUI>();
            if (ui != null) ui.ApplyMeter(girl);
        }
    }

    [HarmonyPatch(typeof(Girls), "Start")]
    internal static class GirlsStartPatch
    {
        private static void Postfix(Girls __instance)
        {
            try
            {
                if (__instance.GetComponent<ViewerUI>() == null)
                    __instance.gameObject.AddComponent<ViewerUI>().Init(__instance);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Failed to build viewer UI: " + e);
            }
        }
    }

    /// Closing the speech box during a replay advances the replay instead.
    [HarmonyPatch(typeof(InteractionBox), "OnClose")]
    internal static class InteractionBoxClosePatch
    {
        private static bool Prefix(InteractionBox __instance)
        {
            ViewerUI ui = ViewerUI.Active;
            if (ui != null && ui.HandleBoxClose(__instance)) return false;
            return true;
        }
    }

    // ---------------------------------------------------------------------
    // UI
    // ---------------------------------------------------------------------

    /// An up / number / down selector for one kind of dialogue line. 0 = game's random pick.
    internal class LineSelector
    {
        public GirlModel.TextType Normal;
        public GirlModel.TextType Nude;
        public Func<Girl, int> Counter; // optional: count lines another way (greetings)
        public int Selected;
        public int Count;
        private string key = "";

        public Button Up, Down;
        public Image UpImage, DownImage;
        public Text Label;
        public Color ActiveColor;

        public GirlModel.TextType TypeFor(Girl g)
        {
            // While a lower level is viewed her outfit is stripped (see ViewState), so the Nude lines don't apply.
            return g != null && g.Clothing == Requirement.OutfitType.Nude && !ViewState.HasOverride(g) ? Nude : Normal;
        }

        public void Refresh(Girl g, Color arrowOn, Color off)
        {
            string k = g == null ? "" : (g.GirlName + "|" + ViewState.ViewedLevel(g) + "|" + TypeFor(g) + "|" + SfwText.NsfwForText());
            if (k != key)
            {
                key = k;
                Selected = 0; // a different list of lines: back to normal random behaviour
                Count = (g == null || g.Data == null) ? 0
                      : Counter != null ? Counter(g)
                      : DialogueLines.Matches(g.Data, TypeFor(g), ViewState.ViewedLevel(g)).Count;
            }
            if (Selected > Count) Selected = 0;
            if (Label == null) return;

            Label.text = Selected + "/" + Count;
            Label.color = Selected == 0 ? new Color(1f, 1f, 1f, 0.7f) : ActiveColor;
            bool can = g != null && Count > 0;
            Up.interactable = Down.interactable = can;
            UpImage.color = DownImage.color = can ? arrowOn : off;
        }

        public void Step(int delta)
        {
            if (Count <= 0) return;
            int n = Count + 1; // 0..Count, wrapping
            Selected = ((Selected + delta) % n + n) % n;
        }
    }

    public class ViewerUI : MonoBehaviour
    {
        private static readonly List<ViewerUI> all = new List<ViewerUI>();
        internal static ViewerUI Active
        {
            get
            {
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && all[i].isActiveAndEnabled) return all[i];
                return null;
            }
        }

        private Girls girls;
        private Color[] colors;
        private RectTransform root;
        private Font font, arial;
        private Image[] ticks = new Image[ViewState.MaxLevel + 1];
        private Button liveButton, levelUpButton;
        private Image liveImage, levelUpImage;
        private int previewLevel = -1;

        private readonly LineSelector talk = new LineSelector
        {
            Normal = GirlModel.TextType.Talk, Nude = GirlModel.TextType.TalkNude,
            ActiveColor = new Color(1f, 0.85f, 0.3f, 1f),
        };
        private readonly LineSelector greet = new LineSelector
        {
            Normal = GirlModel.TextType.Greet, Nude = GirlModel.TextType.GreetNude,
            Counter = delegate (Girl g) { return GreetingLines.For(g).Count; },
            ActiveColor = new Color(0.75f, 1f, 0.6f, 1f),
        };
        private Button greetButton;
        private Image greetImage;
        private Text greetText;
        private static readonly Color GreetOn = new Color(0.45f, 0.65f, 0.35f, 0.95f);

        private readonly LineSelector poke = new LineSelector
        {
            Normal = GirlModel.TextType.Poke, Nude = GirlModel.TextType.PokeNude,
            ActiveColor = new Color(0.55f, 0.95f, 1f, 1f),
        };

        // level-up replay state
        private Girl replayGirl;
        private int replayStage;   // 0 = none, 1 = showing part 1 (or stitched), 2 = showing part 2
        private int replayTarget;  // the level being "graduated" into
        private int replayToken;   // invalidates the chained voice coroutine
        private GirlModel.GirlText pendingPart2;

        private static readonly Color LiveOn = new Color(0.30f, 0.75f, 0.40f, 0.95f);
        private static readonly Color LevelUpOn = new Color(0.95f, 0.35f, 0.55f, 0.95f);
        private static readonly Color ArrowOn = new Color(0.25f, 0.25f, 0.30f, 0.85f);
        private static readonly Color Off = new Color(0.35f, 0.35f, 0.35f, 0.6f);

        public void Init(Girls g)
        {
            girls = g;
            all.Add(this);
            colors = Traverse.Create(g).Field("AffectionColors").GetValue<Color[]>();

            RectTransform parent = (RectTransform)g.AffectionPointer.rectTransform.parent;
            arial = Resources.GetBuiltinResource<Font>("Arial.ttf");
            font = g.AffectionText != null && g.AffectionText.font != null ? g.AffectionText.font : arial;

            GameObject rootGo = new GameObject("TouristMod", typeof(RectTransform));
            root = (RectTransform)rootGo.transform;
            root.SetParent(parent, false);
            root.SetAsLastSibling();
            Center(root);
            root.localPosition = Vector3.zero;
            root.sizeDelta = Vector2.zero;

            float x0 = Plugin.TrackStartX.Value, x1 = Plugin.TrackEndX.Value, y = Plugin.TrackY.Value;

            // Drag / scroll area covering the meter.
            GameObject bar = new GameObject("Track", typeof(RectTransform), typeof(Image));
            RectTransform barRt = (RectTransform)bar.transform;
            barRt.SetParent(root, false);
            Center(barRt);
            barRt.localPosition = new Vector3((x0 + x1) * 0.5f, y, 0f);
            barRt.sizeDelta = new Vector2(Mathf.Abs(x1 - x0) + 24f, 36f);
            bar.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f); // invisible but still receives clicks
            bar.AddComponent<LevelTrack>().Owner = this;

            // Tick marks, one per level.
            for (int i = 0; i <= ViewState.MaxLevel; i++)
            {
                GameObject t = new GameObject("Tick" + i, typeof(RectTransform), typeof(Image));
                RectTransform rt = (RectTransform)t.transform;
                rt.SetParent(root, false);
                Center(rt);
                rt.localPosition = new Vector3(LevelToX(i), y - 14f, 0f);
                rt.sizeDelta = new Vector2(3f, 7f);
                ticks[i] = t.GetComponent<Image>();
                ticks[i].raycastTarget = false;
            }

            // Bottom-left of the meter: Live on top, Level up below.
            float bx = Plugin.LeftButtonsX.Value;
            liveButton = MakeButton("Live", font, new Vector3(bx, Plugin.LiveY.Value, 0f), new Vector2(64f, 16f), 12, out liveImage);
            liveButton.onClick.AddListener(OnLiveClicked);
            levelUpButton = MakeButton("Level up", font, new Vector3(bx, Plugin.LevelUpY.Value, 0f), new Vector2(64f, 16f), 12, out levelUpImage);
            levelUpButton.onClick.AddListener(OnLevelUpClicked);

            // Right of the meter: Talk selector (level with the Talk button), poke selector below.
            BuildSelector(talk, "Talk", new Vector2(Plugin.SelectorX.Value, Plugin.TalkSelectorY.Value));
            BuildSelector(poke, "Poke", new Vector2(Plugin.SelectorX.Value, Plugin.PokeSelectorY.Value));
            // Greetings have no game button, so this selector gets its own Greet button below it.
            BuildSelector(greet, "Greet", new Vector2(Plugin.SelectorX.Value, Plugin.GreetSelectorY.Value));
            greetButton = MakeButton("Greet", font, new Vector3(Plugin.SelectorX.Value,
                Plugin.GreetSelectorY.Value + Plugin.GreetButtonOffsetY.Value, 0f), new Vector2(60f, 15f), 10, out greetImage);
            greetText = greetButton.GetComponentInChildren<Text>();
            greetText.resizeTextForBestFit = true;
            greetText.resizeTextMinSize = 6;
            greetText.resizeTextMaxSize = 10;
            greetText.horizontalOverflow = HorizontalWrapMode.Wrap;
            greetButton.onClick.AddListener(OnGreetClicked);

            ApplyVisibility();
            RefreshControls();
        }

        private void BuildSelector(LineSelector s, string name, Vector2 c)
        {
            s.Up = MakeButton("▲", arial, new Vector3(c.x, c.y + 14f, 0f), new Vector2(28f, 11f), 8, out s.UpImage);
            s.Down = MakeButton("▼", arial, new Vector3(c.x, c.y - 14f, 0f), new Vector2(28f, 11f), 8, out s.DownImage);
            s.Up.name = name + " Up";
            s.Down.name = name + " Down";
            s.Up.onClick.AddListener(delegate { s.Step(1); RefreshControls(); });
            s.Down.onClick.AddListener(delegate { s.Step(-1); RefreshControls(); });

            GameObject numGo = new GameObject(name + " Line", typeof(RectTransform), typeof(Image));
            RectTransform numRt = (RectTransform)numGo.transform;
            numRt.SetParent(root, false);
            Center(numRt);
            numRt.localPosition = new Vector3(c.x, c.y, 0f);
            numRt.sizeDelta = new Vector2(36f, 15f);
            numGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
            LineScroll scroll = numGo.AddComponent<LineScroll>();
            scroll.Owner = this;
            scroll.Selector = s;
            s.Label = MakeLabel(numRt, font, 11);
        }

        private void OnDestroy() { all.Remove(this); }

        private void Update()
        {
            if (replayStage == 0) return;
            if (Girls.CurrentGirl != replayGirl) { CancelReplay(); return; }
            // Safety net: if the replay's speech box got closed some other way, finish the replay.
            if (girls != null && girls.InteractionBox != null && !girls.InteractionBox.gameObject.activeSelf)
                FinishReplay(replayGirl);
        }

        internal static void ApplyVisibilityAll()
        {
            for (int i = 0; i < all.Count; i++) if (all[i] != null) all[i].ApplyVisibility();
        }

        private void ApplyVisibility()
        {
            if (root != null) root.gameObject.SetActive(Plugin.ShowControls.Value);
        }

        private static void Center(RectTransform rt)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        }

        private static Text MakeLabel(RectTransform parent, Font font, int size)
        {
            GameObject txt = new GameObject("Text", typeof(RectTransform), typeof(Text));
            RectTransform trt = (RectTransform)txt.transform;
            trt.SetParent(parent, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            Text t = txt.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private Button MakeButton(string label, Font f, Vector3 pos, Vector2 size, int fontSize, out Image img)
        {
            GameObject go = new GameObject("Button " + label, typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(root, false);
            Center(rt);
            rt.localPosition = pos;
            rt.sizeDelta = size;
            img = go.GetComponent<Image>();
            MakeLabel(rt, f, fontSize).text = label;
            Button b = go.GetComponent<Button>();
            b.targetGraphic = img;
            return b;
        }

        // ---- geometry ----
        internal float LevelToX(int level)
        {
            return Mathf.Lerp(Plugin.TrackStartX.Value, Plugin.TrackEndX.Value, level / (float)ViewState.MaxLevel);
        }

        internal int LevelFromScreen(Vector2 screen, Camera cam)
        {
            Vector2 local;
            RectTransform parent = (RectTransform)root.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, cam, out local)) return -1;
            float t = Mathf.InverseLerp(Plugin.TrackStartX.Value, Plugin.TrackEndX.Value, local.x);
            return Mathf.RoundToInt(t * ViewState.MaxLevel);
        }

        private static Girl Current { get { return Girls.CurrentGirl; } }

        // ---- meter drawing ----
        internal void OnGirlRefreshed()
        {
            ApplyMeter(Current);
        }

        /// Draw the game's own pointer/label at the viewed (or previewed) level.
        internal void ApplyMeter(Girl g)
        {
            RefreshControls();
            if (g == null || g != Current) return;
            int lvl;
            if (previewLevel >= 0) lvl = previewLevel;
            else if (!ViewState.TryGetOverride(g, out lvl)) return; // live: leave the game's drawing alone

            float x = LevelToX(lvl);
            Vector3 p = girls.AffectionPointer.rectTransform.localPosition;
            girls.AffectionPointer.rectTransform.localPosition = new Vector3(x, p.y, p.z);
            Vector3 tp = girls.AffectionText.rectTransform.localPosition;
            girls.AffectionText.rectTransform.localPosition = new Vector3(x, tp.y, tp.z);
            DrawLevelLabel(lvl);
        }

        private void DrawLevelLabel(int lvl)
        {
            if (colors != null && lvl >= 0 && lvl < colors.Length) girls.AffectionPointer.color = colors[lvl];
            girls.AffectionText.text = ((Girl.LoveLevel)lvl).ToFriendlyString();
        }

        private void RefreshControls()
        {
            if (root == null) return;
            Girl g = Current;
            int max = ViewState.MaxView(g);
            bool overridden = ViewState.HasOverride(g) || previewLevel >= 0;
            int viewed = previewLevel >= 0 ? previewLevel : ViewState.ViewedLevel(g);

            for (int i = 0; i < ticks.Length; i++)
            {
                if (ticks[i] == null) continue;
                Color c = (i <= max) ? new Color(1f, 1f, 1f, 0.55f) : new Color(1f, 1f, 1f, 0.12f);
                if (overridden && i == viewed) c = new Color(1f, 0.85f, 0.3f, 1f);
                ticks[i].color = c;
            }

            liveButton.interactable = g != null && ViewState.ViewedLevel(g) != ViewState.MaxView(g);
            liveImage.color = liveButton.interactable ? LiveOn : Off;
            levelUpButton.interactable = g != null && viewed >= 1 && replayStage == 0;
            levelUpImage.color = levelUpButton.interactable ? LevelUpOn : Off;

            talk.Refresh(g, ArrowOn, Off);
            poke.Refresh(g, ArrowOn, Off);
            greet.Refresh(g, ArrowOn, Off);
            if (greetButton != null)
            {
                greetButton.interactable = g != null;
                greetImage.color = g != null ? GreetOn : Off;
                string cap = null;
                if (g != null && greet.Selected > 0)
                {
                    List<GreetingLines.Entry> lines = GreetingLines.For(g);
                    if (greet.Selected <= lines.Count) cap = lines[greet.Selected - 1].Caption;
                }
                greetText.text = cap ?? "Greet";
            }
        }

        internal void StepSelector(LineSelector s, int delta)
        {
            s.Step(delta);
            RefreshControls();
        }

        // ---- selected-line previews (no hearts, no cooldown, no save) ----
        private LocalizationContext WithForcedLine(LineSelector s, Func<LocalizationContext> play)
        {
            ViewState.ForcedLine = s.Selected;
            ViewState.ForcedType = s.Normal;
            ViewState.ForcedNudeType = s.Nude;
            try { return play(); } // runs in visual scope: viewed level + GetTextPatch picks the line
            finally { ViewState.ForcedLine = 0; }
        }

        private bool CanPreview(LineSelector s, Girl g)
        {
            if (g == null || s.Selected <= 0) return false;
            RefreshControls();
            return s.Selected > 0 && s.Selected <= s.Count;
        }

        internal bool TryPlaySelectedTalk()
        {
            Girl g = Current;
            if (!CanPreview(talk, g)) return false;
            CancelReplay();
            LocalizationContext ctx = WithForcedLine(talk, delegate { return g.Talk(); });
            girls.InteractionBox.Init(g, ctx, false, 0L, false, "Close");
            g.GetSprite(g.CurrentSpriteType, girls.SetSprite);
            PlaySfx(Audio.AudioFile.Talk);
            ApplyMeter(g);
            return true;
        }

        internal bool TryPlaySelectedPoke()
        {
            Girl g = Current;
            if (!CanPreview(poke, g)) return false;
            CancelReplay();
            LocalizationContext ctx = WithForcedLine(poke, delegate { return g.Poke(); });
            girls.InteractionBox.Init(g, ctx, false, 0L, false, "Close");
            g.GetSprite(g.CurrentSpriteType, girls.SetSprite);

            // Same cosmetic feedback as a real poke.
            try
            {
                if (g.GirlName == Balance.GirlName.Lumi) { if (girls.HeadPat != null) girls.HeadPat.GetComponent<HeadPat>().OnPoke(); }
                else if (girls.Poke != null) girls.Poke.GetComponent<global::Poke>().OnPoke();
                PerlinShake shake = girls.Image != null ? girls.Image.GetComponent<PerlinShake>() : null;
                if (shake != null) shake.AddTrauma(5f);
            }
            catch (Exception e) { Plugin.Log.LogDebug("Poke effect: " + e.Message); }
            PlaySfx(Audio.AudioFile.Tickle);
            ApplyMeter(g);
            return true;
        }

        private static void PlaySfx(Audio.AudioFile file)
        {
            Audio audio = GameState.CurrentState != null ? GameState.CurrentState.GetComponent<Audio>() : null;
            if (audio != null) audio.PlayOnce(file);
        }

        // ---- input from the track ----
        internal void Preview(int level)
        {
            Girl g = Current;
            if (g == null || level < 0) return;
            previewLevel = Mathf.Clamp(level, 0, ViewState.MaxView(g));
            ApplyMeter(g);
        }

        internal void Commit(int level)
        {
            Girl g = Current;
            previewLevel = -1;
            if (g == null || level < 0) { ApplyMeter(g); return; }
            level = Mathf.Clamp(level, 0, ViewState.MaxView(g));
            if (level == ViewState.ViewedLevel(g) && replayStage == 0) { RestoreMeter(g); return; }

            CancelReplay();
            girls.InteractionBox.LevelUp = false;
            if (level == ViewState.MaxView(g)) { GoLive(g); return; }
            ViewState.SetOverride(g, level);
            ShowGreeting(g);
        }

        internal void Step(int delta)
        {
            Girl g = Current;
            if (g == null) return;
            Commit(ViewState.ViewedLevel(g) + delta);
        }

        private void RestoreMeter(Girl g)
        {
            if (ViewState.HasOverride(g)) ApplyMeter(g);
            else
            {
                SnapMeterToReal(g);
                RefreshControls();
            }
        }

        private void OnLiveClicked()
        {
            Girl g = Current;
            if (g == null) return;
            CancelReplay();
            GoLive(g);
        }

        private void GoLive(Girl g)
        {
            if (ViewState.IsFinishedStoryGirl(g))
            {
                // Her real "Lover" stage is the departure; "live" for her means her last real stage.
                ViewState.SetOverrideRaw(g, ViewState.MaxView(g));
                girls.InteractionBox.LevelUp = false;
                ShowGreeting(g);
                return;
            }
            ViewState.ClearOverride(g);
            // Let the game re-select the girl normally (real greeting, real level-up prompt if pending).
            girls.InteractionBox.LevelUp = false;
            girls.SetGirlInternal(g, false, false, false, true);
            SnapMeterToReal(g);
            RefreshControls();
        }

        private static readonly MethodInfo updatePointer = AccessTools.Method(typeof(Girls), "UpdateAffectionPointerPosition");

        /// Put the game's pointer + label back at her real level. (UpdateHeartText skips the pointer
        /// when her hearts haven't changed, so call the game's own positioning directly.)
        private void SnapMeterToReal(Girl g)
        {
            if (g == null) return;
            DrawLevelLabel(ViewState.RealLove(g));
            try { if (updatePointer != null) updatePointer.Invoke(girls, new object[] { g }); }
            catch (Exception e) { Plugin.Log.LogDebug("Pointer reset: " + e.Message); }
        }

        /// SFW dialogue switched: re-greet so the change shows at once.
        internal void RefreshForSfwChange()
        {
            Girl g = Current;
            RefreshControls();
            if (g == null || girls == null || !girls.gameObject.activeInHierarchy) return;
            CancelReplay();
            girls.InteractionBox.LevelUp = false;
            if (ViewState.HasOverride(g)) ShowGreeting(g);
            else girls.SetGirlInternal(g, false, false, false, true);
        }

        /// The Greet button: replay a greeting at the viewed level (0 = a random one, like the game).
        private void OnGreetClicked()
        {
            Girl g = Current;
            if (g == null) return;
            CancelReplay();
            girls.InteractionBox.LevelUp = false;
            GirlModel.GirlText forced = null;
            List<GreetingLines.Entry> lines = GreetingLines.For(g);
            if (greet.Selected > 0 && greet.Selected <= lines.Count) forced = lines[greet.Selected - 1].Text;
            ShowGreeting(g, forced);
        }

        /// Greet at the viewed level without letting the game show its real Level Up prompt.
        private void ShowGreeting(Girl g, GirlModel.GirlText forced = null)
        {
            LocalizationContext ctx;
            ViewState.ForcedGreet = forced; // picked up by GreetingTextPatch, so mood + voice come from the game
            try { ctx = g.Greeting(); }     // runs in visual scope
            finally { ViewState.ForcedGreet = null; }
            girls.InteractionBox.Init(g, ctx, true, 0L, false, "Close");
            g.GetSprite(g.CurrentSpriteType, girls.SetSprite);
            ApplyMeter(g);
        }

        // ---- level-up replay ----
        private static Girl.SpriteType LevelUpMood(int from)
        {
            // Same mapping Girl.GetText uses when requirements are met.
            switch (from)
            {
                case 0: return Girl.SpriteType.Scenario;
                case 1: return Girl.SpriteType.Neutral;
                case 2:
                case 3: return Girl.SpriteType.LikesYou;
                case 4:
                case 5: return Girl.SpriteType.Happy;
                case 6: return Girl.SpriteType.Tickled;
                default: return Girl.SpriteType.LikesYouLots;
            }
        }

        internal bool ReplayActive { get { return replayStage != 0; } }

        internal void CancelReplay()
        {
            if (replayStage == 0) return;
            replayStage = 0;
            pendingPart2 = null;
            replayToken++;
            // Our replay bubble used the game's Level Up button; make sure the box doesn't stay in that mode.
            if (girls != null && girls.InteractionBox != null) girls.InteractionBox.LevelUp = false;
            RefreshControls();
        }

        private void OnLevelUpClicked()
        {
            Girl g = Current;
            if (g == null) return;
            int target = ViewState.ViewedLevel(g);
            if (target < 1) return;

            // The viewed level stays where it is; only the dialogue and her mood are from the moment
            // just before graduating into `target`.
            int from = target - 1;
            GirlModel.GirlText part1 = g.Data.GetText(GirlModel.TextType.LevelText1, Mathf.Min(8, from));
            GirlModel.GirlText part2 = g.Data.GetText(GirlModel.TextType.LevelText2, Mathf.Min(8, from));
            if (part1 == null && part2 == null)
            {
                Plugin.Log.LogWarning("No level-up text for " + g.GirlName + " level " + from);
                return;
            }

            replayGirl = g;
            replayTarget = target;
            replayToken++;
            girls.InteractionBox.LevelUp = false;

            g.SetSpriteType(LevelUpMood(from));
            g.GetSprite(g.CurrentSpriteType, girls.SetSprite);

            // Like the game: part 1 with its voice and the pulsing "Level Up" button; the button
            // shows part 2 with its voice, and the button again finishes (CG + greeting).
            // The button is intercepted (InteractionBox.OnClose + Girls.OnClickAccept) while a
            // replay runs, so it can never perform a real level-up.
            replayStage = (part1 != null && part2 != null) ? 1 : 2;
            pendingPart2 = part1 != null ? part2 : null;
            ShowPart(g, part1 ?? part2, from);
            ApplyMeter(g);
        }

        private void ShowPart(Girl g, GirlModel.GirlText text, int from)
        {
            LocalizationContext ctx = g.GetDialogueTranslationAndPlay(text, g.GirlName, "GetText" + from);
            girls.InteractionBox.Init(g, ctx, false, 0L, true, "Close");
        }

        /// The Level Up button (or a close) while a replay runs: advance the replay instead.
        /// Returns true if it was handled.
        internal bool AdvanceReplay()
        {
            if (replayStage == 0) return false;
            Girl g = Current;
            if (g == null || g != replayGirl) { CancelReplay(); return true; }

            if (replayStage == 1 && pendingPart2 != null)
            {
                replayStage = 2;
                GirlModel.GirlText p2 = pendingPart2;
                pendingPart2 = null;
                ShowPart(g, p2, replayTarget - 1);
                return true;
            }

            girls.InteractionBox.LevelUp = false;
            girls.InteractionBox.gameObject.SetActive(false);
            FinishReplay(g);
            return true;
        }

        /// Called from InteractionBox.OnClose. Returns true if the close was consumed by the replay.
        internal bool HandleBoxClose(InteractionBox box)
        {
            if (replayStage == 0 || box != girls.InteractionBox) return false;
            return AdvanceReplay();
        }

        private void FinishReplay(Girl g)
        {
            replayStage = 0;
            pendingPart2 = null;
            replayToken++;
            if (girls.InteractionBox != null) girls.InteractionBox.LevelUp = false;

            Girl.SpriteType cg = Girl.SpriteType.Neutral;
            bool hasCg = true;
            if (replayTarget == 4) cg = Girl.SpriteType.Friendship;
            else if (replayTarget == 7) cg = Girl.SpriteType.Kiss;
            else if (replayTarget == 9) cg = Girl.SpriteType.Lover;
            else hasCg = false;

            ShowLevelUpBanner(g, replayTarget);
            ShowGreeting(g);
            if (hasCg && girls.KissPopup != null)
                GameState.CurrentState.StartCoroutine(girls.KissPopup.InitAsync(g, cg));
        }

        /// The banner at the top of the screen that a real level-up shows ("... is now your Frenemy",
        /// often with a personal twist). It's the text of that girl/level's love achievement. A real
        /// level-up shows it via Achievements.TriggerAchievement, which also unlocks the achievement,
        /// awards diamonds/prestige and saves, so here only the banner text is queued
        /// (NotificationType.Message is displayed identically and doesn't save anything).
        private static void ShowLevelUpBanner(Girl g, int level)
        {
            try
            {
                foreach (KeyValuePair<short, AchievementModel> kv in Universe.Achievements)
                {
                    AchievementModel a = kv.Value;
                    if (a == null || a.Requirement != AchievementModel.AchievementType.GirlLevel) continue;
                    if (a.Target - 1 != (int)g.GirlName || Mathf.RoundToInt((float)a.Value) != level) continue;
                    if (string.IsNullOrEmpty(a.Notification)) return;
                    Notifications.AddNotification(Notifications.NotificationType.Message,
                                                  "achievements_" + a.Localization + "_2", a.Notification);
                    return;
                }
            }
            catch (Exception e) { Plugin.Log.LogDebug("Level-up banner: " + e.Message); }
        }
    }

    /// Invisible hit area over the affection meter: click/drag to pick a level, scroll to step.
    public class LevelTrack : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IScrollHandler
    {
        internal ViewerUI Owner;
        private int last = -1;

        public void OnPointerDown(PointerEventData e)
        {
            last = Owner.LevelFromScreen(e.position, e.pressEventCamera);
            Owner.Preview(last);
        }

        public void OnDrag(PointerEventData e)
        {
            int lvl = Owner.LevelFromScreen(e.position, e.pressEventCamera);
            if (lvl >= 0) { last = lvl; Owner.Preview(lvl); }
        }

        public void OnPointerUp(PointerEventData e)
        {
            Owner.Commit(last);
            last = -1;
        }

        public void OnScroll(PointerEventData e)
        {
            if (e.scrollDelta.y > 0.01f) Owner.Step(1);
            else if (e.scrollDelta.y < -0.01f) Owner.Step(-1);
        }
    }

    /// Mouse wheel over a line number steps through that selector's lines.
    public class LineScroll : MonoBehaviour, IScrollHandler
    {
        internal ViewerUI Owner;
        internal LineSelector Selector;

        public void OnScroll(PointerEventData e)
        {
            if (e.scrollDelta.y > 0.01f) Owner.StepSelector(Selector, 1);
            else if (e.scrollDelta.y < -0.01f) Owner.StepSelector(Selector, -1);
        }
    }

    // ---------------------------------------------------------------------
    // Shared UI helpers
    // ---------------------------------------------------------------------
    internal static class UiKit
    {
        public static Font Arial { get { return Resources.GetBuiltinResource<Font>("Arial.ttf"); } }

        public static RectTransform Rect(string name, Transform parent, params Type[] components)
        {
            Type[] all = new Type[components.Length + 1];
            all[0] = typeof(RectTransform);
            Array.Copy(components, 0, all, 1, components.Length);
            GameObject go = new GameObject(name, all);
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        public static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offsetMin; rt.offsetMax = offsetMax;
        }

        public static Text Label(Transform parent, Font font, int size, string text, TextAnchor align)
        {
            RectTransform rt = Rect("Text", parent, typeof(Text));
            Stretch(rt, Vector2.zero, Vector2.zero);
            Text t = rt.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        /// A flat button that ignores any layout group on its parent; positioned like `anchorFrom`.
        public static Button Button(Transform parent, string label, Font font, int fontSize, Vector2 size,
                                    RectTransform anchorFrom, Vector2 offset, Color color, out Image img, out Text text)
        {
            RectTransform rt = Rect("TM " + label, parent, typeof(Image), typeof(Button), typeof(LayoutElement));
            rt.GetComponent<LayoutElement>().ignoreLayout = true;
            if (anchorFrom != null)
            {
                rt.anchorMin = anchorFrom.anchorMin;
                rt.anchorMax = anchorFrom.anchorMax;
                rt.pivot = new Vector2(0.5f, 0.5f);
                // centre of the reference rect, in its anchor space
                Vector2 centreOffset = new Vector2((0.5f - anchorFrom.pivot.x) * anchorFrom.rect.width,
                                                   (0.5f - anchorFrom.pivot.y) * anchorFrom.rect.height);
                rt.anchoredPosition = anchorFrom.anchoredPosition + centreOffset + offset;
            }
            else
            {
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = offset;
            }
            rt.sizeDelta = size;
            img = rt.GetComponent<Image>();
            img.color = color;
            text = Label(rt, font, fontSize, label, TextAnchor.MiddleCenter);
            Button b = rt.GetComponent<Button>();
            b.targetGraphic = img;
            return b;
        }
    }

    // ---------------------------------------------------------------------
    // SFW dialogue while NSFW is on
    // ---------------------------------------------------------------------
    public static class SfwText
    {
        private static Button button;
        private static Image buttonImage;
        private static Text buttonText;
        private static float nextCheck;

        private static readonly Color On = new Color(0.30f, 0.75f, 0.40f, 0.95f);
        private static readonly Color OffColor = new Color(0.35f, 0.35f, 0.35f, 0.75f);

        /// Replaces `GameState.NSFW` inside the game's dialogue-choosing methods only.
        public static bool NsfwForText()
        {
            return GameState.NSFW && !(Plugin.SfwDialogue != null && Plugin.SfwDialogue.Value);
        }

        /// Replaces `GameState.NSFW` where the phone picks fling pictures.
        public static bool NsfwForPhoneArt()
        {
            return GameState.NSFW && !(Plugin.SfwDialogue != null && Plugin.SfwDialogue.Value &&
                                       Plugin.SfwPhoneArt != null && Plugin.SfwPhoneArt.Value);
        }

        public static void Toggle()
        {
            Plugin.SfwDialogue.Value = !Plugin.SfwDialogue.Value;
            Plugin.Log.LogInfo("SFW dialogue " + (Plugin.SfwDialogue.Value ? "on" : "off"));
            UpdateButton();
            ViewerUI ui = ViewerUI.Active;
            if (ui != null && GameState.NSFW) ui.RefreshForSfwChange();
            FlingTranscript.RefreshIfOpen();
        }

        /// Called every frame from the plugin: builds the top-bar switch once the game UI exists,
        /// and keeps it hidden while NSFW mode is off (then everything is SFW anyway).
        public static void TickTopBarSwitch()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            if (button == null)
            {
                if (GameState.CurrentState == null) return;
                Transform close = GameState.CurrentState.transform.Find("Mute Buttons/Close Button");
                if (close == null) return;
                Font font = null;
                Text t = close.GetComponentInChildren<Text>();
                if (t != null) font = t.font;
                if (font == null) font = UiKit.Arial;
                button = UiKit.Button(close.parent, "SFW", font, 12, new Vector2(64f, 22f), (RectTransform)close,
                                      new Vector2(Plugin.SfwToggleOffsetX.Value, Plugin.SfwToggleOffsetY.Value),
                                      OffColor, out buttonImage, out buttonText);
                button.onClick.AddListener(Toggle);
                Plugin.Log.LogInfo("SFW dialogue switch added to the top bar.");
            }
            bool show = GameState.NSFW;
            if (button.gameObject.activeSelf != show) button.gameObject.SetActive(show);
            UpdateButton();
        }

        private static void UpdateButton()
        {
            if (button == null) return;
            bool on = Plugin.SfwDialogue.Value;
            buttonImage.color = on ? On : OffColor;
            buttonText.text = on ? "SFW: on" : "SFW";
        }
    }

    // ---------------------------------------------------------------------
    // Safe Exit: save like the game does, then end the process before Mono's shutdown.
    // With BepInEx loaded, this Unity/Mono build crashes in mono_jit_cleanup -> mono_domain_free
    // on every normal quit (tested: the stock game exits cleanly, BepInEx alone crashes), which
    // makes Steam file a crash report. The game itself saves in GameState.Quit():
    //   StoreState(force: true); PlayerPrefs.Save(); Application.Quit();
    // Exit does the same two saves (synchronous, incl. the Steam Cloud write), shuts Steam down
    // like SteamManager.OnDestroy, and then terminates instead of Application.Quit().
    // ---------------------------------------------------------------------
    internal static class SafeExit
    {
        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] private static extern bool TerminateProcess(IntPtr process, uint exitCode);

        private static bool installed;
        private static bool allowNormalQuit;

        /// Every normal quit (the game's X button via GameState.Quit, the window's close button,
        /// Alt+F4) goes through Application.Quit, which asks Application.wantsToQuit first.
        public static void Install()
        {
            if (installed) return;
            installed = true;
            Application.wantsToQuit += OnWantsToQuit;
        }

        private static bool OnWantsToQuit()
        {
            if (allowNormalQuit || Plugin.SafeQuit == null || !Plugin.SafeQuit.Value) return true;
            // Still loading (nothing to save yet): let the game quit normally.
            if (!GameState.Initialized || GameState.CurrentState == null) return true;
            ExitNow();
            return true; // only reached if saving failed: then quit the normal way
        }

        public static void Tick()
        {
#if TM_TEST
            // Test builds only: quit through the game's own quit (like its X button) once, if the marker file exists.
            string marker = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "tm_test_exit");
            if (System.IO.File.Exists(marker) && Time.realtimeSinceStartup > 60f && GameState.CurrentState != null)
            {
                System.IO.File.Delete(marker);
                Plugin.Log.LogInfo("Safe exit: TEST trigger (GameState.Quit)");
                GameState.CurrentState.Quit();
            }
#endif
        }

        private static void ExitNow()
        {
            try
            {
                Plugin.Log.LogInfo("Safe exit: saving...");
                GameState.CurrentState.StoreState(true);
                global::PlayerPrefs.Save(); // also writes the Steam Cloud save
                if (SteamManager.Initialized) Steamworks.SteamAPI.Shutdown();
                Plugin.Log.LogInfo("Safe exit: saved, closing.");
            }
            catch (Exception e)
            {
                // Never skip a failed save: fall back to the game's normal quit.
                Plugin.Log.LogError("Safe exit: save failed, using the normal quit instead: " + e);
                allowNormalQuit = true;
                return;
            }
            // BepInEx writes LogOutput.log in batches; flush it so the last lines aren't lost.
            foreach (BepInEx.Logging.ILogListener listener in new List<BepInEx.Logging.ILogListener>(BepInEx.Logging.Logger.Listeners))
            {
                try { listener.Dispose(); } catch (Exception) { }
            }
            TerminateProcess(GetCurrentProcess(), 0);
        }
    }

    /// In the dialogue-choosing methods, read "NSFW for text" instead of GameState.NSFW.
    [HarmonyPatch]
    internal static class SfwTextPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            List<MethodBase> list = new List<MethodBase>();
            Add(list, AccessTools.Method(typeof(GirlModel.GirlText), "IsMatch"), "GirlText.IsMatch");
            Add(list, AccessTools.Method(typeof(GirlModel), "GetText", new[] { typeof(GirlModel.TextType), typeof(int) }), "GirlModel.GetText");
            Type pm = typeof(PhoneModel.PhoneMessage);
            Add(list, AccessTools.Method(pm, "GetEnglishMessage"), "PhoneMessage.GetEnglishMessage");
            Add(list, AccessTools.Method(pm, "GetTranslatedMessage"), "PhoneMessage.GetTranslatedMessage");
            Add(list, AccessTools.Method(pm, "GetTranslatedAlternateMessage"), "PhoneMessage.GetTranslatedAlternateMessage");
            Add(list, AccessTools.Method(pm, "GetTranslatedResponse"), "PhoneMessage.GetTranslatedResponse");
            Add(list, AccessTools.Method(typeof(DialogueSystem.DialogueManager), "Start"), "DialogueManager.Start");
            return list;
        }

        private static void Add(List<MethodBase> list, MethodBase m, string name)
        {
            if (m != null) list.Add(m);
            else Plugin.Log.LogWarning("SFW dialogue: method not found: " + name);
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            return ReplaceNsfw(instructions, original, "NsfwForText");
        }

        /// Replace every read of GameState.NSFW in `original` with a call to SfwText.<helperName>().
        internal static IEnumerable<CodeInstruction> ReplaceNsfw(IEnumerable<CodeInstruction> instructions, MethodBase original, string helperName)
        {
            FieldInfo nsfw = AccessTools.Field(typeof(GameState), "NSFW");
            MethodInfo helper = AccessTools.Method(typeof(SfwText), helperName);
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            int count = 0;
            for (int i = 0; i < code.Count; i++)
            {
                if (code[i].opcode == OpCodes.Ldsfld && Equals(code[i].operand, nsfw))
                {
                    code[i] = new CodeInstruction(OpCodes.Call, helper) { labels = code[i].labels, blocks = code[i].blocks };
                    count++;
                }
            }
            if (count == 0) Plugin.Log.LogWarning("SFW: no NSFW check found in " + original.DeclaringType.Name + "." + original.Name);
            return code;
        }
    }

    /// Phone fling pictures (chat + gallery thumbnails) are picked in the Cellphone.AddImage
    /// coroutine: `GameState.NSFW && nsfwBundle != null` → "<name>nsfw", else the SFW picture.
    [HarmonyPatch]
    internal static class SfwPhoneArtPatch
    {
        private static MethodBase TargetMethod()
        {
            MethodInfo addImage = AccessTools.Method(typeof(Cellphone), "AddImage");
            MethodBase moveNext = addImage != null ? AccessTools.EnumeratorMoveNext(addImage) : null;
            if (moveNext == null) Plugin.Log.LogWarning("SFW: phone picture loader not found; fling pictures stay as they are.");
            return moveNext;
        }

        private static bool Prepare(MethodBase original)
        {
            // Harmony calls Prepare once with null first; skip the patch if the target is missing.
            return original != null || TargetMethod() != null;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            return SfwTextPatch.ReplaceNsfw(instructions, original, "NsfwForPhoneArt");
        }
    }

    // ---------------------------------------------------------------------
    // Phone Fling transcript (read-only)
    // ---------------------------------------------------------------------
    [HarmonyPatch(typeof(Cellphone), "Start")]
    internal static class CellphoneStartPatch
    {
        private static void Postfix(Cellphone __instance)
        {
            try { FlingTranscript.AddButton(__instance); }
            catch (Exception e) { Plugin.Log.LogError("Failed to add the transcript button: " + e); }
        }
    }

    /// While the transcript reads message text, don't let the phone play (or queue) voice lines.
    [HarmonyPatch(typeof(PhoneModel.PhoneMessage), "PlayAudio")]
    internal static class PhonePlayAudioPatch
    {
        private static bool Prefix() { return !FlingTranscript.Building; }
    }

    internal static class FlingTranscript
    {
        internal static bool Building;

        private static readonly AccessTools.FieldRef<Cellphone, PhoneModel> currentGirl =
            AccessTools.FieldRefAccess<Cellphone, PhoneModel>("CurrentGirl");

        private const string OverlayName = "TM Transcript";

        // All solid colours; each caption colour is chosen to contrast with its own bubble.
        private static Color Hex(int rgb) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f); }
        private static readonly Color Backdrop = Hex(0x241829);
        private static readonly Color HeaderPink = Hex(0xE0457B);
        private static readonly Color GirlBubble = Hex(0xFFFFFF);        // her line (your path)
        private static readonly Color GirlText = Hex(0x3A2140);
        private static readonly Color GirlCaption = Hex(0xA03C7A);
        private static readonly Color GirlOtherBubble = Hex(0xCFC3DB);   // her line on the other path
        private static readonly Color GirlOtherText = Hex(0x3A2140);
        private static readonly Color GirlOtherCaption = Hex(0x5E4A6B);
        private static readonly Color PlayerBubble = Hex(0xE0457B);      // your reply
        private static readonly Color PlayerText = Hex(0xFFFFFF);
        private static readonly Color PlayerCaption = Hex(0xFFE3EE);
        private static readonly Color PlayerOtherBubble = Hex(0x7A6585); // the reply you didn't pick
        private static readonly Color PlayerOtherText = Hex(0xFFFFFF);
        private static readonly Color PlayerOtherCaption = Hex(0xE6DAEE);
        private static readonly Color DividerText = Hex(0xCDBBD6);

        private static Font font;

        public static void AddButton(Cellphone phone)
        {
            Transform top = phone.transform.Find("Phone UI/Messenger/Top");
            if (top == null) { Plugin.Log.LogWarning("Transcript: phone top bar not found."); return; }
            Image img; Text txt;
            Button b = UiKit.Button(top, "Transcript", FontFor(phone), 11, new Vector2(64f, 22f), null, Vector2.zero,
                                    PlayerBubble, out img, out txt);
            b.onClick.AddListener(delegate { Open(phone); });
            b.gameObject.AddComponent<TranscriptButtonPlacer>().Init(top as RectTransform,
                top.Find("Arrow") as RectTransform, top.Find("Contact Icon") as RectTransform);
        }

        private static Font FontFor(Cellphone phone)
        {
            if (font != null) return font;
            try
            {
                Text t = phone.GirlMessage != null ? phone.GirlMessage.GetComponentInChildren<Text>(true) : null;
                if (t != null) font = t.font;
            }
            catch (Exception) { }
            if (font == null) font = UiKit.Arial;
            return font;
        }

        // The transcript that's currently open, if any (so the SFW switch can rebuild it).
        private static Cellphone openPhone;
        private static ScrollRect openScroll;

        public static void Close(Cellphone phone)
        {
            CallVoice.Stop();
            Transform messenger = phone.transform.Find("Phone UI/Messenger");
            Transform old = messenger != null ? messenger.Find(OverlayName) : null;
            if (old != null) UnityEngine.Object.Destroy(old.gameObject);
            openPhone = null;
            openScroll = null;
        }

        /// Rebuild an open transcript (e.g. after the SFW switch), keeping the scroll position.
        public static void RefreshIfOpen()
        {
            if (openPhone == null || openScroll == null) return;
            Open(openPhone, openScroll.verticalNormalizedPosition);
        }

        public static void Open(Cellphone phone)
        {
            Open(phone, 1f);
        }

        private static void Open(Cellphone phone, float scrollPos)
        {
            PhoneModel girl = currentGirl(phone);
            Transform messenger = phone.transform.Find("Phone UI/Messenger");
            if (girl == null || messenger == null) return;
            Close(phone);
            Font f = FontFor(phone);

            // Overlay covering the messenger (blocks clicks to the phone underneath). It gets its own
            // canvas sorted above the phone, because parts of the phone draw on their own canvases.
            RectTransform overlay = UiKit.Rect(OverlayName, messenger, typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
            UiKit.Stretch(overlay, Vector2.zero, Vector2.zero);
            overlay.SetAsLastSibling();
            Canvas parentCanvas = messenger.GetComponentInParent<Canvas>();
            Canvas canvas = overlay.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            if (parentCanvas != null)
            {
                canvas.sortingLayerID = parentCanvas.sortingLayerID;
                canvas.sortingOrder = parentCanvas.sortingOrder + 20;
            }
            else canvas.sortingOrder = 100;
            overlay.GetComponent<Image>().color = Backdrop;
            overlay.gameObject.AddComponent<TranscriptWatcher>().Init(phone, girl);

            // Header: title + close.
            RectTransform header = UiKit.Rect("Header", overlay, typeof(Image));
            header.anchorMin = new Vector2(0f, 1f); header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.offsetMin = new Vector2(0f, -30f); header.offsetMax = Vector2.zero;
            header.GetComponent<Image>().color = HeaderPink;
            Text title = UiKit.Label(header, f, 14, Translations.GetCellphoneName(girl) + " - transcript", TextAnchor.MiddleLeft);
            title.rectTransform.offsetMin = new Vector2(10f, 0f);
            title.rectTransform.offsetMax = new Vector2(-36f, 0f);
            RectTransform closeRt = UiKit.Rect("Close", header, typeof(Image), typeof(Button));
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 0.5f);
            closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-4f, 0f);
            closeRt.sizeDelta = new Vector2(26f, 22f);
            closeRt.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.25f);
            UiKit.Label(closeRt, UiKit.Arial, 14, "X", TextAnchor.MiddleCenter);
            closeRt.GetComponent<Button>().onClick.AddListener(delegate { Close(phone); });

            // Scroll view (leaves a strip on the right for the scrollbar).
            const float barWidth = 12f;
            RectTransform viewport = UiKit.Rect("Viewport", overlay, typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            UiKit.Stretch(viewport, new Vector2(0f, 0f), new Vector2(-(barWidth + 4f), -30f));
            viewport.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            RectTransform content = UiKit.Rect("Content", viewport, typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = Vector2.zero; content.offsetMax = Vector2.zero;
            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(6, 6, 6, 10);
            vlg.spacing = 5f;
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            ScrollRect sr = viewport.GetComponent<ScrollRect>();
            sr.content = content;
            sr.viewport = viewport;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 30f;

            // Vertical scrollbar: drag the handle, click the track to page, wheel still works.
            RectTransform bar = UiKit.Rect("Scrollbar", overlay, typeof(Image), typeof(Scrollbar));
            bar.anchorMin = new Vector2(1f, 0f); bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(1f, 0.5f);
            bar.offsetMin = new Vector2(-(barWidth + 3f), 4f);
            bar.offsetMax = new Vector2(-3f, -34f);
            bar.GetComponent<Image>().color = Hex(0x3A2A42); // track
            RectTransform slide = UiKit.Rect("Sliding Area", bar);
            UiKit.Stretch(slide, new Vector2(1f, 1f), new Vector2(-1f, -1f));
            RectTransform handle = UiKit.Rect("Handle", slide, typeof(Image));
            UiKit.Stretch(handle, Vector2.zero, Vector2.zero);
            Image handleImg = handle.GetComponent<Image>();
            handleImg.color = HeaderPink;
            Scrollbar sb = bar.GetComponent<Scrollbar>();
            sb.handleRect = handle;
            sb.targetGraphic = handleImg;
            sb.direction = Scrollbar.Direction.BottomToTop;
            ColorBlock cb = sb.colors;
            cb.highlightedColor = new Color(1f, 0.85f, 0.92f, 1f);
            cb.pressedColor = new Color(0.85f, 0.75f, 0.82f, 1f);
            sb.colors = cb;
            sr.verticalScrollbar = sb;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            Building = true;
            try { Fill(content, girl, f); }
            catch (Exception e) { Plugin.Log.LogError("Transcript failed: " + e); }
            finally { Building = false; }

            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            sr.verticalNormalizedPosition = Mathf.Clamp01(scrollPos);
            openPhone = phone;
            openScroll = sr;
        }

        /// Walk the fling the same way Cellphone.ReplayConversation does, but only read it.
        private static void Fill(Transform content, PhoneModel girl, Font f)
        {
            string status = girl.PathPref != null ? girl.PathPref.GetString(string.Empty) : string.Empty;
            string[] split = string.IsNullOrEmpty(status) ? new string[0] : status.Split('`');
            PhoneModel.PhoneMessage m = girl.FirstMessage;
            int lastChoice = 0;
            int rows = 0;

            // Voiced phone-call lines are grouped into series: consecutive voiced lines up to the next
            // reply prompt. Each series gets a "Play call" button (one per reply path when her lines differ).
            RectTransform seriesRow = null;
            List<CallVoice.Clip> pathA = null, pathB = null;
            bool seriesForks = false;
            Action closeSeries = delegate
            {
                if (seriesRow == null) return;
                if (pathA.Count >= 2)
                {
                    if (seriesForks)
                    {
                        CallButton(seriesRow, f, girl, pathA, "Play call (reply 1 path)");
                        CallButton(seriesRow, f, girl, pathB, "Play call (reply 2 path)");
                    }
                    else CallButton(seriesRow, f, girl, pathA, "Play call");
                }
                else UnityEngine.Object.Destroy(seriesRow.gameObject); // a single line has its own button
                seriesRow = null;
            };

            for (int i = 0; i < split.Length && m != null; i++)
            {
                int r;
                if (!int.TryParse(split[i], out r)) break;
                if (r == -4 || r == -3) continue; // finished marker / incoming call marker
                if (r > 0) break;                 // waiting timer: the player hasn't got further

                bool voiced = !(m is PhoneModel.PhoneResponse) && !(m is PhoneModel.PhoneImage) && m.IsPhoneCall(girl);
                if (!voiced || m.NewConversation) closeSeries();

                if (m is PhoneModel.PhoneResponse)
                {
                    PhoneModel.PhoneResponse resp = (PhoneModel.PhoneResponse)m;
                    if (r != -1 && r != -2) break; // reached but not answered yet
                    string a = resp.Response1.GetTranslatedMessage(girl);
                    if (resp.Response2.HasMessage)
                    {
                        string b = resp.Response2.GetTranslatedMessage(girl);
                        Pair(content, f, true, a, b, r == -1 ? 1 : 2, "Reply 1", "Reply 2");
                    }
                    else
                    {
                        Single(content, f, true, a, "Action");
                    }
                    lastChoice = r;
                }
                else
                {
                    if (m.NewConversation) Divider(content, f, "New conversation");
                    PhoneModel.PhoneImage img = m as PhoneModel.PhoneImage;
                    if (img != null)
                    {
                        Single(content, f, img.FromPlayer, "[photo]", null);
                    }
                    else
                    {
                        if (voiced && seriesRow == null)
                        {
                            seriesRow = Row(content, 0, 0);
                            pathA = new List<CallVoice.Clip>();
                            pathB = new List<CallVoice.Clip>();
                            seriesForks = false;
                        }
                        CallVoice.Clip normal = new CallVoice.Clip { Msg = m, Alt = false };
                        CallVoice.Clip alt = new CallVoice.Clip { Msg = m, Alt = m.HasAlternateMessage };
                        if (m.HasAlternateMessage)
                        {
                            RectTransform[] pair = Pair(content, f, false, m.GetTranslatedMessage(girl), m.GetTranslatedAlternateMessage(girl),
                                                        lastChoice == -2 ? 2 : 1, "After reply 1", "After reply 2");
                            if (voiced) { PlayButton(pair[0], girl, normal); PlayButton(pair[1], girl, alt); }
                        }
                        else
                        {
                            RectTransform b = Single(content, f, false, m.GetTranslatedMessage(girl), null);
                            if (voiced) PlayButton(b, girl, normal);
                        }
                        if (voiced)
                        {
                            pathA.Add(normal);
                            pathB.Add(alt);
                            if (m.HasAlternateMessage) seriesForks = true;
                        }
                    }
                }
                rows++;
                m = m.NextMessage;
            }
            closeSeries();

            if (rows == 0) Divider(content, f, "Nothing here yet");
            else Divider(content, f, m == null ? "End of fling" : "You're up to here");
        }

        // ---- row builders ----
        private static RectTransform Row(Transform content, int padLeft, int padRight)
        {
            RectTransform row = UiKit.Rect("Row", content, typeof(HorizontalLayoutGroup));
            HorizontalLayoutGroup h = row.GetComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(padLeft, padRight, 0, 0);
            h.spacing = 5f;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = false;
            h.childAlignment = TextAnchor.UpperLeft;
            return row;
        }

        private static RectTransform Bubble(Transform row, Font f, string text, Color bg, Color fg, string caption, Color captionColor)
        {
            RectTransform b = UiKit.Rect("Bubble", row, typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            b.GetComponent<Image>().color = bg;
            // Equal shares of the row regardless of text length (the LayoutElement overrides the
            // text's own preferred width).
            LayoutElement le = b.GetComponent<LayoutElement>();
            le.minWidth = 0f;
            le.preferredWidth = 1f;
            le.flexibleWidth = 1f;
            VerticalLayoutGroup v = b.GetComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(7, 7, 4, 5);
            v.spacing = 1f;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            int size = Plugin.TranscriptFontSize.Value;
            if (!string.IsNullOrEmpty(caption))
            {
                Text c = Wrapped(b, f, Mathf.Max(8, size - 3), caption, captionColor);
                c.fontStyle = FontStyle.Bold;
            }
            Wrapped(b, f, size, string.IsNullOrEmpty(text) ? "..." : text, fg);
            return b;
        }

        private static Text Wrapped(Transform parent, Font f, int size, string text, Color color)
        {
            RectTransform rt = UiKit.Rect("Text", parent, typeof(Text));
            Text t = rt.GetComponent<Text>();
            t.font = f;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = false;
            t.text = text.Replace("\\n", "\n");
            return t;
        }

        private static RectTransform Single(Transform content, Font f, bool fromPlayer, string text, string caption)
        {
            RectTransform row = fromPlayer ? Row(content, 40, 0) : Row(content, 0, 40);
            if (fromPlayer) return Bubble(row, f, text, PlayerBubble, PlayerText, caption, PlayerCaption);
            return Bubble(row, f, text, GirlBubble, GirlText, caption, GirlCaption);
        }

        /// Two options side by side; `chosen` (1 or 2) is the one the player's path used.
        private static RectTransform[] Pair(Transform content, Font f, bool fromPlayer, string a, string b, int chosen, string capA, string capB)
        {
            RectTransform row = Row(content, 0, 0);
            return new[]
            {
                PairBubble(row, f, fromPlayer, a, capA, chosen == 1),
                PairBubble(row, f, fromPlayer, b, capB, chosen == 2),
            };
        }

        private static RectTransform PairBubble(Transform row, Font f, bool fromPlayer, string text, string caption, bool onPath)
        {
            string cap = caption + (onPath ? " (your path)" : "");
            if (fromPlayer)
            {
                if (onPath) return Bubble(row, f, text, PlayerBubble, PlayerText, cap, PlayerCaption);
                return Bubble(row, f, text, PlayerOtherBubble, PlayerOtherText, cap, PlayerOtherCaption);
            }
            if (onPath) return Bubble(row, f, text, GirlBubble, GirlText, cap, GirlCaption);
            return Bubble(row, f, text, GirlOtherBubble, GirlOtherText, cap, GirlOtherCaption);
        }

        /// Small play button in a voiced bubble's top-right corner.
        private static void PlayButton(RectTransform bubble, PhoneModel girl, CallVoice.Clip clip)
        {
            VerticalLayoutGroup v = bubble.GetComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(v.padding.left, 26, v.padding.top, v.padding.bottom);
            RectTransform rt = UiKit.Rect("Play", bubble, typeof(Image), typeof(Button), typeof(LayoutElement));
            rt.GetComponent<LayoutElement>().ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-3f, -3f);
            rt.sizeDelta = new Vector2(20f, 17f);
            Image img = rt.GetComponent<Image>();
            img.color = HeaderPink;
            UiKit.Label(rt, UiKit.Arial, 10, "\u25B6", TextAnchor.MiddleCenter);
            Button b = rt.GetComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(delegate { CallVoice.PlayOne(girl, clip); });
        }

        /// "Play call" button for a series of voiced lines (stops when clicked again).
        private static void CallButton(RectTransform row, Font f, PhoneModel girl, List<CallVoice.Clip> clips, string caption)
        {
            RectTransform rt = UiKit.Rect("Play call", row, typeof(Image), typeof(Button), typeof(LayoutElement));
            LayoutElement le = rt.GetComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = 20f;
            le.flexibleWidth = 1f;
            Image img = rt.GetComponent<Image>();
            img.color = HeaderPink;
            string idle = "\u25B6 " + caption;
            Text t = UiKit.Label(rt, UiKit.Arial, Mathf.Max(9, Plugin.TranscriptFontSize.Value - 2), idle, TextAnchor.MiddleCenter);
            Button b = rt.GetComponent<Button>();
            b.targetGraphic = img;
            Transform overlay = row;
            while (overlay != null && overlay.GetComponent<TranscriptWatcher>() == null) overlay = overlay.parent;
            MonoBehaviour host = overlay != null ? overlay.GetComponent<TranscriptWatcher>() : null;
            List<CallVoice.Clip> copy = new List<CallVoice.Clip>(clips);
            b.onClick.AddListener(delegate { CallVoice.PlaySeries(host, girl, copy, t, idle); });
        }

        private static void Divider(Transform content, Font f, string text)
        {
            RectTransform row = Row(content, 0, 0);
            Text t = Wrapped(row, f, Mathf.Max(9, Plugin.TranscriptFontSize.Value - 2), "- " + text + " -", DividerText);
            t.alignment = TextAnchor.MiddleCenter;
        }
    }

    /// Replays phone-call voice lines from the transcript.
    /// The game plays a call line as a side effect of fetching its text (PhoneMessage.PlayAudio), which
    /// also sets the wait before the next message. To leave fling timing untouched, the clip id is worked
    /// out here with the same rule (message id + D/E or K/L column, I/J fallbacks) and handed straight
    /// to the voice player. Only one thing plays at a time; anything new, or closing the transcript, stops it.
    internal static class CallVoice
    {
        internal struct Clip
        {
            public PhoneModel.PhoneMessage Msg;
            public bool Alt; // the "after reply 2" version
        }

        private static readonly AccessTools.FieldRef<PhoneModel.PhoneMessage, string> messageNsfw =
            AccessTools.FieldRefAccess<PhoneModel.PhoneMessage, string>("_messageNSFW");
        private static readonly AccessTools.FieldRef<PhoneModel.PhoneMessage, string> alternate =
            AccessTools.FieldRefAccess<PhoneModel.PhoneMessage, string>("_alternateMessage");
        private static readonly AccessTools.FieldRef<PhoneModel.PhoneMessage, string> alternateNsfw =
            AccessTools.FieldRefAccess<PhoneModel.PhoneMessage, string>("_alternateMessageNsfw");
        private static readonly AccessTools.FieldRef<Voiceover, Balance.GirlName> lastGirl =
            AccessTools.FieldRefAccess<Voiceover, Balance.GirlName>("_lastPlayedGirl");
        private static readonly AccessTools.FieldRef<Voiceover, string> lastId =
            AccessTools.FieldRefAccess<Voiceover, string>("_lastPlayedId");
        private static readonly AccessTools.FieldRef<Voiceover, List<GameObject>> blockers =
            AccessTools.FieldRefAccess<Voiceover, List<GameObject>>("PlaybackBlockers");

        private static MonoBehaviour host;
        private static Coroutine series;
        private static Text seriesLabel;
        private static string seriesIdle;
        private static AudioClip ours; // the clip we last started

        public static void Stop()
        {
            if (series != null && host != null) host.StopCoroutine(series);
            series = null;
            if (seriesLabel != null) seriesLabel.text = seriesIdle;
            seriesLabel = null;
            Voiceover vo = GameState.Voiceover;
            if (ours != null && vo != null && vo.VoiceoverSource != null && vo.VoiceoverSource.clip == ours && vo.VoiceoverSource.isPlaying)
                vo.Stop();
            ours = null;
        }

        public static void PlayOne(PhoneModel girl, Clip c)
        {
            Stop();
            Play(girl, c);
        }

        /// Starts a series, or stops it if that same series is already playing.
        public static void PlaySeries(MonoBehaviour owner, PhoneModel girl, List<Clip> clips, Text label, string idle)
        {
            bool same = series != null && seriesLabel == label;
            Stop();
            if (same || owner == null) return;
            host = owner;
            seriesLabel = label;
            seriesIdle = idle;
            label.text = "\u25A0 Stop";
            series = owner.StartCoroutine(Run(girl, clips));
        }

        private static IEnumerator Run(PhoneModel girl, List<Clip> clips)
        {
            Voiceover vo = GameState.Voiceover;
            foreach (Clip c in clips)
            {
                if (vo == null || vo.VoiceoverSource == null) break;
                if (!Play(girl, c)) continue;
                AudioSource src = vo.VoiceoverSource;
                AudioClip clip = src.clip;
                float waited = 0f;
                while (!src.isPlaying && waited < 1f) { waited += Time.unscaledDeltaTime; yield return null; }
                while (src.isPlaying && src.clip == clip) yield return null;
                if (src.clip != clip) break; // something else took over the voice
                yield return new WaitForSecondsRealtime(0.35f);
            }
            series = null;
            if (seriesLabel != null) seriesLabel.text = seriesIdle;
            seriesLabel = null;
        }

        private static bool Play(PhoneModel girl, Clip c)
        {
            Voiceover vo = GameState.Voiceover;
            if (vo == null || vo.VoiceoverSource == null || c.Msg == null) return false;
            List<GameObject> b = blockers(vo);
            if (b != null && b.Count > 0) return false; // the voice player would only queue it for later

            Balance.GirlName voice = girl.Id == 43 ? Balance.GirlName.MalloryPF
                                   : girl.Id == 16 ? Balance.GirlName.ReneePF : Balance.GirlName.NovaPF;
            string prefix = voice.ToLowerFriendlyString() + "_" + c.Msg.Id + "_";
            bool nsfw = SfwText.NsfwForText();
            string column;
            if (c.Alt)
                column = nsfw && !string.IsNullOrEmpty(alternateNsfw(c.Msg)) ? "L"
                       : !string.IsNullOrEmpty(alternate(c.Msg)) ? "K"
                       : nsfw && !string.IsNullOrEmpty(messageNsfw(c.Msg)) ? "E" : "D";
            else
                column = nsfw && !string.IsNullOrEmpty(messageNsfw(c.Msg)) ? "E" : "D";

            bool ok = TryPlay(vo, voice, prefix + column);
            if (!ok && column == "D") ok = TryPlay(vo, voice, prefix + "I");
            if (!ok && column == "E") ok = TryPlay(vo, voice, prefix + "J");
            if (ok) ours = vo.VoiceoverSource.clip;
            else Plugin.Log.LogDebug("Call voice not found: " + prefix + column);
            return ok;
        }

        private static bool TryPlay(Voiceover vo, Balance.GirlName voice, string id)
        {
            // The voice player won't repeat the line it played last; a replay should always play.
            lastGirl(vo) = Balance.GirlName.Unknown;
            lastId(vo) = string.Empty;
            return vo.Play(voice, Voiceover.BundleType.Special, id, 0f);
        }
    }

    /// Keeps the Transcript button centred between the phone's back arrow and contact picture.
    public class TranscriptButtonPlacer : MonoBehaviour
    {
        private RectTransform top, arrow, icon, self;

        internal void Init(RectTransform t, RectTransform a, RectTransform i)
        {
            top = t; arrow = a; icon = i; self = (RectTransform)transform;
            if (arrow == null || icon == null) Plugin.Log.LogWarning("Transcript: back arrow or contact picture not found; button uses its nudge position only.");
            Place();
        }

        private void LateUpdate() { Place(); }

        private Vector3 CentreIn(RectTransform r)
        {
            return top.InverseTransformPoint(r.TransformPoint(r.rect.center));
        }

        private void Place()
        {
            if (top == null || self == null) return;
            Vector3 mid = Vector3.zero;
            if (arrow != null && icon != null) mid = (CentreIn(arrow) + CentreIn(icon)) * 0.5f;
            Vector3 p = mid + new Vector3(Plugin.TranscriptButtonNudgeX.Value, Plugin.TranscriptButtonNudgeY.Value, 0f);
            if ((self.localPosition - p).sqrMagnitude > 0.01f) self.localPosition = p;
        }
    }

    /// Closes the transcript if the phone switches girl or the messenger is hidden.
    public class TranscriptWatcher : MonoBehaviour
    {
        private Cellphone phone;
        private PhoneModel girl;
        private static readonly AccessTools.FieldRef<Cellphone, PhoneModel> currentGirl =
            AccessTools.FieldRefAccess<Cellphone, PhoneModel>("CurrentGirl");

        internal void Init(Cellphone p, PhoneModel g) { phone = p; girl = g; }

        private void OnDestroy() { CallVoice.Stop(); }

        private void Update()
        {
            if (phone == null || currentGirl(phone) != girl) Destroy(gameObject);
        }
    }
}
