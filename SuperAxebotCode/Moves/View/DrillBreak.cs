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
    // Cut down from 5 s, the drill through the enemy at about 2 s instead of 2.7 (the user,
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
    private const float Cross = Arrive + 0.26f; // a cross of light on the enemy
    private const float Blast = Arrive + 0.42f;
    private const float Flick = Blast - 0.13f;
    private const float Hold = Blast + 0.37f;
    private const float Shrunk = Hold + 0.14f; // needle retracts before the hop
    private const float Hop = Shrunk + 0.07f; // jumps for home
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
    private const float BeyondEnemy = 2540f;

    private const float LandingMargin = 2030f; // leave room for the forward arm
    private const float HalfWidth = 1100f;

    /// <summary>How far the drill works its way in while it grinds, before it breaks through.</summary>
    private const float Bite = 450f;

    private const float GrindEvery = 0.105f;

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
        new Key(Arrive, 24f), new Key(Arrive + 0.07f, 27f, Ease.Out), new Key(Flick, -12f, Ease.Out),
        new Key(Blast, 13f, Ease.In), new Key(Blast + 0.065f, 9f, Ease.Out), new Key(Hold, 9f),
        new Key(Hop, 14f), new Key(Hop + 0.15f, -12f, Ease.Out), new Key(Home, -4f),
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
        new Key(Arrive + 0.07f, -58f), new Key(Flick - 0.04f, -119f, Ease.Out), new Key(Flick, -116f),
        new Key(Blast - 0.045f, -210f, Ease.In), new Key(Blast, -252f, Ease.Out),
        new Key(Blast + 0.08f, -246f, Ease.Out), new Key(Hold, -246f),
        new Key(Shrunk, -269f, Ease.In), new Key(Hop + 0.06f, -340f, Ease.Out), new Key(Home, -360f));

    /// <summary>Which way the grown drill points, in degrees above straight ahead. One plain story: it swells
    /// where the arm holds it and stays there, turning; a breath in; it is brought down in one stroke, goes a
    /// hair past level with its own weight, then locks for the charge. After landing, the thin shaft
    /// swings back over the shoulder and stops on the explosion.</summary>
    private static readonly MoveCurve DrillLift = new(
        new Key(Swell, Held), new Key(Level, Held), new Key(Lifted, Held + 4f, Ease.Out),
        new Key(Levelled, -3f, Ease.In), new Key(Levelled + 0.07f, 0f, Ease.Out),
        new Key(Arrive, 0f), new Key(Arrive + 0.07f, 9f), new Key(Flick - 0.04f, 70f, Ease.Out), new Key(Flick, 67f),
        new Key(Blast - 0.045f, 161f, Ease.In), new Key(Blast, 203f, Ease.Out),
        new Key(Blast + 0.08f, 197f, Ease.Out), new Key(Hold, 197f), new Key(Shrunk, 220f, Ease.In));

    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Body =
    [
        ("cog", BonePuppet.Channel.Y, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -150f, Ease.Out), new Key(0.34f, -160f, Ease.Linear), new Key(0.42f, 60f, Ease.Out),
            new Key(RaiseFrom, -110f), new Key(Raised, 110f, Ease.In), new Key(Raised + 0.1f, 10f, Ease.Out), new Key(Sprout, 0f),
            new Key(Sprout + 0.05f, -50f, Ease.Out), new Key(Grown, -70f), new Key(Level, -60f), new Key(Lifted, 30f, Ease.Out),
            new Key(Levelled, -150f, Ease.In), new Key(Dash, -160f), new Key(Dash + 0.06f, 120f, Ease.In), new Key(Arrive, 60f), new Key(Arrive + 0.08f, -150f, Ease.Out),
            new Key(Flick, 65f, Ease.Out), new Key(Blast, -135f, Ease.In), new Key(Blast + 0.075f, -80f, Ease.Out), new Key(Hold, -80f), new Key(Hop, -165f), new Key(Hop + 0.1f, 100f, Ease.Out),
            new Key(Home, 40f), new Key(Home + 0.07f, -150f, Ease.Out), new Key(End, 0f))),
        ("cog", BonePuppet.Channel.X, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, 40f, Ease.Out), new Key(0.42f, -30f, Ease.Out), new Key(RaiseFrom, 60f),
            new Key(Raised, -30f, Ease.In), new Key(Raised + 0.1f, 0f, Ease.Out), new Key(Grown, 40f), new Key(Level, 40f),
            new Key(Lifted, 90f, Ease.Out), new Key(Levelled, 10f, Ease.In), new Key(Dash, 150f, Ease.Out),
            new Key(Dash + 0.06f, -220f, Ease.In), new Key(Arrive, -120f),
            new Key(Flick, 120f, Ease.Out), new Key(Blast, -155f, Ease.In), new Key(Hold, -155f), new Key(Hop, 0f))),
        ("body", BonePuppet.Channel.Rotation, BodyTurn),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, 10f, Ease.Out), new Key(0.42f, -20f, Ease.Out), new Key(RaiseFrom, -4f),
            new Key(Raised, -30f, Ease.In), new Key(Raised + 0.1f, -25f, Ease.Out),
            new Key(Grown, -26f), new Key(Level, -24f), new Key(Lifted, -28f), new Key(Levelled, -2f, Ease.In), new Key(Dash + 0.06f, 10f, Ease.In),
            new Key(Arrive, 6f), new Key(Flick, -8f), new Key(Blast, 12f, Ease.In), new Key(Hold, 12f), new Key(Hop, 0f), new Key(End, 0f))),
        ("arm_lower_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -30f, Ease.Out), new Key(0.44f, 25f, Ease.Out), new Key(RaiseFrom, 5f), new Key(Raised, 55f, Ease.In),
            new Key(Shrunk, 55f), new Key(Hop + 0.04f, 20f, Ease.Out), new Key(Home, 0f))),
        // The hammer arm, on the far side: flung out with the drills, trailing in the charge.
        ("arm_upper_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -14f, Ease.Out), new Key(0.44f, -50f, Ease.Out), new Key(RaiseFrom, -44f),
            new Key(Raised, 14f, Ease.In), new Key(Raised + 0.1f, 6f, Ease.Out),
            new Key(Grown, 0f), new Key(Level, 0f), new Key(Lifted, -8f, Ease.Out), new Key(Levelled, 34f, Ease.In), new Key(Dash + 0.06f, 55f, Ease.In), new Key(Arrive, 50f),
            new Key(Flick, 27f, Ease.Out), new Key(Blast, -6f, Ease.In), new Key(Hold, -6f), new Key(Hop, 0f))),
        ("arm_lower_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -25f, Ease.Out), new Key(0.44f, 50f, Ease.Out), new Key(Raised, 15f), new Key(Arrive, 12f), new Key(Flick, -11f), new Key(Blast, 28f), new Key(Hold, 28f), new Key(Hop, 0f)))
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
    private readonly Node2D _ink = new();
    private readonly ShapeBatch _lines = new();
    private readonly CpuParticles2D _wind;
    private readonly CpuParticles2D _dust;
    private readonly ImpactFx _sproutFx;
    private readonly ImpactFx _pierceFx;
    private readonly ImpactFx _blastFx;
    private readonly ImpactFx[] _grindFx = new ImpactFx[4];
    private readonly CpuParticles2D _grind;
    private readonly Sprite2D _grindFlash;
    private int _ground;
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
    private Vector2 _frameShift;
    private Color _homeTint;
    private int _homeZ;
    private Vector2 _axis = Vector2.Up;
    private Node2D? _victim;
    private Transform2D _victimHome;
    private Color _victimTint;
    private Vector2 _victimShift;
    private int _warm = 3;

    /// <summary>What it does to the screen behind the fighters. Whoever sets the moves up puts
    /// <see cref="MoveBackdrop.Node"/> there; without that the move plays on the fight as it is.</summary>
    public MoveBackdrop Backdrop { get; }

    /// <summary>The beats of the move as they pass: "spikes", "raise", "sprout", "swell", "grown", "level", "dash", "contact", "grind" (several), "pierce",
    /// "arrive", "cross", "flick", "blast", "hop", "land", "end". For sounds, screen shake and the like.</summary>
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
            Emitting = false, OneShot = true, Explosiveness = 0.9f, Amount = 42, Lifetime = 0.79f, LocalCoords = true,
            Texture = art.Lump, Spread = 180f, InitialVelocityMin = 1500f, InitialVelocityMax = 8100f,
            DampingMin = 9000f, DampingMax = 13000f, Gravity = new Vector2(0f, -1300f),
            ScaleAmountMin = 9f, ScaleAmountMax = 21f,
            ScaleAmountCurve = MoveKit.Shape((0f, 0.3f), (0.15f, 1f), (0.6f, 0.85f), (1f, 0.1f))
        };
        _fire = new CpuParticles2D
        {
            Material = fire, AngleMin = 0f, AngleMax = 360f,
            Emitting = false, OneShot = true, Explosiveness = 0.9f, Amount = 60, Lifetime = 0.7f, LocalCoords = true,
            Texture = art.Lump, Spread = 180f, InitialVelocityMin = 1200f, InitialVelocityMax = 7350f,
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
        _world.Draw += DrawBlast;
        _world.AddChild(_fireBack);
        _world.AddChild(_fire);
        _world.AddChild(_boomRing);
        _world.AddChild(_boomFlash);
        _world.AddChild(_debris);
        _world.AddChild(_holeCore);
        _world.AddChild(_crossA);
        _world.AddChild(_crossB);
        _pierceFx = new ImpactFx(_world, art);
        _blastFx = new ImpactFx(_world, art);

        // The drill biting: a steady spray of sparks thrown back off its point, and a light that will not
        // hold still.
        _grind = new CpuParticles2D
        {
            Emitting = false, Amount = 54, Lifetime = 0.245f, LocalCoords = true, Texture = art.Streak, ParticleFlagAlignY = true,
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

        _drill = new DrillProp(_fx, art, 5.25f);
        _fx.AddChild(_ink);
        _ink.Draw += () => _lines.Flush(_ink);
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
        _homeTint = _sprite.Modulate;
        _homeZ = _sprite.ZIndex;
        _frameShift = Vector2.Zero;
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
        _world.QueueRedraw();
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
        _sprite.Modulate = _homeTint;
        _sprite.ZIndex = _homeZ;
        _world.Modulate = Colors.White;
        _world.ZIndex = 0;
        _ink.Modulate = Colors.White;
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

        _lines.Clear();
        _fx.Visible = false;
        _spikeRoot.Visible = false;
        _drill.Visible = false;
        foreach (DrillProp spike in _spikes)
        {
            spike.Visible = false;
        }

        foreach (Sprite2D sprite in new[] { _holeCore, _crossA, _crossB, _boomFlash, _boomRing })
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
        float steady = MoveKit.Window(t, RaiseFrom, Hop + 0.03f, Raised - RaiseFrom, 0.1f);
        _puppet.Set(_arm, BonePuppet.Channel.Rotation, ArmCurve.At(t) - BodyTurn.At(t) * steady + _trim);

        // The trailing foot plants behind the shoulder before the wrist flick.
        float stance = MoveKit.Window(t, Arrive - 0.04f, Hop, 0.11f, 0.14f);
        float back = FeetBack.At(t);
        float up = FeetUp.At(t);
        _puppet.Set(_footNear, BonePuppet.Channel.X, back + 245f * stance);
        _puppet.Set(_footNear, BonePuppet.Channel.Y, up);
        _puppet.Set(_footFar, BonePuppet.Channel.X, back * 1.3f - 220f * stance);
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
        // At the edge, carry the scenery of the hit back with the victim just enough
        // to frame the landing. The owner's normal transform is restored on return.
        float pan = MoveCurve.Shape((t - Pierce) / (Arrive - Pierce), Ease.Out)
            * (1f - MoveCurve.Shape((t - Hop) / (Home - Hop), Ease.InOut));
        _frameShift = Vector2.Right * Mathf.Max(0f, _beyond - _enemy.X + BeyondEnemy) * pan;
        _world.Position = _frameShift - _moved;
        Backlight(t);
        _lines.Clear();
        _ink.QueueRedraw();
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
        if (t >= Swell + 0.05f && t < Shrunk)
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
        Vector2 tip = hand;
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

            if (t >= Pierce)
            {
                // The outer flights fold in while the shaft is still extended.
                float close = MoveCurve.Shape((t - Pierce - 0.09f) / 0.19f, Ease.InOut);
                float left = 1f - MoveCurve.Shape((t - Hold) / (Shrunk - Hold), Ease.InOut);
                length = Mathf.Lerp(length, 2340f, close) * left;
                radius = Mathf.Lerp(radius, 158f, close) * left;
            }

            // Limit the spin so the blades still turn forward at 30 frames per second.
            float fury = t < Dash ? Mathf.Lerp(2f, 6.5f, Mathf.Clamp((t - Sprout) / (Dash - Sprout), 0f, 1f))
                : t < Pierce ? 9.5f : t < Arrive ? 7f : 3f;
            _spun += fury * _delta;
            float heat = t < Swell ? 0.3f : t < Dash ? Mathf.Lerp(0.45f, 0.8f, (t - Swell) / (Dash - Swell)) : t < Arrive ? 1f : 0.4f;
            length *= 1f + (Stretch - 1f) * MoveKit.Window(t, Dash, Arrive, 0.06f, 0.1f);
            if ((t < Levelled || t >= Arrive) && _axis.Y < -0.05f)
            {
                // Leave space for the tip in a close-up or a short viewport.
                float top = (_homeGlobal.AffineInverse() * new Vector2(_homeGlobal.Origin.X, 32f)).Y;
                length = Mathf.Min(length, Mathf.Max(0f, (hand.Y - top) / -_axis.Y + 120f));
            }
            Vector2 root = hand - _axis * Mathf.Min(140f, length * 0.05f);
            tip = root + _axis * length;
            _drill.Place(root, _axis, length, radius);
            float flare = MoveKit.Window(t, Swell, Arrive, 0.19f, 0.12f);
            if (flare > 0f && length > 40f) SpinLines(root, length, radius, flare);
            _drill.Turn(_spun, heat);
            if (t > Flick && t < Blast + 0.075f) FlickArc(t, tip);
        }

        _drill.Visible = drilling && length > 40f;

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

        if (t < Contact)
        {
            if (t >= Levelled)
            {
                // Level now: this is the height the drill will fly at. The Axebot drops (never far, or it
                // would plough the ground) or rises to put it on the enemy's middle. And this is how far it
                // must go to put the drill's point on the enemy.
                _dip = Mathf.Clamp(_enemy.Y - hand.Y, -600f, 260f);
                _reach = Mathf.Min(_enemy.X - (hand.X + 140f - _big * Stretch), _stepBack - 250f);
            }

            // Keep enough of the stage in front of the body to read the silhouette.
            float edge = (_homeGlobal.AffineInverse() * new Vector2(forward.X > 0f ? view.Size.X : 0f, _homeGlobal.Origin.Y)).X;
            _beyond = Mathf.Max(_enemy.X - BeyondEnemy, edge + LandingMargin);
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
        Vector2 mark = _enemy + _homeGlobal.AffineInverse().BasisXform(_victimShift);
        if (t >= Contact && t < Blast) Bore(mark + _frameShift - _moved, t);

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
            _sproutFx.Fire(tip, _axis, 0.68f, 60f);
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
        Vector2 point = tip + _moved;
        bool grinding = t >= Contact && t < Pierce;
        _grind.Emitting = grinding;
        _grindFlash.Visible = grinding;
        if (grinding)
        {
            _grind.Position = point;
            _grindFlash.Position = point;
            _grindFlash.Scale = Vector2.One * (4.6f + Mathf.Sin(76f * t));
            _grindFlash.Modulate = new Color(_palette.Hot, _random.RandfRange(0.55f, 1f));
            int due = (int)((t - Contact) / GrindEvery) + 1;
            if (_ground < due)
            {
                _ground = due;
                _grindFx[due % _grindFx.Length].Fire(point, new Vector2(1f, -0.3f).Normalized(), _random.RandfRange(0.26f, 0.48f), 75f);
                Beat?.Invoke("grind");
            }
        }

        foreach (ImpactFx impact in _grindFx)
        {
            impact.Update(_delta);
        }

        if (Crossed(Pierce))
        {
            _pierceFx.Fire(mark, Vector2.Left, 1.36f, 57f);
            Beat?.Invoke("pierce");
        }

        if (Crossed(Arrive))
        {
            Kick();
            Beat?.Invoke("arrive");
        }

        if (Crossed(Flick))
        {
            Beat?.Invoke("flick");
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

        float holed = MoveKit.Window(t, Pierce, Blast, 0.05f, 0.04f);
        _holeCore.Visible = holed > 0f;
        if (holed > 0f)
        {
            _holeCore.Position = mark;
            _holeCore.Scale = Vector2.One * (4.6f + 0.7f * Mathf.Sin(t * 27f));
            _holeCore.Modulate = new Color(_palette.Mid, 0.73f * holed);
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
            _crossA.Position = mark;
            _crossA.Rotation = Mathf.DegToRad(24f);
            _crossA.Scale = stroke;
            _crossA.Modulate = _palette.Hot;
            _crossB.Position = mark;
            _crossB.Rotation = Mathf.DegToRad(114f);
            _crossB.Scale = stroke;
            _crossB.Modulate = _palette.Hot;
        }

        // The blast.
        float blown = t - Blast;
        if (t >= Blast && _last < Shrunk) _world.QueueRedraw();
        _boomFlash.Visible = blown is >= 0f and < 0.32f;
        if (_boomFlash.Visible)
        {
            float burst = blown / 0.32f;
            _boomFlash.Position = _enemy;
            _boomFlash.Scale = Vector2.One * Mathf.Lerp(12f, 47f, MoveCurve.Shape(burst, Ease.Out));
            _boomFlash.Modulate = new Color(_palette.Hot, 1f - burst * burst);
        }

        _boomRing.Visible = blown is >= 0f and < 0.5f;
        if (_boomRing.Visible)
        {
            float wave = blown / 0.5f;
            _boomRing.Position = _enemy;
            _boomRing.Scale = Vector2.One * Mathf.Lerp(5f, 41f, MoveCurve.Shape(wave, Ease.Out));
            _boomRing.Modulate = new Color(_palette.Mid, 0.9f * (1f - wave));
        }

        // ---- The screen -----------------------------------------------------------------------------
        float dark = MoveKit.Window(t, Sprout, Blast + 0.7f, Swell + 0.1f - Sprout, 0.45f);
        float rise = MoveKit.Window(t, Swell, Dash, 0.15f, 0.1f);
        float rush = MoveKit.Window(t, Dash - 0.03f, Arrive + 0.05f, 0.05f, 0.15f);
        float flash = Mathf.Max(0.85f * Fading(_clock - Pierce, 0.3f), 0.95f * Fading(t - Blast, 0.45f));
        float afterglow = blown < 0f ? 0f : 0.93f * (1f - MoveCurve.Shape(blown / (Shrunk - Blast), Ease.InOut));
        Backdrop.Show(dark * 0.82f, rise * 0.29f, rush * 0.39f, Mathf.Max(flash * 0.68f, afterglow), _clock, _homeGlobal.BasisXform(Vector2.Left).X > 0f);
    }

    // A short, faceted backlight behind the pose. Separate the long rays from the
    // rising embers so the silhouettes of the hammer and the two feet stay clear.
    private readonly ShapeBatch _rays = new();

    private void DrawBlast()
    {
        if (!Playing || _time < Blast || _time >= Shrunk) return;
        float u = (_time - Blast) / (Shrunk - Blast);
        float open = 0.55f + 0.45f * MoveCurve.Shape(u / 0.32f, Ease.Out);
        float fade = 1f - MoveCurve.Shape(u, Ease.InOut);
        for (int i = 0; i < 18; i++)
        {
            float angle = Mathf.Tau * i / 18f + 0.18f * Mathf.Sin(i * 23f);
            Vector2 way = Vector2.FromAngle(angle);
            float length = (3500f + 1550f * Mathf.Sin(i * 37f)) * open;
            Vector2 edge = _enemy + way * length;
            Vector2 wing = way.Orthogonal() * (260f + 320f * (i % 2)) * fade;
            Color core = new(_palette.Hot, fade);
            Color end = new(_palette.Mid, 0.56f * fade);
            _rays.Triangle(_enemy - wing, edge, _enemy + wing, core, end, core);
        }
        _rays.Flush(_world);
    }

    private void Backlight(float t)
    {
        // Let the blast pass behind the entire rig, including borrowed parts. Cancel
        // the actor tint on the effects layer so the fire keeps its own colours.
        float amount = t < Blast ? 0f : 1f - MoveCurve.Shape((t - Hold) / (Shrunk - Hold), Ease.InOut);
        float light = Mathf.Lerp(1f, 0.072f, amount);
        _sprite.Modulate = _homeTint * new Color(light, light, light);
        _sprite.ZIndex = amount > 0f ? Mathf.Min(4096, _homeZ + 2) : _homeZ;
        _world.ZIndex = amount > 0f ? -1 : 0;
        _ink.Modulate = _world.Modulate = new Color(1f / light, 1f / light, 1f / light);
    }

    // Draw the trailing edge of the sweep at the wrist's actual radius. Sample
    // the curve rather than previous frames so it also reads at fast game speed.
    private void FlickArc(float t, Vector2 tip)
    {
        Vector2 shoulder = _puppet.Where(_arm);
        float end = DrillLift.At(Mathf.Min(t, Blast));
        float start = Mathf.Max(67f, end - 104f);
        float fade = 1f - MoveCurve.Shape((_clock - BlastTime) / 0.085f, Ease.Out);
        float radius = tip.DistanceTo(shoulder);
        float angle = (tip - shoulder).Angle();
        for (int i = 0; i < 2; i++)
        {
            Vector2 last = default, inside = default;
            float reach = radius * (1f - 0.15f * i);
            for (int j = 0; j <= 28; j++)
            {
                float u = j / 28f;
                Vector2 axis = Vector2.FromAngle(angle - Mathf.DegToRad((end - start) * (1f - u)));
                Vector2 p = shoulder + axis * reach;
                Vector2 q = p - axis * ((i == 0 ? 192f : 63f) * fade * Mathf.Sin(Mathf.Pi * u));
                if (j > 0) _lines.Quad(last, p, q, inside, i == 0 ? _palette.Hot : _palette.Mid);
                last = p;
                inside = q;
            }
        }
    }

    // Two open sweeps wrap the turning bit. Only the near side crosses its face.
    // The visible length, pitch and light all come from the drill used this frame.
    private void SpinLines(Vector2 root, float length, float radius, float strength)
    {
        Vector2 across = _axis.Orthogonal();
        for (int i = 0; i < 2; i++)
        {
            float phase = _spun * 0.28f + 0.5f * i;
            Vector2 last = default, inner = default;
            for (int j = 0; j <= 64; j++)
            {
                float u = j / 64f;
                float angle = Mathf.Tau * (u * 1.12f - phase);
                float wave = Mathf.Sin(angle);
                float facing = Mathf.Clamp(0.55f + Mathf.Cos(angle) * 1.6f, 0f, 1f);
                float girth = radius * (1.38f - u * 0.99f);
                Vector2 p = root + _axis * (length * (0.08f + 0.9f * u)) + across * (wave * girth);
                float weight = strength * Mathf.Sin(u * Mathf.Pi) * facing;
                Vector2 q = p - (across * wave + _axis * 0.72f) * (96f * weight);
                if (j > 0)
                {
                    _lines.Triangle(last, p, q, _palette.Mid, _palette.Mid, _palette.Hot);
                    _lines.Triangle(last, q, inner, _palette.Mid, _palette.Hot, _palette.Hot);
                }
                last = p;
                inner = q;
            }
        }
    }

    // Three hooked cuts stay anchored to the victim. On breakthrough they open out
    // into a pressure wave, leaving a small, tight spiral for the delayed detonation.
    private void Bore(Vector2 at, float t)
    {
        float charge = MoveCurve.Shape((t - Contact) / (Pierce - Contact), Ease.In);
        float fade = 1f - MoveCurve.Shape((t - Cross) / (Blast - Cross), Ease.In);
        float spin = (t - Contact) * 14f;
        float r = (305f + 285f * charge) * fade;
        for (int i = 0; i < 3; i++)
        {
            float angle = spin + i * Mathf.Tau / 3f;
            Sweep(at, angle, r, 135f * fade, t < Pierce ? 0.48f : 0.95f, _palette.Hot);
            Sweep(at, angle - 0.36f, r * 1.15f, 78f * fade, t < Pierce ? 0.48f : 0.95f, _palette.Mid);
        }

        float age = _clock - Pierce;
        if (age is < 0f or >= 0.38f) return;
        float wave = MoveCurve.Shape(age / 0.38f, Ease.Out);
        float left = 1f - age / 0.38f;
        for (int i = 0; i < 3; i++)
            Sweep(at, 0.48f + i * Mathf.Tau / 3f + wave, 680f + 1770f * wave, 245f * left, 0.39f, _palette.Hot);
        for (int i = -1; i <= 1; i++)
        {
            Vector2 mid = at + new Vector2(-780f * wave, i * 325f * wave);
            Vector2 w = Vector2.Down * (i == 0 ? 146f : 56f) * left * left;
            _lines.Quad(mid - w, mid + new Vector2(-4200f, 140f * i) * (0.42f + wave),
                mid + w, mid + Vector2.Right * 2600f * left, i == 0 ? _palette.Hot : _palette.Mid);
        }
    }

    private void Sweep(Vector2 origin, float angle, float radius, float width, float aspect, Color colour)
    {
        Vector2 previous = default, previousInner = default;
        for (int j = 0; j <= 17; j++)
        {
            float u = j / 17f;
            Vector2 normal = Vector2.FromAngle(angle + 1.92f * u) * new Vector2(aspect, 1f);
            Vector2 outer = origin + normal * (radius * (1.06f - 0.25f * u));
            Vector2 inner = outer - normal * (width * u * (2f - u));
            if (j > 0) _lines.Quad(previous, outer, inner, previousInner, colour);
            previous = outer;
            previousInner = inner;
        }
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
        _victimShift = Vector2.Zero;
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
            shift = forward * (270f * _homeGlobal.X.Length()) * MoveCurve.Shape(pushed, Ease.Out)
                    + new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * 7f;
        }
        else if (t >= Pierce && t < Blast)
        {
            // Run through: a black shape, shoved along the way the drill went and trembling where it stands.
            float since = _clock - Pierce;
            _victim.Modulate = _victimTint.Lerp(new Color(Silhouette, _victimTint.A), Mathf.Clamp(since / 0.04f, 0f, 1f));
            Vector2 forward = _homeGlobal.BasisXform(Vector2.Left).Normalized();
            shift = forward * (_homeGlobal.X.Length() * (270f + 165f * Mathf.Exp(-since * 7f))) * Mathf.Max(0f, 1f - since / 0.5f)
                    + new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * (4f * Mathf.Max(0f, 1f - since / 0.32f));
        }
        else if (t >= Blast)
        {
            _victim.Modulate = _victimTint;
            float since = t - Blast;
            shift = new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * 14f * Mathf.Max(0f, 1f - since / 0.35f);
        }

        _victimShift = shift;
        _victim.GlobalTransform = new Transform2D(0f, shift + _homeGlobal.BasisXform(_frameShift)) * _victimHome;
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
