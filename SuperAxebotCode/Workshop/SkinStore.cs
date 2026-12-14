using Godot;
using MegaCrit.Sts2.Core.Localization;
using SuperAxebot.SuperAxebotCode.Extensions;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Workshop;

public static class SkinStore
{
    private const string FilePath = "user://superaxebot_skins.cfg";
    public static string[] Ids => DollSkin.Ids;
    private static readonly HashSet<string> Owned = [];
    private static bool _loaded;
    private static string _current = "";

    public static string Current { get { Load(); return _current; } }
    public static string[] Remaining => Ids.Where(id => !IsUnlocked(id)).ToArray();
    public static bool IsUnlocked(string id) { Load(); return id == "" || Owned.Contains(id); }

    public static string Name(string id) =>
        LocString.GetIfExists("rest_site_ui", "SUPERAXEBOT_WORKSHOP.skin_" + (id == "" ? "own" : id))
            ?.GetFormattedText() ?? id;

    public static DollSkin? Selected => Art(Current);
    public static Texture2D? Icon(string id) => Picture(id + "_icon");

    private static Texture2D? Picture(string part)
    {
        string path = $"skins/{part}.png".ImagePath();
        return ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
    }

    public static DollSkin? Art(string id)
    {
        if (!Ids.Contains(id)) return null;
        return DollSkin.Load(id, Picture);
    }

    public static bool Wear(Node2D body, AxebotPainter? painter)
    {
        if (painter == null || Selected is not { } skin) return false;
        painter.Apply(new PaintJob());
        HeadMount.Attach(body, painter.HeadMaterial)?.Wear(skin.Head, DollSkin.HeadLean);
        _ = new DollMount(body, painter, skin);
        return true;
    }

    public static void UnlockAndWear(string id)
    {
        Load();
        if (!Ids.Contains(id)) return;
        Owned.Add(id);
        Equip(id);
    }

    public static void Equip(string id)
    {
        if (!IsUnlocked(id)) return;
        _current = id;
        ConfigFile file = new();
        file.SetValue("skins", "worn", id);
        file.SetValue("skins", "unlocked", string.Join(',', Ids.Where(Owned.Contains)));
        if (file.Save(FilePath) != Error.Ok) MainFile.Logger.Warn("Could not save the Axebot costumes.");
        AppearanceSync.Publish();
    }

    private static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        ConfigFile file = new();
        if (file.Load(FilePath) != Error.Ok) return;
        foreach (string id in file.GetValue("skins", "unlocked", "").AsString().Split(','))
        {
            if (Ids.Contains(id)) Owned.Add(id);
        }
        string worn = file.GetValue("skins", "worn", "").AsString();
        if (Owned.Contains(worn)) _current = worn;
    }
}
