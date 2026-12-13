using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 대분화 (Great Eruption): the Axebot hugs itself tight while the furnace builds, throws both arms wide, the
/// belly grate bangs open and the furnace empties itself at the enemy in one fat gush of molten metal; then
/// the grate slams shut on the last drips.
///
/// Three parts, all driven from one clock: the body (bone offsets on top of the idle loop, through
/// <see cref="BonePuppet"/>), the grate (<see cref="FurnaceHatch"/>) and the effects (built here from plain
/// engine nodes, in the sprite's own space so they are mirrored with it).
///
/// Where it lands it splashes (<see cref="InkBlots"/>): a burst that is gone at once, nothing left clinging;
/// and where it leaves the furnace it sprays, which hides the stream's end there.
///
/// With a boss's disc in the furnace something else comes out (<see cref="EruptionBrew"/>, and how each
/// looks in <see cref="BrewLook"/>): 벤텀's ink is black and cold, and nothing glows. With several discs in it, all of their brews come out
/// together: the stream is strands of each, wound round one another as it flows, the drops and the spray are
/// some of one and some of another, and so are the splashes. The newest has the largest part. And the
/// gush can be swept from one enemy along to another while it lasts.
/// </summary>
public sealed class GreatEruption : IAxebotMove
{
    /// <summary>Seconds from the start to the gush reaching the enemy: when damage should land.</summary>
    public const float HitTime = 0.56f;

    /// <summary>Seconds until the Axebot is back in its idle stance.</summary>
    public const float Length = 1.75f;

    // The beats, in seconds.
    private const float Burst = 0.43f; // grate open, gush starts
    private const float Reach = 0.13f; // the front of the gush flies this long
    private const float Cut = 1.0f; // the furnace runs dry
    private const float Slam = 1.24f; // grate shut again

    /// <summary>Where the gush goes when nobody is aimed at, from the furnace mouth, in rig units (the rig
    /// faces left).</summary>
    private static readonly Vector2 DefaultThrow = new(-6200f, 520f);

    // ---- The body --------------------------------------------------------------------------------------
    // Offsets from the idle loop. Curl in (to 0.36), fling open (0.36 to 0.46), hold against the kick of the
    // gush (to 1.0), sag, take the jolt of the grate slamming (1.24), stand up again.

    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Body =
    [
        ("cog", BonePuppet.Channel.Y, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -150f, Ease.Out), new Key(0.36f, -168f, Ease.Linear),
            new Key(0.46f, 105f, Ease.Out), new Key(0.62f, 62f), new Key(1f, 48f),
            new Key(1.2f, -42f), new Key(1.27f, -74f, Ease.Out), new Key(1.75f, 0f))),
        ("cog", BonePuppet.Channel.X, new MoveCurve(
            new Key(0f, 0f), new Key(0.36f, -46f, Ease.Out), new Key(0.46f, 96f, Ease.Out),
            new Key(0.6f, 168f, Ease.Out), new Key(1f, 190f), new Key(1.24f, 40f), new Key(1.75f, 0f))),
        ("body", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, 14f, Ease.Out), new Key(0.36f, 16f, Ease.Linear),
            new Key(0.46f, -22f, Ease.Back), new Key(0.62f, -19f), new Key(1f, -16f),
            new Key(1.2f, 5f), new Key(1.28f, 9f, Ease.Out), new Key(1.75f, 0f))),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, 10f, Ease.Out), new Key(0.37f, 13f, Ease.Linear),
            new Key(0.49f, -22f, Ease.Back), new Key(0.66f, -16f), new Key(1f, -13f),
            new Key(1.23f, 6f), new Key(1.31f, 11f, Ease.Out), new Key(1.75f, 0f))),
        // The axe arm, nearest the viewer: swept down past the belly and thrown up behind.
        ("arm_upper_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -18f, Ease.Out), new Key(0.36f, -21f, Ease.Linear),
            new Key(0.46f, 204f, Ease.Out), new Key(0.62f, 194f), new Key(1f, 186f),
            new Key(1.26f, 70f, Ease.In), new Key(1.75f, 0f, Ease.Out))),
        ("arm_lower_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -30f, Ease.Out), new Key(0.37f, -34f, Ease.Linear),
            new Key(0.5f, 52f, Ease.Back), new Key(0.66f, 42f), new Key(1f, 36f),
            new Key(1.3f, 30f), new Key(1.75f, 0f))),
        ("axe", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0.37f, 0f), new Key(0.53f, 34f, Ease.Back), new Key(1f, 26f), new Key(1.75f, 0f))),
        // The hammer arm, on the far side: thrown forward and up.
        ("arm_upper_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -14f, Ease.Out), new Key(0.36f, -16f, Ease.Linear),
            new Key(0.46f, -58f, Ease.Out), new Key(0.62f, -52f), new Key(1f, -48f),
            new Key(1.28f, -18f), new Key(1.75f, 0f))),
        ("arm_lower_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -25f, Ease.Out), new Key(0.37f, -28f, Ease.Linear),
            new Key(0.5f, 66f, Ease.Back), new Key(0.66f, 58f), new Key(1f, 54f),
            new Key(1.32f, 20f), new Key(1.75f, 0f)))
    ];

    /// <summary>The grate: rattles on its seat as the pressure builds, bangs open, slams shut.</summary>
    private static readonly MoveCurve Door = new(
        new Key(0.39f, 0f), new Key(0.47f, 1f, Ease.Back), new Key(1.15f, 0.96f), new Key(1.24f, 0f, Ease.In));

    /// <summary>How white the furnace burns.</summary>
    private static readonly MoveCurve Furnace = new(
        new Key(0f, 0.35f), new Key(0.36f, 0.9f, Ease.In), new Key(0.45f, 1.5f, Ease.Out), new Key(0.95f, 1.35f),
        new Key(1.1f, 0.55f), new Key(1.75f, 0.3f));

    /// <summary>The light the furnace throws on everything near it.</summary>
    private static readonly MoveCurve Glow = new(
        new Key(0f, 0f), new Key(0.36f, 0.45f, Ease.In), new Key(0.44f, 1f, Ease.Out), new Key(1f, 0.85f),
        new Key(1.24f, 0.3f), new Key(1.6f, 0f));

    /// <summary>Shimmer of hot air: lingers after the metal has gone.</summary>
    private static readonly MoveCurve Heat = new(
        new Key(0.1f, 0f), new Key(0.4f, 0.35f), new Key(0.5f, 1f, Ease.Out), new Key(1.05f, 1f),
        new Key(1.7f, 0f));

    private const string JetShader = """
        shader_type canvas_item;
        // What the stream is made of: one strand for each brew in the furnace. Each has its middle, its body,
        // its rim and its shine; how solid it is; and where across the stream it ends (the last ends at 1).
        uniform int strands = 1;
        uniform vec4 cores[6] : source_color;
        uniform vec4 bodies[6] : source_color;
        uniform vec4 rims[6] : source_color;
        uniform vec4 sheens[6] : source_color;
        uniform float seen[6];
        uniform float ends[6];
        // How much of the way the front of the gush and its tail end have travelled, 0..1.
        uniform float front = 0.0;
        uniform float tail = 0.0;
        uniform float flow = 0.0;
        // Which edge is the top one: 1 or -1.
        uniform float gloss = 1.0;

        void fragment() {
            float u = UV.x;
            float side = UV.y * 2.0 - 1.0;
            float v = abs(side);
            float n = texture(TEXTURE, vec2(u * 1.6 - flow, UV.y * 0.5 + flow * 0.05)).r;
            float m = texture(TEXTURE, vec2(u * 4.2 - flow * 1.5, UV.y * 1.4 + 0.4)).r;
            // Each edge swells and thins on its own as bulges run down the stream: thick, heavy stuff.
            float edge = texture(TEXTURE, vec2(u * 1.9 - flow * 1.15, step(0.0, side) * 0.5 + 0.13)).r;
            float width = 1.0 - mix(0.05, 0.5, u) * (1.0 - edge) * 1.5;
            // Far out the stream comes apart into separate gouts.
            width *= mix(1.0, smoothstep(0.3, 0.46, n), smoothstep(0.72, 1.0, u));
            // A round head in front and a round end behind.
            width *= sqrt(clamp((front - u) / 0.08, 0.0, 1.0));
            width *= sqrt(clamp((u - tail) / 0.08, 0.0, 1.0));
            if (width < 0.03) {
                discard;
            }

            float across = v / width;
            // Which strand this is: they lie side by side across the stream and wind round one another as
            // it flows, each keeping its share of the width.
            float wind = texture(TEXTURE, vec2(u * 1.1 - flow * 0.8, 0.83)).r;
            float lie = fract(side / width * 0.5 + 0.5 + (wind - 0.5) * 2.2 + (m - 0.5) * 0.3 + u * 0.7);
            int strand = 0;
            for (int i = 0; i < strands - 1; i++) {
                strand = lie > ends[i] ? i + 1 : strand;
            }

            vec3 hot = cores[strand].rgb;
            vec3 mid = bodies[strand].rgb;
            vec3 deep = rims[strand].rgb;
            vec3 colour = across < 0.36 + (n - 0.5) * 0.3 ? hot : across < 0.84 ? mid : deep;
            // Slag carried along in it, and a wet shine along one edge.
            colour = m > 0.7 && across > 0.18 && across < 0.8 ? deep : colour;
            float shine = side * gloss / width;
            colour = shine > 0.56 && shine < 0.7 && m > 0.42 ? sheens[strand].rgb : colour;
            COLOR = vec4(colour, smoothstep(1.0, 0.94, across) * seen[strand] * COLOR.a);
        }
        """;

    private const string HazeShader = """
        shader_type canvas_item;
        uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear;
        uniform float strength = 0.0;
        uniform float rise = 0.0;

        void fragment() {
            float n = texture(TEXTURE, vec2(UV.x * 3.0, UV.y * 2.0 + rise)).r - 0.5;
            float m = texture(TEXTURE, vec2(UV.x * 5.0 + 0.3, UV.y * 3.0 + rise * 1.6)).r - 0.5;
            float mask = smoothstep(0.0, 0.15, UV.x) * smoothstep(1.0, 0.85, UV.x)
                * smoothstep(0.0, 0.4, UV.y) * smoothstep(1.0, 0.8, UV.y);
            vec2 shift = vec2(n, m) * strength * mask * 0.014;
            COLOR = vec4(texture(screen, SCREEN_UV + shift).rgb, 1.0);
        }
        """;

    private static readonly StringName Front = "front";
    private static readonly StringName Tail = "tail";
    private static readonly StringName Flow = "flow";
    private static readonly StringName Gloss = "gloss";
    private static readonly StringName Strength = "strength";
    private static readonly StringName Rise = "rise";

    private const int JetPoints = 30;

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly FurnaceHatch _hatch;
    private readonly (int Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] _tracks;
    private readonly int _cog;
    private readonly int _body;
    private readonly int _armR;
    private readonly int _forearmR;
    private readonly int _armL;
    private readonly int _forearmL;

    private readonly Node2D _fx = new();
    private readonly Line2D _jet;
    private readonly ShaderMaterial _jetMaterial;
    private readonly Sprite2D _glow;
    private readonly Sprite2D _targetGlow;
    private readonly Sprite2D _flash;
    private readonly Sprite2D _ring;
    private readonly CpuParticles2D _drops;
    private readonly CpuParticles2D _froth;
    private readonly CpuParticles2D _drips;
    private readonly Vector2[] _dripPoints = new Vector2[12];
    private readonly CpuParticles2D _sparks;
    private readonly CpuParticles2D _splash;
    private readonly CpuParticles2D _embers;
    private readonly CpuParticles2D _steam;
    private readonly BackBufferCopy _hazeCopy;
    private readonly Sprite2D _haze;
    private readonly ShaderMaterial _hazeMaterial;
    private readonly Vector2[] _points = new Vector2[JetPoints];

    /// <summary>How far under the spot aimed at the floor is, in rig units: where wet stuff splashes too.</summary>
    private const float FloorBelow = 1300f;

    private readonly InkBlots _blots;
    private readonly RandomNumberGenerator _random = new();

    private const float JetWidth = 560f;

    /// <summary>Seconds a second eruption straight after a first takes to get out of the first one's pose, and
    /// how far into the build-up it starts.</summary>
    private const float CarryFor = 0.14f;
    public const float AgainFrom = 0.16f;

    private readonly float[] _carried;
    private float _carryFrom = -1f;

    /// <summary>How many brews the stream can show at once: with more discs than that, the oldest are left out.</summary>
    private const int MaxStrands = 6;

    private static readonly Gradient Fading = new()
    {
        Offsets = [0f, 0.8f, 1f], Colors = [Colors.White, Colors.White, new Color(1f, 1f, 1f, 0f)]
    };

    private FurnacePalette _palette;
    private EruptionBrew[] _brews = [];
    private BrewLook[] _strands = [];
    private BlotLook[] _splashes = [];
    private bool _pools;
    private bool _hasCrab;

    /// <summary>The newest brew's look, with the most of what any of them has (width, light, heat).</summary>
    private BrewLook _look;
    private float _time = -1f;
    private float _last;
    private Vector2? _aim;
    private Vector2? _sweep;
    private Vector2 _from;
    private Vector2 _to;
    private Vector2 _target;
    private float _nextBlot;
    private float _nextPool;
    private int _warm = 3;

    /// <summary>Set to false if the shimmer of hot air misbehaves on some machine: everything else stays.</summary>
    public bool Haze { get; set; } = true;

    /// <summary>The beats of the move as they pass: "open", "burst", "hit", "dry", "slam", "end". For sounds,
    /// screen shake and the like.</summary>
    public event Action<string>? Beat;

    public bool Playing => _time >= 0f;

    /// <summary>Seconds from the start to the furnace running dry.</summary>
    public const float DryTime = Cut;

    /// <summary>Seconds into the move; negative when it is not running.</summary>
    public float Clock => _time;

    public GreatEruption(Node2D sprite, BonePuppet puppet, FurnaceHatch hatch, MoveArt art)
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

        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

        _glow = new Sprite2D { Texture = art.Soft, Material = add };
        _targetGlow = new Sprite2D { Texture = art.Soft, Material = add };

        _jetMaterial = new ShaderMaterial { Shader = new Shader { Code = JetShader } };
        _jet = new Line2D
        {
            Texture = art.Noise,
            TextureMode = Line2D.LineTextureMode.Stretch,
            TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
            Material = _jetMaterial,
            Width = JetWidth,
            WidthCurve = Shape((0f, 0.62f), (0.12f, 0.8f), (0.6f, 0.95f), (1f, 1f)),
            JointMode = Line2D.LineJointMode.Round
        };

        // Spray all round the mouth while it comes: the stream's end there is never seen bare.
        _froth = new CpuParticles2D
        {
            Emitting = false, Amount = 54, Lifetime = 0.26f, LocalCoords = true, Texture = art.Drop,
            ParticleFlagAlignY = true, Spread = 78f, Gravity = new Vector2(0f, 7000f),
            InitialVelocityMin = 1400f, InitialVelocityMax = 5600f, DampingMin = 3000f, DampingMax = 6000f,
            ScaleAmountMin = 1.8f, ScaleAmountMax = 4.6f, ScaleAmountCurve = Shape((0f, 0.7f), (0.25f, 1f), (1f, 0.15f)),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 230f
        };

        // Metal that drips off the underside of the stream all along its length.
        _drips = new CpuParticles2D
        {
            Emitting = false, Amount = 40, Lifetime = 0.55f, LocalCoords = true, Texture = art.Drop,
            ParticleFlagAlignY = true, Spread = 5f, Gravity = new Vector2(0f, 11000f),
            ScaleAmountMin = 1.1f, ScaleAmountMax = 2.8f, ScaleAmountCurve = Shape((0f, 0.5f), (0.25f, 1f), (1f, 0.5f)),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Points
        };
        // Lumps spat out with the gush.
        _drops = new CpuParticles2D
        {
            Emitting = false, Amount = 22, Lifetime = 0.5f, LocalCoords = true, Texture = art.Drop,
            ParticleFlagAlignY = true, Spread = 13f, Gravity = new Vector2(0f, 9000f),
            ScaleAmountMin = 1.6f, ScaleAmountMax = 4.2f, ScaleAmountCurve = Shape((0f, 1f), (0.7f, 0.8f), (1f, 0.2f)),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 150f
        };
        // The first spit as the grate flies open.
        _sparks = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Explosiveness = 0.95f, Amount = 42, Lifetime = 0.38f, LocalCoords = true,
            Texture = art.Streak, ParticleFlagAlignY = true, Spread = 62f, Gravity = new Vector2(0f, 5000f),
            InitialVelocityMin = 3500f, InitialVelocityMax = 12000f, DampingMin = 9000f, DampingMax = 9000f,
            ScaleAmountMin = 2.2f, ScaleAmountMax = 5f, ScaleAmountCurve = Shape((0f, 1f), (1f, 0f)), Material = add
        };
        // Where the gush lands: thrown up and back.
        _splash = new CpuParticles2D
        {
            Emitting = false, Amount = 40, Lifetime = 0.46f, LocalCoords = true, Texture = art.Drop,
            ParticleFlagAlignY = true, Spread = 68f, Gravity = new Vector2(0f, 14000f),
            InitialVelocityMin = 1800f, InitialVelocityMax = 5200f,
            ScaleAmountMin = 1.4f, ScaleAmountMax = 3.6f, ScaleAmountCurve = Shape((0f, 1f), (0.6f, 0.8f), (1f, 0.1f)),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 260f
        };
        // Bright specks carried up by the heat.
        _embers = new CpuParticles2D
        {
            Emitting = false, Amount = 26, Lifetime = 0.9f, LocalCoords = true, Texture = art.Lump,
            Direction = Vector2.Up, Spread = 40f, Gravity = new Vector2(0f, -1600f),
            InitialVelocityMin = 300f, InitialVelocityMax = 1500f,
            ScaleAmountMin = 0.3f, ScaleAmountMax = 0.8f, ScaleAmountCurve = Shape((0f, 1f), (1f, 0f)),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle, Material = add
        };
        // What is left when the grate slams: a few puffs.
        _steam = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Explosiveness = 0.55f, Amount = 12, Lifetime = 0.9f, LocalCoords = true,
            Texture = art.Soft, Direction = new Vector2(-0.5f, -1f).Normalized(), Spread = 38f,
            Gravity = new Vector2(0f, -900f), InitialVelocityMin = 400f, InitialVelocityMax = 1500f, DampingMin = 1200f, DampingMax = 1200f,
            ScaleAmountMin = 1.8f, ScaleAmountMax = 4.2f, ScaleAmountCurve = Shape((0f, 0.4f), (0.3f, 0.85f), (1f, 1f)),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.2f, 1f],
                Colors = [new Color(1f, 1f, 1f, 0f), new Color(0.72f, 0.68f, 0.66f, 0.22f), new Color(0.6f, 0.58f, 0.57f, 0f)]
            }
        };

        _flash = new Sprite2D { Texture = art.Soft, Material = add, Visible = false };
        _ring = new Sprite2D { Texture = art.Ring, Material = add, Visible = false };

        _hazeMaterial = new ShaderMaterial { Shader = new Shader { Code = HazeShader } };
        _hazeCopy = new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport };
        _haze = new Sprite2D
        {
            Texture = art.Noise, Centered = false, TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
            Material = _hazeMaterial
        };

        foreach (Node2D node in new Node2D[]
                 {
                     _glow, _targetGlow, _steam, _drips, _jet, _drops, _froth, _splash, _sparks, _embers, _flash, _ring, _hazeCopy, _haze
                 })
        {
            _fx.AddChild(node);
        }

        _fx.Visible = false;
        sprite.AddChild(_fx);
        // The splashes lie over whatever was hit.
        _random.Randomize();
        _blots = new InkBlots(art) { Root = { ZIndex = 1 } };
        sprite.AddChild(_blots.Root);
        SetColours(FurnacePalette.From(FurnacePalette.FactoryGlow));
    }

    public void SetColours(FurnacePalette palette)
    {
        _palette = palette;
        Paint();
    }

    /// <summary>Colours everything for what is in the furnace now: the brew while the move runs, the Axebot's
    /// own colours otherwise.</summary>
    private void Paint()
    {
        EruptionBrew[] brews = Playing && _brews.Length > 0 ? _brews : [EruptionBrew.Molten];
        _strands = brews.Select(brew => BrewLook.Of(brew, _palette)).ToArray();
        _splashes = _strands.Select(strand => strand.Splash).ToArray();
        _pools = _strands.Any(strand => strand.Pools);
        _look = _strands[^1] with
        {
            Width = _strands.Max(strand => strand.Width), Glow = _strands.Max(strand => strand.Glow),
            Landing = _strands.Max(strand => strand.Landing), Embers = _strands.Any(strand => strand.Embers),
            Hot = _strands.Any(strand => strand.Hot)
        };

        // Each has its share of the stream, the newest twice as much as any other.
        int count = _strands.Length;
        float[] ends = new float[MaxStrands];
        float[] seen = new float[MaxStrands];
        Color[] cores = new Color[MaxStrands];
        Color[] bodies = new Color[MaxStrands];
        Color[] rims = new Color[MaxStrands];
        Color[] sheens = new Color[MaxStrands];
        float whole = count > 1 ? count + 1f : 1f;
        for (int i = 0; i < MaxStrands; i++)
        {
            BrewLook strand = _strands[Mathf.Min(i, count - 1)];
            ends[i] = i >= count - 1 ? 1f : (i + 1) / whole;
            seen[i] = strand.Seen;
            cores[i] = strand.Core;
            bodies[i] = strand.Body;
            rims[i] = strand.Edge;
            sheens[i] = strand.Sheen;
        }

        _jetMaterial.SetShaderParameter("strands", count);
        _jetMaterial.SetShaderParameter("cores", cores);
        _jetMaterial.SetShaderParameter("bodies", bodies);
        _jetMaterial.SetShaderParameter("rims", rims);
        _jetMaterial.SetShaderParameter("sheens", sheens);
        _jetMaterial.SetShaderParameter("seen", seen);
        _jetMaterial.SetShaderParameter("ends", ends);
        _jet.Width = JetWidth * _look.Width;

        FurnacePalette palette = _look.Furnace;
        _hatch.SetColours(palette);
        // What flies off it: of one brew, each drop goes from hot to cold; of several, each drop is one of
        // them and keeps its colour.
        Gradient? each = count > 1 ? OneOfEach(strand => strand.Body, _ => true, ends) : null;
        foreach (CpuParticles2D flying in new[] { _drops, _drips, _splash, _froth })
        {
            flying.ColorRamp = each == null ? _look.Flying : Fading;
            flying.ColorInitialRamp = each;
        }

        _sparks.ColorRamp = count > 1
            ? Fading
            : new Gradient { Offsets = [0f, 0.5f, 1f], Colors = [palette.Hot, palette.Mid, new Color(palette.Deep, 0f)] };
        _sparks.ColorInitialRamp = count > 1 ? OneOfEach(strand => strand.Furnace.Mid, _ => true, ends) : null;
        bool manyBurn = _strands.Count(strand => strand.Embers) > 1;
        _embers.ColorRamp = manyBurn
            ? Fading
            : new Gradient { Offsets = [0f, 0.6f, 1f], Colors = [palette.Hot, palette.Mid, new Color(palette.Deep, 0f)] };
        _embers.ColorInitialRamp = manyBurn ? OneOfEach(strand => strand.Furnace.Mid, strand => strand.Embers, null) : null;
    }

    /// <summary>A colour for a speck to be born with: one strand's or another's, never between two.</summary>
    /// <param name="colour">Which of a strand's colours.</param>
    /// <param name="counts">Which strands take part.</param>
    /// <param name="ends">Where each strand's share ends; null gives every strand that takes part the same.</param>
    private Gradient OneOfEach(Func<BrewLook, Color> colour, Func<BrewLook, bool> counts, float[]? ends)
    {
        List<float> offsets = [];
        List<Color> colours = [];
        BrewLook[] taking = _strands.Where(counts).ToArray();
        for (int i = 0; i < taking.Length; i++)
        {
            offsets.Add(i == 0 ? 0f : ends != null ? ends[i - 1] : i / (float)taking.Length);
            colours.Add(colour(taking[i]));
        }

        return new Gradient
        {
            InterpolationMode = Gradient.InterpolationModeEnum.Constant, Offsets = offsets.ToArray(), Colors = colours.ToArray()
        };
    }

    /// <summary>Starts the move from the top.</summary>
    /// <param name="target">What to hit, in screen (canvas) coordinates; null throws the gush straight ahead.</param>
    /// <param name="brews">What comes out: the brews of the discs in the furnace, oldest first; none (or
    /// null) is plain molten metal.</param>
    /// <param name="sweepTo">If given, the gush is swept from the target along to here while it lasts.</param>
    /// <param name="again">True for another eruption straight after one: if one is still running, the body goes
    /// from the pose it is in into a build-up already under way, so the second comes
    /// <see cref="AgainFrom"/> seconds sooner. The moments named by <see cref="HitTime"/> and
    /// <see cref="Length"/> come that much sooner too.</param>
    public void Start(Vector2? target, IReadOnlyList<EruptionBrew>? brews = null, Vector2? sweepTo = null, bool again = false)
    {
        bool carry = again && Playing;
        if (carry)
        {
            for (int i = 0; i < _tracks.Length; i++)
            {
                _carried[i] = _tracks[i].Curve.At(_time);
            }
        }

        Stop();
        _aim = target;
        _sweep = target == null ? null : sweepTo;
        _hasCrab = brews?.Contains(EruptionBrew.Volley) == true;
        _brews = (brews ?? []).Where(brew => brew != EruptionBrew.Molten).Distinct().TakeLast(MaxStrands).ToArray();
        _time = carry ? AgainFrom : 0f;
        _carryFrom = carry ? AgainFrom : -1f;
        _last = -1f;
        _nextBlot = HitTime;
        _nextPool = HitTime + 0.04f;
        Paint();
        _warm = 0;
        _fx.Visible = true;
        _fx.Modulate = Colors.White;
        _flash.Visible = false;
        _ring.Visible = false;
        _hatch.Warm(false);
        _hatch.Engage(true);
    }

    /// <summary>Cuts the move short and puts everything back.</summary>
    public void Stop()
    {
        if (!Playing)
        {
            return;
        }

        _time = -1f;
        Paint();
        _puppet.Clear();
        _hatch.SetOpen(0f);
        _hatch.Engage(false);
        _fx.Visible = false;
        foreach (CpuParticles2D particles in new[] { _drops, _froth, _drips, _splash, _sparks, _embers, _steam })
        {
            particles.Emitting = false;
        }
    }

    /// <summary>The body's part. Call once the animation has posed the sprite and before the runtime works
    /// out where everything ends up.</summary>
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

        // Pressure: the whole machine shudders harder and harder until the grate goes.
        float pressure = Window(t, 0.06f, 0.36f, 0.3f, 0.05f);
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 108f) * 16f * pressure);
        _puppet.Add(_body, BonePuppet.Channel.Rotation, Mathf.Sin(t * 91f + 1f) * 1.1f * pressure);

        // The kick of the gush: a hard buzz through the body, the thrown arms flapping in it.
        float kick = Window(t, Burst, Cut, 0.03f, 0.2f);
        _puppet.Add(_cog, BonePuppet.Channel.X, (Mathf.Sin(t * 139f) * 13f + Mathf.Sin(t * 61f) * 9f) * kick);
        _puppet.Add(_cog, BonePuppet.Channel.Y, Mathf.Sin(t * 117f + 2f) * 9f * kick);
        _puppet.Add(_body, BonePuppet.Channel.Rotation, Mathf.Sin(t * 83f) * 0.9f * kick);
        _puppet.Add(_armR, BonePuppet.Channel.Rotation, Mathf.Sin(t * 47f) * 3f * kick);
        _puppet.Add(_forearmR, BonePuppet.Channel.Rotation, Mathf.Sin(t * 53f + 1f) * 5f * kick);
        _puppet.Add(_armL, BonePuppet.Channel.Rotation, Mathf.Sin(t * 44f + 2f) * 2.5f * kick);
        _puppet.Add(_forearmL, BonePuppet.Channel.Rotation, Mathf.Sin(t * 57f) * 5f * kick);

        // Carapace Eruption: catch the recoil with the hammer arm and brace as the grate closes.
        // Let the combat HUD show the actual Block (which may be modified by other effects).
        if (_hasCrab)
        {
            float brace = Window(t, 1.01f, 1.42f, 0.22f, 0.29f);
            float catchUp = Window(t, 1.09f, 1.45f, 0.2f, 0.24f);
            _puppet.Add(_cog, BonePuppet.Channel.Y, -72f * brace);
            _puppet.Add(_body, BonePuppet.Channel.Rotation, 4f * brace);
            _puppet.Add(_armL, BonePuppet.Channel.Rotation, 14f * brace);
            _puppet.Add(_forearmL, BonePuppet.Channel.Rotation, -26f * catchUp);
        }

        // The grate chatters on its seat before it flies open.
        float chatter = pressure * 0.045f * (0.5f + 0.5f * Mathf.Sin(t * 120f));
        _hatch.SetOpen(Mathf.Max(Door.At(t), t < Burst ? chatter : 0f));
        _hatch.SetFire(Furnace.At(t), t);

        if (Crossed(0.39f))
        {
            Tell("open");
        }

        if (Crossed(Burst))
        {
            Tell("burst");
        }

        if (Crossed(HitTime))
        {
            Tell("hit");
        }

        if (Crossed(Cut))
        {
            Tell("dry");
        }

        if (Crossed(Slam))
        {
            Tell("slam");
        }
    }

    /// <summary>The effects' part. Call once the runtime has worked out where everything is.</summary>
    public void Draw()
    {
        _blots.Update((float)_sprite.GetProcessDeltaTime());
        if (!Playing)
        {
            return;
        }

        float t = _time;
        BrewLook look = _look;
        FurnacePalette lit = look.Furnace;
        // Something that does not burn does not blaze when the grate goes, either.
        bool cold = !look.Embers && !look.Hot;
        Vector2 mouth = _hatch.MouthPosition;
        // Where to: aimed at something on screen, or straight ahead. Fixed once the gush is under way; a
        // sweep then carries it along from there.
        if (t < Burst || _last < 0f)
        {
            Transform2D toSprite = _sprite.GetGlobalTransform().AffineInverse();
            _from = _aim is { } aim ? toSprite * aim : mouth + DefaultThrow;
            _to = _sweep is { } sweep ? toSprite * sweep : _from;
        }

        _target = _from.Lerp(_to, MoveCurve.Shape(Mathf.Clamp((t - HitTime) / (Cut - 0.1f - HitTime), 0f, 1f), Ease.InOut));

        Vector2 span = _target - mouth;
        float length = span.Length();
        Vector2 along = length > 1f ? span / length : Vector2.Left;
        Vector2 side = new(-along.Y, along.X);

        // The gush leaves the furnace level and drops on to its target: a curve with one bend.
        Vector2 bend = mouth + new Vector2(Mathf.Sign(span.X) * length * 0.5f, -length * 0.085f);
        for (int i = 0; i < JetPoints; i++)
        {
            float s = i / (float)(JetPoints - 1);
            Vector2 a = mouth.Lerp(bend, s);
            Vector2 b = bend.Lerp(_target, s);
            // A hose under pressure never holds still.
            float whip = (Mathf.Sin(s * 8f - t * 26f) * 70f + Mathf.Sin(s * 17f - t * 41f) * 30f) * s;
            _points[i] = a.Lerp(b, s) + side * whip;
        }

        _jet.Points = _points;
        float front = MoveCurve.Shape((t - Burst) / Reach, Ease.Out);
        float tail = Mathf.Clamp((t - Cut) / 0.16f, 0f, 1f);
        _jet.Visible = t >= Burst && tail < 1f;
        _jetMaterial.SetShaderParameter(Front, front * 1.09f);
        _jetMaterial.SetShaderParameter(Tail, tail * 1.09f - 0.09f);
        _jetMaterial.SetShaderParameter(Flow, t * 7.5f);
        // The line's first edge is on the left of the way it runs; the shine belongs on whichever is up.
        _jetMaterial.SetShaderParameter(Gloss, along.X < 0f ? 1f : -1f);

        bool gushing = t >= Burst && t < Cut;
        bool landing = t >= HitTime - 0.02f && t < Cut + 0.14f;

        _drops.Position = mouth + along * 250f;
        _drops.Direction = (along + Vector2.Up * 0.12f).Normalized();
        _drops.InitialVelocityMin = length * 0.9f;
        _drops.InitialVelocityMax = length * 2.6f;
        _drops.Emitting = gushing;

        _froth.Position = mouth + along * 60f;
        _froth.Direction = (along + Vector2.Up * 0.2f).Normalized();
        _froth.Emitting = t >= Burst - 0.02f && t < Cut + 0.04f;

        // Drips leave from under the part of the stream that is there at the moment.
        float from = Mathf.Max(0.06f, tail);
        float to = Mathf.Max(from, front * 0.92f);
        for (int i = 0; i < _dripPoints.Length; i++)
        {
            float s = Mathf.Lerp(from, to, (i + 0.5f) / _dripPoints.Length);
            _dripPoints[i] = _points[Mathf.Clamp(Mathf.RoundToInt(s * (JetPoints - 1)), 0, JetPoints - 1)] + Vector2.Down * 150f;
        }

        _drips.EmissionPoints = _dripPoints;
        _drips.Direction = along;
        _drips.InitialVelocityMin = length * 0.5f;
        _drips.InitialVelocityMax = length * 1.3f;
        _drips.Emitting = t >= Burst + 0.06f && t < Cut + 0.1f;

        _splash.Position = _target;
        _splash.Direction = (-along * 0.55f + Vector2.Up).Normalized();
        _splash.Emitting = landing;

        _embers.Position = mouth.Lerp(_target, 0.5f) + Vector2.Up * 250f;
        _embers.EmissionRectExtents = new Vector2(length * 0.5f, 220f);
        _embers.Emitting = gushing && look.Embers;

        _sparks.Position = mouth;
        _sparks.Direction = along;
        _steam.Position = mouth;
        if (Crossed(Burst))
        {
            _sparks.Restart();
            _sparks.Emitting = true;
        }

        if (Crossed(Slam))
        {
            _steam.Restart();
            _steam.Emitting = true;
        }

        // Light: on the Axebot's own front, and where the metal lands.
        float glow = Glow.At(t) * (0.9f + 0.1f * Mathf.Sin(t * 70f));
        _glow.Position = mouth + along * 120f;
        _glow.Scale = Vector2.One * (13f + 4f * glow);
        _glow.Modulate = new Color(lit.Mid, look.Glow * glow);
        float landed = Window(t, HitTime, Cut + 0.12f, 0.04f, 0.25f);
        _targetGlow.Position = _target;
        _targetGlow.Scale = Vector2.One * 15f;
        _targetGlow.Modulate = new Color(lit.Mid, look.Landing * landed);

        // Where it lands it splashes, again and again while it comes, each splash gone almost as it is
        // seen; and wet stuff splashes on the floor underneath too.
        if (t >= HitTime && t < Cut + 0.08f)
        {
            while (_nextBlot <= t)
            {
                BlotLook splash = _splashes[_random.RandiRange(0, _splashes.Length - 1)];
                bool first = _nextBlot <= HitTime;
                Vector2 off = new Vector2(_random.RandfRange(-430f, 430f), _random.RandfRange(-560f, 470f)) * (first ? 0.2f : 1f);
                _blots.Throw(_target + off, first ? 1150f : _random.RandfRange(520f, 880f), splash,
                    first ? 0.5f : _random.RandfRange(0.3f, 0.42f));
                _nextBlot += 0.085f;
            }

            while (_pools && _nextPool <= t)
            {
                BlotLook pool = _splashes[_random.RandiRange(0, _splashes.Length - 1)];
                Vector2 off = new(_random.RandfRange(-320f, 320f), FloorBelow + _random.RandfRange(-40f, 40f));
                _blots.Throw(_target + off, _random.RandfRange(700f, 1000f), pool, 0.45f, lying: true);
                _nextPool += 0.2f;
            }
        }

        // The moment the grate goes: a white burst and a ring of hot air running out ahead of the metal.
        float burst = (t - Burst) / 0.14f;
        _flash.Visible = burst is >= 0f and < 1f;
        if (_flash.Visible)
        {
            float grown = MoveCurve.Shape(burst, Ease.Out);
            _flash.Position = mouth + along * 150f;
            _flash.Scale = Vector2.One * Mathf.Lerp(5f, 19f, grown);
            // Molten metal blazes white for that moment; a boss's brew, less, and in its own colour.
            bool plain = _brews.Length == 0;
            _flash.Modulate = new Color(cold ? lit.Mid : plain ? lit.Hot : lit.Mid.Lerp(lit.Hot, 0.35f),
                (cold ? 0.6f : plain ? 1f : 0.8f) * (1f - burst * burst));
        }

        float wave = (t - Burst) / 0.3f;
        _ring.Visible = wave is >= 0f and < 1f;
        if (_ring.Visible)
        {
            float grown = MoveCurve.Shape(wave, Ease.Out);
            _ring.Position = mouth + along * Mathf.Lerp(100f, 1700f, grown);
            _ring.Rotation = along.Angle();
            // Seen edge-on: tall and narrow.
            _ring.Scale = new Vector2(0.32f, 1f) * Mathf.Lerp(2f, 9.5f, grown);
            _ring.Modulate = new Color(cold ? lit.Mid : lit.Hot, 0.8f * (1f - wave));
        }

        // Hot air over the whole stretch, rising.
        float heat = Haze && look.Hot ? Heat.At(t) : 0f;
        _haze.Visible = heat > 0.01f;
        _hazeCopy.Visible = _haze.Visible;
        if (_haze.Visible)
        {
            float left = Mathf.Min(mouth.X, _target.X) - 500f;
            float right = Mathf.Max(mouth.X, _target.X) + 500f;
            float top = Mathf.Min(mouth.Y, _target.Y) - 1900f;
            float bottom = Mathf.Max(mouth.Y, _target.Y) + 600f;
            _haze.Position = new Vector2(left, top);
            _haze.Scale = new Vector2(right - left, bottom - top) / _haze.Texture.GetSize();
            _hazeMaterial.SetShaderParameter(Strength, heat);
            _hazeMaterial.SetShaderParameter(Rise, t * 1.3f);
        }
    }

    /// <summary>The first few frames of the sprite's life: everything is drawn once, all but invisible, so
    /// that the shaders are built then and not in the middle of the first eruption.</summary>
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
        _hatch.Warm(on);
        if (on)
        {
            for (int i = 0; i < JetPoints; i++)
            {
                _points[i] = new Vector2(-i * 10f, -1200f);
            }

            _jet.Points = _points;
            _jet.Visible = true;
            _jetMaterial.SetShaderParameter(Front, 1f);
            _haze.Visible = Haze;
            _hazeCopy.Visible = Haze;
            _haze.Position = new Vector2(-400f, -1400f);
            _haze.Scale = Vector2.One;
            _blots.Throw(new Vector2(0f, -1200f), 6f, InkColours.Blot, 0.05f);
        }
    }

    private void Tell(string beat) => Beat?.Invoke(beat);

    private bool Crossed(float moment) => _last < moment && _time >= moment;

    /// <summary>0 outside [from, to], 1 inside, with a ramp of the given length at each end.</summary>
    private static float Window(float time, float from, float to, float rampIn, float rampOut) =>
        Mathf.Clamp((time - from) / rampIn, 0f, 1f) * Mathf.Clamp((to - time) / rampOut, 0f, 1f);

    private static Curve Shape(params (float At, float Value)[] points)
    {
        Curve curve = new();
        foreach ((float at, float value) in points)
        {
            curve.AddPoint(new Vector2(at, value));
        }

        return curve;
    }
}
