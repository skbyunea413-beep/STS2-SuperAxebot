using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using SuperAxebot.SuperAxebotCode.Select.View;

namespace SuperAxebot.SuperAxebotCode.Select;

/// <summary>
/// The Axebot's background on the character-select screen. The game makes a character's background from a
/// scene and knows nothing more about it; the Axebot's scene is an empty box, and the show
/// (<see cref="SelectShow"/>, built in code) is put into it here, the moment the game adds the box to the
/// screen.
/// </summary>
public static class SelectBackground
{
    /// <summary>The empty box. <see cref="Character.AxebotCharacter"/> names it as its select background.</summary>
    public const string ScenePath = MainFile.ResPath + "/scenes/" + SceneName + ".tscn";

    private const string SceneName = "char_select_bg_axebot";

    private const string Pictures = MainFile.ResPath + "/images/select/";
    private const string Sounds = MainFile.ResPath + "/audio/select/";
    private static readonly string[] SoundNames = ["pick"];

    private static readonly Dictionary<string, Texture2D> Loaded = [];

    /// <summary>Starts reading the show's pictures and sounds in the background, so that picking the Axebot
    /// does not stall on them.</summary>
    private static void WarmUp()
    {
        foreach (string path in SelectRigParts.All.Select(part => Pictures + "axebot/" + part.Name + ".png")
                     .Append(Pictures + "background.png")
                     .Concat(SoundNames.Select(name => Sounds + name + ".wav")))
        {
            if (!ResourceLoader.HasCached(path) && ResourceLoader.Exists(path))
            {
                ResourceLoader.LoadThreadedRequest(path);
            }
        }
    }

    private static Texture2D Picture(string name)
    {
        if (!Loaded.TryGetValue(name, out Texture2D? picture))
        {
            picture = ResourceLoader.Load<Texture2D>(Pictures + name + ".png");
            Loaded[name] = picture;
        }

        return picture;
    }

    private static AudioStream? Sound(string name) =>
        ResourceLoader.Exists(Sounds + name + ".wav") ? ResourceLoader.Load<AudioStream>(Sounds + name + ".wav") : null;

    private static void Fill(Node box)
    {
        // By the scene's name alone: packed, the scene is stored under another ending.
        if (box is not Control || !box.SceneFilePath.Contains(SceneName) || box.GetNodeOrNull("AxebotSelectShow") != null)
        {
            return;
        }

        try
        {
            SelectShow show = new(
                new SelectPictures(piece => Picture("axebot/" + piece), Picture("background")),
                new SelectSounds(Sound("pick")));
            box.AddChild(show.Root);
        }
        catch (Exception exception)
        {
            // A bare background is better than a select screen that will not open.
            MainFile.Logger.Error($"The Axebot's select background could not be made: {exception}");
        }
    }

    [HarmonyPatch(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen._Ready))]
    private static class WhenTheScreenOpens
    {
        private static void Postfix(NCharacterSelectScreen __instance)
        {
            if (__instance.GetNodeOrNull<Control>("AnimatedBg") is not { } backgrounds)
            {
                return;
            }

            WarmUp();
            backgrounds.ChildEnteredTree += Fill;
        }
    }
}
