using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using SuperAxebot.SuperAxebotCode.Character;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.RestSite.View;
using SuperAxebot.SuperAxebotCode.Workshop;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.RestSite;

/// <summary>
/// The Axebot's place at a rest site. The game makes a character's rest-site figure from a scene; the
/// Axebot's scene holds only what the game needs to point at it (where to hover, where a thought bubble
/// goes), and the figure itself, <see cref="SittingAxebot"/>, is put into it here: the game's own rig in the
/// workshop's paint, head and arms, sat down, and lit by the room's fire.
/// </summary>
public static class RestSiteSeat
{
    /// <summary>The scene. <see cref="AxebotCharacter"/> names it as its rest-site figure.</summary>
    public const string ScenePath = MainFile.ResPath + "/scenes/rest_site_axebot.tscn";

    private static readonly ConditionalWeakTable<NRestSiteCharacter, SittingAxebot> Seated = new();

    private static void Sit(NRestSiteCharacter figure)
    {
        if (figure.Player?.Character is not AxebotCharacter || Seated.TryGetValue(figure, out _))
        {
            return;
        }

        try
        {
            if (AxebotRig.Create() is not { } rig)
            {
                MainFile.Logger.Warn("The Axebot's rig could not be made for the rest site.");
                return;
            }

            rig.SetPaint(PaintStore.Current);
            rig.PrepareHead();
            rig.SetHead(HeadStore.Card(HeadStore.Current));
            rig.SetSkin(SkinStore.Selected);
            Dress(rig, figure.Player);

            SittingAxebot sitting = new(rig, SittingAxebot.SeatSize);
            sitting.Root.Position = SittingAxebot.SeatAt;
            figure.AddChild(sitting.Root);
            figure.MoveChild(sitting.Root, 0);
            sitting.Light(Fire(figure));
            Seated.Add(figure, sitting);
        }
        catch (Exception exception)
        {
            // An empty seat is better than a rest site that will not open.
            MainFile.Logger.Error($"The Axebot could not sit down at the rest site: {exception}");
        }
    }

    /// <summary>Updates the Axebot sitting at the current rest site after Modify closes.</summary>
    public static void Refresh(Player player)
    {
        foreach (KeyValuePair<NRestSiteCharacter, SittingAxebot> entry in Seated)
        {
            NRestSiteCharacter figure = entry.Key;
            if (!GodotObject.IsInstanceValid(figure) || figure.Player != player)
            {
                continue;
            }

            AxebotRig rig = entry.Value.Rig;
            if (!GodotObject.IsInstanceValid(rig.Node))
            {
                continue;
            }

            rig.SetPaint(PaintStore.Current);
            rig.SetHead(HeadStore.Card(HeadStore.Current));
            rig.SetSkin(SkinStore.Selected);
            Dress(rig, player);
        }
    }

    /// <summary>The arms docked in the workshop.</summary>
    private static void Dress(AxebotRig rig, Player player)
    {
        try
        {
            foreach (PartSlot slot in Enum.GetValues<PartSlot>())
            {
                rig.SetGraft((int)slot, PartInstaller.Docked(player, slot)?.Graft);
            }
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"The Axebot sits with its own arms: {exception.Message}");
        }
    }

    /// <summary>The room's fire: the flame of the rest site the figure has been put into, and its colour.</summary>
    private static RestFire Fire(NRestSiteCharacter figure)
    {
        // Where a fire is when the room's own cannot be found: about where the first rest site has it.
        Vector2 guess = new(1180f, 20f);
        Color flame = new(1f, 0.6f, 0.2f);
        Node2D? found = null;

        // The figure sits in a seat, the seats in the room's box, and the box's first child is the site.
        foreach (Node site in figure.GetParent()?.GetParent()?.GetChildren() ?? [])
        {
            if (site.GetNodeOrNull("%RestSiteLighting") is not { } lighting)
            {
                continue;
            }

            found = lighting.GetNodeOrNull<Node2D>("SteppedFire");
            if (SittingAxebot.FlameOf(site.SceneFilePath) is { } known)
            {
                flame = known;
            }
            else if (lighting.GetNodeOrNull<CanvasItem>("FireLight") is { } light)
            {
                flame = light.SelfModulate;
            }

            break;
        }

        return new RestFire(found, guess, SittingAxebot.LightOf(flame), SittingAxebot.Night);
    }

    [HarmonyPatch(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter._Ready))]
    private static class WhenTheFigureIsReady
    {
        private static void Postfix(NRestSiteCharacter __instance) => Sit(__instance);
    }

    /// <summary>The game mirrors the figures on the right of the fire, but only what it knows of.</summary>
    [HarmonyPatch(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter.FlipX))]
    private static class WhenTheFigureIsMirrored
    {
        private static void Postfix(NRestSiteCharacter __instance)
        {
            if (Seated.TryGetValue(__instance, out SittingAxebot? sitting))
            {
                sitting.Root.Scale = new Vector2(-sitting.Root.Scale.X, sitting.Root.Scale.Y);
                sitting.Root.Position = new Vector2(-sitting.Root.Position.X, sitting.Root.Position.Y);
            }
        }
    }

    [HarmonyPatch(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter.HideFlameGlow))]
    private static class WhenTheFireGoesOut
    {
        private static void Postfix(NRestSiteCharacter __instance)
        {
            if (Seated.TryGetValue(__instance, out SittingAxebot? sitting))
            {
                sitting.PutOut();
            }
        }
    }
}
