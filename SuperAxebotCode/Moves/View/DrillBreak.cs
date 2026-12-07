using Godot;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 드릴 돌파 (Drill Break), the big finish: the Axebot curls up and drills burst out all over it; it throws
/// its axe arm at the sky, the axe is gone and a drill shoots up from the hand and swells until it is bigger
/// than the Axebot; the light goes down; the drill comes down to point at the enemy and the Axebot goes with
/// it, clean through, and stands on the far side with its back to the enemy, which is left a black shape with
/// a hole in it for a moment, and then goes up in one great blast. The Axebot hops back to its place.
///
/// The whole Axebot is moved (its sprite's own position), and put back. Things that must stay where they are
/// on screen while it flies (the blast, the mark on the enemy) hang under a node that is moved the other way.
/// </summary>
public sealed class DrillBreak : IAxebotMove
{
    /// <summary>Seconds from the start to the drill's point meeting the enemy: it grinds there, sparks
    /// flying, until <see cref="PierceTime"/>.</summary>
    public const float ContactTime = Contact;

    /// <summary>Seconds from the start to the drill going through the enemy.</summary>
    public const float PierceTime = Pierce;

    /// <summary>Seconds from the start to the blast: when the damage should land.</summary>
    public const float BlastTime = Blast + PierceStop;

    /// <summary>Seconds until the Axebot is back in its place and its idle stance.</summary>
    public const float Length = End + PierceStop + BlastStop;

    // The beats, on the move's own clock, which stands still for a moment at the piercing and at the blast.
    // Cut down from 5 s to 3.7, the drill through the enemy at about 2 s instead of 2.7 (the user,
    // 2026-12-05: "나머지 시전이 너무 긴 동작들 간결화 하자"): every beat is still there, each given less time,
    // most taken from the grown drill held up for all to see and from the grinding.
    private const float Spikes = 0.34f; // drills burst out of the body
    private const float RaiseFrom = 0.5f; // the arm, held back and low, starts up
    private const float Raised = 0.7f; // ...and stops dead, held high
    private const float Sprout = 0.82f; // a thin drill shoots out of the hand
    private const float Swell = 0.88f; // it swells
    private const float Grown = 1.04f; // full size: held there, turning, for all to see
    private const float Level = 1.26f; // a breath in...
    private const float Lifted = 1.33f; // ...and it is brought down
    private const float Levelled = 1.39f; // dead level, pointing at the enemy
    private const float Dash = 1.5f;
    private const float Contact = Dash + 0.13f; // the point of the drill is on the enemy, and bites
    private const float Pierce = Contact + 0.34f; // ...and is through
    private const float Arrive = Pierce + 0.24f; // standing beyond the enemy
    private const float Shrunk = Arrive + 0.22f; // the drill is gone, the axe is back
    private const float Cross = Arrive + 0.26f; // a cross of light on the enemy
    private const float Blast = Arrive + 0.42f;
    private const float Hop = Blast + 0.28f; // jumps for home
    private const float Home = Hop + 0.36f; // lands
    private const float End = Home + 0.28f;
    private const float PierceStop = 0.13f;
    private const float BlastStop = 0.07f;

    private const float Held = 34f; // how high the arm and the drill are held, in degrees above straight ahead: any higher and the point of the grown drill is off the top of the screen
    private const float ThinLength = 2400f;
    private const float ThinRadius = 95f;
    private const float BigLength = 3500f;
    private const float BigRadius = 950f;

    /// <summary>How far past the enemy the Axebot comes to rest, in rig units.</summary>
    private const float BeyondEnemy = 2300f;

    /// <summary>The least room it needs past the enemy to stand there; with less, it goes off the screen.</summary>
    private const float LeastBeyond = 1500f;

    private const float HalfWidth = 1100f;

    /// <summary>How far the drill works its way in while it grinds, before it breaks through.</summary>
    private const float Bite = 450f;

    private const float GrindEvery = 0.08f;

    /// <summary>How much longer the drill is drawn out in the charge.</summary>
    private const float Stretch = 1.14f;

    /// <summary>The room it wants between the drill's point and the enemy before it charges.</summary>
    private const float RunUp = 500f;

    private const float LeastLength = 2200f;

    private const float HopHeight = 2100f;

    /// <summary>Where the enemy is taken to be when nobody is aimed at (the rig faces left).</summary>
    private static readonly Vector2 DefaultEnemy = new(-5200f, -1350f);

    private static readonly Color Silhouette = new(0.04f, 0.03f, 0.07f);

    // ---- The body --------------------------------------------------------------------------------------
    // Offsets from the idle loop.

    private static readonly MoveCurve BodyTurn = new(
        new Key(0f, 0f), new Key(0.3f, 14f, Ease.Out), new Key(0.42f, -14f, Ease.Out), new Key(RaiseFrom, 7f),
        new Key(Raised, -17f, Ease.In), new Key(Raised + 0.1f, -9f, Ease.Out), new Key(Sprout, -9f), new Key(Sprout + 0.05f, -13f, Ease.Out),
        new Key(Grown, -11f), new Key(Level, -9f), new Key(Lifted, -13f, Ease.Out), new Key(Levelled, 9f, Ease.In),
        new Key(Levelled + 0.07f, 1f, Ease.Out), new Key(Dash, -6f), new Key(Dash + 0.06f, 28f, Ease.In),
        new Key(Arrive, 24f), new Key(Arrive + 0.12f, 6f, Ease.Out), new Key(Arrive + 0.4f, -4f), new Key(Blast, -4f),
        new Key(Blast + 0.08f, 6f, Ease.Out), new Key(Hop, 8f), new Key(Hop + 0.15f, -12f, Ease.Out), new Key(Home, -4f),
        new Key(Home + 0.07f, 10f, Ease.Out), new Key(End, 0f));

    /// <summary>The axe arm's upper bone, as it looks on the screen (the lean of the body is taken out in
    /// <see cref="Pose"/>; -49 is straight ahead): drawn in, flung out behind and held there a moment; driven
    /// up, faster and faster, to stop dead a little past where it is held, and back to that; held; and brought
    /// down level in one stroke; let fall when the drill has gone. While the drill is grown the arm is also
    /// steered onto the drill's line (see <see cref="DrillLift"/> and the trim in <see cref="Draw"/>).</summary>
    private static readonly MoveCurve ArmCurve = new(
        new Key(0f, 0f), new Key(0.3f, 22f, Ease.Out), new Key(0.34f, 24f, Ease.Linear), new Key(0.44f, 70f, Ease.Out),
        new Key(RaiseFrom, 78f), new Key(RaiseFrom + 0.12f, 48f, Ease.In), new Key(Raised, -49f - Held - 9f, Ease.Linear), new Key(Raised + 0.1f, -49f - Held, Ease.Out),
        new Key(Level, -49f - Held), new Key(Lifted, -49f - Held - 4f, Ease.Out), new Key(Levelled, -49f, Ease.In), new Key(Arrive, -49f),
        new Key(Arrive + 0.3f, 22f, Ease.Out), new Key(Blast, 16f), new Key(Home, 0f));

    /// <summary>Which way the grown drill points, in degrees above straight ahead. One plain story: it swells
    /// where the arm holds it and stays there, turning; a breath in; it is brought down in one stroke, goes a
    /// hair past level with its own weight, and is still. From then on it does not move at all: it is the
    /// Axebot that goes.</summary>
    private static readonly MoveCurve DrillLift = new(
        new Key(Swell, Held), new Key(Level, Held), new Key(Lifted, Held + 4f, Ease.Out),
        new Key(Levelled, -3f, Ease.In), new Key(Levelled + 0.07f, 0f, Ease.Out));

    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Body =
    [
        ("cog", BonePuppet.Channel.Y, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -150f, Ease.Out), new Key(0.34f, -160f, Ease.Linear), new Key(0.42f, 60f, Ease.Out),
            new Key(RaiseFrom, -110f), new Key(Raised, 110f, Ease.In), new Key(Raised + 0.1f, 10f, Ease.Out), new Key(Sprout, 0f),
            new Key(Sprout + 0.05f, -50f, Ease.Out), new Key(Grown, -70f), new Key(Level, -60f), new Key(Lifted, 30f, Ease.Out),
            new Key(Levelled, -150f, Ease.In), new Key(Dash, -160f), new Key(Dash + 0.06f, 120f, Ease.In), new Key(Arrive, 60f), new Key(Arrive + 0.08f, -150f, Ease.Out),
            new Key(Arrive + 0.4f, -60f), new Key(Blast, -50f), new Key(Hop, -130f), new Key(Hop + 0.1f, 100f, Ease.Out),
            new Key(Home, 40f), new Key(Home + 0.07f, -150f, Ease.Out), new Key(End, 0f))),
        ("cog", BonePuppet.Channel.X, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, 40f, Ease.Out), new Key(0.42f, -30f, Ease.Out), new Key(RaiseFrom, 60f),
            new Key(Raised, -30f, Ease.In), new Key(Raised + 0.1f, 0f, Ease.Out), new Key(Grown, 40f), new Key(Level, 40f),
            new Key(Lifted, 90f, Ease.Out), new Key(Levelled, 10f, Ease.In), new Key(Dash, 150f, Ease.Out),
            new Key(Dash + 0.06f, -220f, Ease.In), new Key(Arrive, -120f),
            new Key(Arrive + 0.1f, -40f, Ease.Out), new Key(Blast, 0f), new Key(End, 0f))),
        ("body", BonePuppet.Channel.Rotation, BodyTurn),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, 10f, Ease.Out), new Key(0.42f, -20f, Ease.Out), new Key(RaiseFrom, -4f),
            new Key(Raised, -30f, Ease.In), new Key(Raised + 0.1f, -25f, Ease.Out),
            new Key(Grown, -26f), new Key(Level, -24f), new Key(Lifted, -28f), new Key(Levelled, -2f, Ease.In), new Key(Dash + 0.06f, 10f, Ease.In),
            new Key(Arrive, 6f), new Key(Arrive + 0.3f, 13f), new Key(Blast, 13f), new Key(Hop, 0f), new Key(End, 0f))),
        ("arm_lower_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -30f, Ease.Out), new Key(0.44f, 25f, Ease.Out), new Key(RaiseFrom, 5f), new Key(Raised, 55f, Ease.In),
            new Key(Arrive + 0.05f, 55f), new Key(Arrive + 0.3f, 20f, Ease.Out), new Key(Home, 0f))),
        // The hammer arm, on the far side: flung out with the drills, trailing in the charge.
        ("arm_upper_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -14f, Ease.Out), new Key(0.44f, -50f, Ease.Out), new Key(RaiseFrom, -44f),
            new Key(Raised, 14f, Ease.In), new Key(Raised + 0.1f, 6f, Ease.Out),
            new Key(Grown, 0f), new Key(Level, 0f), new Key(Lifted, -8f, Ease.Out), new Key(Levelled, 34f, Ease.In), new Key(Dash + 0.06f, 55f, Ease.In), new Key(Arrive, 50f),
            new Key(Arrive + 0.3f, 0f, Ease.Out))),
        ("arm_lower_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -25f, Ease.Out), new Key(0.44f, 50f, Ease.Out), new Key(Raised, 15f), new Key(End, 0f)))
    ];

    /// <summary>The feet, off the ground: trailing behind in the charge, tucked up in the hop home.</summary>
    private static readonly MoveCurve FeetBack = new(
        new Key(Dash, 0f), new Key(Dash + 0.09f, 520f, Ease.Out), new Key(Arrive - 0.05f, 420f), new Key(Arrive + 0.03f, 0f, Ease.In));

    private static readonly MoveCurve FeetUp = new(
        new Key(Dash, 0f), new Key(Dash + 0.09f, 380f, Ease.Out), new Key(Arrive - 0.06f, 300f), new Key(Arrive + 0.02f, 0f, Ease.In),
        new Key(Hop + 0.04f, 0f), new Key(Hop + 0.2f, 520f, Ease.Out), new Key(Home - 0.04f, 380f), new Key(Home + 0.02f, 0f, Ease.In));

    /// <summary>The drills that burst out of the body: which way each points (degrees, 0 = behind the Axebot,
    /// -90 = up), how long it is, and how long after the first it comes.</summary>
    private static readonly (float Angle, float Length, float Late)[] Burst =
    [
        (-172f, 1750f, 0f), (-138f, 2000f, 0.03f), (-104f, 1700f, 0.01f), (-66f, 2050f, 0.05f), (-30f, 1800f, 0.02f),
        (6f, 2000f, 0.06f), (38f, 1650f, 0.04f), (150f, 1700f, 0.05f), (-200f, 1500f, 0.07f)
    ];

    /// <summary>For the balls of fire: each has a ragged edge, and as it burns out (its alpha falls) the edge
    /// closes in on its middle, instead of the whole thing hanging there as a fading disc.</summary>
    private const string FirePaint = """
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

    private static readonly StringName SetColor = "set_color";

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly (int Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] _tracks;
    private readonly int _cog;
    private readonly int _bodyBone;
    private readonly int _arm;
    private readonly int _elbow;
    private readonly int _hand;
    private readonly int _footNear;
    private readonly int _footFar;
    private readonly GodotObject? _axeSlot;

    private readonly Node2D _fx = new();
    private readonly Node2D _world = new(); // stays put on screen while the Axebot flies
    private readonly Node2D _spikeRoot = new();
    private readonly Node2D? _back;
    private readonly DrillProp _drill;
    private readonly DrillProp[] _spikes;
    private readonly Sprite2D[] _rings = new Sprite2D[3];
    private readonly CpuParticles2D _wind;
    private readonly CpuParticles2D _dust;
    private readonly ImpactFx _sproutFx;
    private readonly ImpactFx _pierceFx;
    private readonly ImpactFx _blastFx;
    private readonly ImpactFx[] _grindFx = new ImpactFx[4];
    private readonly CpuParticles2D _grind;
    private readonly Sprite2D _grindFlash;
    private int _ground;
    private readonly Sprite2D _hole;
    private readonly Sprite2D _holeCore;
    private readonly Sprite2D _crossA;
    private readonly Sprite2D _crossB;
    private readonly Sprite2D _boomFlash;
    private readonly Sprite2D _boomRing;
    private readonly CpuParticles2D _fire;
    private readonly CpuParticles2D _fireBack;
    private readonly CpuParticles2D _debris;
    private readonly RandomNumberGenerator _random = new();

    private FurnacePalette _palette;
    private float _clock = -1f; // real seconds since the start
    private float _time; // the move's own clock
    private float _last;
    private float _delta;
    private float _spun;
    private float _trim; // degrees added to the arm to bring the forearm onto the drill's line
    private float _big = BigLength; // how long the drill grows: less than its full size against an enemy that stands close
    private float _stepBack; // and how far the Axebot backs off to make room, when even that is too long
    private float _dip; // how far the Axebot drops in the charge to put the drill on the enemy's middle
    private bool _hidAxe;
    private Vector2 _homePosition;
    private Transform2D _homeBasis; // the sprite's own transform, in its parent
    private Transform2D _homeGlobal;
    private Vector2 _enemy; // in the sprite's space as it stood at home
    private float _reach; // how far it must go for the point of the drill to be on the enemy
    private float _beyond; // where it comes to rest
    private Vector2 _moved;
    private Vector2 _axis = Vector2.Up;
    private Node2D? _victim;
    private Transform2D _victimHome;
    private Color _victimTint;
    private int _warm = 3;

    /// <summary>What it does to the screen behind the fighters. Whoever sets the moves up puts
    /// <see cref="MoveBackdrop.Node"/> there; without that the move plays on the fight as it is.</summary>
    public MoveBackdrop Backdrop { get; }

    /// <summary>The beats of the move as they pass: "spikes", "raise", "sprout", "swell", "grown", "level", "dash", "contact", "grind" (several), "pierce",
    /// "arrive", "cross", "blast", "hop", "land", "end". For sounds, screen shake and the like.</summary>
    public event Action<string>? Beat;

    public bool Playing => _clock >= 0f;

    public DrillBreak(Node2D sprite, GodotObject skeleton, BonePuppet puppet, MoveArt art)
    {
        _sprite = sprite;
        _puppet = puppet;
        _tracks = Body.Select(track => (puppet.Bone(track.Bone), track.Channel, track.Curve)).ToArray();
        _cog = puppet.Bone("cog");
        _bodyBone = puppet.Bone("body");
        _arm = puppet.Bone("arm_upper_r");
        _elbow = puppet.Bone("arm_lower_r");
        _hand = puppet.Bone("axe");
        _footNear = puppet.Bone("leg_ik_r");
        _footFar = puppet.Bone("leg_l_ik");
        _axeSlot = skeleton.Call("find_slot", "axe").AsGodotObject();
        Backdrop = new MoveBackdrop(art);

        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

        // The drills that burst out of the body stand behind it, so only what sticks out past it shows: they
        // hang under a helper node on the rig's rearmost picture and are turned back into the sprite's space.
        if (ClassDB.ClassExists("SpineSlotNode") && ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is Node2D back)
        {
            back.Set("slot_name", "shadow");
            sprite.AddChild(back);
            back.AddChild(_spikeRoot);
            _back = back;
        }
        else
        {
            sprite.AddChild(_spikeRoot);
        }

        _spikes = Burst.Select(_ => new DrillProp(_spikeRoot, art, 3.5f)).ToArray();
        _spikeRoot.Visible = false;

        _dust = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Explosiveness = 0.95f, Amount = 26, Lifetime = 0.7f, LocalCoords = true,
            Texture = art.Soft, Direction = Vector2.Up, Spread = 88f, InitialVelocityMin = 900f, InitialVelocityMax = 4800f,
            DampingMin = 6000f, DampingMax = 6000f, Gravity = new Vector2(0f, -300f),
            ScaleAmountMin = 2f, ScaleAmountMax = 4.5f, ScaleAmountCurve = MoveKit.Shape((0f, 0.4f), (0.3f, 0.85f), (1f, 1f)),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.2f, 1f],
                Colors = [new Color(0.7f, 0.64f, 0.58f, 0f), new Color(0.7f, 0.64f, 0.58f, 0.42f), new Color(0.6f, 0.56f, 0.52f, 0f)]
            }
        };
        _fx.AddChild(_dust);

        // Everything that belongs to the enemy's spot.
        _fx.AddChild(_world);
        _hole = new Sprite2D { Texture = art.Ring, Material = add, Visible = false };
        _holeCore = new Sprite2D { Texture = art.Soft, Material = add, Visible = false };
        _crossA = new Sprite2D { Texture = art.Streak, Material = add, Visible = false };
        _crossB = new Sprite2D { Texture = art.Streak, Material = add, Visible = false };
        _boomRing = new Sprite2D { Texture = art.Ring, Material = add, Visible = false };
        _boomFlash = new Sprite2D { Texture = art.Soft, Material = add, Visible = false };
        // The fire of the blast, in two coats like a painted one: dark balls of it behind, bright ones in
        // front, all of them shrinking away to nothing rather than fading where they hang.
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
        _world.AddChild(_fireBack);
        _world.AddChild(_fire);
        _world.AddChild(_boomRing);
        _world.AddChild(_boomFlash);
        _world.AddChild(_debris);
        _world.AddChild(_hole);
        _world.AddChild(_holeCore);
        _world.AddChild(_crossA);
        _world.AddChild(_crossB);
        _pierceFx = new ImpactFx(_world, art);
        _blastFx = new ImpactFx(_world, art);

        // The drill biting: a steady spray of sparks thrown back off its point, and a light that will not
        // hold still.
        _grind = new CpuParticles2D
        {
            Emitting = false, Amount = 80, Lifetime = 0.34f, LocalCoords = true, Texture = art.Streak, ParticleFlagAlignY = true,
            Direction = new Vector2(1f, -0.35f), Spread = 62f, InitialVelocityMin = 7000f, InitialVelocityMax = 21000f,
            DampingMin = 7000f, DampingMax = 7000f, Gravity = new Vector2(0f, 11000f),
            ScaleAmountMin = 3f, ScaleAmountMax = 7.5f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0.15f)), Material = add
        };
        _grindFlash = new Sprite2D { Texture = art.Soft, Material = add, Visible = false };
        _world.AddChild(_grind);
        _world.AddChild(_grindFlash);
        for (int i = 0; i < _grindFx.Length; i++)
        {
            _grindFx[i] = new ImpactFx(_world, art);
        }

        // The air torn past the drill in the charge.
        _wind = new CpuParticles2D
        {
            Emitting = false, Amount = 30, Lifetime = 0.22f, LocalCoords = true, Texture = art.Streak, ParticleFlagAlignY = true,
            Direction = Vector2.Right, Spread = 4f, InitialVelocityMin = 14000f, InitialVelocityMax = 24000f, Gravity = Vector2.Zero,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle, EmissionRectExtents = new Vector2(500f, 1100f),
            ScaleAmountMin = 4f, ScaleAmountMax = 9f, Material = add
        };
        _fx.AddChild(_wind);

        _drill = new DrillProp(_fx, art, 6.5f);
        for (int i = 0; i < _rings.Length; i++)
        {
            _rings[i] = new Sprite2D { Texture = art.Ring, Material = add, Visible = false };
            _fx.AddChild(_rings[i]);
        }

        _sproutFx = new ImpactFx(_fx, art);
        _fx.Visible = false;
        sprite.AddChild(_fx);
        SetColours(FurnacePalette.From(FurnacePalette.FactoryGlow));
    }

    public void SetColours(FurnacePalette palette)
    {
        _palette = palette;
        _drill.SetColours(palette);
        foreach (DrillProp spike in _spikes)
        {
            spike.SetColours(palette);
        }

        foreach (ImpactFx impact in new[] { _sproutFx, _pierceFx, _blastFx }.Concat(_grindFx))
        {
            impact.SetColours(palette);
        }

        _grind.ColorRamp = new Gradient { Offsets = [0f, 0.4f, 1f], Colors = [Colors.White, palette.Hot, new Color(palette.Mid, 0f)] };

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
        _wind.ColorRamp = new Gradient { Offsets = [0f, 1f], Colors = [new Color(palette.Hot, 0.7f), new Color(palette.Mid, 0f)] };
        Backdrop.SetColours(palette);
    }

    /// <summary>Starts the move from the top.</summary>
    /// <param name="target">The middle of the enemy, in screen (canvas) coordinates; null charges at nothing.</param>
    /// <param name="victim">The enemy's body, which is turned into a black shape and shaken; null leaves it alone.</param>
    public void Start(Vector2? target, Node2D? victim)
    {
        Stop();
        _homePosition = _sprite.Position;
        _homeBasis = _sprite.Transform;
        _homeGlobal = _sprite.GetGlobalTransform();
        _enemy = target is { } aim ? _homeGlobal.AffineInverse() * aim : DefaultEnemy;
        _victim = target == null ? null : victim;
        if (_victim != null)
        {
            _victimHome = _victim.GlobalTransform;
            _victimTint = _victim.Modulate;
        }

        _clock = 0f;
        _time = 0f;
        _last = -1f;
        _spun = 0f;
        _ground = 0;
        _trim = 0f;
        _dip = 0f;
        _big = BigLength;
        _stepBack = 0f;
        _moved = Vector2.Zero;
        _reach = -400f;
        _beyond = -(Mathf.Abs(_enemy.X) + BeyondEnemy);
        _warm = 0;
        _fx.Visible = true;
        _fx.Modulate = Colors.White;
        _spikeRoot.Visible = true;
        _spikeRoot.Modulate = Colors.White;
        _world.Position = Vector2.Zero;
    }

    public void Stop()
    {
        if (!Playing)
        {
            return;
        }

        _clock = -1f;
        _puppet.Clear();
        _sprite.Position = _homePosition;
        if (_victim != null && GodotObject.IsInstanceValid(_victim))
        {
            _victim.GlobalTransform = _victimHome;
            _victim.Modulate = _victimTint;
        }

        _victim = null;
        if (_hidAxe)
        {
            _axeSlot?.Call(SetColor, Colors.White);
            ArmGraftMount.Of(_sprite)?.SetAway(AxebotRig.AxeArm, false);
            _hidAxe = false;
        }

        _fx.Visible = false;
        _spikeRoot.Visible = false;
        _drill.Visible = false;
        foreach (DrillProp spike in _spikes)
        {
            spike.Visible = false;
        }

        foreach (Sprite2D sprite in new[] { _hole, _holeCore, _crossA, _crossB, _boomFlash, _boomRing, _rings[0], _rings[1], _rings[2] })
        {
            sprite.Visible = false;
        }

        _wind.Emitting = false;
        _grind.Emitting = false;
        _grindFlash.Visible = false;
        _dust.Emitting = false;
        _fire.Emitting = false;
        _fireBack.Emitting = false;
        _debris.Emitting = false;
        foreach (ImpactFx impact in new[] { _sproutFx, _pierceFx, _blastFx }.Concat(_grindFx))
        {
            impact.Hide();
        }

        Backdrop.Hide();
    }

    public void Pose(float delta)
    {
        if (!Playing)
        {
            WarmUp();
            return;
        }

        _clock += delta;
        _last = _time;
        _time = _clock < Pierce ? _clock : Mathf.Max(Pierce, _clock - PierceStop);
        _time = _time < Blast ? _time : Mathf.Max(Blast, _time - BlastStop);
        _delta = _time - _last;
        if (_time >= End)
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

        // The arm, with whatever it takes to keep the forearm on the drill's line (worked out in Draw).
        // The arm hangs on the body: its lean is taken out again, so the arm is where the curve says.
        float steady = MoveKit.Window(t, RaiseFrom, Arrive + 0.1f, Raised - RaiseFrom, 0.1f);
        _puppet.Set(_arm, BonePuppet.Channel.Rotation, ArmCurve.At(t) - BodyTurn.At(t) * steady + _trim);

        float back = FeetBack.At(t);
        float up = FeetUp.At(t);
        _puppet.Set(_footNear, BonePuppet.Channel.X, back);
        _puppet.Set(_footNear, BonePuppet.Channel.Y, up);
        _puppet.Set(_footFar, BonePuppet.Channel.X, back * 1.3f);
        _puppet.Set(_footFar, BonePuppet.Channel.Y, up * 0.8f);

        // It shakes with what it is holding in, and with the weight of the thing once it is grown.
        float strain = MoveKit.Window(t, 0.1f, Spikes, 0.15f, 0.02f) + 0.3f * MoveKit.Window(t, Swell, Level, 0.2f, 0.1f);
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(_clock * 115f) * 9f * strain);
        if (t >= Contact && t < Pierce)
        {
            // Grinding: the whole of it judders against what will not give.
            _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(_clock * 150f) * 22f);
            _puppet.Add(_cog, BonePuppet.Channel.Y, Mathf.Sin(_clock * 97f) * 14f);
        }

        // The axe makes way for the drill, and so does an arm grafted in the axe's place.
        bool drilling = t >= Sprout && t < Shrunk;
        if (drilling)
        {
            _axeSlot?.Call(SetColor, new Color(1f, 1f, 1f, 0f));
            ArmGraftMount.Of(_sprite)?.SetAway(AxebotRig.AxeArm, true);
            _hidAxe = true;
        }
        else if (_hidAxe)
        {
            _axeSlot?.Call(SetColor, Colors.White);
            ArmGraftMount.Of(_sprite)?.SetAway(AxebotRig.AxeArm, false);
            _hidAxe = false;
        }

        // Where the whole Axebot is: through the enemy and out the other side, and home again in one hop.
        if (t < Dash)
        {
            // Pushed back by the drill as it swells, if the enemy stands too close for the thing.
            _moved = new Vector2(_stepBack * MoveCurve.Shape((t - Swell) / (Grown - Swell), Ease.Out), 0f);
        }
        else if (t < Contact)
        {
            float gone = Mathf.Pow((t - Dash) / (Contact - Dash), 1.4f);
            _moved = new Vector2(Mathf.Lerp(_stepBack, _reach, gone), _dip * gone);
        }
        else if (t < Pierce)
        {
            // Stopped dead on the enemy: it works its way in a little, slowly, and then all at once.
            float bitten = (t - Contact) / (Pierce - Contact);
            _moved = new Vector2(_reach - Bite * bitten * bitten, _dip);
        }
        else if (t < Arrive)
        {
            float gone = MoveCurve.Shape((t - Pierce) / (Arrive - Pierce), Ease.Out);
            _moved = new Vector2(Mathf.Lerp(_reach - Bite, _beyond, gone), _dip * (1f - gone * gone));
        }
        else if (t < Hop)
        {
            _moved = new Vector2(_beyond, 0f);
        }
        else if (t < Home)
        {
            float gone = (t - Hop) / (Home - Hop);
            _moved = new Vector2(Mathf.Lerp(_beyond, 0f, MoveCurve.Shape(gone, Ease.InOut)), -HopHeight * Mathf.Sin(Mathf.Pi * gone));
        }
        else
        {
            _moved = Vector2.Zero;
        }

        _sprite.Position = _homePosition + _homeBasis.BasisXform(_moved);
    }

    public void Draw()
    {
        if (!Playing)
        {
            return;
        }

        float t = _time;
        _world.Position = -_moved;
        Vector2 hand = _puppet.Where(_hand);
        Vector2 forearm = hand - _puppet.Where(_elbow);
        forearm = forearm.LengthSquared() > 1f ? forearm.Normalized() : Vector2.Up;

        // ---- The drill ------------------------------------------------------------------------------
        // Thin, it points where the forearm points. Grown, it is the other way about: the drill has a line
        // of its own (DrillLift), rock steady whatever the body does, and the arm is steered onto it. In the
        // charge that line is dead ahead and does not waver: the Axebot is aimed, not the drill.
        Vector2 wanted = Vector2.Left.Rotated(Mathf.DegToRad(DrillLift.At(t)));
        float own = Mathf.Clamp((t - Swell) / 0.1f, 0f, 1f);
        _axis = forearm.Slerp(wanted, own).Normalized();
        if (t >= Swell + 0.05f && t < Arrive)
        {
            // Bone turns are counted the other way from screen turns.
            _trim = Mathf.Clamp(_trim - Mathf.RadToDeg(forearm.AngleTo(wanted)), -70f, 70f);
        }
        else
        {
            _trim *= Mathf.Exp(-_delta * 14f);
        }

        float length = 0f;
        float radius = 0f;
        bool drilling = t >= Sprout && t < Shrunk;
        if (drilling)
        {
            if (t < Swell)
            {
                length = ThinLength * MoveCurve.Shape((t - Sprout) / (Swell - Sprout), Ease.Back);
                radius = ThinRadius;
            }
            else
            {
                float swollen = MoveCurve.Shape((t - Swell) / (Grown - Swell), Ease.Back);
                length = Mathf.Lerp(ThinLength, _big, swollen);
                radius = Mathf.Lerp(ThinRadius, BigRadius * Mathf.Lerp(0.78f, 1f, (_big - LeastLength) / (BigLength - LeastLength)), swollen);
            }

            if (t >= Arrive)
            {
                float left = 1f - MoveCurve.Shape((t - Arrive) / (Shrunk - Arrive), Ease.In);
                length *= left;
                radius *= left;
            }

            // Faster and hotter as it goes: lazy as it shoots up, screaming in the charge.
            float fury = t < Grown ? Mathf.Lerp(4f, 8f, Mathf.Clamp((t - Sprout) / (Grown - Sprout), 0f, 1f))
                : t < Dash ? Mathf.Lerp(8f, 12f, (t - Grown) / (Dash - Grown))
                : t < Contact ? 16f
                : t < Pierce ? 24f
                : t < Arrive ? 16f
                : 5f;
            _spun += fury * _delta;
            float heat = t < Swell ? 0.3f : t < Dash ? Mathf.Lerp(0.45f, 0.8f, (t - Swell) / (Dash - Swell)) : t < Arrive ? 1f : 0.4f;
            float throb = t >= Grown && t < Arrive ? 1f + 0.018f * Mathf.Sin(_clock * 60f) : 1f;
            // Drawn out long in the charge.
            length *= 1f + (Stretch - 1f) * MoveKit.Window(t, Dash, Arrive, 0.06f, 0.1f);
            _drill.Place(hand - _axis * Mathf.Min(140f, length * 0.05f), _axis, length, radius * throb);
            _drill.Turn(_spun, heat);
        }

        _drill.Visible = drilling && length > 40f;

        // Rings of light running up it while it stands grown.
        float ringed = MoveKit.Window(t, Swell + 0.15f, Arrive, 0.2f, 0.08f);
        for (int i = 0; i < _rings.Length; i++)
        {
            Sprite2D ring = _rings[i];
            ring.Visible = drilling && ringed > 0f;
            if (!ring.Visible)
            {
                continue;
            }

            float along = Mathf.PosMod(_clock * 1.7f + i / (float)_rings.Length, 1f);
            float girth = radius * Mathf.Pow(1f - along * 0.93f, 0.84f) * 1.55f + 120f;
            ring.Position = hand + _axis * length * along;
            ring.Rotation = _axis.Angle();
            ring.Scale = new Vector2(0.26f, 1f) * (girth * 2f / 256f);
            ring.Modulate = new Color(_palette.Mid, 0.8f * ringed * Mathf.Sin(Mathf.Pi * along));
        }

        // Before the charge: how far it has to go.
        Vector2 forward = _homeGlobal.BasisXform(Vector2.Left);
        Rect2 view = _sprite.GetViewportRect();
        if (t < Swell)
        {
            // How big a drill there is room for. About where the hand will be with the arm held out level:
            float held = _puppet.Where(_arm).X - 1050f;
            float gap = Mathf.Abs(_enemy.X - held);
            _big = Mathf.Clamp((gap - RunUp) / Stretch, LeastLength, BigLength);
            // Still too long: back off, as far as the screen behind allows.
            float rear = (_homeGlobal.AffineInverse() * new Vector2(forward.X > 0f ? 0f : view.Size.X, _homeGlobal.Origin.Y)).X;
            _stepBack = Mathf.Clamp(_big * Stretch + RunUp - gap, 0f, Mathf.Max(0f, rear - HalfWidth * 0.6f));
            _reach = _stepBack - RunUp;
        }

        if (t < Dash)
        {
            if (t >= Levelled)
            {
                // Level now: this is the height the drill will fly at. The Axebot drops (never far, or it
                // would plough the ground) or rises to put it on the enemy's middle. And this is how far it
                // must go to put the drill's point on the enemy.
                _dip = Mathf.Clamp(_enemy.Y - hand.Y, -600f, 260f);
                _reach = Mathf.Min(_enemy.X - (hand.X - _big * Stretch), _moved.X - 250f);
            }

            // It comes to rest past the enemy with its back to it, if the screen has room for that. An enemy
            // that stands near the edge leaves none: then it goes right off the screen, and comes home from
            // there.
            float edge = (_homeGlobal.AffineInverse() * new Vector2(forward.X > 0f ? view.Size.X : 0f, _homeGlobal.Origin.Y)).X;
            float room = edge + HalfWidth;
            _beyond = room > -(Mathf.Abs(_enemy.X) + LeastBeyond)
                ? edge - HalfWidth * 1.8f
                : Mathf.Max(-(Mathf.Abs(_enemy.X) + BeyondEnemy), room);
            _beyond = Mathf.Min(_beyond, _reach - Bite - 500f);
        }

        // ---- The drills out of the body -------------------------------------------------------------
        if (_back != null)
        {
            _spikeRoot.Transform = _back.Transform.AffineInverse();
        }

        Vector2 chest = _puppet.Where(_bodyBone) + new Vector2(-60f, -330f);
        for (int i = 0; i < _spikes.Length; i++)
        {
            (float angle, float reach, float late) = Burst[i];
            float since = t - Spikes - late;
            float grown = since <= 0f ? 0f : MoveCurve.Shape(since / 0.13f, Ease.Back);
            if (t >= Swell)
            {
                grown *= 1f - MoveCurve.Shape((t - Swell - late) / 0.2f, Ease.In);
            }

            _spikes[i].Visible = grown > 0.02f;
            if (!_spikes[i].Visible)
            {
                continue;
            }

            Vector2 way = Vector2.Right.Rotated(Mathf.DegToRad(angle));
            _spikes[i].Place(chest + way * 200f, way, reach * grown, 210f * Mathf.Min(1f, grown * 1.6f));
            _spikes[i].Turn(_clock * 5f + i * 0.37f, 0.55f);
        }

        // ---- The enemy ------------------------------------------------------------------------------
        ShakeVictim(t);

        // ---- Effects --------------------------------------------------------------------------------
        if (Crossed(Spikes))
        {
            Beat?.Invoke("spikes");
        }

        if (Crossed(Raised))
        {
            // The arm stops dead, held high: the ground feels it.
            Kick();
            Beat?.Invoke("raise");
        }

        if (Crossed(Sprout))
        {
            _sproutFx.Fire(hand, forearm, 0.8f, 40f);
            Beat?.Invoke("sprout");
        }

        if (Crossed(Swell))
        {
            Beat?.Invoke("swell");
        }

        if (Crossed(Grown))
        {
            // Full size: a ring of sparks off its point.
            _sproutFx.Fire(hand + _axis * length, _axis, 0.9f, 60f);
            Beat?.Invoke("grown");
        }

        if (Crossed(Levelled))
        {
            // Brought down: the ground feels it.
            Kick();
            Beat?.Invoke("level");
        }

        if (Crossed(Dash))
        {
            Kick();
            Beat?.Invoke("dash");
        }

        if (Crossed(Contact))
        {
            Beat?.Invoke("contact");
        }

        // The grinding: sparks all the while, and a fresh burst off the point several times a second.
        Vector2 point = hand + _axis * length + _moved;
        bool grinding = t >= Contact && t < Pierce;
        _grind.Emitting = grinding;
        _grindFlash.Visible = grinding;
        if (grinding)
        {
            _grind.Position = point;
            _grindFlash.Position = point;
            _grindFlash.Scale = Vector2.One * _random.RandfRange(5f, 12f);
            _grindFlash.Modulate = new Color(_palette.Hot, _random.RandfRange(0.55f, 1f));
            int due = (int)((t - Contact) / GrindEvery) + 1;
            if (_ground < due)
            {
                _ground = due;
                _grindFx[due % _grindFx.Length].Fire(point, new Vector2(1f, -0.3f).Normalized(), _random.RandfRange(0.55f, 0.9f), 75f);
                Beat?.Invoke("grind");
            }
        }

        foreach (ImpactFx impact in _grindFx)
        {
            impact.Update(_delta);
        }

        if (Crossed(Pierce))
        {
            _pierceFx.Fire(_enemy, Vector2.Left, 2.2f, 75f);
            Beat?.Invoke("pierce");
        }

        if (Crossed(Arrive))
        {
            Kick();
            Beat?.Invoke("arrive");
        }

        if (Crossed(Cross))
        {
            Beat?.Invoke("cross");
        }

        if (Crossed(Blast))
        {
            _blastFx.Fire(_enemy, Vector2.Up, 3f, 180f);
            foreach (CpuParticles2D burst in new[] { _fireBack, _fire, _debris })
            {
                burst.Position = _enemy;
                burst.Restart();
                burst.Emitting = true;
            }

            Beat?.Invoke("blast");
        }

        if (Crossed(Hop))
        {
            Kick();
            Beat?.Invoke("hop");
        }

        if (Crossed(Home))
        {
            Kick();
            Beat?.Invoke("land");
        }

        foreach (ImpactFx impact in new[] { _sproutFx, _pierceFx, _blastFx })
        {
            impact.Update(_delta);
        }

        _wind.Emitting = t >= Dash && t < Arrive - 0.05f;
        _wind.Position = hand + _axis * length * 0.35f;

        // The hole it left: a ring of light on the black shape, turning, until the blast.
        float holed = MoveKit.Window(t, Pierce, Blast, 0.05f, 0.04f);
        _hole.Visible = holed > 0f;
        _holeCore.Visible = holed > 0f;
        if (holed > 0f)
        {
            float wide = Mathf.Lerp(2.2f, 4.6f, MoveCurve.Shape((t - Pierce) / (Blast - Pierce), Ease.Out));
            _hole.Position = _enemy;
            _hole.Rotation = _clock * 9f;
            _hole.Scale = Vector2.One * wide * (1f + 0.06f * Mathf.Sin(_clock * 50f));
            _hole.Modulate = new Color(_palette.Hot, holed);
            _holeCore.Position = _enemy;
            _holeCore.Scale = Vector2.One * wide * 1.3f;
            _holeCore.Modulate = new Color(_palette.Mid, 0.75f * holed);
        }

        // The cross of light: two long thin strokes, struck and drawn out to nothing.
        float struck = (t - Cross) / (Blast - Cross + 0.05f);
        bool crossed = struck is >= 0f and < 1f;
        _crossA.Visible = crossed;
        _crossB.Visible = crossed;
        if (crossed)
        {
            float drawn = MoveCurve.Shape(struck, Ease.Out);
            Vector2 stroke = new(Mathf.Lerp(22f, 2f, struck), Mathf.Lerp(20f, 130f, drawn));
            _crossA.Position = _enemy;
            _crossA.Rotation = Mathf.DegToRad(24f);
            _crossA.Scale = stroke;
            _crossA.Modulate = _palette.Hot;
            _crossB.Position = _enemy;
            _crossB.Rotation = Mathf.DegToRad(114f);
            _crossB.Scale = stroke;
            _crossB.Modulate = _palette.Hot;
        }

        // The blast.
        float blown = t - Blast;
        _boomFlash.Visible = blown is >= 0f and < 0.32f;
        if (_boomFlash.Visible)
        {
            float burst = blown / 0.32f;
            _boomFlash.Position = _enemy;
            _boomFlash.Scale = Vector2.One * Mathf.Lerp(14f, 75f, MoveCurve.Shape(burst, Ease.Out));
            _boomFlash.Modulate = new Color(_palette.Hot, 1f - burst * burst);
        }

        _boomRing.Visible = blown is >= 0f and < 0.5f;
        if (_boomRing.Visible)
        {
            float wave = blown / 0.5f;
            _boomRing.Position = _enemy;
            _boomRing.Scale = Vector2.One * Mathf.Lerp(5f, 60f, MoveCurve.Shape(wave, Ease.Out));
            _boomRing.Modulate = new Color(_palette.Mid, 0.9f * (1f - wave));
        }

        // ---- The screen -----------------------------------------------------------------------------
        float dark = MoveKit.Window(t, Sprout, Blast + 0.7f, Swell + 0.1f - Sprout, 0.45f);
        float rise = MoveKit.Window(t, Swell, Dash, 0.15f, 0.1f);
        float rush = MoveKit.Window(t, Dash - 0.03f, Arrive + 0.05f, 0.05f, 0.15f);
        float flash = Mathf.Max(0.85f * Fading(_clock - Pierce, 0.3f), 0.95f * Fading(t - Blast, 0.45f));
        Backdrop.Show(dark, rise, rush, flash, _clock, _homeGlobal.BasisXform(Vector2.Left).X > 0f);
    }

    private static float Fading(float since, float over)
    {
        if (since < 0f || since >= over)
        {
            return 0f;
        }

        float left = 1f - since / over;
        return left * left;
    }

    /// <summary>Dust from under its feet: as it leaves the ground and as it comes down.</summary>
    private void Kick()
    {
        _dust.Position = Vector2.Zero;
        _dust.Restart();
        _dust.Emitting = true;
    }

    private void ShakeVictim(float t)
    {
        if (_victim == null)
        {
            return;
        }

        if (!GodotObject.IsInstanceValid(_victim))
        {
            _victim = null;
            return;
        }

        Vector2 shift = Vector2.Zero;
        if (t >= Contact && t < Pierce)
        {
            // The drill is on it: pushed back, rattled.
            Vector2 forward = _homeGlobal.BasisXform(Vector2.Left).Normalized();
            float pushed = (t - Contact) / (Pierce - Contact);
            shift = forward * 40f * MoveCurve.Shape(pushed, Ease.Out)
                    + new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * 7f;
        }
        else if (t >= Pierce && t < Blast)
        {
            // Run through: a black shape, shoved along the way the drill went and trembling where it stands.
            float since = _clock - Pierce;
            _victim.Modulate = _victimTint.Lerp(new Color(Silhouette, _victimTint.A), Mathf.Clamp(since / 0.04f, 0f, 1f));
            Vector2 forward = _homeGlobal.BasisXform(Vector2.Left).Normalized();
            shift = forward * (40f + 30f * Mathf.Exp(-since * 7f)) * Mathf.Max(0f, 1f - since / 0.5f)
                    + new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * 5f;
        }
        else if (t >= Blast)
        {
            _victim.Modulate = _victimTint;
            float since = t - Blast;
            shift = new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * 14f * Mathf.Max(0f, 1f - since / 0.35f);
        }

        _victim.GlobalTransform = new Transform2D(0f, shift) * _victimHome;
    }

    /// <summary>The first few frames of the sprite's life: the drill and the effects are drawn once, all but
    /// invisible, so that nothing is built in the middle of the first charge.</summary>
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
        _spikeRoot.Visible = on;
        _spikeRoot.Modulate = new Color(1f, 1f, 1f, 0.01f);
        _drill.Visible = on;
        _spikes[0].Visible = on;
        if (on)
        {
            _drill.Place(new Vector2(0f, -1500f), Vector2.Up, 400f, 100f);
            _spikes[0].Place(new Vector2(0f, -1500f), Vector2.Up, 400f, 100f);
        }
    }

    private bool Crossed(float moment) => _last < moment && _time >= moment;
}
