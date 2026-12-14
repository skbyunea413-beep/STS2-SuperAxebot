using System.Text.RegularExpressions;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.Relics;
using SuperAxebot.SuperAxebotCode.RestSite;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Workshop;

/// <summary>Opens the workshop screen for a player and, when it closes, docks whatever the player chose.</summary>
public static class WorkshopFlow
{
    private const string Table = "rest_site_ui";
    private const string Prefix = "SUPERAXEBOT_WORKSHOP.";

    /// <returns>True when the player changed which arms are docked. Repainting or another head alone does not
    /// count.</returns>
    public static async Task<bool> Open(Player player, SuperheatedFurnace furnace, AxebotPart? newPart)
    {
        // OwnedParts follows the canonical catalog order, independent of acquisition order and UI sorting.
        IReadOnlyList<AxebotPart> parts = furnace.OwnedParts;
        List<int> choices = await ChooseArms(player, parts, newPart);
        bool changed = ApplyArms(player, parts, choices);
        if (changed || AxebotParty.IsLocal(player)) RestSiteSeat.Refresh(player);
        return changed;
    }

    private static async Task<List<int>> ChooseArms(Player player, IReadOnlyList<AxebotPart> parts, AxebotPart? newPart)
    {
        if (player.RunState.Players.Count == 1) return await SelectLocal(player, parts, newPart);

        var sync = RunManager.Instance.PlayerChoiceSynchronizer;
        uint choiceId = sync.ReserveChoiceId(player);
        if (!AxebotParty.IsLocal(player))
        {
            return (await sync.WaitForRemoteChoice(player, choiceId)).AsIndexes();
        }

        List<int> choices = [];
        try
        {
            choices = await SelectLocal(player, parts, newPart);
            return choices;
        }
        finally
        {
            // Even a closed or unavailable overlay must release the other clients.
            sync.SyncLocalChoice(player, choiceId, PlayerChoiceResult.FromIndexes(choices));
        }
    }

    private static bool ApplyArms(Player player, IReadOnlyList<AxebotPart> parts, List<int> choices)
    {
        // [] means no change. Zero restores the basic arm. Validate both slots before touching the deck.
        if (choices is not [int strike, int defend]) return false;
        bool Valid(int index, PartSlot slot) =>
            index == 0 || (index > 0 && index <= parts.Count && parts[index - 1].Slot == slot);
        if (!Valid(strike, PartSlot.Strike) || !Valid(defend, PartSlot.Defend)) return false;

        PartInstaller.Dock(player, PartSlot.Strike, strike == 0 ? null : parts[strike - 1]);
        PartInstaller.Dock(player, PartSlot.Defend, defend == 0 ? null : parts[defend - 1]);
        return true;
    }

    private static async Task<List<int>> SelectLocal(Player player, IReadOnlyList<AxebotPart> parts, AxebotPart? newPart)
    {
        if (NOverlayStack.Instance is not { } overlays) return [];

        PartSlot[] slots = [PartSlot.Strike, PartSlot.Defend];
        WorkshopPart[] basics = slots.Select(slot => new WorkshopPart
        {
            Id = "",
            Name = Text($"basic{(int)slot}", slot == PartSlot.Strike ? "Axe Arm" : "Hammer Arm"),
            Description = Text("basicDescription", "The arm it was built with."),
            Slot = (int)slot,
            IsBasic = true
        }).ToArray();

        Dictionary<string, WorkshopPart> owned = parts.ToDictionary(part => part.Id.Entry, part => new WorkshopPart
        {
            Id = part.Id.Entry,
            Name = part.Title.GetFormattedText(),
            Description = ToBbcode(part.DynamicDescription.GetFormattedText()),
            Slot = (int)part.Slot,
            Graft = part.Graft,
            IsNew = part.Id == newPart?.Id
        });

        WorkshopPart[] installed = slots.Select(slot =>
            PartInstaller.Docked(player, slot) is { } docked && owned.TryGetValue(docked.Id.Entry, out WorkshopPart? part)
                ? part
                : basics[(int)slot]).ToArray();
        WorkshopState state = new() { Installed = installed, Basics = basics };
        state.Inventory.AddRange(owned.Values.Concat(basics).Where(part => !installed.Contains(part)));
        state.Paint.CopyFrom(PaintStore.Current);
        state.Heads.Add(new WorkshopHead { Id = "", Name = Text("head_own", "Anvil"), Icon = HeadStore.Icon("") });
        state.Heads.AddRange(HeadStore.Ids.Where(HeadStore.IsUnlocked).Select(id => new WorkshopHead
        {
            Id = id, Name = Text($"head_{id}", id), Card = HeadStore.Card(id), Icon = HeadStore.Icon(id)
        }).Where(head => head.Card != null));
        state.Head = state.Heads.Exists(head => head.Id == HeadStore.Current) ? HeadStore.Current : "";

        state.Skins.Add(new WorkshopHead { Id = "", Name = SkinStore.Name(""), Icon = SkinStore.Icon("own") });
        foreach (string id in SkinStore.Ids)
        {
            if (SkinStore.Art(id) is not { } art) continue;
            bool locked = !SkinStore.IsUnlocked(id);
            state.Skins.Add(new WorkshopHead
            {
                Id = id, Name = locked ? "???" : SkinStore.Name(id), Icon = SkinStore.Icon(id),
                Locked = locked, Costume = art
            });
        }
        state.Skin = state.Skins.Exists(item => item.Id == SkinStore.Current) ? SkinStore.Current : "";
        string initialSkin = state.Skin;

        WorkshopView view = new(state, Texts(), Font());
        view.SoundRequested += (sound, volume) => SfxCmd.Play(sound switch
        {
            WorkshopSound.Detach => "event:/sfx/block_break",
            WorkshopSound.Crackle => "event:/sfx/characters/defect/defect_lightning_channel",
            WorkshopSound.Dock => "event:/sfx/characters/regent/regent_forge",
            _ => "event:/sfx/ui/clicks/ui_hover"
        }, volume);

        NWorkshopScreen screen = NWorkshopScreen.Create(view);
        overlays.Push(screen);
        await screen.Closed;
        if (GodotObject.IsInstanceValid(screen) && screen.IsInsideTree())
        {
            overlays.Remove(screen);
        }

        // Each store publishes the new look separately from the gameplay choice, even when neither arm moved.
        if (view.PaintChanged)
        {
            PaintStore.Save(state.Paint);
        }

        if (view.HeadChanged)
        {
            HeadStore.Save(state.Head);
        }

        if (initialSkin != state.Skin) SkinStore.Equip(state.Skin);

        if (!view.Changed) return [];
        var indexes = parts.Select((part, i) => (part.Id.Entry, Index: i + 1))
            .ToDictionary(pair => pair.Entry, pair => pair.Index);
        return state.Installed.Select(part => part.IsBasic ? 0 : indexes[part.Id]).ToList();
    }

    private static WorkshopTexts Texts() => new()
    {
        Title = Text("title", "Modify"),
        Help = Text("help", "Click an arm in storage to swap it with the one that is docked."),
        InventoryEmpty = Text("inventoryEmpty", "Storage is empty."),
        Done = Text("done", "Done"),
        DockPending = Text("dockPending", "Docking"),
        DetachHint = Text("detachHint", "Click to put the basic arm back"),
        NewBadge = Text("newBadge", "NEW"),
        SlotNames = [Text("slot0", "Axe Arm"), Text("slot1", "Hammer Arm")],
        SlotRoles = [Text("role0", "Strike"), Text("role1", "Defend")],
        TabParts = Text("tabParts", "Parts"),
        TabHeads = Text("tabHeads", "Head"),
        HeadsHelp = Text("headsHelp", "Click a head to wear it. Heads cost nothing and stay between runs."),
        TabSkins = Text("tabSkins", "Skins"),
        SkinsHelp = Text("skinsHelp", "Find costumes in the Abandoned Doll Shop."),
        TabPaint = Text("tabPaint", "Paint"),
        PaintHelp = Text("paintHelp", "Drag a bar to change a colour. Paint costs nothing and stays between runs."),
        PaintOuter = Text("paintOuter", "Armor"),
        PaintInner = Text("paintInner", "Inner Glow"),
        PaintDetail = Text("paintDetail", "Paint Each Piece"),
        PaintBody = Text("paintBody", "Body"),
        PaintHead = Text("paintHead", "Head"),
        PaintArms = Text("paintArms", "Arms"),
        PaintLegs = Text("paintLegs", "Legs"),
        PaintReset = Text("paintReset", "Factory Colors")
    };

    private static string Text(string key, string fallback)
    {
        return LocString.GetIfExists(Table, Prefix + key)?.GetFormattedText() ?? fallback;
    }

    /// <summary>The game's own bold font for the current language.</summary>
    internal static Font? Font()
    {
        Font? substitute = FontManager.GetSubstituteFont(LocManager.Instance.Language, FontType.Bold);
        if (substitute != null)
        {
            return substitute;
        }

        const string kreon = "res://themes/kreon_bold_shared.tres";
        return ResourceLoader.Exists(kreon) ? ResourceLoader.Load<Font>(kreon) : null;
    }

    private static readonly Regex GameTagRegex = new(@"\[(/?)(gold|blue|green|red|purple)\]", RegexOptions.CultureInvariant);

    /// <summary>The game writes [gold]..[/gold]; a plain text box wants [color=...]..[/color].</summary>
    internal static string ToBbcode(string text)
    {
        return GameTagRegex.Replace(text, match =>
        {
            bool closing = match.Groups[1].Value == "/";
            if (closing)
            {
                return "[/color]";
            }

            return match.Groups[2].Value switch
            {
                "gold" => "[color=#efc851]",
                "blue" => "[color=#87ceeb]",
                "green" => "[color=#7fff00]",
                "red" => "[color=#ff5555]",
                _ => "[color=#ee82ee]"
            };
        });
    }
}
