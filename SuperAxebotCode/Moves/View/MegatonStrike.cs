using Godot;
using static SuperAxebot.SuperAxebotCode.Moves.View.BonePuppet.Channel;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>메가톤 타격. Chamber the hammer, drive through the target, then release the stored
/// pressure from the planted foot. Only the first contact deals damage.</summary>
public sealed class MegatonStrike : IAxebotMove
{
    private const float Brace = 0.38f;
    private const float Launch = 0.435f;
    public const float HitTime = 0.68f;
    private const float Release = 1.045f;
    private const float Recover = 1.79f;
    public const float Length = 2.18f;

    // The contact plateau is inside the clock used by the card, so the move
    // and damage stay in step even at fast speed.
    private static readonly MoveCurve Travel = new(
        new(0, 0), new(Launch, 0f), new(0.505f, 0.065f, Ease.In),
        new(0.615f, 0.85f, Ease.Linear), new(HitTime, 1f, Ease.Out), new(0.825f, 1f),
        new(Release, 0.96f), new(1.205f, 0.74f, Ease.Out), new(1.39f, 0.765f),
        new(Recover, 0.76f), new(Length, 0f));

    // One continuous wind-up. The head leads the shoulders and turns back
    // towards the target before the raised foot comes down.
    private static readonly MoveCurve Lean = new(
        new(0, 0), new(0.265f, -23f), new(0.34f, -20f),
        new(Launch, 2f, Ease.Linear), new(0.54f, 27f, Ease.Out),
        new(HitTime, 13f), new(0.79f, 13f),
        new(0.96f, 30f), new(Release, 25f), new(1.17f, -21f, Ease.Out),
        new(1.5f, -16f), new(Recover, -12f), new(2.01f, 9f), new(Length, 0));
    private static readonly MoveCurve Weight = new(
        new(0, 0), new(0.16f, 66f), new(0.407f, -194f),
        new(0.57f, -18f), new(HitTime, -105f), new(0.79f, -105f),
        new(0.96f, -335f), new(Release, -316f), new(1.18f, -84f, Ease.Out),
        new(Recover, -98f), new(2.04f, -145f), new(Length, 0));
    private static readonly MoveCurve Shoulder = new(
        new(0, 0), new(0.28f, -162f), new(0.345f, -165f),
        new(0.42f, -148f, Ease.In), new(0.55f, -55f), new(HitTime, -51f), new(0.79f, -51f),
        new(0.976f, -18f), new(Release, -20f), new(1.15f, -62f, Ease.Out),
        new(1.215f, -51f), new(Recover, -51f), new(2f, 19f), new(Length, 0));
    private static readonly MoveCurve Elbow = new(
        new(0, 0), new(0.125f, -18f), new(0.32f, 42f), new(Launch, 33f),
        new(0.59f, 64f), new(0.79f, 66f), new(0.976f, 15f),
        new(Release, 17f), new(1.15f, 71f, Ease.Out), new(1.22f, 66f), new(Recover, 66f),
        new(2.01f, -18f), new(Length, 0));
    private static readonly MoveCurve Counter = new(
        new(0, 0), new(0.234f, 62f), new(Brace, 54f),
        new(0.61f, 78f), new(0.765f, 83f), new(0.978f, 12f), new(Release, 10f),
        new(1.15f, -13f, Ease.Out), new(1.23f, -5f), new(1.71f, -4f),
        new(1.96f, 22f), new(Length, 0));
    private static readonly MoveCurve SupportElbow = new(
        new(0.795f, 0f), new(0.974f, 17f), new(Release, 16f),
        new(1.15f, -10f, Ease.Out), new(1.23f, -4f), new(1.71f, -4f),
        new(1.96f, 15f), new(Length, 0));

    private sealed record Bystander(Node2D Node, Vector2 Home, float Delay);
    private readonly List<Bystander> _others = [];
    private readonly Node2D _sprite;
    private readonly BonePuppet _rig;
    private readonly int _nearShoulder, _farShoulder;
    private readonly int _body, _cog, _head, _hammer, _elbow, _shaft, _axe, _wrist, _blade, _near, _far;
    private readonly Node2D _rear = new() { Visible = false };
    private readonly Node2D _front = new() { Visible = false };
    private readonly ShapeBatch _plume = new(), _sparks = new();
    private FurnacePalette _palette = FurnacePalette.From(FurnacePalette.FactoryGlow);
    private Node2D? _victim;
    private Transform2D _home;
    private Vector2 _travel, _victimScale, _victimHome, _contact, _start;
    private float _unit, _side, _aim, _distance;
    public event Action<string>? Beat;
    public float Clock { get; private set; } = -1f;
    public bool Playing => Clock >= 0;

    public MegatonStrike(Node2D sprite, BonePuppet rig)
    {
        _sprite = sprite;
        _rig = rig;
        _body = rig.Bone("body");
        _nearShoulder = rig.Bone("shoulder_r");
        _farShoulder = rig.Bone("body3");
        _head = rig.Bone("head");
        _cog = rig.Bone("cog");
        _hammer = rig.Bone("arm_upper_l");
        _elbow = rig.Bone("arm_lower_l");
        _shaft = rig.Bone("hammer_extension");
        _axe = rig.Bone("arm_upper_r");
        _wrist = rig.Bone("arm_lower_r");
        _blade = rig.Bone("axe");
        _near = rig.Bone("leg_ik_r");
        _far = rig.Bone("leg_l_ik");
        _rear.Draw += () => _plume.Flush(_rear);
        _front.Draw += () => _sparks.Flush(_front);
        _sprite.AddChild(_rear);
    }

    public void SetColours(FurnacePalette palette) => _palette = palette;

    public void Start(Vector2? target, Node2D? victim = null, IReadOnlyList<Node2D?>? others = null, Node? layer = null)
    {
        Stop();
        if (!GodotObject.IsInstanceValid(_front) || (layer ?? _sprite.GetParent()) is not { } parent) return;
        Transform2D basis = _sprite.GlobalTransform;
        if (Mathf.IsZeroApprox(basis.Determinant())) return;
        if (_front.GetParent() != parent)
        {
            _front.GetParent()?.RemoveChild(_front);
            parent.AddChild(_front);
        }
        parent.MoveChild(_front, -1);
        _front.GlobalTransform = Transform2D.Identity;
        // Spine draws its slots as children, so use a sibling below the whole rig.
        if (_sprite.GetParent() is { } stage)
        {
            _rear.Reparent(stage, false);
            stage.MoveChild(_rear, _sprite.GetIndex());
        }
        _home = _sprite.Transform;
        _unit = basis.Y.Length();
        _start = basis.Origin;
        Vector2 local = target is { } at ? _sprite.ToLocal(at) : new(-3550f, -1550f);
        _side = basis.X.X < 0 ? 1f : -1f;
        _aim = Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(local.Y + 1560f, 1500f)), -26f, 29f);
        _distance = Mathf.Max(0f, -local.X - 1650f);
        _travel = _sprite.Transform.BasisXform(Vector2.Left * _distance);
        _contact = basis * new Vector2(-_distance - 1650f, Mathf.Clamp(local.Y, -2200f, -950f));
        _victim = victim != null && GodotObject.IsInstanceValid(victim) ? victim : null;
        _victimHome = _victim?.Position ?? Vector2.Zero;
        _victimScale = _victim?.Scale ?? Vector2.One;
        foreach (Node2D? node in others ?? [])
        {
            if (node == null || !GodotObject.IsInstanceValid(node) || node == _victim) continue;
            float gap = (node.GlobalPosition.X - _contact.X) * _side / _unit;
            if (gap > -700f) _others.Add(new(node, node.Position, Mathf.Clamp(gap / 14500f, 0f, 0.32f)));
        }
        Clock = 0f;
        _rear.Visible = _front.Visible = true;
    }

    public void Stop()
    {
        if (!Playing) return;
        Clock = -1f;
        _rig.Clear();
        _sprite.Position = _home.Origin;
        if (_victim != null && GodotObject.IsInstanceValid(_victim))
        {
            _victim.Scale = _victimScale;
            _victim.Position = _victimHome;
        }
        _victim = null;
        foreach (var other in _others)
            if (GodotObject.IsInstanceValid(other.Node)) other.Node.Position = other.Home;
        _others.Clear();
        _rear.Visible = false;
        if (_rear.GetParent() != _sprite) _rear.Reparent(_sprite, false);
        if (GodotObject.IsInstanceValid(_front)) _front.Visible = false;
    }

    private static float Window(float t, float from, float to, float up, float down) =>
        MoveCurve.Shape((t - from) / up, Ease.InOut) * MoveCurve.Shape((to - t) / down, Ease.InOut);

    public void Pose(float delta)
    {
        if (!Playing) return;
        float last = Clock;
        float t = Clock += delta;
        if (last < 0.1f && t >= 0.1f) Beat?.Invoke("wind");
        if (last < Launch && t >= Launch) Beat?.Invoke("dash");
        if (last < HitTime && t >= HitTime) Beat?.Invoke("impact");
        if (last < Release && t >= Release) Beat?.Invoke("wave");
        if (t >= Length) { Stop(); return; }

        float leap = Window(t, Launch, HitTime, 0.12f, 0.125f);
        float back = Window(t, Recover, 2.05f, 0.125f, 0.135f);
        float recoil = Window(t, Release, Recover + 0.16f, 0.12f, 0.16f);
        float stance = Window(t, 0.20f, Length, 0.18f, 0.36f);
        float knee = Window(t, 0.02f, Brace, 0.16f, 0.185f);
        float turn = Window(t, 0.01f, 0.386f, 0.134f, 0.144f);
        float coil = Window(t, 0.038f, 0.535f, 0.215f, 0.215f);
        float strike = Window(t, 0.48f, 0.96f, 0.11f, 0.17f);
        float lean = Lean.At(t);
        _sprite.Position = _home.Origin + _travel * Travel.At(t)
            + _home.BasisXform(Vector2.Up * (leap * 120f + back * 210f));
        _rig.Set(_body, Rotation, lean);
        // Turn the helmet edge-on and roll the shoulders around the chest.
        // The foot on the ground never changes sides or slides under the hips.
        // Keep the helmet rim legible even on the frame closest to edge-on.
        float profile = 1f - 2f * turn;
        _rig.Set(_head, ScaleY, MathF.CopySign(Mathf.Max(0.35f, Mathf.Abs(profile)), profile) - 1f);
        _rig.Set(_head, Y, -158f * turn);
        _rig.Set(_head, Rotation, -0.66f * lean - 24f * turn + 14f * Window(t, 0.78f, 1.16f, 0.17f, 0.12f));
        _rig.Set(_nearShoulder, Y, 96f * coil);
        _rig.Set(_farShoulder, Y, -248f * coil);
        _rig.Set(_cog, Y, Weight.At(t));
        _rig.Set(_cog, X, 222f * knee - 205f * strike + 118f * recoil);
        _rig.Set(_far, Y, 695f * knee + 410f * leap);
        _rig.Set(_far, X, 478f * knee - 395f * stance + 290f * leap - 145f * recoil);
        _rig.Set(_near, X, 305f * leap + 210f * recoil);
        _rig.Set(_hammer, Rotation, Shoulder.At(t) - lean + _aim * strike);
        _rig.Set(_elbow, Rotation, Elbow.At(t));
        _rig.Set(_shaft, X, -60f * knee + 305f * strike + 190f * recoil);
        // Catch the hammer under its elbow before the wave. Both arms recoil
        // together, independent of the torso rocking back on the heels.
        float support = Window(t, 0.765f, 1.96f, 0.21f, 0.25f);
        _rig.Set(_axe, Rotation, Counter.At(t) - lean * Mathf.Lerp(0.32f, 1f, support));
        _rig.Set(_wrist, Rotation, 24f * strike + 7f * coil + SupportElbow.At(t));
        _rig.Set(_blade, Rotation, 10f * support);
    }

    private void React(float t)
    {
        if (_victim != null && GodotObject.IsInstanceValid(_victim) && t >= HitTime)
        {
            float push = Window(t, HitTime, 1.12f, 0.045f, 0.22f);
            float shock = Window(t, Release, 1.73f, 0.12f, 0.4f);
            _victim.Scale = _victimScale * new Vector2(1f - 0.21f * push, 1f + 0.08f * push);
            _victim.Position = _victimHome + new Vector2(_side * (145f * push + 260f * shock), -80f * shock) * _unit;
        }
        foreach (var other in _others)
        {
            float age = t - Release - other.Delay;
            if (age < 0 || !GodotObject.IsInstanceValid(other.Node)) continue;
            float hop = Mathf.Sin(Mathf.Pi * Mathf.Clamp(age / 0.27f, 0f, 1f));
            other.Node.Position = other.Home + Vector2.Up * (144f * _unit * hop);
        }
    }

    public void Draw()
    {
        if (!Playing || !GodotObject.IsInstanceValid(_front)) return;
        float t = Clock;
        React(t);
        _plume.Clear();
        _sparks.Clear();
        // Work in right-facing rig units, with the floor at y=0. The broad fan
        // goes behind the actual animated body. Only the tips cross in front.
        Transform2D space = new(new Vector2(_unit * _side, 0), new Vector2(0, _unit), _start);
        if (Mathf.IsZeroApprox(_sprite.GlobalTransform.Determinant())) return;
        _rear.GlobalTransform = _front.GlobalTransform * space;
        _sparks.Place(space);
        Vector2 fist = space.AffineInverse() * _front.ToLocal(_sprite.ToGlobal(_rig.Where(_shaft)));
        Vector2 feet = new(_distance * Travel.At(t), 0);
        Vector2 hit = space.AffineInverse() * _contact;
        Charge(t, fist, feet);
        if (t >= HitTime && t < HitTime + 0.27f) Contact(t - HitTime, hit);
        if (t >= Release && t < Recover + 0.08f)
            Wave(t - Release, new Vector2(_distance * 0.92f + 180f, -45f));
        _sparks.Unplace();
        _rear.QueueRedraw();
        _front.QueueRedraw();
    }

    private static float Hash(int i, int salt)
    {
        unchecked
        {
            uint h = (uint)(i * 374761393 + salt * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
        }
    }

    private Color Burn => _palette.Deep.Lerp(_palette.Mid, 0.22f);
    private Color Gold => _palette.Mid.Lerp(_palette.Hot, 0.42f);

    private static void Shard(ShapeBatch on, Vector2 at, Vector2 length, float width, Color colour)
    {
        Vector2 side = length.Normalized().Orthogonal() * width;
        on.Quad(at + length, at + side, at - length * 0.52f, at - side, colour);
    }

    // Tapered brush stroke. The two edges share the same moving centreline.
    private static void Sweep(ShapeBatch on, Vector2 a, Vector2 bend, Vector2 b, float width, Color colour)
    {
        Vector2 left = a, right = a;
        for (int i = 1; i <= 16; i++)
        {
            float f = i / 16f;
            Vector2 p = a.Lerp(bend, f), q = bend.Lerp(b, f);
            Vector2 at = p.Lerp(q, f);
            Vector2 w = (q - p).Normalized().Orthogonal() * (width * Mathf.Sin(f * Mathf.Pi));
            on.Quad(left, at + w, at - w, right, colour);
            left = at + w;
            right = at - w;
        }
    }

    private void Charge(float t, Vector2 fist, Vector2 feet)
    {
        float charge = Window(t, 0.131f, 0.53f, 0.14f, 0.095f);
        if (charge > 0)
        {
            _sparks.Halo(fist, 0, 690f * charge, new Color(_palette.Mid, charge * 0.38f), new Color(Burn, 0));
            for (int i = 0; i < 9; i++)
            {
                float p = (t * 4.1f + Hash(i, 3)) % 1f;
                Vector2 dir = Vector2.FromAngle(i * 2.4f);
                Shard(_sparks, fist + dir * (790f - 650f * p), -dir * (215f * charge), 29f * charge, Gold);
            }
            float gleam = Window(t, 0.216f, 0.378f, 0.064f, 0.098f);
            Shard(_sparks, fist, new Vector2(640, -95) * gleam, 26 * gleam, _palette.Hot);
        }

        // A short scrape at the leading heel marks the foot plant before launch.
        float plant = Window(t, Brace - 0.018f, Launch + 0.09f, 0.027f, 0.125f);
        if (plant > 0)
        {
            Vector2 heel = feet + new Vector2(770, -36);
            Sweep(_sparks, heel + new Vector2(-780, -45) * plant, heel,
                heel + new Vector2(560, -72) * plant, 48f * plant, Gold);
            for (int i = 0; i < 5; i++)
            {
                Vector2 ray = Vector2.FromAngle(-0.22f - i * 0.29f);
                Shard(_sparks, heel + ray * ((t - Brace) * 3920f), ray * (156f * plant), 32f * plant, _palette.Mid);
            }
        }
        if (t > Launch && t < 0.89f) LaunchRing(t, feet);

        if (t > Launch && t < HitTime + 0.07f) RushWind(t, fist, feet.X);
    }

    private void RushWind(float t, Vector2 fist, float travel)
    {
        float rush = Window(t, Launch + 0.054f, HitTime + 0.07f, 0.066f, 0.114f);
        if (rush <= 0f) return;

        // The compressed air rides the hammer face. Close the point back onto
        // the head as it meets the target, leaving the impact flash in front.
        float age = t - Launch;
        float reach = 215f + 455f * rush * (1f - MoveCurve.Shape((t - 0.552f) / 0.114f, Ease.InOut));
        Vector2 face = fist + Vector2.Right * 132f;
        Vector2 nose = fist + Vector2.Right * reach;
        float length = (3170f + 0.82f * travel) * rush;
        Color amber = _palette.Mid.Lerp(new Color("ff6816"), 0.68f * Mathf.Max(0f, _palette.Mid.R - _palette.Mid.B));
        _plume.Halo(face, 0, 1280f * rush, new Color(amber, 0.79f * rush), new Color(amber, 0f));

        // Peel the wake off both sides of the hammer. Let the two edges
        // travel at different rates instead of moving as a single oval.
        for (int side = -1; side <= 1; side += 2)
        {
            float gust = Mathf.Sin(43f * age + side * 1.2f);
            float lift = side * (505f + 102f * gust) * rush;
            Vector2 tail = nose + new Vector2(-length * (0.59f - 0.12f * side), lift * (0.81f + 0.25f * gust));
            Vector2 bend = nose + new Vector2(-760f * rush, lift * 1.32f);
            Sweep(_plume, tail, bend, nose, 115f * rush, new Color(amber, 0.58f));
            Sweep(_plume, tail.Lerp(bend, 0.14f), bend, nose, 39f * rush, Gold);
            Sweep(_sparks, face + new Vector2(-780f * rush, lift * 0.60f),
                nose + new Vector2(-225f * rush, lift * 0.44f), nose, 39f * rush, _palette.Mid);

            for (int j = 0; j < 10; j++)
            {
                float p = (age * (4.6f + Hash(j, 8) * 2f) + Hash(j, 12 + side)) % 1f;
                float flare = Mathf.Sin(p * Mathf.Pi) * rush;
                float spread = (155f + 645f * Hash(j, 3 + side)) * (1f - (1f - p) * (1f - p));
                Vector2 at = face + new Vector2(-length * p, side * spread * rush);
                Vector2 streak = new(-145f - 420f * Hash(j, 5), side * (1f - p) * 96f);
                Shard(j % 3 == 0 ? _sparks : _plume, at, streak * flare,
                    (11f + Hash(j, 7) * 21f) * flare, j % 3 == 0 ? _palette.Hot : amber);
            }
        }

        // A narrow hot line crosses the moving silhouette for just the dash.
        _sparks.Halo(face, 0, 610f * rush, new Color(Gold, 0.87f * rush), new Color(amber, 0));
        Vector2 end = nose - Vector2.Right * length;
        Vector2 band = Vector2.Up * (119f * rush);
        Vector2 wake = face - Vector2.Right * (1940f * rush);
        Color glow = new(amber, 0.64f * rush);
        Color clear = new(amber, 0f);
        _sparks.Triangle(wake, face + band * 2.2f, face, clear, clear, glow);
        _sparks.Triangle(wake, face - band * 2.2f, face, clear, clear, glow);
        _sparks.Triangle(face + band * 2.2f, nose, face, clear, glow, glow);
        _sparks.Triangle(face - band * 2.2f, nose, face, clear, glow, glow);
        _sparks.Triangle(end, face + band, face - band, new Color(amber, 0), amber, amber);
        _sparks.Triangle(face + band, nose, face - band, amber);
        _sparks.Triangle(end, face + band * 0.21f, face - band * 0.21f, _palette.Hot);
        _sparks.Triangle(wake, face + band * 0.48f, face - band * 0.48f, new Color(Gold, 0f), Gold, Gold);
        _sparks.Triangle(face + band * 0.43f, nose, face - band * 0.43f, _palette.Hot);
    }

    private void LaunchRing(float t, Vector2 feet)
    {
        float age = t - Launch;
        float rise = MoveCurve.Shape(age / 0.21f, Ease.Out);
        float fade = MoveCurve.Shape((t - 0.625f) / 0.265f, Ease.InOut);
        float heat = Window(t, Launch, 0.89f, 0.084f, 0.21f);
        Vector2 heel = new(665f, -60f);
        float height = 1530f * rise + 230f * fade;
        float tilt = 710f * rise + 245f * fade;
        float radius = (615f + 210f * fade) * rise;

        // One oblique cross-section of the rush. The lower seam stays at the
        // planted foot as the near lip sweeps over the body and the far lip behind it.
        const int steps = 72;
        Vector2 last = heel, edge = default;
        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Tau * i / steps;
            float s = Mathf.Sin(a), c = Mathf.Cos(a);
            Vector2 point = heel + new Vector2(tilt * (c - 1f) - radius * s, height * (c - 1f));
            Vector2 tangent = new(-tilt * s - radius * c, -height * s);
            float thickness = (0.66f + 0.39f * s + 0.13f * c) * (1f + 0.11f * Mathf.Sin(5f * a - age * 29f));
            float breakup = Mathf.Clamp(1f - fade * (1.1f + 0.69f * Mathf.Sin(3f * a + age * 13f)), 0f, 1f);
            Vector2 w = tangent.Orthogonal().Normalized() * (135f * thickness * heat * breakup);
            if (i > 0)
            {
                ShapeBatch rim = i <= steps / 2 ? _sparks : _plume;
                rim.Quad(last + edge * 1.65f, point + w * 1.65f, point - w * 1.65f, last - edge * 1.65f,
                    new Color(_palette.Mid, 0.26f * heat));
                rim.Quad(last + edge, point + w, point - w, last - edge, _palette.Mid);
                rim.Quad(last + edge * 0.74f, point + w * 0.74f, point - w * 0.60f, last - edge * 0.60f, Gold);
                rim.Quad(last + edge * 0.46f, point + w * 0.46f, point - w * 0.19f, last - edge * 0.19f, _palette.Hot);
            }
            last = point;
            edge = w;
        }

        // The heel flash spreads low across the floor, then sheds hot cinders.
        float kick = Window(t, Launch, 0.753f, 0.074f, 0.174f);
        _plume.Halo(heel, 0, 1030f * kick, new Color(Gold, kick * 0.84f), new Color(Burn, 0f));
        for (int layer = 0; layer < 3 && kick > 0f; layer++)
        {
            Color paint = layer == 0 ? Burn : layer == 1 ? _palette.Mid : _palette.Hot;
            float size = kick * (1f - 0.30f * layer);
            Vector2 tail = heel + new Vector2(-1520f, -130f) * size;
            Sweep(_plume, tail, heel + new Vector2(-320f, -105f), heel.Lerp(feet + new Vector2(780f, 20f), kick), 119f * size, paint);
            for (int j = 0; j < 7; j++)
            {
                Vector2 from = heel + Vector2.Left * (j * 132f * size);
                Vector2 tip = from + new Vector2(-340f - Hash(j, 5) * 510f, -220f - Hash(j, 4) * 690f) * size;
                Sweep(_plume, tip, from + new Vector2(48f, -30f) * size, from + Vector2.Right * (645f * size),
                    (175f + Hash(j, 2) * 90f) * size, paint);
            }
        }
        for (int i = 0; i < 18; i++)
        {
            float p = (age - Hash(i, 2) * 0.11f) / 0.34f;
            if (p <= 0f || p >= 1f) continue;
            Vector2 dir = Vector2.FromAngle(-2.08f - 0.95f * Hash(i, 8));
            Vector2 at = heel + dir * (MoveCurve.Shape(p, Ease.Out) * (1220f + 1190f * Hash(i, 6)));
            float size = Mathf.Sin(p * Mathf.Pi);
            Shard(_sparks, at, dir * (136f * size), 42f * size, i % 3 == 0 ? Gold : _palette.Mid);
        }
    }

    private void Contact(float age, Vector2 at)
    {
        float outwards = MoveCurve.Shape(age / 0.27f, Ease.Out);
        float fade = 1f - outwards;
        float blink = 1f - MoveCurve.Shape((age - 0.042f) / 0.10f, Ease.InOut);
        _sparks.Halo(at, 0, 1250f * blink, new Color(Gold, 0.87f), new Color(Burn, 0));
        for (int i = 0; i < 17; i++)
        {
            Vector2 dir = Vector2.FromAngle(i * 2.4f + 0.3f);
            float len = (420f + 1160f * Hash(i, 2)) * (0.58f + 0.42f * dir.X);
            Vector2 mid = at + dir * (len * (0.24f + outwards));
            Shard(_sparks, mid, dir * len * (0.46f * blink + 0.21f * fade),
                (60f + 125f * Hash(i, 1)) * blink + 15f * fade, i % 3 == 0 ? _palette.Mid : _palette.Hot);
        }
        float r = 265f + 1100f * outwards;
        Sweep(_sparks, at + new Vector2(-0.08f, -1f) * r, at + Vector2.Right * (0.59f * r),
            at + new Vector2(-0.2f, 1f) * r, 108f * (1 - age / 0.27f), Gold);
    }

    private void Wave(float age, Vector2 foot)
    {
        float spread = MoveCurve.Shape(age / 0.185f, Ease.Out);
        float sweep = MoveCurve.Shape((age - 0.135f) / 0.51f, Ease.InOut);
        float decay = MoveCurve.Shape((age - 0.455f) / 0.365f, Ease.InOut);
        float power = spread * (1f - decay);
        Vector2 root = foot + Vector2.Right * (decay * 2410f);
        _plume.Halo(root, 0, power * 2200f, new Color(_palette.Mid, 0.72f), new Color(Burn, 0));

        // Trace the silhouette from the rear flare to the low leading tongue.
        // Each layer has a broad core, a few long crests and short torn edges.
        ReadOnlySpan<(float Angle, float Reach)> outline =
        [
            (2.72f, 1070), (2.45f, 640), (2.17f, 1670), (2.07f, 970),
            (1.85f, 1470), (1.72f, 1310), (1.56f, 2560), (1.49f, 1880),
            (1.39f, 2040), (1.36f, 1810), (1.20f, 3070), (1.18f, 2690),
            (1.08f, 4410), (1.025f, 3360), (0.94f, 2620), (0.90f, 2820),
            (0.864f, 2310), (0.78f, 2580), (0.72f, 3230), (0.70f, 2940),
            (0.598f, 4010), (0.55f, 3160), (0.52f, 3450), (0.48f, 2500),
            (0.40f, 2740), (0.32f, 3420), (0.29f, 2970), (0.217f, 3730),
            (0.18f, 2260), (0.12f, 2410), (0.105f, 1930), (0.02f, 3010), (0f, 720)
        ];
        Color rim = _palette.Deep.Lerp(new Color("bf411d"), 0.62f * Mathf.Clamp(_palette.Mid.R - _palette.Mid.B, 0f, 1f));
        for (int layer = 0; layer < 4; layer++)
        {
            Color colour = layer switch { 0 => rim, 1 => _palette.Mid, 2 => Gold, _ => _palette.Hot };
            float scale = 1f - layer * 0.185f;
            Vector2 last = root;
            for (int j = 0; j < outline.Length; j++)
            {
                var (angle, distance) = outline[j];
                float a = angle * (1f - 0.84f * sweep) * (1f - 0.035f * layer);
                // The lower crests surge as the high spire collapses.
                float crest = Mathf.Sin(angle * 6.2f - age * 26f) * 0.14f;
                float len = (distance + 1410f * sweep) * power * scale;
                len *= 1f + crest + 0.068f * Mathf.Sin(age * 39f + j * 1.4f) + 0.08f * Hash(j, 2 + layer);
                Vector2 point = root + new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * len;
                if (j > 0) _plume.Triangle(root, last, point, colour);
                last = point;
            }
        }

        // The pressure front peels free of the foot and races past the target.
        float detach = MoveCurve.Shape((age - 0.095f) / 0.61f, Ease.InOut);
        for (int i = 0; i < 2; i++)
        {
            float p = (age - i * 0.062f) / 0.63f;
            if (p <= 0 || p >= 1f) continue;
            float f = MoveCurve.Shape(p, Ease.Out);
            float width = (1f - p) * (135f - 91f * i);
            Vector2 toe = foot + Vector2.Right * (f * 5350f);
            Vector2 tip = toe + new Vector2(-2100f * f, -(3990f - i * 1490f) * (1 - 0.45f * detach) * f);
            Sweep(_sparks, tip, toe + new Vector2(930f, -920f) * f, toe, width, i == 0 ? Gold : _palette.Mid);
        }

        for (int i = 0; i < 48; i++)
        {
            float p = (age - Hash(i, 4) * 0.29f) / 0.51f;
            if (p <= 0f || p >= 1f) continue;
            float f = MoveCurve.Shape(p, Ease.Out);
            float angle = (0.11f + Hash(i, 7) * 2.18f) * (1f - 0.78f * sweep);
            Vector2 dir = new(Mathf.Cos(angle), -Mathf.Sin(angle));
            float size = Mathf.Sin(p * Mathf.Pi);
            Vector2 at = foot + dir * (f * (3220f + 2110f * Hash(i, 11))) + Vector2.Right * (880f * p);
            Shard(i % 4 == 0 ? _sparks : _plume, at, dir * ((105f + 295f * Hash(i, 6)) * size),
                (22f + 52f * Hash(i, 2)) * size, i % 3 == 0 ? _palette.Hot : _palette.Mid);
        }
        for (int i = 0; i < 3; i++)
        {
            float wide = 1350f + 2330f * spread - 380f * i;
            Vector2 end = foot + new Vector2(wide, 15f);
            Sweep(_sparks, foot + Vector2.Left * (1170f * power), foot + new Vector2(120f, -160 * power),
                end, power * (140f - i * 47f), i == 0 ? Burn : i == 1 ? _palette.Mid : _palette.Hot);
        }
    }
}
