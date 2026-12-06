using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// An enemy going up: the blast that ends 드릴 브레이크, as a thing any move can set off. Fire in two coats
/// like a painted one (dark balls of it behind, bright ones in front, all shrinking away to nothing rather
/// than fading where they hang), a burst of light, a ring running out and scraps thrown wide.
///
/// Its numbers are in the rig's units, as that move's are: <see cref="Go"/> is told how big a unit is on the
/// screen. Put <see cref="Root"/> wherever it should be layered; places are in its parent's coordinates.
/// </summary>
public sealed class FurnaceBlast
{
    /// <summary>What paints a lump of fire or smoke: a ragged edge, and it wears away to nothing as its
    /// alpha goes down, rather than fading where it hangs. Wants the noise as <c>grain</c>.</summary>
    internal const string FirePaint = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform sampler2D grain : repeat_enable, filter_linear;

        void fragment() {
            float ragged = texture(grain, UV * 0.7).r - 0.5;
            float out_from_middle = length(UV - vec2(0.5)) * 2.0;
            float left = step(out_from_middle, COLOR.a * 0.8 + ragged * 0.55) * step(0.02, COLOR.a);
            COLOR = vec4(COLOR.rgb, left);
        }
        """;

    private readonly CpuParticles2D _fire;
    private readonly CpuParticles2D _fireBack;
    private readonly CpuParticles2D _debris;
    private readonly Sprite2D _ring;
    private readonly Sprite2D _flash;
    private readonly ImpactFx _impact;
    private FurnacePalette _palette = FurnacePalette.From(FurnacePalette.FactoryGlow);
    private float _age = -1f;

    public Node2D Root { get; } = new() { Visible = false };

    /// <summary>How strongly its burst of light washes over what is behind it; less for a blast so big that
    /// the light would cover the screen and hide the fire.</summary>
    public float Glare { get; set; } = 1f;

    public FurnaceBlast(MoveArt art)
    {
        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        ShaderMaterial fire = new() { Shader = new Shader { Code = FirePaint } };
        fire.SetShaderParameter("grain", art.Noise);
        _fireBack = new CpuParticles2D
        {
            Material = fire, AngleMin = 0f, AngleMax = 360f,
            Emitting = false, OneShot = true, Explosiveness = 0.9f, Amount = 54, Lifetime = 0.95f, LocalCoords = true,
            Texture = art.Lump, Spread = 180f, InitialVelocityMin = 1500f, InitialVelocityMax = 11500f,
            DampingMin = 9000f, DampingMax = 13000f, Gravity = new Vector2(0f, -1300f),
            ScaleAmountMin = 9f, ScaleAmountMax = 21f,
            ScaleAmountCurve = MoveKit.Shape((0f, 0.3f), (0.15f, 1f), (0.6f, 0.85f), (1f, 0.1f))
        };
        _fire = new CpuParticles2D
        {
            Material = fire, AngleMin = 0f, AngleMax = 360f,
            Emitting = false, OneShot = true, Explosiveness = 0.9f, Amount = 60, Lifetime = 0.7f, LocalCoords = true,
            Texture = art.Lump, Spread = 180f, InitialVelocityMin = 1200f, InitialVelocityMax = 9500f,
            DampingMin = 9000f, DampingMax = 13000f, Gravity = new Vector2(0f, -1300f),
            ScaleAmountMin = 5f, ScaleAmountMax = 14f,
            ScaleAmountCurve = MoveKit.Shape((0f, 0.3f), (0.15f, 1f), (0.55f, 0.75f), (1f, 0.05f))
        };
        _debris = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Explosiveness = 0.95f, Amount = 44, Lifetime = 0.6f, LocalCoords = true,
            Texture = art.Streak, ParticleFlagAlignY = true, Spread = 180f, Gravity = new Vector2(0f, 7000f),
            InitialVelocityMin = 6000f, InitialVelocityMax = 21000f, DampingMin = 9000f, DampingMax = 9000f,
            ScaleAmountMin = 3f, ScaleAmountMax = 7f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0f)), Material = add
        };
        _ring = new Sprite2D { Texture = art.Ring, Material = add, Visible = false };
        _flash = new Sprite2D { Texture = art.Soft, Material = add, Visible = false };
        Root.AddChild(_fireBack);
        Root.AddChild(_fire);
        Root.AddChild(_ring);
        Root.AddChild(_flash);
        Root.AddChild(_debris);
        _impact = new ImpactFx(Root, art);
        SetColours(_palette);
    }

    public void SetColours(FurnacePalette palette)
    {
        _palette = palette;
        _impact.SetColours(palette);
        _fire.ColorRamp = new Gradient
        {
            Offsets = [0f, 0.3f, 1f],
            Colors = [palette.Hot, palette.Hot.Lerp(palette.Mid, 0.6f), new Color(palette.Mid, 0f)]
        };
        _fireBack.ColorRamp = new Gradient
        {
            Offsets = [0f, 0.25f, 0.55f, 1f],
            Colors = [palette.Mid, palette.Deep, new Color(palette.Deep.Lerp(palette.Crust, 0.6f), 0.7f), new Color(palette.Crust, 0f)]
        };
        _debris.ColorRamp = new Gradient { Offsets = [0f, 0.5f, 1f], Colors = [palette.Hot, palette.Mid, new Color(palette.Deep, 0f)] };
    }

    /// <summary>Sets it off.</summary>
    /// <param name="at">Its middle, in the coordinates of <see cref="Root"/>'s parent.</param>
    /// <param name="unit">How big one of the rig's units is there (about 0.15 of a pixel in a fight); more
    /// for a bigger blast.</param>
    public void Go(Vector2 at, float unit)
    {
        Root.Position = at;
        Root.Scale = Vector2.One * unit;
        Root.Visible = true;
        _age = 0f;
        _impact.Fire(Vector2.Zero, Vector2.Up, 3f, 180f);
        foreach (CpuParticles2D burst in new[] { _fireBack, _fire, _debris })
        {
            burst.Position = Vector2.Zero;
            burst.Restart();
            burst.Emitting = true;
        }
    }

    public void Update(float delta)
    {
        if (_age < 0f)
        {
            return;
        }

        _age += delta;
        _impact.Update(delta);
        _flash.Visible = _age < 0.32f;
        if (_flash.Visible)
        {
            float burst = _age / 0.32f;
            _flash.Scale = Vector2.One * Mathf.Lerp(14f, 75f, MoveCurve.Shape(burst, Ease.Out));
            _flash.Modulate = new Color(_palette.Hot, Glare * (1f - burst * burst));
        }

        _ring.Visible = _age < 0.5f;
        if (_ring.Visible)
        {
            float wave = _age / 0.5f;
            _ring.Scale = Vector2.One * Mathf.Lerp(5f, 60f, MoveCurve.Shape(wave, Ease.Out));
            _ring.Modulate = new Color(_palette.Mid, 0.9f * (1f - wave));
        }

        if (_age > 1.4f)
        {
            Hide();
        }
    }

    public void Hide()
    {
        _age = -1f;
        Root.Visible = false;
        _impact.Hide();
    }
}
