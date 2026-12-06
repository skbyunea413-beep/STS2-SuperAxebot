using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 동료 희생포: the belly grate bangs open, the companion is whipped off its feet and in at the furnace mouth,
/// feet first; the grate slams, the belly swells and rattles; then the grate is blown open and the companion
/// comes out again as the shell: red hot, flat out, head first, through every enemy in the line. Where it
/// meets the last of them it goes up, and the ones it went through go up after it, back along the line. What
/// is left of it rains down as scrap. The Axebot, thrown back by the shot, skids home, shuts the grate, and
/// raises its axe to the fallen.
///
/// The companion is somebody else's picture, moved as a whole (place, turn, stretch, tint) and, if it is an
/// Axebot, by its arm and leg bones. Everything else is flat shapes on the fight's effect layer, in screen
/// coordinates, a few triangle lists a frame (<see cref="ShapeBatch"/>).
///
/// At the end the companion is left hidden; whoever played the move decides what became of it.
/// </summary>
public sealed class SacrificeCannon : IAxebotMove
{
    /// <summary>Seconds from the start until the shell leaves the furnace.</summary>
    public const float FireTime = Fire;

    /// <summary>Seconds from the start until it goes up among the enemies: when the damage is due. (The
    /// moment the shell first meets an enemy everything stands still for a few hundredths of a second, which
    /// is counted in.)</summary>
    public const float HitTime = Fire + FlightFor + 0.06f;

    /// <summary>Seconds until the Axebot is back in its idle stance.</summary>
    public const float Length = End + FirstHalt + BoomHalt;

    // The beats, in seconds.
    private const float CurlIn = 0.1f; // curled in, about to throw the arms wide
    private const float Open = 0.16f; // the grate bangs open
    private const float Pull = 0.2f; // the companion is off its feet
    private const float In = 0.46f; // ...and inside
    private const float Slam = 0.52f; // the grate is shut on it
    private const float Fire = 0.98f; // and blown open again
    private const float FlightFor = 0.11f; // the shell, from the mouth to the farthest enemy
    private const float Shut = Fire + 0.66f; // the grate is shut again
    private const float Salute = Fire + 0.78f; // the axe goes up
    private const float SaluteEnd = Salute + 0.4f;
    private const float End = SaluteEnd + 0.2f;

    private const float FirstHalt = 0.05f; // everything stands still as the shell meets its first enemy...
    private const float BoomHalt = 0.08f; // ...and as it goes up
    private const float FlipFor = 0.07f; // the colours round a burst are turned inside out this long
    private const float After = 0.07f; // from one enemy going up to the next one back along the line
    private const float TailFor = 0.1f; // how long the fire behind the shell takes to follow it into the burst
    private const float TailLong = 2300f; // ...and how long that fire is (units)
    private const float BlastFor = 1.3f; // a burst, to the last of its scrap

    private const float Reach = 3000f; // how far it flies with nothing to hit (units)
    private const float Big = 1700f; // the burst where the shell goes up (units)
    private const float Small = 820f; // ...and one on an enemy it went through
    private const int Spikes = 13;
    private const int Scraps = 14;
    private const int Puffs = 9;
    private const int Streaks = 10;

    private static readonly StringName BeforePose = "before_world_transforms_change";
    private static readonly StringName GetSkeleton = "get_skeleton";
    private static readonly Color Dusty = new(0.84f, 0.78f, 0.7f);
    private static readonly Color Soot = new(0.17f, 0.14f, 0.14f);
    private static readonly Color Ash = new(0.31f, 0.27f, 0.26f);
    private static readonly Color Iron = new(0.25f, 0.17f, 0.15f);
    private static readonly Color Rust = new(0.45f, 0.22f, 0.15f);

    // ---- The Axebot ------------------------------------------------------------------------------------
    // Offsets from the idle loop: curl in, fling the arms wide and the belly out (as for swallowing), take the
    // jolt of the grate, crouch and brace while the belly swells, and be thrown back by the shot.

    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Body =
    [
        ("cog", BonePuppet.Channel.Y, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, -140f, Ease.Out), new Key(Open, -150f, Ease.Linear),
            new Key(Open + 0.1f, 95f, Ease.Out), new Key(In, 60f), new Key(Slam + 0.03f, -70f, Ease.In),
            new Key(Fire - 0.04f, -190f, Ease.Out), new Key(Fire + 0.05f, -40f, Ease.Out), new Key(Fire + 0.3f, -90f),
            new Key(Shut, 0f), new Key(End, 0f))),
        ("cog", BonePuppet.Channel.X, new MoveCurve(
            new Key(0f, 0f), new Key(Open, -40f, Ease.Out), new Key(Open + 0.1f, 70f, Ease.Out), new Key(In, 90f),
            new Key(Slam + 0.05f, 150f, Ease.Out), new Key(Fire - 0.03f, -90f), new Key(Fire + 0.07f, 620f, Ease.Out),
            new Key(Fire + 0.3f, 520f, Ease.Linear), new Key(Shut + 0.06f, 0f), new Key(End, 0f))),
        ("body", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, 14f, Ease.Out), new Key(Open, 16f, Ease.Linear),
            new Key(Open + 0.1f, -22f, Ease.Back), new Key(In, -16f), new Key(Slam + 0.04f, 8f, Ease.Out),
            new Key(Fire - 0.03f, -11f), new Key(Fire + 0.06f, -32f, Ease.Out), new Key(Fire + 0.36f, 7f),
            new Key(Shut, 0f), new Key(End, 0f))),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, 10f, Ease.Out), new Key(Open + 0.02f, 13f, Ease.Linear),
            new Key(Open + 0.13f, -20f, Ease.Back), new Key(In, -14f), new Key(Slam + 0.05f, 10f, Ease.Out),
            new Key(Fire - 0.03f, -5f), new Key(Fire + 0.07f, 24f, Ease.Out), new Key(Fire + 0.32f, -12f),
            new Key(Shut, 0f), new Key(Salute + 0.12f, -7f), new Key(SaluteEnd, -7f), new Key(End, 0f))),
        // The axe arm, nearest the viewer: thrown up behind, out of the way of the mouth.
        ("arm_upper_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, -18f, Ease.Out), new Key(Open, -21f, Ease.Linear),
            new Key(Open + 0.1f, 204f, Ease.Out), new Key(In, 190f), new Key(Fire - 0.03f, 160f),
            new Key(Fire + 0.07f, 222f, Ease.Out), new Key(Fire + 0.4f, 150f), new Key(Shut + 0.04f, 0f, Ease.Out),
            new Key(End, 0f))),
        ("arm_lower_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, -30f, Ease.Out), new Key(Open + 0.01f, -34f, Ease.Linear),
            new Key(Open + 0.14f, 52f, Ease.Back), new Key(In, 40f), new Key(Fire - 0.03f, 24f),
            new Key(Fire + 0.09f, 64f, Ease.Out), new Key(Fire + 0.4f, 26f), new Key(Shut + 0.04f, 0f), new Key(End, 0f))),
        ("axe", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(Open + 0.01f, 0f), new Key(Open + 0.17f, 34f, Ease.Back), new Key(Fire, 22f),
            new Key(Fire + 0.1f, 44f, Ease.Out), new Key(Shut, 0f), new Key(End, 0f))),
        // The hammer arm, on the far side: thrown forward and up.
        ("arm_upper_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, -14f, Ease.Out), new Key(Open, -16f, Ease.Linear),
            new Key(Open + 0.1f, -58f, Ease.Out), new Key(In, -48f), new Key(Fire - 0.03f, -30f),
            new Key(Fire + 0.07f, -76f, Ease.Out), new Key(Fire + 0.4f, -30f), new Key(Shut + 0.04f, 0f), new Key(End, 0f))),
        ("arm_lower_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, -25f, Ease.Out), new Key(Open + 0.01f, -28f, Ease.Linear),
            new Key(Open + 0.14f, 66f, Ease.Back), new Key(In, 54f), new Key(Fire - 0.03f, 36f),
            new Key(Fire + 0.09f, 78f, Ease.Out), new Key(Fire + 0.4f, 30f), new Key(Shut + 0.04f, 0f), new Key(End, 0f)))
    ];

    /// <summary>The grate: bangs open, slams on the companion, is blown open by the shot, is shut.</summary>
    private static readonly MoveCurve Door = new(
        new Key(Open - 0.04f, 0f), new Key(Open + 0.06f, 1f, Ease.Back), new Key(In + 0.01f, 0.96f),
        new Key(Slam, 0f, Ease.In), new Key(Fire - 0.01f, 0f), new Key(Fire + 0.03f, 1.06f, Ease.Out),
        new Key(Fire + 0.2f, 0.93f), new Key(Shut - 0.12f, 0.98f), new Key(Shut, 0f, Ease.In));

    /// <summary>How white the furnace burns.</summary>
    private static readonly MoveCurve Furnace = new(
        new Key(0f, 0.35f), new Key(Open, 0.8f, Ease.In), new Key(In, 1.15f), new Key(Fire, 1.5f),
        new Key(Fire + 0.3f, 0.9f), new Key(Shut, 0.45f), new Key(End, 0.3f));

    private static readonly string[] BuddyBones =
    [
        "arm_upper_l", "arm_lower_l", "arm_upper_r", "arm_lower_r", "leg_upper_l", "leg_lower_l", "leg_upper_r", "leg_lower_r", "head"
    ];

    private sealed class Held
    {
        public required Node2D Node;
        public Vector2 Home;
        public Vector2 At; // its middle, on the screen
        public float Along; // how far along the shell's way
        public float MetAt = float.MaxValue; // when the shell reaches it
        public float BlowsAt = float.MaxValue; // when it goes up
        public bool Met;
        public bool Blown;
    }

    private struct Blast
    {
        public Vector2 At;
        public float Size; // in units
        public float Born;
        public int Seed;
        public bool Main;
    }

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly FurnaceHatch _hatch;
    private readonly (int Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] _body;
    private readonly int _cog;
    private readonly int _torso;
    private readonly int _head;
    private readonly int _armR;
    private readonly int _forearmR;
    private readonly int _armL;
    private readonly int _forearmL;

    private readonly Node2D _on = new() { Visible = false };
    private readonly Node2D _backOn = new(); // smoke and dust, under the rest
    private readonly BackBufferCopy _flipCopy = new() { CopyMode = BackBufferCopy.CopyModeEnum.Viewport, Visible = false };
    private readonly Node2D _flipOn = new() { Visible = false };
    private readonly Node2D _fireOn = new(); // fire, bursts, scrap
    private readonly ShapeBatch _back = new();
    private readonly ShapeBatch _flip = new();
    private readonly ShapeBatch _flames = new();
    private readonly List<Held> _held = [];
    private readonly List<Blast> _blasts = [];
    private readonly Vector2[] _gon = new Vector2[40];

    private FurnacePalette _palette = FurnacePalette.From(FurnacePalette.FactoryGlow);
    private Color _molten = Colors.White;

    private float _time = -1f;
    private float _last;
    private float _halt; // seconds left of standing dead still
    private float _flash = 9f; // real seconds since the colours were last turned
    private Vector2 _flashAt;
    private float _flashSize;
    private float _unit = 0.15f; // one rig unit of the Axebot, in screen pixels
    private float _floor;
    private float _away = 1f; // which side of the furnace the companion stood on, on screen
    private Vector2 _mouth; // the furnace mouth, on screen, this frame
    private Vector2 _from; // ...and when the shot went
    private Vector2 _way = Vector2.Right; // the way the shell goes
    private float _far; // how far it goes, on screen
    private bool _aimed;
    private bool _fired;
    private bool _boomed;

    private Node2D? _buddy;
    private Transform2D _buddyHome;
    private bool _buddyShown;
    private Color _buddyTint = Colors.White;
    private Vector2 _centre; // the middle of the companion as it stood, on screen
    private bool _eaten;
    private BonePuppet? _buddyPuppet;
    private Callable _hook;

    /// <summary>"open" (the grate), "pull" (the companion off its feet), "in", "slam", "fire", "pierce" (an
    /// enemy gone through), "boom" (the shell goes up), "after" (an enemy it went through goes up), "shut",
    /// "salute", "end".</summary>
    public event Action<string>? Beat;

    public bool Playing => _time >= 0f;

    public float Clock => _time;

    public SacrificeCannon(Node2D sprite, BonePuppet puppet, FurnaceHatch hatch)
    {
        _sprite = sprite;
        _puppet = puppet;
        _hatch = hatch;
        _body = Body.Select(row => (puppet.Bone(row.Bone), row.Channel, row.Curve)).ToArray();
        _cog = puppet.Bone("cog");
        _torso = puppet.Bone("body");
        _head = puppet.Bone("head");
        _armR = puppet.Bone("arm_upper_r");
        _forearmR = puppet.Bone("arm_lower_r");
        _armL = puppet.Bone("arm_upper_l");
        _forearmL = puppet.Bone("arm_lower_l");

        _flipOn.Material = new ShaderMaterial { Shader = new Shader { Code = BlackHoleLook.FlipShader } };
        foreach ((Node2D node, ShapeBatch shapes) in new[] { (_backOn, _back), (_flipOn, _flip), (_fireOn, _flames) })
        {
            node.Connect(CanvasItem.SignalName.Draw, Callable.From(() => shapes.Flush(node)));
        }

        _on.AddChild(_backOn);
        // What reads the screen needs a copy of it made just before.
        _on.AddChild(_flipCopy);
        _on.AddChild(_flipOn);
        _on.AddChild(_fireOn);
        SetColours(_palette);
    }

    public void SetColours(FurnacePalette palette)
    {
        _palette = palette;
        // A picture multiplied by this turns the colour of the furnace: red hot.
        _molten = new Color(palette.Mid.R * 2.4f, palette.Mid.G * 2.2f, palette.Mid.B * 2f);
    }

    /// <summary>Starts the move from the top.</summary>
    /// <param name="buddy">The companion's picture. Its place and tint are taken over for the length of the
    /// move; it is left hidden.</param>
    /// <param name="targets">The middles of the enemies, on the screen. None fires it straight ahead.</param>
    /// <param name="victims">Their pictures: knocked as the shell goes through and as they go up, and put back.</param>
    /// <param name="layer">What to draw on: something in front of everybody. The sprite's own parent if none.</param>
    public void Start(Node2D buddy, IReadOnlyList<Vector2>? targets = null, IReadOnlyList<Node2D?>? victims = null, Node? layer = null)
    {
        Stop();
        if (!GodotObject.IsInstanceValid(buddy) || !GodotObject.IsInstanceValid(_on) || (layer ?? _sprite.GetParent()) is not { } parent)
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
        _mouth = home * _hatch.MouthPosition;
        _buddy = buddy;
        _buddyHome = buddy.GlobalTransform;
        _buddyShown = buddy.Visible;
        _buddyTint = buddy.Modulate;
        _eaten = false;
        _centre = _buddyHome * new Vector2(0f, -1300f);
        _away = _centre.X >= _mouth.X ? 1f : -1f;
        if (buddy.HasMethod(GetSkeleton) && buddy.Call(GetSkeleton).AsGodotObject() is { } skeleton)
        {
            _buddyPuppet = new BonePuppet(skeleton);
            _hook = Callable.From((GodotObject _) => PoseBuddy());
            buddy.Connect(BeforePose, _hook);
        }

        // Where it is fired: at the farthest enemy, through the rest. (Worked out again when it goes.)
        _held.Clear();
        _aimed = targets is { Count: > 0 };
        for (int i = 0; i < (targets?.Count ?? 0); i++)
        {
            Node2D? victim = victims != null && i < victims.Count ? victims[i] : null;
            bool there = victim != null && GodotObject.IsInstanceValid(victim);
            _held.Add(new Held { Node = there ? victim! : _on, Home = there ? victim!.Position : Vector2.Zero, At = targets![i] });
        }

        _blasts.Clear();
        _fired = false;
        _boomed = false;
        _halt = 0f;
        _flash = 9f;
        _hatch.Engage(true);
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
        _hatch.SetOpen(0f);
        _hatch.Engage(false);
        if (_buddy != null && GodotObject.IsInstanceValid(_buddy))
        {
            if (_buddyPuppet != null)
            {
                _buddy.Disconnect(BeforePose, _hook);
                _buddyPuppet.Clear();
                _buddyPuppet.Push();
            }

            // As it was; once it has been inside it stays out of sight.
            _buddy.GlobalTransform = _buddyHome;
            _buddy.Modulate = _buddyTint;
            _buddy.Visible = _buddyShown && !_eaten;
        }

        _buddyPuppet = null;
        foreach (Held held in _held)
        {
            if (held.Node != _on && GodotObject.IsInstanceValid(held.Node))
            {
                held.Node.Position = held.Home;
            }
        }

        _held.Clear();
        _blasts.Clear();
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

        // The companion is in there, and wants out: the belly swells and everything rattles, more and more.
        float strain = MoveKit.Window(t, Slam, Fire, Fire - Slam, 0.012f);
        float tight = strain * strain;
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 97f) * 26f * tight);
        _puppet.Add(_cog, BonePuppet.Channel.Y, Mathf.Sin(t * 71f + 2f) * 14f * tight);
        _puppet.Add(_torso, BonePuppet.Channel.Rotation, Mathf.Sin(t * 83f + 1f) * 2.2f * tight);
        _puppet.Add(_head, BonePuppet.Channel.Rotation, Mathf.Sin(t * 67f) * 4f * tight);
        _puppet.Add(_armR, BonePuppet.Channel.Rotation, Mathf.Sin(t * 47f) * 6f * tight);
        _puppet.Add(_forearmR, BonePuppet.Channel.Rotation, Mathf.Sin(t * 53f + 1f) * 7f * tight);
        _puppet.Add(_armL, BonePuppet.Channel.Rotation, Mathf.Sin(t * 44f + 2f) * 5f * tight);
        _puppet.Add(_forearmL, BonePuppet.Channel.Rotation, Mathf.Sin(t * 57f) * 7f * tight);
        // Swollen with it, and squashed flat for a moment as it goes.
        float gone = MoveKit.Window(t, Fire, Fire + 0.22f, 0.02f, 0.2f);
        float swell = 0.27f * strain + 0.05f * tight * Mathf.Sin(t * 61f) - 0.16f * gone;
        _puppet.Set(_torso, BonePuppet.Channel.ScaleX, swell);
        _puppet.Set(_torso, BonePuppet.Channel.ScaleY, swell);
        // Still shaking from it afterwards.
        float rung = Mathf.Exp(-Mathf.Max(t - Fire, 0f) / 0.16f) * (t >= Fire ? 1f : 0f);
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 131f) * 22f * rung);
        _puppet.Add(_torso, BonePuppet.Channel.Rotation, Mathf.Sin(t * 113f) * 2f * rung);

        // The axe raised to the fallen: the hand goes up before the face, and the Axebot stands straight.
        float salute = MoveKit.Window(t, Salute, SaluteEnd, 0.1f, 0.14f);
        if (salute > 0f)
        {
            _puppet.Add(_armR, BonePuppet.Channel.Rotation, -52f * salute);
            _puppet.Add(_forearmR, BonePuppet.Channel.Rotation, -96f * salute);
            _puppet.Add(_torso, BonePuppet.Channel.Rotation, -4f * salute);
            _puppet.Add(_cog, BonePuppet.Channel.Y, 40f * salute);
        }

        // The grate rattles on its seat while it is held shut.
        _hatch.SetOpen(Door.At(t) + 0.045f * tight * Mathf.Abs(Mathf.Sin(t * 59f)));
        _hatch.SetFire(Furnace.At(t), t);

        foreach ((float at, string beat) in new[]
                 {
                     (Open, "open"), (Pull, "pull"), (In, "in"), (Slam, "slam"), (Shut, "shut"), (Salute, "salute")
                 })
        {
            if (Crossed(at))
            {
                Beat?.Invoke(beat);
            }
        }
    }

    // ---- The companion's body --------------------------------------------------------------------------

    /// <summary>Each frame, on the companion itself once its animation has posed it: arms stretched out
    /// before it, legs trailing, kicking as it is drawn in and still as it flies. A rig without these bones
    /// is left as it is.</summary>
    private void PoseBuddy()
    {
        if (!Playing || _buddyPuppet == null)
        {
            return;
        }

        float t = _time;
        float taken = MoveKit.Window(t, Pull - 0.04f, End, 0.1f, 0.01f);
        float kick = 30f * (t < In ? 1f : 0.15f) * taken;
        float run = t * 31f;
        float[] values =
        [
            (-50f + 16f * Mathf.Sin(run * 0.8f + 1f) * (t < In ? 1f : 0f)) * taken,
            55f * taken,
            (-49f + 16f * Mathf.Sin(run * 0.8f + 2.6f) * (t < In ? 1f : 0f)) * taken,
            48f * taken,
            Mathf.Sin(run) * kick,
            Mathf.Sin(run - 1.2f) * kick * 0.8f,
            -Mathf.Sin(run) * kick,
            -Mathf.Sin(run - 1.2f) * kick * 0.8f,
            -12f * taken
        ];
        for (int i = 0; i < BuddyBones.Length; i++)
        {
            _buddyPuppet.Set(_buddyPuppet.Bone(BuddyBones[i]), BonePuppet.Channel.Rotation, values[i]);
        }

        _buddyPuppet.Push();
    }

    /// <summary>The companion's place: its middle here, turned, and drawn out along a heading.</summary>
    private Transform2D Placed(Vector2 centre, float turn, float heading, float along, float across) =>
        new Transform2D(0f, centre)
        * new Transform2D(heading, Vector2.Zero)
        * new Transform2D(0f, new Vector2(along, across), 0f, Vector2.Zero)
        * new Transform2D(-heading, Vector2.Zero)
        * new Transform2D(turn, Vector2.Zero)
        * new Transform2D(0f, -_centre)
        * _buddyHome;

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
        _mouth = sprite * _hatch.MouthPosition;
        bool buddy = _buddy != null && GodotObject.IsInstanceValid(_buddy);

        // ---- In it goes ---------------------------------------------------------------------------------
        if (t < In)
        {
            float gone = Mathf.Clamp((t - Pull) / (In - Pull), 0f, 1f);
            if (buddy && gone > 0f)
            {
                // Whipped off its feet, tipped over to lie along the way it will come out, and in feet first.
                float turn = _away * Mathf.Pi * 0.5f * MoveCurve.Shape(gone / 0.5f, Ease.Out);
                Vector2 to = _mouth - _centre;
                Vector2 at = _centre + to * Mathf.Pow(gone, 2.2f) + new Vector2(0f, -330f * u * Mathf.Sin(Mathf.Pi * Mathf.Sqrt(gone)));
                float along = Mathf.Lerp(1f, 0.3f, Mathf.Pow(gone, 1.6f)) * (1f + 0.6f * gone);
                float across = Mathf.Lerp(1f, 0.1f, Mathf.Pow(gone, 1.8f));
                _buddy!.GlobalTransform = Placed(at, turn, to.Angle(), along, across);
                _buddy.Modulate = _buddyTint.Lerp(_molten * _buddyTint, gone * gone);
            }

            // The draught that takes it: dusty streaks running in at the mouth.
            float draw = MoveKit.Window(t, Open, In + 0.03f, 0.06f, 0.06f);
            if (draw > 0f)
            {
                for (int i = 0; i < Streaks; i++)
                {
                    float run = Mathf.PosMod(Hash(i, 1) + t * (3.2f + 2f * Hash(i, 2)), 1f);
                    float far = 1f - run * run;
                    float turn = (Hash(i, 3) - 0.5f) * 1.5f;
                    Vector2 off = new Vector2(_away, 0f).Rotated(turn) * (300f + 2100f * far) * u;
                    Vector2 along = off.Normalized() * (240f + 260f * far) * u * draw;
                    Diamond(_back, _mouth + off, along, along.Orthogonal().Normalized() * (22f + 30f * far) * u * Mathf.Sin(Mathf.Pi * run),
                        new Color(Dusty.Lerp(_palette.Mid, run * run * 0.7f), 0.55f));
                }
            }
        }
        else if (Crossed(In) && buddy)
        {
            _eaten = true;
            _buddy!.Visible = false;
        }

        if (t >= In && !_fired && buddy)
        {
            _eaten = true;
            _buddy!.Visible = false;
        }

        // ---- Held in -------------------------------------------------------------------------------------
        float strain = MoveKit.Window(t, Slam, Fire, Fire - Slam, 0.012f);
        if (strain > 0f)
        {
            // Fire spitting from round the grate, harder and harder, and the heat of it standing off the belly.
            for (int i = 0; i < 12; i++)
            {
                float life = Mathf.PosMod(Hash(i, 11) + t * (4f + 3f * Hash(i, 12)), 1f);
                float turn = Mathf.Tau * Hash(i, 13) + Mathf.Floor(t * (4f + 3f * Hash(i, 12)) + Hash(i, 11)) * 2.4f;
                Vector2 out_ = Vector2.FromAngle(turn);
                out_ = new Vector2(out_.X * 0.8f + _away * 0.35f, out_.Y).Normalized();
                Vector2 at = _mouth + out_ * (190f + (300f + 520f * strain) * life) * u;
                float size = (60f + 110f * strain) * (1f - life) * u;
                Diamond(_flames, at, out_ * size * 2.4f, out_.Orthogonal() * size * 0.55f, life < 0.4f ? _palette.Hot : _palette.Mid);
            }

            for (int ring = 0; ring < 2; ring++)
            {
                float run = Mathf.PosMod(t * 2.6f + ring * 0.5f, 1f);
                float radius = Mathf.Lerp(900f, 260f, run * run) * u;
                Ring(_back, _mouth, radius, 8, t * 1.3f + ring, (26f + 64f * strain) * u * Mathf.Sin(Mathf.Pi * run), new Color(_palette.Deep, 0.85f));
            }
        }

        // ---- Out it comes --------------------------------------------------------------------------------
        if (Crossed(Fire))
        {
            Shoot();
        }

        if (_fired)
        {
            Fly(t, u, buddy);
        }

        // ---- The enemies ---------------------------------------------------------------------------------
        foreach (Held held in _held)
        {
            if (held.Node == _on || !GodotObject.IsInstanceValid(held.Node))
            {
                continue;
            }

            float met = held.Met ? Mathf.Exp(-(t - held.MetAt) / 0.1f) : 0f;
            float blown = held.Blown ? Mathf.Exp(-(t - held.BlowsAt) / 0.2f) : 0f;
            Vector2 push = _way * (70f * met + 170f * blown) * u
                + new Vector2(Mathf.Sin(t * 121f + held.Along), Mathf.Sin(t * 97f + 2f * held.Along)) * (10f * met + 22f * blown) * u;
            held.Node.Position = held.Home + push;
        }

        // ---- The colours turned --------------------------------------------------------------------------
        bool turned = _flash < FlipFor;
        _flipCopy.Visible = turned;
        _flipOn.Visible = turned;
        if (turned)
        {
            Star(_flip, _flashAt, _flashSize * u, 0.5f, 9, 0.4f, 77, Colors.White);
            _flipOn.QueueRedraw();
        }

        for (int i = _blasts.Count - 1; i >= 0; i--)
        {
            if (t - _blasts[i].Born > BlastFor)
            {
                _blasts.RemoveAt(i);
            }
            else
            {
                Burst(_blasts[i], t, u);
            }
        }

        _backOn.QueueRedraw();
        _fireOn.QueueRedraw();
    }

    /// <summary>The shot goes: where from, which way, and when it meets whom.</summary>
    private void Shoot()
    {
        _fired = true;
        _from = _mouth;
        float side = Mathf.Sign(_sprite.GetGlobalTransform().X.X) < 0f ? 1f : -1f; // the rig faces left
        if (_aimed)
        {
            // The enemy farthest off, whichever side the enemies are on.
            Vector2 mean = _held.Aggregate(Vector2.Zero, (sum, held) => sum + held.At) / _held.Count;
            side = mean.X >= _from.X ? 1f : -1f;
            Held last = _held.MaxBy(held => (held.At.X - _from.X) * side)!;
            Vector2 to = last.At - _from;
            _far = Mathf.Max(to.Length(), 1f);
            _way = to / _far;
        }
        else
        {
            _way = new Vector2(side, 0f);
            _far = Reach * _unit;
        }

        foreach (Held held in _held)
        {
            held.Along = Mathf.Clamp((held.At - _from).Dot(_way), 0f, _far);
            held.MetAt = Fire + FlightFor * held.Along / _far;
        }

        // They go up from the far end back toward the Axebot, one after another.
        int order = 0;
        foreach (Held held in _held.OrderByDescending(held => held.Along))
        {
            held.BlowsAt = Fire + FlightFor + After * order++;
        }

        Beat?.Invoke("fire");
    }

    /// <summary>The shell on its way, the fire it leaves, what it meets, and where it ends.</summary>
    private void Fly(float t, float u, bool buddy)
    {
        float since = t - Fire;
        float flown = Mathf.Clamp(since / FlightFor, 0f, 1f);
        Vector2 across = _way.Orthogonal();
        Vector2 head = _from + _way * _far * flown;

        // ---- The muzzle -----------------------------------------------------------------------------------
        if (since < 0.2f)
        {
            float grow = MoveCurve.Shape(since / 0.07f, Ease.Out);
            float thin = 1f - Mathf.Clamp((since - 0.06f) / 0.14f, 0f, 1f);
            for (int coat = 0; coat < 3; coat++)
            {
                Color colour = coat == 0 ? _palette.Deep : coat == 1 ? _palette.Mid : _palette.Hot;
                float size = (1f - 0.24f * coat) * grow;
                for (int i = 0; i < 9; i++)
                {
                    float turn = Mathf.Lerp(-1.1f, 1.1f, i / 8f) + (Hash(i, 21) - 0.5f) * 0.16f;
                    float reach = (i == 4 ? 1500f : 620f + 520f * Hash(i, 22)) * (1f - 0.42f * Mathf.Abs(turn)) * size * u;
                    Vector2 out_ = _way.Rotated(turn);
                    Vector2 foot = _from + out_ * 150f * u * (1f - thin);
                    Vector2 wide = out_.Orthogonal() * (150f - 30f * coat) * thin * u;
                    _flames.Triangle(foot - wide, foot + out_ * reach, foot + wide, colour);
                }
            }

            // The ring of the blast, seen edge on, and a second one after it.
            for (int ring = 0; ring < 2; ring++)
            {
                float age = (since - 0.03f * ring) / 0.17f;
                if (age is <= 0f or >= 1f)
                {
                    continue;
                }

                float out_ = MoveCurve.Shape(age, Ease.Out);
                Transform2D place = new(_way, across, _from + _way * (260f + 700f * ring + 500f * out_) * u);
                _flames.Place(place * new Transform2D(0f, new Vector2(0.3f, 1f), 0f, Vector2.Zero));
                _flames.Arc(Vector2.Zero, (420f + 900f * out_ - 160f * ring) * u, 0f, Mathf.Tau, 20, ring == 0 ? _palette.Hot : _palette.Mid,
                    190f * (1f - age) * u);
                _flames.Unplace();
            }
        }

        // Smoke thrown out of the furnace round the shot, and dust from under the feet as it skids.
        if (since < 0.75f)
        {
            for (int i = 0; i < Puffs; i++)
            {
                float age = since / (0.45f + 0.3f * Hash(i, 31));
                if (age >= 1f)
                {
                    continue;
                }

                float out_ = 1f - (1f - age) * (1f - age);
                float turn = Mathf.Lerp(-2.3f, 2.3f, Hash(i, 32));
                Vector2 at = _from + _way.Rotated(turn) * (240f + (520f + 900f * Hash(i, 33)) * out_) * u + new Vector2(0f, -420f * age * u);
                float size = (150f + 170f * Hash(i, 34)) * u * Mathf.Min(1f, age * 8f) * (1f - age * age);
                Chunk(_back, at, size, Hash(i, 35) * 6f + age * (Hash(i, 36) - 0.5f) * 3f, 100 + i, i % 2 == 0 ? Soot : Ash);
            }

            for (int i = 0; i < 8; i++)
            {
                float age = (since - 0.02f * i) / 0.34f;
                if (age is <= 0f or >= 1f)
                {
                    continue;
                }

                float at = (_sprite.GetGlobalTransform().Origin.X) + Mathf.Sign(_way.X) * (200f + (500f + 1300f * Hash(i, 41)) * age) * u;
                float show = Mathf.Sin(Mathf.Pi * age) * u;
                Diamond(_back, new Vector2(at, _floor - (30f + 150f * Hash(i, 42)) * u), new Vector2((300f + 300f * Hash(i, 43)) * show, 0f),
                    new Vector2(0f, (40f + 40f * Hash(i, 44)) * show), new Color(Dusty, 0.7f));
            }
        }

        // ---- The fire behind it ---------------------------------------------------------------------------
        // Not a line drawn from the mouth (that is a beam): a tail on the shell itself, fat at the shell and
        // torn into tongues, which follows it into the burst when it goes up. What marks the way it went
        // afterwards is smoke, and a few cinders falling out of it.
        float tail = Mathf.Min(_far * flown, TailLong * u) * (1f - Mathf.Clamp((since - FlightFor) / TailFor, 0f, 1f));
        if (tail > 1f)
        {
            const int Cuts = 12;
            for (int coat = 0; coat < 3; coat++)
            {
                Color colour = coat == 0 ? _palette.Deep : coat == 1 ? _palette.Mid : _palette.Hot;
                float girth = (coat == 0 ? 660f : coat == 1 ? 450f : 230f) * u;
                float longer = tail * (1f - 0.17f * coat);
                Vector2 lastUp = Vector2.Zero;
                Vector2 lastDown = Vector2.Zero;
                for (int k = 0; k <= Cuts; k++)
                {
                    float back = k / (float)Cuts; // 0 at the shell, 1 at the tip of the tail
                    float half = girth * 0.5f * Mathf.Pow(1f - back, 1.3f);
                    Vector2 middle = head - _way * longer * back + across * 110f * u * back * Mathf.Sin(back * 8f - since * 46f);
                    Vector2 up = middle + across * half;
                    Vector2 down = middle - across * half;
                    if (k > 0)
                    {
                        _flames.Quad(lastUp, up, down, lastDown, colour);
                    }

                    lastUp = up;
                    lastDown = down;
                }

                // Tongues torn off its sides, running back along it.
                for (int i = 0; i < 10; i++)
                {
                    float back = Mathf.PosMod(Hash(i, 61 + coat) + since * (7f + 5f * Hash(i, 62)), 1f) * 0.85f;
                    float side = i % 2 == 0 ? 1f : -1f;
                    float half = girth * 0.5f * Mathf.Pow(1f - back, 1.3f);
                    Vector2 middle = head - _way * longer * back + across * 110f * u * back * Mathf.Sin(back * 8f - since * 46f);
                    Vector2 root = middle + across * side * half * 0.6f;
                    Vector2 tip = root - _way * longer * (0.16f + 0.14f * Hash(i, 63))
                        + across * side * girth * (0.3f + 0.5f * Hash(i, 64)) * (1f - 0.6f * back);
                    _flames.Triangle(root + _way * longer * 0.09f, tip, root - _way * longer * 0.07f, colour);
                }
            }
        }

        if (since < FlightFor + 0.95f)
        {
            int clods = Mathf.Clamp((int)(_far / (380f * u)), 3, 12);
            for (int i = 0; i < clods; i++)
            {
                float at = (i + 0.5f + 0.5f * (Hash(i, 71) - 0.5f)) / clods;
                float life = (since - at * FlightFor - 0.02f) / (0.5f + 0.4f * Hash(i, 72));
                if (life is <= 0f or >= 1f)
                {
                    continue;
                }

                Vector2 where = _from + _way * _far * at + across * (Hash(i, 73) - 0.5f) * 300f * u + new Vector2(0f, -420f * u * life);
                float big = (190f + 170f * Hash(i, 74)) * u * Mathf.Min(1f, life * 7f) * (1f - life * life);
                Chunk(_back, where, big, Hash(i, 75) * 6f + life * (Hash(i, 76) - 0.5f) * 3f, 200 + i, i % 2 == 0 ? Soot : Ash);

                // A cinder dropping out of it.
                float fall = (since - at * FlightFor) / (0.3f + 0.25f * Hash(i, 77));
                if (fall is > 0f and < 1f)
                {
                    Vector2 cinder = _from + _way * _far * at + new Vector2((Hash(i, 78) - 0.5f) * 500f * u * fall, (-160f * fall + 900f * fall * fall) * u);
                    float lit = (40f + 40f * Hash(i, 79)) * u * (1f - fall);
                    Diamond(_flames, cinder, new Vector2(lit * 0.6f, lit * 1.5f), new Vector2(lit * 0.7f, 0f), fall < 0.4f ? _palette.Hot : _palette.Mid);
                }
            }
        }

        // ---- The shell itself -----------------------------------------------------------------------------
        if (!_boomed)
        {
            if (buddy)
            {
                // Out of the mouth small and drawn long, full size a third of the way; head first, belly down.
                float grown = Mathf.Min(1f, 0.3f + 0.7f * flown / 0.3f);
                _buddy!.Visible = _buddyShown;
                _buddy.Modulate = _molten * _buddyTint;
                _buddy.GlobalTransform = Placed(head, _way.Angle() + Mathf.Pi * 0.5f, _way.Angle(), grown * 1.28f, grown * 0.88f);
            }

            // The air split before it.
            for (int bow = 0; bow < 2; bow++)
            {
                Vector2 nose = head + _way * (1350f - 560f * bow) * u;
                float sweep = (1650f - 450f * bow) * u;
                Color colour = bow == 0 ? _palette.Hot : _palette.Mid;
                float thick = (150f - 40f * bow) * u;
                // Two blades meeting at a point: thick at the nose, drawn out to nothing behind.
                for (int side = -1; side <= 1; side += 2)
                {
                    _flames.Triangle(nose + _way * thick, nose - _way.Rotated(0.45f * side) * sweep, nose - _way * thick * 1.7f, colour);
                }
            }
        }

        // ---- What it meets --------------------------------------------------------------------------------
        bool first = true;
        foreach (Held held in _held.OrderBy(held => held.Along))
        {
            bool last = held.MetAt >= Fire + FlightFor - 0.0001f;
            if (!held.Met && t >= held.MetAt && !last)
            {
                held.Met = true;
                if (first)
                {
                    // The first of them: everything stands still, and the colours round it turn.
                    _halt = FirstHalt;
                    Flip(_from + _way * held.Along, 900f);
                }

                Beat?.Invoke("pierce");
            }

            first = false;
            if (held.Met)
            {
                // Gone clean through: a burst out of its back, and a cut of light left through it.
                Vector2 at = _from + _way * held.Along;
                float age = t - held.MetAt;
                if (age < 0.16f)
                {
                    float grow = MoveCurve.Shape(age / 0.06f, Ease.Out);
                    float thin = 1f - Mathf.Clamp((age - 0.05f) / 0.11f, 0f, 1f);
                    for (int i = 0; i < 7; i++)
                    {
                        float turn = Mathf.Lerp(-0.95f, 0.95f, i / 6f);
                        Vector2 out_ = _way.Rotated(turn);
                        float reach = (i == 3 ? 1000f : 480f + 300f * Hash(i, 51)) * grow * u;
                        Vector2 wide = out_.Orthogonal() * 90f * thin * u;
                        _flames.Triangle(at - wide, at + out_ * reach, at + wide, _palette.Mid);
                        _flames.Triangle(at - wide * 0.5f, at + out_ * reach * 0.7f, at + wide * 0.5f, _palette.Hot);
                    }
                }

                float cut = held.Blown ? 0f : 1f;
                if (cut > 0f)
                {
                    Diamond(_flames, at, _way * 620f * u, across * (34f + 12f * Mathf.Sin(t * 70f)) * u, _palette.Hot);
                }
            }
        }

        // ---- Where it ends --------------------------------------------------------------------------------
        if (!_boomed && flown >= 1f)
        {
            _boomed = true;
            _halt = BoomHalt;
            if (buddy)
            {
                _eaten = true;
                _buddy!.Visible = false;
            }

            Vector2 end = _from + _way * _far;
            Flip(end, Big * 1.5f);
            _blasts.Add(new Blast { At = end, Size = Big, Born = t, Seed = 1, Main = true });
            Beat?.Invoke("boom");
        }

        foreach (Held held in _held)
        {
            if (held.Blown || t < held.BlowsAt || !_boomed)
            {
                continue;
            }

            held.Blown = true;
            bool last = held.MetAt >= Fire + FlightFor - 0.0001f;
            if (!last)
            {
                _blasts.Add(new Blast { At = held.At, Size = Small, Born = t, Seed = 3 + _blasts.Count * 7, Main = false });
                Beat?.Invoke("after");
            }
        }
    }

    private void Flip(Vector2 at, float size)
    {
        _flash = 0f;
        _flashAt = at;
        _flashSize = size;
    }

    /// <summary>One thing going up: darts of fire thrown out from a core that burns away, a ring along the
    /// floor, smoke left hanging, and scrap flung up to come down and bounce.</summary>
    private void Burst(Blast blast, float t, float u)
    {
        float age = t - blast.Born;
        float size = blast.Size * u;
        int seed = blast.Seed;

        // ---- Smoke, under the fire ----------------------------------------------------------------------
        int puffs = blast.Main ? Puffs : 5;
        for (int i = 0; i < puffs; i++)
        {
            float life = (age - 0.05f - 0.02f * i) / (0.55f + 0.35f * Hash(i, seed + 1));
            if (life is <= 0f or >= 1f)
            {
                continue;
            }

            float out_ = 1f - (1f - life) * (1f - life);
            Vector2 at = blast.At + Vector2.FromAngle(Mathf.Tau * Hash(i, seed + 2)) * size * (0.15f + 0.55f * Hash(i, seed + 3)) * out_
                + new Vector2(0f, -0.55f * size * life);
            float big = size * (0.3f + 0.22f * Hash(i, seed + 4)) * Mathf.Min(1f, life * 6f) * (1f - life * life);
            Chunk(_back, at, big, Hash(i, seed + 5) * 6f + life * (Hash(i, seed + 6) - 0.5f) * 2.5f, seed * 31 + i, i % 2 == 0 ? Soot : Ash);
        }

        // ---- The ring along the floor ---------------------------------------------------------------------
        float wave = age / 0.32f;
        if (wave < 1f)
        {
            float out_ = MoveCurve.Shape(wave, Ease.Out);
            _back.Place(new Transform2D(0f, new Vector2(1f, 0.17f), 0f, new Vector2(blast.At.X, _floor)));
            _back.Arc(Vector2.Zero, size * (0.4f + 1.7f * out_), 0f, Mathf.Tau, 28, new Color(Dusty, 0.75f), size * 0.5f * (1f - wave));
            _back.Unplace();
        }

        // ---- The fire --------------------------------------------------------------------------------------
        if (age < 0.5f)
        {
            // Big from the first frame: everything stands still on that one.
            float grow = 0.62f + 0.38f * MoveCurve.Shape(age / 0.1f, Ease.Out);
            // Black behind the fire, a little past it, so it has a hard edge wherever it is seen against.
            float dark = 1f - Mathf.SmoothStep(0.12f, 0.42f, age);
            for (int i = 0; i < 9; i++)
            {
                Vector2 out_ = Vector2.FromAngle(seed * 0.7f + Mathf.Tau * (i + 0.5f * Hash(i, seed + 41)) / 9f);
                float tip = size * grow * (1.15f + 0.75f * Hash(i, seed + 42)) + size * 0.7f * age;
                Vector2 wide = out_.Orthogonal() * size * 0.2f * dark;
                _back.Triangle(blast.At + out_ * tip * 0.2f - wide, blast.At + out_ * tip, blast.At + out_ * tip * 0.2f + wide, Soot);
            }

            if (blast.Main && age < 0.16f)
            {
                // Run through, and out the far side.
                float gone = age / 0.16f;
                Diamond(_flames, blast.At + _way * size * 0.5f, _way * size * (1.9f + 1.6f * gone), _way.Orthogonal() * size * 0.17f * (1f - gone), _palette.Mid);
                Diamond(_flames, blast.At + _way * size * 0.5f, _way * size * (1.5f + 1.4f * gone), _way.Orthogonal() * size * 0.08f * (1f - gone), _palette.Hot);
            }

            float hollow = Mathf.SmoothStep(0.07f, 0.4f, age); // the core burns away from the middle
            float thin = 1f - Mathf.SmoothStep(0.1f, 0.5f, age);
            for (int coat = 0; coat < 3; coat++)
            {
                Color colour = coat == 0 ? _palette.Deep : coat == 1 ? _palette.Mid : _palette.Hot;
                // The hottest coat is kept small: a burst that is mostly pale reads as bleached.
                float reach = size * (coat == 2 ? 0.42f : 1f - 0.23f * coat) * grow;
                float core = reach * 0.5f * (1f - Mathf.SmoothStep(0.05f, 0.24f + 0.05f * (2 - coat), age));
                float turn = seed * 1.3f + 0.2f * coat;
                for (int i = 0; i < Spikes; i++)
                {
                    float at = turn + Mathf.Tau * (i + 0.5f * Hash(i, seed + 11)) / Spikes;
                    Vector2 out_ = Vector2.FromAngle(at);
                    float tip = reach * (0.62f + 0.62f * Hash(i, seed + 12)) + size * 0.9f * age * (0.5f + Hash(i, seed + 13));
                    float foot = Mathf.Max(core * 0.8f, tip * hollow);
                    Vector2 wide = out_.Orthogonal() * reach * 0.2f * thin;
                    _flames.Triangle(blast.At + out_ * foot - wide, blast.At + out_ * tip, blast.At + out_ * foot + wide, colour);
                }

                if (core > 0f)
                {
                    Star(_flames, blast.At, core * 1.25f, 0.72f, Spikes, turn, seed + coat, colour);
                }
            }

            // Sparks, straight out and gone.
            float fly = age / 0.2f;
            if (fly < 1f)
            {
                for (int i = 0; i < 16; i++)
                {
                    Vector2 out_ = Vector2.FromAngle(Mathf.Tau * Hash(i, seed + 21));
                    float far = size * (0.7f + 1.5f * Hash(i, seed + 22)) * MoveCurve.Shape(fly, Ease.Out);
                    _flames.Line(blast.At + out_ * far, blast.At + out_ * (far + size * 0.4f * (1f - fly)), i % 3 == 0 ? _palette.Mid : _palette.Hot,
                        size * 0.035f * (1f - fly));
                }
            }
        }

        // ---- Scrap -----------------------------------------------------------------------------------------
        // Flung up in a fan, falls, bounces once, lies there a moment. The companion's head goes highest.
        int scraps = blast.Main ? Scraps : 5;
        float gravity = 15000f * u;
        for (int i = 0; i < scraps; i++)
        {
            bool isHead = blast.Main && i == 0;
            float life = age / (isHead ? BlastFor : 0.8f + 0.4f * Hash(i, seed + 31));
            if (age < 0.03f || life >= 1f)
            {
                continue;
            }

            float turn = Mathf.Lerp(-2.7f, -0.44f, Hash(i, seed + 32));
            float speed = (isHead ? 5600f : 2600f + 4200f * Hash(i, seed + 33)) * u;
            Vector2 velocity = isHead ? new Vector2(-_way.X * 1500f * u, -speed) : Vector2.FromAngle(turn) * speed;
            float fall = Mathf.Max(_floor - blast.At.Y, 1f);
            float lands = (-velocity.Y + Mathf.Sqrt(velocity.Y * velocity.Y + 2f * gravity * fall)) / gravity;
            Vector2 at;
            if (age <= lands)
            {
                at = blast.At + velocity * age + new Vector2(0f, 0.5f * gravity * age * age);
            }
            else
            {
                float again = age - lands;
                float up = -0.36f * (velocity.Y + gravity * lands);
                float y = _floor + up * again + 0.5f * gravity * again * again;
                at = new Vector2(blast.At.X + velocity.X * lands + velocity.X * 0.45f * Mathf.Min(again, -2f * up / gravity + 0.12f), Mathf.Min(y, _floor));
            }

            float spin = (Hash(i, seed + 34) - 0.5f) * 30f * Mathf.Min(age, lands + 0.25f) + Hash(i, seed + 35) * 6f;
            float big = (isHead ? 300f : 80f + 110f * Hash(i, seed + 36)) * u * (1f - Mathf.SmoothStep(0.8f, 1f, life));
            // Glowing as it leaves, iron by the time it lands.
            Color colour = _palette.Mid.Lerp(isHead ? Rust : Iron, Mathf.SmoothStep(0.05f, 0.45f, age));
            if (isHead)
            {
                Anvil(_flames, at, big, spin, colour, _palette.Hot.Lerp(_palette.Deep, Mathf.SmoothStep(0.3f, 0.9f, age)));
            }
            else if (i % 3 == 0)
            {
                Cog(_flames, at, big, spin, colour);
            }
            else if (i % 3 == 1)
            {
                Vector2 along = Vector2.FromAngle(spin) * big * 1.2f;
                _flames.Line(at - along, at + along, colour, big * 0.36f);
                Diamond(_flames, at + along, along.Normalized() * big * 0.5f, along.Orthogonal().Normalized() * big * 0.5f, colour);
            }
            else
            {
                Chunk(_flames, at, big, spin, seed * 17 + i, colour);
            }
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

    /// <summary>A lump with seven very uneven corners: a clod of smoke, a bit of plate.</summary>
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

        // From the middle, as the corners are uneven enough for it to be dented.
        for (int i = 0; i < 7; i++)
        {
            to.Triangle(at, _gon[i], _gon[(i + 1) % 7], colour);
        }
    }

    /// <summary>A cogwheel: eight square teeth round a wheel with a hole in it.</summary>
    private void Cog(ShapeBatch to, Vector2 at, float radius, float turn, Color colour)
    {
        if (radius <= 0f)
        {
            return;
        }

        const int Teeth = 8;
        float step = Mathf.Tau / Teeth;
        for (int i = 0; i < Teeth; i++)
        {
            float mid = turn + step * i;
            Vector2 a = at + Vector2.FromAngle(mid - step * 0.5f) * radius * 0.76f;
            Vector2 b = at + Vector2.FromAngle(mid + step * 0.5f) * radius * 0.76f;
            to.Triangle(at, a, b, colour);
            Vector2 out_ = Vector2.FromAngle(mid);
            Vector2 wide = out_.Orthogonal() * radius * 0.17f;
            Vector2 foot = at + out_ * radius * 0.66f;
            to.Quad(foot - wide, foot + out_ * radius * 0.4f - wide, foot + out_ * radius * 0.4f + wide, foot + wide, colour);
        }

        Ring(to, at, radius * 0.2f, 6, turn, radius * 0.16f, Soot);
    }

    /// <summary>The companion's head: an anvil, its horn, three slits.</summary>
    private static void Anvil(ShapeBatch to, Vector2 at, float size, float turn, Color colour, Color slits)
    {
        if (size <= 0f)
        {
            return;
        }

        to.Place(new Transform2D(turn, new Vector2(size, size), 0f, at));
        // The block, the waist, the foot.
        to.Quad(new Vector2(-0.9f, -0.42f), new Vector2(0.55f, -0.42f), new Vector2(0.55f, 0.08f), new Vector2(-0.9f, 0.08f), colour);
        to.Quad(new Vector2(-0.52f, 0.08f), new Vector2(0.22f, 0.08f), new Vector2(0.12f, 0.3f), new Vector2(-0.42f, 0.3f), colour);
        to.Quad(new Vector2(-0.68f, 0.3f), new Vector2(0.38f, 0.3f), new Vector2(0.44f, 0.5f), new Vector2(-0.74f, 0.5f), colour);
        // The horn.
        to.Triangle(new Vector2(0.55f, -0.42f), new Vector2(1.6f, -0.3f), new Vector2(0.55f, 0.04f), colour);
        for (int i = 0; i < 3; i++)
        {
            float x = -0.62f + 0.24f * i;
            to.Quad(new Vector2(x, -0.3f), new Vector2(x + 0.1f, -0.3f), new Vector2(x + 0.1f, -0.04f), new Vector2(x, -0.04f), slits);
        }

        to.Unplace();
    }
}
