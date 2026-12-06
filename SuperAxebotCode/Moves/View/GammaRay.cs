using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 감마선 대분화 (Gamma-Ray Eruption), the black hole form's 대분화 (asked for 2026-12-06: "it puts its hands
/// over the hatch and gathers a tremendous black cosmic energy between them, then lets it go and fires a
/// laser. With smoke as if everything round it were being pushed away, the universe showing just as it is
/// inside the black laser, it pours out with tremendous impact and speed, and at the end it bursts and is
/// gone"). What is drawn of it: the ball between the hands, the beam, the smoke and the pieces it bursts
/// into, all on the fight's effect layer, in screen coordinates. The hands themselves are the form's
/// (<see cref="BlackHoleLook"/>), which reads <see cref="Cup"/>, <see cref="Gap"/>, <see cref="Back"/>,
/// <see cref="Curl"/> and <see cref="Shake"/> from here.
/// <para>The ball and the beam are black with space inside: a shader paints stars and a little nebula by
/// where on the screen each pixel is, not by where on the beam, so the beam is a window on a sky that stands
/// still behind it.</para>
/// </summary>
public sealed class GammaRay
{
    /// <summary>Seconds in at which the beam goes.</summary>
    public const float FireTime = 0.85f;

    /// <summary>Seconds in at which it has reached the enemies: the card's damage belongs here.</summary>
    public const float HitTime = 0.91f;

    /// <summary>Where a firing straight after another starts: the ball is half gathered already.</summary>
    public const float AgainFrom = 0.55f;

    /// <summary>The ball's middle, this far before the middle of the hatch (the sprite's units).</summary>
    public const float Ahead = 800f;

    /// <summary>The wrists are held this far behind the ball's middle.</summary>
    public const float WristBehind = 560f;

    private const float BeamFor = 0.9f; // seconds one firing's beam lasts
    private const float After = 0.85f; // ...and what is left after it has burst: pieces, smoke
    private const float Orb = 420f; // the ball's radius (the sprite's units, as every size here)
    private const float Girth = 1500f; // the beam from edge to edge
    private const float Far = 2900f; // how long it is, in screen units
    private const float FlipFor = 0.07f;
    private const float Reach = 0.05f; // its front is across the screen in this long
    private const float Halt = 0.07f; // ...and there everything stops dead for this long: the blow landing
    private const float Stream = 9000f; // how fast what is inside the stream runs (units a second)
    private const float Surge = 15000f; // ...the waves on its edges
    private const float SwellSpeed = 52000f; // ...and the swell of a blow
    private const int Lumps = 26;
    private const int Pieces = 16;
    private const int Chips = 16; // small pieces among the great ones

    private const string CosmosShader = """
        shader_type canvas_item;
        uniform vec2 origin = vec2(0.0); // the ball's middle, in the item's own space
        uniform vec2 way = vec2(1.0, 0.0); // the way the stream runs
        uniform float unit = 1.0; // pixels to one of the sprite's units; every length below is in those units
        uniform float girth = 750.0; // half the stream's width
        uniform float orb = 420.0; // the ball's radius
        uniform float flow = 0.0; // how far the stream has run
        uniform float drift = 0.0; // seconds
        uniform float power = 0.0; // 0 the ball being gathered, 1 the stream
        uniform float tube = 0.0; // 1 while it is a round stream, 0 for its pieces
        uniform vec4 pulses = vec4(-99999.0); // how far down it each blow's swell has got
        varying vec2 spot;

        void vertex() {
            spot = VERTEX;
        }

        // For whole numbers only, and worked out in whole numbers: a corner shared by four squares must come
        // out the same from each of them, and the usual fract(sin(...)) does not (the squares showed).
        float hash(vec2 p) {
            ivec2 q = ivec2(floor(p + 0.5)) + 32768;
            uint n = uint(q.x) * 1597334677u ^ uint(q.y) * 3812015801u;
            n = (n ^ (n >> 15u)) * 2246822519u;
            n ^= n >> 13u;
            return float(n & 16777215u) / 16777215.0;
        }

        // Smooth noise from slopes at the corners, not heights: heights show the squares they are laid on.
        vec2 slope(vec2 i) {
            float turn = hash(i) * 6.2831853;
            return vec2(cos(turn), sin(turn));
        }

        float noise(vec2 p) {
            vec2 i = floor(p);
            vec2 f = fract(p);
            vec2 w = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
            float a = dot(slope(i), f);
            float b = dot(slope(i + vec2(1.0, 0.0)), f - vec2(1.0, 0.0));
            float c = dot(slope(i + vec2(0.0, 1.0)), f - vec2(0.0, 1.0));
            float d = dot(slope(i + vec2(1.0, 1.0)), f - vec2(1.0, 1.0));
            return 0.5 + 0.75 * mix(mix(a, b, w.x), mix(c, d, w.x), w.y);
        }

        float cloud(vec2 p) {
            float sum = 0.0;
            float part = 0.57;
            for (int i = 0; i < 3; i++) {
                sum += part * noise(p);
                // Each finer layer turned, so that no two lie on the same squares.
                p = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p + 17.1;
                part *= 0.5;
            }
            return sum;
        }

        // Stars drawn out along x, one to a square at most. With wrap, x comes round again after that many.
        float streaks(vec2 q, float few, float wrap) {
            vec2 id = floor(q);
            if (wrap > 0.0) {
                id.x = mod(id.x, wrap);
            }

            float pick = hash(id);
            if (pick < few) {
                return 0.0;
            }

            vec2 d = fract(q) - 0.5 - (vec2(hash(id + 3.0), hash(id + 8.0)) - 0.5) * vec2(0.3, 0.7);
            d.x /= 3.0;
            return smoothstep(mix(0.03, 0.1, hash(id + 1.0)), 0.0, length(d)) * (0.5 + 0.5 * pick);
        }

        void fragment() {
            vec2 d = (spot - origin) / unit;
            vec3 sky = vec3(0.012, 0.008, 0.035);
            if (power < 0.5) {
                // The ball: a whirlpool. Everything in it winds in toward the middle, faster the nearer.
                float out_ = length(d) / max(orb, 1.0);
                float turn = atan(d.y, d.x) + drift * 2.4 + 2.8 * (1.0 - clamp(out_, 0.0, 1.0));
                float depth = log(out_ + 0.06);
                vec2 q = vec2(turn / 6.2831853 * 10.0, depth * 2.2 + drift * 1.8);
                float arms = sin(turn * 2.0 + depth * 5.0 - drift * 3.0);
                sky += vec3(0.36, 0.12, 0.78) * smoothstep(0.15, 1.0, arms);
                sky += vec3(0.9, 0.3, 0.6) * smoothstep(0.75, 1.0, arms) * 0.6;
                sky += vec3(0.08, 0.28, 0.8) * smoothstep(0.3, 1.0, -arms) * 0.5 * out_;
                sky += vec3(1.0, 0.96, 0.9) * (streaks(q, 0.4, 10.0) + streaks(q * vec2(2.0, 1.7) + vec2(0.0, 5.0), 0.5, 20.0) * 0.7);
                sky *= smoothstep(0.06, 0.42, out_);
            } else {
                // The stream. Along it and across it; across is bent as on the side of something round, so
                // what runs down it crowds toward its edges, and all of it runs.
                float s = dot(d, way);
                float r = dot(d, vec2(-way.y, way.x));
                float wide = mix(orb, girth, smoothstep(0.0, 700.0, s)) * (1.0 + 0.000012 * max(s, 0.0));
                float x = r / max(wide, 1.0);
                float v = mix(x, asin(clamp(x, -1.0, 1.0)) / 1.5708, tube);
                // It is not still: it wavers as it runs.
                v += 0.1 * (noise(vec2((s - flow * 1.2) / 900.0, v * 1.5 + drift * 0.7)) - 0.5);
                float edge = smoothstep(0.64, 0.98, abs(x)) * (1.0 - smoothstep(1.2, 1.5, abs(x))) * tube;

                // Black first. Thin strands of light run in it, thicker where there is cloud and at the edge.
                float a = cloud(vec2((s - flow) / 1700.0, v * 2.4));
                float b = cloud(vec2((s - flow * 0.6) / 2500.0 + 7.0, v * 1.7 + 3.0));
                float mist = smoothstep(0.48, 0.78, b);
                float lines = pow(1.0 - abs(2.0 * a - 1.0), 14.0);
                float more = pow(1.0 - abs(2.0 * b - 1.0), 10.0);
                sky += vec3(0.15, 0.05, 0.36) * mist;
                sky += vec3(0.45, 0.2, 0.95) * lines * (0.22 + 0.5 * mist + edge);
                sky += vec3(0.1, 0.36, 0.9) * more * 0.4;
                sky += vec3(0.9, 0.36, 0.65) * lines * more;

                // Stars, near ones and far ones, all running down it: the near ones fastest and longest.
                sky += vec3(1.0, 0.96, 0.9) * streaks(vec2((s - flow * 1.5) / 2300.0, v * 3.0 + 7.0), 0.12, 0.0) * 1.5;
                sky += vec3(0.8, 0.88, 1.0) * streaks(vec2((s - flow * 0.75) / 1300.0, v * 5.2 + 3.0), 0.2, 0.0) * 1.2;
                sky += vec3(1.0, 0.8, 0.95) * streaks(vec2((s - flow * 0.3) / 800.0, v * 8.0 + 11.0), 0.3, 0.0) * 0.9;

                // Its edge burns, and each blow's swell goes down it as a band of light.
                sky += mix(vec3(0.24, 0.07, 0.7), vec3(0.62, 0.22, 0.6), edge) * edge * edge * (0.25 + 0.5 * a);
                vec4 gone = (vec4(s) - pulses) / 420.0;
                vec4 bands = exp(-gone * gone);
                sky += vec3(0.5, 0.34, 0.85) * (bands.x + bands.y + bands.z + bands.w) * (0.1 + 0.6 * edge);
            }

            sky = min(sky, vec3(0.8, 0.62, 0.92));
            COLOR = vec4(sky * COLOR.rgb, COLOR.a);
        }
        """;

    private static readonly Color Void = new("07050c");
    private static readonly Color Dust = new("2a1a47");
    private static readonly Color DustLight = new("4a3180");
    private static readonly Color Ember = new("b8400f");
    private static readonly Color Fire = new("f07a1c");
    private static readonly Color Flame = new("ffb030");
    private static readonly Color Glare = new("ffe27a");
    private static readonly Color Thread = new("f6f0ff");
    private static readonly Color ThreadBlue = new("8fa8ff");
    private static readonly Color ThreadPink = new("ff8fdc");
    private static readonly Color Wind = new("cfc8e0"); // the air it pushes away
    private static readonly Color SmokeDark = new("2b2836");
    private static readonly Color Smoke = new("4d4a5c");
    private static readonly Color SmokeLight = new("726f86");
    private static readonly StringName Drift = "drift";
    private static readonly StringName Origin = "origin";
    private static readonly StringName Way = "way";
    private static readonly StringName Unit = "unit";
    private static readonly StringName GirthOf = "girth";
    private static readonly StringName OrbOf = "orb";
    private static readonly StringName FlowOf = "flow";
    private static readonly StringName Power = "power";
    private static readonly StringName Tube = "tube";
    private static readonly StringName Pulses = "pulses";
    private static readonly StringName Split = "split";

    private sealed class Held
    {
        public required Node2D Node;
        public Vector2 Home;
        public float Phase;
    }

    private readonly Node2D _sprite;
    private readonly Node2D _on = new() { Visible = false };
    private readonly Node2D _smokeOn = new(); // under everything: smoke, what falls in, the far side of rings
    private readonly BackBufferCopy _flipCopy = new() { CopyMode = BackBufferCopy.CopyModeEnum.Viewport, Visible = false };
    private readonly Node2D _flipOn = new() { Visible = false };
    private readonly Node2D _rimOn = new(); // the burning edge of the ball, the beam and its pieces
    private readonly Node2D _cosmosOn = new(); // ...and the space inside them
    private readonly Node2D _overOn = new(); // lines over the beam, the near side of rings
    private readonly BackBufferCopy _splitCopy = new() { CopyMode = BackBufferCopy.CopyModeEnum.Viewport, Visible = false };
    private readonly Node2D _splitOn = new() { Visible = false };
    private readonly ShaderMaterial _cosmos = new() { Shader = new Shader { Code = CosmosShader } };
    private readonly ShaderMaterial _splitPaint = new() { Shader = new Shader { Code = BlackHoleLook.SplitShader } };
    private readonly ShapeBatch _smoke = new();
    private readonly ShapeBatch _flip = new();
    private readonly ShapeBatch _rim = new();
    private readonly ShapeBatch _space = new();
    private readonly ShapeBatch _over = new();
    private readonly ShapeBatch _splitShapes = new();
    private readonly List<Held> _held = [];
    private readonly List<float> _pulses = [];
    private readonly List<Vector2> _targets = [];
    private readonly Vector2[] _gon = new Vector2[14];
    private readonly Vector2[] _shard = new Vector2[5];
    private readonly float[] _along = new float[128];
    private readonly float[] _half = new float[128];
    private readonly float[] _tooth = new float[128];
    private readonly float[] _under = new float[128];

    private float _time = -1f;
    private float _last;
    private float _cutAt;
    private float _lastFire; // when the beam last went, for what each firing throws off
    private float _sky;
    private float _flow; // how far what is inside the stream has run (units)
    private float _halt; // seconds left of standing dead still
    private float _flash = 9f; // real seconds since the beam last went, the halt counted
    private float _wide = Girth * 0.5f; // half the stream's width just now (units), for what is painted inside it
    private Vector2 _at; // the middle of the ball, on the screen
    private Vector2 _way = Vector2.Right; // the way the beam goes
    private Vector2 _aim; // where the enemies are, on average
    private bool _aimed;
    private float _unit = 1f;
    private float _floor;
    private float _foot; // where the Axebot stands, across the screen
    private float _side = 1f; // which way "forward" is along the sprite's own x

    /// <summary>"gather", "fire" (each firing), "burst", "end".</summary>
    public event Action<string>? Beat;

    public bool Playing => _time >= 0f;

    public float Clock => _time;

    /// <summary>True while the beam is out.</summary>
    public bool Firing => Playing && _time >= FireTime && _time < _cutAt;

    /// <summary>How far the form's hands are brought round the ball: 0 not at all, 1 all the way.</summary>
    public float Cup => Playing ? MoveKit.Window(_time, 0f, _cutAt + 0.5f, 0.22f, 0.4f) : 0f;

    /// <summary>How far above and below the ball's middle the wrists are held.</summary>
    public float Gap
    {
        get
        {
            float strain = Strain;
            float fired = Fired;
            float burst = Playing ? MoveKit.Window(_time, _cutAt, _cutAt + 0.3f, 0.03f, 0.27f) : 0f;
            return Mathf.Lerp(Mathf.Lerp(940f, 790f, strain), 1300f + 40f * Mathf.Sin(_time * 53f), fired) + 260f * burst;
        }
    }

    /// <summary>How far the hands are driven back from the ball by the beam.</summary>
    public float Back => 300f * Fired;

    /// <summary>Added to how far the fingers are folded: curled round the ball, flung wide by the beam.</summary>
    public float Curl => Playing ? 0.3f * MoveKit.Window(_time, 0f, FireTime, 0.3f, 0.02f) - 0.4f * Fired : 0f;

    /// <summary>Which way the beam goes along the sprite's own x: 1 or -1.</summary>
    public float Side => _side;

    /// <summary>Where the body is thrown to, in the sprite's own units: it shudders as the ball is gathered
    /// and is driven back, buzzing, by the beam.</summary>
    public Vector2 Shake
    {
        get
        {
            if (!Playing)
            {
                return Vector2.Zero;
            }

            float t = _time;
            float strain = Strain;
            float kick = Fired;
            // Each firing knocks it back hard and it does not get all the way forward again; each blow jolts it.
            float back = 250f + 260f * Mathf.Exp(-Mathf.Max(t - _lastFire, 0f) / 0.09f) + 110f * Throb(t);
            return new Vector2(Mathf.Sin(t * 97f) * 20f, Mathf.Sin(t * 83f + 1f) * 11f) * strain
                + new Vector2(Mathf.Sin(t * 139f) * 24f + Mathf.Sin(t * 61f) * 16f - _side * back, Mathf.Sin(t * 117f + 2f) * 17f) * kick;
        }
    }

    private float Strain => Playing ? MoveKit.Window(_time, 0.1f, FireTime, 0.6f, 0.03f) : 0f;

    private float Fired => Playing ? MoveKit.Window(_time, FireTime, _cutAt + 0.08f, 0.05f, 0.25f) : 0f;

    public GammaRay(Node2D sprite)
    {
        _sprite = sprite;
        _flipOn.Material = new ShaderMaterial { Shader = new Shader { Code = BlackHoleLook.FlipShader } };
        _cosmosOn.Material = _cosmos;
        _splitOn.Material = _splitPaint;
        foreach ((Node2D node, ShapeBatch shapes) in new[]
                 {
                     (_smokeOn, _smoke), (_flipOn, _flip), (_rimOn, _rim), (_cosmosOn, _space), (_overOn, _over), (_splitOn, _splitShapes)
                 })
        {
            node.Connect(CanvasItem.SignalName.Draw, Callable.From(() => shapes.Flush(node)));
        }

        _on.AddChild(_smokeOn);
        // The game's screens copy the screen for their own effects earlier in the frame; what reads the
        // screen here needs a copy of its own, made just before it.
        _on.AddChild(_flipCopy);
        _on.AddChild(_flipOn);
        _on.AddChild(_rimOn);
        _on.AddChild(_cosmosOn);
        _on.AddChild(_overOn);
        _on.AddChild(_splitCopy);
        _on.AddChild(_splitOn);
    }

    /// <summary>Gathers and fires at these places. While a beam is still out, another firing keeps it out
    /// longer in place of starting again, and this returns false: there is nothing to wait for.</summary>
    /// <param name="targets">Where the enemies are, on the screen. None fires it straight ahead.</param>
    /// <param name="victims">Their pictures, pushed and shaken by the beam and put back after.</param>
    /// <param name="layer">What to draw on; the sprite's own parent if none.</param>
    public bool Start(IReadOnlyList<Vector2> targets, IReadOnlyList<Node2D?>? victims = null, Node? layer = null)
    {
        if ((layer ?? _sprite.GetParent()) is not { } parent || !GodotObject.IsInstanceValid(_on))
        {
            return false;
        }

        bool firing = Firing;
        bool again = Playing && !firing;
        if (!firing)
        {
            Release();
        }

        if (_on.GetParent() != parent)
        {
            _on.GetParent()?.RemoveChild(_on);
            parent.AddChild(_on);
        }

        if (!Playing)
        {
            // Drawn in screen coordinates as they stand now; after that it rides whatever its layer does.
            parent.MoveChild(_on, -1);
            _on.GlobalTransform = Transform2D.Identity;
        }

        _on.Visible = true;
        _targets.Clear();
        _targets.AddRange(targets);
        _aimed = targets.Count > 0;
        if (_aimed)
        {
            _aim = targets.Aggregate(Vector2.Zero, (sum, target) => sum + target) / targets.Count;
        }

        for (int i = 0; i < (victims?.Count ?? 0); i++)
        {
            if (victims![i] is { } victim && GodotObject.IsInstanceValid(victim) && _held.All(held => held.Node != victim))
            {
                _held.Add(new Held { Node = victim, Home = victim.Position, Phase = _held.Count * 1.7f });
            }
        }

        if (firing)
        {
            // Another firing into a beam that is out: it swells again and stays.
            _cutAt = _time + BeamFor - 0.1f;
            Pulse(_time);
            _lastFire = _time;
            _flash = 0f;
            Beat?.Invoke("fire");
            return false;
        }

        _time = again ? AgainFrom : 0f;
        _last = _time - 0.001f;
        _cutAt = FireTime + BeamFor;
        _pulses.Clear();
        Pulse(FireTime);
        _lastFire = FireTime;
        Beat?.Invoke("gather");
        return true;
    }

    private void Pulse(float at)
    {
        _pulses.Add(at);
        _pulses.Add(at + 0.2f);
        _pulses.Add(at + 0.4f);
    }

    /// <summary>Cuts it short and puts the enemies back.</summary>
    public void Stop()
    {
        if (!Playing)
        {
            return;
        }

        _time = -1f;
        Release();
        if (!GodotObject.IsInstanceValid(_on))
        {
            return; // the layer it was drawn on went, and took it along
        }

        _on.Visible = false;
        _flipCopy.Visible = false;
        _flipOn.Visible = false;
        _splitCopy.Visible = false;
        _splitOn.Visible = false;
    }

    private void Release()
    {
        foreach (Held held in _held)
        {
            if (GodotObject.IsInstanceValid(held.Node))
            {
                held.Node.Position = held.Home;
            }
        }

        _held.Clear();
    }

    public void Pose(float delta)
    {
        if (!Playing)
        {
            return;
        }

        if (!GodotObject.IsInstanceValid(_on))
        {
            Stop();
            return;
        }

        _flash += delta;
        if (_halt > 0f)
        {
            // The blow landing: nothing moves. (What is inside the stream still runs, slowly.)
            _halt -= delta;
            _flow += delta * Stream * 0.15f;
            return;
        }

        _last = _time;
        _time += delta;
        _sky += delta;
        _flow += delta * Stream * (_time < FireTime ? 0f : _time < _cutAt ? 1f : Mathf.Max(0.07f, Mathf.Exp(-(_time - _cutAt) / 0.18f)));
        if (_last < FireTime + Reach && _time >= FireTime + Reach)
        {
            _halt = Halt;
        }

        if (_time >= _cutAt + After)
        {
            Beat?.Invoke("end");
            Stop();
            return;
        }

        if (_last < FireTime && _time >= FireTime)
        {
            _flash = 0f;
            Beat?.Invoke("fire");
        }

        if (_last < _cutAt && _time >= _cutAt)
        {
            Beat?.Invoke("burst");
        }

        // The enemies: driven back along the beam and shaken by it; back where they stood once it has burst.
        float t = _time;
        float push = MoveCurve.Shape((t - FireTime - 0.02f) / 0.06f, Ease.Out) * (1f - MoveCurve.Shape((t - _cutAt) / 0.22f, Ease.Out));
        foreach (Held held in _held)
        {
            if (!GodotObject.IsInstanceValid(held.Node))
            {
                continue;
            }

            // Each blow's swell knocks them further as it reaches them; they are worked back between blows.
            float knock = 0f;
            float along = Mathf.Max((held.Node.GlobalPosition - _at).Dot(_way), 0f) / Mathf.Max(_unit, 0.0001f);
            foreach (float pulse in _pulses)
            {
                float since = t - pulse - along / SwellSpeed;
                if (since is >= 0f and < 0.5f)
                {
                    knock += Mathf.Exp(-since / 0.09f);
                }
            }

            Vector2 shiver = new Vector2(Mathf.Sin(t * 91f + held.Phase), Mathf.Sin(t * 77f + held.Phase * 2f)) * 30f * _unit * push;
            held.Node.Position = held.Home + _way * (230f + 300f * Mathf.Min(knock, 1.5f)) * _unit * push + shiver;
        }
    }

    /// <summary>How hard the beam is swelling just now: each firing strikes three times.</summary>
    private float Throb(float t)
    {
        float sum = 0f;
        foreach (float pulse in _pulses)
        {
            if (t >= pulse && t < pulse + 0.5f)
            {
                sum += Mathf.Exp(-(t - pulse) / 0.07f);
            }
        }

        return Mathf.Min(sum, 1.4f);
    }

    /// <summary>Works out this frame's picture. Called once a frame, when the skeleton's places are known.</summary>
    /// <param name="mouth">The middle of the hatch, in the sprite's own space.</param>
    public void Draw(Vector2 mouth)
    {
        if (!Playing)
        {
            return;
        }

        Transform2D place = _sprite.GetGlobalTransform();
        _unit = place.Y.Length();
        _floor = place.Origin.Y;
        _foot = place.Origin.X;
        float u = _unit;
        Vector2 hatch = place * mouth;
        // Toward the enemies; with none, the way the Axebot faces (its picture faces left, and is turned).
        float toward = _aimed ? Mathf.Sign(_aim.X - place.Origin.X) : -Mathf.Sign(place.X.X);
        toward = toward == 0f ? 1f : toward;
        _side = Mathf.Sign(place.X.X) * toward >= 0f ? 1f : -1f;
        _at = hatch + new Vector2(toward * Ahead * u, 0f);
        float tilt = _aimed ? Mathf.Clamp((_aim.Y - _at.Y) / Mathf.Max(Mathf.Abs(_aim.X - _at.X), 1f), -0.14f, 0.14f) : 0f;
        _way = new Vector2(toward, tilt).Normalized();

        float t = _time;
        Vector2 at = _at;
        Vector2 way = _way;
        Vector2 across = way.Orthogonal();
        float strain = Strain;
        float throb = Throb(t);
        bool beam = t >= FireTime && t < _cutAt;
        float since = t - FireTime;
        float broke = t - _cutAt;

        // ---- the ball
        float orb;
        if (t < FireTime)
        {
            orb = Orb * (0.08f + 0.92f * MoveCurve.Shape((t - 0.14f) / 0.62f, Ease.Out)) * (1f + 0.06f * strain * Mathf.Sin(t * 47f));
        }
        else if (beam)
        {
            orb = Orb * (1.05f + 0.16f * throb);
        }
        else
        {
            orb = Orb * (1f - MoveCurve.Shape(broke / 0.12f, Ease.Out));
        }

        orb *= u;

        // While it fires everything else is dimmed, hardest as it goes: the stream's lit edge stands out.
        float dim = t >= FireTime ? (0.26f + 0.3f * Mathf.Exp(-(t - _lastFire) / 0.2f)) * (1f - MoveCurve.Shape(broke / 0.3f, Ease.Out)) : 0f;
        if (dim > 0.01f)
        {
            _smoke.Quad(at + new Vector2(-9000f, -9000f), at + new Vector2(9000f, -9000f), at + new Vector2(9000f, 9000f), at + new Vector2(-9000f, 9000f),
                new Color(Void, dim));
        }

        // What it draws in while it is gathered: everything near, in streaks, faster as it nears.
        float pull = MoveKit.Window(t, 0.08f, FireTime, 0.25f, 0.04f);
        if (pull > 0.02f)
        {
            for (int i = 0; i < 30; i++)
            {
                float fall = (Hash(i, 1) + t * (1.6f + 1.4f * Hash(i, 2))) % 1f;
                float far = Mathf.Lerp(2100f * u, orb * 0.8f, fall * fall);
                Vector2 from = Vector2.FromAngle(Mathf.Tau * Hash(i, 3) + 1.3f * fall);
                float show = Mathf.Sin(Mathf.Pi * fall) * pull * u;
                Vector2 inward = -from.Rotated(-0.45f);
                Diamond(_smoke, at + from * far, inward * (130f + 260f * Hash(i, 4)) * (0.4f + fall) * show, inward.Orthogonal() * (22f + 26f * Hash(i, 5)) * show,
                    (i % 5) switch { 0 => Thread, 1 => Flame, 2 => DustLight, 3 => Dust, _ => Void });
            }
        }

        // It darkens what is round it.
        if (strain > 0.02f)
        {
            _smoke.Halo(at, 0f, orb, new Color(Void, 0.7f * strain), new Color(Void, 0.7f * strain));
            _smoke.Halo(at, orb, orb + 1500f * u * strain, new Color(Void, 0.7f * strain), new Color(Void, 0f));
        }

        // Threads of light wound tight round it, tighter as it fills.
        Threads(at, orb, t, pull, near: false);

        if (orb > 2f)
        {
            float edge = 30f * u + orb * 0.07f;
            _rim.Circle(at, orb + edge * 2.4f, new Color(DustLight, 0.9f));
            _rim.Circle(at, orb + edge, Ember);
            _rim.Arc(at, orb + edge * 0.55f, t * 3.1f, t * 3.1f + 4.3f, 40, Flame, edge * 0.9f);
            _rim.Arc(at, orb + edge * 0.6f, t * -4.4f + 1f, t * -4.4f + 3.1f, 24, Glare, edge * 0.6f);
            _rim.Circle(at, orb, Void);
            _space.Circle(at, orb, Colors.White);
        }

        // ---- the beam
        if (beam)
        {
            Beam(at, way, across, orb, since, throb);
            Rings(at, way, across, t, throb);
        }
        else if (broke >= 0f)
        {
            Shatter(at, way, across, broke);
        }

        // ---- what each firing throws off
        float thrown = t - _lastFire;
        if (thrown is >= 0f and < 0.34f)
        {
            // The air round it, flung straight out in lines; none along the beam itself.
            float age = thrown / 0.34f;
            for (int i = 0; i < 22; i++)
            {
                float angle = way.Angle() + 0.45f + (Mathf.Tau - 0.9f) * (i + Hash(i, 6)) / 22f;
                Vector2 out_ = Vector2.FromAngle(angle);
                float far = Mathf.Lerp(480f, 2300f + 900f * Hash(i, 7), MoveCurve.Shape(age, Ease.Out)) * u;
                float long_ = (500f + 500f * Hash(i, 8)) * (1f - age) * u;
                Diamond(_over, at + out_ * far, out_ * long_, out_.Orthogonal() * 16f * (1f - age) * u, new Color(i % 3 == 0 ? Thread : Wind, 0.85f));
            }

            // A long thin star as it goes.
            float flare = MoveKit.Window(thrown, 0f, 0.2f, 0.025f, 0.15f);
            Diamond(_over, at, way * 2400f * flare * u, across * 70f * flare * u, Thread);
            Diamond(_over, at, across * 1500f * flare * u, way * 60f * flare * u, Thread);
        }

        Threads(at, orb, t, pull, near: true);
        GroundSmoke(at, way, t);

        // ---- the colours turned inside out for a moment, as it goes and as it bursts
        float flip = thrown >= 0f && _flash < FlipFor ? _flash / FlipFor : broke is >= 0f and < FlipFor ? broke / FlipFor : -1f;
        _flipCopy.Visible = flip >= 0f;
        _flipOn.Visible = flip >= 0f;
        if (flip >= 0f)
        {
            const int Points = 22;
            Vector2 Point(int i)
            {
                i %= Points;
                float far = i % 2 == 0 ? (2100f + 520f * Mathf.Sin(i * 2.1f + 0.7f)) * (1f - 0.4f * flip) : 1250f;
                return at + Vector2.FromAngle(0.3f + Mathf.Tau * i / Points) * far * u;
            }

            for (int i = 0; i < Points; i++)
            {
                _flip.Triangle(at, Point(i), Point(i + 1), Colors.White);
            }

            _flipOn.QueueRedraw();
        }

        // ---- the colours pulled apart: a little as it strains, hard as it goes, and again as it bursts
        float apart = 0.3f * strain + (beam ? 0.25f + 0.7f * Mathf.Exp(-thrown / 0.12f) + 0.35f * throb : 0f)
            + (broke >= 0f ? Mathf.Exp(-broke / 0.16f) : 0f);
        bool split = apart > 0.03f;
        _splitCopy.Visible = split;
        _splitOn.Visible = split;
        if (split)
        {
            _splitPaint.SetShaderParameter(Split, new Vector2(1f, 0.2f) * 80f * u * apart);
            Vector2 middle = at + way * 1100f * u;
            _splitShapes.Halo(middle, 0f, 2000f * u, Colors.White, Colors.White);
            _splitShapes.Halo(middle, 2000f * u, 4200f * u, Colors.White, new Color(1f, 1f, 1f, 0f));
            _splitOn.QueueRedraw();
        }

        _cosmos.SetShaderParameter(Drift, _sky);
        _cosmos.SetShaderParameter(Origin, at);
        _cosmos.SetShaderParameter(Way, way);
        _cosmos.SetShaderParameter(Unit, u);
        _cosmos.SetShaderParameter(GirthOf, _wide);
        _cosmos.SetShaderParameter(OrbOf, Mathf.Max(beam || broke >= 0f ? Orb : orb / u, 1f));
        _cosmos.SetShaderParameter(FlowOf, _flow);
        _cosmos.SetShaderParameter(Power, t >= FireTime ? 1f : 0f);
        _cosmos.SetShaderParameter(Tube, beam ? 1f : 0f);
        Vector4 swells = new(-99999f, -99999f, -99999f, -99999f);
        int swell = 0;
        for (int i = _pulses.Count - 1; i >= 0 && swell < 4; i--)
        {
            if (t - _pulses[i] is >= 0f and < 0.36f)
            {
                swells[swell++] = (t - _pulses[i]) * SwellSpeed;
            }
        }

        _cosmos.SetShaderParameter(Pulses, swells);
        _smokeOn.QueueRedraw();
        _rimOn.QueueRedraw();
        _cosmosOn.QueueRedraw();
        _overOn.QueueRedraw();
    }

    /// <summary>The beam: a great stream, black with space running down it, its edge alight. Nothing on it
    /// is sharp (the first take's edge was teeth, and the user: "the teeth show too much; not this; give it
    /// the feel of a huge fluid"): its two edges swell and sink in long waves that run down it away from the
    /// ball, each edge in its own time, the whole of it swaying a little; each blow sends a swell down it;
    /// gobs of it are thrown off its edges and left behind; strands of light wind round it and run with it.</summary>
    private void Beam(Vector2 at, Vector2 way, Vector2 across, float orb, float since, float throb)
    {
        float u = _unit;
        float t = _time;
        // Open at once, a little too wide, thrown wider by every blow, and swollen just before it bursts.
        float wide = MoveCurve.Shape(since / 0.07f, Ease.Back) * (1f + 0.1f * throb)
            * (1f + 0.3f * MoveCurve.Shape((t - _cutAt + 0.08f) / 0.08f, Ease.In));
        float full = Girth * 0.5f * u * wide;
        float front = Far * Mathf.Clamp(since / Reach, 0f, 1f);
        _wide = Girth * 0.5f * wide * 1.1f;

        float step = Mathf.Max(100f * u, 24f);
        int count = 0;
        for (int i = 0; count < _along.Length; i++)
        {
            float s = Mathf.Min(i * step, front);
            float far = s / u;
            float root = Mathf.SmoothStep(0f, 700f, far);
            float head = Mathf.Sqrt(Mathf.Clamp((front - s) / (800f * u), 0f, 1f));
            float body = Mathf.Lerp(orb, full, root) * (1f + 0.000012f * far);
            float run = far - Surge * t;
            float blow = 0f;
            foreach (float pulse in _pulses)
            {
                float age = t - pulse;
                if (age is >= 0f and < 0.36f)
                {
                    float gone = (far - age * SwellSpeed) / 800f;
                    blow += 0.34f * Mathf.Exp(-gone * gone);
                }
            }

            float above = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(run / 560f), 2.2f);
            float below = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(run / 560f + 2.3f), 2.2f);
            _along[count] = s;
            _half[count] = body * (1f + root * (0.16f * above + 0.035f * Mathf.Sin(run / 190f + 1f)) + blow) * head;
            _under[count] = body * (1f + root * (0.16f * below + 0.035f * Mathf.Sin(run / 205f + 2.6f)) + blow) * head;
            _tooth[count++] = 60f * u * root * Mathf.Sin(run / 1150f) * head;
            if (s >= front)
            {
                break;
            }
        }

        Band(_rim, at, way, across, count, 190f * u, new Color(DustLight, 0.9f));
        Band(_rim, at, way, across, count, 104f * u, Fire);
        Band(_rim, at, way, across, count, 48f * u, Glare);
        Band(_rim, at, way, across, count, 0f, Void);
        Band(_space, at, way, across, count, 0f, Colors.White);

        // Gobs of it thrown off the edges: they fall behind the stream, drift out and dwindle.
        for (int i = 0; i < 11; i++)
        {
            float every = 0.36f + 0.26f * Hash(i, 91);
            float turn = t / every + Hash(i, 92);
            int which = Mathf.FloorToInt(turn);
            float age = turn - which;
            float s = (500f + 9000f * Hash(i + which * 31, 93) + 6500f * age * every) * u;
            if (s > front)
            {
                continue;
            }

            float side = (i + which) % 2 == 0 ? 1f : -1f;
            float radius = (70f + 100f * Hash(i + which * 31, 94)) * u * Mathf.Min(1f, age * 7f) * Mathf.Pow(1f - age, 0.8f);
            float out_ = full * (1f + 0.000012f * s / u) * 1.2f + (140f + 560f * MoveCurve.Shape(age, Ease.Out)) * u;
            Gob(at + way * s + across * side * out_, way * radius * (3.4f - age), across * radius, 22f * u);
        }

        // Strands of light wound round it, running with it: only the half on this side of it is seen.
        for (int strand = 0; strand < 2; strand++)
        {
            Color colour = strand == 0 ? ThreadPink : ThreadBlue;
            for (int i = 0; i < count - 1; i++)
            {
                float turn0 = (_along[i] / u - Surge * 0.9f * t) / 760f + strand * Mathf.Pi;
                float turn1 = (_along[i + 1] / u - Surge * 0.9f * t) / 760f + strand * Mathf.Pi;
                float near = Mathf.Cos((turn0 + turn1) * 0.5f);
                if (near < -0.1f)
                {
                    continue;
                }

                Vector2 from = at + way * _along[i] + across * (_tooth[i] + Mathf.Sin(turn0) * (_half[i] + _under[i]) * 0.54f);
                Vector2 to = at + way * _along[i + 1] + across * (_tooth[i + 1] + Mathf.Sin(turn1) * (_half[i + 1] + _under[i + 1]) * 0.54f);
                Vector2 thick = (to - from).Orthogonal().Normalized() * (6f + 15f * Mathf.Max(near, 0f)) * u * Mathf.Min(1f, _along[i] / (600f * u));
                _over.Quad(from + thick, to + thick, to - thick, from - thick, new Color(colour, 0.25f + 0.45f * Mathf.Max(near, 0f)));
            }
        }

        // Where each blow's swell reaches an enemy it breaks over them: a star of light, and spray flung
        // out to both sides of the stream.
        foreach (float pulse in _pulses)
        {
            for (int target = 0; target < _targets.Count; target++)
            {
                float s = Mathf.Max((_targets[target] - at).Dot(way), 0f);
                float age = (t - pulse - s / u / SwellSpeed) / 0.2f;
                if (age is <= 0f or >= 1f || s > front)
                {
                    continue;
                }

                Vector2 struck = at + way * s;
                float gone = MoveCurve.Shape(age, Ease.Out);
                float flare = Mathf.Sin(Mathf.Pi * Mathf.Sqrt(age)) * u;
                Diamond(_over, struck, across * 1500f * flare, way * 70f * flare, Thread);
                Diamond(_over, struck, way * 800f * flare, across * 56f * flare, Thread);
                for (int i = 0; i < 12; i++)
                {
                    float side = i % 2 == 0 ? 1f : -1f;
                    Vector2 out_ = way.Rotated(side * (0.55f + 0.9f * Hash(i + target * 13, 95)));
                    float far = full * 0.8f + (300f + 1300f * Hash(i + target * 13, 96)) * u * gone;
                    Vector2 long_ = out_ * (260f + 420f * Hash(i, 97)) * (1f - age) * u;
                    Diamond(_over, struck + out_ * far, long_, out_.Orthogonal() * 38f * (1f - age) * u,
                        (i % 4) switch { 0 => Flame, 1 => ThreadPink, 2 => Glare, _ => Thread });
                }

                _over.Arc(struck, (full * 0.7f + 1100f * u * gone), 0f, Mathf.Tau, 40, new Color(Thread, 0.7f * (1f - age)), (44f * (1f - age) + 6f) * u);
            }
        }
    }

    /// <summary>One coat of the beam, from edge to edge.</summary>
    private void Band(ShapeBatch to, Vector2 at, Vector2 way, Vector2 across, int count, float more, Color colour)
    {
        for (int i = 0; i < count - 1; i++)
        {
            float coat0 = more * Mathf.Min(1f, Mathf.Min(_half[i], _under[i]) / (200f * _unit));
            float coat1 = more * Mathf.Min(1f, Mathf.Min(_half[i + 1], _under[i + 1]) / (200f * _unit));
            Vector2 one = at + way * _along[i] + across * _tooth[i];
            Vector2 other = at + way * _along[i + 1] + across * _tooth[i + 1];
            to.Quad(one - across * (_half[i] + coat0), other - across * (_half[i + 1] + coat1),
                other + across * (_under[i + 1] + coat1), one + across * (_under[i] + coat0), colour);
        }
    }

    /// <summary>A gob of the stream on its own: round, lit at the edge, black with space in it.</summary>
    private void Gob(Vector2 at, Vector2 along, Vector2 across, float edge)
    {
        if (across.Length() < 2f)
        {
            return;
        }

        for (int coat = 0; coat < 2; coat++)
        {
            float more = coat == 0 ? edge : 0f;
            Vector2 long_ = along + along.Normalized() * more;
            Vector2 wide = across + across.Normalized() * more;
            for (int i = 0; i < _gon.Length; i++)
            {
                // A drop: round in front, drawn out to a point behind.
                float angle = Mathf.Tau * i / _gon.Length;
                _gon[i] = at - long_ * Mathf.Cos(angle) + wide * Mathf.Sin(angle) * Mathf.Pow(Mathf.Sin(angle * 0.5f), 1.3f);
            }

            _rim.Fan(_gon, coat == 0 ? Glare : Void);
        }

        _space.Fan(_gon, Colors.White);
    }

    /// <summary>The air the beam pushes out of its way: pale rings wound round it that widen and run down it,
    /// the far half of each behind the beam and the near half before it.</summary>
    private void Rings(Vector2 at, Vector2 way, Vector2 across, float t, float throb)
    {
        float u = _unit;
        const float Every = 0.11f;
        const float Life = 0.5f;
        int newest = Mathf.FloorToInt((t - FireTime) / Every);
        for (int ring = Mathf.Max(0, newest - 5); ring <= newest; ring++)
        {
            float age = (t - FireTime - ring * Every) / Life;
            if (age is <= 0f or >= 1f)
            {
                continue;
            }

            float gone = MoveCurve.Shape(age, Ease.Out);
            Vector2 middle = at + way * (260f + 2700f * gone + 300f * Hash(ring, 21)) * u;
            float radius = (Girth * 0.62f + 900f * gone) * u;
            float thick = 84f * (1f - age) * u;
            const int Steps = 14;
            for (int arc = 0; arc < 2; arc++)
            {
                float from = Mathf.Tau * Hash(ring, 22) + arc * Mathf.Pi + 2.4f * gone;
                for (int step = 0; step < Steps; step++)
                {
                    float u0 = (float)step / Steps;
                    float u1 = (float)(step + 1) / Steps;
                    float a0 = from + 2.5f * u0;
                    float a1 = from + 2.5f * u1;
                    bool near = Mathf.Sin((a0 + a1) * 0.5f) < 0f;
                    Vector2 Place(float angle) => middle + across * Mathf.Cos(angle) * radius + way * Mathf.Sin(angle) * radius * 0.26f;
                    Vector2 Side(float angle) => (across * Mathf.Cos(angle) + way * Mathf.Sin(angle) * 0.26f).Normalized();
                    float half0 = thick * Mathf.Sin(Mathf.Pi * u0);
                    float half1 = thick * Mathf.Sin(Mathf.Pi * u1);
                    (near ? _over : _smoke).Quad(Place(a0) + Side(a0) * half0, Place(a1) + Side(a1) * half1, Place(a1) - Side(a1) * half1, Place(a0) - Side(a0) * half0,
                        new Color(Wind, 0.9f * (1f - age)));
                }
            }
        }
    }

    /// <summary>The end of it: the beam breaks into jagged pieces, each still a window on the same sky with
    /// its edge alight, and they fly apart, turning, and dwindle to nothing.</summary>
    private void Shatter(Vector2 at, Vector2 way, Vector2 across, float broke)
    {
        float u = _unit;
        float age = broke / 0.5f;
        if (age >= 1f)
        {
            return;
        }

        float gone = MoveCurve.Shape(age, Ease.Out);
        float left = 1f - MoveCurve.Shape(age, Ease.In);
        float full = Girth * 0.5f * u;
        float each = Far / Pieces;
        for (int i = 0; i < Pieces + Chips; i++)
        {
            bool chip = i >= Pieces;
            float scale = chip ? 0.3f + 0.2f * Hash(i, 39) : 1f;
            float side = i % 2 == 0 ? 1f : -1f;
            float slot = chip ? Pieces * Hash(i, 40) : i + 0.5f;
            Vector2 middle = at + way * (each * slot + 200f * u) + across * side * full * (0.15f + 0.3f * Hash(i, 31));
            middle += across * side * (500f + 1100f * Hash(i, 32)) * (chip ? 1.5f : 1f) * u * gone + way * (500f * Hash(i, 33) - 150f) * u * gone;
            float turn = (Hash(i, 34) - 0.5f) * (chip ? 5f : 2.2f) * gone;
            Vector2 long_ = way.Rotated(turn) * each * (0.62f + 0.2f * Hash(i, 35)) * left * scale;
            Vector2 wide = long_.Orthogonal().Normalized() * full * (0.42f + 0.25f * Hash(i, 36)) * left * scale;
            _shard[0] = middle - long_;
            _shard[1] = middle - long_ * 0.2f - wide;
            _shard[2] = middle + long_ * (0.6f + 0.4f * Hash(i, 37)) - wide * 0.5f;
            _shard[3] = middle + long_ * 0.5f + wide * (0.5f + 0.5f * Hash(i, 38));
            _shard[4] = middle - long_ * 0.5f + wide * 0.8f;
            float grown = 1f + (chip ? 30f : 46f) * u / Mathf.Max(wide.Length(), 1f);
            for (int corner = 1; corner < 4; corner++)
            {
                _rim.Triangle(middle + (_shard[0] - middle) * grown, middle + (_shard[corner] - middle) * grown, middle + (_shard[corner + 1] - middle) * grown, Glare);
            }

            _rim.Fan(_shard, Void);
            _space.Fan(_shard, Colors.White);
        }

        // Thin rings off the place it came from and the place it went to.
        for (int i = 0; i < 2; i++)
        {
            float ring = (broke - 0.04f * i) / 0.34f;
            if (ring is > 0f and < 1f)
            {
                _over.Arc(at + way * 900f * i * u, Mathf.Lerp(300f, 2000f + 500f * i, MoveCurve.Shape(ring, Ease.Out)) * u, 0f, Mathf.Tau, 56,
                    new Color(i == 0 ? Thread : Wind, 0.8f * (1f - ring)), (30f * (1f - ring) + 6f) * u);
            }
        }

        // Splinters of light thrown clear.
        for (int i = 0; i < 26; i++)
        {
            float life = (broke - 0.02f * (i % 3)) / (0.4f + 0.2f * Hash(i, 41));
            if (life is <= 0f or >= 1f)
            {
                continue;
            }

            Vector2 from = at + way * Far * Hash(i, 42) * 0.8f;
            Vector2 out_ = across * (i % 2 == 0 ? 1f : -1f);
            out_ = out_.Rotated((Hash(i, 43) - 0.5f) * 1.2f);
            float size = (70f + 70f * Hash(i, 44)) * (1f - life) * u;
            Diamond(_over, from + out_ * (300f + 1500f * Hash(i, 45)) * u * MoveCurve.Shape(life, Ease.Out), out_ * size * 2f, out_.Orthogonal() * size * 0.4f,
                (i % 4) switch { 0 => Flame, 1 => ThreadPink, 2 => ThreadBlue, _ => Thread });
        }
    }

    /// <summary>Thin threads of light whirling round the ball while it is gathered.</summary>
    private void Threads(Vector2 at, float orb, float t, float pull, bool near)
    {
        if (pull <= 0.02f || orb <= 2f)
        {
            return;
        }

        float u = _unit;
        const int Steps = 9;
        for (int i = 0; i < 26; i++)
        {
            float radius = orb * Mathf.Lerp(1.25f, 2.9f, Hash(i, 51)) * (1.5f - 0.5f * pull);
            float tilt = 0.5f * (Hash(i, 52) - 0.5f) + (i % 6 == 0 ? 0.8f : 0f);
            float flat = 0.4f + 0.2f * (Hash(i, 53) - 0.5f);
            float from = Mathf.Tau * Hash(i, 54) + t * (7f + 9f * (1f - Hash(i, 51)));
            float span = Mathf.Lerp(0.8f, 2.2f, Hash(i, 55));
            float thick = Mathf.Lerp(12f, 30f, Hash(i, 56)) * pull * u;
            Color colour = (i % 6) switch { 1 => ThreadBlue, 3 => ThreadPink, 5 => Glare, _ => Thread };
            Transform2D ring = new Transform2D(tilt, at) * new Transform2D(new Vector2(1f, 0f), new Vector2(0f, flat), Vector2.Zero);
            for (int step = 0; step < Steps; step++)
            {
                float u0 = (float)step / Steps;
                float u1 = (float)(step + 1) / Steps;
                float a0 = from + span * u0;
                float a1 = from + span * u1;
                if (Mathf.Sin((a0 + a1) * 0.5f) > 0f != near)
                {
                    continue;
                }

                float half0 = thick * 0.5f * Mathf.Sin(Mathf.Pi * Mathf.Pow(u0, 1.6f));
                float half1 = thick * 0.5f * Mathf.Sin(Mathf.Pi * Mathf.Pow(u1, 1.6f));
                Vector2 at0 = ring * (Vector2.FromAngle(a0) * radius);
                Vector2 at1 = ring * (Vector2.FromAngle(a1) * radius);
                Vector2 across0 = ring.BasisXform(Vector2.FromAngle(a0 + Mathf.Pi * 0.5f)).Normalized().Orthogonal();
                Vector2 across1 = ring.BasisXform(Vector2.FromAngle(a1 + Mathf.Pi * 0.5f)).Normalized().Orthogonal();
                (near ? _over : _smoke).Quad(at0 + across0 * half0, at1 + across1 * half1, at1 - across1 * half1, at0 - across0 * half0, colour);
            }
        }
    }

    /// <summary>Smoke along the floor, driven away from the Axebot for as long as the beam is out: banks of it,
    /// each a heap of round lobes, thrown off fast both ways (most of them on under the beam), slowing,
    /// swelling and lifting, each lobe dwindling in its own time. The shadow of every bank first, then the
    /// bodies, then their lit tops, so that a bank reads as one thing and not as a pile of discs.</summary>
    private void GroundSmoke(Vector2 at, Vector2 way, float t)
    {
        float u = _unit;
        float fired = t - FireTime;
        if (fired < 0f)
        {
            return;
        }

        const float Every = 1.15f;
        const int Lobes = 6;
        float until = Mathf.Min(fired, _cutAt - FireTime);
        float ahead = Mathf.Sign(way.X);
        // Dust racing out low along the floor, both ways, for as long as the beam is out.
        for (int i = 0; i < 18; i++)
        {
            float first = 0.3f * Hash(i, 81);
            if (until < first)
            {
                continue;
            }

            const float Lap = 0.3f;
            float born = first + Mathf.Floor((until - first) / Lap) * Lap;
            float age = (fired - born) / 0.28f;
            if (age is <= 0f or >= 1f)
            {
                continue;
            }

            float toward = i % 3 == 0 ? -1f : 1f;
            float far = (400f + 500f * Hash(i, 82) + (2600f + 2400f * Hash(i, 83)) * age) * u;
            Vector2 from = new(_foot + ahead * toward * far, _floor - (20f + 260f * Hash(i, 84)) * u);
            float show = Mathf.Sin(Mathf.Pi * age) * u;
            Diamond(_smoke, from, new Vector2((500f + 500f * Hash(i, 85)) * show, 0f), new Vector2(0f, (16f + 16f * Hash(i, 86)) * show),
                new Color(i % 4 == 0 ? Thread : Wind, 0.75f));
        }

        for (int coat = 0; coat < 3; coat++)
        {
            Color colour = coat switch { 0 => new Color(SmokeDark, 0.94f), 1 => Smoke, _ => SmokeLight };
            for (int i = 0; i < Lumps; i++)
            {
                // The first few all at once as it goes; after that one after another, round and round.
                float first = i < 9 ? 0.012f * i : Every * Hash(i, 60);
                if (until < first)
                {
                    continue;
                }

                float born = first + Mathf.Floor((until - first) / Every) * Every;
                float age = (fired - born) / (0.55f + 0.3f * Hash(i, 61));
                if (age is <= 0f or >= 1f)
                {
                    continue;
                }

                // Two in three go on under the beam, the rest back past the Axebot.
                float toward = i % 3 == 0 ? -0.6f : 1f;
                float gone = 1f - (1f - age) * (1f - age); // thrown hard and slowing, but never standing
                float size = (250f + 240f * Hash(i, 62)) * u * Mathf.Min(1f, age * 9f) * (0.75f + 0.55f * gone);
                Vector2 middle = new(
                    _foot + ahead * toward * (350f + 300f * Hash(i, 63) + (1700f + 2700f * Hash(i, 64)) * gone) * u,
                    _floor - (70f + 170f * Hash(i, 65)) * u - 330f * u * age * age);
                for (int lobe = 0; lobe < Lobes; lobe++)
                {
                    // One in the middle and the rest round it, the leading ones lower and the top ones smaller.
                    float angle = Mathf.Tau * (lobe - 1) / (Lobes - 1) + 2f * Hash(i, 66) + 0.8f * age;
                    Vector2 off = lobe == 0 ? Vector2.Zero : new Vector2(Mathf.Cos(angle) * 0.95f, Mathf.Sin(angle) * 0.42f) * size;
                    float left = 1f - Mathf.SmoothStep(0.22f + 0.4f * Hash(i * 7 + lobe, 67), 1f, age);
                    float radius = size * (lobe == 0 ? 0.72f : 0.4f + 0.22f * Hash(i * 7 + lobe, 68)) * left;
                    if (radius < 2.5f)
                    {
                        continue;
                    }

                    Vector2 shift = coat switch { 0 => new Vector2(0.1f, 0.16f), 1 => Vector2.Zero, _ => new Vector2(-0.14f * ahead * toward, -0.26f) } * radius;
                    Lump(middle + off + shift, radius * (coat switch { 0 => 1.07f, 1 => 1f, _ => 0.56f }), i * 0.9f + lobe + age * 1.5f, colour);
                }
            }
        }
    }

    private void Lump(Vector2 at, float radius, float turn, Color colour)
    {
        for (int i = 0; i < _gon.Length; i++)
        {
            float angle = Mathf.Tau * i / _gon.Length;
            _gon[i] = at + Vector2.FromAngle(angle) * radius * (0.95f + 0.05f * Mathf.Sin(i * 2.3f + turn * 2f));
        }

        _smoke.Fan(_gon, colour);
    }

    private static void Diamond(ShapeBatch to, Vector2 at, Vector2 along, Vector2 across, Color colour)
    {
        if (Mathf.Abs(along.Cross(across)) > 1f)
        {
            to.Quad(at + along, at + across, at - along, at - across, colour);
        }
    }

    /// <summary>A number from 0 to 1 that is always the same for the same two whole numbers.</summary>
    private static float Hash(int i, int k)
    {
        float value = Mathf.Sin(i * 12.9898f + k * 78.233f) * 43758.547f;
        return value - Mathf.Floor(value);
    }
}
