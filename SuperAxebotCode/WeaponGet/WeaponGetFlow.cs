using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using SuperAxebot.SuperAxebotCode.Discs;
using SuperAxebot.SuperAxebotCode.Extensions;
using SuperAxebot.SuperAxebotCode.Moves.View;
using SuperAxebot.SuperAxebotCode.Relics;
using SuperAxebot.SuperAxebotCode.WeaponGet.View;
using SuperAxebot.SuperAxebotCode.Workshop;

namespace SuperAxebot.SuperAxebotCode.WeaponGet;

/// <summary>
/// Plays "무기 획득!" (<see cref="WeaponGetShow"/>) over the game when the furnace takes a boss's disc. The
/// furnace knows nothing of it: the show is hung on the moment a disc is added (<see cref="WhenADiscIsTaken"/>).
/// It lies over whatever the game does next (the rewards), blocks clicks until it is over, and a click skips it.
/// Every boss's disc has its own (<see cref="WeaponKit"/>).
/// </summary>
public static class WeaponGetFlow
{
    private const string Table = "rest_site_ui";
    private const string Prefix = "SUPERAXEBOT_WEAPON_GET.";
    private const string GameRibbon = "res://images/ui/reward_screen/reward_banner.png";
    private const string HatchDoorPicture = "moves/hatch_door.png";

    /// <summary>Who the weapon is tried on: the game's own pictures of them, by scene name. Any that will not
    /// load is left out.</summary>
    private static readonly string[] Victims = ["sneaky_gremlin", "battleworn_dummy", "fat_gremlin"];

    // Borrowed from the game until the mod has sounds of its own.
    private static readonly Dictionary<string, string[]> Sounds = new()
    {
        ["land"] = ["event:/sfx/block_break"],
        ["disc"] = ["event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield"],
        ["slam"] = ["event:/sfx/block_hit"],
        ["surge"] = ["event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_attack_bomb", "event:/sfx/characters/regent/regent_forge"],
        ["erupt"] = ["event:/sfx/enemy/enemy_attacks/axebot/axebot_buff"],
        ["burst"] = ["event:/sfx/characters/attack_fire", "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_flamethrower"],
        ["shut"] = ["event:/sfx/block_hit"],
        ["stomp"] = ["event:/sfx/block_hit"],
        ["flood"] = ["event:/sfx/enemy/enemy_attacks/sludge_spinner/sludge_spinner_attack_dash"]
    };

    /// <summary>Plays the show for a disc over the game. Returns when it is over (at once, if it could not be
    /// made).</summary>
    /// <param name="disc">The disc taken.</param>
    /// <param name="owned">The discs that were in the furnace before it, oldest first: what they make of 대분화
    /// comes out with the new one's when it is shown off, as it will in a fight.</param>
    public static async Task Play(BossDiscId disc, IReadOnlyList<BossDiscId>? owned = null)
    {
        if (NGame.Instance is not { } game)
        {
            return;
        }

        try
        {
            List<WeaponGetVictim> victims = [];
            foreach (string name in Victims)
            {
                if (Victim(name) is { } victim)
                {
                    victims.Add(victim);
                }
            }

            string door = HatchDoorPicture.ImagePath();
            WeaponGetShow show = new(
                new WeaponGetTexts(
                    Text("banner", "Weapon Get!"),
                    Text($"{disc}.name", "Great Eruption"),
                    WorkshopFlow.ToBbcode(Text($"{disc}.description", "")),
                    Text("skip", "Click to skip")),
                new WeaponGetLook(
                    ResourceLoader.Exists(GameRibbon) ? ResourceLoader.Load<Texture2D>(GameRibbon) : null,
                    WorkshopFlow.Font(),
                    ResourceLoader.Exists(door) ? ResourceLoader.Load<Texture2D>(door) : null),
                WeaponKit.Of(disc.ToString()),
                (owned ?? []).Where(had => had != disc).Select(had => BrewLook.OfDisc(had.ToString())).ToArray(),
                PaintStore.Current, HeadStore.Card(HeadStore.Current), victims);

            show.Beat += beat =>
            {
                foreach (string sound in Sounds.GetValueOrDefault(beat, []))
                {
                    SfxCmd.Play(sound);
                }
            };

            // Over everything the game draws, whatever it shows next.
            CanvasLayer layer = new() { Layer = 60, Name = "AxebotWeaponGet" };
            layer.AddChild(show.Root);
            game.AddChild(layer);
            TaskCompletionSource over = new();
            show.Done += () => over.TrySetResult();
            layer.TreeExiting += () => over.TrySetResult();
            await over.Task;
            if (GodotObject.IsInstanceValid(layer))
            {
                layer.QueueFree();
            }
        }
        catch (Exception exception)
        {
            // A show: the run must go on without it.
            MainFile.Logger.Warn($"The weapon get show could not be played: {exception}");
        }
    }

    /// <summary>One of the game's monsters, as a picture to try the weapon on: standing in its idle loop.</summary>
    private static WeaponGetVictim? Victim(string name)
    {
        string path = $"res://scenes/creature_visuals/{name}.tscn";
        if (!ResourceLoader.Exists(path))
        {
            return null;
        }

        try
        {
            if (ResourceLoader.Load<PackedScene>(path).Instantiate() is not NCreatureVisuals visuals)
            {
                return null;
            }

            float height = 300f;
            visuals.Ready += () =>
            {
                // Nobody owns it, so nobody starts it moving.
                if (visuals.GetCurrentBody() is { } body && body.HasMethod("get_animation_state"))
                {
                    body.Call("get_animation_state").AsGodotObject()?.Call("set_animation", "idle_loop", true, 0);
                }
            };
            if (visuals.GetNodeOrNull<Control>("%Bounds") is { } bounds)
            {
                height = Mathf.Max(120f, bounds.Size.Y);
            }

            return new WeaponGetVictim(visuals, height);
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"No {name} to try the weapon on: {exception.Message}");
            return null;
        }
    }

    private static string Text(string key, string fallback) =>
        LocString.GetIfExists(Table, Prefix + key)?.GetFormattedText() ?? fallback;

    /// <summary>The furnace has just taken a disc it did not have: the show, for the player whose furnace it is.</summary>
    [HarmonyPatch(typeof(SuperheatedFurnace), nameof(SuperheatedFurnace.AddDisc))]
    private static class WhenADiscIsTaken
    {
        private static void Postfix(SuperheatedFurnace __instance, BossDiscId disc, bool __result)
        {
            try
            {
                if (__result && LocalContext.IsMe(__instance.Owner))
                {
                    _ = Play(disc, __instance.OwnedDiscs);
                }
            }
            catch (Exception exception)
            {
                MainFile.Logger.Warn($"The weapon get show could not be started: {exception.Message}");
            }
        }
    }
}
