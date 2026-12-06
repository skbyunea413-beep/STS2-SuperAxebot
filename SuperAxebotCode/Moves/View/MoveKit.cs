using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>A move of the Axebot's: body, props and effects on one clock. See <see cref="AxebotMoves"/>.</summary>
public interface IAxebotMove
{
    bool Playing { get; }

    /// <summary>The body's part: once the animation has posed the sprite, before the runtime works out where
    /// everything ends up.</summary>
    void Pose(float delta);

    /// <summary>The effects' part: once the runtime has worked out where everything is.</summary>
    void Draw();

    /// <summary>Cuts the move short and puts everything back.</summary>
    void Stop();

    void SetColours(FurnacePalette palette);
}

/// <summary>Small sums the moves share.</summary>
internal static class MoveKit
{
    /// <summary>0 outside [from, to], 1 inside, with a ramp of the given length at each end.</summary>
    public static float Window(float time, float from, float to, float rampIn, float rampOut) =>
        Mathf.Clamp((time - from) / rampIn, 0f, 1f) * Mathf.Clamp((to - time) / rampOut, 0f, 1f);

    public static Curve Shape(params (float At, float Value)[] points)
    {
        Curve curve = new();
        foreach ((float at, float value) in points)
        {
            curve.AddPoint(new Vector2(at, value));
        }

        return curve;
    }
}

/// <summary>
/// A blow landing: a white burst, a ring running out and a spray of sparks. Lives in the sprite's own space.
/// </summary>
internal sealed class ImpactFx
{
    private readonly Sprite2D _flash;
    private readonly Sprite2D _ring;
    private readonly CpuParticles2D _sparks;
    private float _age = -1f;
    private float _size = 1f;
    private Color _hot = Colors.White;

    public ImpactFx(Node2D parent, MoveArt art)
    {
        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _flash = new Sprite2D { Texture = art.Soft, Material = add, Visible = false };
        _ring = new Sprite2D { Texture = art.Ring, Material = add, Visible = false };
        _sparks = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Explosiveness = 0.95f, Amount = 30, Lifetime = 0.34f, LocalCoords = true,
            Texture = art.Streak, ParticleFlagAlignY = true, Spread = 180f, Gravity = new Vector2(0f, 5000f),
            InitialVelocityMin = 3000f, InitialVelocityMax = 11000f, DampingMin = 9000f, DampingMax = 9000f,
            ScaleAmountMin = 2f, ScaleAmountMax = 4.6f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0f)), Material = add
        };
        parent.AddChild(_flash);
        parent.AddChild(_ring);
        parent.AddChild(_sparks);
    }

    public void SetColours(FurnacePalette palette)
    {
        _hot = palette.Hot;
        _sparks.ColorRamp = new Gradient { Offsets = [0f, 0.5f, 1f], Colors = [palette.Hot, palette.Mid, new Color(palette.Deep, 0f)] };
    }

    /// <param name="at">Where, in the sprite's own space.</param>
    /// <param name="toward">The way the sparks mostly go.</param>
    /// <param name="size">1 is a solid hit; 0.5 a clunk.</param>
    /// <param name="spread">How wide the sparks fan, in degrees to each side.</param>
    public void Fire(Vector2 at, Vector2 toward, float size, float spread = 70f)
    {
        _age = 0f;
        _size = size;
        _flash.Position = at;
        _ring.Position = at;
        _ring.Rotation = toward.Angle();
        _sparks.Position = at;
        _sparks.Direction = toward;
        _sparks.Spread = spread;
        _sparks.Restart();
        _sparks.Emitting = true;
    }

    public void Update(float delta)
    {
        if (_age < 0f)
        {
            return;
        }

        _age += delta;
        float burst = _age / 0.13f;
        _flash.Visible = burst < 1f;
        if (_flash.Visible)
        {
            _flash.Scale = Vector2.One * Mathf.Lerp(4f, 15f, MoveCurve.Shape(burst, Ease.Out)) * _size;
            _flash.Modulate = new Color(_hot, 1f - burst * burst);
        }

        float wave = _age / 0.26f;
        _ring.Visible = wave < 1f;
        if (_ring.Visible)
        {
            // Seen edge-on: tall and narrow.
            _ring.Scale = new Vector2(0.4f, 1f) * Mathf.Lerp(1.5f, 8f, MoveCurve.Shape(wave, Ease.Out)) * _size;
            _ring.Modulate = new Color(_hot, 0.85f * (1f - wave));
        }

        if (wave >= 1f && burst >= 1f)
        {
            _age = -1f;
        }
    }

    public void Hide()
    {
        _age = -1f;
        _flash.Visible = false;
        _ring.Visible = false;
        _sparks.Emitting = false;
    }
}
