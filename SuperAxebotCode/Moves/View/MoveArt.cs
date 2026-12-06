using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>The four colours a furnace effect is painted with, all made from the one glow colour the player
/// chose on the workshop's paint page.</summary>
public readonly record struct FurnacePalette(Color Hot, Color Mid, Color Deep, Color Crust)
{
    /// <summary>The Axebot's glow as it leaves the factory.</summary>
    public static readonly Color FactoryGlow = new(1f, 0.58f, 0.22f);

    public static FurnacePalette From(Color glow)
    {
        glow.ToHsv(out float hue, out float richness, out float light);
        return new FurnacePalette(
            glow.Lerp(Colors.White, 0.74f),
            glow,
            Color.FromHsv(hue, Mathf.Min(1f, richness * 1.12f), light * 0.7f),
            Color.FromHsv(hue, Mathf.Min(1f, richness * 0.8f), 0.2f));
    }

    /// <summary>Hot to cooled, for a drop that flies and goes out.</summary>
    public Gradient Cooling(float endAlpha = 0f) => new()
    {
        Offsets = [0f, 0.25f, 0.6f, 0.86f, 1f],
        Colors = [Hot, Mid, Deep, Crust, new Color(Crust, endAlpha)]
    };
}

/// <summary>The small pictures the effects are built from. All are made here in code, flat and hard-edged like
/// the game's own painting, so the mod ships no effect pictures.</summary>
public sealed class MoveArt
{
    /// <summary>Cloudy grey that tiles, for anything that should churn or tear.</summary>
    public Texture2D Noise { get; }

    /// <summary>A light that fades out evenly from its middle.</summary>
    public Texture2D Soft { get; } = Radial(128, 128, [(0f, 1f), (0.35f, 0.55f), (1f, 0f)]);

    /// <summary>A hard-edged drop, twice as long as wide.</summary>
    public Texture2D Drop { get; } = Radial(40, 80, [(0f, 1f), (0.84f, 1f), (0.96f, 0f)]);

    /// <summary>A hard-edged round lump.</summary>
    public Texture2D Lump { get; } = Radial(64, 64, [(0f, 1f), (0.86f, 1f), (0.97f, 0f)]);

    /// <summary>A thin bright streak.</summary>
    public Texture2D Streak { get; } = Radial(12, 96, [(0f, 1f), (0.5f, 0.7f), (1f, 0f)]);

    /// <summary>A ring, for a shock wave.</summary>
    public Texture2D Ring { get; } = Radial(256, 256, [(0f, 0f), (0.62f, 0f), (0.8f, 1f), (0.9f, 0.5f), (1f, 0f)]);

    public MoveArt()
    {
        FastNoiseLite noise = new()
        {
            NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
            Frequency = 0.028f,
            FractalOctaves = 3,
            FractalGain = 0.55f,
            Seed = 7
        };
        Noise = ImageTexture.CreateFromImage(noise.GetSeamlessImage(128, 128));
    }

    private static GradientTexture2D Radial(int width, int height, (float At, float Alpha)[] stops) => new()
    {
        Width = width,
        Height = height,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1f, 0.5f),
        Gradient = new Gradient
        {
            Offsets = stops.Select(stop => stop.At).ToArray(),
            Colors = stops.Select(stop => new Color(1f, 1f, 1f, stop.Alpha)).ToArray()
        }
    };
}
