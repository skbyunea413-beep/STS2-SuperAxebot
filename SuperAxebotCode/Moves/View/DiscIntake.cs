using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// Taking a boss's disc, for the "weapon get" show: the Axebot throws its arms wide and the belly grate bangs
/// open; something is put in (the show flies the disc to <see cref="MouthGlobal"/> by <see cref="TakeTime"/>);
/// the grate slams on it, the Axebot hugs itself and shudders harder and harder as the furnace takes it, and
/// then the new power is through it all at once: arms flung out, head back, a burst of light
/// (<see cref="SurgeTime"/>, when the show changes its colours). It holds that, trembling, and stands down.
/// </summary>
public sealed class DiscIntake : IAxebotMove
{
    /// <summary>Seconds from the start until whatever is fed to the furnace must be in its mouth.</summary>
    public const float TakeTime = 0.7f;

    /// <summary>Seconds from the start until the new power bursts out.</summary>
    public const float SurgeTime = 1.56f;

    /// <summary>Seconds until the Axebot is back in its idle stance.</summary>
    public const float Length = 3.1f;

    private const float Open = 0.16f;
    private const float Slam = 0.8f;
    private const float Rest = 2.45f; // the pose is let go

    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Body =
    [
        ("cog", BonePuppet.Channel.Y, new MoveCurve(
            new Key(0f, 0f), new Key(0.2f, 70f, Ease.Out), new Key(0.76f, 60f),
            new Key(0.86f, -90f, Ease.Out), new Key(1.46f, -175f), new Key(1.56f, -190f, Ease.Linear),
            new Key(1.66f, 150f, Ease.Out), new Key(1.85f, 112f), new Key(Rest, 100f), new Key(Length, 0f))),
        ("cog", BonePuppet.Channel.X, new MoveCurve(
            new Key(0f, 0f), new Key(0.2f, 60f, Ease.Out), new Key(0.76f, 70f),
            new Key(0.84f, -70f, Ease.Out), new Key(1.56f, -50f), new Key(1.68f, 40f, Ease.Out),
            new Key(Rest, 30f), new Key(Length, 0f))),
        ("body", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.2f, -14f, Ease.Back), new Key(0.76f, -12f),
            new Key(0.86f, 12f, Ease.Out), new Key(1.5f, 18f), new Key(1.56f, 20f, Ease.Linear),
            new Key(1.67f, -17f, Ease.Back), new Key(Rest, -13f), new Key(Length, 0f))),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.22f, 8f, Ease.Out), new Key(0.76f, 12f),
            new Key(0.88f, 14f, Ease.Out), new Key(1.56f, 16f), new Key(1.7f, -26f, Ease.Back),
            new Key(Rest, -21f), new Key(Length, 0f))),
        // The axe arm, nearest the viewer.
        ("arm_upper_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.2f, 150f, Ease.Out), new Key(0.76f, 142f),
            new Key(0.9f, -20f, Ease.Out), new Key(1.56f, -24f), new Key(1.67f, 212f, Ease.Out),
            new Key(1.86f, 198f), new Key(Rest, 190f), new Key(Length, 0f))),
        ("arm_lower_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.24f, 40f, Ease.Back), new Key(0.76f, 34f),
            new Key(0.92f, -34f, Ease.Out), new Key(1.56f, -38f), new Key(1.72f, 58f, Ease.Back),
            new Key(Rest, 44f), new Key(Length, 0f))),
        ("axe", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(1.56f, 0f), new Key(1.74f, 36f, Ease.Back), new Key(Rest, 28f), new Key(Length, 0f))),
        // The hammer arm, on the far side.
        ("arm_upper_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.2f, -44f, Ease.Out), new Key(0.76f, -40f),
            new Key(0.9f, -14f, Ease.Out), new Key(1.56f, -17f), new Key(1.67f, -64f, Ease.Out),
            new Key(Rest, -54f), new Key(Length, 0f))),
        ("arm_lower_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.24f, 50f, Ease.Back), new Key(0.76f, 44f),
            new Key(0.92f, -26f, Ease.Out), new Key(1.56f, -30f), new Key(1.72f, 70f, Ease.Back),
            new Key(Rest, 58f), new Key(Length, 0f)))
    ];

    private static readonly MoveCurve Door = new(
        new Key(0.12f, 0f), new Key(0.22f, 1f, Ease.Back), new Key(0.74f, 0.97f), new Key(Slam, 0f, Ease.In));

    private static readonly MoveCurve Fire = new(
        new Key(0f, 0.35f), new Key(0.2f, 0.85f, Ease.Out), new Key(0.7f, 1.2f), new Key(Slam, 0.5f), new Key(Length, 0.3f));

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly FurnaceHatch _hatch;
    private readonly (int Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] _tracks;
    private readonly int _cog;
    private readonly int _body;
    private readonly int _armR;
    private readonly int _armL;

    private readonly Node2D _fx = new() { Visible = false };
    private readonly Sprite2D _flash;
    private readonly Sprite2D _ring;
    private readonly Sprite2D _glow;
    private readonly CpuParticles2D _sparks;
    private readonly CpuParticles2D _motes;

    private FurnacePalette _palette = FurnacePalette.From(FurnacePalette.FactoryGlow);
    private float _time = -1f;
    private float _last;

    /// <summary>"open", "slam", "surge", "end".</summary>
    public event Action<string>? Beat;

    public bool Playing => _time >= 0f;

    /// <summary>The middle of the furnace mouth, in screen (canvas) coordinates.</summary>
    public Vector2 MouthGlobal => _sprite.GetGlobalTransform() * _hatch.MouthPosition;

    public DiscIntake(Node2D sprite, BonePuppet puppet, FurnaceHatch hatch, MoveArt art)
    {
        _sprite = sprite;
        _puppet = puppet;
        _hatch = hatch;
        _tracks = Body.Select(track => (puppet.Bone(track.Bone), track.Channel, track.Curve)).ToArray();
        _cog = puppet.Bone("cog");
        _body = puppet.Bone("body");
        _armR = puppet.Bone("arm_upper_r");
        _armL = puppet.Bone("arm_upper_l");

        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _glow = new Sprite2D { Texture = art.Soft, Material = add };
        _flash = new Sprite2D { Texture = art.Soft, Material = add, Visible = false };
        _ring = new Sprite2D { Texture = art.Ring, Material = add, Visible = false };
        // Thrown out all round as the power comes through.
        _sparks = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Explosiveness = 0.95f, Amount = 48, Lifetime = 0.5f, LocalCoords = true,
            Texture = art.Streak, ParticleFlagAlignY = true, Spread = 180f, Gravity = new Vector2(0f, 2500f),
            InitialVelocityMin = 4000f, InitialVelocityMax = 13000f, DampingMin = 9000f, DampingMax = 9000f,
            ScaleAmountMin = 2.4f, ScaleAmountMax = 5.5f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0f)), Material = add
        };
        // And drifting up off it for as long as the pose is held.
        _motes = new CpuParticles2D
        {
            Emitting = false, Amount = 30, Lifetime = 0.9f, LocalCoords = true, Texture = art.Lump,
            Direction = Vector2.Up, Spread = 25f, Gravity = new Vector2(0f, -2600f),
            InitialVelocityMin = 500f, InitialVelocityMax = 2200f,
            ScaleAmountMin = 0.35f, ScaleAmountMax = 1f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0f)),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle, EmissionRectExtents = new Vector2(900f, 1100f),
            Material = add
        };
        foreach (Node2D node in new Node2D[] { _glow, _motes, _ring, _flash, _sparks })
        {
            _fx.AddChild(node);
        }

        sprite.AddChild(_fx);
        SetColours(_palette);
    }

    public void SetColours(FurnacePalette palette)
    {
        _palette = palette;
        _sparks.ColorRamp = new Gradient { Offsets = [0f, 0.5f, 1f], Colors = [palette.Hot, palette.Mid, new Color(palette.Deep, 0f)] };
        _motes.ColorRamp = new Gradient { Offsets = [0f, 0.6f, 1f], Colors = [palette.Hot, palette.Mid, new Color(palette.Deep, 0f)] };
    }

    public void Start()
    {
        Stop();
        _time = 0f;
        _last = -1f;
        _fx.Visible = true;
        _flash.Visible = false;
        _ring.Visible = false;
        _hatch.Warm(false);
        _hatch.Engage(true);
    }

    public void Stop()
    {
        if (!Playing)
        {
            return;
        }

        _time = -1f;
        _puppet.Clear();
        _hatch.SetOpen(0f);
        _hatch.Engage(false);
        _fx.Visible = false;
        _sparks.Emitting = false;
        _motes.Emitting = false;
    }

    public void Pose(float delta)
    {
        if (!Playing)
        {
            return;
        }

        _last = _time;
        _time += delta;
        if (_time >= Length)
        {
            Beat?.Invoke("end");
            Stop();
            return;
        }

        float t = _time;
        foreach ((int bone, BonePuppet.Channel channel, MoveCurve curve) in _tracks)
        {
            _puppet.Set(bone, channel, curve.At(t));
        }

        // The furnace taking it: the whole machine shudders harder and harder until the power is through.
        float pressure = MoveKit.Window(t, Slam + 0.06f, SurgeTime, 0.6f, 0.03f);
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 108f) * 22f * pressure);
        _puppet.Add(_cog, BonePuppet.Channel.Y, Mathf.Sin(t * 97f + 2f) * 10f * pressure);
        _puppet.Add(_body, BonePuppet.Channel.Rotation, Mathf.Sin(t * 91f + 1f) * 1.6f * pressure);

        // Held, trembling with it.
        float held = MoveKit.Window(t, SurgeTime + 0.1f, Rest + 0.2f, 0.05f, 0.3f);
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 83f) * 7f * held);
        _puppet.Add(_armR, BonePuppet.Channel.Rotation, Mathf.Sin(t * 47f) * 2.2f * held);
        _puppet.Add(_armL, BonePuppet.Channel.Rotation, Mathf.Sin(t * 44f + 2f) * 2f * held);

        _hatch.SetOpen(Door.At(t));
        _hatch.SetFire(Fire.At(t), t);

        foreach ((float at, string beat) in new[] { (Open, "open"), (Slam, "slam"), (SurgeTime, "surge") })
        {
            if (_last < at && t >= at)
            {
                Beat?.Invoke(beat);
            }
        }
    }

    public void Draw()
    {
        if (!Playing)
        {
            return;
        }

        float t = _time;
        Vector2 chest = _hatch.MouthPosition + new Vector2(260f, -150f);
        if (_last < SurgeTime && t >= SurgeTime)
        {
            _sparks.Position = chest;
            _sparks.Restart();
            _sparks.Emitting = true;
        }

        _motes.Position = chest + new Vector2(0f, 300f);
        _motes.Emitting = t >= SurgeTime && t < Rest;

        // The light it stands in while the power is on it.
        float lit = MoveKit.Window(t, SurgeTime, Rest + 0.3f, 0.05f, 0.4f);
        _glow.Position = chest;
        _glow.Scale = Vector2.One * (30f + 3f * Mathf.Sin(t * 30f));
        _glow.Modulate = new Color(_palette.Mid, 0.42f * lit);

        float burst = (t - SurgeTime) / 0.2f;
        _flash.Visible = burst is >= 0f and < 1f;
        if (_flash.Visible)
        {
            _flash.Position = chest;
            _flash.Scale = Vector2.One * Mathf.Lerp(10f, 46f, MoveCurve.Shape(burst, Ease.Out));
            _flash.Modulate = new Color(_palette.Mid.Lerp(_palette.Hot, 0.4f), 0.9f * (1f - burst * burst));
        }

        float wave = (t - SurgeTime) / 0.45f;
        _ring.Visible = wave is >= 0f and < 1f;
        if (_ring.Visible)
        {
            _ring.Position = chest;
            _ring.Scale = Vector2.One * Mathf.Lerp(3f, 30f, MoveCurve.Shape(wave, Ease.Out));
            _ring.Modulate = new Color(_palette.Mid, 0.85f * (1f - wave));
        }
    }
}
