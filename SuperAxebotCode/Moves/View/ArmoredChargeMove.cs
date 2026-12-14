using Godot;
using static SuperAxebot.SuperAxebotCode.Moves.View.BonePuppet.Channel;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>철벽 돌격. One planted kick and one hit. The companion turns about its waist, never its
/// feet, and keeps its full size all the way around the backwards roll.</summary>
public sealed class ArmoredChargeMove : IAxebotMove
{
    private const float Kick = 0.35f, Launch = 0.41f;
    public const float HitTime = 0.65f;
    private const float Release = 0.73f, Bounce = 1.045f, Roll = 1.245f, Plant = 1.46f;
    public const float Length = 1.76f;

    private static readonly StringName BeforePose = "before_world_transforms_change";
    private static readonly Vector2 Pivot = new(0f, -1300f);
    private static readonly (float Time, string Name)[] Beats =
    [
        (Kick, "kick"), (Launch, "launch"), (HitTime, "hit"), (Bounce, "bounce"),
        (Roll, "roll"), (Plant, "plant")
    ];

    // On this rig -X is forward. Keep the far foot pinned, cock the near knee, then drive
    // the hip and heel through together. The upper body and the axe counterbalance the boot.
    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Kicker =
    [
        ("cog", X, new(new(0, 0), new(.15f, 85), new(.27f, -315), new(Kick, -626, Ease.Out),
            new(.5f, -642), new(.67f, -180), new(.78f, 42), new(.97f, 0))),
        ("cog", Y, new(new(0, 0), new(.17f, -226), new(.3f, -82), new(Kick, -115),
            new(.47f, -89), new(.62f, -48), new(.765f, -168, Ease.In), new(.97f, 0, Ease.Out))),
        ("body", Rotation, new(new(0, 0), new(.16f, 15), new(.275f, 4), new(Kick, -21, Ease.Out),
            new(.5f, -24), new(.765f, 11), new(1.01f, 0))),
        ("head", Rotation, new(new(0, 0), new(.18f, 7), new(.28f, -10), new(.38f, 14),
            new(.56f, 18), new(.8f, 5), new(1.08f, 0))),
        ("leg_ik_r", X, new(new(.085f, 0), new(.18f, 210), new(.287f, -798, Ease.In),
            new(Kick, -2115, Ease.Out), new(.511f, -2180), new(.66f, -735), new(.76f, 0))),
        ("leg_ik_r", Y, new(new(.085f, 0), new(.19f, 447), new(.283f, 677),
            new(Kick, 1085, Ease.Out), new(.51f, 1130), new(.65f, 585), new(.76f, 0, Ease.In))),
        ("leg_ik_r", Rotation, new(new(.09f, 0), new(.2f, 36), new(.28f, 25), new(Kick, -62),
            new(.51f, -64), new(.675f, 18), new(.76f, 0))),
        ("arm_upper_r", Rotation, new(new(0, 0), new(.165f, -20), new(.257f, 17), new(.365f, 122, Ease.Out),
            new(.48f, 131), new(.655f, 65), new(.81f, -7), new(1.05f, 0))),
        ("arm_lower_r", Rotation, new(new(0, 0), new(.18f, -19), new(.28f, 23), new(.4f, 35), new(.54f, 28),
            new(.83f, -16), new(1.06f, 0))),
        ("axe", Rotation, new(new(0, 0), new(.195f, 8), new(.415f, 31), new(.9f, -8), new(1.1f, 0))),
        ("arm_upper_l", Rotation, new(new(0, 0), new(.15f, 24), new(.34f, -31), new(.48f, -29),
            new(.765f, 12), new(1f, 0))),
        ("arm_lower_l", Rotation, new(new(0, 0), new(.175f, 17), new(.36f, 23),
            new(.505f, 21), new(.785f, 11), new(1.04f, 0)))
    ];

    // The head lags the kick. Guard the face on impact, fold both knees for the somersault,
    // open the leading foot first, then catch the weight with a deep bend and a small overshoot.
    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Rider =
    [
        ("cog", Y, new(new(.11f, 0), new(.33f, -128), new(.43f, -32), new(.57f, 0),
            new(HitTime, -135, Ease.In), new(.8f, 0), new(1.35f, 0),
            new(Plant + .03f, -278, Ease.In), new(1.66f, 28, Ease.Out), new(Length, 0))),
        ("body", Rotation, new(new(.11f, 0), new(.33f, 12), new(.403f, -14, Ease.Out),
            new(.57f, 6), new(HitTime, 13), new(.84f, 22), new(1.28f, 26),
            new(1.38f, 12), new(1.5f, 23), new(1.66f, -5), new(Length, 0))),
        ("head", Rotation, new(new(.12f, 0), new(.33f, 11), new(.425f, -22), new(.58f, -13),
            new(HitTime, 10), new(.85f, 20), new(1.36f, 19), new(1.535f, 8), new(1.68f, -8), new(Length, 0))),
        ("leg_ik_r", X, new(new(.34f, 0), new(.54f, 137), new(.68f, 94), new(.92f, -467),
            new(1.29f, -440), new(1.425f, 135), new(1.52f, 0))),
        ("leg_ik_r", Y, new(new(.36f, 0), new(.56f, 325), new(.68f, 175), new(.95f, 769),
            new(1.265f, 764), new(1.41f, 360), new(Plant, 0, Ease.In))),
        ("leg_ik_r", Rotation, new(new(.38f, 0), new(.54f, 32), new(.93f, -24), new(1.31f, -26), new(Plant, 0))),
        ("leg_l_ik", X, new(new(.36f, 0), new(.54f, 615), new(.69f, 569), new(.89f, 205),
            new(1.28f, 206), new(1.4f, -83), new(1.51f, 0))),
        ("leg_l_ik", Y, new(new(.36f, 0), new(.56f, 625), new(.71f, 538), new(.94f, 677),
            new(1.25f, 665), new(1.435f, 0, Ease.In))),
        ("leg_l_ik", Rotation, new(new(.36f, 0), new(.58f, 17), new(.94f, -32), new(1.25f, -32), new(1.435f, 0))),
        ("arm_upper_r", Rotation, new(new(.11f, 0), new(.33f, 22), new(.44f, -39), new(.6f, 12),
            new(HitTime, 25), new(.93f, 43), new(1.29f, 41), new(1.5f, -26), new(1.67f, 6), new(Length, 0))),
        ("arm_lower_r", Rotation, new(new(.15f, 0), new(.35f, 23), new(.435f, -19),
            new(.6f, 48), new(.94f, 55), new(1.31f, 55), new(1.51f, -16), new(Length, 0))),
        ("axe", Rotation, new(new(.18f, 0), new(.4f, -22), new(.63f, 24), new(.95f, 18),
            new(1.33f, 11), new(1.535f, -21), new(Length, 0))),
        ("arm_upper_l", Rotation, new(new(.11f, 0), new(.33f, -19), new(.45f, -26),
            new(.6f, 13), new(.87f, 35), new(1.31f, 34), new(1.47f, -23), new(1.66f, 5), new(Length, 0))),
        ("arm_lower_l", Rotation, new(new(.18f, 0), new(.38f, -20), new(.57f, 33),
            new(.89f, 52), new(1.315f, 48), new(1.505f, -9), new(Length, 0)))
    ];

    private static readonly MoveCurve Turn = new(new(Kick, 0), new(Launch, 9), new(.57f, 46, Ease.Out),
        new(HitTime, 59, Ease.Linear), new(Release, 63), new(.85f, -7, Ease.Linear),
        new(Bounce, -130, Ease.Linear), new(Roll, -236, Ease.Linear),
        new(1.39f, -324, Ease.Linear), new(Plant, -360, Ease.Linear), new(1.54f, -372), new(Length, -360));
    private readonly Node2D _hero;
    private readonly BonePuppet _rig;
    private readonly int[] _bones;
    private Node2D? _buddy, _front, _floor;
    private BonePuppet? _rider;
    private int[] _riderBones = [];
    private GodotObject? _shadow;
    private Color _shade;
    private Callable _hook;
    private Vector2 _position, _scale, _home, _seat, _impact, _centre, _first, _second;
    private float _rotation, _skew, _winding;
    private int _z;
    private Transform2D _toParent;
    private FurnacePalette _palette = FurnacePalette.From(FurnacePalette.FactoryGlow);
    private readonly ShapeBatch _ink = new();

    public bool Playing { get; private set; }
    public float Clock { get; private set; }
    public event Action<string>? Beat;

    public ArmoredChargeMove(Node2D hero, BonePuppet rig)
    {
        _hero = hero;
        _rig = rig;
        _bones = Kicker.Select(k => rig.Bone(k.Bone)).ToArray();
    }

    public void SetColours(FurnacePalette palette) => _palette = palette;

    public void Start(Node2D buddy, Vector2 target, Node? layer)
    {
        Stop();
        _buddy = buddy;
        _position = buddy.Position;
        _rotation = buddy.Rotation;
        _scale = buddy.Scale;
        _skew = buddy.Skew;
        _z = buddy.ZIndex;
        Transform2D home = buddy.GlobalTransform;
        float side = target.X >= _hero.GlobalPosition.X ? 1f : -1f;
        float unit = Mathf.Max(home.Y.Length(), .001f);
        Transform2D stage = new(Vector2.Right * (unit * side), Vector2.Down * unit, _hero.GlobalPosition);
        Transform2D local = stage.AffineInverse();
        _toParent = buddy.Transform * home.AffineInverse() * stage;
        _winding = Mathf.Sign(_toParent.Determinant());
        _home = local * (home * Pivot);
        Vector2 aim = local * target;
        _seat = new Vector2(Mathf.Clamp(aim.X - 1300f, 1610f, 2240f), _home.Y);
        _impact = new Vector2(Mathf.Max(_seat.X + 280f, aim.X - 855f),
            Mathf.Clamp(aim.Y, _home.Y - 1000f, _home.Y + 120f));
        _first = new Vector2(Mathf.Lerp(_home.X, _impact.X, .58f), _home.Y + 595);
        _second = new Vector2(Mathf.Lerp(_home.X, _impact.X, .27f), _home.Y + 190);
        _centre = _home;
        Clock = 0f;
        Playing = true;
        buddy.ZIndex = _z + 1;
        if (buddy.HasMethod("get_skeleton") && buddy.Call("get_skeleton").AsGodotObject() is { } skeleton)
        {
            _rider = new BonePuppet(skeleton);
            _riderBones = Rider.Select(k => _rider.Bone(k.Bone)).ToArray();
            _shadow = skeleton.Call("find_slot", "shadow").AsGodotObject();
            _shade = _shadow?.Call("get_color").AsColor() ?? Colors.White;
            _hook = Callable.From((GodotObject _) => PoseRider());
            buddy.Connect(BeforePose, _hook);
        }

        _floor = new Node2D { ZIndex = -1 };
        _hero.GetParent().AddChild(_floor);
        _floor.GlobalTransform = stage;
        _floor.Draw += PaintShadow;
        _front = new Node2D { ZIndex = 4 };
        (layer ?? _hero.GetParent()).AddChild(_front);
        _front.GlobalTransform = stage;
        _front.Draw += Paint;
    }

    public void Pose(float delta)
    {
        if (!Playing) return;
        float previous = Clock;
        Clock += delta;
        if (_buddy == null || !GodotObject.IsInstanceValid(_buddy) || !_buddy.IsInsideTree())
        {
            Stop();
            return;
        }

        foreach (var beat in Beats)
            if (previous < beat.Time && Clock >= beat.Time) Beat?.Invoke(beat.Name);
        if (Clock >= Length)
        {
            Stop();
            return;
        }

        for (int i = 0; i < Kicker.Length; i++)
            _rig.Set(_bones[i], Kicker[i].Channel, Kicker[i].Curve.At(Clock));

        _centre = Centre(Clock);
        _buddy.Rotation = _rotation + _winding * Mathf.DegToRad(Turn.At(Clock));
        _buddy.Position = _toParent * _centre - _buddy.Transform.BasisXform(Pivot);
    }

    private void PoseRider()
    {
        if (!Playing || _rider == null) return;
        for (int i = 0; i < Rider.Length; i++)
            _rider.Set(_riderBones[i], Rider[i].Channel, Rider[i].Curve.At(Clock));
        _rider.Push();
        _shadow?.Call("set_color", new Color(_shade, 0f));
    }

    private static float Phase(float t, float start, float end) => Mathf.Clamp((t - start) / (end - start), 0f, 1f);

    private static Vector2 Arc(Vector2 from, Vector2 to, float p, float lift)
        => from.Lerp(to, p) + Vector2.Up * (4f * lift * p * (1f - p));

    // Straight, quick delivery. Then three successively smaller arcs, each with its own ground contact.
    private Vector2 Centre(float t)
    {
        if (t <= Launch) return Arc(_home, _seat, MoveCurve.Shape(Phase(t, .065f, Kick), Ease.InOut), _home.X < 0 ? 770f : 0f);
        if (t < HitTime) return Arc(_seat, _impact, Phase(t, Launch, HitTime), 310f);
        if (t < Release) return _impact + Vector2.Right * (95 * Mathf.Sin(Mathf.Pi * Phase(t, HitTime, Release)));
        if (t < Bounce) return Arc(_impact, _first, Phase(t, Release, Bounce), 870f);
        if (t < Roll) return Arc(_first, _second, Phase(t, Bounce, Roll), 493f);
        if (t < Plant) return Arc(_second, _home, Phase(t, Roll, Plant), 40f);
        return _home + Vector2.Left * (110f * Mathf.Sin(Mathf.Pi * Phase(t, Plant, Length)));
    }

    public void Draw()
    {
        if (!Playing) return;
        if (GodotObject.IsInstanceValid(_front)) _front!.QueueRedraw();
        if (GodotObject.IsInstanceValid(_floor)) _floor!.QueueRedraw();
    }

    public void Stop()
    {
        if (!Playing) return;
        Playing = false;
        _rig.Clear();
        if (_buddy != null && GodotObject.IsInstanceValid(_buddy))
        {
            if (_rider != null && _buddy.IsConnected(BeforePose, _hook))
            {
                _buddy.Disconnect(BeforePose, _hook);
                _rider.Clear();
                _rider.Push();
            }
            if (GodotObject.IsInstanceValid(_shadow)) _shadow!.Call("set_color", _shade);

            // Keep the original mirrored scale and rotation separate on Godot's Node2D.
            _buddy.Rotation = _rotation;
            _buddy.Scale = _scale;
            _buddy.Skew = _skew;
            _buddy.Position = _position;
            _buddy.ZIndex = _z;
        }

        _rider = null;
        _buddy = null;
        _shadow = null;
        Retire(ref _front);
        Retire(ref _floor);
    }

    private static void Retire(ref Node2D? node)
    {
        if (node != null && GodotObject.IsInstanceValid(node))
        {
            node.Hide();
            node.QueueFree();
        }
        node = null;
    }

    private void PaintShadow()
    {
        if (!Playing || _floor == null) return;
        float air = Mathf.Clamp((_home.Y - _centre.Y) / 1000f, 0f, 1f);
        Vector2 at = new(_centre.X, _home.Y - Pivot.Y + 10);
        for (int i = 0; i < 3; i++)
        {
            float w = (1120 - 220 * i) * (1f - air * .25f);
            _ink.Place(new Transform2D(Vector2.Right * w, Vector2.Down * (165 - 32 * i), at));
            _ink.Circle(Vector2.Zero, 1, new Color(.14f, .09f, .1f, .16f - air * .085f));
        }
        _ink.Flush(_floor);
    }

    private void Paint()
    {
        if (!Playing || _front == null) return;
        float t = Clock;
        Vector2 heel = new(Mathf.Min(1548f, _seat.X - 325f), _seat.Y + 208f);
        Vector2 strike = _impact + new Vector2(855f, 0f);
        float swing = MoveKit.Window(t, .265f, .49f, .075f, .115f);
        if (swing > 0)
        {
            // The boot's short crescent dies at launch.
            Vector2 hub = new(403, _seat.Y - 80);
            float tip = 1.62f - 1.58f * Phase(t, .26f, .369f);
            Ribbon(hub, new(1310, 1170), tip, tip + 1.5f * swing, 100 * swing, _palette.Mid);
            Ribbon(hub, new(1270, 1120), tip, tip + 1.13f * swing, 50 * swing, _palette.Hot);
        }

        if (t >= Launch && t < HitTime + .06f)
        {
            float amount = MoveKit.Window(t, Launch, HitTime + .06f, .07f, .075f);
            Vector2 along = (_impact - _seat).Normalized();
            for (int i = 0; i < 9; i++)
            {
                float across = (i % 2 == 0 ? 1f : -1f) * (455f + 138f * (i % 4));
                Vector2 nose = _centre + new Vector2(260 - i * 93 % 890, across);
                Vector2 tail = nose - along * (amount * (1130 + i * 337 % 1360));
                Vector2 width = new(0, amount * (i % 3 == 0 ? 42f : 18f));
                Color c = new(i % 3 == 0 ? _palette.Mid : _palette.Hot, .82f * amount);
                _ink.Triangle(tail, nose - width, nose + width, new Color(c, 0f), c, c);
            }
        }

        Burst(heel, t - Kick, .48f);
        Burst(strike, t - HitTime, 1.02f);
        float roll = MoveKit.Window(t, .8f, 1.45f, .19f, .19f);
        if (roll > 0)
        {
            float angle = Mathf.DegToRad(Turn.At(t)) + .37f;
            Ribbon(_centre, new(1140, 1170), angle, angle + 2.6f, 61f * roll, new Color(_palette.Mid, roll * .77f));
            Ribbon(_centre, new(1210, 1230), angle + .6f, angle + 2.1f, 25f * roll, new Color(_palette.Hot, roll * .76f));
        }
        Dust(_seat.X, t - Launch, .68f);
        Dust(_first.X - 220f, t - Bounce, 1.05f);
        Dust(_second.X - 104f, t - Roll, .79f);
        Dust(_home.X, t - Plant, .66f);
        _ink.Flush(_front);
    }

    // Curved, tapered wedges instead of a uniform outlined ring.
    private void Ribbon(Vector2 at, Vector2 radii, float from, float to, float thickness, Color colour)
    {
        Vector2 lastA = default, lastB = default;
        for (int i = 0; i <= 21; i++)
        {
            float p = i / 21f;
            Vector2 axis = Vector2.FromAngle(Mathf.Lerp(from, to, p));
            Vector2 a = at + axis * radii;
            Vector2 b = a - axis * (Mathf.Sin(p * Mathf.Pi) * thickness);
            if (i > 0) _ink.Quad(lastA, a, b, lastB, colour);
            lastA = a;
            lastB = b;
        }
    }

    private void Burst(Vector2 at, float age, float size)
    {
        if (age < 0 || age >= .295f) return;
        float p = age / .295f;
        float fade = 1f - p;
        float flash = Mathf.Max(0f, 1f - age / .112f);
        float radius = (1f - fade * fade) * size;
        _ink.Halo(at, 75 * size, 1270 * size, new Color(_palette.Mid, flash * .81f), new Color(_palette.Mid, 0));
        for (int i = 0; i < 14; i++)
        {
            Vector2 axis = Vector2.FromAngle(i * Mathf.Tau / 14f + .26f * Mathf.Sin(i * 35));
            Vector2 edge = axis.Orthogonal();
            float length = 600 + i * 307 % 863;
            if (i % 7 == 0) length = 1760;
            if (flash > 0)
            {
                Vector2 broad = edge * (154 * size * flash);
                Vector2 far = at + axis * (length * size * (.55f + .45f * flash));
                _ink.Triangle(at + broad, at - broad, far, _palette.Mid);
                _ink.Triangle(at + broad * .65f, at - broad * .65f, at.Lerp(far, .75f), _palette.Hot);
            }

            Vector2 spark = at + axis * ((length + 240) * radius) + Vector2.Down * (p * p * 280);
            Vector2 tail = spark - axis * (size * fade * (335 + i * 47 % 210));
            Vector2 shoulder = spark - axis * (size * fade * 92);
            Vector2 width = edge * (size * fade * (36 + i * 13 % 46));
            _ink.Quad(tail, shoulder - width, spark, shoulder + width, _palette.Mid);
            _ink.Triangle(shoulder - width * .72f, shoulder + width * .72f, spark, _palette.Hot);
        }

        Vector2 ring = new(620 * radius + 120, 1640 * radius + 230);
        Ribbon(at, ring, -.85f, 1.74f, size * fade * 141, _palette.Hot);
        Ribbon(at, ring, 2.05f, 5.01f, size * fade * 118, _palette.Mid);
        if (flash > 0) _ink.Circle(at, flash * size * 249f, _palette.Hot);
    }

    private void Dust(float x, float age, float size)
    {
        if (age < 0 || age > .29f) return;
        float p = age / .29f;
        float spread = 1f - (1f - p) * (1f - p);
        Vector2 foot = new(x, _home.Y - Pivot.Y);
        for (int i = 0; i < 12; i++)
        {
            float side = i % 2 == 0 ? -1 : 1;
            float reach = (620 + i * 113 % 802) * size;
            float height = (i % 4 < 2 ? 430 : 210) * 4f * p * (1f - p);
            Vector2 tip = foot + new Vector2(side * reach * (.32f + .77f * spread), -height * size);
            float width = (1f - p) * size * (i % 3 == 0 ? 127 : 56);
            Vector2 w = new(side * width, -width * .44f);
            Color colour = i % 3 == 1 ? _palette.Mid : new Color(.77f, .64f, .46f, .84f * (1f - p));
            _ink.Quad(tip - w, tip + Vector2.Up * width, tip + w, tip + Vector2.Down * width * .5f, colour);
            Vector2 basePoint = foot + new Vector2(side * reach * spread * .6f, 16f);
            _ink.Triangle(basePoint, tip, basePoint + Vector2.Right * (side * width * 3f),
                new Color(.73f, .58f, .43f, (1f - p) * .59f));
        }
    }
}
