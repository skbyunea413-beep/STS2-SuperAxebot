using Godot;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Workshop;

/// <summary>
/// The Axebot's paint job, kept in a small file of its own beside the game's saves, so it stays from one run
/// to the next. Only this player saves it. Other clients receive a temporary copy of the equipped colours.
/// </summary>
public static class PaintStore
{
    private const string FilePath = "user://superaxebot_paint.cfg";
    private const string Section = "paint";
    private const string Key = "job";

    private static PaintJob? _current;

    /// <summary>The saved paint job; factory colours when nothing has been saved.</summary>
    public static PaintJob Current => _current ??= Load();

    public static void Save(PaintJob job)
    {
        Current.CopyFrom(job);
        ConfigFile file = new();
        file.SetValue(Section, Key, job.Write());
        Error error = file.Save(FilePath);
        AppearanceSync.Publish();
        if (error != Error.Ok)
        {
            MainFile.Logger.Warn($"Could not save the paint job to {FilePath}: {error}");
        }
    }

    /// <summary>Paints a Spine sprite showing the Axebot (the character in combat).</summary>
    /// <returns>The painter, whose materials a picture standing in for a piece of the Axebot borrows (a head
    /// card, the belly grate when a move opens it); null when painting failed.</returns>
    public static AxebotPainter? Paint(Node2D sprite) => Paint(sprite, Current);

    internal static AxebotPainter? Paint(Node2D sprite, PaintJob job)
    {
        try
        {
            AxebotPainter painter = new(sprite);
            painter.Apply(job);
            return painter;
        }
        catch (Exception exception)
        {
            // Paint is decoration: the character must appear even if it fails.
            MainFile.Logger.Warn($"Could not paint the Axebot: {exception.Message}");
            return null;
        }
    }

    private static PaintJob Load()
    {
        ConfigFile file = new();
        return file.Load(FilePath) == Error.Ok ? PaintJob.Read(file.GetValue(Section, Key, "").AsString()) : new PaintJob();
    }
}
