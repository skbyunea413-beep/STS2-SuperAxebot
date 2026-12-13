using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 대 분 화! (the Ancient 대분화): the Axebot folds itself over its belly while the furnace charges, light
/// streaming in to the grate; the grate bangs open on a ball of fire; then both arms are thrown wide and a beam
/// as thick as the Axebot is tall goes clean across the screen, through every enemy at once, for a whole second.
/// The Axebot is driven back on its heels by it; the enemies are blown back along it and hang there, fluttering,
/// dark shapes in the light with the beam breaking round them, until it stops. A pressure wave breaks at first contact.
/// At cutoff the whole stream contracts into a bright line before the grate slams shut.
///
/// It is always in the Axebot's own colours: whatever boss discs are in the furnace change what the card does,
/// not this.
///
/// Built like <see cref="GreatEruption"/>: the body through <see cref="BonePuppet"/>, the grate through
/// <see cref="FurnaceHatch"/>, the effects from plain engine nodes in the sprite's own space. The beam is one
/// stream of molten metal. Pressure swells and surface waves run ahead of the slower currents inside.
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
    private const float Reach = HitTime - Fire; // accelerate through the row just as damage lands
    private const float Cut = 1.62f; // it starts to thin
    private const float Thins = 0.16f; // ...and is gone in this long
    private const float Slam = 1.92f;
    private const float CarryFor = 0.14f;

    // Sizes, in rig units (the rig stands about 2800 tall).
    private const float Girth = 2300f; // nominal width, before the travelling swells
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

    // Like GammaRay, measure distance along the stream in rig units. Its surface runs faster than
    // the eddies inside. The slot transform takes care of aiming, recoil and the player's facing.
    private const string BeamPaint = """
        shader_type canvas_item;
        render_mode unshaded;
        uniform vec4 hot : source_color = vec4(1.0);
        uniform vec4 mid : source_color = vec4(1.0, 0.6, 0.2, 1.0);
        uniform vec4 deep : source_color = vec4(0.7, 0.3, 0.1, 1.0);
        uniform float front = 0.0;
        uniform float pinch = 0.0;
        uniform float girth = 1.0;
        uniform float flow = 0.0;
        uniform float shape = 15000.0;

        float pulse(float x) {
            return exp(-x * x);
        }

        void fragment() {
            float s = UV.x * shape - 760.0;
            float y = (UV.y - 0.5) * 3800.0;
            float run = s - flow * 11200.0;
            float root = smoothstep(0.0, 1440.0, s);
            float from = s;
            float to = front - s;
            // Collapse every cross section together, including the inlet and the travelling waves.
            float base = mix(mix(390.0, 894.0, root) * girth, 18.0, pinch);
            // Unroll the charging orb into a tapered leading jet instead of moving a blunt cap.
            float nose = smoothstep(40.0, 950.0, front)
                * (1.0 - smoothstep(0.0, clamp(front * 0.83, 240.0, 2800.0), to));
            base *= 1.0 - 0.96 * nose;
            vec2 caps = min(vec2(from, to), vec2(0.0)) / max(1.0, base);
            float cap = 1.0 - dot(caps, caps);
            if (cap <= 0.0 || girth < 0.01) { discard; }
            float swell = pulse((s - flow * 52000.0) / 960.0)
                + pulse((s - (flow - 0.39) * 30500.0) / 1120.0)
                + pulse((s - (flow - 0.84) * 32400.0) / 970.0);
            float center = (1.0 - pinch) * root * (68.0 * sin(run / 1150.0) + 34.0 * sin(run / 490.0)) * girth;
            float top = 0.5 + 0.5 * sin(run / 560.0);
            float bottom = 0.5 + 0.5 * sin(run / 560.0 + 2.3);
            float a = (y < center) ? top : bottom;
            float wave = 0.195 * a * a + 0.036 * sin(run / (y < center ? 190.0 : 205.0) + 1.3);
            float radius = base * sqrt(cap) * (1.0 + (1.0 - pinch) * root * (wave + 0.26 * swell));
            float u = (y - center) / max(1.0, radius);
            if (abs(u) > 1.10) { discard; }

            // Wrap the currents around a tube. A curling entrance turns into lengthwise convection.
            float v = asin(clamp(u, -1.0, 1.0)) / 1.570796;
            float drift = flow * 8800.0;
            float spin = (1.0 - root) * (1.0 - smoothstep(0.0, 670.0, abs(s)));
            vec2 p = vec2(s, y) / max(0.16, girth);
            float turn = flow * 6.0 - length(p) * 0.004;
            v = mix(v, dot(p, vec2(sin(turn), cos(turn))) / 420.0, spin);
            float eddy = texture(TEXTURE, vec2((s - drift * 0.73) / 5100.0, v * 0.48 + flow * 0.23)).r - 0.5;
            v += 0.26 * eddy + 0.065 * sin((s - drift) / 650.0 + v * 4.0);
            vec2 q = vec2((s - drift * 1.12) / 6700.0, v * 0.85);
            float current = texture(TEXTURE, q + vec2(0.12 * eddy, 0.0)).r;
            float fold = texture(TEXTURE, vec2((s - drift * 0.6) / 7400.0, v * 0.62 + current * 0.23)).r;
            float vein = texture(TEXTURE, vec2((s - drift * 1.52) / 4600.0, v * 1.46 + fold * 0.24)).r;
            float heat = current * 0.62 + fold * 0.38 + 0.06 * swell;
            // Broken ribbons of liquid metal, separated by broad areas of cooled slag.
            vec3 coal = deep.rgb * deep.rgb * 0.29 + vec3(0.036, 0.017, 0.027);
            vec3 iron = mid.rgb * mid.rgb * mid.rgb;
            vec3 glow = mix(mid.rgb, hot.rgb, 0.42);
            vec3 colour = mix(coal, iron * 0.51, smoothstep(0.28, 0.55, heat));
            colour = mix(colour, iron, smoothstep(0.52, 0.62, heat));
            colour = mix(colour, mid.rgb, smoothstep(0.635, 0.68, heat));
            float wire = pulse((current - 0.51) * 29.0) * smoothstep(0.26, 0.60, fold);
            float glint = pulse((vein - 0.54) * 40.0) * smoothstep(0.46, 0.72, current);
            colour = mix(colour, glow, 0.86 * wire);
            colour = mix(colour, hot.rgb, glint);
            float lane = abs(v + 0.09 * sin((s - drift) / 980.0) - 0.24 * (fold - 0.5));
            colour = mix(colour, mid.rgb, 0.84 * (1.0 - smoothstep(0.02, 0.19, lane)));
            colour = mix(colour, hot.rgb, 1.0 - smoothstep(0.01, 0.047 + 0.04 * swell, lane));

            // A continuous bright meniscus around the sides, the inlet and the front.
            float rim = sqrt(u * u * cap + 1.0 - cap);
            float lip = rim + 0.09 * (fold - 0.5);
            colour += iron * (0.23 + 0.40 * swell) * smoothstep(0.52, 0.94, rim);
            colour = mix(colour, mid.rgb, smoothstep(0.82, 0.94, lip));
            colour = mix(colour, hot.rgb, smoothstep(0.94, 0.978, lip));
            colour = mix(colour, iron * 0.8, smoothstep(0.992, 1.023, rim));
            colour = mix(colour, coal, smoothstep(1.02, 1.062, rim));
            // As the hot surfaces meet, the white filament briefly outlives the molten shell.
            vec3 filament = mix(hot.rgb, vec3(1.0), 1.0 - smoothstep(0.15, 0.94, rim));
            colour = mix(colour, filament, max(pinch * pinch, nose));
            float aa = clamp(fwidth(u), 0.012, 0.45);
            COLOR = vec4(colour, COLOR.a * (1.0 - smoothstep(1.065 - aa, 1.065 + aa, rim)));
        }
        """;

    private static readonly StringName PinchName = "pinch";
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
    private readonly Node2D _spray = new();
    private readonly ShapeBatch _flecks = new();
    private readonly Node2D _shock = new() { Visible = false };
    private readonly ShapeBatch _pressure = new();
    private readonly Sprite2D _flash;
    private readonly CpuParticles2D _gather;
    private readonly CpuParticles2D _cinders;
    private readonly CpuParticles2D _darts;
    private readonly CpuParticles2D _sparks;
    private readonly CpuParticles2D _steam;
    private readonly Node2D _over = new() { ZIndex = 2 };
    private readonly CpuParticles2D[] _wakes = new CpuParticles2D[Wakes];
    private readonly List<Vector2> _shifts = [];
    private readonly ImpactFx[] _impacts = new ImpactFx[Wakes];
    private readonly RandomNumberGenerator _random = new();
    private readonly List<Victim> _victims = [];
    private readonly List<Vector2> _targets = [];
    private readonly Vector2 _picture;

    private FurnacePalette _palette;
    private float _time = -1f;
    private float _last;
    private float _carryFrom = -1f;
    private Vector2 _along = Vector2.Left;
    private float _length = Far;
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

        _spray.Connect(CanvasItem.SignalName.Draw, Callable.From(() => _flecks.Flush(_spray)));
        _flash = new Sprite2D { Texture = art.Soft, Material = add, Visible = false };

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
        // Fine cinders fall away from the core and continue to cool after the beam cuts out.
        _cinders = new CpuParticles2D
        {
            Emitting = false, Amount = 88, Lifetime = 0.52f, LocalCoords = true, Texture = art.Streak,
            ParticleFlagAlignY = true, Spread = 86f, Gravity = new Vector2(0, 8800f), Material = add,
            InitialVelocityMin = 2200f, InitialVelocityMax = 8200f, DampingMin = 3400f, DampingMax = 7000f,
            ScaleAmountMin = 0.74f, ScaleAmountMax = 2.5f,
            ScaleAmountCurve = MoveKit.Shape((0f, 1.1f), (0.45f, 0.53f), (1f, 0f)),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 260f
        };
        // Splinters of light torn off the beam's edges and carried along with it.
        _darts = new CpuParticles2D
        {
            Emitting = false, Amount = 37, Lifetime = 0.34f, LocalCoords = true, Texture = art.Streak,
            ParticleFlagAlignY = true, Spread = 7f, Gravity = Vector2.Zero,
            InitialVelocityMin = 16000f, InitialVelocityMax = 34000f,
            ScaleAmountMin = 1.5f, ScaleAmountMax = 4.4f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0.2f)),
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

        foreach (Node2D node in new Node2D[] { _glow, _halo, _steam, _gather, _beam, _darts, _cinders, _spray, _sparks, _flash })
        {
            _fx.AddChild(node);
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
                ScaleAmountMin = 1.8f, ScaleAmountMax = 5.1f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0.1f)),
                EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 520f, Material = add
            };
            _over.AddChild(_wakes[i]);
            _impacts[i] = new ImpactFx(_over, art);
        }

        _shock.Connect(CanvasItem.SignalName.Draw, Callable.From(() => _pressure.Flush(_shock)));
        _over.AddChild(_shock);
        sprite.AddChild(_over);
        SetColours(FurnacePalette.From(FurnacePalette.FactoryGlow));
    }

    public void SetColours(FurnacePalette palette)
    {
        _palette = palette;
        Color core = palette.Hot.Lerp(Colors.White, 0.42f);
        _beamPaint.SetShaderParameter("hot", palette.Hot);
        _beamPaint.SetShaderParameter("mid", palette.Mid);
        _beamPaint.SetShaderParameter("deep", palette.Deep);
        foreach (ImpactFx impact in _impacts) impact.SetColours(palette);
        Gradient hotToGone = new() { Offsets = [0f, 0.5f, 1f], Colors = [core, palette.Mid, new Color(palette.Deep, 0f)] };
        _gather.ColorRamp = new Gradient { Offsets = [0f, 0.3f, 1f], Colors = [new Color(palette.Mid, 0f), palette.Mid, core] };
        _cinders.ColorRamp = new Gradient { Offsets = [0f, 0.4f, 0.9f, 1f], Colors = [core, palette.Mid, palette.Deep, new Color(palette.Deep, 0f)] };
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
        _warm = 0;
        _fx.Visible = true;
        _over.Visible = true;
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
        _over.Visible = false;
        _shock.Visible = false;
        _pressure.Clear();
        _flecks.Clear();
        foreach (ImpactFx impact in _impacts) impact.Hide();
        foreach (CpuParticles2D particles in new[] { _gather, _cinders, _darts, _sparks, _steam }.Concat(_wakes))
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
        if (!Playing)
        {
            return;
        }

        float t = _time;
        FurnacePalette lit = _palette;
        Color core = lit.Hot.Lerp(Colors.White, 0.42f);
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
                    float angle = Mathf.Clamp(Mathf.Atan2(to.Y, Mathf.Abs(to.X)), -0.3f, 0.3f);
                    _along = new Vector2(-Mathf.Cos(angle), Mathf.Sin(angle));
                }

                _length = Mathf.Max(Far, furthest * 2.2f);
            }
        }

        Vector2 along = _along;
        float fired = t - Fire;
        float front = MoveCurve.Shape(fired / Reach, Ease.In);
        float thinned = Mathf.Clamp((t - Cut) / Thins, 0f, 1f);
        float charged = MoveCurve.Shape(Mathf.Clamp((t - Open) / (Fire - Open), 0f, 1f), Ease.Out);
        bool beaming = fired >= 0f && thinned < 1f;
        // The leading jet is narrow. The full stream punches out against the first victim.
        float drive = MoveCurve.Shape((t - HitTime + 0.035f) / 0.068f, Ease.InOut);
        float impact = MoveKit.Window(t, HitTime - 0.012f, HitTime + 0.16f, 0.04f, 0.132f);
        float jet = MoveCurve.Shape(fired / 0.052f, Ease.InOut) * (1f - drive);
        float girth = charged * (1f - 0.46f * jet + 0.17f * impact);
        float pinch = MoveCurve.Shape(thinned / 0.84f, Ease.InOut);
        float fade = 1f - MoveCurve.Shape((thinned - 0.82f) / 0.18f, Ease.InOut);
        float tip = front * _length;
        Vector2 origin = mouth + along * (180f * (1f - pinch));
        _beam.Visible = charged > 0.01f && thinned < 1f;
        _beam.Position = origin - along * 760f;
        _beam.Rotation = along.Angle();
        _beam.Scale = new Vector2(_length + 760f, 3800f) / _picture;
        _beamPaint.SetShaderParameter(FrontName, tip);
        _beamPaint.SetShaderParameter(PinchName, pinch);
        _beam.Modulate = new Color(1f, 1f, 1f, fade);
        _beamPaint.SetShaderParameter(GirthName, girth);
        _beamPaint.SetShaderParameter(FlowName, fired - 0.5f * thinned * thinned * Thins);
        _beamPaint.SetShaderParameter(ShapeName, _length + 760f);

        _halo.Visible = beaming;
        _halo.Position = origin + along * (tip * 0.5f);
        _halo.Rotation = along.Angle();
        _halo.Scale = new Vector2(tip * 1.08f, Girth * Mathf.Lerp(1.94f, 0.19f, pinch)) / _halo.Texture.GetSize();
        _halo.Modulate = new Color(lit.Mid.Lerp(core, pinch), (0.22f + 0.24f * pinch) * fade);
        DrawSpray(origin, along, fired, tip);
        DrawShock(origin, along, toSprite, t - HitTime);

        _gather.Position = mouth + along * 100f;
        _gather.Emitting = t >= 0.1f && t < Fire - 0.08f;

        _cinders.Position = mouth + along * 200f;
        _cinders.Direction = along;
        _cinders.Emitting = beaming && thinned < 0.1f;

        _darts.Position = mouth + along * (_length * 0.34f);
        _darts.Rotation = along.Angle();
        _darts.Direction = Vector2.Right;
        _darts.EmissionRectExtents = new Vector2(_length * 0.3f, Girth * 0.45f);
        _darts.Emitting = beaming && front >= 1f && thinned <= 0f;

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

        // Only the instant the hatch lets go blooms white.
        float burst = fired / 0.16f;
        _flash.Visible = burst is >= 0f and < 1f;
        if (_flash.Visible)
        {
            _flash.Position = mouth + along * 200f;
            _flash.Scale = Vector2.One * Mathf.Lerp(8f, 30f, MoveCurve.Shape(burst, Ease.Out));
            _flash.Modulate = new Color(lit.Mid.Lerp(core, 0.4f), 0.6f * (1f - burst * burst));
        }

        // A single short impact per target, then sparks streaming off its silhouette.
        for (int i = 0; i < Wakes; i++)
        {
            bool on = i < _targets.Count && t >= HitTime && thinned < 0.2f;
            _impacts[i].Update(t - _last);
            if (on && Crossed(HitTime))
            {
                Vector2 contact = toSprite * (_targets[i] + _shifts[i]) - along * 320f;
                _impacts[i].Fire(contact, along, 1.15f, 118f);
            }
            _wakes[i].Emitting = on;
            if (on)
            {
                _wakes[i].Position = toSprite * (_targets[i] + _shifts[i]) + along * 200f;
                _wakes[i].Direction = along;
            }
        }

        Blow(t, _sprite.GetGlobalTransform().BasisXform(along));
    }

    // One pressure front for the row, not one overlapping ring on every enemy. Anchor it
    // at first contact so the arc opens behind the victims as they are flung downrange.
    private void DrawShock(Vector2 origin, Vector2 along, Transform2D local, float elapsed)
    {
        float age = elapsed / 0.30f;
        _shock.Visible = age is >= 0f and < 1f && _targets.Count > 0;
        if (!_shock.Visible) return;
        if (Crossed(HitTime))
        {
            float near = _length;
            for (int i = 0; i < _targets.Count; i++)
            {
                Vector2 at = local * (_targets[i] + _shifts[i]);
                near = Mathf.Min(near, (at - origin).Dot(along));
            }
            _shock.Position = origin + along * Mathf.Max(0f, near - 180f);
            _shock.Rotation = along.Angle();
        }

        _pressure.Clear();
        float open = MoveCurve.Shape(age, Ease.Out);
        float life = 1f - age * age;
        float height = 430f + 1930f * open;
        Color light = _palette.Hot.Lerp(Colors.White, 0.70f);
        // A wedge of compressed air spreads across the stream and peels back in two tapered wings.
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 last = new(-740f * open, 0f);
            float thick = 105f * (1f - age);
            for (int j = 1; j <= 32; j++)
            {
                float f = j / 32f;
                Vector2 next = new(-740f * open + height * (0.32f + 0.12f * open) * f * f,
                    side * height * f * (1f + side * 0.055f));
                float width = (105f + 96f * Mathf.Sin(f * Mathf.Pi)) * (1f - age) * (1f - f);
                Vector2 a = last + Vector2.Right * thick;
                Vector2 b = next + Vector2.Right * width;
                _pressure.Quad(last, next, b, a, new Color(light, life));
                Vector2 innerA = a + Vector2.Right * (thick * 4f);
                Vector2 innerB = b + Vector2.Right * (width * 4f);
                Color tint = new(_palette.Mid, life * 0.62f);
                Color clear = new(_palette.Mid, 0f);
                _pressure.Triangle(a, b, innerB, tint, tint, clear);
                _pressure.Triangle(a, innerB, innerA, tint, clear, clear);
                last = next;
                thick = width;
            }

            // Shards hang for an instant against the wave, then break away from its leading edge.
            for (int j = 0; j < 7; j++)
            {
                float seed = (j * 0.618f + side * 0.14f + 1f) % 1f;
                Vector2 dir = Vector2.FromAngle(side * (0.42f + seed * 1.64f));
                float distance = (980f + 1330f * open) * (0.61f + 0.47f * (j * 0.381f % 1f));
                Vector2 at = dir * distance;
                Vector2 point = dir * ((410f + 510f * seed) * (1f - open));
                Vector2 width = dir.Orthogonal() * (61f * (1f - open));
                _pressure.Quad(at - point, at + width, at + point, at - width,
                    new Color(j % 3 == 0 ? _palette.Mid : light, life));
            }
        }
        _shock.QueueRedraw();
    }

    // A few little tongues pull away from the crests. Their speed drops as they cool.
    // Birth times are fixed so repeated Draw calls at the same animation time give the same picture.
    private void DrawSpray(Vector2 origin, Vector2 along, float fired, float front)
    {
        _flecks.Clear();
        _spray.Visible = fired >= 0f && fired < Cut - Fire + 0.5f;
        if (!_spray.Visible) return;
        _spray.Position = origin;
        _spray.Rotation = along.Angle();
        for (int i = 0; i < 32; i++)
        {
            float born = (i * 0.618034f % 1f) * (Cut - Fire);
            float age = (fired - born) / (0.29f + 0.19f * (i * 0.377f % 1f));
            if (age is <= 0f or >= 1f) continue;
            float eased = 1f - (1f - age) * (1f - age);
            float x = 720f + 7700f * (i * 0.731f % 1f) + 2480f * eased;
            if (x > front) continue;
            float sign = i % 2 == 0 ? 1f : -1f;
            float y = sign * (860f + (360f + 530f * (i * 0.371f % 1f)) * eased) - age * age * 255f;
            float size = Mathf.Sin(Mathf.Pi * Mathf.Sqrt(age)) * (0.48f + 0.52f * (i * 0.273f % 1f));
            Vector2 tip = new(x, y);
            Vector2 tangent = new(360f * size, sign * (1f - age) * 92f * size);
            for (int coat = 0; coat < 2; coat++)
            {
                Color colour = coat == 0 ? _palette.Hot : _palette.Deep.Darkened(age * 0.65f);
                Vector2 last = tip, width = Vector2.Zero;
                for (int j = 1; j <= 10; j++)
                {
                    float f = j * 0.1f;
                    Vector2 next = tip - tangent * f - new Vector2(0f, sign * 82f * size * f * f);
                    Vector2 span = new(0f, size * (coat == 0 ? 63f : 44f) * Mathf.Sqrt(f) * (1f - f) * 2.5f);
                    _flecks.Quad(last - width, next - span, next + span, last + width, colour);
                    last = next;
                    width = span;
                }
            }
        }
        _spray.QueueRedraw();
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
        // Brace for two frames at impact, then snap back and settle into the sustained push.
        float taken = MoveCurve.Shape((t - HitTime - 0.03f) / 0.135f, Ease.Back);
        float back = MoveCurve.Shape(Mathf.Clamp((t - (Cut + Thins)) / 0.5f, 0f, 1f), Ease.InOut);
        // Still out from a beam before this one: sinking home while this one builds, never getting there.
        float sunk = MoveCurve.Shape(Mathf.Clamp((t - AgainFrom) / (HitTime - AgainFrom), 0f, 1f), Ease.InOut);
        float blown = Mathf.Lerp(_blownBefore * (1f - 0.55f * sunk), 1f, taken) * (1f - back);
        _blown = blown;
        float held = MoveKit.Window(t, HitTime, Cut + Thins, 0.05f, 0.12f);
        // In the light they are dark shapes of themselves.
        Color shade = _palette.Deep.Lerp(_palette.Hot, 0.12f) * 0.58f;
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
            _beamPaint.SetShaderParameter(FrontName, Far);
            _beamPaint.SetShaderParameter(GirthName, 1f);
            _halo.Visible = false;
        }
    }

    private void Tell(string beat) => Beat?.Invoke(beat);

    private bool Crossed(float moment) => _last < moment && _time >= moment;
}
