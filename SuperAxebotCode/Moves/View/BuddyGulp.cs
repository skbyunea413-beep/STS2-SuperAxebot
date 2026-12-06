using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 동료 흡입 (working name): the Axebot throws its arms wide, the belly grate bangs open, and the furnace
/// draws breath. The companion in front of it is dragged backward across the floor, digging its heels in and
/// scrabbling to get away, is hauled off its feet and up to the furnace mouth feet first, and there comes
/// apart: part after part tears off it, goes red hot, runs like wax and is gone down the hole, the head last.
/// The grate slams, the Axebot swallows, lets out a puff of smoke, and rubs its belly.
///
/// The companion is somebody else's picture, moved as a whole (its place and lean) and, if it is an Axebot,
/// by its bones too (legs running, arms reaching). If it is a Spine sprite it really comes apart
/// (<see cref="SpineParts"/>); anything else goes down in one piece.
///
/// At the end the companion is left hidden; whoever played the move decides what became of it
/// (<see cref="Rebuild"/> puts it back).
/// </summary>
public sealed class BuddyGulp : IAxebotMove
{
    /// <summary>Seconds from the start until the last of the companion is down the furnace.</summary>
    public const float SwallowTime = Gone;

    /// <summary>Seconds until the Axebot is back in its idle stance.</summary>
    public const float Length = End;

    // The beats, in seconds. Cut down from 4.9 s to 3, the companion gone at 1.7 s instead of 2.8 (the
    // user, 2026-12-05: "동료 빨아들이는것도 상당히 길어"): one tug and one clawing back instead of two, the
    // parts off it quicker, the belly rubbed half as long.
    private const float CurlIn = 0.15f; // curled in, about to throw the arms wide
    private const float Open = 0.22f; // the grate bangs open
    private const float Suck = 0.3f; // the furnace draws: the companion feels it
    private const float Drag = 0.4f; // it is being dragged, and fights it
    private const float Lift = 0.85f; // its feet leave the floor
    private const float Rip = 1.05f; // it hangs at the mouth: the first part comes off
    private const float BodyRip = 1.36f; // ...the last but one (the body)
    private const float LastRip = 1.5f; // ...and the head, which held out longest
    private const float Flight = 0.2f; // a part, from the companion into the furnace
    private const float Gone = LastRip + Flight;
    private const float Slam = Gone + 0.08f; // the grate is shut
    private const float Gulp = Slam + 0.1f; // down it goes
    private const float Burp = Gulp + 0.2f;
    private const float Rub = Burp + 0.12f; // the belly, rubbed
    private const float RubEnd = Rub + 0.55f;
    private const float End = RubEnd + 0.25f;

    /// <summary>How far over the companion is tipped when it hangs at the mouth, feet first, in degrees.</summary>
    private const float Hung = 80f;

    private const int Streaks = 16;

    private static readonly StringName BeforePose = "before_world_transforms_change";
    private static readonly Color Unseen = new(1f, 1f, 1f, 0f);
    private static readonly Color Dusty = new(0.84f, 0.78f, 0.7f);

    // ---- The Axebot ------------------------------------------------------------------------------------
    // Offsets from the idle loop. Curl in (to Open), fling the arms wide and the belly out (Suck), hold against
    // the draught, take the jolt of the grate (Slam), swallow (Gulp), tip the head back for the puff of smoke
    // (Burp), and stand easy while the axe hand goes round and round on the belly.

    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Body =
    [
        ("cog", BonePuppet.Channel.Y, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, -140f, Ease.Out), new Key(Open, -150f, Ease.Linear),
            new Key(Open + 0.1f, 95f, Ease.Out), new Key(Open + 0.3f, 70f), new Key(Gone, 60f),
            new Key(Slam, 10f, Ease.In), new Key(Gulp, -110f, Ease.Out), new Key(Gulp + 0.14f, 50f, Ease.Out),
            new Key(Burp, 0f), new Key(Burp + 0.07f, 45f, Ease.Out), new Key(Rub, 0f), new Key(End, 0f))),
        ("cog", BonePuppet.Channel.X, new MoveCurve(
            new Key(0f, 0f), new Key(Open, -40f, Ease.Out), new Key(Open + 0.1f, 70f, Ease.Out), new Key(Gone, 90f),
            new Key(Slam + 0.05f, 140f, Ease.Out), new Key(Gulp + 0.15f, 20f), new Key(Rub, 0f), new Key(End, 0f))),
        ("body", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, 14f, Ease.Out), new Key(Open, 16f, Ease.Linear),
            new Key(Open + 0.1f, -22f, Ease.Back), new Key(Open + 0.3f, -18f), new Key(Gone, -16f),
            new Key(Slam + 0.04f, 6f, Ease.Out), new Key(Gulp, 10f), new Key(Gulp + 0.16f, -8f, Ease.Out),
            new Key(Rub, -5f), new Key(RubEnd, -5f), new Key(End, 0f))),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, 10f, Ease.Out), new Key(Open + 0.02f, 13f, Ease.Linear),
            new Key(Open + 0.13f, -20f, Ease.Back), new Key(Gone, -14f), new Key(Slam + 0.05f, 8f, Ease.Out),
            new Key(Gulp + 0.02f, 14f), new Key(Gulp + 0.2f, -14f, Ease.Out), new Key(Burp + 0.08f, -22f, Ease.Out),
            new Key(Rub + 0.12f, -11f), new Key(RubEnd, -11f), new Key(End, 0f))),
        // The axe arm, nearest the viewer: swept down past the belly and thrown up behind, out of the way.
        ("arm_upper_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, -18f, Ease.Out), new Key(Open, -21f, Ease.Linear),
            new Key(Open + 0.1f, 204f, Ease.Out), new Key(Open + 0.3f, 194f), new Key(Gone, 188f),
            new Key(Slam + 0.16f, 60f, Ease.In), new Key(Rub, 0f, Ease.Out), new Key(End, 0f))),
        ("arm_lower_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, -30f, Ease.Out), new Key(Open + 0.01f, -34f, Ease.Linear),
            new Key(Open + 0.14f, 52f, Ease.Back), new Key(Gone, 40f), new Key(Slam + 0.2f, 26f), new Key(Rub, 0f),
            new Key(End, 0f))),
        ("axe", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(Open + 0.01f, 0f), new Key(Open + 0.17f, 34f, Ease.Back), new Key(Gone, 26f), new Key(Rub, 0f),
            new Key(End, 0f))),
        // The hammer arm, on the far side: thrown forward and up.
        ("arm_upper_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, -14f, Ease.Out), new Key(Open, -16f, Ease.Linear),
            new Key(Open + 0.1f, -58f, Ease.Out), new Key(Gone, -48f), new Key(Slam + 0.2f, -14f), new Key(Rub, 0f),
            new Key(End, 0f))),
        ("arm_lower_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(CurlIn, -25f, Ease.Out), new Key(Open + 0.01f, -28f, Ease.Linear),
            new Key(Open + 0.14f, 66f, Ease.Back), new Key(Gone, 54f), new Key(Slam + 0.22f, 18f), new Key(Rub, 0f),
            new Key(End, 0f)))
    ];

    /// <summary>The grate: bangs open, stands open, slams.</summary>
    private static readonly MoveCurve Door = new(
        new Key(Open - 0.04f, 0f), new Key(Open + 0.06f, 1f, Ease.Back), new Key(Gone + 0.02f, 0.96f),
        new Key(Slam, 0f, Ease.In));

    /// <summary>How white the furnace burns.</summary>
    private static readonly MoveCurve Furnace = new(
        new Key(0f, 0.35f), new Key(Open, 0.8f, Ease.In), new Key(Open + 0.1f, 1.15f, Ease.Out), new Key(Gone, 1.2f),
        new Key(Slam, 0.6f), new Key(End, 0.3f));

    // ---- The companion ---------------------------------------------------------------------------------

    /// <summary>How much of the way to the furnace mouth it has been dragged: yanked, claws a little of it
    /// back, and then it is off its feet.</summary>
    private static readonly MoveCurve Slide = new(
        new Key(Drag, 0f), new Key(Drag + 0.14f, 0.34f, Ease.In), new Key(Drag + 0.3f, 0.24f, Ease.Out),
        new Key(Lift, 0.6f, Ease.In), new Key(Rip, 1f));

    /// <summary>How far it leans away from the furnace, heels dug in, in degrees.</summary>
    private static readonly MoveCurve Lean = new(
        new Key(Drag, 0f), new Key(Drag + 0.12f, 26f, Ease.Out), new Key(Drag + 0.3f, 16f),
        new Key(Lift, 36f, Ease.Out), new Key(Rip, Hung));

    /// <summary>How far off the floor: 1 is hanging at the mouth.</summary>
    private static readonly MoveCurve Rise = new(new Key(Lift, 0f), new Key(Rip, 1f, Ease.Out));

    private static readonly string[] BuddyBones =
    [
        "cog", "body", "head", "arm_upper_l", "arm_lower_l", "arm_upper_r", "arm_lower_r", "leg_upper_l", "leg_lower_l",
        "leg_upper_r", "leg_lower_r"
    ];

    private sealed class Piece
    {
        public required SpineParts.Part Part;
        public float RipAt;
        public bool Ripped;
        public bool Done;
        public Transform2D Held; // the companion's place when the part came off
        public Vector2 From; // where the part was then, on screen
        public float Spin;
        public float Curl;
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

    private readonly Node2D _fx = new();
    private readonly Node2D _wind = new();
    private readonly CpuParticles2D _dust;
    private readonly CpuParticles2D[] _splash = new CpuParticles2D[3];
    private readonly CpuParticles2D[] _tear = new CpuParticles2D[4];
    private readonly CpuParticles2D _smoke;
    private readonly RandomNumberGenerator _random = new();
    private readonly float[] _streakAngle = new float[Streaks];
    private readonly float[] _streakRate = new float[Streaks];
    private readonly float[] _streakPhase = new float[Streaks];
    private readonly float[] _streakWidth = new float[Streaks];
    private readonly float[] _streakCurl = new float[Streaks];
    private readonly Vector2[] _spine = new Vector2[5];
    private readonly Vector2[] _strip = new Vector2[9];

    private FurnacePalette _palette = FurnacePalette.From(FurnacePalette.FactoryGlow);
    private Color _molten = Colors.White;

    private float _clock = -1f;
    private float _time;
    private float _last;
    private float _unit = 0.15f; // one rig unit of the Axebot, in screen pixels
    private float _away = 1f; // which side of the furnace the companion is on, on screen: 1 right, -1 left
    private float _fedAt = -10f; // when the furnace last got something
    private float _suck; // how hard it draws: 0 none
    private Vector2 _mouth; // in the sprite's own space
    private Vector2 _prey; // the middle of the companion, the same
    private int _nextSplash;
    private int _nextTear;

    private Node2D? _buddy;
    private Transform2D _buddyHome;
    private bool _buddyShown;
    private Color _buddyTint = Colors.White;
    private Vector2 _centre; // the middle of the companion as it stood, on screen
    private float _height; // from its feet to its middle, on screen
    private bool _eaten; // some of it is down the furnace: it stays out of sight
    private bool _whole; // it goes down in one piece
    private SpineParts? _parts;
    private BonePuppet? _buddyPuppet;
    private Callable _hook;
    private readonly Dictionary<SpineParts.Part, BonePuppet> _partPuppets = [];
    private readonly List<Piece> _pieces = [];

    /// <summary>The beats of the move as they pass: "open" (the grate), "suck", "tug" (the companion yanked
    /// back), "lift" (off its feet), "rip" (a part tears off), "in" (a part is down the furnace), "slam" (the
    /// grate), "gulp", "burp", "rub", "end".</summary>
    public event Action<string>? Beat;

    public bool Playing => _clock >= 0f;

    public BuddyGulp(Node2D sprite, BonePuppet puppet, FurnaceHatch hatch, MoveArt art)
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

        // The draught: always the same streaks, so the move looks the same every time.
        RandomNumberGenerator dice = new() { Seed = 11 };
        for (int i = 0; i < Streaks; i++)
        {
            _streakAngle[i] = Mathf.Lerp(-0.62f, 0.62f, (i + dice.Randf()) / Streaks);
            _streakRate[i] = dice.RandfRange(1.5f, 2.5f);
            _streakPhase[i] = dice.Randf();
            _streakWidth[i] = dice.RandfRange(60f, 110f);
            _streakCurl[i] = dice.RandfRange(-0.45f, 0.45f);
        }

        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _fx.Visible = false;
        sprite.AddChild(_fx);
        _wind.Connect(CanvasItem.SignalName.Draw, Callable.From(DrawWind));
        _fx.AddChild(_wind);

        // Kicked up by its heels, and drawn off toward the furnace.
        _dust = new CpuParticles2D
        {
            Emitting = false, Amount = 22, Lifetime = 0.5f, LocalCoords = true, Texture = art.Soft,
            Direction = Vector2.Up, Spread = 70f, InitialVelocityMin = 300f, InitialVelocityMax = 1500f,
            DampingMin = 1500f, DampingMax = 1500f, ScaleAmountMin = 1.2f, ScaleAmountMax = 2.8f,
            ScaleAmountCurve = MoveKit.Shape((0f, 0.4f), (0.4f, 1f), (1f, 0.7f)),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.25f, 1f],
                Colors = [new Color(Dusty, 0f), new Color(Dusty, 0.4f), new Color(Dusty, 0f)]
            }
        };
        _fx.AddChild(_dust);

        // What spits back out of the furnace when something goes into it.
        for (int i = 0; i < _splash.Length; i++)
        {
            _splash[i] = new CpuParticles2D
            {
                Emitting = false, OneShot = true, Explosiveness = 0.95f, Amount = 7, Lifetime = 0.5f, LocalCoords = true,
                Texture = art.Drop, ParticleFlagAlignY = true, Spread = 55f, Gravity = new Vector2(0f, 9000f),
                InitialVelocityMin = 1200f, InitialVelocityMax = 3800f, DampingMin = 800f, DampingMax = 800f,
                ScaleAmountMin = 1.1f, ScaleAmountMax = 2.4f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (0.7f, 0.8f), (1f, 0f))
            };
            _fx.AddChild(_splash[i]);
        }

        // Where a part tears off.
        for (int i = 0; i < _tear.Length; i++)
        {
            _tear[i] = new CpuParticles2D
            {
                Emitting = false, OneShot = true, Explosiveness = 1f, Amount = 8, Lifetime = 0.22f, LocalCoords = true,
                Texture = art.Streak, ParticleFlagAlignY = true, Spread = 180f, Gravity = new Vector2(0f, 4000f),
                InitialVelocityMin = 1500f, InitialVelocityMax = 5200f, DampingMin = 7000f, DampingMax = 7000f,
                ScaleAmountMin = 1.4f, ScaleAmountMax = 2.6f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0f)), Material = add
            };
            _fx.AddChild(_tear[i]);
        }

        _smoke = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Explosiveness = 0.8f, Amount = 12, Lifetime = 1f, LocalCoords = true,
            Texture = art.Soft, Direction = new Vector2(-0.5f, -1f), Spread = 28f, InitialVelocityMin = 500f,
            InitialVelocityMax = 1500f, DampingMin = 1300f, DampingMax = 1300f, Gravity = new Vector2(0f, -500f),
            ScaleAmountMin = 2.2f, ScaleAmountMax = 4.4f, ScaleAmountCurve = MoveKit.Shape((0f, 0.4f), (0.3f, 0.85f), (1f, 1.2f)),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.15f, 1f],
                Colors = [new Color(0.52f, 0.5f, 0.5f, 0f), new Color(0.52f, 0.5f, 0.5f, 0.8f), new Color(0.6f, 0.58f, 0.58f, 0f)]
            }
        };
        _fx.AddChild(_smoke);
        SetColours(_palette);
    }

    public void SetColours(FurnacePalette palette)
    {
        _palette = palette;
        // A picture multiplied by this turns the colour of the furnace: red hot and running.
        _molten = new Color(palette.Mid.R * 2.4f, palette.Mid.G * 2.2f, palette.Mid.B * 2f);
        foreach (CpuParticles2D splash in _splash)
        {
            splash.ColorRamp = palette.Cooling();
        }

        foreach (CpuParticles2D tear in _tear)
        {
            tear.ColorRamp = new Gradient { Offsets = [0f, 0.5f, 1f], Colors = [palette.Hot, palette.Mid, new Color(palette.Deep, 0f)] };
        }
    }

    /// <summary>Starts the move from the top.</summary>
    /// <param name="buddy">The companion's picture. Its place, tint and (for a Spine sprite) animation are
    /// taken over for the length of the move; it is left hidden.</param>
    /// <param name="layer">What its parts are drawn on once they come off: something in front of the
    /// Axebot. Null draws them where the companion is drawn.</param>
    /// <param name="groups">For a Spine companion that is not an Axebot: the names of the pictures making up
    /// each part, in the order they go (the last but one is the body, the last the head). Null works the
    /// parts out.</param>
    public void Start(Node2D buddy, Node? layer = null, string[][]? groups = null)
    {
        Stop();
        if (!GodotObject.IsInstanceValid(buddy))
        {
            return;
        }

        _random.Randomize();
        Transform2D home = _sprite.GetGlobalTransform();
        _unit = home.BasisXform(Vector2.Right).Length();
        _buddy = buddy;
        _buddyHome = buddy.GlobalTransform;
        _buddyShown = buddy.Visible;
        _buddyTint = buddy.Modulate;
        _eaten = false;

        string[][] named = groups ?? SpineParts.AxebotFeetFirst;
        Node parent = layer ?? buddy.GetParent() ?? _sprite.GetParent();
        _parts = SpineParts.Of(buddy, parent, named, named.Length - 2, 16, part =>
        {
            if (_partPuppets.TryGetValue(part, out BonePuppet? puppet))
            {
                Flail(puppet);
                puppet.Push();
            }
        });
        _whole = _parts == null || _parts.Parts.Count == 0;
        _centre = _buddyHome * (_parts?.Middle ?? new Vector2(0f, -1300f));
        _height = Mathf.Max((_centre - _buddyHome.Origin).Length(), 1f);
        _away = _centre.X >= (home * _hatch.MouthPosition).X ? 1f : -1f;
        if (_parts != null)
        {
            _buddyPuppet = new BonePuppet(_parts.Skeleton);
            _hook = Callable.From((GodotObject _) => PoseBuddy());
            buddy.Connect(BeforePose, _hook);
            int count = _parts.Parts.Count;
            for (int i = 0; i < count; i++)
            {
                SpineParts.Part part = _parts.Parts[i];
                _partPuppets[part] = new BonePuppet(part.Skeleton);
                _pieces.Add(new Piece
                {
                    Part = part,
                    RipAt = i == count - 1 ? LastRip : Mathf.Lerp(Rip, BodyRip, count < 3 ? 1f : i / (float)(count - 2)),
                    Spin = _random.RandfRange(-1.3f, 1.3f),
                    Curl = _random.RandfRange(-1f, 1f)
                });
            }
        }

        _hatch.Engage(true);
        _clock = 0f;
        _time = 0f;
        _last = -1f;
        _fedAt = -10f;
        _suck = 0f;
        _fx.Visible = true;
    }

    /// <summary>Shows again the companion the last play left hidden.</summary>
    public void Rebuild()
    {
        if (_buddy != null && GodotObject.IsInstanceValid(_buddy))
        {
            _buddy.Visible = true;
        }
    }

    public void Stop()
    {
        if (!Playing)
        {
            return;
        }

        _clock = -1f;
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

            // As it was; if any of it is down the furnace it stays out of sight.
            _buddy.GlobalTransform = _buddyHome;
            _buddy.Modulate = _buddyTint;
            _buddy.Visible = _buddyShown && !_eaten;
        }

        _parts?.Release();
        _parts = null;
        _buddyPuppet = null;
        _partPuppets.Clear();
        _pieces.Clear();
        _fx.Visible = false;
        _dust.Emitting = false;
        _smoke.Emitting = false;
        foreach (CpuParticles2D particles in _splash.Concat(_tear))
        {
            particles.Emitting = false;
        }
    }

    private bool Crossed(float moment) => _last < moment && _time >= moment;

    // ---- The Axebot's body ------------------------------------------------------------------------------

    public void Pose(float delta)
    {
        if (!Playing)
        {
            return;
        }

        _last = _time;
        _clock += delta;
        _time = _clock;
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

        // Braced against its own draught: everything shakes.
        _suck = MoveKit.Window(t, Suck, Gone + 0.05f, 0.15f, 0.12f);
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 97f) * 8f * _suck);
        _puppet.Add(_torso, BonePuppet.Channel.Rotation, Mathf.Sin(t * 83f + 1f) * 0.8f * _suck);
        _puppet.Add(_armR, BonePuppet.Channel.Rotation, Mathf.Sin(t * 47f) * 3f * _suck);
        _puppet.Add(_forearmR, BonePuppet.Channel.Rotation, Mathf.Sin(t * 53f + 1f) * 4f * _suck);
        _puppet.Add(_armL, BonePuppet.Channel.Rotation, Mathf.Sin(t * 44f + 2f) * 2.5f * _suck);
        _puppet.Add(_forearmL, BonePuppet.Channel.Rotation, Mathf.Sin(t * 57f) * 4f * _suck);

        // Each thing that goes down it is felt.
        float fed = Mathf.Exp(-(t - _fedAt) * 14f);
        _puppet.Add(_cog, BonePuppet.Channel.X, 34f * fed);
        _puppet.Add(_torso, BonePuppet.Channel.Rotation, -2.5f * fed);

        // The belly rubbed: the axe hand goes round on it. Its two arm bones are turned by just what moves
        // the hand that far, worked out for the stance it idles in.
        float rub = MoveKit.Window(t, Rub, RubEnd, 0.18f, 0.22f);
        if (rub > 0f)
        {
            float round = (t - Rub) * Mathf.Tau * 2.6f;
            float across = 150f * Mathf.Cos(round) * rub;
            float up = 125f * Mathf.Sin(round) * rub;
            _puppet.Add(_armR, BonePuppet.Channel.Rotation, 0.105f * across - 0.012f * up);
            _puppet.Add(_forearmR, BonePuppet.Channel.Rotation, -0.218f * across - 0.119f * up);
            // And the rest of it sways along, well pleased.
            _puppet.Add(_torso, BonePuppet.Channel.Rotation, 4.5f * Mathf.Sin(round) * rub);
            _puppet.Add(_head, BonePuppet.Channel.Rotation, 6f * Mathf.Sin(round - 0.6f) * rub);
            _puppet.Add(_cog, BonePuppet.Channel.Y, 22f * Mathf.Sin(round * 2f) * rub);
            _puppet.Add(_cog, BonePuppet.Channel.X, 26f * Mathf.Cos(round) * rub);
            _puppet.Add(_armL, BonePuppet.Channel.Rotation, 5f * Mathf.Sin(round + 1f) * rub);
        }

        _hatch.SetOpen(Door.At(t));
        _hatch.SetFire(Furnace.At(t) + 0.5f * fed, t);

        foreach ((float at, string beat) in new[]
                 {
                     (Open, "open"), (Suck, "suck"), (Drag + 0.05f, "tug"), (Drag + 0.32f, "tug"), (Lift, "lift"),
                     (Slam, "slam"), (Gulp, "gulp"), (Burp, "burp"), (Rub, "rub")
                 })
        {
            if (Crossed(at))
            {
                Beat?.Invoke(beat);
            }
        }
    }

    // ---- The companion's body --------------------------------------------------------------------------

    /// <summary>Each frame, on the companion itself once its animation has posed it.</summary>
    private void PoseBuddy()
    {
        if (!Playing || _buddyPuppet == null || _parts == null)
        {
            return;
        }

        Flail(_buddyPuppet);
        _buddyPuppet.Push();
        // Its shadow stays on the floor: once it is off it, there is none.
        _parts.Push(1f - Rise.At(_time));
    }

    /// <summary>An Axebot fighting the draught: legs running, arms reaching for anything ahead of it, head
    /// thrown back. The same on the companion and on every copy of it, so a part that comes off is in the
    /// pose it was in. A rig without these bones is left as it is.</summary>
    private void Flail(BonePuppet puppet)
    {
        float t = _time;
        float fear = MoveKit.Window(t, Suck, Gone, 0.12f, 0.05f);
        float air = Mathf.Clamp((t - Lift) / 0.3f, 0f, 1f);
        float run = t * (22f + 9f * air);
        float kick = (24f + 14f * air) * Mathf.Clamp((t - Drag + 0.1f) / 0.15f, 0f, 1f) * fear;
        float startled = Mathf.Sin(Mathf.Pi * Mathf.Clamp((t - Suck) / 0.2f, 0f, 1f));
        float[] values =
        [
            130f * startled, // cog, up
            (8f + 3f * Mathf.Sin(run * 0.5f)) * fear,
            (-12f + 4f * Mathf.Sin(t * 61f)) * fear,
            (-50f + 20f * Mathf.Sin(run * 0.8f + 1f)) * fear,
            (55f + 14f * Mathf.Sin(run * 0.9f)) * fear,
            (-49f + 20f * Mathf.Sin(run * 0.8f + 2.6f)) * fear,
            (48f + 14f * Mathf.Sin(run * 0.9f + 1.5f)) * fear,
            Mathf.Sin(run) * kick,
            Mathf.Sin(run - 1.2f) * kick * 0.8f,
            -Mathf.Sin(run) * kick,
            -Mathf.Sin(run - 1.2f) * kick * 0.8f
        ];
        for (int i = 0; i < BuddyBones.Length; i++)
        {
            puppet.Set(puppet.Bone(BuddyBones[i]), i == 0 ? BonePuppet.Channel.Y : BonePuppet.Channel.Rotation, values[i]);
        }
    }

    // ---- Everything else --------------------------------------------------------------------------------

    public void Draw()
    {
        if (!Playing || _buddy == null || !GodotObject.IsInstanceValid(_buddy))
        {
            return;
        }

        float t = _time;
        Transform2D sprite = _sprite.GetGlobalTransform();
        Transform2D toSprite = sprite.AffineInverse();
        _mouth = _hatch.MouthPosition;
        Vector2 mouth = sprite * _mouth;

        // ---- Where the companion is ---------------------------------------------------------------------
        // Hanging at the mouth it is tipped right over, feet first, its feet just short of the hole.
        float hung = Mathf.DegToRad(Hung);
        Vector2 hang = mouth + new Vector2(_away * Mathf.Sin(hung), -Mathf.Cos(hung)) * _height * 1.3f;
        if ((_centre.X - hang.X) * _away < 0f)
        {
            // It stood nearer than that: it is not pushed away first.
            hang.X = _centre.X;
        }

        float lean = Mathf.DegToRad(Lean.At(t));
        float strain = Mathf.Clamp((t - Lift) / 0.3f, 0f, 1f);
        // Leaning about its middle with its heels on the floor: the middle comes down a little, less what
        // the foot on the far side would otherwise go through the floor by.
        float floor = _centre.Y + _height * (1f - Mathf.Cos(lean) - 0.5f * Mathf.Sin(lean));
        Vector2 centre = new(Mathf.Lerp(_centre.X, hang.X, Slide.At(t)), Mathf.Lerp(floor, hang.Y, Rise.At(t)));
        // The start it gives when the draught first takes it.
        centre.Y -= 110f * _unit * Mathf.Sin(Mathf.Pi * Mathf.Clamp((t - Suck) / 0.18f, 0f, 1f));
        // Hanging there it strains to get away, and is shaken like a rag.
        centre += new Vector2(_away * (40f + 30f * Mathf.Sin(t * 13f)), 16f * Mathf.Sin(t * 47f)) * _unit * strain;
        float angle = _away * (lean + Mathf.DegToRad(2.5f * Mathf.Sin(t * 53f)) * Mathf.Clamp((t - Drag) / 0.2f, 0f, 1f));
        Transform2D place = new Transform2D(angle, centre) * new Transform2D(0f, -_centre) * _buddyHome;
        _prey = toSprite * centre;

        if (_whole)
        {
            // Nothing to take apart: stretched thin, red hot, and down in one.
            float gone = Mathf.Clamp((t - BodyRip) / (Gone - BodyRip), 0f, 1f);
            if (gone > 0f)
            {
                _eaten = true;
                place = Swallowed(place, centre, mouth, gone, 0f, 0f);
                _buddy.Modulate = _buddyTint.Lerp(_molten * _buddyTint, Mathf.Min(1f, gone * 1.6f));
                if (Crossed(Gone))
                {
                    _buddy.Visible = false;
                    Feed();
                }
            }

            _buddy.GlobalTransform = place;
        }
        else
        {
            _buddy.GlobalTransform = place;
            // The heat of the furnace on it as it hangs there.
            _buddy.Modulate = _buddyTint.Lerp(_molten * _buddyTint, 0.18f * Rise.At(t));
            bool left = false;
            foreach (Piece piece in _pieces)
            {
                Node2D node = piece.Part.Node;
                if (!piece.Ripped)
                {
                    left = true;
                    node.GlobalTransform = place;
                    if (t < piece.RipAt || _parts == null)
                    {
                        continue;
                    }

                    piece.Ripped = true;
                    piece.Held = place;
                    piece.From = place * _parts.Where(piece.Part);
                    _parts.Hide(piece.Part);
                    _eaten = true;
                    Tear(toSprite * piece.From);
                    Beat?.Invoke("rip");
                }

                if (piece.Done)
                {
                    continue;
                }

                float gone = (t - piece.RipAt) / Flight;
                if (gone >= 1f)
                {
                    piece.Done = true;
                    node.Modulate = Unseen;
                    Feed();
                    continue;
                }

                node.GlobalTransform = Swallowed(piece.Held, piece.From, mouth, gone, piece.Spin, piece.Curl);
                node.Modulate = _buddy.Modulate.Lerp(_molten * _buddyTint, Mathf.Min(1f, gone * 1.7f));
            }

            if (!left && _buddy.Visible)
            {
                _buddy.Visible = false;
            }
        }

        // ---- The draught, the dust, the smoke -----------------------------------------------------------
        _wind.Visible = _suck > 0f;
        if (_suck > 0f)
        {
            _wind.QueueRedraw();
        }

        Vector2 feet = toSprite * place.Origin;
        _dust.Position = feet;
        _dust.Gravity = (_mouth - feet).Normalized() * 7000f + new Vector2(0f, -1500f);
        _dust.Emitting = t >= Drag && t < Lift + 0.08f;

        if (Crossed(Burp))
        {
            // Out of its face, with the head tipped back.
            _smoke.Position = _puppet.Where(_head) + new Vector2(-420f, -160f);
            _smoke.Restart();
            _smoke.Emitting = true;
        }
    }

    /// <summary>Where something on its way down the furnace is: drawn out long toward the mouth, thinner and
    /// smaller all the way, faster and faster.</summary>
    /// <param name="held">Its place when it let go.</param>
    /// <param name="from">The spot on it that makes for the mouth, on screen, when it let go.</param>
    /// <param name="gone">How much of the way: 0 to 1.</param>
    private Transform2D Swallowed(Transform2D held, Vector2 from, Vector2 mouth, float gone, float spin, float curl)
    {
        Vector2 way = mouth - from;
        float heading = way.Angle();
        float along = Mathf.Pow(gone, 2.4f);
        Vector2 at = from + way * along + way.Orthogonal().Normalized() * curl * 150f * _unit * Mathf.Sin(Mathf.Pi * gone);
        float size = Mathf.Lerp(1f, 0.08f, Mathf.Pow(gone, 1.7f));
        Transform2D stretch = new Transform2D(heading, Vector2.Zero)
            * new Transform2D(0f, new Vector2(size * (1f + 1.1f * gone), size * (1f - 0.4f * gone)), 0f, Vector2.Zero)
            * new Transform2D(-heading, Vector2.Zero);
        return new Transform2D(0f, at) * stretch * new Transform2D(spin * gone, Vector2.Zero) * new Transform2D(0f, -from) * held;
    }

    /// <summary>Something has gone down the furnace: it flares, spits, and the Axebot feels it.</summary>
    private void Feed()
    {
        _fedAt = _time;
        CpuParticles2D splash = _splash[_nextSplash++ % _splash.Length];
        splash.Position = _mouth;
        splash.Direction = (_prey - _mouth).Normalized() + new Vector2(0f, -0.5f);
        splash.Restart();
        splash.Emitting = true;
        Beat?.Invoke("in");
    }

    private void Tear(Vector2 at)
    {
        CpuParticles2D tear = _tear[_nextTear++ % _tear.Length];
        tear.Position = at;
        tear.Restart();
        tear.Emitting = true;
    }

    /// <summary>The draught: streaks of dusty air running in to the furnace mouth from all round the
    /// companion, slow far out and fast at the hole, each a little curled.</summary>
    private void DrawWind()
    {
        if (_suck <= 0f)
        {
            return;
        }

        Vector2 axis = _prey - _mouth;
        float reach = Mathf.Max(axis.Length() + 800f, 2100f);
        float heading = axis.Angle();
        const int cuts = 4;
        for (int i = 0; i < Streaks; i++)
        {
            float head = Mathf.PosMod(_streakPhase[i] + _time * _streakRate[i], 1f);
            if (head < 0.08f)
            {
                continue;
            }

            float tail = Mathf.Max(0f, head - 0.22f);
            for (int k = 0; k <= cuts; k++)
            {
                float at = Mathf.Lerp(tail, head, k / (float)cuts);
                float far = 1f - at * at; // 1 out at the edge, 0 at the hole
                float turn = heading + _streakAngle[i] * (0.3f + 0.7f * far) + _streakCurl[i] * far * far;
                _spine[k] = _mouth + Vector2.Right.Rotated(turn) * reach * far;
            }

            // A point behind, widest two thirds of the way along, blunt in front.
            _strip[0] = _spine[0];
            for (int k = 1; k <= cuts; k++)
            {
                float along = k / (float)cuts;
                float half = _streakWidth[i] * 0.5f * (along < 0.7f ? along / 0.7f : 1f - 0.5f * (along - 0.7f) / 0.3f);
                Vector2 side = (_spine[Mathf.Min(k + 1, cuts)] - _spine[k - 1]).Orthogonal().Normalized() * half;
                _strip[k] = _spine[k] + side;
                _strip[2 * cuts + 1 - k] = _spine[k] - side;
            }

            float near = 1f - (1f - head * head);
            Color colour = Dusty.Lerp(_palette.Mid, near * near * 0.75f);
            float alpha = 0.42f * _suck * Mathf.Sqrt(Mathf.Sin(Mathf.Pi * head));
            _wind.DrawColoredPolygon(_strip, new Color(colour, alpha));
        }
    }
}
