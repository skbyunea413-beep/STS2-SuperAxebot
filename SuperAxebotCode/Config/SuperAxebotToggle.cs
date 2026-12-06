using System.Reflection;
using BaseLib.Config;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Connection;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Debug;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using SuperAxebot.SuperAxebotCode.Character;

namespace SuperAxebot.SuperAxebotCode.Config;

/// <summary>
/// Runtime toggle for Super Axebot modeled after STS2's dynamic hash recalculation pattern:
/// flips <c>manifest.affectsGameplay</c>, clears cached <see cref="ModelDb"/> pools, refreshes BaseLib's
/// gameplay flag, resets and re-initializes <see cref="ModelIdSerializationCache"/>, updates the debug hash
/// label, and rebuilds the character select buttons — allowing players to join vanilla multiplayer lobbies
/// without restarting the game.
/// </summary>
public static class SuperAxebotToggle
{
    private static readonly FieldInfo?[] ModelDbCacheFields =
    [
        AccessTools.Field(typeof(ModelDb), "_allCards"),
        AccessTools.Field(typeof(ModelDb), "_allCardPools"),
        AccessTools.Field(typeof(ModelDb), "_allCharacterCardPools"),
        AccessTools.Field(typeof(ModelDb), "_allCharacterPotionPools"),
        AccessTools.Field(typeof(ModelDb), "_allCharacterRelicPools"),
        AccessTools.Field(typeof(ModelDb), "_allPotionPools"),
        AccessTools.Field(typeof(ModelDb), "_allPotions"),
        AccessTools.Field(typeof(ModelDb), "_allRelics")
    ];

    private static readonly FieldInfo? CacheInitializedField =
        AccessTools.Field(typeof(ModelIdSerializationCache), "_initialized");

    private static readonly MethodInfo? LabelUpdateTextMethod =
        AccessTools.Method(typeof(NDebugInfoLabelManager), "UpdateText", [typeof(string)]);

    private static readonly FieldInfo? SelectButtonContainerField =
        AccessTools.Field(typeof(NCharacterSelectScreen), "_charButtonContainer");

    private static readonly FieldInfo? SelectSelectedButtonField =
        AccessTools.Field(typeof(NCharacterSelectScreen), "_selectedButton");

    private static readonly MethodInfo? SelectInitButtonsMethod =
        AccessTools.Method(typeof(NCharacterSelectScreen), "InitCharacterButtons");

    private static readonly MethodInfo? BaseLibSetGameplayFlag =
        AccessTools.PropertySetter(AccessTools.TypeByName("BaseLib.Patches.PostModInitPatch"), "CanModifyGameplay");

    private static readonly List<WeakReference<NDebugInfoLabelManager>> Labels = [];
    private static readonly List<WeakReference<NCharacterSelectScreen>> SelectScreens = [];

    private static bool _pending;
    private static bool _warnedThisSession;

    public static bool Active => SuperAxebotConfig.Enabled;

    public static void Register()
    {
        SuperAxebotConfig config = new();
        ModConfigRegistry.Register(MainFile.ModId, config);
        // Apply immediately so a persisted Enabled=false takes effect before ModelIdSerializationCache.Init().
        Apply(warnIfSavedRun: false);
    }

    public static void Apply(bool warnIfSavedRun = true)
    {
        if (RunManager.Instance != null && RunManager.Instance.IsInProgress)
        {
            _pending = true;
            MainFile.Logger.Info("SuperAxebot toggle: run in progress, will apply at main menu.");
            return;
        }

        _pending = false;

        Mod? mod = ModManager.Mods.FirstOrDefault(m => m.manifest?.id == MainFile.ModId);
        if (mod?.manifest != null)
        {
            mod.manifest.affectsGameplay = Active;
        }

        foreach (FieldInfo? field in ModelDbCacheFields)
        {
            field?.SetValue(null, null);
        }

        bool cacheInitialized = CacheInitializedField?.GetValue(null) is true;
        if (cacheInitialized)
        {
            RefreshBaseLibGameplayFlag();
            uint beforeHash = ModelIdSerializationCache.Hash;
            ModelIdSerializationCache.ResetForTest();
            ModelIdSerializationCache.Init();
            MainFile.Logger.Info(
                $"SuperAxebot toggle: {(Active ? "ON" : "OFF")}, model ID hash {beforeHash} -> {ModelIdSerializationCache.Hash}");
            RefreshHashLabels();
            RebuildCharacterSelectButtons();
            if (!Active && warnIfSavedRun)
            {
                WarnIfAxebotRunSaved();
            }
        }
        else
        {
            MainFile.Logger.Info($"SuperAxebot toggle: {(Active ? "ON" : "OFF")} (before cache init)");
        }
    }

    public static void OnMainMenu()
    {
        if (_pending)
        {
            Apply();
        }
        else if (!Active)
        {
            WarnIfAxebotRunSaved();
        }
    }

    public static void TrackLabel(NDebugInfoLabelManager label)
    {
        Labels.RemoveAll(w => !w.TryGetTarget(out _));
        Labels.Add(new WeakReference<NDebugInfoLabelManager>(label));
    }

    public static void TrackSelectScreen(NCharacterSelectScreen screen)
    {
        SelectScreens.RemoveAll(w => !w.TryGetTarget(out _));
        SelectScreens.Add(new WeakReference<NCharacterSelectScreen>(screen));
    }

    private static void RefreshBaseLibGameplayFlag()
    {
        if (BaseLibSetGameplayFlag == null)
        {
            return;
        }

        try
        {
            bool anyGameplayBaseLibMod = ModManager.GetLoadedMods().Any(mod =>
                mod.manifest is { affectsGameplay: true } manifest
                && (manifest.dependencies?.Any(dep => dep.id == "BaseLib") ?? false));
            BaseLibSetGameplayFlag.Invoke(null, [anyGameplayBaseLibMod]);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"SuperAxebot toggle: could not refresh BaseLib gameplay flag: {ex.Message}");
        }
    }

    private static void RefreshHashLabels()
    {
        if (LabelUpdateTextMethod == null)
        {
            return;
        }

        foreach (WeakReference<NDebugInfoLabelManager> weak in Labels)
        {
            if (weak.TryGetTarget(out NDebugInfoLabelManager? target)
                && GodotObject.IsInstanceValid(target)
                && target.IsInsideTree())
            {
                try
                {
                    LabelUpdateTextMethod.Invoke(target, [null]);
                }
                catch (Exception ex)
                {
                    MainFile.Logger.Warn($"SuperAxebot toggle: could not refresh hash label: {ex.Message}");
                }
            }
        }
    }

    private static void RebuildCharacterSelectButtons()
    {
        if (SelectButtonContainerField == null || SelectInitButtonsMethod == null)
        {
            return;
        }

        foreach (WeakReference<NCharacterSelectScreen> weak in SelectScreens)
        {
            if (!weak.TryGetTarget(out NCharacterSelectScreen? target)
                || !GodotObject.IsInstanceValid(target)
                || SelectButtonContainerField.GetValue(target) is not Control container)
            {
                continue;
            }

            try
            {
                foreach (NCharacterSelectButton button in container.GetChildren().OfType<NCharacterSelectButton>().ToList())
                {
                    container.RemoveChild(button);
                    button.QueueFree();
                }

                SelectSelectedButtonField?.SetValue(target, null);
                SelectInitButtonsMethod.Invoke(target, null);
                MainFile.Logger.Info("SuperAxebot toggle: character select buttons rebuilt.");
            }
            catch (Exception ex)
            {
                MainFile.Logger.Warn($"SuperAxebot toggle: could not rebuild character select buttons: {ex.Message}");
            }
        }
    }

    private static void WarnIfAxebotRunSaved()
    {
        if (_warnedThisSession)
        {
            return;
        }

        try
        {
            if (!SaveManager.Instance.HasRunSave)
            {
                return;
            }

            ReadSaveResult<SerializableRun> save = SaveManager.Instance.LoadRunSave();
            ModelId axebotId = ModelDb.GetId<AxebotCharacter>();
            if (!save.Success || save.SaveData == null
                || !save.SaveData.Players.Any(p => p.CharacterId == axebotId))
            {
                return;
            }

            _warnedThisSession = true;
            NErrorPopup? popup = NErrorPopup.Create(
                new LocString("settings_ui", "SUPERAXEBOT-RUN_SAVED_WHILE_OFF.title").GetFormattedText(),
                new LocString("settings_ui", "SUPERAXEBOT-RUN_SAVED_WHILE_OFF.body").GetFormattedText(),
                showReportBugButton: false);
            if (popup != null)
            {
                NModalContainer.Instance?.Add(popup);
            }
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"SuperAxebot toggle: could not check run save: {ex.Message}");
        }
    }
}

[HarmonyPatch(typeof(ModelDb), nameof(ModelDb.AllCharacters), MethodType.Getter)]
public static class HideAxebotWhenDisabledPatch
{
    [HarmonyPriority(Priority.Last)]
    public static IEnumerable<CharacterModel> Postfix(IEnumerable<CharacterModel> __result) =>
        SuperAxebotToggle.Active ? __result : __result.Where(c => c is not AxebotCharacter).ToList();
}

[HarmonyPatch(typeof(NMainMenu), nameof(NMainMenu._Ready))]
public static class ApplyAxebotToggleAtMainMenuPatch
{
    public static void Postfix() => SuperAxebotToggle.OnMainMenu();
}

[HarmonyPatch(typeof(NDebugInfoLabelManager), nameof(NDebugInfoLabelManager._Ready))]
public static class TrackAxebotHashLabelPatch
{
    public static void Postfix(NDebugInfoLabelManager __instance) => SuperAxebotToggle.TrackLabel(__instance);
}

[HarmonyPatch(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen._Ready))]
public static class TrackAxebotCharacterSelectScreenPatch
{
    public static void Postfix(NCharacterSelectScreen __instance) => SuperAxebotToggle.TrackSelectScreen(__instance);
}

[HarmonyPatch(typeof(NJoinFriendScreen), nameof(NJoinFriendScreen.JoinGameAsync))]
internal static class AxebotMultiplayerJoinPromptPatch
{
    private static readonly FieldInfo? IsJoiningField =
        AccessTools.Field(typeof(NJoinFriendScreen), "_isJoining");

    private static readonly FieldInfo? SubmenuStackField =
        AccessTools.Field(typeof(NSubmenu), "_stack");

    private static bool _awaitingChoice;
    private static bool _continuingJoin;

    public static bool Prefix(NJoinFriendScreen __instance, IClientConnectionInitializer connInitializer, ref Task __result)
    {
        if (_continuingJoin)
        {
            return true;
        }

        if (_awaitingChoice)
        {
            __result = Task.CompletedTask;
            return false;
        }

        bool isJoining = IsJoiningField?.GetValue(__instance) is true;
        if (SuperAxebotToggle.Active && SuperAxebotConfig.ShowJoinPrompt
            && !RunManager.Instance.IsInProgress && !isJoining
            && NModalContainer.Instance is { } modals)
        {
            __result = PromptThenJoin(__instance, connInitializer, modals);
            return false;
        }

        return true;
    }

    private static async Task PromptThenJoin(NJoinFriendScreen screen, IClientConnectionInitializer initializer,
        NModalContainer modals)
    {
        _awaitingChoice = true;
        Task joinTask;
        try
        {
            while (modals.OpenModal is Node openNode)
            {
                await modals.ToSignal(openNode, Node.SignalName.TreeExited);
            }

            if (!IsJoinScreenOpen(screen))
            {
                return;
            }

            if (SuperAxebotToggle.Active && SuperAxebotConfig.ShowJoinPrompt)
            {
                NGenericPopup? popup = NGenericPopup.Create();
                if (popup != null)
                {
                    bool? turnOff = await ShowPrompt(popup, modals);
                    if (!turnOff.HasValue || !IsJoinScreenOpen(screen))
                    {
                        return;
                    }

                    if (turnOff.Value)
                    {
                        SuperAxebotConfig.DisableForJoin();
                    }
                }
            }

            _continuingJoin = true;
            joinTask = screen.JoinGameAsync(initializer);
        }
        finally
        {
            _continuingJoin = false;
            _awaitingChoice = false;
        }

        await joinTask;
    }

    private static readonly MethodInfo? PushHotkey4 = AccessTools.Method(
        typeof(NHotkeyManager), "PushHotkeyReleasedBinding",
        [typeof(StringName), typeof(Node), typeof(Action), typeof(long)]);

    private static readonly MethodInfo? PushHotkey2 = AccessTools.Method(
        typeof(NHotkeyManager), "PushHotkeyReleasedBinding",
        [typeof(string), typeof(Action)]);

    private static readonly MethodInfo? RemoveHotkey3 = AccessTools.Method(
        typeof(NHotkeyManager), "RemoveHotkeyReleasedBinding",
        [typeof(StringName), typeof(Node), typeof(Action)]);

    private static readonly MethodInfo? RemoveHotkey2 = AccessTools.Method(
        typeof(NHotkeyManager), "RemoveHotkeyReleasedBinding",
        [typeof(string), typeof(Action)]);

    private static async Task<bool?> ShowPrompt(NGenericPopup popup, NModalContainer modals)
    {
        TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        popup.TreeExited += () => closed.TrySetResult();
        modals.Add(popup);

        Task<bool> choice = popup.WaitForConfirmation(
            new LocString("settings_ui", "SUPERAXEBOT-JOIN_PROMPT.body"),
            new LocString("gameplay_ui", "QUIT_AND_JOIN_CONFIRMATION.header"),
            new LocString("settings_ui", "SUPERAXEBOT-JOIN_PROMPT.keep_on"),
            new LocString("settings_ui", "SUPERAXEBOT-JOIN_PROMPT.turn_off"));

        Action cancel = Cancel;
        NHotkeyManager? hotkeys = NHotkeyManager.Instance;
        BindCancel(hotkeys, MegaInput.cancel, popup, cancel);
        BindCancel(hotkeys, MegaInput.pauseAndBack, popup, cancel);
        try
        {
            await closed.Task;
            return choice.IsCompletedSuccessfully ? choice.Result : null;
        }
        finally
        {
            UnbindCancel(hotkeys, MegaInput.cancel, popup, cancel);
            UnbindCancel(hotkeys, MegaInput.pauseAndBack, popup, cancel);
        }

        void Cancel()
        {
            if (modals.OpenModal == (IScreenContext)popup)
            {
                modals.Clear();
            }
        }
    }

    private static void BindCancel(NHotkeyManager? hotkeys, string hotkey, Node owner, Action callback)
    {
        if (hotkeys == null)
        {
            return;
        }

        if (PushHotkey4 != null)
        {
            PushHotkey4.Invoke(hotkeys, [(StringName)hotkey, owner, callback, long.MaxValue]);
        }
        else
        {
            PushHotkey2?.Invoke(hotkeys, [hotkey, callback]);
        }
    }

    private static void UnbindCancel(NHotkeyManager? hotkeys, string hotkey, Node owner, Action callback)
    {
        if (hotkeys == null)
        {
            return;
        }

        if (RemoveHotkey3 != null)
        {
            RemoveHotkey3.Invoke(hotkeys, [(StringName)hotkey, owner, callback]);
        }
        else
        {
            RemoveHotkey2?.Invoke(hotkeys, [hotkey, callback]);
        }
    }

    private static bool IsJoinScreenOpen(NJoinFriendScreen screen)
    {
        if (!GodotObject.IsInstanceValid(screen) || !screen.IsInsideTree())
        {
            return false;
        }

        if (SubmenuStackField?.GetValue(screen) is NSubmenuStack stack)
        {
            return stack.Peek() == screen;
        }

        return true;
    }
}
