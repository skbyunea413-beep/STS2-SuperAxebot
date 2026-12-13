using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>A final uppercut, with its own real-time hit stop and no landing.</summary>
internal sealed class RocketRingOut
{
    public const float Freeze = 0.285f, Exit = 0.46f, Title = 0.69f, Length = 1.72f;
    private readonly ShapeBatch _back = new(), _fx = new();
    private readonly Node2D _rear = new(), _front = new() { ZIndex = 200 };
    private readonly Vector2 _size;
    private readonly float _h;
    private float _last = -1f;
    private Vector2 _hit, _axis, _focus;
    private readonly Node2D _actor;
    private Transform2D _home;
    private bool _pushed;
    private static readonly Color Coal = new("250f13"), Red = new("dc2522"), Tangerine = new("ff8233"),
        Sun = new("ffe590"), Hot = new("fffbe1"), Coral = new("ff4366"), Pink = new("ffb6b9");

    public bool Confirmed { get; private set; }
    public void Confirm() => Confirmed = true;

    public RocketRingOut(Node2D actor, Node behind, Node front)
    {
        _actor = actor;
        _size = actor.GetViewportRect().Size;
        _h = _size.Y;
        behind.AddChild(_rear);
        front.AddChild(_front);
        _front.GlobalTransform = _rear.GlobalTransform = Transform2D.Identity;
        _rear.Draw += () => _back.Flush(_rear);
        _front.Draw += () => _fx.Flush(_front);
    }

    public void ResetView()
    {
        if (!_pushed) return;
        if (GodotObject.IsInstanceValid(_actor)) _actor.Transform = _home;
        _pushed = false;
    }

    public void Stop()
    {
        ResetView();
        if (GodotObject.IsInstanceValid(_rear)) _rear.QueueFree();
        if (GodotObject.IsInstanceValid(_front)) _front.QueueFree();
    }

    private static float Ramp(float t, float span) => Mathf.Clamp(t / span, 0, 1);
    private static float Out(float t) => t * (2f - t);
    private static float Seed(int i) => ((i * 73 + 31) % 157) / 157f;

    public Vector2 Flight(float t, Vector2 contact, float direction, out float turns)
    {
        if (_last < 0)
        {
            _hit = contact;
            float slope = Mathf.Clamp(Mathf.Sign(direction) * 0.29f, -contact.X / _h, (_size.X - contact.X) / _h);
            _axis = new Vector2(slope, -1f);
        }
        float u = Ramp(t - Freeze, Exit - Freeze);
        turns = 0.42f * u;
        float lift = u * (1.38f - 0.38f * u) * (_hit.Y + 0.13f * _h);
        // Clear even a very tall boss, without touching its visibility or combat bounds.
        return _hit - contact + _axis * (lift + Ramp(t - Exit, 0.06f) * _h * 2f);
    }

    public void Frame(float t, ref Transform2D victimPose, Action<string>? beat)
    {
        if (t < 0 || !GodotObject.IsInstanceValid(_front) || !GodotObject.IsInstanceValid(_rear)) return;
        if (_last < 0) beat?.Invoke("finish");
        if (_last < Exit && t >= Exit) beat?.Invoke("ring");
        if (_last < Title && t >= Title && Confirmed) beat?.Invoke("game");
        // Punch in only on the two combatants. Keep the HUD and the actual room camera still.
        float zoom = (0.72f + 0.28f * Out(Ramp(t, 0.11f))) * (1f - Out(Ramp(t - Freeze, 0.125f)));
        _focus = _hit.Lerp(_size * new Vector2(0.47f, 0.51f), zoom);
        if (zoom > 0)
        {
            _home = _actor.Transform;
            _pushed = true;
            float size = 1f + zoom * 0.33f;
            Transform2D lens = new(Vector2.Right * size, Vector2.Down * size, _focus - _hit * size);
            _actor.GlobalTransform = lens * _actor.GlobalTransform;
            victimPose = lens * victimPose;
        }
        _last = t;
        _back.Clear();
        _fx.Clear();
        float shade = 1f - Ramp(t - Length + 0.24f, 0.24f);
        Wash(_back, new Color(Coal, (0.46f + 0.50f * (1f - Ramp(t - Freeze, 0.17f))) * shade));
        if (t < Freeze + 0.13f) FreezeFrame(t);
        if (t >= Freeze && t < Exit + 0.84f) Plume(t);
        if (Confirmed && t >= Title) Game(t - Title);
        _rear.QueueRedraw();
        _front.QueueRedraw();
    }

    private void Wash(ShapeBatch batch, Color colour)
    {
        Vector2 pad = _size * 0.12f;
        batch.Quad(-pad, new(_size.X + pad.X, -pad.Y), _size + pad, new(-pad.X, _size.Y + pad.Y), colour);
    }

    private void FreezeFrame(float t)
    {
        float live = 1f - Ramp(t - Freeze, 0.13f);
        float shock = Out(Ramp(t, 0.16f));
        Vector2 focus = _focus + Vector2.Down * (_h * 0.054f);
        _back.Halo(focus, 0, _h * 0.97f, new Color(Coal, live), new Color(Red, 0.26f * live));
        // A broken sunburst in three layers. Each tongue has a hooked, torn tip.
        for (int i = 0; i < 57; i++)
        {
            float k = Seed(i), l = Seed(i * 11);
            Vector2 d = Vector2.FromAngle(i * Mathf.Tau / 57f + 0.047f * k);
            Vector2 n = d.Orthogonal();
            float r = _h * (0.15f + 0.27f * l + 0.09f * shock + 0.035f * Mathf.Sin(30 * t + i));
            for (int j = 0; j < 3; j++)
            {
                float radius = r + j * _h * 0.060f;
                Vector2 a = focus + d * radius;
                Vector2 b = focus + d * (_h * 2.05f);
                Vector2 w = n * _h * (0.047f + 0.184f * k) * (1f - j * 0.32f);
                Vector2 cut = a + (b - a) * 0.13f + w * 0.18f;
                Color c = new(j == 0 ? Red : j == 1 ? Tangerine : Sun, live * (j == 2 ? 0.94f : 1f));
                _back.Triangle(a, b - w, cut, c);
                if (j == 1)
                    _back.Triangle(cut - w * 0.4f, a + w * 0.20f, b + w * 0.15f, new Color(Sun, live * 0.81f));
                _back.Quad(b - w, b + w, cut + d * _h * 0.08f, cut, c);
            }
        }
        for (int i = 0; i < 6; i++)
        {
            Vector2 d = Vector2.FromAngle(i * 2.4f + 0.34f);
            Vector2 a = focus + d * _h * 0.10f;
            for (int j = 1; j <= 7; j++)
            {
                Vector2 b = focus + _h * (d * (0.10f + j * 0.132f)
                    + d.Orthogonal() * (Seed(i * 13 + j + (int)(t * 13f)) - 0.5f) * 0.19f);
                Vector2 w = (b - a).Normalized().Orthogonal() * _h * (0.031f - 0.003f * j);
                _back.Quad(a - w, a + w, b + w * 0.22f, b - w * 0.22f, new Color(Red, live));
                _back.Triangle(a - w * 0.26f, a + w * 0.26f, b, new Color(Hot, live));
                a = b;
            }
        }
        float spark = live * (1f - 0.67f * shock);
        _fx.Halo(focus, 0, _h * 0.26f, new Color(Tangerine, spark), new Color(Red, 0));
        Star(focus, _h * 0.27f * spark, -0.24f, Hot);
        for (int i = 0; i < 18; i++)
        {
            Vector2 d = Vector2.FromAngle(i * 2.4f);
            float k = Seed(i);
            Vector2 p = focus + d * _h * (0.07f + shock * (0.09f + k * 0.18f));
            Vector2 w = d.Orthogonal() * (_h * 0.008f * live);
            _fx.Triangle(p - w, p + w, p + d * _h * (0.025f + k * 0.068f), new Color(Sun, live));
        }
        if (t < 0.065f) Wash(_fx, new Color(Hot, 0.55f * (1f - t / 0.065f)));
    }

    private void Star(Vector2 p, float size, float angle, Color c)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector2 dir = Vector2.FromAngle(angle + i * Mathf.Pi * 0.5f);
            Vector2 side = dir.Orthogonal() * size * 0.106f;
            _fx.Triangle(p - side, p + side, p + dir * size * (i % 2 == 0 ? 1f : 0.74f), c);
        }
    }

    private void Plume(float t)
    {
        float age = t - Exit;
        float u = Out(Ramp(t - Freeze, Exit - Freeze));
        float burst = Out(Ramp(age, 0.085f));
        float live = 1f - Out(Ramp(age - 0.105f, 0.55f));
        Vector2 rim = _hit + _axis * _hit.Y;
        Vector2 d = _axis.Normalized(), n = d.Orthogonal();
        Vector2 start = _focus - d * _h * 0.02f;
        Vector2 end = start.Lerp(rim + d * _h * 0.24f, u);
        if (age >= 0) start = start.Lerp(rim - d * (_h * 1.25f), burst);
        float width = (0.044f + 0.136f * burst) * _h * live;
        // The narrow launch trail opens back down from the top edge as the fighter exits.
        for (int i = 0; i < 5 && live > 0; i++)
        {
            Color c = i switch { 0 => Red, 1 => Coral, 2 => Tangerine, 3 => Pink, _ => Hot };
            Vector2 w = n * width * (1f - i * 0.204f);
            Color a = new(c, live * (i == 0 ? 0.23f : i == 1 ? 0.63f : 0.90f));
            Color b = new(c, 0f);
            Vector2 mid = start.Lerp(end, 0.64f);
            _back.Triangle(start - w, mid - w, mid + w, b, a, a);
            _back.Triangle(start - w, mid + w, start + w, b, a, b);
            _back.Quad(mid - w, end - w, end + w, mid + w, a);
        }
        if (age < 0) return;
        _fx.Halo(rim, 0, 0.51f * _h, new Color(Pink, live * 0.83f), new Color(Coral, 0));
        Star(rim, 0.49f * _h * live, 0.12f, Hot);
        if (age < 0.075f) Wash(_fx, new Color(Hot, 0.69f * (1 - age / 0.075f)));
        for (int i = 0; i < 4; i++)
        {
            float q = Ramp(age - i * 0.041f, 0.39f);
            if (q <= 0 || q >= 1) continue;
            float span = _h * (0.096f + 0.34f * Out(q));
            Vector2 p = rim - d * _h * (0.08f + 0.21f * i - 0.09f * q);
            _fx.Place(new Transform2D(n, d * (0.17f + q * 0.055f), p));
            _fx.Arc(Vector2.Zero, span, 0, Mathf.Tau, 64, new Color(Coral, 1f - q), _h * 0.040f * (1f - q));
            _fx.Arc(Vector2.Zero, span, 0.14f, 3.04f, 40, new Color(Hot, 1f - q), _h * 0.015f * (1f - q));
            _fx.Unplace();
        }
        for (int i = 0; i < 48; i++)
        {
            float k = Seed(i), side = i % 2 == 0 ? 1 : -1;
            float q = Ramp(age - 0.13f * k, 0.40f + 0.29f * Seed(i * 5));
            if (q <= 0 || q >= 1) continue;
            Vector2 pos = rim + _h * (n * side * (0.025f + (0.095f + 0.28f * k) * Out(q))
                - d * (0.065f + Seed(i * 17) * 0.91f - 0.28f * q));
            float s = _h * (1f - q) * (0.02f + k * 0.063f);
            if (i % 3 == 0)
            {
                _fx.Halo(pos, 0f, 1.52f * s, new Color(Coral, 0.7f), new Color(Coral, 0));
                Star(pos, s, 0.28f - 0.8f * q, Hot);
            }
            else
            {
                Vector2 w = n * s * 0.095f;
                _fx.Triangle(pos - w, pos + w, pos + d * s * 3.9f, i % 2 == 0 ? Sun : Pink);
            }
        }
    }

    // Letter faces are cut at the bright horizontal reflection. The bevel, dark
    // backing and face share the same contour even during the landing squash.
    private sealed class Letter(float x, params Vector2[] path)
    {
        private readonly int[] _triangles = Geometry2D.TriangulatePolygon(path);
        private static readonly Color Green = new("54e45b"), Mint = new("c5ff90"), Shade = new("11312a");
        private static Color Hue(float y) => y < 42 ? Mint.Lerp(Hot, Ramp(y, 38f)) :
            Hot.Lerp(Green, Ramp(y - 42f, 32f));

        public void Paint(ShapeBatch fx, int layer, float alpha)
        {
            Vector2 offset = new(x, layer == 0 ? 5f : layer == 1 ? 1f : 0f);
            if (layer < 2)
            {
                Color c = new(layer == 0 ? Shade : new Color("fcffd8"), alpha);
                float r = layer == 0 ? 8f : 1.9f;
                for (int i = 0; i < path.Length; i++)
                {
                    Vector2 p = path[i] + offset;
                    fx.Line(p, path[(i + 1) % path.Length] + offset, c, 2f * r);
                    fx.Circle(p, r, c);
                }
                return;
            }
            for (int i = 0; i < _triangles.Length; i += 3)
            {
                Vector2 a = path[_triangles[i]], b = path[_triangles[i + 1]], c = path[_triangles[i + 2]];
                fx.Triangle(a + offset, b + offset, c + offset,
                    new Color(Hue(a.Y), alpha), new Color(Hue(b.Y), alpha), new Color(Hue(c.Y), alpha));
            }
        }
    }

    private static readonly Letter[] GameLetters =
    [
        new(0, new(18,0), new(84,0), new(92,22), new(36,22), new(27,31), new(27,68),
            new(35,76), new(66,76), new(66,60), new(47,60), new(47,41), new(92,41),
            new(92,98), new(16,98), new(0,79), new(0,20)),
        new(100, new(0,98), new(17,43), new(32,0), new(69,0), new(84,43), new(103,98),
            new(73,98), new(68,81), new(34,81), new(28,98)),
        new(211, new(0,98), new(0,43), new(0,0), new(32,0), new(53,49), new(76,0),
            new(107,0), new(107,43), new(107,98), new(80,98), new(80,49), new(61,89),
            new(44,89), new(26,49), new(26,98)),
        new(331, new(0,98), new(0,42), new(0,0), new(82,0), new(82,22), new(28,22),
            new(28,38), new(74,38), new(74,58), new(28,58), new(28,76), new(83,76), new(83,98)),
        new(427, new(0,0), new(32,0), new(30,42), new(26,67), new(6,67), new(2,42)),
        new(427, new(4,78), new(27,78), new(27,98), new(4,98))
    ];

    private void Game(float age)
    {
        float slam = Out(Ramp(age, 0.107f));
        float recoil = Mathf.Sin(Ramp(age - 0.104f, 0.125f) * Mathf.Pi);
        float fade = 1f - Ramp(age - (Length - Title - 0.15f), 0.15f);
        float u = Mathf.Min(_size.X * 0.54f / 459f, _h * 0.215f / 98f);
        float scale = (1.62f - 0.62f * slam + 0.056f * recoil) * (0.86f + 0.14f * fade);
        Vector2 centre = _size * 0.5f;
        float pulse = Ramp(age - 0.085f, 0.30f);
        if (pulse > 0 && pulse < 1)
        {
            for (int i = 0; i < 28; i++)
            {
                Vector2 d = Vector2.FromAngle(Mathf.Tau * i / 28f);
                Vector2 p = centre + d * new Vector2(2.1f, 1) * _h * (0.11f + Out(pulse) * 0.19f);
                Vector2 w = d.Orthogonal() * _h * 0.013f * (1f - pulse);
                _fx.Triangle(p - w, p + w, p + d * _h * (0.05f + 0.12f * Seed(i)) * (1 - pulse), Sun);
            }
        }
        Vector2 x = Vector2.Right * (u * scale);
        Vector2 y = new Vector2(-0.072f, 1f - 0.12f * recoil) * (u * scale);
        _fx.Place(new Transform2D(x, y, centre - x * 229.5f - y * 51f));
        float alpha = fade * Ramp(age, 0.045f);
        for (int layer = 0; layer < 3; layer++)
            foreach (Letter letter in GameLetters) letter.Paint(_fx, layer, alpha);
        _fx.Triangle(new(140,60), new(151,23), new(162,60), new Color(0.065f, 0.18f, 0.14f, alpha));
        _fx.Unplace();
        if (age > 0.13f && age < 0.56f)
        {
            float q = Ramp(age - 0.13f, 0.43f);
            Star(centre + x * 196f - y * 44f, _h * 0.057f * Mathf.Sin(q * Mathf.Pi), q, Hot);
        }
    }
}
