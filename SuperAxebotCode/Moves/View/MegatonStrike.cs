using Godot;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 메가톤 타격: the Axebot heaves its hammer up over its head and the hammer grows: three jolts, each one
/// driving the Axebot further into its knees and tipping it further back, until it is staggering under a
/// hammer several times its own size. Then the thing goes over. It is still growing as it comes down, the
/// Axebot is levered off its feet by its own handle, and it lands on the enemy on its end: the enemy is
/// flat, the floor cracks, slabs of it stand up, everybody else on the floor hops. The hammer goes back to
/// its size, the Axebot drops back onto its feet, and the enemy springs back up.
///
/// The hammer shown while it is big is drawn here, flat (the rig's own, 155 pixels across, cannot be shown
/// at six times its size); the rig's is hidden for that long. It is held at the rig's own hand and turned
/// and stretched from there, so that its head lands where the enemy is, however far off that is. Everything
/// is flat shapes on the fight's effect layer, in screen coordinates (<see cref="ShapeBatch"/>).
/// </summary>
public sealed class MegatonStrike : IAxebotMove
{
    /// <summary>Seconds from the start until the hammer lands: when the damage is due.</summary>
    public const float HitTime = Impact;

    /// <summary>Seconds until the Axebot is back in its idle stance (the standstill at the blow counted in).</summary>
    public const float Length = End + Halt;

    // The beats, in seconds.
    private const float Raise = 0.16f; // the hammer is up
    private const float Swell1 = 0.18f; // it grows...
    private const float Swell2 = 0.34f;
    private const float Swell3 = 0.5f;
    private const float Teeter = 0.61f; // as far back as it tips
    private const float Fall = 0.68f; // it starts to come over
    private const float Impact = 0.84f;
    private const float Lift = Impact + 0.4f; // it starts back to its own size
    private const float Small = Lift + 0.16f; // ...and is
    private const float End = Small + 0.3f;

    private const float Halt = 0.1f; // everything stands still as it lands
    private const float FlipFor = 0.07f; // the colours round the blow are turned inside out this long
    private const float RubbleFor = 1.25f; // from the blow to the last of what it threw up

    // The rig's hammer, in its own units: how thick the head is along the handle, half its length across it,
    // and how far from the forearm's bone to the hammer's the hand is.
    private const float HeadThick = 345f;
    private const float HeadHalf = 400f;
    private const float GripAt = 0.6f;
    private const float Reach = 2600f; // how far off it lands with nothing to hit (units)

    private static readonly StringName SetColor = "set_color";
    private static readonly Color Unseen = new(1f, 1f, 1f, 0f);
    private static readonly Color Edge = new(0.09f, 0.08f, 0.09f);
    private static readonly Color Stone = new(0.345f, 0.33f, 0.33f);
    private static readonly Color StoneLight = new(0.45f, 0.43f, 0.42f);
    private static readonly Color StoneDark = new(0.26f, 0.245f, 0.25f);
    private static readonly Color Worn = new(0.55f, 0.53f, 0.5f);
    private static readonly Color Shaft = new(0.3f, 0.28f, 0.28f);
    private static readonly Color Dusty = new(0.84f, 0.78f, 0.7f);
    private static readonly Color Soot = new(0.13f, 0.11f, 0.11f);
    private static readonly Color Ash = new(0.4f, 0.36f, 0.34f);
    private static readonly Color Rock = new(0.23f, 0.2f, 0.19f);
    private static readonly Color RockLight = new(0.44f, 0.39f, 0.36f);

    // ---- The Axebot ------------------------------------------------------------------------------------
    // Offsets from the idle loop. The hammer arm (the far one) goes up; each swelling drives the body down
    // and back; it staggers; it heaves; it is dragged forward after the thing.

    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Body =
    [
        ("arm_upper_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.05f, 16f, Ease.Out), new Key(Raise, -132f, Ease.Out),
            new Key(Swell1 + 0.05f, -122f, Ease.Out), new Key(Swell2, -130f), new Key(Swell2 + 0.05f, -120f, Ease.Out),
            new Key(Swell3, -128f), new Key(Swell3 + 0.05f, -118f, Ease.Out), new Key(Teeter, -150f, Ease.Out),
            new Key(Fall, -140f), new Key(Impact, -64f, Ease.In), new Key(Lift, -60f), new Key(Small + 0.06f, -20f),
            new Key(End, 0f))),
        ("arm_lower_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.05f, -14f, Ease.Out), new Key(Raise, 36f, Ease.Out), new Key(Teeter, 30f),
            new Key(Impact, 22f, Ease.In), new Key(Lift, 22f), new Key(End, 0f))),
        ("body", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.05f, 7f, Ease.Out), new Key(Raise, -5f, Ease.Out),
            new Key(Swell1 + 0.06f, -9f, Ease.Out), new Key(Swell2, -8f), new Key(Swell2 + 0.06f, -14f, Ease.Out),
            new Key(Swell3, -13f), new Key(Swell3 + 0.06f, -19f, Ease.Out), new Key(Teeter, -27f, Ease.Out),
            new Key(Fall, -20f), new Key(Impact, 28f, Ease.In), new Key(Impact + 0.14f, 20f, Ease.Out), new Key(Lift, 18f),
            new Key(Small + 0.05f, -6f), new Key(End, 0f))),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(Raise, -14f, Ease.Out), new Key(Teeter, -24f), new Key(Fall, -18f),
            new Key(Impact, 20f, Ease.In), new Key(Impact + 0.16f, 6f, Ease.Out), new Key(Lift, 4f),
            new Key(Small + 0.08f, -9f), new Key(End, 0f))),
        ("cog", BonePuppet.Channel.Y, new MoveCurve(
            new Key(0f, 0f), new Key(0.05f, -60f, Ease.Out), new Key(Raise, 40f, Ease.Out),
            new Key(Swell1 + 0.05f, -60f, Ease.Out), new Key(Swell2, -40f), new Key(Swell2 + 0.05f, -115f, Ease.Out),
            new Key(Swell3, -95f), new Key(Swell3 + 0.05f, -170f, Ease.Out), new Key(Teeter, -140f), new Key(Fall, -185f),
            new Key(Impact, -30f, Ease.In), new Key(Lift, -30f), new Key(Small, -110f, Ease.In), new Key(End, 0f, Ease.Out))),
        ("cog", BonePuppet.Channel.X, new MoveCurve(
            new Key(0f, 0f), new Key(Raise, 20f), new Key(Swell3, 60f), new Key(Teeter, 170f, Ease.Out),
            new Key(Fall, 120f), new Key(Impact, -280f, Ease.In), new Key(Lift, -260f), new Key(Small, -90f),
            new Key(End, 0f))),
        // The axe arm, thrown out for balance and then flung back behind as the hammer goes over.
        ("arm_upper_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(Raise, -24f, Ease.Out), new Key(Swell3, -30f), new Key(Teeter, -70f, Ease.Out),
            new Key(Fall, -50f), new Key(Impact, 96f, Ease.In), new Key(Lift, 80f), new Key(Small + 0.08f, 0f, Ease.Back),
            new Key(End, 0f))),
        ("arm_lower_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(Raise, -20f, Ease.Out), new Key(Teeter, -44f), new Key(Impact, 40f, Ease.In),
            new Key(Lift, 30f), new Key(Small + 0.08f, 0f), new Key(End, 0f)))
    ];

    /// <summary>How far the hammer has grown: 0 its own size, 1 all the way.</summary>
    private static readonly MoveCurve Grow = new(
        new Key(Swell1, 0f), new Key(Swell1 + 0.09f, 0.2f, Ease.Back), new Key(Swell2, 0.2f),
        new Key(Swell2 + 0.09f, 0.4f, Ease.Back), new Key(Swell3, 0.4f), new Key(Swell3 + 0.09f, 0.62f, Ease.Back),
        new Key(Fall, 0.62f), new Key(Impact - 0.02f, 1f), new Key(Lift, 1f), new Key(Small, 0f, Ease.Out));

    /// <summary>Which way the hammer stands, in degrees from straight up toward the enemy, until it starts
    /// to come over: tipped further back by each swelling.</summary>
    private static readonly MoveCurve Sway = new(
        new Key(Swell1, -6f), new Key(Swell1 + 0.08f, -13f, Ease.Back), new Key(Swell2, -12f),
        new Key(Swell2 + 0.08f, -21f, Ease.Back), new Key(Swell3, -20f), new Key(Swell3 + 0.08f, -30f, Ease.Back),
        new Key(Teeter, -36f, Ease.Out), new Key(Fall, -31f));

    private static readonly float[] Swells = [Swell1, Swell2, Swell3];

    private sealed class Hopper
    {
        public required Node2D Node;
        public Vector2 Home;
        public float After; // seconds after the blow
    }

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly GodotObject? _hammerSlot;
    private readonly (int Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] _body;
    private readonly int _cog;
    private readonly int _torso;
    private readonly int _headBone;
    private readonly int _armL;
    private readonly int _armR;
    private readonly int _footNear;
    private readonly int _footFar;
    private readonly int _forearm;
    private readonly int _hammerBone;

    private readonly Node2D _on = new() { Visible = false };
    private readonly Node2D _backOn = new(); // dust, cracks, the smear behind the hammer
    private readonly Node2D _hammerOn = new();
    private readonly BackBufferCopy _flipCopy = new() { CopyMode = BackBufferCopy.CopyModeEnum.Viewport, Visible = false };
    private readonly Node2D _flipOn = new() { Visible = false };
    private readonly Node2D _frontOn = new(); // sparks, rubble
    private readonly ShapeBatch _back = new();
    private readonly ShapeBatch _hammer = new();
    private readonly ShapeBatch _flip = new();
    private readonly ShapeBatch _front = new();
    private readonly List<Hopper> _hoppers = [];
    private readonly Vector2[] _gon = new Vector2[40];

    private FurnacePalette _palette = FurnacePalette.From(FurnacePalette.FactoryGlow);

    private float _time = -1f;
    private float _last;
    private float _halt; // seconds left of standing dead still
    private float _flash = 9f; // real seconds since the colours were last turned
    private float _unit = 0.15f; // one rig unit of the Axebot, in screen pixels
    private float _floor;
    private float _fwd = 1f; // which way the enemy is, on screen
    private float _landX; // where the middle of the head comes down
    private float _flat; // how much of the enemy is left under it, in pixels
    private float _half; // half the head's length when grown, in pixels
    private float _grown = 4f; // how many times its own size that is
    private float _lift; // how far the Axebot is off the floor (units)
    private bool _hid;
    private bool _struck;

    private Node2D? _victim;
    private Vector2 _victimScale;

    /// <summary>"raise", "swell" (three times), "teeter", "fall", "impact", "lift" (the hammer starts back to
    /// its size), "small" (the Axebot is back on its feet), "end".</summary>
    public event Action<string>? Beat;

    public bool Playing => _time >= 0f;

    public float Clock => _time;

    public MegatonStrike(Node2D sprite, GodotObject skeleton, BonePuppet puppet)
    {
        _sprite = sprite;
        _puppet = puppet;
        _hammerSlot = skeleton.Call("find_slot", "hammer").AsGodotObject();
        _body = Body.Select(row => (puppet.Bone(row.Bone), row.Channel, row.Curve)).ToArray();
        _cog = puppet.Bone("cog");
        _torso = puppet.Bone("body");
        _headBone = puppet.Bone("head");
        _armL = puppet.Bone("arm_upper_l");
        _armR = puppet.Bone("arm_upper_r");
        _footNear = puppet.Bone("leg_ik_r");
        _footFar = puppet.Bone("leg_l_ik");
        _forearm = puppet.Bone("arm_lower_graphic_l");
        _hammerBone = puppet.Bone("hammer_extension");

        _flipOn.Material = new ShaderMaterial { Shader = new Shader { Code = BlackHoleLook.FlipShader } };
        foreach ((Node2D node, ShapeBatch shapes) in new[] { (_backOn, _back), (_hammerOn, _hammer), (_flipOn, _flip), (_frontOn, _front) })
        {
            node.Connect(CanvasItem.SignalName.Draw, Callable.From(() => shapes.Flush(node)));
        }

        _on.AddChild(_backOn);
        _on.AddChild(_hammerOn);
        // What reads the screen needs a copy of it made just before.
        _on.AddChild(_flipCopy);
        _on.AddChild(_flipOn);
        _on.AddChild(_frontOn);
    }

    public void SetColours(FurnacePalette palette) => _palette = palette;

    /// <summary>Starts the move from the top.</summary>
    /// <param name="target">The middle of the enemy, on the screen. None brings it down on the floor ahead.</param>
    /// <param name="victim">The enemy's picture: flattened under the hammer, and let spring back.</param>
    /// <param name="others">Everybody else standing on that floor: they hop as it lands.</param>
    /// <param name="layer">What to draw on: something in front of everybody. The sprite's own parent if none.</param>
    public void Start(Vector2? target, Node2D? victim = null, IReadOnlyList<Node2D?>? others = null, Node? layer = null)
    {
        Stop();
        if (!GodotObject.IsInstanceValid(_on) || (layer ?? _sprite.GetParent()) is not { } parent)
        {
            return;
        }

        if (_on.GetParent() != parent)
        {
            _on.GetParent()?.RemoveChild(_on);
            parent.AddChild(_on);
        }

        // Drawn in screen coordinates as they stand now; after that it rides whatever its layer does.
        parent.MoveChild(_on, -1);
        _on.GlobalTransform = Transform2D.Identity;
        _on.Visible = true;

        Transform2D home = _sprite.GetGlobalTransform();
        _unit = home.Y.Length();
        _floor = home.Origin.Y;
        _fwd = home.X.X < 0f ? 1f : -1f; // the rig faces left
        if (target is { } aim)
        {
            _fwd = aim.X >= home.Origin.X ? 1f : -1f;
            _landX = aim.X;
            // The enemy's middle is about half its height off the floor; a quarter of it is left.
            _flat = 0.26f * Mathf.Clamp(2f * (_floor - aim.Y), 300f * _unit, 2600f * _unit);
        }
        else
        {
            _landX = home.Origin.X + _fwd * Reach * _unit;
            _flat = 0f;
        }

        // As big as the gap it has to cross is wide: the head is most of the way as long as the enemy is far.
        _half = Mathf.Clamp(0.42f * Mathf.Abs(_landX - home.Origin.X), 800f * _unit, 1700f * _unit);
        _grown = _half / (HeadHalf * _unit);

        _victim = victim != null && GodotObject.IsInstanceValid(victim) ? victim : null;
        _victimScale = _victim?.Scale ?? Vector2.One;
        _hoppers.Clear();
        foreach (Node2D? other in others ?? [])
        {
            if (other != null && GodotObject.IsInstanceValid(other) && other != _victim)
            {
                float far = Mathf.Abs(other.GlobalPosition.X - _landX);
                _hoppers.Add(new Hopper { Node = other, Home = other.Position, After = 0.02f + far / (26000f * _unit) });
            }
        }

        _lift = 0f;
        _struck = false;
        _halt = 0f;
        _flash = 9f;
        _time = 0f;
        _last = -0.001f;
    }

    public void Stop()
    {
        if (!Playing)
        {
            return;
        }

        _time = -1f;
        _puppet.Clear();
        if (_hid)
        {
            _hammerSlot?.Call(SetColor, Colors.White);
            ArmGraftMount.Of(_sprite)?.SetAway(AxebotRig.HammerArm, false);
            _hid = false;
        }

        if (_victim != null && GodotObject.IsInstanceValid(_victim))
        {
            _victim.Scale = _victimScale;
        }

        _victim = null;
        foreach (Hopper hopper in _hoppers)
        {
            if (GodotObject.IsInstanceValid(hopper.Node))
            {
                hopper.Node.Position = hopper.Home;
            }
        }

        _hoppers.Clear();
        if (!GodotObject.IsInstanceValid(_on))
        {
            return; // the layer it was drawn on went, and took it along
        }

        _on.Visible = false;
        _flipCopy.Visible = false;
        _flipOn.Visible = false;
    }

    private bool Crossed(float moment) => _last < moment && _time >= moment;

    private static float Hash(int i, int salt)
    {
        unchecked
        {
            uint h = (uint)(i * 374761393 + salt * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
        }
    }

    // ---- The Axebot's body ------------------------------------------------------------------------------

    public void Pose(float delta)
    {
        if (!Playing)
        {
            return;
        }

        _flash += delta;
        _last = _time;
        if (_halt > 0f)
        {
            _halt -= delta;
        }
        else
        {
            _time += delta;
        }

        float t = _time;
        if (t >= End)
        {
            Beat?.Invoke("end");
            Stop();
            return;
        }

        foreach ((int bone, BonePuppet.Channel channel, MoveCurve curve) in _body)
        {
            _puppet.Set(bone, channel, curve.At(t));
        }

        // The weight of it: the more it has grown the more everything under it shakes.
        float heavy = Grow.At(t) * MoveKit.Window(t, Swell1, Fall + 0.04f, 0.05f, 0.06f);
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 91f) * 24f * heavy);
        _puppet.Add(_cog, BonePuppet.Channel.Y, Mathf.Sin(t * 73f + 1f) * 16f * heavy);
        _puppet.Add(_torso, BonePuppet.Channel.Rotation, Mathf.Sin(t * 67f) * 2.6f * heavy);
        _puppet.Add(_headBone, BonePuppet.Channel.Rotation, Mathf.Sin(t * 59f + 2f) * 4f * heavy);
        _puppet.Add(_armL, BonePuppet.Channel.Rotation, Mathf.Sin(t * 83f) * 5f * heavy);
        _puppet.Add(_armR, BonePuppet.Channel.Rotation, Mathf.Sin(t * 37f) * 16f * heavy);
        // Rung by the blow.
        float rung = t >= Impact ? Mathf.Exp(-(t - Impact) / 0.14f) : 0f;
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 127f) * 26f * rung);
        _puppet.Add(_torso, BonePuppet.Channel.Rotation, Mathf.Sin(t * 109f) * 3f * rung);
        _puppet.Add(_headBone, BonePuppet.Channel.Rotation, Mathf.Sin(t * 97f) * 7f * rung);

        // Off its feet: the body and both feet go up together.
        _puppet.Add(_cog, BonePuppet.Channel.Y, _lift);
        _puppet.Set(_footNear, BonePuppet.Channel.Y, _lift);
        _puppet.Set(_footFar, BonePuppet.Channel.Y, _lift);
        // ...and they dangle.
        float dangling = Mathf.Clamp(_lift / 200f, 0f, 1f);
        _puppet.Set(_footNear, BonePuppet.Channel.X, Mathf.Sin(t * 23f) * 70f * dangling);
        _puppet.Set(_footFar, BonePuppet.Channel.X, -Mathf.Sin(t * 23f + 1f) * 70f * dangling);

        // The rig's own hammer makes way for the big one.
        bool big = t >= Swell1 && t < Small;
        if (big)
        {
            // An arm grafted in the hammer's place makes way too.
            _hammerSlot?.Call(SetColor, Unseen);
            ArmGraftMount.Of(_sprite)?.SetAway(AxebotRig.HammerArm, true);
            _hid = true;
        }
        else if (_hid)
        {
            _hammerSlot?.Call(SetColor, Colors.White);
            ArmGraftMount.Of(_sprite)?.SetAway(AxebotRig.HammerArm, false);
            _hid = false;
        }

        foreach ((float at, string beat) in new[]
                 {
                     (0.02f, "raise"), (Swell1, "swell"), (Swell2, "swell"), (Swell3, "swell"), (Teeter, "teeter"), (Fall, "fall"),
                     (Lift, "lift"), (Small, "small")
                 })
        {
            if (Crossed(at))
            {
                Beat?.Invoke(beat);
            }
        }
    }

    // ---- Everything else --------------------------------------------------------------------------------

    public void Draw()
    {
        if (!Playing || !GodotObject.IsInstanceValid(_on))
        {
            return;
        }

        float t = _time;
        float u = _unit;
        Transform2D sprite = _sprite.GetGlobalTransform();
        Vector2 feet = new(sprite.Origin.X, _floor);

        // The hand, and where the rig's own hammer is from it.
        Vector2 own = sprite * _puppet.Where(_hammerBone);
        Vector2 grip = (sprite * _puppet.Where(_forearm)).Lerp(own, GripAt);
        Vector2 ownWay = own - grip;
        float ownLong = Mathf.Max(ownWay.Length(), 1f);
        float ownTurn = Mathf.Atan2(_fwd * ownWay.X, -ownWay.Y);

        // Where it lies when it is down: on its end on what is left of the enemy, its handle level.
        Vector2 land = new(_landX, _floor - _flat - _half);
        Vector2 toLand = land - grip;
        float landTurn = Mathf.Atan2(_fwd * toLand.X, -toLand.Y);

        // ---- Off its feet --------------------------------------------------------------------------------
        // The handle of a hammer lying on its end is higher than the Axebot can reach: it is taken up by it.
        float taken = MoveKit.Window(t, Fall + 0.07f, Small, Impact - Fall - 0.07f, Small - Lift);
        float needed = Mathf.Clamp((grip.Y + _lift * u - land.Y) / u, 0f, 1100f);
        _lift = taken * taken * (3f - 2f * taken) * needed;

        // ---- The hammer ----------------------------------------------------------------------------------
        float grow = Grow.At(t);
        float over = Mathf.Clamp((t - Fall) / (Impact - Fall), 0f, 1f);
        bool big = t >= Swell1 && t < Small;
        float turn = ownTurn;
        float size = 1f;
        Vector2 way = ownWay / ownLong;
        Vector2 across = way.Orthogonal();
        Vector2 middle = own;
        if (big)
        {
            float mine = Mathf.Lerp(Mathf.DegToRad(Sway.At(t)), landTurn, Mathf.Pow(over, 2.6f));
            if (t > Impact)
            {
                // It bounces a hair on what it hit.
                mine -= 0.05f * Mathf.Exp(-(t - Impact) / 0.06f) * Mathf.Abs(Mathf.Sin((t - Impact) * 44f));
            }

            turn = Mathf.LerpAngle(ownTurn, mine, MoveKit.Window(t, Swell1, Small + 0.001f, 0.05f, Small - Lift));
            size = 1f + (_grown - 1f) * grow;
            way = new Vector2(_fwd * Mathf.Sin(turn), -Mathf.Cos(turn));
            // Across the handle: the end of the head that leads as it comes over, and lands.
            across = new Vector2(_fwd * Mathf.Cos(turn), Mathf.Sin(turn));
            // Held up, the shaft is short (the head must stay in sight above the Axebot); it is drawn out to
            // the enemy as it comes over.
            float held = ownLong * (1f + 1.2f * grow) + 0.5f * HeadThick * size * u * grow;
            middle = grip + way * Mathf.Lerp(held, toLand.Length(), Mathf.Pow(over, 4f) * Mathf.Min(1f, grow / 0.6f));
            // Trembling with its own weight, and rung by the blow.
            float shake = 14f * u * grow * MoveKit.Window(t, Swell1, Fall, 0.05f, 0.05f) + (t >= Impact ? 40f * u * Mathf.Exp(-(t - Impact) / 0.1f) : 0f);
            middle += new Vector2(Mathf.Sin(t * 131f), Mathf.Sin(t * 113f + 1f)) * shake;
            Hammer(grip, middle, way, across, size, u, MoveKit.Window(t, Fall + 0.04f, Impact + 0.3f, 0.1f, 0.3f));
        }

        float thick = HeadThick * size * u;
        float half = HeadHalf * size * u;

        // ---- It grows ------------------------------------------------------------------------------------
        for (int i = 0; i < Swells.Length; i++)
        {
            float age = t - Swells[i];
            if (age is < 0f or >= 0.24f)
            {
                continue;
            }

            float out_ = MoveCurve.Shape(age / 0.2f, Ease.Out);
            float left = 1f - age / 0.24f;
            // A ring thrown off the head, and sparks.
            Ring(_back, middle, half * (0.9f + 1.1f * out_), 8, 0.4f + i, (100f + 40f * i) * u * left, new Color(_palette.Mid, 0.9f));
            for (int k = 0; k < 9; k++)
            {
                Vector2 dart = Vector2.FromAngle(Mathf.Tau * (k + Hash(k, 3 + i)) / 9f);
                float far = half * (1f + (0.7f + 0.9f * Hash(k, 5 + i)) * out_);
                float big_ = (70f + 60f * Hash(k, 7 + i) + 20f * i) * u * left;
                Diamond(_front, middle + dart * far, dart * big_ * 2.6f, dart.Orthogonal() * big_ * 0.6f, k % 3 == 0 ? _palette.Hot : _palette.Mid);
            }

            // The floor takes it: dust from under the feet, and whatever lay there hops.
            _back.Place(new Transform2D(0f, new Vector2(1f, 0.17f), 0f, feet));
            _back.Arc(Vector2.Zero, (360f + (700f + 250f * i) * out_) * u, 0f, Mathf.Tau, 24, new Color(Dusty, 0.7f), (120f + 30f * i) * u * left);
            _back.Unplace();
            for (int k = 0; k < 5 + i; k++)
            {
                float side = k % 2 == 0 ? 1f : -1f;
                Vector2 at = feet + new Vector2(side * (260f + 520f * Hash(k, 11 + i) * out_ + 300f * out_) * u, -(40f + 190f * Hash(k, 13 + i)) * u * out_);
                Chunk(_back, at, (90f + 90f * Hash(k, 15 + i) + 25f * i) * u * Mathf.Sin(Mathf.Pi * Mathf.Min(1f, age / 0.24f)), Hash(k, 17) * 6f + age * 4f, 300 + k + 10 * i,
                    k % 3 == 0 ? Ash : Dusty);
                float hop = Mathf.Sin(Mathf.Pi * Mathf.Clamp(age / (0.14f + 0.08f * Hash(k, 19 + i)), 0f, 1f));
                Vector2 pebble = feet + new Vector2(side * (500f + 900f * Hash(k, 21 + i)) * u, (20f + 60f * Hash(k, 23)) * u - hop * (90f + 110f * Hash(k, 25 + i) + 40f * i) * u);
                Chunk(_front, pebble, (26f + 26f * Hash(k, 27 + i)) * u, Hash(k, 29) * 6f + age * 20f, 340 + k, Rock);
            }
        }

        // ---- About to go over ----------------------------------------------------------------------------
        float glint = MoveKit.Window(t, Teeter - 0.07f, Fall + 0.03f, 0.05f, 0.05f);
        if (glint > 0f && big)
        {
            Vector2 corner = middle + across * half * 0.9f + way * thick * 0.4f;
            float spin = t * 9f;
            float long_ = 520f * u * glint;
            for (int k = 0; k < 2; k++)
            {
                Vector2 arm = Vector2.FromAngle(spin + k * Mathf.Pi * 0.5f);
                Diamond(_front, corner, arm * long_ * (k == 0 ? 1f : 0.62f), arm.Orthogonal() * 46f * u * glint, _palette.Hot);
            }
        }

        // ---- It comes over -------------------------------------------------------------------------------
        float smear = MoveKit.Window(t, Fall + 0.03f, Impact + 0.05f, 0.05f, 0.05f);
        if (smear > 0f && big)
        {
            // What it went through, left behind it: a band round the hand, widest at the head and gone to
            // nothing a quarter turn back.
            float reach = (middle - grip).Length();
            float behind = Mathf.Min(turn - Mathf.DegToRad(Sway.At(Fall)), 1.15f) * smear;
            float start = turn - Mathf.Atan2(half, reach);
            const int Cuts = 9;
            for (int coat = 0; coat < 3; coat++)
            {
                Color colour = coat == 0 ? new Color(_palette.Deep, 0.85f) : coat == 1 ? _palette.Mid : _palette.Hot;
                float wide = thick * (coat == 0 ? 0.62f : coat == 1 ? 0.4f : 0.16f);
                Vector2 lastIn = Vector2.Zero;
                Vector2 lastOut = Vector2.Zero;
                for (int k = 0; k <= Cuts; k++)
                {
                    float back = k / (float)Cuts;
                    float at = start - behind * back * (1f - 0.12f * coat);
                    Vector2 ray = new(_fwd * Mathf.Sin(at), -Mathf.Cos(at));
                    float taper = wide * Mathf.Pow(1f - back, 0.8f);
                    float ring = reach + thick * (coat == 2 ? 0.2f : 0f);
                    Vector2 inner = grip + ray * (ring - taper);
                    Vector2 outer = grip + ray * (ring + taper);
                    if (k > 0)
                    {
                        _back.Quad(lastIn, lastOut, outer, inner, colour);
                    }

                    lastIn = inner;
                    lastOut = outer;
                }
            }
        }

        // ---- It lands ------------------------------------------------------------------------------------
        Vector2 struck = new(_landX, _floor);
        if (!_struck && t >= Impact)
        {
            _struck = true;
            _halt = Halt;
            _flash = 0f;
            Beat?.Invoke("impact");
        }

        if (_struck)
        {
            Rubble(t - Impact, struck, u);
        }

        // ---- The enemy, and everybody else ---------------------------------------------------------------
        if (_victim != null && GodotObject.IsInstanceValid(_victim) && _struck)
        {
            // Flat while the hammer is on it; let go, it springs up past its height and settles.
            float tall = 0.26f;
            if (t >= Lift)
            {
                float free = t - Lift;
                tall = 1f - 0.74f * Mathf.Exp(-free / 0.085f) * Mathf.Cos(free * 27f);
            }

            float wide = 1f + 0.55f * (1f - tall);
            float shiver = t < Lift ? 0.02f * Mathf.Sin(t * 90f) * Mathf.Exp(-(t - Impact) / 0.2f) : 0f;
            _victim.Scale = _victimScale * new Vector2(Mathf.Max(wide, 0.7f), Mathf.Max(tall + shiver, 0.1f));
        }

        foreach (Hopper hopper in _hoppers)
        {
            if (!GodotObject.IsInstanceValid(hopper.Node) || !_struck)
            {
                continue;
            }

            float up = Mathf.Clamp((t - Impact - hopper.After) / 0.24f, 0f, 1f);
            hopper.Node.Position = hopper.Home + new Vector2(0f, -Mathf.Sin(Mathf.Pi * up) * 170f * u);
        }

        // ---- The colours turned --------------------------------------------------------------------------
        bool turned = _flash < FlipFor;
        _flipCopy.Visible = turned;
        _flipOn.Visible = turned;
        if (turned)
        {
            Star(_flip, struck + new Vector2(0f, -_flat), _half * 2.3f, 0.5f, 9, 0.3f, 91, Colors.White);
            _flipOn.QueueRedraw();
        }

        _backOn.QueueRedraw();
        _hammerOn.QueueRedraw();
        _frontOn.QueueRedraw();
    }

    /// <summary>The big hammer: a slab of stone on a shaft, in the rig's own greys, with a hard edge.</summary>
    /// <param name="grip">The hand.</param>
    /// <param name="middle">The middle of the head.</param>
    /// <param name="way">From the hand to the head.</param>
    /// <param name="across">Along the head, toward the end that leads.</param>
    /// <param name="size">How many times its own size.</param>
    /// <param name="hot">How far the leading end glows.</param>
    private void Hammer(Vector2 grip, Vector2 middle, Vector2 way, Vector2 across, float size, float u, float hot)
    {
        float thick = HeadThick * size * u;
        float half = HeadHalf * size * u;
        float line = Mathf.Max(22f * u * Mathf.Sqrt(size), 3f);
        float shaft = 50f * u * (1f + 0.55f * (size - 1f));
        Vector2 Put(float along, float side) => middle + way * along * thick + across * side * half;

        // The shaft: from a stub behind the hand into the head.
        Vector2 butt = grip - way * shaft * 1.5f;
        Vector2 neck = middle - way * thick * 0.4f;
        Vector2 wide = across * shaft;
        _hammer.Quad(butt - wide - across * line - way * line, neck - wide - across * line, neck + wide + across * line, butt + wide + across * line - way * line, Edge);
        _hammer.Quad(butt - wide, neck - wide, neck + wide, butt + wide, Shaft);
        _hammer.Quad(butt - wide, neck - wide, neck - wide * 0.45f, butt - wide * 0.45f, StoneDark);
        // The butt, bound.
        _hammer.Quad(butt - wide * 1.25f, butt + way * shaft * 0.9f - wide * 1.25f, butt + way * shaft * 0.9f + wide * 1.25f, butt + wide * 1.25f, StoneDark);

        // The head: a slab with its corners taken off. First a little bigger, dark: its edge.
        float grownX = 1f + 2f * line / thick;
        float grownY = 1f + line / half;
        (float Along, float Side)[] rim =
        [
            (-0.5f, -0.74f), (-0.36f, -1f), (0.36f, -1f), (0.5f, -0.74f), (0.5f, 0.74f), (0.36f, 1f), (-0.36f, 1f), (-0.5f, 0.74f)
        ];
        for (int i = 0; i < rim.Length; i++)
        {
            _gon[i] = Put(rim[i].Along * grownX, rim[i].Side * grownY);
        }

        _hammer.Fan(_gon.AsSpan(0, rim.Length), Edge);
        for (int i = 0; i < rim.Length; i++)
        {
            _gon[i] = Put(rim[i].Along, rim[i].Side);
        }

        _hammer.Fan(_gon.AsSpan(0, rim.Length), Stone);
        // Lit along the side away from the shaft, dark along the side toward it.
        _hammer.Quad(Put(0.2f, -0.92f), Put(0.36f, -1f), Put(0.5f, -0.74f), Put(0.2f, -0.74f), StoneLight);
        _hammer.Quad(Put(0.2f, -0.74f), Put(0.5f, -0.74f), Put(0.5f, 0.74f), Put(0.2f, 0.74f), StoneLight);
        _hammer.Quad(Put(0.2f, 0.74f), Put(0.5f, 0.74f), Put(0.36f, 1f), Put(0.2f, 0.92f), StoneLight);
        _hammer.Quad(Put(-0.5f, -0.74f), Put(-0.3f, -0.74f), Put(-0.3f, 0.74f), Put(-0.5f, 0.74f), StoneDark);
        // Its two faces, worn bright; the one that leads glows as it comes down.
        Color face = Worn.Lerp(_palette.Mid, hot);
        _hammer.Quad(Put(-0.36f, 1f), Put(0.36f, 1f), Put(0.44f, 0.85f), Put(-0.44f, 0.85f), face);
        if (hot > 0f)
        {
            _hammer.Quad(Put(-0.36f, 1f), Put(0.36f, 1f), Put(0.4f, 0.93f), Put(-0.4f, 0.93f), Worn.Lerp(_palette.Hot, hot));
        }

        _hammer.Quad(Put(-0.36f, -1f), Put(0.36f, -1f), Put(0.44f, -0.85f), Put(-0.44f, -0.85f), Ash);
        // Chipped, and cracked across.
        _hammer.Triangle(Put(0.5f, 0.3f), Put(0.34f, 0.22f), Put(0.5f, 0.12f), Edge);
        _hammer.Triangle(Put(-0.5f, -0.4f), Put(-0.38f, -0.5f), Put(-0.5f, -0.58f), Edge);
        _hammer.Triangle(Put(0.1f, -1f), Put(0.02f, -0.9f), Put(-0.08f, -1f), Edge);
        float seam = Mathf.Max(line * 0.7f, 2f);
        _hammer.Line(Put(-0.28f, 0.05f), Put(-0.05f, -0.12f), StoneDark, seam);
        _hammer.Line(Put(-0.05f, -0.12f), Put(0.04f, 0.2f), StoneDark, seam);
        _hammer.Line(Put(0.04f, 0.2f), Put(0.18f, 0.1f), StoneDark, seam);
        // Where the shaft goes in.
        _hammer.Quad(neck - wide * 1.5f - way * shaft * 0.5f, neck - wide * 1.5f + way * thick * 0.02f, neck + wide * 1.5f + way * thick * 0.02f,
            neck + wide * 1.5f - way * shaft * 0.5f, Edge);
    }

    /// <summary>What the blow does to the floor: cracks run out from under it, slabs of it stand up, dust is
    /// driven off both ways, sparks go out from under the head, stones are thrown up and come down.</summary>
    private void Rubble(float age, Vector2 at, float u)
    {
        if (age >= RubbleFor)
        {
            return;
        }

        float thick = HeadThick * _grown * u;
        float gone = 1f - Mathf.SmoothStep(RubbleFor - 0.35f, RubbleFor, age);

        // ---- Cracks -------------------------------------------------------------------------------------
        float run = MoveCurve.Shape(age / 0.09f, Ease.Out);
        float glow = 1f - Mathf.SmoothStep(0.25f, 1f, age);
        for (int i = 0; i < 10; i++)
        {
            // Along the floor both ways, and a few toward and away from whoever is looking.
            float side = i % 2 == 0 ? 1f : -1f;
            Vector2 heading = new Vector2(side * (0.5f + 0.5f * Hash(i, 31)), Mathf.Lerp(-0.5f, 1f, Hash(i, 32))).Normalized();
            float length = (1700f + 2600f * Hash(i, 33)) * u * run;
            Vector2 from = at + new Vector2(side * thick * 0.3f * Hash(i, 34), 0f);
            const int Bends = 6;
            for (int k = 1; k <= Bends; k++)
            {
                float along = k / (float)Bends;
                Vector2 jog = heading.Orthogonal() * (Hash(i * 7 + k, 35) - 0.5f) * 620f * u * (k == Bends ? 0.3f : 1f);
                Vector2 to = at + new Vector2(heading.X * length * along + jog.X, (heading.Y * length * along + jog.Y) * 0.3f);
                float width = (150f - 105f * along) * u;
                _back.Line(from, to, new Color(Soot, gone), width);
                if (glow > 0f)
                {
                    _back.Line(from, to, new Color(_palette.Mid.Lerp(_palette.Deep, 1f - glow), Mathf.Min(1f, glow * 2f)), width * 0.5f);
                }

                from = to;
            }
        }

        // ---- Slabs of the floor, stood on edge ---------------------------------------------------------------
        float stood = MoveCurve.Shape(age / 0.08f, Ease.Out) * (1f - Mathf.SmoothStep(0.45f, 0.95f, age));
        for (int i = 0; i < 6; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            float off = thick * 0.5f + (160f + 520f * (i / 2)) * u + 200f * u * Hash(i, 41);
            float wide = (560f + 380f * Hash(i, 42)) * u;
            float deep = (170f + 120f * Hash(i, 43)) * u;
            float tilt = (0.5f + 0.5f * Hash(i, 44)) * stood * (1f - 0.22f * (i / 2));
            // Hinged at the edge nearest the blow; the far edge comes up.
            Vector2 hinge = at + new Vector2(side * off, (Hash(i, 45) - 0.3f) * 90f * u);
            Vector2 along = new Vector2(side * Mathf.Cos(tilt), -Mathf.Sin(tilt)) * wide;
            Vector2 down = new Vector2(side * Mathf.Sin(tilt), Mathf.Cos(tilt)) * deep;
            _front.Quad(hinge - down * 0.14f, hinge + along - down * 0.14f, hinge + along + down, hinge + down, new Color(Edge, gone));
            _front.Quad(hinge, hinge + along, hinge + along + down * 0.86f, hinge + down * 0.86f, new Color(Rock, gone));
            _front.Quad(hinge, hinge + along, hinge + along + down * 0.3f, hinge + down * 0.3f, new Color(RockLight, gone));
        }

        // ---- Dust, driven off along the floor both ways ---------------------------------------------------
        for (int i = 0; i < 14; i++)
        {
            float life = (age - 0.008f * i) / (0.38f + 0.3f * Hash(i, 51));
            if (life is <= 0f or >= 1f)
            {
                continue;
            }

            float side = i % 2 == 0 ? 1f : -1f;
            float out_ = 1f - (1f - life) * (1f - life);
            Vector2 where = at + new Vector2(side * (thick * 0.6f + (1200f + 3600f * Hash(i, 52)) * u * out_), -(60f + 520f * Hash(i, 53) * out_) * u);
            float size = (210f + 240f * Hash(i, 54)) * u * Mathf.Min(1f, life * 7f) * (1f - life);
            Chunk(_back, where, size, Hash(i, 55) * 6f + life * (Hash(i, 56) - 0.5f) * 3f, 500 + i,
                new Color(i % 3 == 0 ? Ash : Dusty, 0.62f * (1f - life * life)));
        }

        for (int ring = 0; ring < 2; ring++)
        {
            float wave = (age - 0.07f * ring) / 0.36f;
            if (wave is <= 0f or >= 1f)
            {
                continue;
            }

            float out_ = MoveCurve.Shape(wave, Ease.Out);
            _back.Place(new Transform2D(0f, new Vector2(1f, 0.17f), 0f, at));
            _back.Arc(Vector2.Zero, thick * 0.6f + (900f + 3200f * out_) * u, 0f, Mathf.Tau, 28, new Color(Dusty, 0.75f), (420f - 150f * ring) * u * (1f - wave));
            _back.Unplace();
        }

        // ---- Sparks out from under the head ---------------------------------------------------------------
        if (age < 0.18f)
        {
            float grow = 0.6f + 0.4f * MoveCurve.Shape(age / 0.08f, Ease.Out);
            float thin = 1f - Mathf.SmoothStep(0.05f, 0.18f, age);
            for (int coat = 0; coat < 4; coat++)
            {
                Color colour = coat == 0 ? Soot : coat == 1 ? _palette.Deep : coat == 2 ? _palette.Mid : _palette.Hot;
                float reach = (coat == 0 ? 1.18f : 1f - 0.24f * (coat - 1)) * grow;
                for (int i = 0; i < 14; i++)
                {
                    float side = i % 2 == 0 ? 1f : -1f;
                    float rise = Mathf.Lerp(-0.08f, 0.62f, Hash(i, 61)) + (i < 2 ? 0f : 0.1f);
                    Vector2 dart = new Vector2(side * Mathf.Cos(rise), -Mathf.Sin(rise));
                    Vector2 foot = at + new Vector2(side * thick * 0.5f, -_flat * 0.5f);
                    float far = (i < 2 ? 3000f : 1100f + 1500f * Hash(i, 62)) * u * reach;
                    Vector2 wide = dart.Orthogonal() * (170f - 22f * coat) * u * thin;
                    (coat == 0 ? _back : _front).Triangle(foot - wide, foot + dart * far, foot + wide, colour);
                }
            }
        }

        // ---- Stones --------------------------------------------------------------------------------------
        float gravity = 15000f * u;
        for (int i = 0; i < 14; i++)
        {
            float life = age / (0.8f + 0.45f * Hash(i, 71));
            if (age < 0.02f || life >= 1f)
            {
                continue;
            }

            float side = i % 2 == 0 ? 1f : -1f;
            float turn = Mathf.Lerp(0.5f, 1.35f, Hash(i, 72));
            float speed = (2600f + 4600f * Hash(i, 73)) * u;
            Vector2 velocity = new Vector2(side * Mathf.Cos(turn), -Mathf.Sin(turn)) * speed;
            Vector2 from = at + new Vector2(side * thick * (0.5f + 0.3f * Hash(i, 74)), -20f * u);
            float lands = -2f * velocity.Y / gravity;
            Vector2 where;
            if (age <= lands)
            {
                where = from + velocity * age + new Vector2(0f, 0.5f * gravity * age * age);
            }
            else
            {
                float again = age - lands;
                float up = 0.34f * velocity.Y;
                float y = from.Y + up * again + 0.5f * gravity * again * again;
                where = new Vector2(from.X + velocity.X * lands + velocity.X * 0.4f * Mathf.Min(again, -2f * up / gravity + 0.1f), Mathf.Min(y, from.Y));
            }

            float spin = (Hash(i, 75) - 0.5f) * 28f * Mathf.Min(age, lands + 0.2f) + Hash(i, 76) * 6f;
            float big = (70f + 130f * Hash(i, 77)) * u * (1f - Mathf.SmoothStep(0.8f, 1f, life));
            Chunk(_front, where, big, spin, 700 + i, i % 3 == 0 ? RockLight : Rock);
        }
    }

    // ---- Shapes ------------------------------------------------------------------------------------------

    private static void Diamond(ShapeBatch to, Vector2 at, Vector2 along, Vector2 across, Color colour) =>
        to.Quad(at - along, at - across, at + along, at + across, colour);

    /// <summary>A star of sharp points round a middle: every other corner pulled in, each point a little
    /// longer or shorter than the next.</summary>
    private void Star(ShapeBatch to, Vector2 at, float radius, float inner, int points, float turn, int seed, Color colour)
    {
        int corners = Mathf.Min(points * 2, _gon.Length);
        for (int i = 0; i < corners; i++)
        {
            float far = i % 2 == 0 ? radius * (0.72f + 0.5f * Hash(i, seed)) : radius * inner * 0.6f;
            _gon[i] = at + Vector2.FromAngle(turn + Mathf.Tau * i / corners) * far;
        }

        for (int i = 0; i < corners; i++)
        {
            to.Triangle(at, _gon[i], _gon[(i + 1) % corners], colour);
        }
    }

    /// <summary>A ring of straight sides.</summary>
    private static void Ring(ShapeBatch to, Vector2 at, float radius, int sides, float turn, float width, Color colour)
    {
        if (width <= 0f)
        {
            return;
        }

        Vector2 from = at + Vector2.FromAngle(turn) * radius;
        for (int i = 1; i <= sides; i++)
        {
            Vector2 next = at + Vector2.FromAngle(turn + Mathf.Tau * i / sides) * radius;
            to.Line(from, next, colour, width);
            from = next;
        }
    }

    /// <summary>A lump with seven very uneven corners: a clod of dust, a stone.</summary>
    private void Chunk(ShapeBatch to, Vector2 at, float radius, float turn, int seed, Color colour)
    {
        if (radius <= 0f)
        {
            return;
        }

        for (int i = 0; i < 7; i++)
        {
            _gon[i] = at + Vector2.FromAngle(turn + Mathf.Tau * (i + 0.6f * (Hash(i, seed + 5) - 0.5f)) / 7f) * radius * (0.55f + 0.75f * Hash(i, seed));
        }

        for (int i = 0; i < 7; i++)
        {
            to.Triangle(at, _gon[i], _gon[(i + 1) % 7], colour);
        }
    }
}
