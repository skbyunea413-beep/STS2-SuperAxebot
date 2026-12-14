using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using SuperAxebot.SuperAxebotCode.Cards.Parts;
using SuperAxebot.SuperAxebotCode.PartDraw.View;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.Relics;
using SuperAxebot.SuperAxebotCode.WeaponGet;
using SuperAxebot.SuperAxebotCode.Workshop;

namespace SuperAxebot.SuperAxebotCode.PartDraw;

/// <summary>
/// Plays "부품 획득!" (<see cref="PartDrawShow"/>) over the game when a random arm is given: three cards face
/// down, a pick, and the arm shown by its rarity. Whoever gives the arm knows nothing of it: the show takes
/// the place of the short look at the arm's card that used to follow (<see cref="InsteadOfTheCardPreview"/>).
/// The arm is rolled and put in storage before the show starts, so which card is picked changes nothing, and
/// nothing is lost if the show cannot be played. Arms given one after another are shown one after another.
/// </summary>
public static class PartDrawFlow
{
    private const string Table = "rest_site_ui";
    private const string Prefix = "SUPERAXEBOT_PART_DRAW.";

    // Borrowed from the game until the mod has sounds of its own.
    private static readonly Dictionary<string, (string Sound, float Volume)[]> Sounds = new()
    {
        ["deal"] = [("event:/sfx/ui/clicks/ui_hover", 1f)],
        ["hover"] = [("event:/sfx/ui/clicks/ui_hover", 0.7f)],
        ["pick"] = [("event:/sfx/block_hit", 0.8f)],
        ["step"] = [("event:/sfx/characters/defect/defect_lightning_channel", 0.9f)],
        ["burst0"] = [("event:/sfx/block_break", 0.8f)],
        ["burst1"] = [("event:/sfx/characters/regent/regent_forge", 1f)],
        ["burst2"] = [("event:/sfx/characters/regent/regent_forge", 1f), ("event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_attack_bomb", 1f)],
        ["away"] = [("event:/sfx/ui/clicks/ui_hover", 1f)]
    };

    private static Task _queue = Task.CompletedTask;

    /// <summary>Plays the show for an arm once any show before it is over. Returns at once.</summary>
    public static void Show(AxebotPart part, Player? owner = null)
    {
        IRunState? run = owner?.RunState;
        int startFloor = run?.TotalFloor ?? -1;
        AbstractRoom? startRoom = run?.CurrentRoom;
        Task before = Task.WhenAll(_queue, WeaponGetFlow.CurrentShow);
        _queue = After(before, part, run, startFloor, startRoom);
    }

    private static bool ShouldAutoDismiss(IRunState? run, int startFloor, AbstractRoom? startRoom)
    {
        if (run != null)
        {
            if (RunManager.Instance is { IsInProgress: false })
            {
                return true;
            }

            if (run.TotalFloor != startFloor || !ReferenceEquals(run.CurrentRoom, startRoom))
            {
                return true;
            }
        }

        return NOverlayStack.Instance?.Peek() is NWorkshopScreen;
    }

    private static async Task After(Task before, AxebotPart part, IRunState? run, int startFloor, AbstractRoom? startRoom)
    {
        await before;
        if (ShouldAutoDismiss(run, startFloor, startRoom))
        {
            return;
        }

        await Play(part, run, startFloor, startRoom);
    }

    /// <summary>Plays the show for an arm over the game. Returns when it is over (at once, if it could not be
    /// made). Never throws.</summary>
    public static async Task Play(AxebotPart part, IRunState? run = null, int startFloor = -1, AbstractRoom? startRoom = null)
    {
        if (NGame.Instance is not { } game)
        {
            return;
        }

        if (ShouldAutoDismiss(run, startFloor, startRoom))
        {
            return;
        }

        try
        {
            PartDrawShow show = new(Prize(part), new PartDrawTexts(
                Text("title", "Part Get!"), Text("pick", "Pick a card"),
                Text("stored", "Put in storage. Dock it with Modify at a Rest Site."), Text("continue", "Click to continue")),
                WorkshopFlow.Font(), file => ResourceLoader.Exists("res://images/" + file)
                    ? ResourceLoader.Load<Texture2D>("res://images/" + file) : null);
            show.Beat += beat =>
            {
                foreach ((string sound, float volume) in Sounds.GetValueOrDefault(beat, []))
                {
                    SfxCmd.Play(sound, volume);
                }
            };

            // Over everything the game draws, whatever it shows next.
            CanvasLayer layer = new() { Layer = 61, Name = "AxebotPartDraw" };
            layer.AddChild(show.Root);
            game.AddChild(layer);
            TaskCompletionSource over = new();
            show.Done += () => over.TrySetResult();
            layer.TreeExiting += () => over.TrySetResult();

            SceneTree? tree = game.GetTree();
            void OnProcessFrame()
            {
                if (ShouldAutoDismiss(run, startFloor, startRoom))
                {
                    over.TrySetResult();
                }
            }

            if (tree != null)
            {
                tree.ProcessFrame += OnProcessFrame;
            }

            try
            {
                await over.Task;
            }
            finally
            {
                if (tree != null)
                {
                    tree.ProcessFrame -= OnProcessFrame;
                }

                if (GodotObject.IsInstanceValid(layer))
                {
                    layer.QueueFree();
                }
            }
        }
        catch (Exception exception)
        {
            // A show: the run must go on without it.
            MainFile.Logger.Warn($"The part draw show could not be played: {exception}");
        }
    }

    /// <summary>The arm as the card's face shows it: its words, and the picture of the card that stands for it.</summary>
    private static PartDrawPrize Prize(AxebotPart part)
    {
        Texture2D? picture = null;
        if (PartCard.All.FirstOrDefault(card => card.Part.Id == part.Id) is { } card
            && card.CustomPortraitPath is { } path && ResourceLoader.Exists(path))
        {
            picture = ResourceLoader.Load<Texture2D>(path);
        }

        string effect;
        try
        {
            effect = part.DynamicDescription.GetFormattedText();
        }
        catch (Exception)
        {
            effect = "";
        }

        PartDrawRarity rarity = part.Rarity switch
        {
            PartRarity.Rare => PartDrawRarity.Rare,
            PartRarity.Uncommon => PartDrawRarity.Uncommon,
            _ => PartDrawRarity.Common
        };
        return new PartDrawPrize(
            part.Title.GetFormattedText(),
            Text($"rarity{(int)rarity}", rarity.ToString()),
            WorkshopFlow.ToBbcode(effect),
            Text($"applies{(int)part.Slot}", part.Slot == PartSlot.Strike ? "Applies to every Strike." : "Applies to every Defend."),
            picture, rarity);
    }

    private static string Text(string key, string fallback) =>
        LocString.GetIfExists(Table, Prefix + key)?.GetFormattedText() ?? fallback;

    /// <summary>An arm has just been given and its card is about to be shown for a moment: the show, instead,
    /// for the player whose arm it is.</summary>
    [HarmonyPatch(typeof(SalvagedArm), nameof(SalvagedArm.PreviewPartCard))]
    private static class InsteadOfTheCardPreview
    {
        private static bool Prefix(Player owner, AxebotPart part)
        {
            try
            {
                if (!LocalContext.IsMe(owner) || NGame.Instance == null)
                {
                    return true;
                }

                Show(part, owner);
                return false;
            }
            catch (Exception exception)
            {
                MainFile.Logger.Warn($"The part draw show could not be started: {exception.Message}");
                return true;
            }
        }
    }
}
