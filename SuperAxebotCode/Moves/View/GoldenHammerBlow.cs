using Godot;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 황금 망치 타격: the Axebot throws its hammer arm up and the hammer in it is a golden one, a machine bigger
/// than the Axebot with three rocket engines on the back of its head (a nod to the hammers super robots call
/// down for their last blow). The rockets light and shove; the Axebot leans back against it, skidding; then
/// it lets go. The hammer comes over on its rockets, still growing, takes the Axebot off its feet and along
/// with it, and lands on its striking foot on the whole row of enemies: everything under it is flat, the
/// floor goes up in gold fire, and the rockets drive it in once more before they go out. The hammer is gone
/// in a blink of gold and the Axebot hops back to its place.
///
/// The hammer is a painting (<see cref="SetPicture"/>; art/tools/runware_hammer.py made it): its shaft along
/// the picture's width with the grip at the left, its striking foot at the bottom, its rocket bells at the
/// top. It is held at the rig's own hand and turned and sized from there. Its fire and everything else is
/// flat shapes on the fight's effect layer, in screen coordinates (<see cref="ShapeBatch"/>), and the blast
/// is the furnace's (<see cref="FurnaceBlast"/>) in gold.
/// </summary>
public sealed class GoldenHammerBlow : IAxebotMove
{
    /// <summary>Seconds from the start until the hammer lands: when the damage is due.</summary>
    public const float HitTime = Impact;

    /// <summary>Seconds until the Axebot is back in its idle stance (the standstill at the blow counted in).</summary>
    public const float Length = End + Halt;

    // The beats, in seconds.
    private const float Raise = 0.16f; // the arm is up
    private const float Call = 0.18f; // the golden hammer is in it
    private const float Ignite = 0.48f; // its rockets light
    private const float Fall = 0.84f; // it is let go
    private const float Impact = 1f;
    private const float Press = Impact + 0.2f; // the rockets drive it in once more
    private const float Spent = Impact + 0.42f; // ...and are out
    private const float Lift = Impact + 0.55f; // the hammer starts to go
    private const float Small = Lift + 0.16f; // ...and is gone
    private const float End = Small + 0.32f;

    private const float Halt = 0.12f; // everything stands still as it lands
    private const float FlipFor = 0.07f; // the colours round the blow are turned inside out this long
    private const float RubbleFor = 1.05f; // from the blow to the last of what it threw up

    // The painting, in parts of its width (across) and of its height (down).
    private static readonly Vector2 GripAt = new(0.161f, 0.577f); // the middle of the wrapped grip
    private static readonly Vector2 FaceAt = new(0.669f, 1f); // the middle of the striking foot's underside
    private static readonly Vector2 HeadAt = new(0.7f, 0.5f); // the middle of the head
    private const float FootHalf = 0.19f; // half the foot's length, in widths
    private const float BellHalf = 0.04f; // half a rocket bell's mouth, in widths
    private const float BellTop = 0.016f; // where the bells' mouths are, down the height
    private static readonly float[] Bells = [0.537f, 0.64f, 0.742f]; // ...and across the width
    private static readonly Vector2[] Glints = [new(0.6f, 0.27f), new(0.93f, 0.42f), new(0.5f, 0.86f), new(0.08f, 0.58f)];

    // The rig's hammer, in its own units, and the golden one's sizes (its length from pommel to horn).
    private const float GripOn = 0.6f; // how far from the forearm's bone to the hammer's the hand is
    private const float OwnLong = 1000f;
    private const float LeastLong = 3600f;
    private const float ArmLong = 1900f; // how far ahead of its feet the Axebot's hand is as it lands
    private const float Reach = 4400f; // how far off it lands with nothing to hit
    private const float MostLift = 1500f;
    private const float MostDrag = 3400f; // how far the Axebot is taken along
    private const float MostShove = 1500f; // ...or shoved back, if the enemies are too near for the hammer

    private static readonly StringName SetColor = "set_color";
    private static readonly Color Unseen = new(1f, 1f, 1f, 0f);
    private static readonly Color Soot = new(0.13f, 0.1f, 0.08f);
    private static readonly Color Smoke = new(0.33f, 0.29f, 0.27f);
    private static readonly Color Rock = new(0.23f, 0.2f, 0.19f);
    private static readonly Color RockLight = new(0.44f, 0.39f, 0.36f);
    private static readonly Color Edge = new(0.09f, 0.08f, 0.09f);

    /// <summary>Gold, as fire: pale gold, gold, amber, burnt.</summary>
    private static readonly FurnacePalette Gold = new(new Color(1f, 0.94f, 0.6f), new Color(1f, 0.76f, 0.19f), new Color(0.93f, 0.43f, 0.07f),
        new Color(0.32f, 0.16f, 0.05f));

    // ---- The Axebot ------------------------------------------------------------------------------------
    // Offsets from the idle loop. The hammer arm (the far one) goes up; the golden hammer's weight drives
    // the body down; the rockets haul it forward while it leans back; it is dragged after the thing.

    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Body =
    [
        ("arm_upper_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.05f, 16f, Ease.Out), new Key(Raise, -132f, Ease.Out), new Key(Call + 0.08f, -100f, Ease.Out),
            new Key(Ignite, -105f), new Key(Ignite + 0.07f, -92f, Ease.Out), new Key(Fall - 0.05f, -96f), new Key(Fall, -118f),
            new Key(Impact, -64f, Ease.In), new Key(Lift, -60f), new Key(Small + 0.06f, -20f), new Key(End, 0f))),
        ("arm_lower_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.05f, -14f, Ease.Out), new Key(Raise, 36f, Ease.Out), new Key(Fall, 30f),
            new Key(Impact, 22f, Ease.In), new Key(Lift, 22f), new Key(End, 0f))),
        ("body", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.05f, 7f, Ease.Out), new Key(Raise, -5f, Ease.Out), new Key(Call + 0.08f, -13f, Ease.Out),
            new Key(Ignite, -11f), new Key(Ignite + 0.08f, -25f, Ease.Out), new Key(Fall, -30f), new Key(Impact, 26f, Ease.In),
            new Key(Impact + 0.14f, 18f, Ease.Out), new Key(Lift, 16f), new Key(Small + 0.05f, -6f), new Key(End, 0f))),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(Raise, -14f, Ease.Out), new Key(Ignite + 0.08f, -26f, Ease.Out), new Key(Fall, -20f),
            new Key(Impact, 20f, Ease.In), new Key(Impact + 0.16f, 6f, Ease.Out), new Key(Lift, 4f), new Key(Small + 0.08f, -9f),
            new Key(End, 0f))),
        ("cog", BonePuppet.Channel.Y, new MoveCurve(
            new Key(0f, 0f), new Key(0.05f, -60f, Ease.Out), new Key(Raise, 40f, Ease.Out), new Key(Call + 0.08f, -270f, Ease.Out),
            new Key(Ignite, -230f), new Key(Ignite + 0.07f, -300f, Ease.Out), new Key(Fall, -330f), new Key(Impact, -30f, Ease.In),
            new Key(Lift, -30f), new Key(Small, -110f, Ease.In), new Key(End, 0f, Ease.Out))),
        ("cog", BonePuppet.Channel.X, new MoveCurve(
            new Key(0f, 0f), new Key(Raise, 20f), new Key(Call + 0.08f, 55f, Ease.Out), new Key(Ignite, 45f),
            new Key(Ignite + 0.1f, -90f, Ease.Out), new Key(Fall, -170f, Ease.Linear), new Key(Impact, -280f, Ease.In), new Key(Lift, -260f),
            new Key(Small, -90f), new Key(End, 0f))),
        // The axe arm, thrown out for balance and then flung back behind as the hammer goes over.
        ("arm_upper_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(Raise, -24f, Ease.Out), new Key(Ignite, -30f), new Key(Ignite + 0.08f, -74f, Ease.Out),
            new Key(Fall, -56f), new Key(Impact, 96f, Ease.In), new Key(Lift, 80f), new Key(Small + 0.08f, 0f, Ease.Back),
            new Key(End, 0f))),
        ("arm_lower_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(Raise, -20f, Ease.Out), new Key(Ignite + 0.08f, -46f, Ease.Out), new Key(Impact, 40f, Ease.In),
            new Key(Lift, 30f), new Key(Small + 0.08f, 0f), new Key(End, 0f)))
    ];

    /// <summary>How much of the golden hammer there is: 0 the rig's own, 1 all of it.</summary>
    private static readonly MoveCurve There = new(
        new Key(Call, 0f), new Key(Call + 0.12f, 1f, Ease.Back), new Key(Lift, 1f), new Key(Small, 0f, Ease.In));

    /// <summary>Which way the hammer stands, in degrees from straight up toward the enemies, until it is
    /// let go: its weight tips it back, its rockets shove it forward, it is hauled back once to be thrown.</summary>
    private static readonly MoveCurve Sway = new(
        new Key(Call, -6f), new Key(Call + 0.1f, -24f, Ease.Back), new Key(Ignite, -26f), new Key(Ignite + 0.09f, -7f, Ease.Out),
        new Key(Fall - 0.06f, -9f), new Key(Fall, -20f, Ease.Out));

    /// <summary>How hard the rockets burn: 1 as they hold, more as they drive.</summary>
    private static readonly MoveCurve Burn = new(
        new Key(Ignite, 0f), new Key(Ignite + 0.07f, 1.35f, Ease.Out), new Key(Ignite + 0.16f, 1f), new Key(Fall, 1f),
        new Key(Fall + 0.06f, 1.55f, Ease.Out), new Key(Impact, 1.55f), new Key(Press - 0.05f, 1f), new Key(Press, 1.5f, Ease.Out),
        new Key(Spent - 0.12f, 0.9f), new Key(Spent, 0f, Ease.In));

    // The blasts, behind the hammer: seconds after the blow, where from the middle of the foot (in half foot
    // lengths along the floor, and up), how big against the one in 드릴 브레이크, and how much of its light.
    private static readonly (float After, Vector2 Off, float Size, float Glare)[] Blasts =
    [
        (0f, new Vector2(0f, 0.3f), 1.7f, 0.1f),
        (0.06f, new Vector2(-1.25f, 0.2f), 1.05f, 0f),
        (0.1f, new Vector2(1.3f, 0.2f), 1.1f, 0f),
        (0.2f, new Vector2(0.2f, 0.5f), 1f, 0f)
    ];

    /// <summary>The same for the blasts, which are lit on top of one another: a deeper gold at the top, so
    /// that they do not add up to white.</summary>
    private static readonly FurnacePalette BlastGold = Gold with { Hot = new Color(1f, 0.85f, 0.36f) };

    private sealed class Struck
    {
        public required Node2D Node;
        public Vector2 HomeScale;
        public Vector2 Home;
        public bool Under; // the foot comes down on it
        public float After; // seconds after the blow that it hops, if not
    }

    private struct Puff
    {
        public Vector2 At;
        public Vector2 Going;
        public float Born;
        public float Life;
        public float Size;
        public int Seed;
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
    private readonly Node2D _backOn = new(); // smoke, the rockets' fire, soot, cracks
    private readonly Sprite2D _picture = new() { Centered = false, Visible = false, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
    private readonly Node2D _blastOn = new();
    private readonly BackBufferCopy _flipCopy = new() { CopyMode = BackBufferCopy.CopyModeEnum.Viewport, Visible = false };
    private readonly Node2D _flipOn = new() { Visible = false };
    private readonly Node2D _frontOn = new(); // sparks, gold, rubble
    private readonly ShapeBatch _back = new();
    private readonly ShapeBatch _flip = new();
    private readonly ShapeBatch _front = new();
    private readonly FurnaceBlast[] _blasts;
    private readonly List<Struck> _struckOnes = [];
    private readonly Puff[] _puffs = new Puff[56];
    private readonly Vector2[] _gon = new Vector2[40];

    private Texture2D? _raw;
    private bool _made;
    private float _tall = 0.448f; // the painting's height against its width

    private float _time = -1f;
    private float _last;
    private float _delta;
    private float _drawnAt;
    private float _halt; // seconds left of standing dead still
    private float _flash = 9f; // real seconds since the colours were last turned
    private float _unit = 0.15f; // one rig unit of the Axebot, in screen pixels
    private float _floor;
    private float _fwd = 1f; // which way the enemies are, on screen
    private float _landX; // where the middle of the foot comes down
    private float _flat; // how much of the enemies is left under it, in pixels
    private float _full = 800f; // the hammer's length as it lands, in pixels
    private float _held = 400f; // ...and while it is held up
    private float _lift; // how far the Axebot is off the floor (units)
    private float _drag; // ...and how far along it (units)
    private float _turned; // which way the hammer stood when last drawn
    private float _puffDue;
    private int _puffNext;
    private bool _hid;
    private bool _struck;
    private bool _sized;

    /// <summary>"raise", "call" (the golden hammer is there), "ignite", "fall", "impact", "press" (the
    /// rockets drive it in once more), "spent" (they are out), "lift" (the hammer starts to go), "small"
    /// (it is gone), "end".</summary>
    public event Action<string>? Beat;

    public bool Playing => _time >= 0f;

    public float Clock => _time;

    /// <summary>Whether it has been given its painting.</summary>
    public bool HasPicture => _raw != null;

    public GoldenHammerBlow(Node2D sprite, GodotObject skeleton, BonePuppet puppet, MoveArt art)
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
        foreach ((Node2D node, ShapeBatch shapes) in new[] { (_backOn, _back), (_flipOn, _flip), (_frontOn, _front) })
        {
            node.Connect(CanvasItem.SignalName.Draw, Callable.From(() => shapes.Flush(node)));
        }

        _on.AddChild(_backOn);
        _on.AddChild(_blastOn);
        _on.AddChild(_picture);
        // What reads the screen needs a copy of it made just before.
        _on.AddChild(_flipCopy);
        _on.AddChild(_flipOn);
        _on.AddChild(_frontOn);
        _blasts = Blasts.Select(row => new FurnaceBlast(art) { Glare = row.Glare }).ToArray();
        foreach (FurnaceBlast blast in _blasts)
        {
            blast.SetColours(BlastGold);
            _blastOn.AddChild(blast.Root);
        }
    }

    /// <summary>The move is gold whatever the Axebot's own fire is painted.</summary>
    public void SetColours(FurnacePalette palette)
    {
    }

    /// <summary>The painting of the golden hammer (SuperAxebot/images/moves/golden_hammer.png). Without one
    /// the Axebot goes through the move with the hammer it has.</summary>
    public void SetPicture(Texture2D? picture)
    {
        if (picture == _raw)
        {
            return;
        }

        _raw = picture;
        _made = false;
    }

    // The painting is shown anywhere from a quarter of its size up: it is given smaller copies of itself to
    // be drawn from, the first time it is wanted.
    private void MakePicture()
    {
        if (_made)
        {
            return;
        }

        _made = true;
        Texture2D? use = _raw;
        if (_raw != null)
        {
            try
            {
                Image image = _raw.GetImage();
                if (image != null && !image.IsEmpty())
                {
                    if (image.IsCompressed())
                    {
                        image.Decompress();
                    }

                    image.GenerateMipmaps();
                    use = ImageTexture.CreateFromImage(image);
                }
            }
            catch (Exception)
            {
                use = _raw; // as it is, then
            }
        }

        _picture.Texture = use;
        if (use != null && use.GetWidth() > 0)
        {
            _tall = use.GetHeight() / (float)use.GetWidth();
        }
    }

    /// <summary>Starts the move from the top.</summary>
    /// <param name="targets">The middle of each enemy, on the screen. None brings it down on the floor ahead.</param>
    /// <param name="victims">The enemies' pictures, in the same order: flattened under the foot and let
    /// spring back, or hopped if the foot misses them.</param>
    /// <param name="layer">What to draw on: something in front of everybody. The sprite's own parent if none.</param>
    public void Start(IReadOnlyList<Vector2>? targets = null, IReadOnlyList<Node2D?>? victims = null, Node? layer = null)
    {
        Stop();
        if (!GodotObject.IsInstanceValid(_on) || (layer ?? _sprite.GetParent()) is not { } parent)
        {
            return;
        }

        MakePicture();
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
        float u = _unit;
        float tallest = 1300f * u;
        if (targets is { Count: > 0 })
        {
            float near = targets.Min(aim => aim.X);
            float far = targets.Max(aim => aim.X);
            _landX = 0.5f * (near + far);
            _fwd = _landX >= home.Origin.X ? 1f : -1f;
            // An enemy's middle is about half its height off the floor; a quarter of them is left.
            tallest = targets.Average(aim => Mathf.Clamp(2f * (_floor - aim.Y), 300f * u, 2600f * u));
            _flat = 0.22f * tallest;
        }
        else
        {
            _landX = home.Origin.X + _fwd * Reach * u;
            _flat = 0f;
        }

        // As long as the gap it has to cross (the foot is half way along it), but no taller than leaves its
        // rockets in sight when it is down, and no smaller than a thing to be afraid of; what it then falls
        // short by, the Axebot is taken along (and what it is too long by, the Axebot is shoved back).
        float gap = Mathf.Abs(_landX - home.Origin.X) - ArmLong * u;
        float most = Mathf.Max(LeastLong * u, (0.62f * _floor - _flat) / _tall);
        _full = Mathf.Clamp(gap / (FaceAt.X - GripAt.X), LeastLong * u, most);
        _held = 0.5f * _full; // until it is known how high the hand is (see Draw)

        _struckOnes.Clear();
        for (int i = 0; i < (victims?.Count ?? 0); i++)
        {
            if (victims![i] is not { } victim || !GodotObject.IsInstanceValid(victim))
            {
                continue;
            }

            float where = targets != null && i < targets.Count ? targets[i].X : victim.GlobalPosition.X;
            float off = Mathf.Abs(where - _landX);
            _struckOnes.Add(new Struck
            {
                Node = victim, HomeScale = victim.Scale, Home = victim.Position, Under = off <= (FootHalf + 0.06f) * _full,
                After = 0.02f + off / (26000f * u)
            });
        }

        for (int i = 0; i < _puffs.Length; i++)
        {
            _puffs[i].Life = 0f;
        }

        _lift = 0f;
        _drag = 0f;
        _turned = 0f;
        _puffDue = 0f;
        _struck = false;
        _sized = false;
        _halt = 0f;
        _flash = 9f;
        _time = 0f;
        _last = -0.001f;
        _drawnAt = 0f;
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

        foreach (Struck one in _struckOnes)
        {
            if (GodotObject.IsInstanceValid(one.Node))
            {
                one.Node.Scale = one.HomeScale;
                one.Node.Position = one.Home;
            }
        }

        _struckOnes.Clear();
        if (!GodotObject.IsInstanceValid(_on))
        {
            return; // the layer it was drawn on went, and took it along
        }

        _on.Visible = false;
        _picture.Visible = false;
        _flipCopy.Visible = false;
        _flipOn.Visible = false;
        foreach (FurnaceBlast blast in _blasts)
        {
            blast.Hide();
        }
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

    private static float Smooth(float along) => along * along * (3f - 2f * along);

    // ---- The Axebot's body ------------------------------------------------------------------------------

    public void Pose(float delta)
    {
        if (!Playing)
        {
            return;
        }

        _delta = delta;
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

        // The weight of it, and the rockets roaring in its hand.
        float there = Mathf.Clamp(There.At(t), 0f, 1f);
        float roar = Mathf.Min(Burn.At(t), 1.5f);
        float heavy = there * MoveKit.Window(t, Call, Fall + 0.04f, 0.05f, 0.06f) * (0.55f + 0.75f * roar);
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 91f) * 22f * heavy);
        _puppet.Add(_cog, BonePuppet.Channel.Y, Mathf.Sin(t * 73f + 1f) * 15f * heavy);
        _puppet.Add(_torso, BonePuppet.Channel.Rotation, Mathf.Sin(t * 67f) * 2.4f * heavy);
        _puppet.Add(_headBone, BonePuppet.Channel.Rotation, Mathf.Sin(t * 59f + 2f) * 4f * heavy);
        _puppet.Add(_armL, BonePuppet.Channel.Rotation, Mathf.Sin(t * 83f) * 4.5f * heavy);
        _puppet.Add(_armR, BonePuppet.Channel.Rotation, Mathf.Sin(t * 37f) * 15f * heavy);
        // Rung by the blow, and for as long as the rockets go on driving.
        float rung = t >= Impact ? Mathf.Exp(-(t - Impact) / 0.14f) + 0.35f * roar * MoveKit.Window(t, Impact, Spent, 0.02f, 0.1f) : 0f;
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 127f) * 26f * rung);
        _puppet.Add(_torso, BonePuppet.Channel.Rotation, Mathf.Sin(t * 109f) * 3f * rung);
        _puppet.Add(_headBone, BonePuppet.Channel.Rotation, Mathf.Sin(t * 97f) * 7f * rung);

        // Off its feet and taken along: the body and both feet go together (the rig's forward is its -X).
        _puppet.Add(_cog, BonePuppet.Channel.Y, _lift);
        _puppet.Add(_cog, BonePuppet.Channel.X, -_drag);
        _puppet.Set(_footNear, BonePuppet.Channel.Y, _lift);
        _puppet.Set(_footFar, BonePuppet.Channel.Y, _lift);
        // ...and they dangle.
        float dangling = Mathf.Clamp(_lift / 200f, 0f, 1f);
        _puppet.Set(_footNear, BonePuppet.Channel.X, -_drag + Mathf.Sin(t * 23f) * 70f * dangling);
        _puppet.Set(_footFar, BonePuppet.Channel.X, -_drag - Mathf.Sin(t * 23f + 1f) * 70f * dangling);

        // The rig's own hammer makes way for the golden one.
        bool big = t >= Call && t < Small && _picture.Texture != null;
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
                     (0.02f, "raise"), (Call, "call"), (Ignite, "ignite"), (Fall, "fall"), (Press, "press"), (Spent, "spent"), (Lift, "lift"),
                     (Small, "small")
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
        float passed = Mathf.Max(0f, t - _drawnAt);
        _drawnAt = t;
        Transform2D sprite = _sprite.GetGlobalTransform();

        // The hand, and where the rig's own hammer is from it.
        Vector2 own = sprite * _puppet.Where(_hammerBone);
        Vector2 grip = (sprite * _puppet.Where(_forearm)).Lerp(own, GripOn);
        Vector2 ownWay = own - grip;
        float ownTurn = Mathf.Atan2(_fwd * ownWay.X, -ownWay.Y);

        // ---- Off its feet, and along --------------------------------------------------------------------
        // Down, the hammer lies with its handle level and its foot on what is left of the enemies: the hand
        // that holds it has to be where that puts the grip, and the Axebot with it.
        Vector2 want = new(_landX - _fwd * (FaceAt.X - GripAt.X) * _full, _floor - _flat - (FaceAt.Y - GripAt.Y) * _tall * _full);
        float taken = Smooth(MoveKit.Window(t, Fall + 0.04f, Small, Impact - Fall - 0.04f, Small - Lift));
        float along = Smooth(MoveKit.Window(t, Fall + 0.04f, End - 0.06f, Impact - Fall - 0.04f, End - 0.06f - Lift));
        float needUp = Mathf.Clamp((grip.Y + _lift * u - want.Y) / u, 0f, MostLift);
        float needOn = Mathf.Clamp(_fwd * (want.X - (grip.X - _fwd * _drag * u)) / u, -MostShove, MostDrag);
        // It hops back to its place when the hammer is gone.
        float hop = t > Lift ? Mathf.Sin(Mathf.Pi * Mathf.Clamp((t - Lift) / (End - 0.06f - Lift), 0f, 1f)) : 0f;
        _lift = taken * needUp + hop * Mathf.Min(360f, 0.25f * Mathf.Abs(needOn) + 120f);
        _drag = along * needOn;

        // ---- The hammer ----------------------------------------------------------------------------------
        if (!_sized && t >= Call)
        {
            // Held up, it has to stay in sight over the Axebot's head: as long as there is room for above
            // the hand (which is about to be driven about this much lower by its weight).
            _sized = true;
            _held = Mathf.Clamp((grip.Y + 300f * u - 0.03f * _floor) / (1f - GripAt.X), 1800f * u, 0.6f * _full);
        }
        else if (t > Call + 0.1f && t < Fall)
        {
            // ...and, once the hand is where the weight has put it, eased to the room there really is.
            float fits = Mathf.Clamp((grip.Y - 0.03f * _floor) / (1f - GripAt.X), 1800f * u, 0.6f * _full);
            _held = Mathf.Lerp(_held, fits, 1f - Mathf.Exp(-passed * 9f));
        }

        float there = There.At(t);
        float over = Mathf.Clamp((t - Fall) / (Impact - Fall), 0f, 1f);
        bool big = t >= Call && t < Small;
        float mine = Mathf.Lerp(Mathf.DegToRad(Sway.At(t)), Mathf.Pi * 0.5f, Mathf.Pow(over, 2.3f));
        float burn = t >= Ignite && t < Spent ? Burn.At(t) : 0f;
        // Shoved about by its rockets while it is held.
        mine += Mathf.DegToRad(1.6f) * Mathf.Sin(t * 61f) * burn * (1f - over);
        if (t > Impact)
        {
            // It bounces a hair on what it hit, and again as the rockets drive it in.
            mine -= 0.045f * Mathf.Exp(-(t - Impact) / 0.06f) * Mathf.Abs(Mathf.Sin((t - Impact) * 44f));
            if (t > Press)
            {
                mine += 0.02f * Mathf.Exp(-(t - Press) / 0.05f) * Mathf.Abs(Mathf.Sin((t - Press) * 50f));
            }
        }

        float turn = Mathf.LerpAngle(ownTurn, mine, MoveKit.Window(t, Call, Small + 0.001f, 0.06f, Small - Lift));
        float rate = passed > 0f ? Mathf.Clamp((turn - _turned) / passed, -40f, 40f) : 0f;
        _turned = turn;
        float length = Mathf.Lerp(OwnLong * u, Mathf.Lerp(_held, _full, Mathf.Pow(over, 1.6f)), there);
        Vector2 way = new(_fwd * Mathf.Sin(turn), -Mathf.Cos(turn));
        Vector2 strike = Strike(turn);
        // Trembling with its rockets, and rung by the blow.
        float shake = (5f + 12f * burn) * u * MoveKit.Window(t, Call, Fall, 0.05f, 0.05f) + (t >= Impact ? 34f * u * Mathf.Exp(-(t - Impact) / 0.1f) : 0f)
                      + (t >= Press ? 20f * u * Mathf.Exp(-(t - Press) / 0.08f) : 0f);
        Vector2 corner = grip - way * GripAt.X * length - strike * GripAt.Y * _tall * length
                         + new Vector2(Mathf.Sin(t * 131f), Mathf.Sin(t * 113f + 1f)) * shake;
        Vector2 Put(float across, float down) => corner + way * across * length + strike * down * _tall * length;

        _picture.Visible = big && _picture.Texture != null;
        if (_picture.Visible)
        {
            float scale = length / _picture.Texture!.GetWidth();
            _picture.Transform = new Transform2D(way * scale, strike * scale, corner);
        }

        // ---- Its rockets ---------------------------------------------------------------------------------
        float fire = (0.62f * _held + 0.4f * length) * _tall * burn;
        float mouth = BellHalf * length;
        Vector2 Tip(int bell) => Put(Bells[bell], BellTop) - Strike(turn - rate * 0.045f) * fire * 0.8f;
        if (big && burn > 0f)
        {
            // Smoke is left where the fire ended, and stays there.
            _puffDue += passed * 80f;
            while (_puffDue >= 1f)
            {
                _puffDue -= 1f;
                int bell = _puffNext % Bells.Length;
                ref Puff puff = ref _puffs[_puffNext % _puffs.Length];
                Vector2 back = -Strike(turn - rate * 0.045f);
                puff.At = Tip(bell) + back.Orthogonal() * (Hash(_puffNext, 81) - 0.5f) * mouth * 2f;
                puff.Going = back * (700f + 1300f * Hash(_puffNext, 82)) * u * Mathf.Sqrt(length / _held) + new Vector2(0f, -260f * u);
                puff.Born = t;
                puff.Life = 0.34f + 0.3f * Hash(_puffNext, 83);
                puff.Size = (1.3f + 1.2f * Hash(_puffNext, 84)) * mouth;
                puff.Seed = _puffNext;
                _puffNext++;
            }
        }
        else if (big && t >= Spent && t < Lift)
        {
            // Spent, they smoke.
            _puffDue += passed * 26f;
            while (_puffDue >= 1f)
            {
                _puffDue -= 1f;
                ref Puff puff = ref _puffs[_puffNext % _puffs.Length];
                puff.At = Put(Bells[_puffNext % Bells.Length], BellTop);
                puff.Going = -strike * (300f + 500f * Hash(_puffNext, 85)) * u + new Vector2((Hash(_puffNext, 86) - 0.5f) * 500f * u, -300f * u);
                puff.Born = t;
                puff.Life = 0.3f + 0.25f * Hash(_puffNext, 87);
                puff.Size = (0.9f + 0.8f * Hash(_puffNext, 88)) * mouth;
                puff.Seed = -_puffNext - 1;
                _puffNext++;
            }
        }

        for (int i = 0; i < _puffs.Length; i++)
        {
            ref Puff puff = ref _puffs[i];
            if (puff.Life <= 0f)
            {
                continue;
            }

            float age = (t - puff.Born) / puff.Life;
            if (age is < 0f or >= 1f)
            {
                puff.Life = age >= 1f ? 0f : puff.Life;
                continue;
            }

            // Slowing as it goes; swelling, then shrinking away.
            float gone = age * (2f - age) * 0.5f * puff.Life;
            float size = puff.Size * Mathf.Min(1f, 0.35f + age * 4f) * Mathf.Pow(1f - age, 0.6f);
            bool cold = puff.Seed < 0;
            Color colour = cold || age > 0.3f ? new Color(Smoke, 0.72f) : age > 0.12f ? new Color(Gold.Deep.Lerp(Smoke, 0.45f), 0.85f) : Gold.Deep;
            int seed = Mathf.Abs(puff.Seed);
            Chunk(_back, puff.At + puff.Going * gone, size, Hash(seed, 89) * 6f + age * (Hash(seed, 90) - 0.5f) * 5f, 900 + seed % 40, colour);
        }

        if (big && burn > 0f)
        {
            for (int bell = 0; bell < Bells.Length; bell++)
            {
                float mine_ = fire * (0.86f + 0.14f * Mathf.Sin(t * 57f + bell * 2.1f)) * (bell == 1 ? 1.12f : 1f);
                Flame(Put(Bells[bell], BellTop + 0.03f), turn, rate, mouth, mine_, bell * 1.9f, t);
            }

            // They light with a bang.
            float lit = t - Ignite;
            if (lit < 0.12f)
            {
                float out_ = MoveCurve.Shape(lit / 0.1f, Ease.Out);
                for (int bell = 0; bell < Bells.Length; bell++)
                {
                    Vector2 at = Put(Bells[bell], BellTop) - strike * mouth * 1.2f;
                    Star(_front, at, mouth * (1.6f + 3.2f * out_) * (1f - lit / 0.12f), 0.45f, 6, bell + lit * 9f, 40 + bell, Gold.Hot);
                }

                Ring(_back, Put(Bells[1], BellTop), mouth * (3f + 9f * out_), 8, 0.3f, 90f * u * (1f - lit / 0.12f), new Color(Gold.Mid, 0.9f));
            }
        }

        // ---- It is called ---------------------------------------------------------------------------------
        float called = t - Call;
        if (called is >= 0f and < 0.2f)
        {
            // A burst of gold where the hammer was, thrown off as the golden one swells out of it.
            float out_ = MoveCurve.Shape(called / 0.16f, Ease.Out);
            float left = 1f - called / 0.2f;
            Vector2 at = Put(HeadAt.X, HeadAt.Y);
            float reach = _held * _tall;
            if (called < 0.09f)
            {
                Star(_front, at, reach * (0.45f + 0.75f * out_), 0.5f, 8, 0.4f, 21, Gold.Mid);
                Star(_front, at, reach * (0.3f + 0.4f * out_), 0.5f, 8, 0.9f, 22, Gold.Hot);
            }

            Ring(_back, at, reach * (0.7f + 1.3f * out_), 8, 0.2f, 130f * u * left, new Color(Gold.Mid, 0.9f));
            for (int k = 0; k < 12; k++)
            {
                Vector2 dart = Vector2.FromAngle(Mathf.Tau * (k + Hash(k, 23)) / 12f);
                float far = reach * (0.7f + (0.8f + 1.1f * Hash(k, 24)) * out_);
                float size = (60f + 70f * Hash(k, 25)) * u * left;
                Diamond(_front, at + dart * far, dart * size * 2.8f, dart.Orthogonal() * size * 0.6f, k % 3 == 0 ? Gold.Hot : Gold.Mid);
            }
        }

        // Gold: it glints, here and there, while it is held up.
        if (big && t < Fall)
        {
            for (int k = 0; k < Glints.Length; k++)
            {
                float shown = (t - (Call + 0.1f + 0.11f * k)) / 0.16f;
                float again = (t - (Ignite + 0.12f + 0.07f * k)) / 0.14f;
                float lit = shown is > 0f and < 1f ? Mathf.Sin(Mathf.Pi * shown) : again is > 0f and < 1f ? 0.8f * Mathf.Sin(Mathf.Pi * again) : 0f;
                if (lit > 0f)
                {
                    // The second time round, somewhere else on it.
                    Vector2 where = Glints[(k + (again > 0f ? 2 : 0)) % Glints.Length];
                    Glint(Put(where.X, where.Y), (0.16f + 0.04f * k) * _held * _tall * lit, 0.35f + t * 3f);
                }
            }
        }

        // ---- It goes --------------------------------------------------------------------------------------
        float going = t - Lift;
        if (going is >= 0f and < Small - Lift + 0.14f)
        {
            // Motes of gold left where it was, drawn in after it.
            float shrunk = Mathf.Clamp(going / (Small - Lift), 0f, 1f);
            for (int k = 0; k < 14; k++)
            {
                float born = 0.01f * k;
                float age = (going - born) / 0.22f;
                if (age is <= 0f or >= 1f)
                {
                    continue;
                }

                Vector2 from = new Vector2(_landX + (Hash(k, 91) - 0.5f) * 2.2f * FootHalf * _full, _floor - _flat - Hash(k, 92) * _tall * _full * 0.9f);
                Vector2 at = from.Lerp(grip, Smooth(age) * 0.85f) + new Vector2(0f, -200f * u * age);
                float size = (50f + 60f * Hash(k, 93)) * u * Mathf.Sin(Mathf.Pi * age);
                Glint(at, size * 2.2f, Hash(k, 94) * 3f + age * 4f, k % 2 == 0 ? Gold.Hot : Gold.Mid);
            }

            if (shrunk >= 1f)
            {
                float pop = (going - (Small - Lift)) / 0.14f;
                Star(_front, own, 420f * u * (0.5f + pop) * (1f - pop), 0.45f, 6, 0.2f + pop, 97, Gold.Hot);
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
            float foot = FootHalf * _full;
            for (int i = 0; i < Blasts.Length; i++)
            {
                if (Crossed(Impact + Blasts[i].After))
                {
                    Vector2 off = new(Blasts[i].Off.X * foot * _fwd, -Blasts[i].Off.Y * foot - _flat * 0.5f);
                    _blasts[i].Go(struck + off, u * Blasts[i].Size);
                }
            }

            Rubble(t - Impact, struck, u, foot);
        }

        foreach (FurnaceBlast blast in _blasts)
        {
            blast.Update(_delta);
        }

        // ---- The enemies ---------------------------------------------------------------------------------
        foreach (Struck one in _struckOnes)
        {
            if (!GodotObject.IsInstanceValid(one.Node) || !_struck)
            {
                continue;
            }

            if (one.Under)
            {
                // Flat while the hammer is on it; let go, it springs up past its height and settles.
                float tall = 0.24f;
                if (t >= Press && t < Lift)
                {
                    tall -= 0.07f * Mathf.Exp(-(t - Press) / 0.1f);
                }
                else if (t >= Lift)
                {
                    float free = t - Lift;
                    tall = 1f - 0.76f * Mathf.Exp(-free / 0.085f) * Mathf.Cos(free * 27f);
                }

                float wide = 1f + 0.55f * (1f - tall);
                float shiver = t < Lift ? 0.025f * Mathf.Sin(t * 90f) : 0f;
                one.Node.Scale = one.HomeScale * new Vector2(Mathf.Max(wide, 0.7f), Mathf.Max(tall + shiver, 0.1f));
            }
            else
            {
                // Thrown up by the floor, and again by the second shove.
                float up = Mathf.Clamp((t - Impact - one.After) / 0.3f, 0f, 1f);
                float again = Mathf.Clamp((t - Press - one.After) / 0.2f, 0f, 1f);
                one.Node.Position = one.Home + new Vector2(0f, -(Mathf.Sin(Mathf.Pi * up) * 260f + Mathf.Sin(Mathf.Pi * again) * 90f) * u);
            }
        }

        // ---- The colours turned --------------------------------------------------------------------------
        bool turned = _flash < FlipFor;
        _flipCopy.Visible = turned;
        _flipOn.Visible = turned;
        if (turned)
        {
            Star(_flip, struck + new Vector2(0f, -_flat), _full * 0.66f, 0.5f, 9, 0.3f, 91, Colors.White);
            _flipOn.QueueRedraw();
        }

        _backOn.QueueRedraw();
        _frontOn.QueueRedraw();
    }

    /// <summary>The way the striking foot faces when the hammer stands this far over.</summary>
    private Vector2 Strike(float turn) => new(_fwd * Mathf.Cos(turn), Mathf.Sin(turn));

    /// <summary>One rocket's fire, out of the back of the head: three coats on a burnt edge, widest a little
    /// way out and drawn to a point, swaying down its length, with bright knots running out along its
    /// middle. It lags behind the bell as the hammer swings.</summary>
    /// <param name="from">The bell's mouth.</param>
    /// <param name="turn">How far over the hammer stands.</param>
    /// <param name="rate">How fast it is going over (radians a second).</param>
    /// <param name="half">Half the mouth's width.</param>
    /// <param name="length">How long the fire is.</param>
    private void Flame(Vector2 from, float turn, float rate, float half, float length, float seed, float t)
    {
        const int Cuts = 9;
        const float Lag = 0.045f; // seconds its far end is behind its near end
        for (int coat = 0; coat < 3; coat++)
        {
            float reach = coat == 0 ? 1.06f : coat == 1 ? 0.92f : 0.7f;
            float fat = coat == 0 ? 1.3f : coat == 1 ? 1f : 0.62f;
            Color colour = coat == 0 ? new Color(Gold.Crust, 0.9f) : coat == 1 ? Gold.Deep : Gold.Mid;
            Vector2 at = from;
            Vector2 lastLeft = from;
            Vector2 lastRight = from;
            float step = length * reach / Cuts;
            for (int k = 0; k <= Cuts; k++)
            {
                float along = k / (float)Cuts;
                float whole = along * reach;
                Vector2 heading = -Strike(turn - rate * Lag * whole);
                Vector2 side = heading.Orthogonal();
                if (k > 0)
                {
                    at += heading * step;
                }

                float sway = Mathf.Sin(whole * 10f - t * 46f + seed) * half * 0.42f * whole;
                float wide = half * fat * (1f + 0.6f * Mathf.Sin(Mathf.Min(whole / 0.22f, 1f) * Mathf.Pi * 0.5f)) * Mathf.Pow(1f - along, 0.72f);
                Vector2 left = at + side * (sway - wide);
                Vector2 right = at + side * (sway + wide);
                if (k > 0)
                {
                    _back.Quad(lastLeft, lastRight, right, left, colour);
                }

                lastLeft = left;
                lastRight = right;
            }
        }

        // The knots in it, running out.
        for (int k = 0; k < 4; k++)
        {
            float along = 0.03f + 0.56f * ((k / 4f + t * 3.4f + seed * 0.13f) % 1f);
            Vector2 heading = -Strike(turn - rate * Lag * along);
            Vector2 at = from + heading * length * along + heading.Orthogonal() * Mathf.Sin(along * 10f - t * 46f + seed) * half * 0.42f * along;
            // (Gone with the fire as it dies.)
            float size = half * (0.74f - 0.7f * along) * Mathf.Min(1f, length / (half * 9f));
            Diamond(_back, at, heading * size * 2.1f, heading.Orthogonal() * size, Gold.Hot);
        }
    }

    /// <summary>What the blow does: fire driven out from under the foot both ways and up past the head,
    /// cracks of gold running out across the floor, slabs of it stood on edge, rings of dust, lumps of gold
    /// thrown up to come down again.</summary>
    /// <param name="foot">Half the foot's length, in pixels.</param>
    private void Rubble(float age, Vector2 at, float u, float foot)
    {
        if (age >= RubbleFor)
        {
            return;
        }

        float gone = 1f - Mathf.SmoothStep(RubbleFor - 0.35f, RubbleFor, age);

        // ---- Cracks -------------------------------------------------------------------------------------
        float run = MoveCurve.Shape(age / 0.09f, Ease.Out);
        float glow = 1f - Mathf.SmoothStep(0.3f, 0.95f, age);
        for (int i = 0; i < 10; i++)
        {
            // Along the floor both ways, and a few toward and away from whoever is looking.
            float side = i % 2 == 0 ? 1f : -1f;
            Vector2 heading = new Vector2(side * (0.5f + 0.5f * Hash(i, 31)), Mathf.Lerp(-0.5f, 1f, Hash(i, 32))).Normalized();
            float length = (1900f + 2800f * Hash(i, 33)) * u * run;
            Vector2 from = at + new Vector2(side * foot * (0.5f + 0.5f * Hash(i, 34)), 0f);
            const int Bends = 6;
            for (int k = 1; k <= Bends; k++)
            {
                float along = k / (float)Bends;
                Vector2 jog = heading.Orthogonal() * (Hash(i * 7 + k, 35) - 0.5f) * 620f * u * (k == Bends ? 0.3f : 1f);
                Vector2 to = at + new Vector2(side * foot * 0.6f + heading.X * length * along + jog.X, (heading.Y * length * along + jog.Y) * 0.3f);
                float width = (160f - 110f * along) * u;
                _back.Line(from, to, new Color(Soot, gone), width);
                if (glow > 0f)
                {
                    _back.Line(from, to, new Color(Gold.Mid.Lerp(Gold.Deep, 1f - glow), Mathf.Min(1f, glow * 2f)), width * 0.55f);
                }

                from = to;
            }
        }

        // ---- Slabs of the floor, stood on edge ------------------------------------------------------------
        float stood = MoveCurve.Shape(age / 0.08f, Ease.Out) * (1f - Mathf.SmoothStep(0.5f, 0.95f, age));
        for (int i = 0; i < 6; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            float off = foot + (120f + 520f * (i / 2)) * u + 200f * u * Hash(i, 41);
            float wide = (560f + 380f * Hash(i, 42)) * u;
            float deep = (170f + 120f * Hash(i, 43)) * u;
            float tilt = (0.5f + 0.5f * Hash(i, 44)) * stood * (1f - 0.22f * (i / 2));
            // Hinged at the edge nearest the blow; the far edge comes up.
            Vector2 hinge = at + new Vector2(side * off, (Hash(i, 45) - 0.3f) * 90f * u);
            Vector2 along = new Vector2(side * Mathf.Cos(tilt), -Mathf.Sin(tilt)) * wide;
            Vector2 down = new Vector2(side * Mathf.Sin(tilt), Mathf.Cos(tilt)) * deep;
            _front.Quad(hinge - down * 0.14f, hinge + along - down * 0.14f, hinge + along + down, hinge + down, new Color(Edge, gone));
            _front.Quad(hinge, hinge + along, hinge + along + down * 0.86f, hinge + down * 0.86f, new Color(Rock, gone));
            _front.Quad(hinge, hinge + along, hinge + along + down * 0.3f, hinge + down * 0.3f, new Color(RockLight.Lerp(Gold.Mid, 0.5f * glow), gone));
        }

        // ---- Rings of dust along the floor, at the blow and at the second shove -----------------------------
        for (int ring = 0; ring < 3; ring++)
        {
            float wave = (age - (ring == 2 ? Press - Impact : 0.07f * ring)) / 0.36f;
            if (wave is <= 0f or >= 1f)
            {
                continue;
            }

            float out_ = MoveCurve.Shape(wave, Ease.Out);
            _back.Place(new Transform2D(0f, new Vector2(1f, 0.17f), 0f, at));
            _back.Arc(Vector2.Zero, foot * 1.1f + (900f + 3400f * out_) * u, 0f, Mathf.Tau, 28, new Color(Gold.Mid.Lerp(Smoke, 0.45f), 0.7f),
                (300f - 80f * ring) * u * (1f - wave));
            _back.Unplace();
        }

        // ---- Fire driven out from under the foot ------------------------------------------------------------
        for (int shove = 0; shove < 2; shove++)
        {
            float since = age - (shove == 0 ? 0f : Press - Impact);
            float lasts = shove == 0 ? 0.22f : 0.14f;
            if (since < 0f || since >= lasts)
            {
                continue;
            }

            float grow = 0.6f + 0.4f * MoveCurve.Shape(since / 0.08f, Ease.Out);
            float thin = 1f - Mathf.SmoothStep(lasts * 0.3f, lasts, since);
            float scale = shove == 0 ? 1f : 0.62f;
            for (int coat = 0; coat < 4; coat++)
            {
                Color colour = coat == 0 ? Soot : coat == 1 ? Gold.Deep : coat == 2 ? Gold.Mid : Gold.Hot;
                float reach = (coat == 0 ? 1.18f : 1f - 0.24f * (coat - 1)) * grow * scale;
                for (int i = 0; i < 18; i++)
                {
                    float side = i % 2 == 0 ? 1f : -1f;
                    // Most low along the floor; some up past the sides of the head.
                    float rise = i < 2 ? 0f : Mathf.Lerp(-0.06f, 1.25f, Hash(i, 61 + shove) * Hash(i, 60) + 0.25f * Hash(i, 59));
                    Vector2 dart = new Vector2(side * Mathf.Cos(rise), -Mathf.Sin(rise));
                    Vector2 root = at + new Vector2(side * foot * (0.7f + 0.3f * Hash(i, 63)), -_flat * 0.5f);
                    float far = (i < 2 ? 3600f : 1300f + 1900f * Hash(i, 62 + shove)) * u * reach;
                    Vector2 wide = dart.Orthogonal() * (200f - 26f * coat) * u * thin * scale;
                    (coat == 0 ? _back : _front).Triangle(root - wide, root + dart * far, root + wide, colour);
                }
            }
        }

        // ---- Lumps of gold --------------------------------------------------------------------------------
        float gravity = 15000f * u;
        for (int i = 0; i < 18; i++)
        {
            float life = age / (0.75f + 0.3f * Hash(i, 71));
            if (age < 0.02f || life >= 1f)
            {
                continue;
            }

            float side = i % 2 == 0 ? 1f : -1f;
            float turn = Mathf.Lerp(0.5f, 1.35f, Hash(i, 72));
            float speed = (3000f + 5200f * Hash(i, 73)) * u;
            Vector2 velocity = new Vector2(side * Mathf.Cos(turn), -Mathf.Sin(turn)) * speed;
            Vector2 from = at + new Vector2(side * foot * (0.8f + 0.4f * Hash(i, 74)), -20f * u);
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
            float big = (80f + 130f * Hash(i, 77)) * u * (1f - Mathf.SmoothStep(0.8f, 1f, life));
            if (i % 3 == 0)
            {
                Chunk(_front, where, big, spin, 700 + i, Rock);
            }
            else
            {
                Chunk(_front, where, big * 1.25f, spin, 700 + i, Gold.Crust);
                Chunk(_front, where, big, spin, 700 + i, i % 3 == 1 ? Gold.Mid : Gold.Deep);
                Chunk(_front, where - new Vector2(big, big) * 0.18f, big * 0.42f, spin + 1f, 740 + i, Gold.Hot);
            }
        }
    }

    // ---- Shapes ------------------------------------------------------------------------------------------

    private static void Diamond(ShapeBatch to, Vector2 at, Vector2 along, Vector2 across, Color colour) =>
        to.Quad(at - along, at - across, at + along, at + across, colour);

    /// <summary>A four-pointed glint: two thin diamonds crossed, one longer than the other.</summary>
    private void Glint(Vector2 at, float size, float turn, Color? colour = null)
    {
        if (size <= 0f)
        {
            return;
        }

        Vector2 arm = Vector2.FromAngle(turn);
        Diamond(_front, at, arm * size, arm.Orthogonal() * size * 0.13f, colour ?? Gold.Hot);
        Diamond(_front, at, arm.Orthogonal() * size * 0.62f, arm * size * 0.11f, colour ?? Gold.Hot);
    }

    /// <summary>A star of sharp points round a middle: every other corner pulled in, each point a little
    /// longer or shorter than the next.</summary>
    private void Star(ShapeBatch to, Vector2 at, float radius, float inner, int points, float turn, int seed, Color colour)
    {
        if (radius <= 0f)
        {
            return;
        }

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

    /// <summary>A lump with seven very uneven corners: a clod of smoke, a stone, a nugget.</summary>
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
