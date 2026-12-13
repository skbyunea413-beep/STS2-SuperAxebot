using Godot;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 변신 돌진 (working name): the Axebot leaps and bursts apart, lightning spitting at every joint that has come
/// apart, and without hanging in the air a moment (the user's wish: "공중에서 잠깐 멈추는걸 없애고 잠깐 파지직하며
/// 변하게") the parts drop back in, one after another, as a badly built truck: legs lying flat for a chassis, the
/// belly grate four times over for wheels, the ball of a body sitting on top with the head on it, the hammer
/// stuck out in front as a ram and the axe under it as a plough. It sputters, charges the enemy, and at the
/// blow it is the truck that breaks: the parts fly, bounce and lie about. Then they come home one after
/// another and snap back on, legs first and the head last.
///
/// How it is done. The Axebot's own sprite keeps only its body and head; every other part is a copy of the
/// sprite that shows nothing but that part, posed as the idle loop's first frame, and is put wherever the
/// part should be (the numbers for the truck were tried out on those same pictures). The sprite itself never
/// leaves its spot: the body is carried about by its bones, so the head, whatever is worn on it and the
/// body's paint all come along untouched.
///
/// All places and angles here are in the rig's own terms with y UP and angles counter-clockwise, as the
/// Spine tools count (the rig faces left, so forward is -x); they are turned over for Godot in one place.
/// </summary>
public sealed class TruckRush : IAxebotMove
{
    /// <summary>Seconds from the start to the blow.</summary>
    public const float ContactTime = Contact;

    /// <summary>Seconds until the Axebot is whole and in its idle stance again.</summary>
    public const float Length = End;

    // Cut down from about 5 s to a little over 3 (the user: "연출이 상당히 길어. 좀 축약해보자"): every beat is
    // still there, each given less time, and most taken from after the blow, when the card has done its work.
    private const float Split = 0.32f; // it comes apart
    private const float Formed = 0.47f; // the parts are flung as far out as they go: they do not stop there
    private const float Pull = 0.48f; // they turn back in...
    private const float Gather = 0.57f; // ...and drop into place
    private const float Thud = 0.74f; // the body is down
    private const float Hurry = 0.42f; // how much quicker than the table says the parts land, one after another
    private const float Built = Thud + 0.98f * Hurry; // the last part (the head) is on: a truck, of sorts
    private const float Go = Built + 0.26f;
    private const float Contact = Go + 0.4f;
    private const float Lying = Contact + 0.4f; // the parts lie where they fell; the first one starts home
    private const float Quick = 0.5f; // how much quicker than the table says they start home, one after another
    private const float Whole = Lying + 1.6f * Quick; // the last one is on
    private const float End = Whole + 0.2f;

    private const float Leap = 450f; // how high the body hangs while its parts are in the ring
    private const float HeadLift = 760f; // how high above the body the head is tossed
    private const float RingWide = 1500f;
    private const float RingAhead = 380f; // the ring's middle, ahead of the body's: the screen's edge is close behind
    private const float RingHigh = 1250f;
    private const float Sit = -112f; // the body on the truck, against where it stands
    private const float Face = -1800f; // the front of the ram, from the truck's middle
    private const float Gravity = 15000f;

    /// <summary>The middle of the ball of a body, where the body's bone ("cog") is, and where the head's bone
    /// is, on the idle loop's first frame.</summary>
    private static readonly Vector2 Ball = new(156f, 1442f);
    private static readonly Vector2 Cog = new(166f, 1174f);
    private static readonly Vector2 Neck = new(58f, 1935f);

    /// <summary>Where the enemy is taken to be when nobody is aimed at.</summary>
    private static readonly Vector2 DefaultEnemy = new(-5200f, 1350f);

    private static readonly StringName SetColor = "set_color";
    private static readonly StringName BeforePose = "before_world_transforms_change";
    private static readonly StringName[] PaintNames = ["normal_material", "additive_material", "multiply_material", "screen_material"];
    private static readonly Color Unseen = new(1f, 1f, 1f, 0f);
    private static readonly Color Steel = new(0.46f, 0.44f, 0.47f);
    private static readonly Color SteelDark = new(0.24f, 0.22f, 0.26f);
    private static readonly Color BoltOuter = new(0.2f, 0.6f, 1f);
    private static readonly Color BoltMid = new(0.45f, 0.85f, 1f);

    /// <summary>One part: which pictures, where their middle is on the idle loop's first frame, and its place
    /// in the truck, in the ring, and in the order of things.</summary>
    private readonly record struct Spec(
        string Name, string[] Slots, Vector2 Pivot, bool Front, Vector2 TruckAt, float TruckAngle, float Size, float Shade,
        float Join, float Ring, float Floor, float Back, float Flight = 0.16f);

    // In each layer, in the order they are drawn: the back layer is behind the body, the front one before it.
    private static readonly Spec[] Specs =
    [
        new("wheel far front", ["tummy grate"], new(-234f, 1268f), false, new(-560f, 330f), 0f, 0.95f, 0.55f, 0.12f, 198f, 270f, 0.58f, 0.12f),
        new("wheel far rear", ["tummy grate"], new(-234f, 1268f), false, new(760f, 330f), 0f, 0.95f, 0.55f, 0.18f, 342f, 270f, 0.62f, 0.12f),
        new("far thigh", ["bottom leg"], new(-326f, 932f), false, new(780f, 1330f), -15f, 1f, 0.75f, 0.72f, 215f, 120f, 0.16f),
        new("far leg", ["bottom foot", "toe 4", "toe 3", "toe 2", "toe 1"], new(-600f, 442f), false, new(-300f, 690f), 84f, 1f, 0.75f, 0f, 243f, 320f, 0f),
        new("axe upper arm", ["top arm 1"], new(302f, 1452f), false, new(-520f, 640f), -40f, 1f, 0.8f, 0.34f, 55f, 110f, 0.82f),
        new("hammer upper arm", ["arm upper left"], new(-132f, 1610f), false, new(-560f, 1170f), -51f, 1f, 1f, 0.38f, 125f, 110f, 0.76f),
        new("hammer", ["hammer"], new(-848f, 1670f), false, new(-1340f, 1160f), 21f, 1f, 1f, 0.64f, 180f, 240f, 1f),
        new("hammer forearm", ["bottom arm left", "bottom arm fill"], new(-536f, 1470f), false, new(-900f, 1150f), 15f, 1f, 1f, 0.5f, 152f, 180f, 0.88f),

        new("near leg", ["top foot", "toe 5", "toe 6", "toe 7", "toe 8", "toe 6 top layer"], new(578f, 356f), true, new(230f, 590f), 72f, 1f, 1f, 0.04f, 295f, 320f, 0.08f),
        new("near thigh", ["top leg"], new(472f, 934f), true, new(1030f, 1200f), 25f, 1f, 1f, 0.8f, 325f, 120f, 0.22f),
        new("axe forearm", ["arm 2"], new(-44f, 1244f), true, new(-900f, 520f), 28f, 1f, 1f, 0.44f, 28f, 180f, 0.94f),
        new("axe", ["axe"], new(-632f, 1414f), true, new(-1300f, 420f), -20f, 1f, 1f, 0.56f, 0f, 240f, 1.06f),
        new("wheel near front", ["tummy grate"], new(-234f, 1268f), true, new(-700f, 280f), 0f, 1.1f, 1f, 0.24f, 269f, 290f, 0.66f, 0.12f),
        new("wheel near rear", ["tummy grate"], new(-234f, 1268f), true, new(640f, 280f), 0f, 1.1f, 1f, 0.3f, 76f, 290f, 0.7f, 0.12f)
    ];

    /// <summary>When the body and the head start home, counted from <see cref="Lying"/>, and how long each
    /// is on the way.</summary>
    private const float BodyBack = 0.3f * Quick;
    private const float BodyFlight = 0.26f;
    private const float HeadBack = 1.16f * Quick;
    private const float HeadFlight = 0.2f;

    private sealed class Part
    {
        public required Spec Spec;
        public required Node2D Node;
        public GodotObject[] Slots = [];
        public bool[] Mine = [];
        public bool Wheel;
        public float Seed;

        public Vector2 At;
        public float Angle; // radians
        public float Size = 1f;
        public Vector2 From; // where it was when it last set off for somewhere
        public float FromAngle;
        public float FromSize = 1f;
        public Vector2 Speed;
        public float Spin;
        public bool Joined;
        public bool Home;
    }

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly int _cog;
    private readonly int _head;
    private readonly GodotObject?[] _hidden; // the Axebot's own pictures of the parts that are copies
    private readonly GodotObject? _shadow;

    private readonly Node2D? _back;
    private readonly Node2D _rear = new(); // behind the body
    private readonly Node2D _front = new(); // before it
    private readonly Node2D _fx = new();
    private readonly List<Part> _parts = [];
    private readonly Node2D _bolts; // lightning from joint to joint, behind everything
    private readonly Dictionary<string, Part> _named = [];
    private readonly Texture2D _soft;
    private readonly RandomNumberGenerator _boltDice = new(); // its own, so the forks do not decide how the wreck flies
    private float _charge; // how hard the lightning plays: 0 none
    private bool _seatedBody; // the body is down on the truck: a joint with both sides seated has no lightning
    private bool _seatedHead;
    private readonly Polygon2D _truckShadow;
    private readonly CpuParticles2D _dust;
    private readonly CpuParticles2D _smoke;
    private readonly CpuParticles2D _bits;
    private readonly ImpactFx[] _clunks = new ImpactFx[3];
    private readonly CpuParticles2D[] _ticks = new CpuParticles2D[6];
    private int _nextTick;
    private readonly ImpactFx _crash;
    private readonly RandomNumberGenerator _random = new();

    private FurnacePalette _palette = FurnacePalette.From(FurnacePalette.FactoryGlow);
    private float _clock = -1f;
    private float _time;
    private float _last;
    private float _delta;
    private int _nextClunk;
    private bool _apart;

    private Transform2D _homeGlobal;
    private Vector2 _enemy; // y up, in the sprite's space
    private float _reach; // how far the truck drives
    private float _truck; // how far it has driven
    private float _rolled;
    private float _pitch; // radians: the truck's nose down
    private float _hop;

    // The body and the head: where the middle of the ball is and how it is turned; where the neck is and how
    // the head is turned (only when it is off the body).
    private Vector2 _ball;
    private float _roll;
    private Vector2 _ballSpeed;
    private Vector2 _ballFrom;
    private float _rollFrom;
    private bool _headOff;
    private Vector2 _neck;
    private float _nod;
    private Vector2 _neckSpeed;
    private float _nodSpin;
    private Vector2 _neckFrom;
    private float _nodFrom;
    private bool _wrecked;

    private Node2D? _victim;
    private Transform2D _victimHome;
    private float _struck = -1f;

    /// <summary>The beats of the move as they pass: "crouch", "split" (it comes apart), "pull" (the parts draw
    /// in), "drop" (the lightning stops), "thud" (the body is down), "clunk" (a part landing on the truck;
    /// several), "built", "rev", "go", "crash" (the blow: the truck breaks up), "bounce" (a part hitting the
    /// floor; several), "snap" (a part back on the Axebot; several), "whole", "end".</summary>
    public event Action<string>? Beat;

    public bool Playing => _clock >= 0f;

    public TruckRush(Node2D sprite, GodotObject skeleton, BonePuppet puppet, MoveArt art)
    {
        _sprite = sprite;
        _puppet = puppet;
        _soft = art.Soft;
        _cog = puppet.Bone("cog");
        _head = puppet.Bone("head");
        // Asked for once: the runtime hands out a new wrapper object each time.
        _hidden = Specs.SelectMany(spec => spec.Slots).Where(name => name != "tummy grate").Distinct()
            .Select(name => skeleton.Call("find_slot", name).AsGodotObject()).ToArray();
        _shadow = skeleton.Call("find_slot", "shadow").AsGodotObject();

        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        // Behind the body: under a helper node on the rig's rearmost picture. Before it: a plain child, which
        // is drawn over the whole rig.
        if (ClassDB.ClassExists("SpineSlotNode") && ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is Node2D back)
        {
            back.Set("slot_name", "shadow");
            sprite.AddChild(back);
            back.AddChild(_rear);
            _back = back;
        }
        else
        {
            sprite.AddChild(_rear);
        }

        sprite.AddChild(_front);
        sprite.AddChild(_fx);
        _rear.Visible = false;
        _front.Visible = false;
        _fx.Visible = false;

        _truckShadow = new Polygon2D { Color = new Color(0f, 0f, 0f, 0.3f), Visible = false };
        Vector2[] oval = new Vector2[20];
        for (int i = 0; i < oval.Length; i++)
        {
            float turn = Mathf.Tau * i / oval.Length;
            oval[i] = new Vector2(Mathf.Cos(turn) * 1500f, Mathf.Sin(turn) * 130f);
        }

        _truckShadow.Polygon = oval;
        _rear.AddChild(_truckShadow);
        // Lightning goes behind everything, so that it is seen in the gaps between the parts and not across
        // their faces.
        _bolts = new Node2D { Material = add, Visible = false };
        _bolts.Connect(CanvasItem.SignalName.Draw, Callable.From(DrawBolts));
        _rear.AddChild(_bolts);

        _dust = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Explosiveness = 0.95f, Amount = 18, Lifetime = 0.55f, LocalCoords = true,
            Texture = art.Soft, Direction = Vector2.Up, Spread = 88f, InitialVelocityMin = 700f, InitialVelocityMax = 3600f,
            DampingMin = 6000f, DampingMax = 6000f, Gravity = new Vector2(0f, -300f),
            ScaleAmountMin = 1.6f, ScaleAmountMax = 3.6f, ScaleAmountCurve = MoveKit.Shape((0f, 0.4f), (0.3f, 0.85f), (1f, 1f)),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.2f, 1f],
                Colors = [new Color(0.7f, 0.64f, 0.58f, 0f), new Color(0.7f, 0.64f, 0.58f, 0.42f), new Color(0.6f, 0.56f, 0.52f, 0f)]
            }
        };
        _fx.AddChild(_dust);
        _smoke = new CpuParticles2D
        {
            Emitting = false, Amount = 14, Lifetime = 0.7f, LocalCoords = true, Texture = art.Soft, Direction = new Vector2(0.5f, -1f),
            Spread = 25f, InitialVelocityMin = 900f, InitialVelocityMax = 1800f, DampingMin = 1500f, DampingMax = 1500f,
            Gravity = new Vector2(0f, -700f), ScaleAmountMin = 1.2f, ScaleAmountMax = 2.4f,
            ScaleAmountCurve = MoveKit.Shape((0f, 0.4f), (1f, 1f)),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.15f, 1f],
                Colors = [new Color(0.2f, 0.19f, 0.2f, 0f), new Color(0.2f, 0.19f, 0.2f, 0.6f), new Color(0.3f, 0.29f, 0.3f, 0f)]
            }
        };
        _fx.AddChild(_smoke);
        _bits = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Explosiveness = 1f, Amount = 22, Lifetime = 0.6f, LocalCoords = true,
            Texture = art.Lump, Spread = 80f, Gravity = new Vector2(0f, 9000f), Direction = new Vector2(0.4f, -1f),
            InitialVelocityMin = 2200f, InitialVelocityMax = 7000f, DampingMin = 2500f, DampingMax = 2500f,
            AngleMin = 0f, AngleMax = 360f, ScaleAmountMin = 0.8f, ScaleAmountMax = 2.1f,
            ColorRamp = new Gradient { Offsets = [0f, 0.7f, 1f], Colors = [Steel, SteelDark, new Color(SteelDark, 0f)] }
        };
        _fx.AddChild(_bits);
        for (int i = 0; i < _clunks.Length; i++)
        {
            _clunks[i] = new ImpactFx(_fx, art);
        }

        for (int i = 0; i < _ticks.Length; i++)
        {
            // A part going on: a few sparks and no more.
            _ticks[i] = new CpuParticles2D
            {
                Emitting = false, OneShot = true, Explosiveness = 1f, Amount = 7, Lifetime = 0.22f, LocalCoords = true,
                Texture = art.Streak, ParticleFlagAlignY = true, Spread = 180f, Gravity = new Vector2(0f, 5000f),
                InitialVelocityMin = 1500f, InitialVelocityMax = 4500f, DampingMin = 6000f, DampingMax = 6000f,
                ScaleAmountMin = 1.6f, ScaleAmountMax = 3f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0f)), Material = add
            };
            _fx.AddChild(_ticks[i]);
        }

        _crash = new ImpactFx(_fx, art);
        SetColours(_palette);
    }

    public void SetColours(FurnacePalette palette)
    {
        _palette = palette;
        foreach (ImpactFx impact in _clunks.Append(_crash))
        {
            impact.SetColours(palette);
        }

        foreach (CpuParticles2D tick in _ticks)
        {
            tick.ColorRamp = new Gradient { Offsets = [0f, 0.5f, 1f], Colors = [palette.Hot, palette.Mid, new Color(palette.Deep, 0f)] };
        }
    }

    /// <summary>Starts the move from the top.</summary>
    /// <param name="target">The middle of the enemy, in screen (canvas) coordinates; null charges straight ahead.</param>
    /// <param name="victim">The enemy's body: knocked by the blow, then put back as it was.</param>
    public void Start(Vector2? target, Node2D? victim)
    {
        Stop();
        _random.Randomize();
        _homeGlobal = _sprite.GetGlobalTransform();
        Vector2 enemy = target == null ? Flip(DefaultEnemy) : _homeGlobal.AffineInverse() * target.Value;
        _enemy = Flip(enemy);
        _reach = Mathf.Min(_enemy.X + 650f - Face, -400f);
        _victim = target == null ? null : victim;
        if (_victim != null)
        {
            _victimHome = _victim.GlobalTransform;
        }

        if (!MakeParts())
        {
            return;
        }

        _clock = 0f;
        _time = 0f;
        _last = -1f;
        _apart = false;
        _wrecked = false;
        _headOff = false;
        _truck = 0f;
        _rolled = 0f;
        _pitch = 0f;
        _hop = 0f;
        _ball = Ball;
        _roll = 0f;
        _nod = 0f;
        _struck = -1f;
        _rear.Visible = true;
        _front.Visible = true;
        _fx.Visible = true;
        Beat?.Invoke("crouch");
    }

    public void Stop()
    {
        if (!Playing)
        {
            return;
        }

        _clock = -1f;
        _puppet.Clear();
        ShowOwn(true);
        _shadow?.Call(SetColor, Colors.White);
        foreach (Part part in _parts)
        {
            if (GodotObject.IsInstanceValid(part.Node))
            {
                part.Node.QueueFree();
            }
        }

        _parts.Clear();
        _named.Clear();
        if (_victim != null && GodotObject.IsInstanceValid(_victim))
        {
            _victim.GlobalTransform = _victimHome;
        }

        _victim = null;
        _rear.Visible = false;
        _front.Visible = false;
        _fx.Visible = false;
        _bolts.Visible = false;
        _truckShadow.Visible = false;
        _dust.Emitting = false;
        _smoke.Emitting = false;
        _bits.Emitting = false;
        foreach (CpuParticles2D tick in _ticks)
        {
            tick.Emitting = false;
        }

        foreach (ImpactFx impact in _clunks.Append(_crash))
        {
            impact.Hide();
        }
    }

    // ---- The parts ---------------------------------------------------------------------------------------

    /// <summary>A copy of the Axebot's sprite for every part, each showing only that part, all out of sight
    /// until it comes apart.</summary>
    private bool MakeParts()
    {
        if (!ClassDB.ClassExists("SpineSprite") || _sprite.Call("get_skeleton_data_res").AsGodotObject() is not { } data)
        {
            return false;
        }

        foreach (Spec spec in Specs)
        {
            if (ClassDB.Instantiate("SpineSprite").AsGodotObject() is not Node2D copy)
            {
                return false;
            }

            copy.Call("set_skeleton_data_res", data);
            CopyPaint(_sprite, copy);
            // Paint given picture by picture (the game's scenes and the workshop both do it with these helpers).
            foreach (Node child in _sprite.GetChildren())
            {
                if (child != _back && child.IsClass("SpineSlotNode") && ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is Node2D helper)
                {
                    helper.Set("slot_name", child.Get("slot_name"));
                    // The wheels reuse the belly grate. The suit hides it on the body only.
                    if (!spec.Name.StartsWith("wheel") ||
                        child.Get("normal_material").AsGodotObject() is not ShaderMaterial { ResourceName: "DollHidden" })
                        CopyPaint(child, helper);
                    if (spec.Slots.Contains(child.Get("slot_name").AsString())) DollMount.CopyPiece(child, helper);
                    copy.AddChild(helper);
                }
            }

            // Always the same pose, whatever the Axebot is doing: the one the places above were measured on.
            GodotObject? state = copy.Call("get_animation_state").AsGodotObject();
            state?.Call("set_animation", "idle_loop", true, 0).AsGodotObject()?.Call("set_track_time", 0f);
            state?.Call("set_time_scale", 0f);

            GodotObject[] slots = copy.Call("get_skeleton").AsGodotObject()?.Call("get_slots").AsGodotArray()
                .Select(slot => slot.AsGodotObject()).ToArray() ?? [];
            Part part = new()
            {
                Spec = spec, Node = copy, Slots = slots, Wheel = spec.Name.StartsWith("wheel"), Seed = _random.Randf() * 20f,
                Mine = slots.Select(slot => spec.Slots.Contains(slot.Call("get_data").AsGodotObject()?.Call("get_name").AsString() ?? "")).ToArray(),
                At = spec.Pivot
            };
            // A hand with another arm grafted in its place (ArmGraftMount): the copy wears that arm.
            if (spec.Name is "axe" or "hammer")
            {
                ArmGraftMount.CopyTo(_sprite, copy, spec.Name == "axe" ? AxebotRig.AxeArm : AxebotRig.HammerArm);
            }

            copy.Modulate = Unseen;
            copy.Connect(BeforePose, Callable.From((GodotObject _) => ShowOnlyMine(part)));
            (spec.Front ? _front : _rear).AddChild(copy);
            _parts.Add(part);
            _named[spec.Name] = part;
        }

        return true;
    }

    private static void CopyPaint(GodotObject from, GodotObject to)
    {
        foreach (StringName paint in PaintNames)
        {
            Variant material = from.Get(paint);
            if (material.VariantType == Variant.Type.Object && material.AsGodotObject() != null)
            {
                to.Set(paint, material);
            }
        }
    }

    private static void ShowOnlyMine(Part part)
    {
        for (int i = 0; i < part.Slots.Length; i++)
        {
            if (!part.Mine[i])
            {
                part.Slots[i].Call(SetColor, Unseen);
            }
        }
    }

    /// <summary>The Axebot's own pictures of its arms and legs: there, or see-through while the copies stand in.</summary>
    private void ShowOwn(bool shown)
    {
        foreach (GodotObject? slot in _hidden)
        {
            slot?.Call(SetColor, shown ? Colors.White : Unseen);
        }

        // Grafted arms are no pictures of the rig: they are put out of sight by themselves.
        if (ArmGraftMount.Of(_sprite) is { } grafts)
        {
            grafts.SetAway(AxebotRig.AxeArm, !shown);
            grafts.SetAway(AxebotRig.HammerArm, !shown);
        }
    }

    private static Vector2 Flip(Vector2 point) => new(point.X, -point.Y);

    private static Vector2 Turned(Vector2 point, float angle) => point.Rotated(angle);

    private bool Crossed(float moment) => _last < moment && _time >= moment;

    /// <summary>A place on the truck, as the truck stands now: driven, tipped about its rear wheel, hopping.</summary>
    private Vector2 OnTruck(Vector2 place)
    {
        Vector2 wheel = new(640f, 0f);
        return wheel + Turned(place - wheel, _pitch) + new Vector2(_truck, _hop);
    }

    private Vector2 RingPlace(float degrees, float t)
    {
        float turn = Mathf.DegToRad(degrees + 20f * (t - Split) + 70f * Mathf.Max(0f, t - Pull));
        float drawn = 1f - 0.3f * MoveCurve.Shape((t - Pull) / (Gather - Pull), Ease.In);
        return _ball + new Vector2(-RingAhead, 0f) + new Vector2(Mathf.Cos(turn) * RingWide, Mathf.Sin(turn) * RingHigh) * drawn;
    }

    // ---- The body ------------------------------------------------------------------------------------------

    public void Pose(float delta)
    {
        if (!Playing)
        {
            return;
        }

        _delta = delta;
        _clock += delta;
        _last = _time;
        _time = _clock;
        float t = _time;
        if (t >= End)
        {
            Beat?.Invoke("end");
            Stop();
            return;
        }

        if (Crossed(Split))
        {
            _apart = true;
            foreach (Part part in _parts)
            {
                part.Node.Modulate = new Color(part.Spec.Shade, part.Spec.Shade, part.Spec.Shade);
            }

            Beat?.Invoke("split");
        }

        // ---- The truck: where it is, how it is tipped ---------------------------------------------------
        if (t >= Go && t < Contact)
        {
            float gone = Mathf.Pow((t - Go) / (Contact - Go), 2.2f);
            float before = _truck;
            _truck = _reach * gone;
            _rolled += (before - _truck) / 280f;
            _pitch = Mathf.DegToRad(-7f) * (1f - gone) * Mathf.Clamp((t - Go) / 0.08f, 0f, 1f);
            _hop = 45f * Mathf.Abs(Mathf.Sin((t - Go) * 30f)) * Mathf.Clamp((t - Go) / 0.1f, 0f, 1f);
        }
        else if (t >= Built && t < Go)
        {
            // Sputtering: it sits back on its rear wheels and shakes.
            float rev = MoveKit.Window(t, Built + 0.08f, Go, 0.12f, 0.03f);
            _pitch = Mathf.DegToRad(-5f) * rev;
            _hop = 12f * rev * Mathf.Abs(Mathf.Sin(t * 70f));
            _rolled += rev * 30f * delta;
        }
        else if (t < Built)
        {
            // Sagging under each thing that lands on it.
            _hop = 0f;
            _pitch = 0f;
        }

        // ---- The body and the head ---------------------------------------------------------------------
        if (t < Split)
        {
            // Gathering itself: down, shaking.
            float crouch = MoveCurve.Shape(t / (Split - 0.08f), Ease.Out) * (1f - MoveCurve.Shape((t - Split + 0.08f) / 0.08f, Ease.In));
            _ball = Ball + new Vector2(Mathf.Sin(_clock * 110f) * 10f * crouch, -170f * crouch);
        }
        else if (t < Gather)
        {
            float up = MoveCurve.Shape((t - Split) / (Formed - Split), Ease.Out);
            _ball = Ball + new Vector2(0f, Leap * up + 30f * Mathf.Sin((t - Formed) * 5f) * Mathf.Clamp((t - Formed) / 0.2f, 0f, 1f));
            _ballFrom = _ball;
        }
        else if (t < Contact)
        {
            float down = MoveCurve.Shape((t - Gather) / (Thud - Gather), Ease.In);
            Vector2 seat = OnTruck(Ball + new Vector2(0f, Sit));
            // Squashed down a moment as it lands, and as each part lands on it.
            float squash = t < Thud ? 0f : 60f * Mathf.Exp(-(t - Thud) * 9f) * Mathf.Abs(Mathf.Cos((t - Thud) * 20f));
            _ball = _ballFrom.Lerp(seat, down) + new Vector2(0f, -squash) + Rattle(3.7f, t) * Shake(t);
            _roll = _pitch;
        }
        else if (t < Lying + BodyBack)
        {
            if (!_wrecked)
            {
                Wreck();
            }

            Fall(ref _ball, ref _ballSpeed, 640f, 0.42f, delta);
            _roll -= _ballSpeed.X * delta / 640f;
            _ballFrom = _ball;
            _rollFrom = _roll;
        }
        else
        {
            float back = Mathf.Clamp((t - Lying - BodyBack) / BodyFlight, 0f, 1f);
            _ball = _ballFrom.Lerp(Ball, back * back) + new Vector2(0f, 500f * Mathf.Sin(Mathf.Pi * back));
            _roll = Mathf.LerpAngle(_rollFrom, 0f, back);
            // Settling onto its legs.
            float since = t - Lying - BodyBack - BodyFlight;
            if (since > 0f)
            {
                _ball += new Vector2(0f, -70f * Mathf.Exp(-since * 14f) * Mathf.Cos(since * 26f));
            }
        }

        // The head: on the body; tossed up while the parts are about; down on it last; thrown off; home.
        Vector2 socket = _ball + Turned(Neck - Ball, _roll);
        if (t < Split)
        {
            _headOff = false;
        }
        else if (t < Built)
        {
            _headOff = true;
            // Tossed up as the rest bursts apart, and it comes down on top as the last thing: one throw, with
            // no hanging about.
            float thrown = (t - Split) / (Built - Split);
            _neck = socket + new Vector2(0f, HeadLift * 4f * thrown * (1f - thrown));
            _nod = 0f;
        }
        else if (t < Contact)
        {
            _headOff = false;
        }
        else if (t < Lying + HeadBack)
        {
            _headOff = true;
            Fall(ref _neck, ref _neckSpeed, 120f, 0.3f, delta);
            _nod += _nodSpin * delta;
            if (_neck.Y <= 121f)
            {
                _nodSpin *= Mathf.Exp(-delta * 9f);
            }

            _neckFrom = _neck;
            _nodFrom = _nod;
        }
        else
        {
            float back = Mathf.Clamp((t - Lying - HeadBack) / HeadFlight, 0f, 1f);
            _headOff = back < 1f;
            _neck = _neckFrom.Lerp(socket, back * back) + new Vector2(0f, 300f * Mathf.Sin(Mathf.Pi * back));
            _nod = Mathf.LerpAngle(_nodFrom, 0f, back);
        }

        // Into the bones. The body's bone is carried so that the ball's middle is where it should be.
        Vector2 cog = _ball + Turned(Cog - Ball, _roll);
        _puppet.Carry(_cog, Flip(cog - Cog));
        _puppet.Set(_cog, BonePuppet.Channel.Rotation, Mathf.RadToDeg(_roll));
        if (_headOff)
        {
            _puppet.Carry(_head, Flip(_neck - socket));
            _puppet.Set(_head, BonePuppet.Channel.Rotation, Mathf.RadToDeg(_nod - _roll));
        }
        else
        {
            _puppet.Carry(_head, null);
            _puppet.Set(_head, BonePuppet.Channel.Rotation, 0f);
        }

        if (_apart)
        {
            ShowOwn(false);
        }

        // Its shadow stays on its spot: gone while the body is away from it.
        bool away = t >= Go && t < Lying + BodyBack + BodyFlight;
        _shadow?.Call(SetColor, away ? Unseen : Colors.White);
    }

    /// <summary>How hard everything rattles.</summary>
    private float Shake(float t) =>
        t < Thud ? 0f : t < Built ? 3f : t < Go ? 16f * MoveKit.Window(t, Built + 0.08f, Go, 0.1f, 0.02f) + 3f : 22f;

    private Vector2 Rattle(float seed, float t) => new(Mathf.Sin(t * 83f + seed * 5f), Mathf.Sin(t * 67f + seed * 9f));

    /// <summary>The blow: the truck is no more. Everything is thrown, mostly back the way it came.</summary>
    private void Wreck()
    {
        _wrecked = true;
        _ballSpeed = new Vector2(1900f, 3600f);
        _neck = _ball + Turned(Neck - Ball, _roll);
        _neckSpeed = new Vector2(900f, 6200f);
        _nodSpin = 5f;
        foreach (Part part in _parts)
        {
            bool past = _random.Randf() < 0.25f;
            part.Speed = new Vector2(past ? _random.RandfRange(-1500f, -300f) : _random.RandfRange(500f, 3600f), _random.RandfRange(2400f, 6400f));
            part.Spin = (_random.Randf() < 0.5f ? -1f : 1f) * _random.RandfRange(2f, 6f);
        }
    }

    /// <summary>One thing thrown: it falls, hits the floor, bounces lower each time and lies still.</summary>
    private bool Fall(ref Vector2 at, ref Vector2 speed, float floor, float bounce, float delta)
    {
        speed.Y -= Gravity * delta;
        at += speed * delta;
        // Not through the enemy and off the far side.
        if (at.X < _enemy.X - 500f && speed.X < 0f)
        {
            speed.X = -speed.X * 0.5f;
        }

        if (at.Y > floor || speed.Y >= 0f)
        {
            return false;
        }

        at.Y = floor;
        bool hard = speed.Y < -1400f;
        speed = hard ? new Vector2(speed.X * 0.6f, -speed.Y * bounce) : new Vector2(speed.X * Mathf.Exp(-delta * 7f), 0f);
        return hard;
    }

    // ---- Everything else -----------------------------------------------------------------------------------

    public void Draw()
    {
        if (!Playing)
        {
            return;
        }

        float t = _time;
        float delta = _delta;
        if (_back != null)
        {
            _rear.Transform = _back.Transform.AffineInverse();
        }

        // ---- The parts ---------------------------------------------------------------------------------
        float shake = Shake(t);
        for (int i = 0; i < _parts.Count; i++)
        {
            Part part = _parts[i];
            Spec spec = part.Spec;
            Vector2 slot = OnTruck(spec.TruckAt);
            float slotAngle = Mathf.DegToRad(spec.TruckAngle) + _pitch + (part.Wheel ? _rolled : 0f);
            float joins = Thud + spec.Join * Hurry;
            if (t < Split)
            {
                part.At = spec.Pivot;
                part.Angle = 0f;
                part.Size = 1f;
            }
            else if (t < Gather)
            {
                // Out to the ring and round with it, each turning slowly on itself.
                float gone = MoveCurve.Shape((t - Split) / (Formed - Split), Ease.Out);
                part.At = spec.Pivot.Lerp(RingPlace(spec.Ring, t), gone);
                part.Angle = Mathf.DegToRad(Mathf.Sin(part.Seed) * 40f) * gone + 0.5f * Mathf.Max(0f, t - Formed) * Mathf.Sign(Mathf.Cos(part.Seed));
                part.Size = Mathf.Lerp(1f, spec.Size, gone);
                part.From = part.At;
                part.FromAngle = part.Angle;
            }
            else if (t < joins)
            {
                // Down they come, each in its turn, never hanging still on the way.
                float down = Mathf.Pow(Mathf.Clamp((t - Gather) / (joins - Gather), 0f, 1f), 1.7f);
                part.At = part.From.Lerp(slot, down);
                part.Angle = Mathf.LerpAngle(part.FromAngle, slotAngle, MoveCurve.Shape(down, Ease.Out));
            }
            else if (t < Contact)
            {
                if (!part.Joined)
                {
                    part.Joined = true;
                    Tick(slot);
                    Beat?.Invoke("clunk");
                }

                // On the truck: a hop as it lands, and rattling with the rest from then on.
                float since = t - joins;
                float hop = 80f * Mathf.Exp(-since * 11f) * Mathf.Abs(Mathf.Sin(since * 24f));
                part.At = slot + new Vector2(0f, hop) + Rattle(part.Seed, t) * shake;
                part.Angle = slotAngle + Mathf.DegToRad(Mathf.Sin(t * 59f + part.Seed) * shake * 0.12f);
                part.Size = spec.Size;
            }
            else if (t < Lying + spec.Back * Quick)
            {
                // Thrown.
                bool wheel = part.Wheel;
                if (Fall(ref part.At, ref part.Speed, spec.Floor, wheel ? 0.5f : 0.36f, delta))
                {
                    part.Spin = Mathf.Clamp(-part.Speed.X / 700f, -6f, 6f) * (wheel ? 1f : 0.5f);
                    if (Mathf.Abs(part.Speed.Y) > 1500f)
                    {
                        Beat?.Invoke("bounce");
                    }
                }

                if (part.Speed.Y == 0f && part.At.Y <= spec.Floor + 1f)
                {
                    part.Spin = wheel ? -part.Speed.X / spec.Floor : part.Spin * Mathf.Exp(-delta * 10f);
                }

                part.Angle += part.Spin * delta;
                part.From = part.At;
                part.FromAngle = part.Angle;
                part.FromSize = part.Size;
            }
            else
            {
                // Home, in one straight dash, and on with a snap. (A wheel goes back into the belly.)
                float back = Mathf.Clamp((t - Lying - spec.Back * Quick) / spec.Flight, 0f, 1f);
                part.At = part.From.Lerp(spec.Pivot, back * back);
                part.Angle = Mathf.LerpAngle(part.FromAngle, 0f, back);
                part.Size = Mathf.Lerp(part.FromSize, 1f, back);
                if (back >= 1f && !part.Home)
                {
                    part.Home = true;
                    Tick(spec.Pivot);
                    Beat?.Invoke("snap");
                    if (part.Wheel)
                    {
                        part.Node.Modulate = Unseen;
                    }
                    else
                    {
                        part.Node.Modulate = Colors.White;
                    }
                }
            }

            part.Node.Transform = new Transform2D(-part.Angle, new Vector2(part.Size, part.Size), 0f, Flip(part.At))
                * new Transform2D(0f, -Flip(spec.Pivot));
        }

        // ---- The crackle it changes in -----------------------------------------------------------------
        // Lightning at every joint that has come apart, from the moment it does until both sides of the joint
        // sit on the truck.
        _charge = MoveKit.Window(t, Split + 0.03f, Built, 0.06f, 0.05f) * 1.25f;
        _seatedBody = t >= Thud;
        _seatedHead = t >= Built - 0.06f;
        _bolts.Visible = _charge > 0f;
        if (_charge > 0f)
        {
            _bolts.QueueRedraw();
        }

        _truckShadow.Visible = t >= Thud && t < Contact;
        _truckShadow.Position = Flip(new Vector2(_truck - 250f, -20f));

        // ---- Beats and effects -------------------------------------------------------------------------
        if (Crossed(Pull))
        {
            Beat?.Invoke("pull");
        }

        if (Crossed(Gather))
        {
            Beat?.Invoke("drop");
        }

        if (Crossed(Thud))
        {
            Kick(new Vector2(0f, 0f), 18);
            Beat?.Invoke("thud");
        }

        if (Crossed(Built))
        {
            Clunk(_ball + new Vector2(0f, 600f), 0.3f);
            Beat?.Invoke("built");
        }

        if (Crossed(Built + 0.08f))
        {
            Beat?.Invoke("rev");
        }

        if (Crossed(Go))
        {
            Kick(new Vector2(700f, 0f), 14);
            Beat?.Invoke("go");
        }

        // Smoke out of the pipes while it runs.
        _smoke.Emitting = t >= Built + 0.08f && t < Contact;
        _smoke.Position = Flip(OnTruck(new Vector2(960f, 1560f)));

        if (Crossed(Contact))
        {
            Vector2 blow = new(_truck + Face, 1160f);
            _crash.Fire(Flip(blow), Vector2.Right.Rotated(-1.1f), 1.5f, 85f);
            _bits.Position = Flip(blow);
            _bits.Restart();
            _bits.Emitting = true;
            _struck = t;
            Beat?.Invoke("crash");
        }

        if (Crossed(Lying + BodyBack + BodyFlight))
        {
            Kick(Vector2.Zero, 10);
            Beat?.Invoke("snap");
        }

        if (Crossed(Lying + HeadBack + HeadFlight))
        {
            Clunk(Neck, 0.35f);
            Beat?.Invoke("snap");
        }

        if (Crossed(Whole))
        {
            // The copies go and its own arms and legs are there again.
            _apart = false;
            ShowOwn(true);
            foreach (Part part in _parts)
            {
                part.Node.Modulate = Unseen;
            }

            Beat?.Invoke("whole");
        }

        foreach (ImpactFx impact in _clunks.Append(_crash))
        {
            impact.Update(delta);
        }

        // The enemy, knocked.
        if (_victim != null)
        {
            if (!GodotObject.IsInstanceValid(_victim))
            {
                _victim = null;
            }
            else if (_struck >= 0f)
            {
                float since = t - _struck;
                Vector2 forward = _homeGlobal.BasisXform(Vector2.Left);
                Vector2 shift = forward * (260f * Mathf.Exp(-since * 5f) * Mathf.Clamp(since / 0.04f, 0f, 1f))
                    + _homeGlobal.BasisXform(Vector2.Up) * (22f * Mathf.Exp(-since * 9f) * Mathf.Sin(since * 60f));
                _victim.GlobalTransform = new Transform2D(0f, shift) * _victimHome;
            }
        }
    }

    /// <summary>The joints that come apart: the two things that were joined ("body" and "head" are the
    /// Axebot's own; the rest are parts by name) and where the joint is on the idle loop's first frame. The
    /// wheels come out of the belly, so that is where theirs is.</summary>
    private static readonly (string One, string Other, Vector2 At)[] Joints =
    [
        ("body", "head", Neck),
        ("body", "hammer upper arm", new(33f, 1803f)), ("hammer upper arm", "hammer forearm", new(-297f, 1388f)),
        ("hammer forearm", "hammer", new(-770f, 1505f)),
        ("body", "axe upper arm", new(545f, 1724f)), ("axe upper arm", "axe forearm", new(117f, 1228f)),
        ("axe forearm", "axe", new(-281f, 1274f)),
        ("body", "far thigh", new(-141f, 1084f)), ("far thigh", "far leg", new(-508f, 790f)),
        ("body", "near thigh", new(602f, 1154f)), ("near thigh", "near leg", new(363f, 738f)),
        ("body", "wheel far front", new(-234f, 1268f)), ("body", "wheel far rear", new(-234f, 1268f)),
        ("body", "wheel near front", new(-234f, 1268f)), ("body", "wheel near rear", new(-234f, 1268f))
    ];

    /// <summary>Where a spot of the standing Axebot is now, on whichever thing carries it.</summary>
    private Vector2 Carried(string name, Vector2 spot)
    {
        if (name == "body")
        {
            return _ball + Turned(spot - Ball, _roll);
        }

        if (name == "head")
        {
            return _neck + Turned(spot - Neck, _nod);
        }

        return _named.TryGetValue(name, out Part? part)
            ? part.At + Turned(spot - part.Spec.Pivot, part.Angle) * part.Size
            : spot;
    }

    /// <summary>Lightning at every joint that has come apart. Each end of a joint spits short forks of its
    /// own, and every so often an arc jumps the gap from where the joint is on one part to where it is on the
    /// other, so the parts are seen to belong together still. Every joint keeps its own beat: nothing
    /// flickers together.</summary>
    private void DrawBolts()
    {
        if (_charge <= 0f)
        {
            return;
        }

        float strength = Mathf.Min(_charge, 1f);
        for (int joint = 0; joint < Joints.Length; joint++)
        {
            (string one, string other, Vector2 at) = Joints[joint];
            Vector2 from = Flip(Carried(one, at));
            Vector2 to = Flip(Carried(other, at));
            float length = from.DistanceTo(to);
            if (length < 60f || (Seated(one) && Seated(other)))
            {
                continue;
            }

            // The same seed for a few frames, so a bolt holds still for a moment instead of boiling; how
            // many frames differs from joint to joint.
            float beat = 14f + joint * 37 % 11;
            int step = Mathf.FloorToInt(_clock * beat + joint * 0.37f);
            _boltDice.Seed = (ulong)(step * 7919 + joint * 131 + 1);
            bool wheel = other.StartsWith("wheel");
            float thick = wheel ? 0.7f : 1f;
            float heat = strength * _boltDice.RandfRange(0.6f, 1f);

            // The wheels have no joint to jump back to: they only spit.
            bool arc = !wheel && _boltDice.Randf() < 0.6f * Mathf.Min(_charge, 1.3f);
            if (arc)
            {
                Vector2[] points = Jagged(from, to, Mathf.Clamp(length * 0.13f, 45f, 230f));
                Stroke(points, heat, 1f);
                if (points.Length > 3 && _boltDice.Randf() < 0.5f)
                {
                    // A fork off the side of it that goes nowhere.
                    Vector2 root = points[_boltDice.RandiRange(1, points.Length - 2)];
                    float turn = _boltDice.RandfRange(0.5f, 1.1f) * (_boltDice.Randf() < 0.5f ? -1f : 1f);
                    Vector2 tip = root + (to - from).Normalized().Rotated(turn) * length * _boltDice.RandfRange(0.15f, 0.3f);
                    Stroke(Jagged(root, tip, 35f), heat * 0.8f, 0.5f);
                }
            }

            if (!wheel)
            {
                Spit(from, heat, thick, arc);
            }

            Spit(to, heat, thick, arc);
        }
    }

    private bool Seated(string name) => name switch
    {
        "body" => _seatedBody,
        "head" => _seatedHead,
        _ => !_named.TryGetValue(name, out Part? part) || part.Joined
    };

    /// <summary>One end of a joint: a little light, and most of the time a short fork or two.</summary>
    private void Spit(Vector2 at, float heat, float thick, bool lit)
    {
        float glow = (lit ? 190f : 130f) * thick;
        _bolts.DrawTextureRect(_soft, new Rect2(at - new Vector2(glow, glow), new Vector2(glow, glow) * 2f), false,
            new Color(BoltMid, (lit ? 0.55f : 0.3f) * heat));
        int forks = _boltDice.Randf() < 0.75f ? _boltDice.RandiRange(1, 2) : 0;
        for (int fork = 0; fork < forks; fork++)
        {
            Vector2 tip = at + Vector2.Right.Rotated(_boltDice.RandfRange(0f, Mathf.Tau)) * _boltDice.RandfRange(120f, 270f) * thick;
            Stroke(Jagged(at, tip, 45f * thick), heat * 0.9f, 0.55f * thick);
        }
    }

    /// <summary>A crooked line between two places: a bend every hundred or so, thrown to one side or the
    /// other, most in the middle.</summary>
    private Vector2[] Jagged(Vector2 from, Vector2 to, float wobble)
    {
        float length = from.DistanceTo(to);
        int segments = Mathf.Clamp((int)(length / 95f), 2, 14);
        Vector2 along = (to - from) / segments;
        Vector2 side = (to - from).Orthogonal().Normalized();
        Vector2[] points = new Vector2[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float middle = Mathf.Sin(i / (float)segments * Mathf.Pi);
            points[i] = from + along * i
                + side * (_boltDice.RandfRange(-1f, 1f) * wobble * middle)
                + along * (_boltDice.RandfRange(-0.3f, 0.3f) * middle);
        }


        return points;
    }

    private void Stroke(Vector2[] points, float heat, float thick)
    {
        _bolts.DrawPolyline(points, new Color(BoltOuter, 0.28f * heat), 120f * thick, true);
        _bolts.DrawPolyline(points, new Color(BoltMid, 0.62f * heat), 56f * thick, true);
        _bolts.DrawPolyline(points, new Color(1f, 1f, 1f, 0.9f * heat), 24f * thick, true);
    }

    private void Clunk(Vector2 at, float size)
    {
        _clunks[_nextClunk++ % _clunks.Length].Fire(Flip(at), Vector2.Up, size, 70f);
    }

    private void Tick(Vector2 at)
    {
        CpuParticles2D tick = _ticks[_nextTick++ % _ticks.Length];
        tick.Position = Flip(at);
        tick.Restart();
        tick.Emitting = true;
    }

    private void Kick(Vector2 at, int amount)
    {
        _dust.Position = Flip(at + new Vector2(_truck, 40f));
        _dust.Amount = amount;
        _dust.Restart();
        _dust.Emitting = true;
    }
}
