using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 대 분 화! (the Ancient 대분화): the Axebot folds itself over its belly while the furnace charges, light
/// streaming in to the grate; the grate bangs open on a ball of fire; then both arms are thrown wide and a beam
/// as thick as the Axebot is tall goes clean across the screen, through every enemy at once, for a whole second.
/// The Axebot is driven back on its heels by it; the enemies are blown back along it and hang there, fluttering,
/// dark shapes in the light with the beam breaking round them, until it stops. Then the beam thins to a thread
/// and is gone, and the grate slams on the smoke.
///
/// It is always in the Axebot's own colours: whatever boss discs are in the furnace change what the card does,
/// not this.
///
/// Built like <see cref="GreatEruption"/>: the body through <see cref="BonePuppet"/>, the grate through
/// <see cref="FurnaceHatch"/>, the effects from plain engine nodes in the sprite's own space. The beam is one
/// flat picture painted by a shader: hard bands of colour, saw-toothed edges that run outward, a lattice of
/// light crossing over it, darts down its middle.
/// </summary>
public sealed class GrandEruption : IAxebotMove
{
    /// <summary>Seconds from the start to the beam reaching the enemies: when damage should land.</summary>
    public const float HitTime = 0.76f;

    /// <summary>Seconds from the start to the beam stopping.</summary>
    public const float CutTime = Cut;

    /// <summary>Seconds from the start to the beam being gone altogether: another can start from here.</summary>
    public const float GoneTime = Cut + Thins;

    /// <summary>Seconds until the Axebot is back in its idle stance.</summary>
    public const float Length = 2.5f;

    /// <summary>A second one straight after a first starts this far into its build-up.</summary>
    public const float AgainFrom = 0.22f;

    // The beats, in seconds.
    private const float Open = 0.5f; // the grate goes: a ball of fire in the mouth
    private const float Fire = 0.66f; // the beam
    private const float Reach = 0.09f; // its front is across the screen in this long
    private const float Cut = 1.62f; // it starts to thin
    private const float Thins = 0.16f; // ...and is gone in this long
    private const float Slam = 1.92f;
    private const float CarryFor = 0.14f;

    // Sizes, in rig units (the rig stands about 2800 tall).
    private const float Girth = 2300f; // the beam from edge to edge
    private const float Far = 15000f; // how long it is, at least
    private const float Blown = 1500f; // how far an enemy is blown back along it
    private const int Wakes = 5; // how many enemies at most have the beam breaking round them
    private const float Recoil = 250f; // how far the Axebot is driven back

    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Body =
    [
        // Down over the belly (to 0.46), up and open (0.6 to 0.72), braced against the beam and pushed back
        // (to 1.62), sagging, the jolt of the grate (1.92), up again.
        ("cog", BonePuppet.Channel.Y, new MoveCurve(
            new Key(0f, 0f), new Key(0.36f, -190f, Ease.Out), new Key(0.6f, -215f, Ease.Linear),
            new Key(0.72f, 120f, Ease.Out), new Key(0.9f, 70f), new Key(1.62f, 52f),
            new Key(1.86f, -50f), new Key(1.95f, -86f, Ease.Out), new Key(2.5f, 0f))),
        ("cog", BonePuppet.Channel.X, new MoveCurve(
            new Key(0f, 0f), new Key(0.6f, -70f, Ease.Out), new Key(0.72f, 120f, Ease.Out),
            new Key(0.95f, Recoil, Ease.Out), new Key(1.62f, Recoil + 130f, Ease.Linear), new Key(1.95f, 70f),
            new Key(2.5f, 0f))),
        ("body", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.36f, 17f, Ease.Out), new Key(0.6f, 20f, Ease.Linear),
            new Key(0.72f, -27f, Ease.Back), new Key(0.9f, -23f), new Key(1.62f, -20f),
            new Key(1.86f, 6f), new Key(1.96f, 10f, Ease.Out), new Key(2.5f, 0f))),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.36f, 12f, Ease.Out), new Key(0.61f, 15f, Ease.Linear),
            new Key(0.75f, -27f, Ease.Back), new Key(0.94f, -20f), new Key(1.62f, -16f),
            new Key(1.9f, 7f), new Key(1.99f, 12f, Ease.Out), new Key(2.5f, 0f))),
        ("arm_upper_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.36f, -22f, Ease.Out), new Key(0.6f, -26f, Ease.Linear),
            new Key(0.72f, 212f, Ease.Out), new Key(0.9f, 200f), new Key(1.62f, 190f),
            new Key(1.94f, 70f, Ease.In), new Key(2.5f, 0f, Ease.Out))),
        ("arm_lower_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.36f, -34f, Ease.Out), new Key(0.61f, -40f, Ease.Linear),
            new Key(0.76f, 56f, Ease.Back), new Key(0.94f, 44f), new Key(1.62f, 38f),
            new Key(1.98f, 30f), new Key(2.5f, 0f))),
        ("axe", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0.61f, 0f), new Key(0.8f, 36f, Ease.Back), new Key(1.62f, 28f), new Key(2.5f, 0f))),
        ("arm_upper_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.36f, -17f, Ease.Out), new Key(0.6f, -20f, Ease.Linear),
            new Key(0.72f, -64f, Ease.Out), new Key(0.9f, -56f), new Key(1.62f, -50f),
            new Key(1.96f, -18f), new Key(2.5f, 0f))),
        ("arm_lower_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.36f, -28f, Ease.Out), new Key(0.61f, -32f, Ease.Linear),
            new Key(0.76f, 70f, Ease.Back), new Key(0.94f, 60f), new Key(1.62f, 56f),
            new Key(2f, 20f), new Key(2.5f, 0f)))
    ];

    private static readonly MoveCurve Door = new(
        new Key(0.46f, 0f), new Key(0.54f, 1f, Ease.Back), new Key(1.83f, 0.96f), new Key(1.92f, 0f, Ease.In));

    private static readonly MoveCurve Furnace = new(
        new Key(0f, 0.35f), new Key(0.46f, 1.1f, Ease.In), new Key(0.66f, 1.6f, Ease.Out), new Key(1.6f, 1.5f),
        new Key(1.8f, 0.55f), new Key(2.5f, 0.3f));

    private static readonly MoveCurve Glow = new(
        new Key(0f, 0f), new Key(0.46f, 0.55f, Ease.In), new Key(0.68f, 1f, Ease.Out), new Key(1.62f, 0.9f),
        new Key(1.92f, 0.3f), new Key(2.3f, 0f));

    private const string BeamPaint = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform vec4 hot : source_color = vec4(1.0);
        uniform vec4 mid : source_color = vec4(1.0, 0.6, 0.2, 1.0);
        uniform vec4 deep : source_color = vec4(0.7, 0.3, 0.1, 1.0);
        // How much of the way its front has got, 0..1; how thick it is, 0..1; a clock; how many times as long
        // as it is thick.
        uniform float front = 0.0;
        uniform float girth = 1.0;
        uniform float flow = 0.0;
        uniform float shape = 6.0;

        float saw(float x) {
            return abs(fract(x) - 0.5) * 2.0;
        }

        void fragment() {
            float side = UV.y * 2.0 - 1.0;
            float v = abs(side);
            // Along it, counted in its own thicknesses.
            float x = UV.x * shape;
            float edge = step(0.0, side);
            // Narrow where it leaves the furnace, full within one thickness.
            float flare = mix(0.36, 1.0, smoothstep(0.0, 0.85, x));
            // Its edges are teeth, big ones and small ones, running outward, each edge on its own.
            float n = texture(TEXTURE, vec2(x * 0.3 - flow * 1.4, 0.2 + edge * 0.4)).r;
            float width = flare * girth * (0.74 + 0.13 * saw(x * 1.5 - flow * 5.0 + edge * 0.37)
                + 0.06 * saw(x * 4.3 - flow * 9.0 + edge * 0.61) + 0.14 * (n - 0.5));
            // A wedge in front.
            width *= clamp((front - UV.x) * shape / 0.8, 0.0, 1.0);
            if (v > width || width < 0.01) {
                discard;
            }

            float across = v / width;
            // Hard bands; where one meets the next is saw-toothed too.
            float zig = (saw(x * 2.1 - flow * 7.0 + edge * 0.5) - 0.5) * 0.13;
            vec3 colour = across < 0.36 + zig ? hot.rgb : across < 0.68 + zig * 0.8 ? mid.rgb : deep.rgb;
            // Two lines of light crossing over and over down its length: a lattice.
            float weave = (saw(x * 0.8 - flow * 3.6) * 2.0 - 1.0) * 0.8;
            float lattice = step(min(abs(side / width - weave), abs(side / width + weave)), 0.075);
            colour = lattice > 0.5 && across > 0.36 + zig ? hot.rgb : colour;
            // Darts down the middle, points first.
            float dart = fract(x * 1.1 - flow * 10.0 + across * 1.3);
            colour = across < 0.3 + zig && dart < 0.13 ? mid.rgb : colour;
            // Streaks in the body of it.
            float streak = texture(TEXTURE, vec2(x * 0.22 - flow * 2.6, side * 1.3 + 0.5)).r;
            colour = across > 0.4 && across < 0.9 && streak > 0.72 ? mix(colour, hot.rgb, 0.55) : colour;
            COLOR = vec4(colour, COLOR.a);
        }
        """;

    private static readonly StringName FrontName = "front";
    private static readonly StringName GirthName = "girth";
    private static readonly StringName FlowName = "flow";
    private static readonly StringName ShapeName = "shape";

    private sealed class Victim
    {
        public required Node2D Node;
        public Transform2D Home;
        public int Z;
        public Color Tint;
        public int Target;
        public float Phase;
        public bool Held;
    }

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly FurnaceHatch _hatch;
    private readonly (int Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] _tracks;
    private readonly float[] _carried;
    private readonly int _cog;
    private readonly int _body;
    private readonly int _armR;
    private readonly int _forearmR;
    private readonly int _armL;
    private readonly int _forearmL;

    private readonly Node2D _fx = new();
    private readonly Sprite2D _beam;
    private readonly ShaderMaterial _beamPaint;
    private readonly Sprite2D _halo;
    private readonly Sprite2D _glow;
    private readonly Sprite2D _ball;
    private readonly Sprite2D _ballCore;
    private readonly Sprite2D _flash;
    private readonly Sprite2D[] _rings;
    private readonly CpuParticles2D _gather;
    private readonly CpuParticles2D _froth;
    private readonly CpuParticles2D _darts;
    private readonly CpuParticles2D _sparks;
    private readonly CpuParticles2D _steam;
    private readonly Node2D _over = new() { ZIndex = 2 };
    private readonly CpuParticles2D[] _wakes = new CpuParticles2D[Wakes];
    private readonly List<Vector2> _shifts = [];
    private readonly InkBlots _bursts;
    private readonly RandomNumberGenerator _random = new();
    private readonly List<Victim> _victims = [];
    private readonly List<Vector2> _targets = [];
    private readonly Vector2 _picture;

    private FurnacePalette _palette;
    private BlotLook _burst;
    private float _time = -1f;
    private float _last;
    private float _carryFrom = -1f;
    private Vector2 _along = Vector2.Left;
    private float _length = Far;
    private float _nextBurst;
    private float _blown;
    private float _blownBefore;
    private bool _aimed;
    private int _warm = 3;

    /// <summary>The beats of the move as they pass: "open", "fire", "hit", "cut", "slam", "end".</summary>
    public event Action<string>? Beat;

    public bool Playing => _time >= 0f;

    /// <summary>Seconds into the move; negative when it is not running.</summary>
    public float Clock => _time;

    public GrandEruption(Node2D sprite, BonePuppet puppet, FurnaceHatch hatch, MoveArt art)
    {
        _sprite = sprite;
        _puppet = puppet;
        _hatch = hatch;
        _tracks = Body.Select(track => (puppet.Bone(track.Bone), track.Channel, track.Curve)).ToArray();
        _carried = new float[_tracks.Length];
        _cog = puppet.Bone("cog");
        _body = puppet.Bone("body");
        _armR = puppet.Bone("arm_upper_r");
        _forearmR = puppet.Bone("arm_lower_r");
        _armL = puppet.Bone("arm_upper_l");
        _forearmL = puppet.Bone("arm_lower_l");
        _random.Randomize();
        _picture = art.Noise.GetSize();

        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _glow = new Sprite2D { Texture = art.Soft, Material = add };
        // The light the beam throws round itself: one soft picture stretched along it.
        _halo = new Sprite2D { Texture = art.Soft, Material = add };

        _beamPaint = new ShaderMaterial { Shader = new Shader { Code = BeamPaint } };
        _beam = new Sprite2D
        {
            Texture = art.Noise, TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled, Material = _beamPaint,
            // Its near end, in the middle of its thickness, at the node's own spot.
            Centered = false, Offset = new Vector2(0f, -_picture.Y * 0.5f)
        };

        // The ball of fire in the mouth: what the beam comes out of, and what hides its end there.
        _ball = new Sprite2D { Texture = art.Lump };
        _ballCore = new Sprite2D { Texture = art.Lump };
        _flash = new Sprite2D { Texture = art.Soft, Material = add, Visible = false };
        _rings = [new Sprite2D { Texture = art.Ring, Material = add, Visible = false },
            new Sprite2D { Texture = art.Ring, Material = add, Visible = false },
            new Sprite2D { Texture = art.Ring, Material = add, Visible = false }];

        // Light streaming in to the grate while it charges.
        _gather = new CpuParticles2D
        {
            Emitting = false, Amount = 46, Lifetime = 0.3f, LocalCoords = true, Texture = art.Streak,
            ParticleFlagAlignY = true, Spread = 180f, Gravity = Vector2.Zero,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.SphereSurface, EmissionSphereRadius = 1900f,
            RadialAccelMin = -52000f, RadialAccelMax = -38000f,
            ScaleAmountMin = 2.4f, ScaleAmountMax = 5f, ScaleAmountCurve = MoveKit.Shape((0f, 0.2f), (0.5f, 1f), (1f, 0.5f)),
            Material = add
        };
        // Spray all round the mouth while the beam comes.
        _froth = new CpuParticles2D
        {
            Emitting = false, Amount = 70, Lifetime = 0.28f, LocalCoords = true, Texture = art.Drop,
            ParticleFlagAlignY = true, Spread = 82f, Gravity = Vector2.Zero,
            InitialVelocityMin = 2600f, InitialVelocityMax = 9500f, DampingMin = 5000f, DampingMax = 9000f,
            ScaleAmountMin = 2.4f, ScaleAmountMax = 6.4f, ScaleAmountCurve = MoveKit.Shape((0f, 0.7f), (0.25f, 1f), (1f, 0.1f)),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 420f
        };
        // Splinters of light torn off the beam's edges and carried along with it.
        _darts = new CpuParticles2D
        {
            Emitting = false, Amount = 64, Lifetime = 0.34f, LocalCoords = true, Texture = art.Streak,
            ParticleFlagAlignY = true, Spread = 7f, Gravity = Vector2.Zero,
            InitialVelocityMin = 16000f, InitialVelocityMax = 34000f,
            ScaleAmountMin = 3.4f, ScaleAmountMax = 8f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0.2f)),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle, Material = add
        };
        // The first spit as the beam goes.
        _sparks = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Explosiveness = 0.95f, Amount = 60, Lifetime = 0.42f, LocalCoords = true,
            Texture = art.Streak, ParticleFlagAlignY = true, Spread = 80f, Gravity = new Vector2(0f, 4000f),
            InitialVelocityMin = 5000f, InitialVelocityMax = 17000f, DampingMin = 11000f, DampingMax = 11000f,
            ScaleAmountMin = 2.6f, ScaleAmountMax = 6f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0f)), Material = add
        };
        _steam = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Explosiveness = 0.5f, Amount = 16, Lifetime = 1f, LocalCoords = true,
            Texture = art.Soft, Direction = new Vector2(-0.5f, -1f).Normalized(), Spread = 40f,
            Gravity = new Vector2(0f, -900f), InitialVelocityMin = 500f, InitialVelocityMax = 1900f, DampingMin = 1200f, DampingMax = 1200f,
            ScaleAmountMin = 2.2f, ScaleAmountMax = 5f, ScaleAmountCurve = MoveKit.Shape((0f, 0.4f), (0.3f, 0.85f), (1f, 1f)),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.2f, 1f],
                Colors = [new Color(1f, 1f, 1f, 0f), new Color(0.72f, 0.68f, 0.66f, 0.24f), new Color(0.6f, 0.58f, 0.57f, 0f)]
            }
        };

        foreach (Node2D node in new Node2D[] { _glow, _halo, _steam, _gather, _beam, _darts, _froth, _ball, _ballCore, _sparks, _flash })
        {
            _fx.AddChild(node);
        }

        foreach (Sprite2D ring in _rings)
        {
            _fx.AddChild(ring);
        }

        _fx.Visible = false;
        sprite.AddChild(_fx);
        // The beam breaking round each enemy: light thrown off it downstream, over the enemy (which is itself
        // raised over the beam while the beam is on it).
        for (int i = 0; i < Wakes; i++)
        {
            _wakes[i] = new CpuParticles2D
            {
                Emitting = false, Amount = 22, Lifetime = 0.24f, LocalCoords = true, Texture = art.Streak,
                ParticleFlagAlignY = true, Spread = 44f, Gravity = Vector2.Zero,
                InitialVelocityMin = 7000f, InitialVelocityMax = 18000f,
                ScaleAmountMin = 3f, ScaleAmountMax = 7.5f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0.1f)),
                EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 520f, Material = add
            };
            _over.AddChild(_wakes[i]);
        }

        sprite.AddChild(_over);
        // What bursts off each enemy as the beam reaches it: over the enemy, gone at once.
        _bursts = new InkBlots(art, 12) { Root = { ZIndex = 2 } };
        sprite.AddChild(_bursts.Root);
        SetColours(FurnacePalette.From(FurnacePalette.FactoryGlow));
    }

    public void SetColours(FurnacePalette palette)
    {
        _palette = palette;
        // Bright, but still the Axebot's colour: never bleached to white.
        Color core = palette.Mid.Lerp(palette.Hot, 0.72f);
        _beamPaint.SetShaderParameter("hot", core);
        _beamPaint.SetShaderParameter("mid", palette.Mid);
        _beamPaint.SetShaderParameter("deep", palette.Deep);
        _burst = new BlotLook(palette.Deep, palette.Mid, core, core);
        _ball.Modulate = palette.Mid;
        _ballCore.Modulate = core;
        Gradient hotToGone = new() { Offsets = [0f, 0.5f, 1f], Colors = [core, palette.Mid, new Color(palette.Deep, 0f)] };
        _gather.ColorRamp = new Gradient { Offsets = [0f, 0.3f, 1f], Colors = [new Color(palette.Mid, 0f), palette.Mid, core] };
        _froth.ColorRamp = new Gradient { Offsets = [0f, 0.4f, 0.9f, 1f], Colors = [core, palette.Mid, palette.Deep, new Color(palette.Deep, 0f)] };
        _darts.ColorRamp = hotToGone;
        _sparks.ColorRamp = hotToGone;
        foreach (CpuParticles2D wake in _wakes)
        {
            wake.ColorRamp = hotToGone;
        }

        if (Playing)
        {
            _hatch.SetColours(palette);
        }
    }

    /// <summary>Starts the move from the top. If it is still running (a second one straight after a first),
    /// the body goes from the pose it is in into a build-up already under way, <see cref="AgainFrom"/> seconds
    /// in: <see cref="HitTime"/> and the rest then come that much sooner. The enemies are not put back in
    /// between: they sink part of the way home and are blown back again from there.</summary>
    /// <param name="targets">The middles of the enemies, in screen (canvas) coordinates. The beam is pointed
    /// at the middle of them all; none points it straight ahead.</param>
    /// <param name="victims">The enemies' bodies: blown back along the beam while it lasts, then put back
    /// where they were.</param>
    public void Start(IReadOnlyList<Vector2>? targets, IReadOnlyList<Node2D?>? victims = null)
    {
        bool carry = Playing;
        float blown = carry ? _blown : 0f;
        if (carry)
        {
            for (int i = 0; i < _tracks.Length; i++)
            {
                _carried[i] = _tracks[i].Curve.At(_time);
            }
        }

        Stop();
        _targets.Clear();
        _targets.AddRange(targets ?? []);
        _shifts.Clear();
        _shifts.AddRange(_targets.Select(_ => Vector2.Zero));
        for (int i = 0; i < (victims?.Count ?? 0); i++)
        {
            if (victims![i] is { } victim && GodotObject.IsInstanceValid(victim))
            {
                _victims.Add(new Victim
                {
                    Node = victim, Home = victim.GlobalTransform, Z = victim.ZIndex, Tint = victim.Modulate, Target = i,
                    Phase = _random.Randf() * 6f
                });
            }
        }

        _time = carry ? AgainFrom : 0f;
        _carryFrom = carry ? AgainFrom : -1f;
        _blownBefore = blown;
        _blown = blown;
        _last = -1f;
        _aimed = false;
        _nextBurst = HitTime;
        _warm = 0;
        _fx.Visible = true;
        _fx.Modulate = Colors.White;
        _flash.Visible = false;
        _hatch.SetColours(_palette);
        _hatch.Warm(false);
        _hatch.Engage(true);
        if (carry)
        {
            // Stopping put the enemies back where they stand: out again at once, to where they were.
            Blow(_time, _sprite.GetGlobalTransform().BasisXform(_along));
        }
    }

    /// <summary>Cuts the move short and puts everything back.</summary>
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
        foreach (CpuParticles2D particles in new[] { _gather, _froth, _darts, _sparks, _steam }.Concat(_wakes))
        {
            particles.Emitting = false;
        }

        foreach (Victim victim in _victims)
        {
            if (victim.Held && GodotObject.IsInstanceValid(victim.Node))
            {
                victim.Node.GlobalTransform = victim.Home;
                victim.Node.ZIndex = victim.Z;
                victim.Node.Modulate = victim.Tint;
            }
        }

        _victims.Clear();
    }

    public void Pose(float delta)
    {
        if (!Playing)
        {
            WarmUp();
            return;
        }

        _last = _time;
        _time += delta;
        if (_time >= Length)
        {
            Tell("end");
            Stop();
            return;
        }

        float t = _time;
        float own = _carryFrom < 0f ? 1f : MoveCurve.Shape(Mathf.Clamp((t - _carryFrom) / CarryFor, 0f, 1f), Ease.InOut);
        for (int i = 0; i < _tracks.Length; i++)
        {
            (int bone, BonePuppet.Channel channel, MoveCurve curve) = _tracks[i];
            _puppet.Set(bone, channel, own >= 1f ? curve.At(t) : Mathf.Lerp(_carried[i], curve.At(t), own));
        }

        // Charging: the whole machine shudders harder and harder until the beam goes.
        float pressure = MoveKit.Window(t, 0.06f, Fire, 0.4f, 0.05f);
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 108f) * 20f * pressure);
        _puppet.Add(_body, BonePuppet.Channel.Rotation, Mathf.Sin(t * 91f + 1f) * 1.4f * pressure);

        // The beam: it is all the Axebot can do to stand against it. A hard buzz through everything, the
        // thrown arms flapping.
        float kick = MoveKit.Window(t, Fire, Cut + 0.05f, 0.03f, 0.2f);
        _puppet.Add(_cog, BonePuppet.Channel.X, (Mathf.Sin(t * 139f) * 19f + Mathf.Sin(t * 61f) * 13f) * kick);
        _puppet.Add(_cog, BonePuppet.Channel.Y, Mathf.Sin(t * 117f + 2f) * 13f * kick);
        _puppet.Add(_body, BonePuppet.Channel.Rotation, Mathf.Sin(t * 83f) * 1.3f * kick);
        _puppet.Add(_armR, BonePuppet.Channel.Rotation, Mathf.Sin(t * 47f) * 4.5f * kick);
        _puppet.Add(_forearmR, BonePuppet.Channel.Rotation, Mathf.Sin(t * 53f + 1f) * 7f * kick);
        _puppet.Add(_armL, BonePuppet.Channel.Rotation, Mathf.Sin(t * 44f + 2f) * 4f * kick);
        _puppet.Add(_forearmL, BonePuppet.Channel.Rotation, Mathf.Sin(t * 57f) * 7f * kick);

        float chatter = pressure * 0.05f * (0.5f + 0.5f * Mathf.Sin(t * 120f));
        _hatch.SetOpen(Mathf.Max(Door.At(t), t < Open ? chatter : 0f));
        _hatch.SetFire(Furnace.At(t), t);

        foreach ((float moment, string beat) in new[] { (Open, "open"), (Fire, "fire"), (HitTime, "hit"), (Cut, "cut"), (Slam, "slam") })
        {
            if (Crossed(moment))
            {
                Tell(beat);
            }
        }
    }

    public void Draw()
    {
        _bursts.Update((float)_sprite.GetProcessDeltaTime());
        if (!Playing)
        {
            return;
        }

        float t = _time;
        FurnacePalette lit = _palette;
        Color core = lit.Mid.Lerp(lit.Hot, 0.72f);
        Vector2 mouth = _hatch.MouthPosition;
        Transform2D toSprite = _sprite.GetGlobalTransform().AffineInverse();

        // Where to: at the middle of all the enemies, and never far off level. Fixed once the beam is out.
        if (!_aimed || t < Fire)
        {
            _aimed = true;
            _along = Vector2.Left;
            _length = Far;
            if (_targets.Count > 0)
            {
                Vector2 middle = Vector2.Zero;
                float furthest = 0f;
                foreach (Vector2 target in _targets)
                {
                    Vector2 at = toSprite * target;
                    middle += at / _targets.Count;
                    furthest = Mathf.Max(furthest, (at - mouth).Length());
                }

                Vector2 to = middle - mouth;
                if (to.Length() > 1f)
                {
                    // The rig faces left: the beam goes that way, tipped up or down a little at most.
                    float tip = Mathf.Clamp(Mathf.Atan2(to.Y, Mathf.Abs(to.X)), -0.3f, 0.3f);
                    _along = new Vector2(-Mathf.Cos(tip), Mathf.Sin(tip));
                }

                _length = Mathf.Max(Far, furthest * 2.2f);
            }
        }

        Vector2 along = _along;
        Vector2 side = new(-along.Y, along.X);
        float fired = t - Fire;
        float front = Mathf.Clamp(fired / Reach, 0f, 1f);
        float thinned = Mathf.Clamp((t - Cut) / Thins, 0f, 1f);
        // It beats as it comes, and ends by thinning to nothing.
        float girth = (1f - thinned * thinned) * (0.94f + 0.06f * Mathf.Sin(t * 88f))
                      * (1f + 0.22f * Mathf.Exp(-Mathf.Max(0f, fired) * 9f));
        bool beaming = fired >= 0f && thinned < 1f;

        _beam.Visible = beaming;
        _beam.Position = mouth + along * 80f;
        _beam.Rotation = along.Angle();
        _beam.Scale = new Vector2(_length, Girth) / _picture;
        _beamPaint.SetShaderParameter(FrontName, front * 1.06f);
        _beamPaint.SetShaderParameter(GirthName, girth);
        _beamPaint.SetShaderParameter(FlowName, t);
        _beamPaint.SetShaderParameter(ShapeName, _length / Girth);

        _halo.Visible = beaming;
        _halo.Position = mouth + along * (_length * 0.5f * front);
        _halo.Rotation = along.Angle();
        _halo.Scale = new Vector2(_length * front * 1.1f, Girth * 2.1f * girth) / _halo.Texture.GetSize();
        _halo.Modulate = new Color(lit.Mid, 0.32f);

        // The ball in the mouth: there from the grate going until the beam is gone, swelling as it charges.
        float charged = MoveCurve.Shape(Mathf.Clamp((t - Open) / (Fire - Open), 0f, 1f), Ease.Out);
        float ball = t < Open ? 0f : t < Fire ? 0.5f * charged : (1f - thinned) * (1f + 0.3f * Mathf.Exp(-fired * 8f));
        float throb = 1f + 0.07f * Mathf.Sin(t * 70f);
        _ball.Visible = ball > 0.01f;
        _ballCore.Visible = _ball.Visible;
        _ball.Position = mouth + along * 150f;
        _ballCore.Position = _ball.Position;
        _ball.Scale = Vector2.One * (Girth * 0.62f * ball * throb / _ball.Texture.GetSize().X);
        _ballCore.Scale = _ball.Scale * 0.62f;

        _gather.Position = mouth + along * 100f;
        _gather.Emitting = t >= 0.1f && t < Fire - 0.08f;

        _froth.Position = mouth + along * 200f;
        _froth.Direction = along;
        _froth.Emitting = beaming && thinned < 0.6f;

        _darts.Position = mouth + along * (_length * 0.34f);
        _darts.Rotation = along.Angle();
        _darts.Direction = Vector2.Right;
        _darts.EmissionRectExtents = new Vector2(_length * 0.3f, Girth * 0.52f);
        _darts.Emitting = beaming && front >= 1f && thinned < 0.4f;

        _sparks.Position = mouth;
        _sparks.Direction = along;
        _steam.Position = mouth;
        if (Crossed(Fire))
        {
            _sparks.Restart();
            _sparks.Emitting = true;
        }

        if (Crossed(Slam))
        {
            _steam.Restart();
            _steam.Emitting = true;
        }

        // Light on the Axebot's own front.
        float glow = Glow.At(t) * (0.9f + 0.1f * Mathf.Sin(t * 70f));
        _glow.Position = mouth + along * 150f;
        _glow.Scale = Vector2.One * (16f + 7f * glow);
        _glow.Modulate = new Color(lit.Mid, 0.62f * glow);

        // The moment it goes: a burst at the mouth, and rings of air running out along it one after another.
        float burst = fired / 0.16f;
        _flash.Visible = burst is >= 0f and < 1f;
        if (_flash.Visible)
        {
            _flash.Position = mouth + along * 200f;
            _flash.Scale = Vector2.One * Mathf.Lerp(8f, 30f, MoveCurve.Shape(burst, Ease.Out));
            _flash.Modulate = new Color(lit.Mid.Lerp(core, 0.4f), 0.6f * (1f - burst * burst));
        }

        for (int i = 0; i < _rings.Length; i++)
        {
            float wave = (fired - i * 0.11f) / 0.34f;
            Sprite2D ring = _rings[i];
            ring.Visible = wave is >= 0f and < 1f;
            if (ring.Visible)
            {
                float grown = MoveCurve.Shape(wave, Ease.Out);
                ring.Position = mouth + along * Mathf.Lerp(200f, 3400f + i * 900f, grown);
                ring.Rotation = along.Angle();
                // Seen edge-on: tall and narrow.
                ring.Scale = new Vector2(0.3f, 1f) * Mathf.Lerp(5f, 20f + i * 3f, grown);
                ring.Modulate = new Color(core, 0.8f * (1f - wave));
            }
        }

        // Each enemy, as the beam reaches it: one burst off its near side, gone at once; a few small ones
        // after, while the beam is on it.
        if (Crossed(HitTime))
        {
            foreach (Vector2 target in _targets)
            {
                _bursts.Throw(toSprite * target - along * 350f, 880f, _burst, 0.2f);
            }
        }

        if (_targets.Count > 0 && t >= HitTime + 0.2f && t < Cut - 0.1f)
        {
            while (_nextBurst <= t)
            {
                int which = _random.RandiRange(0, _targets.Count - 1);
                Vector2 at = toSprite * (_targets[which] + _shifts[which]);
                Vector2 off = along * _random.RandfRange(-520f, -220f) + side * _random.RandfRange(-520f, 520f);
                _bursts.Throw(at + off, _random.RandfRange(560f, 880f), _burst, _random.RandfRange(0.24f, 0.32f));
                _nextBurst += 0.21f / Mathf.Max(1, Mathf.Min(_targets.Count, 3));
            }
        }

        for (int i = 0; i < Wakes; i++)
        {
            bool on = i < _targets.Count && t >= HitTime && thinned < 0.5f;
            _wakes[i].Emitting = on;
            if (on)
            {
                _wakes[i].Position = toSprite * (_targets[i] + _shifts[i]) + along * 200f;
                _wakes[i].Direction = along;
            }
        }

        Blow(t, _sprite.GetGlobalTransform().BasisXform(along));
    }

    /// <summary>The enemies: blown back along the beam the moment it reaches them, hanging there fluttering
    /// while it lasts, and set down again where they stood once it is gone.</summary>
    /// <param name="alongScreen">The way the beam goes on the screen, as long as one rig unit is there.</param>
    private void Blow(float t, Vector2 alongScreen)
    {
        if (_victims.Count == 0)
        {
            return;
        }

        float unit = alongScreen.Length();
        Vector2 way = unit > 0f ? alongScreen / unit : Vector2.Right;
        float taken = MoveCurve.Shape(Mathf.Clamp((t - HitTime) / 0.14f, 0f, 1f), Ease.Out);
        float back = MoveCurve.Shape(Mathf.Clamp((t - (Cut + Thins)) / 0.5f, 0f, 1f), Ease.InOut);
        // Still out from a beam before this one: sinking home while this one builds, never getting there.
        float sunk = MoveCurve.Shape(Mathf.Clamp((t - AgainFrom) / (HitTime - AgainFrom), 0f, 1f), Ease.InOut);
        float blown = Mathf.Lerp(_blownBefore * (1f - 0.55f * sunk), 1f, taken) * (1f - back);
        _blown = blown;
        float held = MoveKit.Window(t, HitTime, Cut + Thins, 0.05f, 0.12f);
        // In the light they are dark shapes of themselves.
        Color shade = new(_palette.Deep.R * 0.3f, _palette.Deep.G * 0.24f, _palette.Deep.B * 0.26f);
        for (int i = _victims.Count - 1; i >= 0; i--)
        {
            Victim victim = _victims[i];
            if (!GodotObject.IsInstanceValid(victim.Node))
            {
                _victims.RemoveAt(i);
                continue;
            }

            // Only while the beam has hold of it: before that and after it is put back (once), it is left
            // to the game, which may be fading it out or taking it away.
            bool holds = blown > 0.001f || held > 0f;
            if (!holds && !victim.Held)
            {
                continue;
            }

            victim.Held = holds;
            // Carried back, lifted a little off its feet, tipped over backwards, and shaken the whole time.
            float flutter = Mathf.Sin(t * 43f + victim.Phase) * 0.6f + Mathf.Sin(t * 71f + victim.Phase * 2f) * 0.4f;
            Vector2 shift = way * (Blown * unit * blown * (1f + 0.06f * flutter * held))
                            + new Vector2(0f, -260f * unit * blown)
                            + new Vector2(Mathf.Sin(t * 97f + victim.Phase), Mathf.Cos(t * 83f + victim.Phase)) * 34f * unit * held;
            float tilt = Mathf.DegToRad((17f * blown + 4f * flutter * held) * (way.X >= 0f ? 1f : -1f));
            Vector2 feet = victim.Home.Origin;
            victim.Node.GlobalTransform = new Transform2D(tilt, feet + shift) * new Transform2D(0f, -feet) * victim.Home;
            // Over the beam while it is on them, so that they are seen in it.
            victim.Node.ZIndex = held > 0f ? victim.Z + 1 : victim.Z;
            Color tint = victim.Tint;
            victim.Node.Modulate = tint.Lerp(new Color(tint.R * shade.R, tint.G * shade.G, tint.B * shade.B, tint.A), held);
            if (victim.Target < _shifts.Count)
            {
                _shifts[victim.Target] = shift;
            }
        }
    }

    /// <summary>The first few frames of the sprite's life: everything is drawn once, all but invisible, so
    /// that the shaders are built then and not in the middle of the first beam.</summary>
    private void WarmUp()
    {
        if (_warm <= 0)
        {
            return;
        }

        _warm--;
        bool on = _warm > 0;
        _fx.Visible = on;
        _fx.Modulate = new Color(1f, 1f, 1f, 0.01f);
        if (on)
        {
            _beam.Visible = true;
            _beam.Position = new Vector2(0f, -1200f);
            _beam.Scale = new Vector2(40f, 20f) / _picture;
            _beamPaint.SetShaderParameter(FrontName, 1f);
            _beamPaint.SetShaderParameter(GirthName, 1f);
            _halo.Visible = false;
            _ball.Visible = false;
            _ballCore.Visible = false;
        }
    }

    private void Tell(string beat) => Beat?.Invoke(beat);

    private bool Crossed(float moment) => _last < moment && _time >= moment;
}
