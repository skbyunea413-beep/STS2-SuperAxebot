using Godot;
using static SuperAxebot.SuperAxebotCode.Moves.View.BonePuppet.Channel;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>Non-blocking Stock entrances. Only the Spine sprite moves, never the hitbox or HP bar.</summary>
internal sealed class BuddyArrival
{
    public enum Kind { Vanilla, Hero, Hover, Parachute, Door, Teleport }
    public static float Length(Kind kind) => kind switch
    {
        Kind.Hero => 1.09f, Kind.Hover => 1.48f, Kind.Parachute => 1.76f, Kind.Door => 1.65f,
        Kind.Teleport => 1.34f, _ => 1.52f
    };

    private const string BeforePose = "before_world_transforms_change";
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Node2D, BuddyArrival> Active = new();
    private readonly Node2D _body, _rear = new(), _front = new();
    private readonly ShapeBatch _back = new(), _fx = new();
    private readonly Kind _kind;
    private readonly Transform2D _home, _stage;
    private readonly Color _tint, _shade;
    private readonly GodotObject? _shadow;
    private readonly BonePuppet _rig;
    private readonly Callable _tick;
    private readonly Action<string> _beat;
    private readonly float _speed, _sky;
    private float _t, _last = -1f;
    private ulong _frame;

    private static readonly Color Gold = new("f2aa49"), Cream = new("ffe3a0"), Brass = new("b16a36"),
        Umber = new("63362e"), Wine = new("793538"), Ember = new("df5930"), Smoke = new("a97756");

    public static void Settle(Node2D? body)
    {
        if (body != null && Active.TryGetValue(body, out var arrival)) arrival.Stop();
    }

    public static bool Play(Node2D body, Kind kind, float speed, Action<string> beat)
    {
        Settle(body);
        if (kind == Kind.Vanilla || !body.IsInsideTree() || !body.HasSignal(BeforePose) ||
            !body.HasMethod("get_skeleton") || body.Call("get_skeleton").AsGodotObject() is not { } skeleton)
            return false;
        var a = new BuddyArrival(body, skeleton, kind, speed, beat);
        Active.Add(body, a);
        body.TreeExiting += a.Stop;
        body.Connect(BeforePose, a._tick);
        a.Pose();
        return true;
    }

    private BuddyArrival(Node2D body, GodotObject skeleton, Kind kind, float speed, Action<string> beat)
    {
        _kind = kind;
        _body = body;
        _home = body.Transform;
        _tint = body.Modulate;
        _speed = speed;
        _beat = beat;
        _rig = new BonePuppet(skeleton);
        _shadow = skeleton.Call("find_slot", "shadow").AsGodotObject();
        _shade = _shadow?.Call("get_color").AsColor() ?? Colors.White;
        float forward = _home.X.X < 0 ? 1 : -1;
        // A standing Axebot is roughly 3000 Spine units tall. Draw in thousandths of that height.
        _stage = new Transform2D(Vector2.Right * (forward * 3f * _home.X.Length()),
            Vector2.Down * (3f * _home.Y.Length()), _home.Origin);
        _sky = Mathf.Max(1150f, body.GlobalPosition.Y / (3f * body.GlobalTransform.Y.Length()) + 150f);
        Node parent = body.GetParent();
        parent.AddChild(_rear);
        parent.MoveChild(_rear, body.GetIndex());
        parent.AddChild(_front);
        _rear.Transform = _front.Transform = _stage;
        _rear.Draw += () => _back.Flush(_rear);
        _front.Draw += () => _fx.Flush(_front);
        _tick = Callable.From((GodotObject _) => Tick());
        _frame = Engine.GetProcessFrames();
    }

    private void Tick()
    {
        ulong frame = Engine.GetProcessFrames();
        if (frame == _frame) return;
        _frame = frame;
        _last = _t;
        _t += (float)_body.GetProcessDeltaTime() * _speed;
        var track = _body.Call("get_animation_state").AsGodotObject()?.Call("get_current", 0).AsGodotObject();
        if (_t >= Length(_kind) || track?.Call("get_loop").AsBool() == false || !_body.Visible)
        {
            Stop();
            return;
        }
        Pose();
    }

    private void Stop()
    {
        if (!Active.Remove(_body)) return;
        _body.TreeExiting -= Stop;
        if (_body.IsConnected(BeforePose, _tick)) _body.Disconnect(BeforePose, _tick);
        _body.Transform = _home;
        _body.Modulate = _tint;
        _shadow?.Call("set_color", _shade);
        _rig.Clear();
        _rig.Push();
        _rear.QueueFree();
        _front.QueueFree();
    }

    private float S(float from, float to) => Mathf.SmoothStep(from, to, _t);
    private void Cue(float at, string name)
    {
        if (_last < at && _t >= at) _beat(name);
    }
    private void Set(string name, BonePuppet.Channel c, float value) => _rig.Set(_rig.Bone(name), c, value);

    private void Place(Vector2 offset, float tilt = 0f, float scale = 1f, float opacity = 1f)
    {
        float a = tilt * Mathf.Sign(_stage.X.X);
        _body.Transform = new Transform2D(_home.X.Rotated(a) * scale, _home.Y.Rotated(a) * scale, _stage * offset);
        _body.Modulate = new Color(_tint, _tint.A * opacity);
        _shadow?.Call("set_color", new Color(_shade, _shade.A * Mathf.Clamp(1f + offset.Y / 60f, 0f, 1f)));
        float shade = opacity * Mathf.Clamp(-offset.Y / 60f, 0, 1) * Mathf.Clamp(1f + offset.Y / _sky, 0, 1);
        _back.Place(new Transform2D(Vector2.Right, Vector2.Down * 0.19f, Vector2.Zero));
        _back.Halo(Vector2.Zero, 0, 410, new Color(0.13f, 0.07f, 0.055f, shade * 0.7f), new Color(0.13f, 0.07f, 0.055f, 0));
        _back.Unplace();
    }

    private void Pose()
    {
        _back.Clear();
        _fx.Clear();
        switch (_kind)
        {
            case Kind.Hero: Hero(); break;
            case Kind.Hover: Hover(); break;
            case Kind.Parachute: Parachute(); break;
            case Kind.Door: Door(); break;
            case Kind.Teleport: Teleport(); break;
        }
        _rig.Push();
        _rear.QueueRedraw();
        _front.QueueRedraw();
    }

    private void Hero()
    {
        const float hit = 0.36f;
        float u = Mathf.Min(_t / hit, 1);
        float dive = 1f - S(0.28f, 0.40f), brace = 1f - S(0.69f, 1.08f);
        float impact = S(0.29f, 0.395f) - S(0.42f, 0.78f);
        float y = -_sky * (1f - u * (0.4f + 0.6f * u));
        Place(new Vector2(-330f * (1 - u), y), 0.19f * dive);
        Set("cog", X, -230 * brace);
        Set("cog", Y, -420 * brace - 285 * impact + 380 * dive);
        Set("body", Rotation, 34 * brace + 13 * impact);
        Set("head", Rotation, -7 * brace - 34 * (S(0.49f, 0.66f) - S(0.82f, 1.08f)));
        Set("leg_ik_r", X, 420 * brace);
        Set("leg_ik_r", Y, 830 * dive);
        Set("leg_l_ik", X, -355 * brace);
        Set("leg_l_ik", Y, 170 * dive);
        Set("arm_upper_r", Rotation, 58 * brace - 5 * impact);
        Set("arm_lower_r", Rotation, -46 * brace - 6 * impact);
        Set("axe", Rotation, -9 * brace);
        Set("arm_upper_l", Rotation, 132 * brace + 24 * dive);
        Set("arm_lower_l", Rotation, 42 * brace);
        Cue(hit, "slam");
        if (_t < hit)
        {
            for (int i = 0; i < 9; i++)
            {
                Vector2 p = new(-500 + i * 106, y - 60 - i * 71 % 450);
                _back.Triangle(p, p + new Vector2(14, 0), p - new Vector2(183, 1240), new Color(Gold, u * 0.62f));
            }
        }
        Dust(hit, 1f);
    }

    private void Hover()
    {
        float pose = 1 - S(1.04f, 1.46f);
        float settle = S(0.77f, 1.135f);
        float y = -(_sky - 192) * Mathf.Pow(1f - Mathf.Min(1, _t / 0.78f), 2.5f)
            - (192 + 12 * Mathf.Sin(_t * 10)) * (1f - settle);
        float bend = S(1.07f, 1.17f) - S(1.17f, 1.37f);
        Place(new Vector2(0, y));
        Set("cog", Y, 168 * pose - 180 * bend);
        Set("cog", X, -115 * pose);
        Set("body", Rotation, -14 * pose);
        Set("head", Rotation, (-14 + 25 * S(0.56f, 0.89f)) * pose);
        Set("arm_upper_r", Rotation, 126 * pose);
        Set("arm_lower_r", Rotation, -54 * pose);
        // Foreshorten the blade while the wrist is tucked behind the waist.
        float tuck = 1 - S(1.10f, 1.37f);
        Set("axe", Rotation, -26 * pose);
        Set("axe", ScaleX, -0.79f * tuck);
        Set("axe", ScaleY, -0.79f * tuck);
        Set("arm_upper_l", Rotation, 121 * pose);
        Set("arm_lower_l", Rotation, 31 * pose);
        Set("leg_ik_r", X, -273 * pose);
        Set("leg_l_ik", X, 250 * pose);
        Set("leg_ik_r", Y, 143 * (1 - settle));
        Set("leg_ik_r", Rotation, 22 * (1 - settle));
        Set("leg_l_ik", Rotation, 16 * (1 - settle));
        float glow = S(0.16f, 0.47f) * (1f - settle);
        _back.Halo(new Vector2(0, y - 690), 0, 770, new Color(Gold, 0.49f * glow), new Color(Brass, 0));
        for (int i = 0; i < 13; i++)
        {
            float q = (_t * 0.98f + i * 0.276f) % 1f;
            Vector2 p = new((i % 2 == 0 ? -1 : 1) * (250 + 83 * i % 324), -1050f * q);
            Star(_back, p, (9 + i % 4 * 6) * glow * Mathf.Sin(q * Mathf.Pi), Cream);
        }
        Cue(1.12f, "touch");
        Dust(1.115f, 0.42f);
    }

    private void Parachute()
    {
        const float touch = 1.19f;
        float u = Mathf.Min(1f, _t / touch);
        float fall = 1f - u;
        float swing = Mathf.Sin(7f * _t - 0.6f) * (1 - S(0.88f, touch));
        float y = -_sky * (0.75f * Mathf.Pow(fall, 6) + 0.25f * fall);
        float x = 142 * swing;
        float hold = 1f - S(1.13f, 1.46f);
        float bend = S(1.12f, 1.23f) - S(1.23f, 1.49f);
        Place(new Vector2(x, y), -0.14f * swing);
        Set("cog", Y, 65 * hold - 295 * bend);
        Set("body", Rotation, -8 * hold + 13 * bend);
        Set("head", Rotation, 16 * hold);
        Set("leg_ik_r", X, -130 * hold);
        Set("leg_l_ik", X, 70 * hold);
        Set("leg_ik_r", Y, (300 + 160 * swing) * hold);
        Set("leg_l_ik", Y, (182 - 150 * swing) * hold);
        Set("arm_upper_r", Rotation, 112 * hold);
        Set("arm_lower_r", Rotation, 24 * hold);
        Set("arm_upper_l", Rotation, -7 * hold);
        Set("arm_lower_l", Rotation, 45 * hold);
        Cue(0.28f, "canopy");
        Cue(touch, "touch");
        Dust(touch, 0.5f);
        float loose = S(1.17f, 1.69f);
        float size = (1 - S(1.36f, 1.73f)) * (0.58f + 0.42f * S(0.07f, 0.33f));
        Vector2 crown = new(0.28f * x - loose * 442, y - 1170 + 906 * loose);
        Vector2 Harness(float side) => new Vector2(x, y) + new Vector2(side * 175f, -640).Rotated(-0.14f * swing);
        float a = 0.065f * swing - 0.32f * loose;
        Vector2 Panel(float w, float v) => crown + new Vector2(w, v * (1f - 0.62f * loose)).Rotated(a) * size;
        for (int i = 0; i <= 8; i++)
        {
            float r = i / 4f - 1;
            Vector2 p = Panel(613 * r, 33 - 46 * r * r);
            Vector2 harness = Harness(Mathf.Sign(r));
            Vector2 sag = (p + harness) / 2 + Vector2.Down * (100 * loose);
            if (i == 4) continue;
            _back.Line(p, sag, Cream, 5 * size);
            _back.Line(sag, harness, Cream, 5 * size);
        }
        // Eight stitched gores with a scalloped skirt and a raised crown.
        for (int i = 0; i < 8; i++)
        {
            Vector2 Point(float r, float v)
            {
                float w = (i + r) / 4f - 1;
                float scallop = Mathf.Sin(r * Mathf.Pi);
                float radius = Mathf.Cos(v * Mathf.Pi / 2);
                float top = Mathf.Sin(v * Mathf.Pi / 2);
                return Panel(613 * w * radius, (31 + 46 * scallop - 45 * w * w) * radius
                    - top * (407 - 175 * w * w * radius + 17 * scallop));
            }
            bool pale = i % 2 == 0;
            for (int j = 0; j < 10; j++)
            for (int k = 0; k < 6; k++)
            {
                float r = k / 6f, v = j / 10f;
                Color c = j == 0 ? (pale ? Brass : Wine)
                    : k == 5 ? (pale ? Gold : new Color("af4027"))
                    : k == 0 || j > 7 ? (pale ? new Color("fff1b4") : new Color("fa8f42"))
                    : pale ? Cream : Ember;
                _back.Quad(Point(r, v), Point(r + 1f/6, v), Point(r + 1f/6, v + 0.1f), Point(r, v + 0.1f), c);
            }
        }
        _back.Circle(Panel(0, -404), 19 * size, Brass);
    }

    private void Door()
    {
        float unfold = S(0.04f, 0.265f) - S(1.32f, 1.58f);
        float open = S(0.255f, 0.59f) - S(1.01f, 1.335f);
        float step = S(0.505f, 1.025f);
        float hop = 4 * step * (1 - step);
        float bend = S(0.94f, 1.06f) - S(1.06f, 1.31f);
        Place(new Vector2(-123 * (1 - step), -119 * (1 - step) - 103 * hop),
            0.084f * hop, 0.64f + 0.36f * step, S(0.505f, 0.68f));
        Set("body", Rotation, 13 * hop + 19 * bend);
        Set("cog", Y, -225 * bend);
        Set("head", Rotation, -23 * hop);
        Set("arm_upper_r", Rotation, 75 * (1 - step) + 44 * hop);
        Set("arm_lower_r", Rotation, 27 * hop);
        Set("arm_upper_l", Rotation, -72 * (1 - step) + 32 * hop);
        Set("arm_lower_l", Rotation, 28 * hop);
        Set("leg_l_ik", Y, 535 * hop);
        Set("leg_l_ik", X, -388 * hop);
        Set("leg_ik_r", Y, 440 * (S(0.785f, 0.98f) - S(0.98f, 1.16f)));
        Cue(0.14f, "open");
        Cue(1.016f, "touch");
        Dust(1.02f, 0.55f);

        float blink = S(0, 0.105f) - S(0.13f, 0.38f) + S(1.31f, 1.52f) - S(1.52f, 1.65f);
        Vector2 centre = new(-115, -593 + 19 * Mathf.Sin(_t * 4));
        if (unfold > 0)
        {
            float scale = unfold + 0.063f * Mathf.Sin(S(0.17f, 0.36f) * Mathf.Pi);
            _back.Place(new Transform2D(Vector2.Right * scale, Vector2.Down * scale, centre));
            Color rose = new("bd4a49"), peach = new("f79765"), shade = new("733344"), azure = new("5beed4");
            void Rect(float x, float y, float w, float h, Color color) =>
                _back.Quad(new(x,y), new(x+w,y), new(x+w,y+h), new(x,y+h), color);
            _back.Halo(Vector2.Zero, 0, 870, new Color(azure, 0.46f * open), new Color(azure, 0f));
            Rect(-325,-495,680,1015,shade);
            Rect(-325,-503,649,1002,rose);
            Rect(-299,-461,595,932,new Color("123843"));
            Rect(-330,-503,658,31,peach);
            Rect(-323,-474,19,950,peach);
            Rect(-313,457,628,21,Gold);
            Rect(-278,-443,552,886,new Color("257475"));
            _back.Halo(Vector2.Zero, 0f, 427f, new Color("173744"), new Color(0.10f, 0.24f, 0.26f, 0));
            for (int i = 0; i < 24; i++)
            {
                float w = i * 127 % 490 - 245;
                float v = 404 - 807 * ((i * 0.293f + _t * 0.26f) % 1);
                Star(_back, new Vector2(w, v), 8f + 12f * Mathf.Sin(i + _t * 4), i % 2 == 0 ? azure : Cream);
            }

            // Hinge at the left jamb. The free edge moves towards the viewer as it swings.
            float angle = open * 2.11f;
            Vector2 At(float x, float y)
            {
                float depth = x * Mathf.Sin(angle);
                return new(-294 + 588 * x * Mathf.Cos(angle) * (1 + 0.16f * depth),
                    y * (1 + 0.19f * depth));
            }
            void Board(float x, float y, float w, float h, Color c) =>
                _back.Quad(At(x,y), At(x+w,y), At(x+w,y+h), At(x,y+h), c);
            Vector2 edge = new(28 * Mathf.Sin(angle), 0);
            _back.Quad(At(1,-460), At(1,-460)+edge, At(1,460)+edge, At(1,460), shade);
            Board(0,-461,1,922,rose);
            Board(0.02f,-452,0.95f,882,new Color("dc6253"));
            Board(0.04f,-450,0.92f,13,peach);
            for (int i = 0; i < 2; i++)
            {
                float y = i == 0 ? -388 : 83, h = i == 0 ? 382 : 281;
                Board(0.114f,y,0.76f,h,shade);
                Board(0.114f,y + 14,0.76f,h,peach);
                Board(0.135f,y + 14,0.72f,h - 11,rose);
                Board(0.172f,y + 33,0.65f,h - 52,new Color("d95a4b"));
            }
            Vector2 knob = At(0.833f,36);
            _back.Circle(knob + new Vector2(0,10), 44, Umber);
            _back.Circle(knob, 39, Gold);
            _back.Circle(knob + new Vector2(-8,-9), 21, Cream);
            _back.Unplace();
        }
        Star(_back, centre, 485 * blink, Cream);
        for (int i = 0; i < 12; i++)
        {
            Vector2 point = centre + Vector2.FromAngle(i * 2.4f) * new Vector2(456, 609) * unfold;
            Star(_back, point, (15 + i % 3 * 14) * (blink + 0.21f * open), i % 2 == 0 ? Cream : Gold);
        }
    }

    private void Teleport()
    {
        const float snap = 0.355f;
        float reveal = S(snap - 0.035f, snap + 0.018f);
        float hold = 1 - S(0.91f, 1.29f);
        float release = S(0.88f, 1.05f) - S(1.05f, 1.32f);
        float catchUp = S(snap, 0.41f) - S(0.41f, 0.56f);
        Place(Vector2.Zero, opacity: reveal);
        // The last streak widens into the sprite. Both feet stay on their marks.
        float width = Mathf.Lerp(0.12f, 1f, S(snap - 0.04f, snap + 0.05f)) + 0.045f * catchUp;
        _body.Transform = new Transform2D(_home.X * width, _home.Y, _home.Origin);
        Set("cog", Y, 80 * hold - 85 * catchUp);
        Set("body", Rotation, -4 * hold + 3 * catchUp);
        Set("head", Rotation, 9 * hold - 11 * release);
        Set("leg_ik_r", X, -88 * hold);
        Set("leg_l_ik", X, 39 * hold);
        Set("arm_upper_l", Rotation, 54 * hold);
        Set("arm_lower_l", Rotation, -9 * hold);
        // Fold the wrist to the brow, then lift it clear before dropping the elbow.
        Set("arm_upper_r", Rotation, -56 * hold - 7 * release);
        Set("arm_lower_r", Rotation, -31 * hold + 15 * release);
        Set("axe", Rotation, 46 * hold + 18 * release);
        float tuck = 1 - S(0.95f, 1.16f);
        Set("axe", ScaleX, -0.61f * tuck);
        Set("axe", ScaleY, -0.61f * tuck);

        Cue(0.012f, "zip");
        Cue(0.135f, "zip");
        Cue(0.275f, "snap");
        WarpLines(0, -412, -1);
        WarpLines(0.125f, 315, 1);
        WarpLines(0.25f, 0, -1, true);
        float flash = S(0.3f, snap) - S(snap, 0.59f);
        if (flash > 0)
        {
            Vector2 core = new(0, -530);
            _back.Halo(core, 0, 730, new Color(Cream, 0.83f * flash), new Color(Gold, 0f));
            _back.Place(new Transform2D(Vector2.Right, Vector2.Down * 0.16f, core));
            Star(_back, Vector2.Zero, 1180 * flash, Cream);
            _back.Unplace();
        }
        Star(_fx, new(53, -836), 96 * (S(0.46f, 0.5f) - S(0.5f, 0.68f)), Cream);
    }

    // Alternate the sweep, with narrow leads and long tapered tails. The last fan splits
    // around the actual sprite so the face is readable as soon as it snaps into view.
    private void WarpLines(float start, float x, int direction, bool last = false)
    {
        float age = _t - start;
        if (age < 0 || age >= 0.34f) return;
        int count = last ? 44 : 27;
        for (int i = 0; i < count; i++)
        {
            float u = (age - i * 31 % 67 * 0.001f) / (last ? 0.245f : 0.158f);
            if (u <= 0 || u >= 1) continue;
            float lane = (i * 13 % count) * 2f / (count - 1) - 1f;
            float pulse = Mathf.Sin(u * Mathf.Pi);
            float spread = last ? 300 + 210 * u : 210;
            float dx = lane * spread + (last ? Mathf.Sign(lane) * 135 * u : direction * (0.5f - u) * 190);
            float y = -570 + (i * 97 % 221 - 110) + direction * (u - 0.5f) * 920;
            Vector2 mid = new(x + dx, y);
            Vector2 tail = new Vector2(last ? 0 : 0.085f, -1) * (direction * (390 + i * 163 % 600) * pulse);
            Vector2 half = Vector2.Right * ((i % 4 == 0 ? 13 : 4 + i % 5) * pulse);
            Color ink = i % 3 == 0 ? new Color("502e27") : i % 3 == 1 ? Cream : Gold;
            Color solid = new(ink, pulse * (last ? 1 : 0.85f));
            Color clear = new(ink, 0);
            var layer = i % 3 == 0 ? _back : _fx;
            // Let the tips die at the feet instead of streaking through the floor.
            Vector2 tip = mid - tail * 0.35f;
            Vector2 end = mid + tail;
            end.Y = Mathf.Min(end.Y, 0);
            tip.Y = Mathf.Min(tip.Y, 0);
            layer.Triangle(mid - half, mid + half, end, solid, solid, clear);
            layer.Triangle(mid - half, mid + half, tip, solid, solid, clear);
        }
    }


    private static void Star(ShapeBatch on, Vector2 centre, float radius, Color colour)
    {
        if (radius <= 0) return;
        for (int i = 0; i < 4; i++)
        {
            Vector2 ray = Vector2.FromAngle(Mathf.Pi * 0.5f * i) * radius;
            Vector2 side = ray.Orthogonal() * 0.115f;
            on.Triangle(centre - side, centre + side, centre + ray * (i % 2 == 0 ? 0.63f : 1), colour);
        }
    }

    private void Dust(float at, float weight)
    {
        float age = _t - at;
        if (age < 0 || age >= 0.49f) return;
        float p = Mathf.Min(1, age / 0.32f);
        if (p < 1)
        {
            _fx.Place(new Transform2D(Vector2.Right, Vector2.Down * 0.14f, Vector2.Zero));
            _fx.Arc(Vector2.Zero, (190 + 917 * p * (2 - p)) * weight, 0, Mathf.Tau, 56,
                new Color(Cream, 1 - p), 47 * weight * (1 - p));
            _fx.Unplace();
        }
        for (int i = 0; i < 42; i++)
        {
            float side = i % 2 == 0 ? -1 : 1, k = (i * 19 % 43) / 43f;
            float q = age / (0.29f + 0.2f * k);
            if (q >= 1) continue;
            Vector2 d = new Vector2(side, -0.085f - 1.1f * k * k);
            Vector2 foot = Vector2.Right * side * (97 + i * 37 % 224);
            if (weight > 0.8f && p < 0.7f)
            {
                Vector2 tip = foot + d * (171 + (i * 173 % 382)) * (1 - p);
                _fx.Triangle(foot - Vector2.Right * 62, foot + Vector2.Right * 62, tip,
                    new Color(i % 3 == 0 ? Cream : Gold, 1f - p / 0.7f));
            }
            Vector2 centre = foot + (d * (1 - 0.37f * q) + Vector2.Down * q * 0.45f) * q * (425 + i * 93 % 620) * weight;
            if (centre.Y > 24) continue;
            Vector2 chip = Vector2.FromAngle(i + 7 * age) * (1 - q) * weight * (13 + i * 29 % 31);
            Vector2 across = chip.Orthogonal() * 0.6f;
            _fx.Quad(centre - chip, centre + across, centre + chip, centre - across, i % 4 == 1 ? Cream : Smoke);
        }
    }
}
