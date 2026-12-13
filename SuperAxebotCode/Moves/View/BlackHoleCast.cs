using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

// Only the card's entrance. Restoring an active form skips this entire sequence.
public sealed partial class BlackHoleLook
{
    private const float Tear = 0.32f;
    private const float CastEnd = 2.62f;
    private bool _casting;
    private readonly int _nearElbow, _farElbow;
    private Transform2D _castFrame;

    // Sink into one long brace. The shoulders give way first, then the hips.
    // Keep both foot IK targets untouched throughout the cast.
    private static readonly MoveCurve Pitch = new(
        new Key(0f, 0f), new Key(0.21f, 14f, Ease.Out), new Key(0.27f, 14f),
        new Key(Tear + 0.06f, -7f, Ease.Out), new Key(0.56f, -5f),
        new Key(0.81f, 4f, Ease.In), new Key(HeadGone, 14f),
        new Key(ArmGone, 19f), new Key(Swallowed, 25f), new Key(RiseTime - 0.02f, 26f),
        new Key(RiseTime + 0.11f, -5f, Ease.Out), new Key(1.88f, -3f),
        new Key(2.41f, 0f));
    private static readonly MoveCurve Weight = new(
        new Key(0f, 0f), new Key(0.29f, -124f, Ease.Out), new Key(0.76f, -148f),
        new Key(HeadGone, -177f), new Key(Swallowed, -230f), new Key(RiseTime, -233f),
        new Key(1.68f, -93f, Ease.Out), new Key(2.47f, 0f, Ease.Out));
    private static readonly MoveCurve Struggle = new(
        new Key(0f, 0f), new Key(0.18f, 28f, Ease.Out), new Key(0.27f, 26f),
        new Key(0.39f, -27f, Ease.Out), new Key(0.64f, -22f),
        new Key(0.85f, 13f, Ease.In), new Key(HeadGone, 24f));

    private void Resist(float a, float pull)
    {
        float tremor = Mathf.Sin(a * 79f) * pull;
        float brace = MoveKit.Window(a, 0.18f, 1.86f, 0.25f, 0.44f);
        _puppet.Set(_body, BonePuppet.Channel.Rotation, Pitch.At(a) + 0.95f * tremor);
        _puppet.Set(_cog, BonePuppet.Channel.X, 105f * brace + 8f * tremor);
        _puppet.Set(_cog, BonePuppet.Channel.Y, Weight.At(a));

        // Hold against the pull until each socket lets go independently.
        _puppet.Add(_head, BonePuppet.Channel.Rotation, (Struggle.At(a) + 3f * tremor) * (1f - _headIn));
        float clamp = MoveKit.Window(a, 0f, 0.41f, 0.17f, 0.13f);
        float strain = MoveKit.Window(a, 0.255f, Swallowed, 0.17f, 0.12f);
        float near = 1f - _armIn[0], far = 1f - _armIn[1];
        _puppet.Add(_armBones[0], BonePuppet.Channel.Rotation,
            near * (-6f * clamp + 71f * strain + 2.5f * tremor));
        _puppet.Set(_nearElbow, BonePuppet.Channel.Rotation, near * (-12f * clamp + 18f * strain));
        _puppet.Add(_armBones[1], BonePuppet.Channel.Rotation,
            far * (8f * clamp - 49f * strain - 3f * tremor));
        _puppet.Set(_farElbow, BonePuppet.Channel.Rotation, far * (-13f * clamp + 26f * strain));
    }

    private void EndCast()
    {
        if (!_casting) return;
        _casting = false;
        _epicentre = null;
        _rupture.Visible = false;
        _castGlitch.Visible = false;
        _puppet.Set(_nearElbow, BonePuppet.Channel.Rotation, 0f);
        _puppet.Set(_farElbow, BonePuppet.Channel.Rotation, 0f);
    }

    private static readonly Color Plum = new("301939");
    private static readonly Color Violet = new("553363");
    private static readonly Color Mauve = new("885987");
    private static readonly Color Cinder = new("6e2b20");
    private static readonly Color Rust = new("a94722");
    private static readonly Color Copper = new("d17239");

    private static Color CastTone(int tone) => tone switch
    {
        0 => Cinder, 1 => Rust, 2 => Copper, 3 => Mauve,
        4 => Plum, 5 => Violet, 7 => Void, _ => DustDeep
    };

    private void CastSky()
    {
        float a = _age;
        float life = MoveKit.Window(a, 0.16f, CastEnd, 0.51f, 0.64f);
        if (life <= 0f) return;

        // Keep the sky in the canvas frame captured before the first recoil.
        // Only the foreground debris and the furnace move with the rig.
        Transform2D now = _sprite.GetGlobalTransformWithCanvas();
        if (Mathf.IsZeroApprox(now.Determinant())) return;
        _to.Place(now.AffineInverse() * _castFrame);
        Vector2 centre = new(0f, -1580f);
        _to.Circle(centre, 1620f, new Color(Void, life * 0.96f));
        _to.Halo(centre, 1620f, 4450f, new Color(Void, life * 0.96f), new Color(DustDeep, 0f));
        for (int i = 0; i < 102; i++)
        {
            Vector2 at = centre + Vector2.FromAngle(i * 2.4f) * (680f + 2920f * Hash(i, 4));
            float p = Hash(i, 15);
            float size = 9f + 30f * p * p;
            Color tint = i % 5 == 0 ? Rust : i % 3 == 0 ? Violet : Mauve;
            Color star = new(tint, life * (0.66f + 0.28f * Mathf.Sin(5f * a + i)));
            Chip(_to, at, Vector2.Up * size, Vector2.Right * (size * 0.42f), star);
            if (p > 0.84f)
                Chip(_to, at, Vector2.Right * size, Vector2.Up * (size * 0.23f), star);
        }

        float b = a - RiseTime;
        if (b >= 0f && b < 0.88f)
        {
            Vector2 origin = new(0f, -2070f);
            for (int side = -1; side <= 1; side += 2)
            {
                Jet(origin, Vector2.FromAngle(-0.91f + 0.49f * b) * side, b, 1f, side);
                Jet(origin, Vector2.FromAngle(0.22f + 0.65f * b) * side, b - 0.065f, 0.68f, -side);
            }
        }
        _to.Unplace();
    }

    // Each strip carries direction in red and strength in alpha. Scale the
    // displacement with the rig so close-ups and combat get the same tear.
    private const string CastGlitchShader = """
        shader_type canvas_item;
        render_mode unshaded;
        uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_nearest;
        varying float shift;

        void vertex() {
            float unit = length((CANVAS_MATRIX * MODEL_MATRIX * vec4(1.0, 0.0, 0.0, 0.0)).xy);
            shift = (COLOR.r * 2.0 - 1.0) * COLOR.a * 218.0 * unit;
        }
        void fragment() {
            vec2 dx = vec2(shift * SCREEN_PIXEL_SIZE.x, 0.0);
            vec3 src = texture(screen, SCREEN_UV + dx).rgb;
            vec3 echo = texture(screen, SCREEN_UV - dx * 0.42).rgb;
            vec3 fringe = shift > 0.0 ? vec3(0.82, 0.28, 0.11) : vec3(0.55, 0.25, 0.8);
            COLOR = vec4(src * vec3(0.86, 0.67, 0.84) + fringe * (echo * 0.46 + 0.075), COLOR.a);
        }
        """;
    private readonly Node2D _castGlitch = new() { Visible = false };
    private readonly ShapeBatch _slices = new();
    private float _fault;

    private static float Fault(float a) =>
        0.74f * MoveKit.Window(a, Tear - 0.04f, Tear + 0.11f, 0.03f, 0.075f)
        + 0.86f * MoveKit.Window(a, HeadGone - 0.11f, HeadGone + 0.045f, 0.04f, 0.05f)
        + 0.75f * MoveKit.Window(a, ArmGone - 0.04f, Swallowed, 0.04f, 0.055f)
        + MoveKit.Window(a, RiseTime - 0.06f, RiseTime + 0.12f, 0.045f, 0.08f)
        + 0.55f * MoveKit.Window(a, ArmsTime - 0.04f, ArmsTime + 0.075f, 0.04f, 0.06f);

    private void DrawGlitch()
    {
        _slices.Clear();
        int tick = Mathf.FloorToInt(_age * 24f);
        for (int i = 0; i < 12; i++)
        {
            float p = Hash(i, tick);
            Vector2 start = new(-1640f + 1390f * p, -2880f + 181f * i + 72f * Hash(i, tick + 3));
            Vector2 width = new(750f + 1710f * Hash(i, tick + 6), 0f);
            Vector2 height = new(0f, 16f + 81f * p * p);
            _slices.Quad(start, start + width, start + width + height, start + height,
                new Color(i % 2, 0f, 0f, _fault * (0.54f + 0.46f * Hash(i, tick + 1))));
        }
        _slices.Flush(_castGlitch);
    }

    private void Jet(Vector2 centre, Vector2 axis, float age, float scale, int side)
    {
        if (age <= 0f || age >= 0.81f) return;
        float spread = MoveCurve.Shape(age / 0.29f, Ease.Out);
        float peel = MoveCurve.Shape((age - 0.15f) / 0.66f, Ease.InOut);
        Vector2 normal = axis.Orthogonal();
        for (int i = 0; i < 9; i++)
        {
            float seed = Hash(i + side * 31, 14);
            float length = (3100f + seed * 1830f) * spread * scale;
            float bend = (i % 2 == 0 ? 1 : -1) * (310f + seed * 590f) * scale;
            Color colour = i switch { 0 => DustDeep, 1 => Plum, 2 => Violet, 3 => Cinder,
                4 => Rust, 5 => DustDeep, 6 => Mauve, 7 => Copper, _ => Plum };
            float breadth = (i < 3 ? 640f - i * 95f : 180f - i * 17f) * scale * (1f - peel);
            Vector2 last = default, inside = default;
            for (int j = 0; j <= 22; j++)
            {
                float u = j / 22f;
                float v = Mathf.Lerp(peel, 1f, u);
                float curve = Mathf.Sin(v * 5.7f - age * 7f + seed * 1.7f) * bend * v;
                curve += (Hash(j, i + 1) - 0.5f) * (i < 4 ? 200f : 72f) * scale * Mathf.Sin(u * Mathf.Pi);
                Vector2 p = centre + axis * (length * v) + normal * (curve + (seed - 0.5f) * v * 880f);
                Vector2 w = normal * (breadth * Mathf.Sin(Mathf.Pi * u) * (1.25f - 0.87f * u));
                if (j > 0) _to.Quad(last, p + w, p - w, inside, colour);
                last = p + w;
                inside = p - w;
            }
        }
        // The edges break into the same angular flecks as the hands.
        for (int i = 0; i < 42; i++)
        {
            float p = Hash(i, 25 * side);
            float u = Mathf.Lerp(peel, 1f, p);
            float d = (i % 2 == 0 ? 1f : -1f) * (0.5f + Hash(i, 7));
            float r = (110f + 710f * u) * d;
            float weight = (1f - peel) * scale * Mathf.Sin(Mathf.Pi * p);
            Vector2 at = centre + (axis * (4200f * u) + normal * r) * (scale * spread);
            Vector2 way = axis.Rotated(d * 0.38f + 0.29f * Mathf.Sin(i + age * 11f));
            if (i % 7 == 0) Chip(_to, at, way * (94f * weight), way.Orthogonal() * (48f * weight), Copper);
            else Chip(_to, at, way * ((110f + 295f * p) * weight), way.Orthogonal() * (59f * weight),
                i % 3 == 0 ? Rust : i % 3 == 1 ? Violet : Mauve);
        }
    }

    // The shock is sized in viewport heights, independent of either fighter's scale.
    // Sample the battlefield after both creatures, before the interface.
    private const string RuptureShader = """
        shader_type canvas_item;
        render_mode unshaded;
        uniform sampler2D field : hint_screen_texture, repeat_disable, filter_linear;
        uniform vec2 origin;
        uniform float age;
        uniform float motion;

        void fragment() {
            vec2 aspect = vec2(SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x, 1.0);
            vec2 p = (SCREEN_UV - origin) * aspect;
            vec2 q = (SCREEN_UV - 0.5) * aspect;
            float reach = length(max(origin, 1.0 - origin) * aspect);
            float t = max(age, 0.0);
            float pull = smoothstep(-0.075, -0.008, age) * (1.0 - smoothstep(-0.008, 0.018, age));
            float kick = smoothstep(-0.008, 0.018, age) * (1.0 - smoothstep(0.035, 0.24, t));
            float tail = 1.0 - smoothstep(0.16, 0.39, t);
            float travel = clamp(t / 0.34, 0.0, 1.0);
            float radius = 0.055 + reach * 1.21 * travel * (1.56 - 0.56 * travel);
            float dist = length(p);
            vec2 dir = p / max(dist, 0.0001);
            float a = atan(dir.y, dir.x + 0.00001);
            float twist = sin(7.0 * a - 3.0 * t) + 0.6 * sin(13.0 * a + 4.0 * t);
            float ripple = sin(31.0 * a) * sin(17.0 * a + 2.0);
            float gap = radius * (1.0 + 0.018 * twist + 0.007 * ripple) - dist;
            float width = 0.052 + 0.064 * radius;
            float u = gap / width;
            float on = smoothstep(-0.002, 0.012, age) * tail;
            float crest = (1.0 - smoothstep(0.0, 1.0, abs(u))) * on;
            float wake = (1.0 - smoothstep(0.0, 1.4, abs(u - 1.6))) * on;

            // The field tightens, falls away, then kicks back with a short roll.
            float slam = kick * cos(t * 81.0 - 1.08);
            float roll = slam * 0.048;
            vec2 turn = vec2(-q.y, q.x) * roll;
            vec2 jolt = vec2(sin(113.0 * t) * 0.016 * kick, 0.055 * slam);
            vec2 flow = (0.092 * crest - 0.046 * wake) * dir;
            vec2 zoom = q * (0.15 * kick + 0.036 * pull);
            vec2 shift = (turn + jolt - zoom - flow + dir * pull * 0.046) * motion;
            vec2 uv = SCREEN_UV + shift / aspect;
            // Fold overscan back at the edge instead of smearing a border pixel.
            uv = 1.0 - abs(1.0 - abs(uv));
            vec2 split = dir * (0.014 * crest + 0.006 * kick + 0.004 * wake) * motion / aspect;
            vec3 scene = texture(field, uv).rgb;
            scene.r = texture(field, uv + split).r;
            scene.b = texture(field, uv - split).b;

            // Broken copper edge, dark trough and long violet splinters in its wake.
            float edge = (1.0 - smoothstep(0.04, 0.14, abs(u))) * on;
            float breaks = smoothstep(-0.58, 0.52, twist + ripple);
            float streak = smoothstep(0.56, 0.98, sin(119.0 * a + twist) * sin(53.0 * a));
            float lines = streak * smoothstep(0.0, 0.45, u) * (1.0 - smoothstep(0.45, 4.2, u)) * on;
            scene *= 1.0 - 0.56 * pull - 0.32 * kick - 0.34 * wake;
            scene = mix(scene, vec3(0.105, 0.049, 0.16), crest * 0.62);
            scene += vec3(0.25, 0.107, 0.32) * (lines + 0.54 * wake * breaks);
            scene += mix(vec3(0.27, 0.14, 0.36), vec3(0.72, 0.286, 0.12), breaks) * edge * (0.32 + 0.68 * breaks);
            COLOR = vec4(scene, 1.0);
        }
        """;

    private readonly Node2D _rupture = new() { Visible = false, ZAsRelative = false, ZIndex = 128 };
    private readonly ColorRect _field = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly ShaderMaterial _warp = new() { Shader = new Shader { Code = RuptureShader } };
    private Vector2? _epicentre;
    public float ShockMotion { get; set; } = 1f;

    private void AttachRupture()
    {
        _rupture.AddChild(new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport });
        _field.Material = _warp;
        _rupture.AddChild(_field);
        _sprite.AddChild(_rupture);
    }

    private void UpdateRupture(float age)
    {
        _rupture.Visible = _casting && age >= -0.075f && age < 0.39f;
        if (!_rupture.Visible) return;
        Transform2D frame = _sprite.GetGlobalTransformWithCanvas();
        Vector2 size = _sprite.GetViewportRect().Size;
        if (Mathf.IsZeroApprox(frame.Determinant()) || size.X <= 0f || size.Y <= 0f)
        {
            _rupture.Visible = false;
            return;
        }

        // Leave room around the viewport for the game's own camera punch.
        _rupture.Transform = frame.AffineInverse();
        _field.Position = -size * 0.25f;
        _field.Size = size * 1.5f;
        Vector2 centre = frame * _mouth;
        if (age >= 0f) _epicentre ??= centre / size;
        _warp.SetShaderParameter("origin", _epicentre ?? centre / size);
        _warp.SetShaderParameter("age", age);
        _warp.SetShaderParameter("motion", ShockMotion);
    }

    private void OpeningShock(float age)
    {
        if (age < 0f || age >= 0.27f || _epicentre is not { } centre) return;
        Transform2D frame = _sprite.GetGlobalTransformWithCanvas();
        if (Mathf.IsZeroApprox(frame.Determinant())) return;
        Vector2 origin = frame.AffineInverse() * (centre * _sprite.GetViewportRect().Size);
        float spread = MoveCurve.Shape(age / 0.27f, Ease.Out);
        float fade = 1f - MoveCurve.Shape(age / 0.27f, Ease.InOut);
        // The spikes outrun the lip for a few frames and break off into flecks.
        for (int i = 0; i < 28; i++)
        {
            float seed = Hash(i, 21);
            Vector2 ray = Vector2.FromAngle(i * 2.4f + Hash(i, 9) * 0.14f);
            ray.Y *= 0.82f;
            float distance = 340f + (1900f + 3400f * seed) * spread;
            float length = Mathf.Min(distance - 255f, (480f + 1750f * seed) * fade * fade);
            float width = (29f + 72f * Hash(i, 17)) * fade;
            Vector2 tip = origin + ray * distance;
            Vector2 flank = ray.Orthogonal() * width;
            Vector2 mid = tip - ray * (length * 0.61f);
            Color tint = i % 3 == 0 ? Copper : i % 3 == 1 ? Violet : Rust;
            _to.Quad(tip, mid + flank, tip - ray * length, mid - flank * 0.45f, new Color(tint, fade));
        }
    }

    private void CastFront()
    {
        float a = _age;
        OpeningShock(a - Tear);
        // Thread-like strands tether the mouth to the sockets about to give way.
        if (a < Swallowed)
        {
            Tether(_puppet.Where(_head), _headIn, a - 0.38f, 1f);
            for (int i = 0; i < 2; i++)
                Tether(_puppet.Where(_armBones[i]), _armIn[i], a - 0.68f - ArmGap * i, i == 0 ? 1f : -1f);
        }
        float b = a - RiseTime;
        float spark = MoveKit.Window(b, -0.135f, 0.19f, 0.135f, 0.19f);
        if (spark > 0f)
        {
            Vector2 at = _mouth.Lerp(_hole, MoveCurve.Shape(b / 0.145f, Ease.Out));
            _to.Halo(at, 0f, 1330f * spark, new Color(Plum, spark), new Color(Void, 0f));
            Diamond(at, new Vector2(2550f, -315f) * spark, Vector2.Down * (68f * spark), Rust);
            Diamond(at, new Vector2(162f, -1470f) * spark, Vector2.Right * (49f * spark), Mauve);
        }
        if (b < 0f || b > 0.48f) return;
        float radius = 160f + 3450f * MoveCurve.Shape(b / 0.48f, Ease.Out);
        float width = 178f * (1f - b / 0.48f);
        _to.Place(new Transform2D(-0.15f, new Vector2(1f, 0.31f + 0.22f * b), 0f, _hole));
        for (int i = 0; i < 5; i++)
        {
            float angle = i * Mathf.Tau / 5f + b * 2f;
            Vector2 last = default, inner = default;
            for (int j = 0; j <= 15; j++)
            {
                float u = j / 15f;
                Vector2 dir = Vector2.FromAngle(angle + u * 1.19f);
                Vector2 p = dir * radius;
                Vector2 q = p - dir * (width * Mathf.Sin(u * Mathf.Pi));
                if (j > 0) _to.Quad(last, p, q, inner, i % 2 == 0 ? Rust : Violet);
                last = p;
                inner = q;
            }
        }
        _to.Unplace();
    }

    private void Tether(Vector2 socket, float gone, float time, float side)
    {
        if (time <= 0f || gone >= 1f) return;
        float strength = Mathf.Min(1f, time / 0.19f) * (1f - gone);
        Vector2 end = socket.Lerp(_mouth, gone);
        Vector2 middle = (_mouth + end) * 0.5f + (end - _mouth).Orthogonal() * (0.36f * side);
        Vector2 last = _mouth, inner = _mouth;
        for (int j = 1; j <= 12; j++)
        {
            float u = j / 12f;
            Vector2 at = _mouth.Lerp(middle, u).Lerp(middle.Lerp(end, u), u);
            Vector2 edge = at + (at - last).Normalized().Orthogonal() * (46f * strength * Mathf.Sin(u * Mathf.Pi));
            _to.Quad(last, at, edge, inner, new Color(Mauve, 0.83f * strength));
            last = at;
            inner = edge;
        }
    }
}
