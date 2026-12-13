using System.Text.RegularExpressions;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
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
        if (NOverlayStack.Instance is not { } overlays)
        {
            return false;
        }

        PartSlot[] slots = [PartSlot.Strike, PartSlot.Defend];
        WorkshopPart[] basics = slots.Select(slot => new WorkshopPart
        {
            Id = "",
            Name = Text($"basic{(int)slot}", slot == PartSlot.Strike ? "Axe Arm" : "Hammer Arm"),
            Description = Text("basicDescription", "The arm it was built with."),
            Slot = (int)slot,
            IsBasic = true
        }).ToArray();

        Dictionary<string, AxebotPart> models = furnace.OwnedParts.ToDictionary(part => part.Id.Entry);
        Dictionary<string, WorkshopPart> owned = models.ToDictionary(pair => pair.Key, pair => new WorkshopPart
        {
            Id = pair.Key,
            Name = pair.Value.Title.GetFormattedText(),
            Description = ToBbcode(pair.Value.DynamicDescription.GetFormattedText()),
            Slot = (int)pair.Value.Slot,
            Graft = pair.Value.Graft,
            IsNew = pair.Value.Id == newPart?.Id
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

        foreach (PartSlot slot in slots)
        {
            WorkshopPart chosen = state.Installed[(int)slot];
            PartInstaller.Dock(player, slot, chosen.IsBasic ? null : models[chosen.Id]);
        }

        // Paint and the head are kept whatever else happens, and cost nothing.
        if (view.PaintChanged)
        {
            PaintStore.Save(state.Paint);
        }

        if (view.HeadChanged)
        {
            HeadStore.Save(state.Head);
        }

        if (initialSkin != state.Skin) SkinStore.Equip(state.Skin);

        // Reflect any newly docked arms, head, or paint on the Axebot sitting at the rest site immediately.
        RestSiteSeat.Refresh(player);

        return view.Changed;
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
