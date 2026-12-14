using Godot;
using MegaCrit.Sts2.Core.Localization;
using SuperAxebot.SuperAxebotCode.Extensions;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Workshop;

/// <summary>
/// Tracks which heads the player has permanently collected and which head the Axebot currently wears,
/// persisted in a small config file beside the game's saves (just like <see cref="PaintStore"/>),
/// so the last chosen paint and head carry over across runs.
/// </summary>
public static class HeadStore
{
    /// <summary>The heads the mod ships, in the order the workshop lists them. Each has a card
    /// (images/heads/&lt;id&gt;.png) and a small picture (images/heads/icons/&lt;id&gt;.png), both put there by
    /// art/tools/pack_heads.py, and a name in rest_site_ui (SUPERAXEBOT_WORKSHOP.head_&lt;id&gt;).</summary>
    public static readonly string[] Ids =
        ["duck", "hero", "tv", "toaster", "kettle", "shark", "cat", "rooster", "bucket", "traffic_light", "skull",
            "pot", "can", "cone", "flowerpot", "hive"];

    /// <summary>Starter heads unlocked by default alongside the Axebot's own Anvil head.</summary>
    public static readonly string[] DefaultUnlocked = ["duck", "hero"];

    /// <summary>Heads only their own event gives (the Hive head: Honeycomb Furnace); the Scrap Head Dealer
    /// never has them.</summary>
    public static readonly string[] EventOnly = ["hive"];

    private const string FilePath = "user://superaxebot_head.cfg";
    private const string Section = "head";
    private const string Key = "id";
    private const string UnlockedKey = "unlocked";

    private static bool _loaded;
    private static string _current = "";
    private static HashSet<string> _unlocked = [];

    /// <summary>The head currently worn; empty string for the Axebot's own anvil head.</summary>
    public static string Current
    {
        get
        {
            EnsureLoaded();
            return _current;
        }
    }

    /// <summary>All head IDs permanently unlocked by the player (excluding the default anvil head "").</summary>
    public static IReadOnlyCollection<string> Unlocked
    {
        get
        {
            EnsureLoaded();
            return _unlocked;
        }
    }

    /// <summary>Head IDs that have not yet been collected.</summary>
    public static IReadOnlyList<string> LockedIds
    {
        get
        {
            EnsureLoaded();
            return Ids.Where(id => !_unlocked.Contains(id)).ToList();
        }
    }

    /// <summary>Head IDs not yet collected that the Scrap Head Dealer may sell.</summary>
    public static IReadOnlyList<string> DealerLockedIds => LockedIds.Where(id => !EventOnly.Contains(id)).ToList();

    public static bool IsUnlocked(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return true;
        }

        EnsureLoaded();
        return _unlocked.Contains(id);
    }

    /// <summary>Permanently unlocks a head ID. Returns true if it was newly unlocked.</summary>
    public static bool Unlock(string id)
    {
        EnsureLoaded();
        if (!Ids.Contains(id) || !_unlocked.Add(id))
        {
            return false;
        }

        WriteFile();
        return true;
    }

    /// <summary>Equips the head (unlocking it if valid) and persists it for future combats and runs.</summary>
    public static void Save(string id)
    {
        EnsureLoaded();
        if (Ids.Contains(id))
        {
            _unlocked.Add(id);
            _current = id;
        }
        else
        {
            _current = "";
        }

        WriteFile();
        AppearanceSync.Publish();
    }

    /// <summary>Localized display name for a head ID.</summary>
    public static string DisplayName(string id)
    {
        string key = string.IsNullOrEmpty(id) ? "SUPERAXEBOT_WORKSHOP.head_own" : $"SUPERAXEBOT_WORKSHOP.head_{id}";
        return LocString.GetIfExists("rest_site_ui", key)?.GetFormattedText() ?? id;
    }

    /// <summary>The card worn on the body; null for the Axebot's own head or a missing picture.</summary>
    public static Texture2D? Card(string id) => id == "" ? null : Picture($"heads/{id}.png");

    /// <summary>The small picture for the list; "" gives the Axebot's own head.</summary>
    public static Texture2D? Icon(string id) => Picture($"heads/icons/{(id == "" ? "own" : id)}.png");

    /// <summary>Puts the chosen head on a Spine sprite showing the Axebot (the character in combat).</summary>
    /// <param name="paint">The head's paint, from <see cref="PaintStore.Paint"/>.</param>
    public static void Wear(Node2D sprite, ShaderMaterial? paint)
    {
        try
        {
            if (Card(Current) is { } card)
            {
                HeadMount.Attach(sprite, paint)?.Wear(card);
            }
        }
        catch (Exception exception)
        {
            // A head is decoration: the character must appear even if it fails.
            MainFile.Logger.Warn($"Could not put the head on the Axebot: {exception.Message}");
        }
    }

    private static Texture2D? Picture(string file)
    {
        string path = file.ImagePath();
        return ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
    }

    private static void EnsureLoaded()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        _unlocked = [.. DefaultUnlocked];
        try
        {
            ConfigFile file = new();
            if (file.Load(FilePath) == Error.Ok)
            {
                string rawUnlocked = file.GetValue(Section, UnlockedKey, "").AsString();
                foreach (string entry in rawUnlocked.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (Ids.Contains(entry))
                    {
                        _unlocked.Add(entry);
                    }
                }

                string id = file.GetValue(Section, Key, "").AsString();
                if (Ids.Contains(id))
                {
                    _current = id;
                    _unlocked.Add(id);
                }
                else
                {
                    _current = "";
                }
            }
        }
        catch (Exception exception)
        {
            _current = "";
            MainFile.Logger.Warn($"Could not load head state from {FilePath}: {exception.Message}");
        }
    }

    private static void WriteFile()
    {
        ConfigFile file = new();
        file.SetValue(Section, Key, _current);
        file.SetValue(Section, UnlockedKey, string.Join(',', Ids.Where(id => _unlocked.Contains(id))));
        Error error = file.Save(FilePath);
        if (error != Error.Ok)
        {
            MainFile.Logger.Warn($"Could not save the head state to {FilePath}: {error}");
        }
    }
}
