using Godot;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 동료 난타 (working name): the Axebot hops in on its companion and sends it up in pieces with one uppercut.
/// The pieces come down in front of it, and it boxes them out of the air as they come: every punch sends one
/// part at one of the enemies, picked at random, faster and faster, until the biggest piece comes down last
/// and goes with one wound-up blow. Then the Axebot hops home.
///
/// The companion is somebody else's picture. If it is a Spine sprite it really comes apart: for every part a
/// copy of the sprite is made that shows only that part's pictures, standing exactly where the original
/// stands, and at the uppercut the original is hidden and the copies fly. Which pictures make a part is
/// known for an Axebot (the companion is one), given by whoever knows another rig, or else worked out from
/// where the bones are. Anything that is not a Spine sprite (or has fewer parts than there are punches) sheds
/// plain lumps of scrap instead.
///
/// At the end the companion is left hidden; whoever played the move decides what became of it
/// (<see cref="Rebuild"/> puts it back).
/// </summary>
public sealed class BuddyBarrage : IAxebotMove
{
    /// <summary>How many punches when nobody says: one for each part of an Axebot.</summary>
    public const int DefaultBlows = 10;

    public const int MostBlows = 16;

    /// <summary>Seconds from the start to the uppercut that breaks the companion up.</summary>
    public const float UpperTime = Upper;

    /// <summary>Seconds from the start to the first punch of the flurry.</summary>
    public const float FirstPunchTime = Upper + UpperStop + AirTime;

    // The beats, in seconds on the move's own clock (which stands still a moment at the two big blows).
    // Cut down from about 3.3 s to 2.5 for ten blows, the last of them landing at about 1.8 s instead of 2.3
    // (the user, 2026-12-05: "다 치기까지의 시간이 좀 걸리고"): every beat is still there, each given less time.
    private const float HopTime = 0.2f; // in on the companion
    private const float Upper = 0.44f; // the uppercut lands
    private const float UpperStop = 0.1f;
    private const float AirTime = 0.28f; // from the uppercut to the first piece coming down into a punch
    private const float SlowGap = 0.1f; // between the first punches...
    private const float FastGap = 0.06f; // ...and between the later ones
    private const float WindUp = 0.22f; // from the last of the flurry to the last blow of all
    private const float SmashStop = 0.1f;
    private const float Leave = 0.28f; // then it starts for home
    private const float HopHome = 0.3f;
    private const float Settle = 0.18f;

    /// <summary>How hard the pieces are pulled down, in rig units a second each second.</summary>
    private const float Gravity = 13000f;
    private const float Peak = 2100f; // no piece climbs more than this above its way to the fist: the last ones would leave the screen

    /// <summary>How far the Axebot comes forward after the uppercut, to be under the pieces as they come
    /// down: they were thrown up and away from it.</summary>
    private const float Advance = 900f;

    /// <summary>How far behind the middle of the companion the Axebot stands, in rig units.</summary>
    private const float StandOff = 1780f;

    private const float FadeTime = 0.8f; // a part that has bounced off an enemy: this long tumbling, the last third fading

    private const int Hammer = 0;
    private const int Axe = 1;

    /// <summary>How long the uppercut takes from the bottom of the crouch to the companion, in seconds.</summary>
    private const float Swing = 0.11f;

    /// <summary>The axe arm through the uppercut, in seconds from the moment it lands: the upper arm (62 hangs
    /// down and back, -49 is level, less is higher) and the elbow (55 is straight, 0 as bent as it idles). It
    /// lands with the arm nearly straight and low in the companion's middle, and tears on upward from there.</summary>
    private static readonly MoveCurve UppercutArm = new(
        new Key(-0.4f, 20f), new Key(-Swing - 0.02f, 66f, Ease.Out), new Key(-Swing, 66f), new Key(0f, -36f, Ease.Linear),
        new Key(0.11f, -96f, Ease.Out), new Key(0.3f, -88f));

    private static readonly MoveCurve UppercutElbow = new(
        new Key(-0.4f, 0f), new Key(-Swing, 14f, Ease.Out), new Key(0f, 38f, Ease.Linear), new Key(0.11f, -12f, Ease.Out),
        new Key(0.3f, -8f));

    /// <summary>The guard: how far each arm's two bones are turned from the idle pose to hold the elbow back
    /// and the fist level beside the chest, from where a punch goes out in a straight line.</summary>
    private static readonly float[] GuardUpper = [84f, 86f];

    private static readonly float[] GuardLower = [-69f, -80f];

    private static readonly StringName SetColor = "set_color";
    private static readonly StringName BeforePose = "before_world_transforms_change";
    private static readonly StringName[] PaintNames = ["normal_material", "additive_material", "multiply_material", "screen_material"];

    /// <summary>An Axebot's parts, by the names of its pictures, in the order they are punched away.</summary>
    private static readonly string[][] AxebotParts =
    [
        ["hammer"],
        ["axe"],
        ["bottom arm fill", "bottom arm left"],
        ["arm 2"],
        ["bottom leg", "toe 4", "toe 3", "toe 2", "toe 1", "bottom foot"],
        ["arm upper left", "shoulder left"],
        ["top leg", "toe 5", "toe 6", "toe 7", "toe 8", "top foot", "toe 6 top layer", "leg joint"],
        ["top arm 1", "top shoulder", "shoulder joint"],
        ["head", "head grates"],
        ["bod", "tummy grate", "tummy glow", "hinges", "leg cover"]
    ];

    private static readonly Color Unseen = new(1f, 1f, 1f, 0f);
    private static readonly Color Steel = new(0.46f, 0.44f, 0.47f);
    private static readonly Color SteelDark = new(0.24f, 0.22f, 0.26f);

    private sealed class Piece
    {
        public required Node2D Node;
        public GodotObject[]? Slots; // a copy of the companion: all its pictures...
        public bool[]? Mine; // ...and which of them are this part
        public Vector2 Pivot; // where it sits on the companion, on screen
        public Transform2D Rest = Transform2D.Identity; // the node's place while it sits there
        public Color Tint = Colors.White;

        // Up and down again, in the Axebot's space as it stood at home.
        public Vector2 Start;
        public Vector2 Meet; // where the fist finds it
        public Vector2 Launch; // how it leaves the uppercut, in rig units a second: from then on it only falls
        public float Tumble;
        public float Pull; // its weight: the same for all but the pieces longest in the air

        // Away to its enemy.
        public int Enemy;
        public Vector2 Goal;
        public float Left = -1f;
        public Vector2 From;
        public float Turned;
        public float Flight;
        public Vector2 Lob;
        public float Spin;
        public float HitAt = -1f;

        public Vector2 At;
        public Vector2 Speed;
        public float Angle;
        public bool Done;
    }

    private struct Jab
    {
        public float Born;
        public Vector2 From;
        public Vector2 To;
        public float Width;
        public float Strength;
        public float Life;
    }

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly int _cog;
    private readonly int _body;
    private readonly int _head;
    private readonly int[] _upper = new int[2];
    private readonly int[] _lower = new int[2];
    private readonly int _fist;

    private readonly Node2D _fx = new();
    private readonly Node2D _world = new(); // stays put on screen while the Axebot hops about
    private readonly Node2D _behind = new(); // the same, drawn behind the Axebot's own body
    private readonly Node2D? _back;
    private readonly Polygon2D[] _jabNodes = new Polygon2D[26];
    private readonly Jab[] _jabs = new Jab[26];
    private readonly Line2D[] _trails = new Line2D[MostBlows];
    private readonly ImpactFx[] _punchFx = new ImpactFx[5];
    private readonly ImpactFx[] _landFx = new ImpactFx[5];
    private readonly CpuParticles2D[] _bits = new CpuParticles2D[8];
    private readonly ImpactFx _smashFx;
    private readonly ImpactFx _crashFx;
    private readonly Sprite2D _boomRing;
    private readonly Sprite2D _boomFlash;
    private readonly CpuParticles2D _dust;
    private readonly RandomNumberGenerator _random = new();
    private readonly Vector2[] _three = new Vector2[3];
    private readonly Vector2[] _two = new Vector2[2];

    private Color _jabColour = FurnacePalette.FactoryGlow;
    private Color _hot = Colors.White;

    private float _clock = -1f;
    private float _time;
    private float _last;
    private float[] _lands = [];
    private float _smash;
    private float _end;
    private int _homeDepth;
    private bool _burst;
    private int _nextJab;
    private int _nextPunchFx;
    private int _nextLandFx;
    private int _nextBits;
    private float _boomAt = -1f;
    private float _boomSize = 1f;
    private Vector2 _boomWhere;
    private float _bodyTurn;

    private Vector2 _homePosition;
    private Transform2D _homeBasis;
    private Transform2D _homeGlobal;
    private Transform2D _toHome;
    private float _unit = 0.15f; // one rig unit of the Axebot, in screen pixels
    private float _stand;
    private float _ground; // the floor, on screen
    private Vector2 _moved;

    private Node2D? _buddy;
    private Transform2D _buddyHome;
    private bool _buddyShown;
    private GodotObject? _buddyState;
    private float _buddyPace = 1f;
    private Vector2 _centre; // the middle of the companion, on screen

    private readonly List<Piece> _pieces = [];
    private Vector2[] _targets = [];
    private Node2D?[] _victims = [];
    private Transform2D[] _victimHome = [];
    private Vector2[] _nudge = [];

    /// <summary>The beats of the move as they pass: "hop", "crouch", "uppercut" (the companion goes up in
    /// pieces), "guard", "punch" (one for every part of the flurry), "windup", "smash" (the last blow), "hit"
    /// (a part reaching an enemy; see <see cref="Struck"/>), "crash" (the last part reaching its enemy),
    /// "back", "land", "end".</summary>
    public event Action<string>? Beat;

    /// <summary>A part has reached an enemy: which blow it was (0 first), which enemy (its place in the list
    /// given to <see cref="Start"/>), and whether it was the last one.</summary>
    public event Action<int, int, bool>? Struck;

    public bool Playing => _clock >= 0f;

    /// <summary>Seconds since the move started; negative while it is not playing.</summary>
    public float Clock => _clock;

    /// <summary>About when a blow's part reaches its enemy (0 the first), in seconds from the start, for this
    /// many blows: the punch, and a moment for the part to fly. <see cref="Struck"/> says when it really
    /// does.</summary>
    public static float StrikeTimeFor(int index, int blows)
    {
        int count = Math.Clamp(blows, 1, MostBlows);
        return LandAt(Math.Clamp(index, 0, count - 1), count) + UpperStop + 0.18f;
    }

    /// <summary>The enemy each blow's part goes to, in order, once <see cref="Start"/> has been called.</summary>
    public IReadOnlyList<int> Plan => _pieces.Select(piece => piece.Enemy).ToArray();

    /// <summary>Seconds from the start to the last blow, for this many blows.</summary>
    public static float SmashTimeFor(int blows) =>
        LandAt(Math.Clamp(blows, 1, MostBlows) - 1, Math.Clamp(blows, 1, MostBlows)) + UpperStop;

    /// <summary>Seconds until the Axebot is home and in its idle stance again.</summary>
    public static float LengthFor(int blows) => SmashTimeFor(blows) + SmashStop + Leave + HopHome + Settle;

    public BuddyBarrage(Node2D sprite, BonePuppet puppet, MoveArt art)
    {
        _sprite = sprite;
        _puppet = puppet;
        _cog = puppet.Bone("cog");
        _body = puppet.Bone("body");
        _head = puppet.Bone("head");
        _upper[Hammer] = puppet.Bone("arm_upper_l");
        _lower[Hammer] = puppet.Bone("arm_lower_l");
        _upper[Axe] = puppet.Bone("arm_upper_r");
        _fist = puppet.Bone("axe");
        _lower[Axe] = puppet.Bone("arm_lower_r");

        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _fx.Visible = false;
        sprite.AddChild(_fx);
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
        _fx.AddChild(_world);

        for (int i = 0; i < _trails.Length; i++)
        {
            _trails[i] = new Line2D
            {
                Width = 230f, Visible = false, BeginCapMode = Line2D.LineCapMode.None, EndCapMode = Line2D.LineCapMode.Round,
                WidthCurve = MoveKit.Shape((0f, 0f), (1f, 1f))
            };
            _world.AddChild(_trails[i]);
        }

        // The streaks of the fists go behind the body, so that the arm that threw the punch is seen in front
        // of its own streak: they hang under a helper node on the rig's rearmost picture.
        if (ClassDB.ClassExists("SpineSlotNode") && ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is Node2D back)
        {
            back.Set("slot_name", "shadow");
            sprite.AddChild(back);
            back.AddChild(_behind);
            _back = back;
        }
        else
        {
            _fx.AddChild(_behind);
        }

        _behind.Visible = false;
        for (int i = 0; i < _jabNodes.Length; i++)
        {
            _jabNodes[i] = new Polygon2D { Visible = false };
            _behind.AddChild(_jabNodes[i]);
            _jabs[i].Born = -1f;
        }

        for (int i = 0; i < _bits.Length; i++)
        {
            _bits[i] = new CpuParticles2D
            {
                Emitting = false, OneShot = true, Explosiveness = 1f, Amount = 9, Lifetime = 0.5f, LocalCoords = true,
                Texture = art.Lump, Spread = 55f, Gravity = new Vector2(0f, 9000f),
                InitialVelocityMin = 2200f, InitialVelocityMax = 7000f, DampingMin = 2500f, DampingMax = 2500f,
                AngleMin = 0f, AngleMax = 360f, ScaleAmountMin = 0.8f, ScaleAmountMax = 2.1f,
                ColorRamp = new Gradient { Offsets = [0f, 0.7f, 1f], Colors = [Steel, SteelDark, new Color(SteelDark, 0f)] }
            };
            _world.AddChild(_bits[i]);
        }

        for (int i = 0; i < _punchFx.Length; i++)
        {
            _punchFx[i] = new ImpactFx(_world, art);
            _landFx[i] = new ImpactFx(_world, art);
        }

        _boomRing = new Sprite2D { Texture = art.Ring, Material = add, Visible = false };
        _boomFlash = new Sprite2D { Texture = art.Soft, Material = add, Visible = false };
        _world.AddChild(_boomRing);
        _world.AddChild(_boomFlash);
        _smashFx = new ImpactFx(_world, art);
        _crashFx = new ImpactFx(_world, art);
        SetColours(FurnacePalette.From(FurnacePalette.FactoryGlow));
    }

    public void SetColours(FurnacePalette palette)
    {
        _jabColour = palette.Mid;
        _hot = palette.Hot;
        foreach (Line2D trail in _trails)
        {
            trail.DefaultColor = new Color(palette.Mid, 0.75f);
        }

        foreach (ImpactFx impact in _punchFx.Concat(_landFx).Append(_smashFx).Append(_crashFx))
        {
            impact.SetColours(palette);
        }
    }

    /// <summary>Starts the move from the top.</summary>
    /// <param name="buddy">The companion's picture. A Spine sprite comes apart into its parts; anything else
    /// is hidden at the uppercut and lumps of scrap fly in its place.</param>
    /// <param name="targets">Where on each enemy a part lands, in screen (canvas) coordinates.</param>
    /// <param name="victims">The enemies' bodies, in the same order, each knocked a little by what hits it and
    /// put back; null (or a null in the list) leaves them alone.</param>
    /// <param name="plan">The enemy each blow's part goes to, as places in <paramref name="targets"/>: its
    /// length is the number of blows. Null picks <see cref="DefaultBlows"/> at random, evenly.</param>
    /// <param name="layer">What the flying parts are drawn on: something in front of the enemies. Null draws
    /// them where the companion is drawn.</param>
    /// <param name="centre">The middle of the companion on screen, for one that is not a Spine sprite.</param>
    /// <param name="groups">For a Spine companion that is not an Axebot: the names of the pictures making up
    /// each part, in the order they are punched away (the last is the last blow's). Null works the parts out.</param>
    public void Start(Node2D buddy, IReadOnlyList<Vector2> targets, IReadOnlyList<Node2D?>? victims = null,
        IReadOnlyList<int>? plan = null, Node? layer = null, Vector2? centre = null, string[][]? groups = null)
    {
        Stop();
        if (targets.Count == 0 || !GodotObject.IsInstanceValid(buddy))
        {
            return;
        }

        _random.Randomize();
        _homePosition = _sprite.Position;
        _homeBasis = _sprite.Transform;
        _homeGlobal = _sprite.GetGlobalTransform();
        _toHome = _homeGlobal.AffineInverse();
        _unit = _homeGlobal.BasisXform(Vector2.Right).Length();
        _ground = _homeGlobal.Origin.Y;

        int[] order = plan?.Take(MostBlows).Select(enemy => Math.Clamp(enemy, 0, targets.Count - 1)).ToArray() ?? [];
        if (order.Length == 0)
        {
            order = Deal(DefaultBlows, targets.Count);
        }

        int blows = order.Length;
        _targets = targets.ToArray();
        _victims = Enumerable.Range(0, _targets.Length).Select(i => victims != null && i < victims.Count ? victims[i] : null).ToArray();
        _victimHome = _victims.Select(victim => victim?.GlobalTransform ?? Transform2D.Identity).ToArray();
        _nudge = new Vector2[_targets.Length];

        _buddy = buddy;
        _buddyHome = buddy.GlobalTransform;
        _buddyShown = buddy.Visible;
        _centre = centre ?? _buddyHome.Origin + new Vector2(0f, -1300f * _unit);
        Node parent = layer ?? buddy.GetParent() ?? _sprite.GetParent();
        List<Piece> parts = TakeApart(buddy, parent, blows, groups);
        _stand = (_toHome * _centre).X + StandOff;
        _lands = Enumerable.Range(0, blows).Select(i => LandAt(i, blows)).ToArray();
        _smash = _lands[^1];
        _end = _smash + Leave + HopHome + Settle;

        // Scrap for the blows the rig has no part for; the rig's own biggest piece is kept for the last blow.
        int scrap = blows - parts.Count;
        int used = 0;
        int given = 0;
        for (int i = 0; i < blows; i++)
        {
            bool last = i == blows - 1;
            bool lump = parts.Count == 0 || (!last && given < scrap && (used >= parts.Count - 1 || given * blows < scrap * (i + 1)));
            Piece piece = lump ? Scrap(parent) : parts[used++];
            given += lump ? 1 : 0;
            piece.Enemy = order[i];
            float scatter = (last ? 60f : 330f) * _unit;
            piece.Goal = _targets[piece.Enemy] + new Vector2(_random.RandfRange(-scatter, scatter), _random.RandfRange(-scatter, scatter) * 1.4f);

            // Up from where it sat and down to where a fist will be: within reach of the arm whose turn it is.
            float air = _lands[i] - Upper;
            float lift = last ? 0.05f : _random.RandfRange(-0.2f, 0.26f);
            float far = last ? 1400f : _random.RandfRange(1280f, 1480f);
            Vector2 shoulder = _puppet.Where(_upper[ArmOf(i, blows)]) + new Vector2(_stand - Advance, 0f);
            piece.Start = _toHome * piece.Pivot;
            piece.Meet = shoulder + new Vector2(-Mathf.Cos(lift), -Mathf.Sin(lift)) * far;
            // Thrown so that, with nothing but its weight acting on it, it is at the fist when the fist is there.
            piece.Pull = Mathf.Min(Gravity, 8f * Peak / (air * air));
            piece.Launch = (piece.Meet - piece.Start) / air - new Vector2(0f, piece.Pull * air * 0.5f);
            piece.Tumble = (_random.Randf() < 0.5f ? -1f : 1f) * _random.RandfRange(2.5f, 6f) * (last ? 0.5f : 1f);
            _pieces.Add(piece);
        }

        // In front of the pieces, so the arm that breaks the companion up is seen doing it.
        _homeDepth = _sprite.ZIndex;
        _sprite.ZIndex = _homeDepth + 1;
        _moved = Vector2.Zero;
        _clock = 0f;
        _time = 0f;
        _last = -1f;
        _burst = false;
        _boomAt = -1f;
        _fx.Visible = true;
        _behind.Visible = true;
        _world.Position = Vector2.Zero;
        for (int i = 0; i < _jabs.Length; i++)
        {
            _jabs[i].Born = -1f;
        }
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
        _sprite.Position = _homePosition;
        _sprite.ZIndex = _homeDepth;
        if (_buddy != null && GodotObject.IsInstanceValid(_buddy))
        {
            // As it was; if the uppercut has landed it stays out of sight.
            _buddyState?.Call("set_time_scale", _buddyPace);
            _buddy.GlobalTransform = _buddyHome;
            _buddy.Visible = _buddyShown && !_burst;
        }

        _buddyState = null;
        for (int i = 0; i < _victims.Length; i++)
        {
            if (_victims[i] is { } victim && GodotObject.IsInstanceValid(victim))
            {
                victim.GlobalTransform = _victimHome[i];
            }
        }

        _victims = [];
        foreach (Piece piece in _pieces)
        {
            if (GodotObject.IsInstanceValid(piece.Node))
            {
                piece.Node.QueueFree();
            }
        }

        _pieces.Clear();
        _fx.Visible = false;
        _behind.Visible = false;
        foreach (Polygon2D jab in _jabNodes)
        {
            jab.Visible = false;
        }

        foreach (Line2D trail in _trails)
        {
            trail.Visible = false;
        }

        foreach (CpuParticles2D bits in _bits)
        {
            bits.Emitting = false;
        }

        foreach (ImpactFx impact in _punchFx.Concat(_landFx).Append(_smashFx).Append(_crashFx))
        {
            impact.Hide();
        }

        _boomRing.Visible = false;
        _boomFlash.Visible = false;
        _dust.Emitting = false;
    }

    // ---- The companion, taken apart ---------------------------------------------------------------------

    /// <summary>Copies of a Spine companion, one per part, at most <paramref name="most"/> of them, in the
    /// order they are punched away. Empty when it is not a Spine sprite.</summary>
    private List<Piece> TakeApart(Node2D buddy, Node parent, int most, string[][]? groups)
    {
        List<Piece> pieces = [];
        if (!ClassDB.ClassExists("SpineSprite") || !buddy.HasMethod("get_skeleton")
            || buddy.Call("get_skeleton").AsGodotObject() is not { } skeleton
            || buddy.Call("get_skeleton_data_res").AsGodotObject() is not { } data)
        {
            return pieces;
        }

        GodotObject[] slots = skeleton.Call("get_slots").AsGodotArray().Select(slot => slot.AsGodotObject()).ToArray();
        int count = slots.Length;
        string[] names = new string[count];
        Vector2[] places = new Vector2[count];
        List<int> usable = [];
        // A head card worn over the head (HeadMount) keeps the head's own pictures see-through: they are a
        // part all the same, and its copy wears the card.
        bool card = HeadMount.WornOn(buddy);
        List<int> head = [];
        for (int i = 0; i < count; i++)
        {
            GodotObject slot = slots[i];
            names[i] = slot.Call("get_data").AsGodotObject()?.Call("get_name").AsString() ?? "";
            bool worn = card && HeadMount.Slots.Contains(names[i]);
            if (slot.Call("get_attachment").AsGodotObject() == null || (slot.Call("get_color").AsColor().A < 0.02f && !worn))
            {
                continue;
            }

            if (worn)
            {
                head.Add(i);
            }

            if (names[i].Contains("shadow", StringComparison.OrdinalIgnoreCase))
            {
                // Its shadow is no part of it: it goes when the companion does.
                continue;
            }

            if (slot.Call("get_bone").AsGodotObject() is { } bone)
            {
                places[i] = new Vector2(bone.Call("get_world_x").AsSingle(), bone.Call("get_world_y").AsSingle());
                usable.Add(i);
            }
        }

        if (usable.Count == 0)
        {
            return pieces;
        }

        List<List<int>> parts = Named(groups ?? AxebotParts, names, usable);
        if (parts.Count < 3)
        {
            parts = Clustered(places, usable, most);
        }

        // Fewer blows than parts: neighbours in the list go as one.
        for (int at = 0; parts.Count > most && parts.Count > 1;)
        {
            if (at + 1 >= parts.Count - 1)
            {
                at = 0;
            }

            parts[at].AddRange(parts[at + 1]);
            parts.RemoveAt(at + 1);
            at += 2;
        }

        // The pose it is caught in: its animation and how far into it, held still until the uppercut.
        _buddyState = buddy.Call("get_animation_state").AsGodotObject();
        string animation = "";
        float into = 0f;
        if (_buddyState?.Call("get_current", 0).AsGodotObject() is { } playing)
        {
            animation = playing.Call("get_animation").AsGodotObject()?.Call("get_name").AsString() ?? "";
            into = playing.Call("get_track_time").AsSingle();
        }

        _buddyPace = _buddyState?.Call("get_time_scale").AsSingle() ?? 1f;
        _buddyState?.Call("set_time_scale", 0f);
        _centre = _buddyHome * (usable.Aggregate(Vector2.Zero, (sum, slot) => sum + places[slot]) / usable.Count);

        foreach (List<int> part in parts)
        {
            if (ClassDB.Instantiate("SpineSprite").AsGodotObject() is not Node2D copy)
            {
                break;
            }

            copy.Call("set_skeleton_data_res", data);
            CopyPaint(buddy, copy);
            // Paint given picture by picture (the game's scenes and the workshop both do it with these helpers).
            foreach (Node child in buddy.GetChildren())
            {
                if (child.IsClass("SpineSlotNode") && ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is Node2D helper)
                {
                    helper.Set("slot_name", child.Get("slot_name"));
                    CopyPaint(child, helper);
                    if (part.Any(i => names[i] == child.Get("slot_name").AsString())) DollMount.CopyPiece(child, helper);
                    copy.AddChild(helper);
                }
            }

            GodotObject? state = copy.Call("get_animation_state").AsGodotObject();
            if (animation != "" && state != null)
            {
                state.Call("set_animation", animation, true, 0).AsGodotObject()?.Call("set_track_time", into);
                state.Call("set_time_scale", 0f);
            }

            GodotObject? copied = copy.Call("get_skeleton").AsGodotObject();
            Piece piece = new()
            {
                Node = copy,
                Slots = copied?.Call("get_slots").AsGodotArray().Select(slot => slot.AsGodotObject()).ToArray() ?? [],
                Mine = new bool[count],
                Pivot = _buddyHome * (part.Aggregate(Vector2.Zero, (sum, slot) => sum + places[slot]) / part.Count),
                Rest = _buddyHome,
                Tint = buddy.Modulate
            };
            foreach (int slot in part)
            {
                piece.Mine[slot] = true;
            }

            if (part.Any(head.Contains))
            {
                HeadMount.CopyTo(buddy, copy);
            }

            // Out of sight until the uppercut: the first frame it would show the whole companion.
            copy.Modulate = Unseen;
            copy.Connect(BeforePose, Callable.From((GodotObject _) => ShowOnlyMine(piece)));
            parent.AddChild(copy);
            copy.GlobalTransform = _buddyHome;
            pieces.Add(piece);
        }

        return pieces;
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

    /// <summary>The parts as somebody who knows the rig named them. Pictures nobody named go with the last.</summary>
    private static List<List<int>> Named(string[][] groups, string[] names, List<int> usable)
    {
        List<List<int>> parts = [];
        HashSet<int> taken = [];
        foreach (string[] group in groups)
        {
            List<int> part = usable.Where(slot => group.Contains(names[slot]) && taken.Add(slot)).ToList();
            if (part.Count > 0)
            {
                parts.Add(part);
            }
        }

        if (parts.Count > 0)
        {
            parts[^1].AddRange(usable.Where(slot => !taken.Contains(slot)));
        }

        return parts;
    }

    /// <summary>The parts worked out: pictures whose bones are near each other go together. Outermost first,
    /// the middle last.</summary>
    private static List<List<int>> Clustered(Vector2[] places, List<int> usable, int most)
    {
        Vector2 middle = usable.Aggregate(Vector2.Zero, (sum, slot) => sum + places[slot]) / usable.Count;
        List<Vector2> seeds = [places[usable.MaxBy(slot => places[slot].DistanceSquaredTo(middle))]];
        while (seeds.Count < most)
        {
            int far = usable.MaxBy(slot => seeds.Min(seed => seed.DistanceSquaredTo(places[slot])));
            if (seeds.Min(seed => seed.DistanceSquaredTo(places[far])) < 60f * 60f)
            {
                break;
            }

            seeds.Add(places[far]);
        }

        List<List<int>> parts = seeds.Select(_ => new List<int>()).ToList();
        foreach (int slot in usable)
        {
            int nearest = 0;
            for (int i = 1; i < seeds.Count; i++)
            {
                if (seeds[i].DistanceSquaredTo(places[slot]) < seeds[nearest].DistanceSquaredTo(places[slot]))
                {
                    nearest = i;
                }
            }

            parts[nearest].Add(slot);
        }

        Vector2 Middle(List<int> part) => part.Aggregate(Vector2.Zero, (sum, slot) => sum + places[slot]) / part.Count;
        return parts.Where(part => part.Count > 0).OrderByDescending(part => Middle(part).DistanceSquaredTo(middle)).ToList();
    }

    /// <summary>A lump of scrap, for a blow the companion has no part for.</summary>
    private Piece Scrap(Node parent)
    {
        float size = _random.RandfRange(170f, 300f) * _unit;
        int corners = _random.RandiRange(5, 7);
        Vector2[] outline = new Vector2[corners];
        Vector2[] inner = new Vector2[corners];
        for (int i = 0; i < corners; i++)
        {
            Vector2 way = Vector2.Right.Rotated(Mathf.Tau * (i + _random.RandfRange(-0.3f, 0.3f)) / corners);
            outline[i] = way * size * _random.RandfRange(0.6f, 1.1f);
            inner[i] = outline[i] * 0.62f + new Vector2(-0.12f, -0.14f) * size;
        }

        Polygon2D lump = new() { Polygon = outline, Color = SteelDark, Modulate = Unseen };
        lump.AddChild(new Polygon2D { Polygon = inner, Color = Steel });
        parent.AddChild(lump);
        Vector2 at = _centre + new Vector2(_random.RandfRange(-500f, 500f), _random.RandfRange(-800f, 800f)) * _unit;
        lump.GlobalTransform = new Transform2D(0f, at);
        return new Piece { Node = lump, Pivot = at, Rest = new Transform2D(0f, at) };
    }

    /// <summary>Each frame, on a copy: nothing shows but the pictures of its own part.</summary>
    private static void ShowOnlyMine(Piece piece)
    {
        if (piece.Slots == null || piece.Mine == null)
        {
            return;
        }

        for (int i = 0; i < piece.Slots.Length && i < piece.Mine.Length; i++)
        {
            if (!piece.Mine[i])
            {
                piece.Slots[i].Call(SetColor, Unseen);
            }
        }
    }

    // ---- The clock ---------------------------------------------------------------------------------------

    /// <summary>When a blow lands, on the move's own clock.</summary>
    private static float LandAt(int index, int count)
    {
        float at = Upper + AirTime;
        int flurry = Math.Min(index, count - 2);
        for (int i = 1; i <= flurry; i++)
        {
            at += Mathf.Lerp(SlowGap, FastGap, Mathf.Clamp((i - 1) / 3f, 0f, 1f));
        }

        return index == count - 1 && count > 1 ? at + WindUp : at;
    }

    /// <summary>Enemies for this many blows, each getting its share, in no order.</summary>
    private int[] Deal(int blows, int enemies)
    {
        int[] order = new int[blows];
        List<int> bag = [];
        for (int i = 0; i < blows; i++)
        {
            if (bag.Count == 0)
            {
                bag.AddRange(Enumerable.Range(0, enemies));
            }

            int pick = _random.RandiRange(0, bag.Count - 1);
            order[i] = bag[pick];
            bag.RemoveAt(pick);
        }

        return order;
    }

    /// <summary>A punch around the moment it lands (0): out in a snap, held a moment, back.</summary>
    private static float Pulse(float since)
    {
        if (since < -0.04f || since > 0.105f)
        {
            return 0f;
        }

        if (since < 0f)
        {
            float along = (since + 0.04f) / 0.04f;
            return along * along;
        }

        return since < 0.035f ? 1f : 1f - MoveCurve.Shape((since - 0.035f) / 0.07f, Ease.InOut);
    }

    private static int ArmOf(int blow, int blows) => blow == blows - 1 || blow % 2 == 0 ? Hammer : Axe;

    private bool Crossed(float moment) => _last < moment && _time >= moment;

    // ---- The body ------------------------------------------------------------------------------------------

    public void Pose(float delta)
    {
        if (!Playing)
        {
            return;
        }

        _clock += delta;
        _last = _time;
        _time = _clock < Upper ? _clock : Mathf.Max(Upper, _clock - UpperStop);
        _time = _time < _smash ? _time : Mathf.Max(_smash, _time - SmashStop);
        if (_time >= _end)
        {
            Beat?.Invoke("end");
            Stop();
            return;
        }

        float t = _time;
        int blows = _lands.Length;
        float leave = _smash + Leave;

        // The uppercut: down on its haunches with the axe arm swung back, then up with everything it has.
        float upper = t - Upper;
        float crouch = MoveCurve.Shape((t - (HopTime - 0.08f)) / 0.18f, Ease.Out) * (1f - Mathf.Clamp((upper + Swing) / Swing, 0f, 1f));
        float rise = upper < -Swing ? 0f
            : upper < 0f ? Mathf.Pow((upper + Swing) / Swing, 1.4f)
            : upper < 0.14f ? 1f
            : 1f - MoveCurve.Shape((upper - 0.14f) / 0.2f, Ease.InOut);
        float jump = upper < -0.03f ? 0f : Mathf.Sin(Mathf.Pi * Mathf.Clamp((upper + 0.03f) / 0.32f, 0f, 1f));

        // Forward under the pieces once the uppercut is thrown.
        float forward = Advance * MoveCurve.Shape((upper - 0.06f) / 0.22f, Ease.InOut);

        // The guard: up once the uppercut is thrown, down again on the way home.
        float guard = MoveCurve.Shape((upper - 0.12f) / 0.16f, Ease.InOut) * (1f - MoveCurve.Shape((t - leave) / 0.3f, Ease.InOut));

        // The flurry: each arm out and back in turn, the body twisting behind whichever is out.
        float[] reach = [0f, 0f];
        float[] aim = [0f, 0f];
        float sway = 0f;
        float jolt = 0f;
        for (int i = 0; i < blows - 1; i++)
        {
            float pulse = Pulse(t - _lands[i]);
            if (pulse <= 0f)
            {
                continue;
            }

            int arm = ArmOf(i, blows);
            if (pulse > reach[arm])
            {
                reach[arm] = pulse;
                aim[arm] = AimAt(arm, _pieces[i].Meet);
            }

            sway += arm == Hammer ? pulse : -pulse;
            jolt = Mathf.Max(jolt, pulse);
        }

        // The last blow: the hammer arm drawn right back, everything leaning away, then all of it thrown in.
        float since = t - _smash;
        float back = blows > 1
            ? MoveCurve.Shape((since + WindUp - 0.04f) / 0.11f, Ease.Out) * (1f - Mathf.Clamp((since + 0.07f) / 0.07f, 0f, 1f))
            : 0f;
        float slam = since < -0.07f ? 0f
            : since < 0f ? Mathf.Pow((since + 0.07f) / 0.07f, 2f)
            : since < 0.14f ? 1f
            : 1f - MoveCurve.Shape((since - 0.14f) / 0.22f, Ease.InOut);
        if (slam > reach[Hammer])
        {
            reach[Hammer] = slam;
            aim[Hammer] = AimAt(Hammer, _pieces[^1].Meet);
        }

        // Eyes on the pieces while they are up there.
        float watch = MoveKit.Window(t, Upper, _lands[0], 0.12f, 0.2f);

        // Every punch has the shoulders and the weight behind it: the body leans in and comes back.
        _bodyTurn = 16f * crouch - 13f * rise + 4f * guard + 12f * jolt + 4f * sway - 15f * back + 21f * slam;
        _puppet.Set(_body, BonePuppet.Channel.Rotation, _bodyTurn);
        _puppet.Set(_cog, BonePuppet.Channel.X, 60f * crouch - 90f * rise + 40f * guard - 150f * jolt + 130f * back - 210f * slam);
        _puppet.Set(_cog, BonePuppet.Channel.Y, -230f * crouch + 110f * rise - 70f * guard - 30f * jolt - 30f * back + 20f * slam);
        _puppet.Set(_head, BonePuppet.Channel.Rotation,
            8f * crouch - 20f * rise - 16f * watch - 6f * guard - 4f * sway + 9f * back - 12f * slam);

        // Arms: folded up in front (the guard), and straight out at what they hit.
        // The guard is both fists up in front of the face; for the last blow the hammer arm is drawn right back.
        float cock = 0.7f * back + 0.5f * crouch + 0.6f * rise;
        float fists = guard * (1f - back);
        float hammerUpper = Mathf.Lerp(69f * cock, GuardUpper[Hammer], fists);
        float hammerLower = Mathf.Lerp(-64f * cock, GuardLower[Hammer], fists);
        _puppet.Set(_upper[Hammer], BonePuppet.Channel.Rotation, Mathf.Lerp(hammerUpper, -51f + aim[Hammer] - _bodyTurn, reach[Hammer]));
        _puppet.Set(_lower[Hammer], BonePuppet.Channel.Rotation, Mathf.Lerp(hammerLower, 66f, reach[Hammer]));
        // The axe arm throws the uppercut: the elbow stays bent, the fist drops low behind the knee and is
        // scooped forward and up through the companion, to finish high in front of the Axebot's own face.
        float scoop = MoveKit.Window(t, HopTime - 0.08f, Upper + 0.5f, 0.12f, 0.24f);
        float axeUpper = Mathf.Lerp(GuardUpper[Axe] * guard, UppercutArm.At(upper) - _bodyTurn, scoop);
        float axeLower = Mathf.Lerp(GuardLower[Axe] * guard, UppercutElbow.At(upper), scoop);
        _puppet.Set(_upper[Axe], BonePuppet.Channel.Rotation, Mathf.Lerp(axeUpper, -49f + aim[Axe] - _bodyTurn, reach[Axe]));
        _puppet.Set(_lower[Axe], BonePuppet.Channel.Rotation, Mathf.Lerp(axeLower, 55f, reach[Axe]));

        // Where the whole Axebot is: in on the companion in one hop, off the ground with the uppercut, and
        // home in another hop.
        if (t < HopTime)
        {
            float gone = t / HopTime;
            _moved = new Vector2(_stand * MoveCurve.Shape(gone, Ease.InOut), -HopHeight() * Mathf.Sin(Mathf.Pi * gone));
        }
        else if (t < leave)
        {
            // Into the companion with the uppercut; every punch a shuffle forward, the last one a lunge.
            _moved = new Vector2(_stand - forward - 380f * rise - 90f * jolt - 190f * slam + 90f * back, -520f * jump);
        }
        else if (t < leave + HopHome)
        {
            float gone = (t - leave) / HopHome;
            _moved = new Vector2((_stand - Advance) * (1f - MoveCurve.Shape(gone, Ease.InOut)), -HopHeight() * Mathf.Sin(Mathf.Pi * gone));
        }
        else
        {
            _moved = Vector2.Zero;
        }

        _sprite.Position = _homePosition + _homeBasis.BasisXform(_moved);
    }

    private float HopHeight() => Mathf.Clamp(Mathf.Abs(_stand - Advance) * 0.3f, 160f, 900f);

    /// <summary>Degrees to turn a straight arm from level so that it points at this place (in the Axebot's
    /// space as it stood at home); negative is up.</summary>
    private float AimAt(int arm, Vector2 where)
    {
        Vector2 shoulder = _puppet.Where(_upper[arm]) + _moved;
        Vector2 way = where - shoulder;
        float aim = Mathf.Wrap(Mathf.RadToDeg(Mathf.Atan2(-way.Y, way.X)) - 180f, -180f, 180f);
        return Mathf.Clamp(aim, -55f, 55f);
    }

    // ---- The show ------------------------------------------------------------------------------------------

    public void Draw()
    {
        if (!Playing)
        {
            return;
        }

        float t = _time;
        float delta = Mathf.Max(0f, _time - _last);
        int blows = _lands.Length;
        _world.Position = -_moved;
        _behind.Transform = (_back?.Transform.AffineInverse() ?? Transform2D.Identity) * new Transform2D(0f, -_moved);

        if (Crossed(0.02f))
        {
            Beat?.Invoke("hop");
        }

        if (Crossed(HopTime))
        {
            Beat?.Invoke("crouch");
            Kick();
        }

        if (Crossed(Upper))
        {
            Uppercut();
        }

        if (Crossed(Upper + 0.26f))
        {
            Beat?.Invoke("guard");
            Kick();
        }

        if (blows > 1 && Crossed(_smash - WindUp + 0.04f))
        {
            Beat?.Invoke("windup");
        }

        float leave = _smash + Leave;
        if (Crossed(leave))
        {
            Beat?.Invoke("back");
            Kick();
        }

        if (Crossed(leave + HopHome))
        {
            Beat?.Invoke("land");
            Kick();
        }

        // The punches landing: a piece is sent on its way.
        for (int i = 0; i < blows; i++)
        {
            if (Crossed(_lands[i]))
            {
                Punch(i, i == blows - 1);
            }
        }

        // The companion shivers at what is coming.
        if (_buddy != null && GodotObject.IsInstanceValid(_buddy) && !_burst)
        {
            float dread = MoveKit.Window(t, HopTime - 0.05f, Upper, 0.1f, 0.02f);
            Vector2 shiver = new Vector2(Mathf.Sin(_clock * 140f), Mathf.Sin(_clock * 93f) * 0.4f) * 22f * _unit * dread;
            _buddy.GlobalTransform = new Transform2D(0f, shiver) * _buddyHome;
        }

        // The pieces in the air.
        for (int i = 0; i < _pieces.Count; i++)
        {
            Fly(i, _pieces[i], delta);
        }

        // The enemies, knocked by what reaches them.
        for (int i = 0; i < _victims.Length; i++)
        {
            _nudge[i] *= Mathf.Exp(-16f * delta);
            if (_victims[i] is { } victim && GodotObject.IsInstanceValid(victim))
            {
                victim.GlobalTransform = new Transform2D(0f, _nudge[i]) * _victimHome[i];
            }
        }

        // The streaks the fists leave.
        for (int i = 0; i < _jabs.Length; i++)
        {
            float age = _jabs[i].Born < 0f ? 1f : (_clock - _jabs[i].Born) / Mathf.Max(_jabs[i].Life, 0.01f);
            _jabNodes[i].Visible = age < 1f;
            if (age >= 1f)
            {
                continue;
            }

            Vector2 from = _jabs[i].From.Lerp(_jabs[i].To, 0.55f * age);
            Vector2 side = (_jabs[i].To - from).Normalized().Orthogonal() * _jabs[i].Width * (1f - 0.5f * age);
            _three[0] = from;
            _three[1] = _jabs[i].To + side;
            _three[2] = _jabs[i].To - side;
            _jabNodes[i].Polygon = _three;
            _jabNodes[i].Color = new Color(_jabColour, _jabs[i].Strength * (1f - age * age));
        }

        // The burst of a big blow.
        float boom = _boomAt < 0f ? 1f : (_clock - _boomAt) / 0.3f;
        _boomRing.Visible = boom < 1f;
        _boomFlash.Visible = boom < 0.5f;
        if (boom < 1f)
        {
            _boomRing.Position = _boomWhere;
            _boomRing.Scale = Vector2.One * Mathf.Lerp(3f, 17f, MoveCurve.Shape(boom, Ease.Out)) * _boomSize;
            _boomRing.Modulate = new Color(_hot, 0.9f * (1f - boom));
            _boomFlash.Position = _boomWhere;
            _boomFlash.Scale = Vector2.One * Mathf.Lerp(10f, 26f, boom * 2f) * _boomSize;
            _boomFlash.Modulate = new Color(_hot, 1f - boom * 2f);
        }

        foreach (ImpactFx impact in _punchFx)
        {
            impact.Update(delta);
        }

        foreach (ImpactFx impact in _landFx)
        {
            impact.Update(delta);
        }

        _smashFx.Update(delta);
        _crashFx.Update(delta);
    }

    /// <summary>The uppercut landing: the companion is gone and its pieces are in the air.</summary>
    private void Uppercut()
    {
        _burst = true;
        if (_buddy != null && GodotObject.IsInstanceValid(_buddy))
        {
            _buddy.Visible = false;
        }

        foreach (Piece piece in _pieces)
        {
            if (GodotObject.IsInstanceValid(piece.Node))
            {
                piece.Node.Modulate = piece.Tint;
            }
        }

        Vector2 at = _toHome * _centre;
        Vector2 shoulder = _puppet.Where(_upper[Axe]) + _moved;
        Vector2 fist = _puppet.Where(_fist) + _moved;
        Vector2 struck = fist.Lerp(at, 0.45f);
        _smashFx.Fire(struck, new Vector2(-0.3f, -1f), 1.15f, 75f);
        for (int i = 0; i < 2; i++)
        {
            CpuParticles2D bits = _bits[_nextBits++ % _bits.Length];
            bits.Position = at + new Vector2(0f, 350f - 700f * i);
            bits.Direction = new Vector2(i == 0 ? -0.3f : 0.3f, -1f);
            bits.Spread = 65f;
            bits.Amount = 20;
            bits.Restart();
            bits.Emitting = true;
        }

        Kick();
        Beat?.Invoke("uppercut");
    }

    /// <summary>A fist finding a piece as it comes down: off it goes at its enemy.</summary>
    private void Punch(int blow, bool last)
    {
        Piece piece = _pieces[blow];
        int arm = ArmOf(blow, _lands.Length);
        Vector2 at = piece.Meet;
        Vector2 shoulder = _puppet.Where(_upper[arm]) + _moved;
        Vector2 forward = new(-1f, 0f);

        float far = piece.At.DistanceTo(piece.Goal);
        piece.Left = _time;
        piece.From = piece.At;
        piece.Turned = piece.Angle;
        piece.Flight = last ? Mathf.Clamp(far / (38000f * _unit), 0.07f, 0.12f) : Mathf.Clamp(far / (30000f * _unit), 0.07f, 0.14f);
        piece.Lob = last ? Vector2.Zero : new Vector2(0f, -far * _random.RandfRange(0f, 0.04f));
        piece.Spin = (_random.Randf() < 0.5f ? -1f : 1f) * _random.RandfRange(3f, 8f);

        // What the fist leaves behind it, and a couple more that were never thrown: it is that fast.
        AddJab(shoulder, at, last ? 330f : 210f, last ? 0.95f : 0.8f);
        if (!last)
        {
            for (int i = 0; i < 2; i++)
            {
                Vector2 off = new(_random.RandfRange(-200f, 250f), _random.RandfRange(-650f, 650f));
                AddJab(shoulder + new Vector2(_random.RandfRange(-150f, 150f), _random.RandfRange(-300f, 300f)), at + off, 150f, 0.45f);
            }
        }

        CpuParticles2D bits = _bits[_nextBits++ % _bits.Length];
        bits.Position = at;
        bits.Direction = forward + new Vector2(0f, -0.5f);
        bits.Spread = 55f;
        bits.Amount = last ? 22 : 9;
        bits.Restart();
        bits.Emitting = true;

        if (last)
        {
            _crashFx.Fire(at, forward, 1.5f, 85f);
            _boomAt = _clock;
            _boomWhere = at;
            _boomSize = 1f;
            Beat?.Invoke("smash");
        }
        else
        {
            _punchFx[_nextPunchFx++ % _punchFx.Length].Fire(at, forward, 0.6f, 40f);
            Beat?.Invoke("punch");
        }
    }

    private void AddJab(Vector2 from, Vector2 to, float width, float strength, float life = 0.12f)
    {
        _jabs[_nextJab++ % _jabs.Length] = new Jab { Born = _clock, From = from, To = to, Width = width, Strength = strength, Life = life };
    }

    /// <summary>A piece: up from the uppercut and down to the fist, away to its enemy, and off that again,
    /// spinning and fading.</summary>
    private void Fly(int index, Piece piece, float delta)
    {
        Line2D? trail = index < _trails.Length ? _trails[index] : null;
        if (!_burst || piece.Done || !GodotObject.IsInstanceValid(piece.Node))
        {
            if (trail != null)
            {
                trail.Visible = false;
            }

            return;
        }

        bool last = index == _pieces.Count - 1;
        float alpha = 1f;
        if (piece.Left < 0f)
        {
            // In the air: thrown, and falling.
            float aloft = _time - Upper;
            Vector2 at = piece.Start + piece.Launch * aloft + new Vector2(0f, piece.Pull * aloft * aloft * 0.5f);
            piece.At = _homeGlobal * at;
            piece.Angle = piece.Tumble * aloft;
            if (trail != null)
            {
                trail.Visible = false;
            }
        }
        else if (piece.HitAt < 0f)
        {
            float since = _time - piece.Left;
            float along = Mathf.Clamp(since / piece.Flight, 0f, 1f);
            piece.At = Along(piece, along);
            piece.Angle = piece.Turned + piece.Spin * since;
            if (trail != null)
            {
                trail.Visible = true;
                trail.Width = last ? 420f : 230f;
                _two[0] = _toHome * Along(piece, Mathf.Max(0f, along - 0.3f));
                _two[1] = _toHome * piece.At;
                trail.Points = _two;
                trail.Modulate = Colors.White;
            }

            if (along >= 1f)
            {
                Land(index, piece, last);
            }
        }
        else
        {
            // Scrap now: it clangs off, tumbles, and bounces where it comes down.
            float fallen = _time - piece.HitAt;
            piece.Speed += new Vector2(0f, 17000f * _unit) * delta;
            piece.At += piece.Speed * delta;
            piece.Angle += piece.Spin * delta;
            float floor = _ground - 260f * _unit;
            if (piece.At.Y > floor && piece.Speed.Y > 0f)
            {
                // On the floor: up again with less than half of it, and rolling the way it is going.
                piece.At = new Vector2(piece.At.X, floor);
                piece.Speed = new Vector2(piece.Speed.X * 0.62f, -piece.Speed.Y * 0.4f);
                piece.Spin = Mathf.Clamp(piece.Speed.X / (_unit * 700f), -6f, 6f);
            }

            alpha = 1f - Mathf.Clamp((fallen - FadeTime * 0.67f) / (FadeTime * 0.33f), 0f, 1f);
            if (trail != null)
            {
                trail.Modulate = new Color(1f, 1f, 1f, Mathf.Max(0f, 1f - fallen / 0.08f));
                trail.Visible = fallen < 0.08f;
            }

            if (fallen >= FadeTime)
            {
                piece.Done = true;
                piece.Node.Visible = false;
                return;
            }
        }

        piece.Node.GlobalTransform = new Transform2D(piece.Angle, piece.At) * new Transform2D(0f, -piece.Pivot) * piece.Rest;
        piece.Node.Modulate = new Color(piece.Tint, piece.Tint.A * alpha);
    }

    private static Vector2 Along(Piece piece, float along) =>
        piece.From.Lerp(piece.Goal, along) + piece.Lob * (4f * along * (1f - along));

    /// <summary>A part reaching its enemy.</summary>
    private void Land(int index, Piece piece, bool last)
    {
        piece.HitAt = _time;
        Vector2 way = (piece.Goal - piece.From).Normalized();
        // Off it again as a thing thrown at a wall comes off it: the enemy's side is taken for a wall facing
        // the Axebot, leaning a little this way or that, and the piece leaves it at the angle it came in at
        // with a good part of its speed gone. What turning it has comes from how much it glanced.
        Vector2 coming = way * piece.From.DistanceTo(piece.Goal) / Mathf.Max(piece.Flight, 0.01f);
        Vector2 wall = (-way).Rotated(_random.RandfRange(-0.75f, 0.2f) * (way.X < 0f ? -1f : 1f));
        Vector2 leaving = (coming - 2f * coming.Dot(wall) * wall) * (last ? 0.16f : _random.RandfRange(0.13f, 0.24f));
        piece.Speed = leaving + new Vector2(0f, -_random.RandfRange(900f, 2400f) * _unit);
        piece.Spin = Mathf.Clamp(wall.Cross(coming) / (_unit * 2600f), -7f, 7f);
        if (piece.Enemy < _nudge.Length)
        {
            _nudge[piece.Enemy] += way * (last ? 340f : 150f) * _unit;
        }

        Vector2 at = _toHome * piece.Goal;
        Vector2 back = new(1f, -0.3f);
        if (last)
        {
            _smashFx.Fire(at, back, 1.6f, 100f);
            CpuParticles2D bits = _bits[_nextBits++ % _bits.Length];
            bits.Position = at;
            bits.Direction = back;
            bits.Amount = 22;
            bits.Restart();
            bits.Emitting = true;
        }
        else
        {
            _landFx[_nextLandFx++ % _landFx.Length].Fire(at, back, 0.75f, 80f);
            CpuParticles2D bits = _bits[_nextBits++ % _bits.Length];
            bits.Position = at;
            bits.Direction = back;
            bits.Amount = 7;
            bits.Restart();
            bits.Emitting = true;
        }

        Beat?.Invoke(last ? "crash" : "hit");
        Struck?.Invoke(index, piece.Enemy, last);
    }

    private void Kick()
    {
        _dust.Position = new Vector2(0f, -40f);
        _dust.Restart();
        _dust.Emitting = true;
    }
}
