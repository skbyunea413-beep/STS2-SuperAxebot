using Godot;
using static SuperAxebot.SuperAxebotCode.Moves.View.BonePuppet.Channel;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>The last golden hammer. The roller and both planted feet use the same deck transform.</summary>
public sealed class RoadRollerFinish(Node2D sprite, BonePuppet rig) : IAxebotMove
{
    private const float Jump = 0.17f, Drop = 0.45f;
    public const float HitTime = Drop + 0.26f;
    private const float RearContact = 0.158f;
    private const float Clank = HitTime + RearContact, Roar = HitTime + 0.32f, Exit = Roar + 1.16f;
    public const float Length = Exit + 0.50f;
    public event Action<string>? Beat;
    public float Clock { get; private set; } = -1f;
    public bool Playing => Clock >= 0f;
    private Transform2D _home, _start;
    private Node2D _front = null!, _rear = null!, _ink = null!;
    private Roller _roller = null!;
    private Node2D _closeUp = null!;
    private Vector2 _focus;
    private float _travel;
    private readonly ShapeBatch _fx = new(), _rays = new();
    private Vector2 _size, _hit, _deck;
    private float _width, _riderScale;
    private int _z;
    private GodotObject? _shadow;
    private Color _shadowColor;
    private static readonly Color Gold = new("ffb438"), Light = new("fff3ae"), Ember = new("c37238");
    private static readonly Color Soot = new("352215"), Ochre = new("df9b53"), Straw = new("ffdb90");
    public void SetColours(FurnacePalette palette) { }

    public void Start(Texture2D picture, Vector2[] targets, Node layer)
    {
        Stop();
        _home = sprite.Transform;
        _start = sprite.GlobalTransform;
        _z = sprite.ZIndex;
        _shadow = sprite.Call("get_skeleton").AsGodotObject()?.Call("find_slot", "shadow").AsGodotObject();
        _shadowColor = _shadow?.Call("get_color").AsColor() ?? Colors.White;
        _size = sprite.GetViewportRect().Size;
        float left = targets.Min(v => v.X), right = targets.Max(v => v.X);
        _width = Mathf.Clamp(right - left + _size.Y * 0.76f, _size.Y * 1.20f, _size.Y * 1.44f);
        _width = Mathf.Min(_width, _size.X * 0.81f);
        _deck = new Vector2(120, -278) * (_width / 900f);
        // The combat row can start high on screen, especially in co-op. Frame the deck
        // for the rider instead of shrinking him into the space left above the roller.
        float frame = Mathf.Min(_size.Y, _size.X * 0.65f);
        float floor = Mathf.Max(_start.Origin.Y, 0.38f * frame - _deck.Y);
        _hit = new Vector2(Mathf.Clamp((left + right) / 2f, _width * 0.51f, _size.X - _width * 0.51f), floor);
        // About 2800 rig units from heel to crown. The push-in takes 40% of the frame to 55%.
        _riderScale = 0.40f * frame / (2800f * _start.Y.Length());
        _rear = new Node2D();
        sprite.GetParent().AddChild(_rear);
        sprite.GetParent().MoveChild(_rear, sprite.GetIndex());
        _rear.GlobalTransform = Transform2D.Identity;
        _front = new Node2D();
        layer.AddChild(_front);
        _front.GlobalTransform = Transform2D.Identity;
        _closeUp = new Node2D();
        _front.AddChild(_closeUp);
        _roller = new Roller(picture, _closeUp);
        _ink = new Node2D { ZIndex = 3 };
        _front.AddChild(_ink);
        _ink.Draw += () => _fx.Flush(_ink);
        _rear.Draw += () => _rays.Flush(_rear);
        Clock = 0;
    }

    // The nine regions share a single SVG atlas. Local positions use the original
    // 900-unit machine, so the hinge and deck stay registered at every screen size.
    private sealed class Roller
    {
        private readonly Node2D _root = new() { Visible = false, Modulate = new Color("fff2db") };
        private readonly Sprite2D _frame, _back, _front, _hub, _seat, _fender, _rail, _hood, _arm;
        private static readonly Vector2 Heel = new(126, 446);
        private static readonly Vector2 Deck = new(570, 168);

        public Roller(Texture2D atlas, Node parent)
        {
            parent.AddChild(_root);
            Sprite2D Piece(int x, int y, int w, int h, Vector2 origin, Vector2 pivot)
            {
                float k = atlas.GetWidth() / 1040f;
                Sprite2D part = new()
                {
                    Texture = atlas, Centered = false, RegionEnabled = true, RegionFilterClipEnabled = true,
                    RegionRect = new Rect2(x * k, y * k, w * k, h * k),
                    Offset = (origin - pivot) * k, Position = pivot, Scale = Vector2.One / k
                };
                _root.AddChild(part);
                return part;
            }
            _frame = Piece(0, 512, 728, 300, new(64,144), new(380,310));
            _seat = Piece(0, 816, 184, 96, new(192,128), new(278,205));
            _back = Piece(0, 0, 320, 256, new(0,200), new(126,330));
            _front = Piece(384, 0, 516, 256, new(384,200), new(526,329));
            _fender = Piece(0, 256, 432, 256, new(0,144), new(285,248));
            _rail = Piece(192, 816, 128, 64, new(104,120), new(164,169));
            _hub = Piece(736, 680, 144, 132, new(64,264), new(128,325));
            _hood = Piece(440, 256, 600, 256, new(300,144), new(402,245));
            _arm = Piece(736, 512, 264, 160, new(344,248), new(506,321));
        }

        // The rear drum lands first. Each unsprung part comes off its stop briefly,
        // then settles. No frame integration, even during fast-forward or hit pause.
        private static float Rattle(float age, float delay, float rate, float damping)
        {
            float t = Mathf.Max(0f, age - delay);
            return Mathf.Sin(rate * t) * Mathf.Exp(-damping * t);
        }

        // A short ballistic arc ends with a hard stop when that drum meets the ground.
        private static float Lift(float age, float from, float to)
        {
            float t = Part(age - from, to - from);
            return 4f * t * (1f - t);
        }

        public Vector2 Land(float age, float tilt, float width, Vector2 origin, float roll, out float angle)
        {
            float unit = width / 900f;
            _root.Visible = true;
            _root.Scale = Vector2.One * unit;
            // Rock about the opposite contact patch. The rear hits again on the metal clank.
            float tail = 51f * Lift(age, 0.044f, RearContact);
            float nose = 27f * Lift(age, RearContact, 0.252f);
            tilt += Mathf.Asin((tail - nose) / 622f);
            _root.Rotation = tilt;
            _root.Position = origin + new Vector2(roll - 324f * unit, -tail * unit) - Heel.Rotated(tilt) * unit;

            // Spring travel is independent of the rigid drum motion. The second stop
            // drives a shorter wave through the back of the machine and the saddle.
            float rear = Rattle(age, 0f, 36f, 10f) + 0.58f * Rattle(age, RearContact, 46f, 15f);
            float front = Rattle(age, 0.04f, 34f, 9f) + 0.36f * Rattle(age, 0.252f, 48f, 16f);
            float chatter = Rattle(age, 0.087f, 51f, 9f);
            float kick = -0.18f * tail;
            float skip = -0.25f * nose;
            _back.Position = new Vector2(126, 332 + kick);
            _hub.Position = new Vector2(128, 327 + kick);
            _front.Position = new Vector2(526, 329 + skip);
            _frame.Position = new Vector2(380, 310 + 7f * rear + 6f * front);
            _fender.Position = new Vector2(285 + 7f * rear, 248 + 43f * rear + 11f * front);
            _fender.Rotation = -0.119f * rear + 0.052f * front;
            _hood.Position = new Vector2(402 - 7f * front, 245 + 16f * rear + 51f * front);
            _hood.Rotation = 0.103f * front - 0.057f * rear;
            _arm.Position = new Vector2(506, 321 + skip);
            _arm.Rotation = -Mathf.Atan2(_hood.Position.Y - 245f - skip, 154f) + 0.092f * chatter;
            _seat.Position = new Vector2(278 + 11f * chatter, 205 + 44f * rear + 21f * front + 23f * chatter);
            _seat.Rotation = -0.34f * Rattle(age, 0.032f, 42f, 8f);
            _rail.Position = _fender.Position + new Vector2(-121, -79).Rotated(_fender.Rotation);
            _rail.Rotation = _fender.Rotation + 0.30f * Rattle(age, 0.042f, 54f, 9f);
            angle = tilt + _hood.Rotation;
            Vector2 feet = _hood.Position + (Deck - new Vector2(402, 245)).Rotated(_hood.Rotation);
            return _root.Transform * feet - Vector2.Right * roll;
        }
    }


    public void Stop()
    {
        if (!Playing) return;
        Clock = -1f;
        rig.Clear();
        if (GodotObject.IsInstanceValid(sprite))
        {
            sprite.Transform = _home;
            sprite.ZIndex = _z;
            _shadow?.Call("set_color", _shadowColor);
        }
        if (GodotObject.IsInstanceValid(_rear)) _rear.QueueFree();
        if (GodotObject.IsInstanceValid(_front)) _front.QueueFree();
    }

    private float Ease(float from, float to) => Mathf.SmoothStep(from, to, Clock);
    private static float Part(float age, float span) => Mathf.Clamp(age / span, 0f, 1f);

    public void Pose(float delta)
    {
        if (!Playing) return;
        float last = Clock;
        Clock += delta;
        float t = Clock;
        if (t >= Length || !GodotObject.IsInstanceValid(_front) || !GodotObject.IsInstanceValid(_rear))
        {
            Stop();
            return;
        }

        if (last < Jump && t >= Jump) Beat?.Invoke("jump");
        if (last < Drop && t >= Drop) Beat?.Invoke("drop");
        if (last < HitTime && t >= HitTime) Beat?.Invoke("impact");
        if (last < Clank && t >= Clank && last >= HitTime) Beat?.Invoke("clank");
        if (last < Roar && t >= Roar) Beat?.Invoke("roar");

        float up = Part(t - Jump, Drop - Jump);
        float fall = Part(t - Drop, HitTime - Drop);
        float air = Ease(Jump, Jump + 0.16f) - Ease(Drop, Drop + 0.12f);
        float load = Ease(0, Jump) - Ease(Jump, Jump + 0.08f);
        float rise = Ease(Clank + 0.015f, Roar + 0.02f);
        float ride = Ease(Drop, Drop + 0.11f) - rise;
        float crunch = Ease(HitTime - 0.02f, HitTime + 0.08f) - Ease(Clank, Roar);
        float pose = rise - Ease(Exit - 0.04f, Exit + 0.09f);
        float recoil = Ease(Roar - 0.11f, Roar + 0.01f) - Ease(Roar + 0.01f, Roar + 0.14f);
        float back = Ease(Exit, Length - 0.09f);
        float hop = 4f * back * (1f - back);
        float land = Ease(Length - 0.17f, Length - 0.09f) - Ease(Length - 0.09f, Length);
        float tremor = pose * (Mathf.Sin(t * 93f) + 0.32f * Mathf.Sin(t * 139f));
        float height = _size.Y;
        Vector2 foot;
        float a = 0f, scale = 1f;
        if (t < Drop)
        {
            foot = _start.Origin + new Vector2(0.22f * up, -1.22f * up * (1.55f - 0.55f * up)) * height;
        }
        else
        {
            float drop = 0.52f * fall + 0.48f * fall * fall;
            float tilt = -0.285f + 0.17f * Ease(HitTime - 0.10f, HitTime)
                + 0.115f * Ease(HitTime, HitTime + 0.04f);
            Vector2 origin = _hit + new Vector2(0.21f, -1.12f) * height * (1f - drop);
            float roll = Part(t - Exit, 0.39f);
            _travel = (_size.X + _width / 2f - _hit.X) * roll * roll;
            foot = _roller.Land(t - HitTime, tilt, _width, origin, _travel, out a);
            float arc = Mathf.Clamp((_start.Origin.Y + foot.Y) * 0.5f - 0.365f * height, 0.08f * height, 0.27f * height);
            foot = foot.Lerp(_start.Origin, back) + Vector2.Up * (arc * hop);
            scale = Mathf.Lerp(_riderScale, 1f, back);
        }
        // Push in on the rider after the suspension bottoms out. This local camera
        // never touches the combat camera, HUD, or screen-space lettering.
        float pullBack = Ease(Exit - 0.13f, Exit + 0.08f);
        float zoom = Ease(Roar - 0.14f, Roar + 0.015f) - pullBack;
        float punch = Ease(Roar - 0.07f, Roar + 0.01f) - Ease(Roar + 0.01f, Roar + 0.14f);
        float magnification = 1f + 0.37f * zoom + 0.095f * punch;
        Vector2 chest = _hit + _deck - Vector2.Down * (0.18f * height);
        _focus = chest.Lerp(_size * new Vector2(0.776f, 0.37f), zoom);
        // Open the lens first, then let the framing follow the jump home. Pulling
        // both back together would cut off the raised hammer as he leaves the deck.
        float follow = pullBack - Ease(Exit + 0.145f, Length - 0.09f);
        _focus.Y += Mathf.Max(0f, 0.545f * height - (_hit.Y + _deck.Y)) * follow;
        _closeUp.Scale = Vector2.One * magnification;
        _closeUp.Position = _focus - chest * magnification;
        sprite.ZIndex = _z + 2;
        float shadow = 1f - Ease(Jump, Jump + 0.09f) + 0.6f * (Ease(Drop + 0.05f, HitTime) - Ease(Exit, Exit + 0.06f))
            + Ease(Length - 0.15f, Length - 0.09f);
        _shadow?.Call("set_color", new Color(_shadowColor, _shadowColor.A * shadow));
        sprite.GlobalTransform = _closeUp.GlobalTransform * new Transform2D(
            _start.X.Rotated(a) * scale, _start.Y.Rotated(a) * scale, foot);

        float bend = load + 0.63f * ride + 0.52f * crunch + 0.57f * land;
        float lean = 32f * bend - 16f * air - 29f * pose - 7f * recoil + 1.7f * tremor;
        void Set(string bone, BonePuppet.Channel channel, float value) => rig.Set(rig.Bone(bone), channel, value);
        Set("cog", Y, -490f * bend - 155f * pose + 66f * recoil + 25f * tremor);
        Set("cog", X, 136f * bend - 226f * pose + 22f * tremor);
        Set("body", Rotation, lean);
        Set("head", Rotation, -14f * bend - 12f * air - 22f * pose - 7f * recoil + 3f * tremor);
        Set("leg_ik_r", X, 210f * (ride + pose) + 310f * air);
        Set("leg_l_ik", X, -255f * (ride + pose) - 260f * hop);
        Set("leg_ik_r", Y, 725f * air + 315f * hop);
        Set("leg_l_ik", Y, 212f * air + 620f * hop);
        // Draw the elbow back and fold the forearm down alongside the waist.
        Set("arm_upper_r", Rotation, 58f * load - 98f * air + 5f * ride + 150f * pose + 6f * recoil + 58f * hop + 3f * tremor);
        Set("arm_lower_r", Rotation, 30f * ride - 15f * pose - 27f * air - 4f * tremor);
        Set("axe", Rotation, -44f * ride + 35f * pose + 13f * air);
        Set("arm_upper_l", Rotation, 20f * load - 140f * air + 8f * ride + 24f * pose - 60f * hop - 4f * tremor);
        Set("arm_lower_l", Rotation, 24f * ride + 46f * pose + 5f * tremor);
    }

    public void Draw()
    {
        if (!Playing) return;
        _fx.Clear();
        _rays.Clear();
        float h = _size.Y, t = Clock;
        float mood = Ease(Jump, Drop + 0.16f) - Ease(Exit - 0.04f, Exit + 0.26f);
        if (mood > 0)
        {
            Wash(_rays, new Color(Soot, 0.54f * mood));
            if (t >= Roar - 0.10f && t < Exit + 0.06f) FocusLines(h);
        }
        if (t >= Drop)
        {
            float contact = Ease(Drop, HitTime);
            _rays.Place(_closeUp.Transform * new Transform2D(Vector2.Right, Vector2.Down * 0.135f, _hit + Vector2.Right * _travel));
            _rays.Halo(Vector2.Zero, 0f, _width * 0.61f, new Color(0.135f, 0.075f, 0.045f, contact * 0.86f), new Color(0.135f, 0.075f, 0.045f, 0f));
            _rays.Unplace();
        }
        if (t >= Jump && t < Jump + 0.42f) Burst(_start.Origin, t - Jump, h * 0.52f, 0f);
        float age = t - HitTime;
        if (age >= 0f && age < 0.68f)
        {
            if (age < 0.055f) Wash(_fx, new Color(Light, 0.78f * (1f - age / 0.055f)));
            Burst(_closeUp.Transform * _hit, age, h, _width * 0.31f * _closeUp.Scale.X);
        }
        if (t >= Roar && t < Exit + 0.07f) Shout();
        _rear.QueueRedraw();
        _ink.QueueRedraw();
    }

    private void FocusLines(float h)
    {
        float arrive = Ease(Roar - 0.10f, Roar + 0.01f);
        float snap = arrive - Ease(Roar + 0.01f, Roar + 0.17f);
        float alpha = arrive - Ease(Exit - 0.10f, Exit + 0.06f);
        _rays.Halo(_focus, 0f, h * 0.68f, new Color(Ember, alpha * (0.58f + 0.32f * snap)), new Color(Ember, 0f));
        for (int i = 0; i < 84; i++)
        {
            float k = (i * 47 % 83) / 83f;
            Vector2 d = Vector2.FromAngle(i * 2.4f);
            Vector2 end = _focus + d * h * 2.35f;
            Vector2 wing = d.Orthogonal() * h * (0.014f + k * k * 0.096f) * (1f + 0.48f * snap);
            float radius = 0.28f + k * 0.39f + 0.032f * Mathf.Sin(Clock * 25f + i);
            Vector2 tip = _focus + d * h * (radius - 0.16f * snap + 1.45f * (1f - arrive));
            Color ink = i % 7 == 0 ? Straw : i % 3 == 0 ? Ember : Ochre;
            float strength = alpha * (0.35f + 0.47f * snap);
            Color rim = new(ink, strength);
            _rays.Triangle(end - wing, tip, end + wing, rim, new Color(ink, strength * 0.68f), rim);
        }
    }

    private void Wash(ShapeBatch shapes, Color c)
    {
        Vector2 m = _size * 0.1f;
        shapes.Quad(-m, new(_size.X + m.X, -m.Y), _size + m, new(-m.X, _size.Y + m.Y), c);
    }

    private void Burst(Vector2 origin, float age, float h, float spread)
    {
        float p = Part(age, spread > 0f ? 0.245f : 0.32f);
        if (p < 1)
        {
            float width = spread + h * (0.07f + 0.98f * p * (2f - p));
            _fx.Place(new Transform2D(Vector2.Right, Vector2.Down * 0.13f, origin));
            _fx.Arc(Vector2.Zero, width, 0, Mathf.Tau, 64, Light, h * (1f - p) * 0.034f);
            _fx.Arc(Vector2.Zero, width * 0.86f, 0, Mathf.Tau, 64, Gold, h * (1f - p) * 0.011f);
            _fx.Unplace();
        }
        for (int i = 0; i < 52; i++)
        {
            float sign = i % 2 == 0 ? 1 : -1;
            float k = (i * 23 % 53) / 53f;
            float q = Part(age, 0.31f + 0.36f * k);
            Vector2 start = origin + Vector2.Right * sign * spread * (0.4f + k);
            Vector2 dir = Vector2.FromAngle(-0.04f - 1.42f * ((i * 17 % 53) / 53f));
            dir.X *= sign;
            if (p < 1f)
            {
                Vector2 tail = start + dir * (h * p * 0.43f);
                Vector2 side = dir.Orthogonal() * (h * (1f - p) * (0.009f + 0.041f * k));
                Vector2 point = tail + dir * h * (0.19f + k * 0.58f) * (1f - p);
                _fx.Triangle(tail - side, tail + side, point, i % 3 == 0 ? Light : Gold);
            }
            Vector2 pos = start + h * q * (dir * (0.31f + k * 0.85f) + Vector2.Down * q * 0.95f);
            if (q >= 1 || pos.Y > origin.Y + h * 0.035f) continue;
            Vector2 chip = Vector2.FromAngle(i + age * 12f) * h * (1f - q) * (0.008f + 0.028f * k);
            Vector2 sideChip = chip.Orthogonal() * 0.62f;
            _fx.Quad(pos - chip, pos + sideChip, pos + chip, pos - sideChip, i % 3 == 0 ? Ember : Light);
        }
    }

    // Torn silhouettes in 100-unit letter space. Triangulate once, then move the
    // paper, its creases and its shadow together so the damage never crawls.
    private sealed class Cutout(params Vector2[] points)
    {
        private readonly int[] _indices = Geometry2D.TriangulatePolygon(points);

        public void Draw(ShapeBatch fx, Color top, Color bottom)
        {
            for (int i = 0; i < _indices.Length; i += 3)
            {
                Vector2 a = points[_indices[i]], b = points[_indices[i + 1]], c = points[_indices[i + 2]];
                fx.Triangle(a, b, c, top.Lerp(bottom, a.Y * 0.01f),
                    top.Lerp(bottom, b.Y * 0.01f), top.Lerp(bottom, c.Y * 0.01f));
            }
        }
    }

    private static class Paper
    {
        public static readonly Cutout W = new(
            new(0,5), new(27,0), new(23,11), new(29,61), new(43,24), new(56,23),
            new(70,62), new(74,14), new(69,6), new(101,2), new(90,36), new(81,42),
            new(89,40), new(79,96), new(60,100), new(50,59), new(40,94),
            new(32,93), new(19,100), new(10,59), new(18,62), new(8,53), new(6,14));
        public static readonly Cutout R = new(
            new(0,5), new(67,0), new(96,10), new(93,23), new(67,19), new(33,20),
            new(34,40), new(66,36), new(94,31), new(92,42), new(64,52),
            new(86,79), new(77,76), new(101,94), new(69,99), new(38,56),
            new(32,57), new(35,89), new(43,96), new(1,100), new(9,88),
            new(8,65), new(19,58), new(8,60), new(7,15));
        public static readonly Cutout Bridge = new(new(66,17), new(96,10), new(94,39), new(65,38));
        public static readonly Cutout[] Y =
        [
            new(new(-2,6), new(38,0), new(35,9), new(51,39), new(67,6), new(103,2),
                new(86,20), new(76,22), new(82,24), new(63,56), new(64,86), new(76,96),
                new(33,100), new(36,79), new(46,72), new(36,74), new(37,55), new(8,12)),
            new(new(0,1), new(33,4), new(49,35), new(65,9), new(61,3), new(102,-1),
                new(64,56), new(66,68), new(56,75), new(65,73), new(68,100),
                new(24,94), new(36,86), new(35,57), new(18,34), new(29,35), new(14,29)),
            new(new(-4,5), new(32,1), new(49,40), new(69,2), new(86,5), new(102,0),
                new(76,37), new(67,39), new(72,42), new(63,55), new(61,89), new(72,96),
                new(45,100), new(47,92), new(38,100), new(29,99), new(36,54), new(6,16))
        ];
        public static readonly Cutout Mark = new(
            new(8,5), new(69,0), new(92,5), new(74,30), new(49,37), new(72,35),
            new(62,64), new(30,69), new(27,47), new(16,22));
        public static readonly Cutout Dot = new(new(22,80), new(69,76), new(76,93), new(39,102), new(15,96));
        public static readonly Color Fibre = new("fff1ce"), Tan = new("dfb578"), Edge = new("a2582b"),
            Shadow = new("572819"), Fold = new("bf7839"), Glint = new("fff8da");
    }

    private void Shout()
    {
        const string cry = "WRYYYYYYYYYY!!!";
        float h = _size.Y;
        float span = Mathf.Clamp(_focus.X - h * 0.41f, _size.X * 0.38f, _size.X * 0.514f);
        float unit = span / 15.8f;
        float fade = 1f - Ease(Exit - 0.09f, Exit + 0.07f);
        for (int layer = 0; layer < 3; layer++)
        {
            float x = 0.035f * _size.X;
            for (int i = 0; i < cry.Length; i++)
            {
                float age = Clock - Roar - 0.017f * i;
                if (age <= 0) break;
                float f = i / 14f;
                float pop = Part(age, 0.048f) + 0.23f * Mathf.Sin(Part(age, 0.14f) * Mathf.Pi);
                float step = unit * (i == 0 ? 1.94f : i == 1 ? 1.48f : i > 11 ? 0.74f : 1f);
                float y = h * (0.432f - 0.30f * f + 0.136f * f * f + 0.008f * Mathf.Sin(i * 4.1f)
                    + 0.005f * Mathf.Sin(Clock * 87f + i));
                float size = h * (0.181f - 0.087f * f + 0.014f * Mathf.Cos(0.48f * i)) * pop;
                float slant = 0.16f + 0.056f * Mathf.Sin(i * 2.45f);
                Vector2 across = new(step * 0.94f, step * (-0.27f + 0.21f * f));
                Vector2 down = new(-size * slant, size);
                Vector2 anchor = new Vector2(x, y) - down * 0.5f + new Vector2(-0.003f, 0.008f) * h * (2 - layer);
                _fx.Place(new Transform2D(across * 0.01f, down * 0.01f, anchor));
                Letter(cry[i], i, layer, fade);
                if (layer == 2 && i % 3 != 1 && age < 0.54f)
                {
                    _fx.Unplace();
                    // A loose corner peels away as the letter unfolds, then turns edge-on.
                    float q = Part(age, 0.54f);
                    float side = i % 2 == 0 ? -1f : 1f;
                    Vector2 edge = anchor + across * (side < 0 ? 0.18f : 0.61f) + down * (side < 0 ? 0.03f : 0.95f);
                    Vector2 at = edge + h * q * new Vector2(-0.094f + 0.035f * Mathf.Cos(i),
                        side * (0.20f - 0.09f * q) + 0.10f * q);
                    Vector2 torn = Vector2.FromAngle(i + q * 5f) * (h * (0.012f + 0.004f * Mathf.Sin(i)) * (1 - q));
                    Vector2 fold = torn.Orthogonal() * (0.55f * Mathf.Cos(q * 10f + i));
                    _fx.Triangle(at - torn, at + fold, at + torn, new Color(Paper.Fibre, fade));
                    _fx.Triangle(at - torn, at - fold, at + torn * 0.46f, new Color(Paper.Tan, fade));
                }
                x += step;
            }
        }
        _fx.Unplace();
    }

    private void Letter(char ch, int i, int layer, float fade)
    {
        Color ink = new(layer == 0 ? Paper.Shadow : layer == 1 ? Paper.Edge : Paper.Fibre, fade);
        Color foot = layer == 2 ? new Color(Paper.Tan, fade) : ink;
        Cutout shape = ch switch { 'W' => Paper.W, 'R' => Paper.R, 'Y' => Paper.Y[i % 3], _ => Paper.Mark };
        shape.Draw(_fx, ink, foot);
        if (ch == 'R') Paper.Bridge.Draw(_fx, ink, foot);
        if (ch == '!') Paper.Dot.Draw(_fx, ink, foot);
        if (layer != 2) return;

        Color fold = new(Paper.Fold, fade * 0.82f), light = new(Paper.Glint, fade * 0.87f);
        switch (ch)
        {
            case 'W':
                _fx.Triangle(new(0,5), new(27,0), new(6,14), light);
                _fx.Triangle(new(19,100), new(16,84), new(37,78), fold);
                _fx.Triangle(new(16,84), new(37,78), new(30,86), light);
                _fx.Triangle(new(61,98), new(79,96), new(69,91), fold);
                break;
            case 'R':
                _fx.Triangle(new(67,0), new(96,10), new(72,14), fold);
                _fx.Triangle(new(8,65), new(29,53), new(16,65), light);
                _fx.Triangle(new(69,99), new(58,83), new(86,96), fold);
                break;
            case 'Y':
                if (i % 3 == 0)
                    _fx.Triangle(new(33,100), new(35,89), new(62,79), fold);
                else if (i % 3 == 1)
                    _fx.Triangle(new(61,3), new(102,-1), new(87,17), light);
                else
                    _fx.Triangle(new(4,14), new(32,1), new(41,22), new Color(Paper.Tan, fade * 0.71f));
                _fx.Triangle(new(37,55), new(63,55), new(37,61), new Color(Paper.Fold, 0.42f * fade));
                break;
            default:
                _fx.Triangle(new(8,5), new(69,0), new(15,21), light);
                _fx.Triangle(new(30,69), new(62,64), new(32,54), fold);
                break;
        }
    }
}
