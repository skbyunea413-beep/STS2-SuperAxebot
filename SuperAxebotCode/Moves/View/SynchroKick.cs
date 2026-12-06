using Godot;
using SuperAxebot.SuperAxebotCode.Select.View;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 싱크로 킥: the Axebot and its companion crouch as one and leap straight up, out of the top of the screen,
/// arms flung wide, and come straight down from the top of the leap side by side, feet first, onto the enemy.
/// A shock runs out from the blow, they push off it, turn over backwards in the air and land where they
/// stood.
///
/// Both are moved the same way: the picture as a whole (its place and how far it is tipped over) and its
/// bones, each by the same curves, so that they keep time. The companion is somebody else's picture and is put
/// back exactly as it was; if it is not an Axebot it still flies, in whatever pose it has.
///
/// Without a companion the Axebot does it alone, the same way.
///
/// When the kick is the finish (the caller says so: the blow that ends the last enemy standing) there is
/// more of it. While the two are out of sight above the screen the fight is covered for a moment by a
/// close-up of them (<see cref="SynchroCutIn"/>: only then, the user's wish, and only with a companion), and
/// they come down out of the upper corner instead. And it does not stop at the blow: the two
/// drive the enemy along the floor, grinding, sparks and streaks tearing back past them, while the view
/// closes in on it little by little; go through it and out the far side, leaving it a black shape; and land
/// there with their backs to it. A cross of light glints on it (as in 드릴 브레이크), the picture goes stark
/// for three frames, and it goes up in a blast far bigger than that move's, the view thrown back out, the two
/// of them black shapes against it. Then home, as ever.
///
/// The view is the whole screen's (the viewport's canvas transform): everything on it is drawn closer, the
/// cards and buttons too, and it is put back as the blast goes off, when the move stops, and if the Axebot
/// leaves the scene.
/// </summary>
public sealed class SynchroKick : IAxebotMove
{
    // The beats, in seconds, with the close-up left out (it is added to everything after CutAt).
    private const float Leap = 0.28f; // off the ground
    private const float Apex = 0.74f; // as high as they go
    private const float CutAt = 0.94f; // the close-up; then the dive
    private const float DiveFor = 0.26f;
    private const float Hit = CutAt + DiveFor;
    private const float Press = 0.26f; // feet on the enemy
    private const float HitStop = 0.09f; // ...the first of it stock still, as the blow lands
    private const float DigFor = 0.1f; // a finishing kick sinks in this fast, and goes straight on
    private const float Off = Hit + Press;
    private const float FlipFor = 0.58f;
    private const float Land = Off + FlipFor;
    private const float End = Land + 0.34f;

    // Sizes, in the rig's units (about 0.15 of a screen pixel each in a fight).
    private const float Middle = 1300f; // from the feet up to the middle of the body
    private const float Tall = 2800f; // from the feet to the top of the head
    private const float RiseMost = 2500f; // how high they leap, room allowing
    private const float FootReach = 1350f; // from the middle of the body to the kicking foot
    private const float DiveLength = 7800f; // how far off the dive after the close-up starts

    // A finishing kick, from the feet landing (seconds; it then goes on from Off as ever).
    private const float GrindFor = 1.15f; // driving the enemy along the floor
    private const float ThroughFor = 0.1f; // through it and out the far side
    private const float Landed = GrindFor + ThroughFor;
    private const float BoomAfter = 0.66f; // standing beyond it, backs turned, before it goes up
    private const float GlintAt = 0.14f; // ...the cross of light strikes it this long after they land
    private const float StarkFor = 0.13f; // ...and the last of it is three stark frames
    private const float DarkFor = 1.3f; // black against the blast
    private const float ZoomMost = 1.55f; // how far the view has closed in by the time it goes up
    private const float FinishFor = Landed + BoomAfter + DarkFor;
    private const float GrindTick = 0.09f; // the grind is felt this often
    private const float GrindPush = 190f; // how far the enemy is driven, in screen pixels at fight size
    private const float BlastSize = 2.7f; // the blast that ends it, against the one in 드릴 브레이크

    // The blasts that follow it: seconds after, where from it (screen pixels at fight size, +X the way the
    // kick goes), and how big against that move's.
    private static readonly (float After, Vector2 Off, float Size)[] MoreBlasts =
    [
        (0.09f, new Vector2(-330f, -200f), 2f),
        (0.2f, new Vector2(240f, -330f), 2.2f)
    ];
    private const float Slope = 40f; // ...and how steeply it comes down, in degrees below level
    private const float PressIn = 90f; // how far the feet sink into the enemy
    private const float FollowIn = 330f; // ...and how far they follow it as an ordinary kick sends it back
    private const float KnockFar = 170f; // how far an ordinary kick sends it, in screen pixels at fight size
    private const float KnockTilt = 13f; // ...and how far over it rocks, in degrees
    private const float KnockOut = 0.08f; // ...sent that far in this long
    private const float KnockHeld = 0.14f; // ...left there
    private const float KnockBack = 0.42f; // ...and back on its feet where it was
    private const float FlipHeight = 1500f; // how far above a straight line home the turn in the air goes

    private static readonly StringName BeforePose = "before_world_transforms_change";
    private static readonly StringName GetSkeleton = "get_skeleton";
    private static readonly Color Dusty = new(0.84f, 0.78f, 0.7f);
    private static readonly Color Silhouette = new(0.05f, 0.02f, 0.04f);

    // ---- The body ---------------------------------------------------------------------------------------
    // Offsets from the idle loop, the same for both. Crouch (to Leap); thrown open in the air, back arched,
    // one knee up and the other leg trailing (to CutAt); the kick: one leg driven straight out, the other
    // tucked, arms flung back (to Off); curled up for the turn in the air; and the landing taken in the knees.

    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Body =
    [
        ("cog", BonePuppet.Channel.Y, new MoveCurve(
            new Key(0f, 0f), new Key(0.2f, -190f, Ease.Out), new Key(Leap, -205f, Ease.Linear),
            new Key(Leap + 0.08f, 70f, Ease.Out), new Key(CutAt, 40f), new Key(Land - 0.02f, 40f),
            new Key(Land + 0.07f, -170f, Ease.Out), new Key(End, 0f))),
        ("body", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.2f, 15f, Ease.Out), new Key(Leap, 17f, Ease.Linear),
            new Key(Leap + 0.14f, -13f, Ease.Back), new Key(CutAt, -10f), new Key(CutAt + 0.04f, 8f), new Key(Off, 8f),
            new Key(Off + 0.16f, 22f, Ease.Out), new Key(Land - 0.08f, 18f), new Key(Land + 0.07f, 12f, Ease.Out),
            new Key(End, 0f))),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.2f, 10f, Ease.Out), new Key(Leap + 0.02f, 12f, Ease.Linear),
            new Key(Leap + 0.17f, -17f, Ease.Back), new Key(CutAt, -13f), new Key(CutAt + 0.04f, 16f), new Key(Off, 16f),
            new Key(Off + 0.16f, 14f), new Key(Land + 0.09f, 10f, Ease.Out), new Key(End, 0f))),
        // The axe arm, nearest the viewer: up and behind.
        ("arm_upper_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.2f, -18f, Ease.Out), new Key(Leap, -21f, Ease.Linear),
            new Key(Leap + 0.13f, 200f, Ease.Out), new Key(CutAt, 190f), new Key(CutAt + 0.04f, 165f), new Key(Off, 160f),
            new Key(Off + 0.18f, 30f), new Key(Land - 0.06f, 20f), new Key(Land + 0.08f, 55f, Ease.Out), new Key(End, 0f))),
        ("arm_lower_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.2f, -30f, Ease.Out), new Key(Leap + 0.01f, -34f, Ease.Linear),
            new Key(Leap + 0.17f, 48f, Ease.Back), new Key(CutAt, 40f), new Key(CutAt + 0.04f, 28f), new Key(Off, 26f),
            new Key(Off + 0.18f, -20f), new Key(Land + 0.08f, 20f), new Key(End, 0f))),
        ("axe", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(Leap, 0f), new Key(Leap + 0.2f, 32f, Ease.Back), new Key(Off, 24f), new Key(Off + 0.2f, 0f), new Key(End, 0f))),
        // The hammer arm, on the far side: forward and up.
        ("arm_upper_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.2f, -14f, Ease.Out), new Key(Leap, -16f, Ease.Linear),
            new Key(Leap + 0.13f, -62f, Ease.Out), new Key(CutAt, -54f), new Key(CutAt + 0.04f, -100f), new Key(Off, -96f),
            new Key(Off + 0.18f, -10f), new Key(Land - 0.06f, -6f), new Key(Land + 0.08f, -30f, Ease.Out), new Key(End, 0f))),
        ("arm_lower_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.2f, -25f, Ease.Out), new Key(Leap + 0.01f, -28f, Ease.Linear),
            new Key(Leap + 0.17f, 64f, Ease.Back), new Key(CutAt, 56f), new Key(CutAt + 0.04f, 36f), new Key(Off, 34f),
            new Key(Off + 0.18f, -16f), new Key(Land + 0.08f, 16f), new Key(End, 0f))),
        // The feet (the rig faces left: +x is behind it, +y is up). The near one: knee up in the leap, then the
        // one that kicks.
        ("leg_ik_r", BonePuppet.Channel.X, new MoveCurve(
            new Key(Leap, 0f), new Key(Leap + 0.14f, -440f, Ease.Out), new Key(CutAt, -400f), new Key(CutAt + 0.04f, -160f),
            new Key(Off, -160f), new Key(Off + 0.15f, -80f), new Key(Land - 0.05f, -40f), new Key(Land + 0.02f, 0f, Ease.In))),
        ("leg_ik_r", BonePuppet.Channel.Y, new MoveCurve(
            new Key(Leap, 0f), new Key(Leap + 0.14f, 640f, Ease.Out), new Key(CutAt, 600f), new Key(CutAt + 0.04f, -380f),
            new Key(Off, -380f), new Key(Off + 0.15f, 480f, Ease.Out), new Key(Land - 0.06f, 380f), new Key(Land + 0.02f, 0f, Ease.In))),
        // The far one: trailing behind in the leap, tucked in the kick.
        ("leg_l_ik", BonePuppet.Channel.X, new MoveCurve(
            new Key(Leap, 0f), new Key(Leap + 0.16f, 640f, Ease.Out), new Key(CutAt, 580f), new Key(CutAt + 0.04f, -60f),
            new Key(Off, -60f), new Key(Land - 0.05f, -40f), new Key(Land + 0.02f, 0f, Ease.In))),
        ("leg_l_ik", BonePuppet.Channel.Y, new MoveCurve(
            new Key(Leap, 0f), new Key(Leap + 0.16f, 240f, Ease.Out), new Key(CutAt, 280f), new Key(CutAt + 0.04f, 680f),
            new Key(Off, 680f), new Key(Off + 0.15f, 520f), new Key(Land - 0.06f, 380f), new Key(Land + 0.02f, 0f, Ease.In)))
    ];

    /// <summary>How much of the leap's height they have: fast off the ground and hardly slowing. The height is
    /// set so that they are out of the top of the screen at <see cref="Gone"/> of it, still going.</summary>
    private static readonly MoveCurve Rise = new(new Key(Leap, 0f), new Key(CutAt, 1f, Ease.Out));

    private const float Gone = 0.7f;

    // The streaks tearing back past the grind: a band of them across the screen at the height of the blow.
    private const string StreakPaint = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform sampler2D grain : repeat_enable, filter_linear;
        uniform vec4 lit : source_color = vec4(1.0, 0.75, 0.4, 1.0);
        uniform vec2 middle = vec2(0.5);
        uniform float shape = 1.78;
        uniform float way = 1.0;
        uniform float clock = 0.0;
        uniform float strength = 0.0;

        void fragment() {
            vec2 spot = (UV - middle) * vec2(shape, 1.0);
            float along = spot.x * way;
            float dark = smoothstep(0.64, 0.66, texture(grain, vec2(along * 0.02 + clock * 5.0, spot.y * 5.0)).r);
            float bright = smoothstep(0.72, 0.74, texture(grain, vec2(along * 0.02 + clock * 6.3 + 0.5, spot.y * 6.4 + 0.3)).r);
            // Thick where the blow is, thinning away above, below and far along.
            float near = (1.0 - smoothstep(0.08, 0.36, abs(spot.y))) * (1.0 - smoothstep(0.3, 0.85, abs(spot.x)));
            vec3 colour = mix(vec3(0.13, 0.03, 0.05), lit.rgb, bright);
            COLOR = vec4(colour, max(dark * 0.62, bright * 0.88) * near * strength);
        }
        """;

    // The three stark frames before the blast: thick rays standing out from the enemy, a different lot each frame.
    private const string RayPaint = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform sampler2D grain : repeat_enable, filter_linear;
        uniform vec4 ink : source_color = vec4(0.05, 0.02, 0.04, 1.0);
        uniform vec2 middle = vec2(0.5);
        uniform float shape = 1.78;
        uniform float seed = 0.0;

        void fragment() {
            vec2 spot = (UV - middle) * vec2(shape, 1.0);
            float far = length(spot);
            float round = atan(spot.y, spot.x) / 6.2832;
            float ray = step(0.53, texture(grain, vec2(round * 3.0 + seed, seed * 0.37)).r);
            // Each starts its own way out from the middle.
            float from = 0.1 + 0.3 * texture(grain, vec2(round * 7.0, seed + 0.5)).r;
            COLOR = vec4(ink.rgb, ray * step(from, far));
        }
        """;

    private static readonly StringName InkName = "ink";
    private static readonly StringName SeedName = "seed";
    private static readonly StringName MiddleName = "middle";
    private static readonly StringName ShapeName = "shape";
    private static readonly StringName WayName = "way";
    private static readonly StringName ClockName = "clock";
    private static readonly StringName StrengthName = "strength";

    /// <summary>How far the whole figure is tipped toward the enemy in the leap, in degrees.</summary>
    private static readonly MoveCurve LeapTip = new(new Key(Leap, 0f), new Key(Leap + 0.16f, -17f, Ease.Out), new Key(CutAt, -9f));

    /// <summary>How much of its shadow each has: none once it is well off the floor, back as it lands.</summary>
    private static readonly MoveCurve Shadow = new(
        new Key(Leap, 1f), new Key(Leap + 0.2f, 0f, Ease.Out), new Key(Land - 0.07f, 0f), new Key(Land, 1f, Ease.In));

    /// <summary>One of the two: its picture, where it stood, and where its kick takes it.</summary>
    private sealed class Flyer
    {
        public required Node2D Node;
        public BonePuppet? Puppet; // null: moved as a whole only
        public int[] Bones = [];
        public Vector2 HomePosition; // its own place, turn and size in its parent, as it was
        public float HomeRotation;
        public Vector2 HomeScale;
        public float HomeSkew;
        public GodotObject? ShadowSlot;
        public Color ShadowColour;
        public Transform2D Home; // ...and on the screen
        public Transform2D ToParent; // from the screen into its parent
        public Vector2 Centre; // the middle of its body as it stood, on the screen
        public int Z;
        public Vector2 From; // the dive: the middle of the body at its start...
        public Vector2 Contact; // ...and as the foot lands
        public Vector2 Way; // which way the dive goes
        public float Lean; // how far it is tipped over in the dive, in degrees toward the enemy
        public Vector2 Beyond; // a finishing kick: the middle of the body where it lands past the enemy
        public Color Tint; // its picture's own tint, as it was
        public Callable Hook;
        public bool Hooked;
    }

    private readonly Node2D _sprite;
    private readonly GodotObject _skeleton;
    private readonly BonePuppet _puppet;
    private readonly int[] _heroBones;
    private readonly Node2D _front = new() { TopLevel = true, Visible = false };
    private readonly SelectImpact _impact;
    private readonly FurnaceBlast _blast;
    private readonly FurnaceBlast[] _moreBlasts;
    private readonly Node2D _glint = new() { Visible = false };
    private readonly Sprite2D _glintA;
    private readonly Sprite2D _glintB;
    private readonly ColorRect _rays;
    private readonly ShaderMaterial _rayPaint;
    private FurnacePalette _palette = FurnacePalette.From(FurnacePalette.FactoryGlow);
    private Viewport? _view;
    private Transform2D _viewHome;
    private bool _viewMoved;
    private readonly ColorRect _streaks;
    private readonly ShaderMaterial _streakPaint;
    private readonly CpuParticles2D _sparks;
    private readonly CpuParticles2D[] _dust = new CpuParticles2D[2];
    private readonly RandomNumberGenerator _random = new();

    private Flyer? _hero;
    private Flyer? _buddy;
    private Node2D? _victim;
    private Transform2D _victimHome;
    private Color _victimTint;
    private float _clock = -1f;
    private float _s; // the clock with the close-up taken out
    private float _lastS;
    private float _lastClock;
    private float _delta;
    private float _cutFor;
    private bool _finishing;
    private float _f = -1f; // a finishing kick: seconds since the feet landed; -1 before, and in any other kick
    private float _lastF = -1f;
    private Vector2 _gone; // ...and the middle of the enemy where it is driven to
    private Vector2 _screen;
    private float _unit = 0.15f;
    private float _side = 1f; // which side the enemy is on, on the screen: 1 right, -1 left
    private float _rise;
    private Vector2 _aim;

    /// <summary>The beats of the move as they pass: "leap", "cut" (the close-up begins), "kick" (its second
    /// picture), "dive" (back in the fight, coming down), "hit", "off" (they push off the enemy), "land",
    /// "end". When it is the finishing blow, after "hit": "grind" over and over as they drive the enemy along,
    /// "pierce" as they go through it, "beyond" as they land past it, "glint" as the cross of light strikes it,
    /// "stark" as the picture goes stark, and "boom" for each blast as it goes up (three); then "off" and the
    /// rest.</summary>
    public event Action<string>? Beat;

    /// <summary>The close-up. Whoever sets the moves up puts its <see cref="SynchroCutIn.Node"/> in front of
    /// everything and gives it its pictures; without that the move plays without it.</summary>
    public SynchroCutIn CutIn { get; }

    /// <summary>What a finishing kick does to the whole screen behind the fighters (the light going down,
    /// streaks tearing past, the flash of the blast): put its <see cref="MoveBackdrop.Node"/> there; without
    /// that it plays on the fight as it is.</summary>
    public MoveBackdrop Backdrop { get; }

    /// <summary>Seconds from the start of the play now running (or the last one) until the kick lands.</summary>
    public float HitTime { get; private set; } = Hit;

    /// <summary>Seconds until both are back in their idle stance.</summary>
    public float Length { get; private set; } = End;

    public bool Playing => _clock >= 0f;

    public SynchroKick(Node2D sprite, GodotObject skeleton, BonePuppet puppet, MoveArt art)
    {
        _sprite = sprite;
        _skeleton = skeleton;
        _puppet = puppet;
        _heroBones = Body.Select(row => puppet.Bone(row.Bone)).ToArray();
        CutIn = new SynchroCutIn(art);

        // What the blow throws out is drawn on the screen itself, wherever the caller wants it layered.
        sprite.AddChild(_front);
        _impact = new SelectImpact(art, 0.8f, 4000f);
        _front.AddChild(_impact.Root);
        Backdrop = new MoveBackdrop(art);
        // Blasts this size would wash the whole screen white with their light and hide their own fire.
        _blast = new FurnaceBlast(art) { Glare = 0.4f };
        _front.AddChild(_blast.Root);
        _moreBlasts = MoreBlasts.Select(_ => new FurnaceBlast(art) { Glare = 0.25f }).ToArray();
        foreach (FurnaceBlast more in _moreBlasts)
        {
            _front.AddChild(more.Root);
        }

        // The cross of light that glints on the enemy before it goes up: two long thin strokes.
        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _glintA = new Sprite2D { Texture = art.Streak, Material = add, Rotation = Mathf.DegToRad(24f) };
        _glintB = new Sprite2D { Texture = art.Streak, Material = add, Rotation = Mathf.DegToRad(114f) };
        _glint.AddChild(_glintA);
        _glint.AddChild(_glintB);
        _front.AddChild(_glint);
        _rayPaint = new ShaderMaterial { Shader = new Shader { Code = RayPaint } };
        _rayPaint.SetShaderParameter("grain", art.Noise);
        _rays = new ColorRect { Material = _rayPaint, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _front.AddChild(_rays);
        // Whatever becomes of the Axebot, the view is not left closed in.
        sprite.TreeExiting += ViewHome;
        _streakPaint = new ShaderMaterial { Shader = new Shader { Code = StreakPaint } };
        _streakPaint.SetShaderParameter("grain", art.Noise);
        _streaks = new ColorRect { Material = _streakPaint, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _front.AddChild(_streaks);
        _sparks = new CpuParticles2D
        {
            Emitting = false, Amount = 46, Lifetime = 0.34f, Texture = art.Streak, Spread = 30f, Gravity = new Vector2(0f, 900f),
            InitialVelocityMin = 700f, InitialVelocityMax = 1700f, ScaleAmountMin = 0.5f, ScaleAmountMax = 1.3f,
            ParticleFlagAlignY = true, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0.2f))
        };
        _front.AddChild(_sparks);
        for (int i = 0; i < _dust.Length; i++)
        {
            _dust[i] = new CpuParticles2D
            {
                Emitting = false, OneShot = true, Explosiveness = 0.9f, Amount = 14, Lifetime = 0.55f, Texture = art.Soft,
                Direction = Vector2.Up, Spread = 85f, Gravity = new Vector2(0f, -40f), InitialVelocityMin = 60f,
                InitialVelocityMax = 300f, DampingMin = 300f, DampingMax = 500f, ScaleAmountMin = 0.25f, ScaleAmountMax = 0.6f,
                ScaleAmountCurve = MoveKit.Shape((0f, 0.4f), (0.4f, 1f), (1f, 1.2f)),
                ColorRamp = new Gradient
                {
                    Offsets = [0f, 0.2f, 1f],
                    Colors = [new Color(Dusty, 0f), new Color(Dusty, 0.42f), new Color(Dusty, 0f)]
                }
            };
            _front.AddChild(_dust[i]);
        }
    }

    public void SetColours(FurnacePalette palette)
    {
        CutIn.SetColours(palette);
        _palette = palette;
        Backdrop.SetColours(palette);
        _blast.SetColours(palette);
        foreach (FurnaceBlast more in _moreBlasts)
        {
            more.SetColours(palette);
        }
        _streakPaint.SetShaderParameter("lit", palette.Mid.Lerp(palette.Hot, 0.4f));
        _sparks.ColorRamp = new Gradient
        {
            Offsets = [0f, 0.5f, 1f],
            Colors = [palette.Hot, palette.Mid, new Color(palette.Deep, 0f)]
        };
    }

    /// <summary>Starts the move from the top.</summary>
    /// <param name="target">The middle of the enemy, in screen (canvas) coordinates; null kicks at nothing.</param>
    /// <param name="victim">The enemy's body: knocked by the blow, then put back where it was.</param>
    /// <param name="buddy">The companion's picture, which does everything the Axebot does; null and the
    /// Axebot kicks alone.</param>
    /// <param name="layer">What the shock of the blow is drawn on: something in front of the fighters. Null
    /// draws it where the Axebot is drawn.</param>
    /// <param name="finish">The kick is the finish: the close-up is shown (with a companion, if it has its
    /// pictures), and the kick grinds the enemy along, goes through it and leaves it to blow up behind them.
    /// <see cref="HitTime"/> is then the moment it blows up.</param>
    public void Start(Vector2? target, Node2D? victim, Node2D? buddy = null, Node? layer = null, bool finish = false)
    {
        Stop();
        _random.Randomize();
        _hero = Seat(_sprite, _skeleton, _puppet, _heroBones);
        _unit = _hero.Home.BasisXform(Vector2.Right).Length();
        bool facesRight = _hero.Home.BasisXform(Vector2.Left).X > 0f;
        _aim = target ?? _hero.Centre + new Vector2((facesRight ? 1f : -1f) * 5200f * _unit, 0f);
        _side = _aim.X >= _hero.Centre.X ? 1f : -1f;

        _buddy = null;
        if (buddy != null && GodotObject.IsInstanceValid(buddy) && buddy != _sprite)
        {
            GodotObject? skeleton = buddy.HasMethod(GetSkeleton) ? buddy.Call(GetSkeleton).AsGodotObject() : null;
            BonePuppet? puppet = skeleton == null ? null : new BonePuppet(skeleton);
            _buddy = Seat(buddy, skeleton, puppet, puppet == null ? [] : Body.Select(row => puppet.Bone(row.Bone)).ToArray());
            if (puppet != null)
            {
                _buddy.Hook = Callable.From((GodotObject _) => PoseBuddy());
                buddy.Connect(BeforePose, _buddy.Hook);
                _buddy.Hooked = true;
            }
        }

        _victim = target == null || victim == null || !GodotObject.IsInstanceValid(victim) ? null : victim;
        if (_victim != null)
        {
            _victimHome = _victim.GlobalTransform;
            _victimTint = _victim.Modulate;
        }

        _finishing = finish && target != null;
        _cutFor = _finishing && _buddy != null && CutIn.Ready ? SynchroCutIn.Length : 0f;
        HitTime = Hit + _cutFor + (_finishing ? Landed + BoomAfter : 0f);
        Length = End + _cutFor + (_finishing ? FinishFor - Press : 0f);
        _f = -1f;
        _lastF = -1f;
        _screen = _sprite.GetViewportRect().Size;
        _view = _sprite.GetViewport();
        _viewHome = _view.CanvasTransform;
        _viewMoved = false;

        // High enough that the lower of them, feet and all, is out of the top of the screen while still rising.
        float floor = Mathf.Max(_hero.Home.Origin.Y, _buddy?.Home.Origin.Y ?? float.MinValue);
        _rise = (floor + 500f * _unit) / Gone;

        // The Axebot's foot lands a little under the middle of the enemy, the companion's above it and behind.
        Plan(_hero, _aim + new Vector2(0f, 150f) * _unit);
        if (_buddy != null)
        {
            Plan(_buddy, _aim + new Vector2(-_side * 500f, -1000f) * _unit);
        }

        // A finishing kick ends past the enemy, as far as the screen lets them: the Axebot furthest.
        float size = _unit / 0.15f;
        _gone = _aim + new Vector2(_side * GrindPush * size, 0f);
        float furthest = Mathf.Clamp(_gone.X + _side * 380f * size, 150f * size, _screen.X - 150f * size);
        _hero.Beyond = new Vector2(furthest, _hero.Centre.Y);
        if (_buddy != null)
        {
            _buddy.Beyond = new Vector2(furthest - _side * 230f * size, _buddy.Centre.Y);
        }

        Node parent = layer ?? _sprite;
        if (_front.GetParent() != parent)
        {
            _front.GetParent()?.RemoveChild(_front);
            parent.AddChild(_front);
        }

        _front.GlobalTransform = Transform2D.Identity;
        _front.Visible = true;
        _clock = 0f;
        _s = 0f;
        _lastS = -1f;
        _lastClock = -1f;
    }

    public void Stop()
    {
        if (!Playing)
        {
            return;
        }

        _clock = -1f;
        _puppet.Clear();
        Unseat(_hero);
        Unseat(_buddy);
        _hero = null;
        _buddy = null;
        if (_victim != null && GodotObject.IsInstanceValid(_victim))
        {
            _victim.GlobalTransform = _victimHome;
            _victim.Modulate = _victimTint;
        }

        _victim = null;
        _front.Visible = false;
        _streaks.Visible = false;
        _sparks.Emitting = false;
        _blast.Hide();
        foreach (FurnaceBlast more in _moreBlasts)
        {
            more.Hide();
        }

        _glint.Visible = false;
        _rays.Visible = false;
        ViewHome();
        Backdrop.Hide();
        CutIn.Hide();
    }

    private static Flyer Seat(Node2D node, GodotObject? skeleton, BonePuppet? puppet, int[] bones)
    {
        Transform2D home = node.GetGlobalTransform();
        GodotObject? shadow = skeleton?.Call("find_slot", "shadow").AsGodotObject();
        return new Flyer
        {
            Node = node, Puppet = puppet, Bones = bones, Home = home, ToParent = node.Transform * home.AffineInverse(),
            HomePosition = node.Position, HomeRotation = node.Rotation, HomeScale = node.Scale, HomeSkew = node.Skew,
            Centre = home * new Vector2(0f, -Middle), Z = node.ZIndex, Tint = node.Modulate, ShadowSlot = shadow,
            ShadowColour = shadow?.Call("get_color").AsColor() ?? Colors.White
        };
    }

    private static void Unseat(Flyer? flyer)
    {
        if (flyer == null || !GodotObject.IsInstanceValid(flyer.Node))
        {
            return;
        }

        if (flyer.Hooked)
        {
            flyer.Node.Disconnect(BeforePose, flyer.Hook);
            flyer.Puppet?.Clear();
            flyer.Puppet?.Push();
        }

        // Each of the four as it was, not the transform as a whole: a mirrored picture handed back as one
        // matrix comes apart into a different turn and size, and whoever next sets one of them alone is caught.
        flyer.Node.Rotation = flyer.HomeRotation;
        flyer.Node.Scale = flyer.HomeScale;
        flyer.Node.Skew = flyer.HomeSkew;
        flyer.Node.Position = flyer.HomePosition;
        flyer.Node.ZIndex = flyer.Z;
        flyer.Node.Modulate = flyer.Tint;
        flyer.ShadowSlot?.Call("set_color", flyer.ShadowColour);
    }

    /// <summary>Works out a dive that ends with the kicking foot on a spot.</summary>
    private void Plan(Flyer flyer, Vector2 spot)
    {
        Vector2 top = flyer.Centre + new Vector2(0f, -_rise * Rise.At(CutAt));
        if (_cutFor > 0f)
        {
            // After the close-up nobody knows where they were: they come down out of the upper corner.
            float slope = Mathf.DegToRad(Slope);
            flyer.Way = new Vector2(_side * Mathf.Cos(slope), Mathf.Sin(slope));
            flyer.Contact = spot - flyer.Way * FootReach * _unit;
            flyer.From = flyer.Contact - flyer.Way * DiveLength * _unit;
        }
        else
        {
            // Straight from the top of the leap.
            flyer.Way = (spot - top).Normalized();
            flyer.Contact = spot - flyer.Way * FootReach * _unit;
            flyer.Way = (flyer.Contact - top).Normalized();
            flyer.From = top;
        }

        // Tipped back until its legs point the way it goes.
        float below = Mathf.RadToDeg(Mathf.Atan2(flyer.Way.Y, Mathf.Abs(flyer.Way.X)));
        flyer.Lean = -(90f - below);
    }

    private bool Crossed(float moment) => _lastS < moment && _s >= moment;

    public void Pose(float delta)
    {
        if (!Playing || _hero == null)
        {
            return;
        }

        _delta = delta;
        _lastClock = _clock;
        _clock += delta;
        _lastS = _s;
        _lastF = _f;
        _s = _clock < CutAt ? _clock : Mathf.Max(CutAt, _clock - _cutFor);
        if (_finishing && _s >= Hit)
        {
            // The kick is held while they grind, go through and stand against the blast; then on as ever.
            _f = _s - Hit;
            _s = _f < FinishFor ? Hit : Off + (_f - FinishFor);
        }

        if (_s >= End)
        {
            Beat?.Invoke("end");
            Stop();
            return;
        }

        SetBones(_hero);
        Place(_hero);
        if (_buddy != null)
        {
            if (GodotObject.IsInstanceValid(_buddy.Node))
            {
                Place(_buddy);
            }
            else
            {
                _buddy = null;
            }
        }

        if (_cutFor > 0f)
        {
            if (_lastClock < CutAt && _clock >= CutAt)
            {
                Beat?.Invoke("cut");
            }

            if (_lastClock < CutAt + SynchroCutIn.FacesFor && _clock >= CutAt + SynchroCutIn.FacesFor)
            {
                Beat?.Invoke("kick");
            }
        }

        if (_lastClock < CutAt + _cutFor && _clock >= CutAt + _cutFor)
        {
            Beat?.Invoke("dive");
        }

        foreach ((float at, string beat) in new[] { (Leap, "leap"), (Hit, "hit"), (Off, "off"), (Land, "land") })
        {
            if (!Crossed(at))
            {
                continue;
            }

            Beat?.Invoke(beat);
            if (beat == "hit" && _hero != null)
            {
                _impact.Strike(_aim, _hero.Way);
            }
            else if (beat == "land")
            {
                Puff(0, _hero?.Home.Origin);
                Puff(1, _buddy?.Home.Origin);
            }
        }

        if (_f >= 0f && _f < FinishFor)
        {
            Finishing();
        }
        else if (!_finishing && _victim != null && Crossed(Hit + HitStop))
        {
            // Sent back: dust where it stood and where it fetches up.
            Puff(0, _victimHome.Origin);
            Puff(1, _victimHome.Origin + new Vector2(_side * KnockFar * (_unit / 0.15f), 0f));
        }
    }

    private bool Passed(float moment) => _lastF < moment && _f >= moment;

    /// <summary>The beats of a finishing kick after the feet land.</summary>
    private void Finishing()
    {
        if (_f < GrindFor && (int)(_f / GrindTick) != (int)(Mathf.Max(_lastF, 0f) / GrindTick))
        {
            Beat?.Invoke("grind");
        }

        if (Passed(GrindFor))
        {
            Beat?.Invoke("pierce");
            _impact.Strike(_gone, new Vector2(_side, 0f));
        }

        if (Passed(Landed))
        {
            Beat?.Invoke("beyond");
            Puff(0, _hero == null ? null : _hero.Beyond + _hero.Home.Origin - _hero.Centre);
            Puff(1, _buddy == null ? null : _buddy.Beyond + _buddy.Home.Origin - _buddy.Centre);
        }

        if (Passed(Landed + GlintAt))
        {
            Beat?.Invoke("glint");
        }

        if (Passed(Landed + BoomAfter - StarkFor))
        {
            Beat?.Invoke("stark");
        }

        if (Passed(Landed + BoomAfter))
        {
            _blast.Go(_gone, _unit * BlastSize);
            Beat?.Invoke("boom");
        }

        for (int i = 0; i < MoreBlasts.Length; i++)
        {
            if (Passed(Landed + BoomAfter + MoreBlasts[i].After))
            {
                Vector2 off = new Vector2(MoreBlasts[i].Off.X * _side, MoreBlasts[i].Off.Y) * (_unit / 0.15f);
                _moreBlasts[i].Go(_gone + off, _unit * MoreBlasts[i].Size);
                Beat?.Invoke("boom");
            }
        }
    }

    /// <summary>A light struck <paramref name="since"/> seconds ago and gone after <paramref name="over"/>.</summary>
    private static float Lit(float since, float over)
    {
        if (since < 0f || since >= over)
        {
            return 0f;
        }

        float left = 1f - since / over;
        return left * left;
    }

    /// <summary>How far the enemy has been driven along the floor by now: fast, then digging in.</summary>
    private float Driven()
    {
        float along = Mathf.Clamp(_f / GrindFor, 0f, 1f);
        return GrindPush * (_unit / 0.15f) * (1f - (1f - along) * (1f - along));
    }

    /// <summary>How black they are: all at once as the picture goes stark, through the blast, and their
    /// colours back as it burns out.</summary>
    private float Dark()
    {
        float since = _f - (Landed + BoomAfter - StarkFor);
        return since < 0f || _f >= FinishFor ? 0f : Mathf.Min(1f, (DarkFor + StarkFor - since) / 0.3f);
    }

    /// <summary>Which of the three stark frames before the blast is showing: 0, 1 or 2; -1 outside them.</summary>
    private int Stark()
    {
        float into = _f - (Landed + BoomAfter - StarkFor);
        return into < 0f || into >= StarkFor ? -1 : Mathf.Min(2, (int)(into / StarkFor * 3f));
    }

    /// <summary>Puts the view back as it was found.</summary>
    private void ViewHome()
    {
        if (_viewMoved && _view != null && GodotObject.IsInstanceValid(_view))
        {
            _view.CanvasTransform = _viewHome;
        }

        _viewMoved = false;
    }

    /// <summary>Closes the view in on a finishing kick's grind, little by little, holds it on the enemy left
    /// standing, and throws it back out as the blast goes off.</summary>
    private void Zoom()
    {
        if (_view == null || !GodotObject.IsInstanceValid(_view) || _hero == null)
        {
            return;
        }

        float blown = _f - (Landed + BoomAfter);
        float close;
        if (_f < 0f || blown >= 0.14f)
        {
            ViewHome();
            return;
        }

        if (blown >= 0f)
        {
            close = Mathf.Lerp(ZoomMost, 1f, MoveCurve.Shape(blown / 0.14f, Ease.Out));
        }
        else
        {
            // Most of it during the grind, creeping on while it stands there.
            float ground = Mathf.Clamp(_f / GrindFor, 0f, 1f);
            float waited = Mathf.Clamp((_f - GrindFor) / (ThroughFor + BoomAfter), 0f, 1f);
            close = 1f + (ZoomMost - 1f) * (0.82f * ground * (0.4f + 0.6f * ground) + 0.18f * waited);
        }

        // On the blow; once they are through, between the enemy and where they stand.
        Vector2 blow = _aim + new Vector2(_side * Driven(), 0f);
        float through = Mathf.Clamp((_f - GrindFor) / ThroughFor, 0f, 1f);
        Vector2 on = blow.Lerp(blow.Lerp(_hero.Beyond, 0.4f), through);
        // Drawn toward the middle of the screen as it closes in, as far as the edges of the picture allow.
        Vector2 to = on.Lerp(_screen / 2f, 0.7f * Mathf.Clamp((close - 1f) / (ZoomMost - 1f), 0f, 1f));
        to = new Vector2(
            Mathf.Clamp(to.X, _screen.X - (_screen.X - on.X) * close, on.X * close),
            Mathf.Clamp(to.Y, _screen.Y - (_screen.Y - on.Y) * close, on.Y * close));
        _view.CanvasTransform = _viewHome * new Transform2D(0f, Vector2.One * close, 0f, to - on * close);
        _viewMoved = true;
    }

    /// <summary>Each frame, on the companion itself once its animation has posed it.</summary>
    private void PoseBuddy()
    {
        if (!Playing || _buddy?.Puppet == null)
        {
            return;
        }

        SetBones(_buddy);
        _buddy.Puppet.Push();
    }

    private void SetBones(Flyer flyer)
    {
        // Its shadow lies on the floor it has left. (Standing past the enemy it has one again.)
        bool standing = _f >= Landed && _f < FinishFor;
        float shadow = standing ? Mathf.Min(1f, (_f - Landed) / 0.06f) : Shadow.At(_s);
        flyer.ShadowSlot?.Call("set_color", new Color(flyer.ShadowColour, flyer.ShadowColour.A * shadow));
        if (flyer.Puppet == null)
        {
            return;
        }

        // Past the enemy they have landed: the pose of the landing, held; and out of it into the turn home.
        const float landing = Land + 0.07f;
        float settled = standing ? MoveCurve.Shape((_f - Landed) / 0.1f, Ease.Out)
            : _f >= FinishFor ? 1f - MoveCurve.Shape((_f - FinishFor) / 0.12f, Ease.Out) : 0f;
        for (int i = 0; i < Body.Length; i++)
        {
            float value = Body[i].Curve.At(_s);
            if (settled > 0f)
            {
                value = Mathf.Lerp(value, Body[i].Curve.At(landing), settled);
            }

            flyer.Puppet.Set(flyer.Bones[i], Body[i].Channel, value);
        }
    }

    /// <summary>Where the whole figure is, and how far over.</summary>
    private void Place(Flyer flyer)
    {
        float s = _s;
        Vector2 centre;
        float tip;
        if (s < CutAt)
        {
            centre = flyer.Centre + new Vector2(0f, -_rise * Rise.At(s));
            tip = LeapTip.At(s);
        }
        else if (s < Hit)
        {
            float along = (s - CutAt) / DiveFor;
            centre = flyer.From.Lerp(flyer.Contact, along);
            // Out of the close-up they are already in the kick; alone, the Axebot throws itself over into it.
            tip = _cutFor > 0f ? flyer.Lean : Mathf.Lerp(LeapTip.At(CutAt), flyer.Lean, MoveCurve.Shape(along / 0.35f, Ease.Out));
        }
        else if (_f >= 0f && _f < FinishFor)
        {
            float size = _unit / 0.15f;
            Vector2 dug = flyer.Contact + flyer.Way * PressIn * _unit + new Vector2(_side * GrindPush * size, 0f);
            if (_f < GrindFor)
            {
                // Feet in the enemy, driving it along the floor: shaken hard.
                float pressed = MoveCurve.Shape(_f / DigFor, Ease.Out);
                centre = flyer.Contact + flyer.Way * PressIn * _unit * pressed + new Vector2(_side * Driven(), 0f)
                         + new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * 9f * size;
                tip = flyer.Lean + _random.RandfRange(-2.5f, 2.5f);
            }
            else if (_f < Landed)
            {
                // Through it.
                float through = (_f - GrindFor) / ThroughFor;
                centre = dug.Lerp(flyer.Beyond, through);
                tip = Mathf.Lerp(flyer.Lean, 0f, through);
            }
            else
            {
                centre = flyer.Beyond;
                tip = 0f;
            }
        }
        else if (s < Off)
        {
            // On the enemy: stock still for the moment the blow lands, then driven in after it, shuddering.
            float since = s - Hit - HitStop;
            if (since < 0f)
            {
                centre = flyer.Contact;
            }
            else
            {
                float pressed = MoveCurve.Shape(since / (Press - HitStop), Ease.Out);
                centre = flyer.Contact + flyer.Way * FollowIn * _unit * pressed
                         + new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * 42f * _unit * (1f - pressed);
            }

            tip = flyer.Lean;
        }
        else if (s < Land)
        {
            // Off it and home: thrown like a ball, turning over backwards once on the way.
            float gone = (s - Off) / FlipFor;
            Vector2 from = _finishing ? flyer.Beyond : flyer.Contact + flyer.Way * FollowIn * _unit;
            centre = from.Lerp(flyer.Centre, gone) + new Vector2(0f, -FlipHeight * _unit * 4f * gone * (1f - gone));
            tip = Mathf.Lerp(_finishing ? 0f : flyer.Lean, -360f, Mathf.Pow(gone, 0.85f));
        }
        else
        {
            centre = flyer.Centre;
            tip = 0f;
        }

        Transform2D placed = new Transform2D(Mathf.DegToRad(_side * tip), centre) * new Transform2D(0f, -flyer.Centre) * flyer.Home;
        flyer.Node.Transform = flyer.ToParent * placed;
        // In front of the enemy from the kick until they are home; and in front of the blast, black against it.
        float dark = Dark();
        flyer.Node.ZIndex = dark > 0f ? flyer.Z + 2 : s >= CutAt && s < Land ? flyer.Z + 1 : flyer.Z;
        flyer.Node.Modulate = flyer.Tint.Lerp(new Color(Silhouette, flyer.Tint.A), dark);
    }

    private void Puff(int which, Vector2? feet)
    {
        if (feet == null)
        {
            return;
        }

        CpuParticles2D dust = _dust[which];
        dust.Position = feet.Value;
        dust.Scale = Vector2.One * (_unit / 0.15f);
        dust.Restart();
        dust.Emitting = true;
    }

    public void Draw()
    {
        if (!Playing)
        {
            return;
        }

        _impact.Advance(_delta);
        float passed = _delta;
        _blast.Update(_delta);
        _delta = 0f;
        if (_cutFor > 0f)
        {
            CutIn.Show(_clock - CutAt, _side > 0f);
        }

        foreach (FurnaceBlast more in _moreBlasts)
        {
            more.Update(passed);
        }

        if (_finishing)
        {
            Zoom();
        }

        // The cross of light on the enemy left standing: struck, and drawn out thin until the blast.
        float struck = (_f - (Landed + GlintAt)) / (BoomAfter - GlintAt);
        _glint.Visible = _f >= 0f && struck is >= 0f and < 1f;
        if (_glint.Visible)
        {
            float drawn = MoveCurve.Shape(struck, Ease.Out);
            Vector2 stroke = new(Mathf.Lerp(26f, 3f, struck), Mathf.Lerp(24f, 150f, drawn));
            _glint.Position = _gone;
            _glint.Scale = Vector2.One * _unit;
            _glintA.Scale = stroke;
            _glintB.Scale = stroke;
            _glintA.Modulate = _palette.Hot;
            _glintB.Modulate = _palette.Hot;
        }

        // The three stark frames: the screen one flat light with everything on it black and black rays
        // standing out from the enemy; then dark with the rays alight; then the first again.
        int stark = Stark();
        _rays.Visible = stark >= 0;
        if (stark >= 0)
        {
            _rays.Position = Vector2.Zero;
            _rays.Size = _screen;
            _rayPaint.SetShaderParameter(MiddleName, _gone / _screen);
            _rayPaint.SetShaderParameter(ShapeName, _screen.X / _screen.Y);
            _rayPaint.SetShaderParameter(SeedName, 0.31f * (stark + 1));
            _rayPaint.SetShaderParameter(InkName, stark == 1 ? _palette.Mid.Lerp(_palette.Hot, 0.5f) : Silhouette);
        }

        // What a finishing kick does to the screen, as 드릴 브레이크 does: the light goes down as the feet
        // land and stays down until the blast has burnt out; streaks tear past behind the grind; and the
        // blow and the blast each light everything for a moment.
        if (_f >= 0f && _f < FinishFor + 0.4f)
        {
            float dark = MoveKit.Window(_f, 0f, FinishFor + 0.4f, 0.12f, 0.5f);
            float rush = MoveKit.Window(_f, 0f, Landed + 0.05f, 0.05f, 0.12f);
            float flash = Mathf.Max(0.6f * Lit(_f, 0.22f), 0.7f * Lit(_f - (Landed + BoomAfter), 0.3f));
            if (stark >= 0)
            {
                flash = stark == 1 ? 0f : 1f;
                dark = 1f;
            }

            Backdrop.Show(dark, 0f, rush, flash, _clock, _side > 0f);
        }
        else
        {
            Backdrop.Hide();
        }

        // The grind: streaks tearing back past it and sparks thrown back off the feet.
        bool grinding = _f >= 0f && _f < Landed;
        _streaks.Visible = grinding;
        _sparks.Emitting = grinding && _f < GrindFor;
        if (grinding && _hero != null)
        {
            float scale = _unit / 0.15f;
            Vector2 blow = _aim + new Vector2(_side * Driven(), 0f);
            _streaks.Position = Vector2.Zero;
            _streaks.Size = _screen;
            _streakPaint.SetShaderParameter(MiddleName, blow / _screen);
            _streakPaint.SetShaderParameter(ShapeName, _screen.X / _screen.Y);
            _streakPaint.SetShaderParameter(WayName, _side);
            _streakPaint.SetShaderParameter(ClockName, _f * 1.6f);
            _streakPaint.SetShaderParameter(StrengthName,
                Mathf.Min(1f, _f / 0.06f) * (1f - Mathf.Clamp((_f - GrindFor) / ThroughFor, 0f, 1f)));
            _sparks.Position = blow + new Vector2(-_side * 60f, 40f) * scale;
            _sparks.Direction = new Vector2(-_side, -0.55f);
            _sparks.Scale = Vector2.One * scale;
        }

        if (_victim == null || _hero == null)
        {
            return;
        }

        if (!GodotObject.IsInstanceValid(_victim))
        {
            _victim = null;
            return;
        }

        // The enemy: crushed under the blow for the moment it lands, then sent back rocking on its heels,
        // rattled; then back where it was.
        Vector2 shift = Vector2.Zero;
        float tilt = 0f;
        float crush = 0f;
        if (_f >= 0f)
        {
            // Driven along the floor, rattled all the way; run through, a black shape trembling where it was
            // left; and its own colours again as it goes up (the game takes it away: it is dead).
            float size = _unit / 0.15f;
            float rattle = _f < Landed ? 13f : _f < Landed + BoomAfter - StarkFor ? 5f : 0f;
            shift = new Vector2(_side * Driven(), 0f)
                    + new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * rattle * size;
            bool black = _f >= GrindFor && _f < Landed + BoomAfter;
            _victim.Modulate = black
                ? _victimTint.Lerp(new Color(Silhouette, _victimTint.A), Mathf.Clamp((_f - GrindFor) / 0.04f, 0f, 1f))
                : _victimTint;
        }
        else if (_s >= Hit)
        {
            float since = _s - Hit - HitStop;
            float size = _unit / 0.15f;
            if (since < 0f)
            {
                crush = Mathf.Min(1f, (_s - Hit) / 0.025f);
            }
            else
            {
                float sent = since < KnockOut
                    ? MoveCurve.Shape(since / KnockOut, Ease.Out)
                    : 1f - MoveCurve.Shape(Mathf.Clamp((since - KnockOut - KnockHeld) / KnockBack, 0f, 1f), Ease.InOut);
                crush = Mathf.Exp(-since * 16f);
                tilt = _side * Mathf.DegToRad(KnockTilt) * sent;
                shift = new Vector2(_side * KnockFar * size * sent, 0f)
                        + new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * 11f * size * Mathf.Max(0f, 1f - since / 0.34f);
            }
        }

        // Rocked and crushed about its feet.
        Vector2 feet = _victimHome.Origin;
        _victim.GlobalTransform = new Transform2D(tilt, new Vector2(1f + 0.1f * crush, 1f - 0.15f * crush), 0f, feet + shift)
                                  * new Transform2D(0f, -feet) * _victimHome;
    }
}
