using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 배리어 (Barrier): a wall of light thrown up in front of the Axebot, eight-sided rings running outward from
/// its middle one after another, every one of them straight-edged and sharp-cornered: nothing about it bends.
/// A blow that it stops sends one more such ring across it from where the blow landed; a
/// blow that is too much for it breaks it like a pane of glass, into pieces that still carry their bit of the
/// rings as they fly.
///
/// Unlike the other moves this one stays: it is up from <see cref="Raise"/> until <see cref="Break"/> or
/// <see cref="Lower"/>, while other moves come and go behind it. The wall stands across the screen, facing the
/// enemy, so it is seen nearly edge on: tall and narrow.
/// </summary>
public sealed class Barrier : IAxebotMove
{
    /// <summary>Seconds from <see cref="Raise"/> to the wall snapping open.</summary>
    public const float OpenTime = 0.2f;

    /// <summary>From the middle of the wall to the middle of a side, in rig units.</summary>
    private const float Radius = 1650f;

    private const int Sides = 8;

    /// <summary>The middle of the wall in the sprite's own space: in front of the Axebot (the rig faces left).</summary>
    private static readonly Vector2 Centre = new(-2350f, -1450f);

    /// <summary>How much of its width shows, seen from the side.</summary>
    private const float Squash = 0.46f;

    private const float OpenFrom = 0.13f; // the first light
    private const float FadeTime = 0.3f; // lowered without a fight
    private const float CrackHold = 0.07f; // cracked through, not yet flying
    private const float RaiseShow = 0.85f; // brief flash when raised, then fades until struck/broken
    private const float HitShow = 0.8f; // brief flash when blocking a blow
    private const float HideFade = 0.25f; // fade-out tail at the end of a brief flash

    private const string Paint = """
        shader_type canvas_item;
        render_mode blend_premul_alpha, unshaded;

        uniform vec4 hot : source_color = vec4(1.0);
        uniform vec4 mid : source_color = vec4(1.0, 0.6, 0.2, 1.0);
        uniform vec4 deep : source_color = vec4(0.7, 0.3, 0.1, 1.0);
        uniform float radius = 1650.0;
        uniform float sides = 8.0;
        uniform float rings = 4.0;
        uniform float grow = 1.0;
        uniform float power = 1.0;
        uniform float flow = 0.0;
        uniform float clock = 0.0;
        uniform float shard = 0.0;
        uniform vec3 hit = vec3(0.0, 0.0, -1.0);
        uniform float hit_power = 0.0;

        varying vec2 plane;

        void vertex() {
            plane = VERTEX;
        }

        // How far out a point is, counted in a many-sided way: every point of one polygon gets the same number.
        float poly(vec2 p) {
            float side = TAU / sides;
            float a = mod(atan(p.y, p.x) + side * 0.5, side) - side * 0.5;
            return length(p) * cos(a);
        }

        void fragment() {
            float seen = COLOR.a;
            vec2 p = plane;
            // A blow: one more many-sided ring, running out from where it landed.
            float struck = 0.0;
            if (hit.z >= 0.0) {
                float front = hit.z * 6500.0 + 60.0;
                float off = abs(poly(plane - hit.xy) - front);
                struck = (1.0 - smoothstep(90.0, 110.0, off)) * step(0.25, hit_power)
                         + (1.0 - smoothstep(0.0, 420.0, off)) * 0.5 * hit_power;
            }

            float u = poly(p) / (radius * max(grow, 0.0001));
            float inside = 1.0 - step(1.0, u);
            float turn = fract(u * rings - flow);
            float band = abs(turn - 0.5);
            // Broad rings: as much light as gap near the middle, a little leaner further out.
            float thick = mix(0.29, 0.22, u);
            float line = 1.0 - smoothstep(thick, thick + 0.008, band);
            float halo = 1.0 - smoothstep(0.0, 0.5, band);
            // Brightness runs outward in beats of its own: the rings flare one after another.
            float beat = 0.72 + 0.28 * sin(u * 9.0 - clock * 7.0);
            float rim = smoothstep(0.9, 0.908, u);
            float far = mix(1.15, 0.62, smoothstep(0.1, 1.0, u));
            float heat = max(max(line * beat, rim) * far, struck * 1.3) * power;

            float solid = smoothstep(0.26, 0.3, heat);
            vec3 colour = mix(mid.rgb, hot.rgb, smoothstep(0.72, 0.9, heat));
            vec3 glow = deep.rgb * (halo * 0.5 * beat + 0.1 + 0.22 * shard) * far * min(power, 1.7)
                        + mid.rgb * struck * 0.5;
            COLOR = vec4(colour * solid + glow * (1.0 - solid), solid) * inside * seen;
        }
        """;

    private static readonly StringName GrowName = "grow";
    private static readonly StringName PowerName = "power";
    private static readonly StringName FlowName = "flow";
    private static readonly StringName ClockName = "clock";
    private static readonly StringName HitName = "hit";
    private static readonly StringName HitPowerName = "hit_power";

    // ---- The body ------------------------------------------------------------------------------------
    // Offsets from whatever else is going on, on the puppet's second layer. Raising it: a dip, then the chest
    // thrown at the enemy. While it is up: braced. A blow it stops: shoved back on its heels. Broken: staggered.

    private enum Clock
    {
        Raised,
        Struck,
        Broken
    }

    private static readonly (string Bone, BonePuppet.Channel Channel, Clock Clock, MoveCurve Curve)[] Body =
    [
        ("cog", BonePuppet.Channel.Y, Clock.Raised, new MoveCurve(
            new Key(0f, 0f), new Key(0.13f, -75f, Ease.Out), new Key(0.21f, 25f, Ease.Out), new Key(0.55f, 0f))),
        ("cog", BonePuppet.Channel.X, Clock.Raised, new MoveCurve(
            new Key(0f, 0f), new Key(0.13f, 45f, Ease.Out), new Key(0.21f, -75f, Ease.Out), new Key(0.65f, 0f))),
        ("body", BonePuppet.Channel.Rotation, Clock.Raised, new MoveCurve(
            new Key(0f, 0f), new Key(0.13f, -7f, Ease.Out), new Key(0.21f, 10f, Ease.Out), new Key(0.65f, 0f))),
        ("head", BonePuppet.Channel.Rotation, Clock.Raised, new MoveCurve(
            new Key(0f, 0f), new Key(0.13f, 6f, Ease.Out), new Key(0.21f, -9f, Ease.Out), new Key(0.65f, 0f))),
        ("arm_upper_r", BonePuppet.Channel.Rotation, Clock.Raised, new MoveCurve(
            new Key(0f, 0f), new Key(0.13f, -18f, Ease.Out), new Key(0.21f, 34f, Ease.Out), new Key(0.75f, 0f))),
        ("arm_upper_l", BonePuppet.Channel.Rotation, Clock.Raised, new MoveCurve(
            new Key(0f, 0f), new Key(0.13f, 14f, Ease.Out), new Key(0.21f, -24f, Ease.Out), new Key(0.75f, 0f))),

        ("cog", BonePuppet.Channel.X, Clock.Struck, new MoveCurve(
            new Key(0f, 0f), new Key(0.05f, 95f, Ease.Out), new Key(0.45f, 0f))),
        ("body", BonePuppet.Channel.Rotation, Clock.Struck, new MoveCurve(
            new Key(0f, 0f), new Key(0.05f, -7f, Ease.Out), new Key(0.45f, 0f))),
        ("head", BonePuppet.Channel.Rotation, Clock.Struck, new MoveCurve(
            new Key(0f, 0f), new Key(0.06f, 7f, Ease.Out), new Key(0.5f, 0f))),

        ("cog", BonePuppet.Channel.X, Clock.Broken, new MoveCurve(
            new Key(0f, 0f), new Key(0.08f, 230f, Ease.Out), new Key(0.4f, 150f), new Key(1f, 0f))),
        ("cog", BonePuppet.Channel.Y, Clock.Broken, new MoveCurve(
            new Key(0f, 0f), new Key(0.08f, 30f, Ease.Out), new Key(0.35f, -60f), new Key(1f, 0f))),
        ("body", BonePuppet.Channel.Rotation, Clock.Broken, new MoveCurve(
            new Key(0f, 0f), new Key(0.08f, -18f, Ease.Out), new Key(0.4f, -7f), new Key(1f, 0f))),
        ("head", BonePuppet.Channel.Rotation, Clock.Broken, new MoveCurve(
            new Key(0f, 0f), new Key(0.08f, -16f, Ease.Out), new Key(0.3f, 9f), new Key(1f, 0f))),
        ("arm_upper_r", BonePuppet.Channel.Rotation, Clock.Broken, new MoveCurve(
            new Key(0f, 0f), new Key(0.1f, 45f, Ease.Out), new Key(1f, 0f))),
        ("arm_upper_l", BonePuppet.Channel.Rotation, Clock.Broken, new MoveCurve(
            new Key(0f, 0f), new Key(0.1f, -35f, Ease.Out), new Key(1f, 0f)))
    ];

    /// <summary>The stance it keeps while the wall is up.</summary>
    private static readonly (string Bone, BonePuppet.Channel Channel, float Offset)[] Braced =
    [
        ("cog", BonePuppet.Channel.Y, -22f),
        ("body", BonePuppet.Channel.Rotation, 4f),
        ("head", BonePuppet.Channel.Rotation, -3f)
    ];

    private const float BodyLength = 1.05f;

    private enum Stage
    {
        Off,
        Up,
        Lowering,
        Broken
    }

    private sealed class Shard
    {
        public required Polygon2D Node;
        public Vector2 Middle; // on the wall
        public Vector2 Speed; // in the sprite's space
        public float Spin;
        public float Flip;
        public float Delay;
        public float Life;
    }

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly (int Bone, BonePuppet.Channel Channel, Clock Clock, MoveCurve Curve)[] _tracks;
    private readonly (int Bone, BonePuppet.Channel Channel, float Offset)[] _braced;
    private readonly Dictionary<(int, BonePuppet.Channel), float> _lean = [];

    private readonly Node2D _fx = new();
    private readonly Node2D _wall = new();
    private readonly Polygon2D _sheet;
    private readonly ShaderMaterial _sheetPaint;
    private readonly ShaderMaterial _shardPaint;
    private readonly Node2D _pieces = new();
    private readonly Sprite2D _flash;
    private readonly ImpactFx _hitFx;
    private readonly ImpactFx _breakFx;
    private readonly List<Shard> _shards = [];
    private readonly RandomNumberGenerator _random = new();

    private FurnacePalette _palette;
    private Stage _stage = Stage.Off;
    private float _since; // seconds in this stage
    private float _last;
    private float _delta;
    private float _clock;
    private float _flow;
    private float _held;
    private bool _leaning;
    private readonly float[] _body = [-1f, -1f, -1f]; // seconds on each of the body's clocks, -1 when stopped
    private Vector2 _hitAt;
    private float _hit = -1f;
    private float _showLeft;
    private int _warm = 3;

    /// <summary>What happens to it, as it happens: "raise", "open", "hit", "break", "lower", "gone". For sounds,
    /// screen shake and the like.</summary>
    public event Action<string>? Beat;

    /// <summary>Anything of it on screen: the wall, or its pieces still falling.</summary>
    public bool Playing => _stage != Stage.Off;

    /// <summary>The wall is standing (it can be hit or broken).</summary>
    public bool Up => _stage == Stage.Up;

    public Barrier(Node2D sprite, BonePuppet puppet, MoveArt art)
    {
        _sprite = sprite;
        _puppet = puppet;
        _tracks = Body.Select(track => (puppet.Bone(track.Bone), track.Channel, track.Clock, track.Curve)).ToArray();
        _braced = Braced.Select(track => (puppet.Bone(track.Bone), track.Channel, track.Offset)).ToArray();

        Shader shader = new() { Code = Paint };
        _sheetPaint = new ShaderMaterial { Shader = shader };
        _shardPaint = new ShaderMaterial { Shader = shader };
        foreach (ShaderMaterial paint in new[] { _sheetPaint, _shardPaint })
        {
            paint.SetShaderParameter("radius", Radius);
            paint.SetShaderParameter("sides", (float)Sides);
        }

        _shardPaint.SetShaderParameter("shard", 1f);

        // Room for it to swing past its size as it snaps open.
        float half = Radius * 1.3f;
        _sheet = new Polygon2D
        {
            Polygon = [new Vector2(-half, -half), new Vector2(half, -half), new Vector2(half, half), new Vector2(-half, half)],
            Material = _sheetPaint
        };
        _wall.AddChild(_sheet);
        _flash = new Sprite2D
        {
            Texture = art.Soft, Visible = false,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }
        };

        _fx.AddChild(_wall);
        _fx.AddChild(_pieces);
        _fx.AddChild(_flash);
        _hitFx = new ImpactFx(_fx, art);
        _breakFx = new ImpactFx(_fx, art);
        _fx.Visible = false;
        sprite.AddChild(_fx);
        SetColours(FurnacePalette.From(FurnacePalette.FactoryGlow));
    }

    public void SetColours(FurnacePalette palette)
    {
        // No white in it: at its hottest it is the glow colour a shade lighter, never bleached.
        palette = palette with { Hot = palette.Mid.Lerp(Colors.White, 0.18f) };
        _palette = palette;
        foreach (ShaderMaterial paint in new[] { _sheetPaint, _shardPaint })
        {
            paint.SetShaderParameter("hot", palette.Hot);
            paint.SetShaderParameter("mid", palette.Mid);
            paint.SetShaderParameter("deep", palette.Deep);
        }

        _hitFx.SetColours(palette);
        _breakFx.SetColours(palette);
    }

    /// <summary>Throws the wall up briefly, then hides it on standby until it blocks or breaks.</summary>
    public void Raise()
    {
        ClearShards();
        _stage = Stage.Up;
        _since = 0f;
        _last = -1f;
        _flow = 0f;
        _hit = -1f;
        _showLeft = RaiseShow;
        _body[(int)Clock.Raised] = 0f;
        _body[(int)Clock.Broken] = -1f;
        _warm = 0;
        _fx.Visible = true;
        _fx.Modulate = Colors.White;
        _sheet.Visible = true;
        Beat?.Invoke("raise");
    }

    /// <summary>A blow the wall stops: flashes the wall back in and runs a wave across it from the impact.</summary>
    /// <param name="from">Where the blow comes from, in screen (canvas) coordinates: it lands on the wall at
    /// that height. Null lands it in the middle.</param>
    public void Hit(Vector2? from = null)
    {
        if (_stage == Stage.Broken)
        {
            return;
        }

        if (_stage != Stage.Up)
        {
            _stage = Stage.Up;
            _since = 1f;
            _last = 1f;
        }
        else if (_since < OpenTime + 0.17f)
        {
            _since = OpenTime + 0.17f;
        }

        _showLeft = HitShow;
        _fx.Visible = true;
        _fx.Modulate = Colors.White;
        _sheet.Visible = true;
        _hitAt = OnWall(from);
        _hit = 0f;
        _body[(int)Clock.Struck] = 0f;
        _hitFx.Fire(Place(0f) * _hitAt, Vector2.Left, 0.9f, 85f);
        Beat?.Invoke("hit");
    }

    /// <summary>A blow that is too much for it: flashes the wall in, cracks it, and scatters the pieces.</summary>
    /// <param name="from">As for <see cref="Hit"/>: the cracks run out from where the blow landed.</param>
    public void Break(Vector2? from = null)
    {
        if (_stage == Stage.Broken)
        {
            return;
        }

        _fx.Visible = true;
        _fx.Modulate = Colors.White;
        _showLeft = 0f;
        _hitAt = OnWall(from);
        Shatter(_hitAt);
        _stage = Stage.Broken;
        _since = 0f;
        _last = -1f;
        _hit = -1f;
        _sheet.Visible = false;
        _flash.Visible = false;
        _body[(int)Clock.Broken] = 0f;
        _body[(int)Clock.Struck] = -1f;
        _breakFx.Fire(Place(0f) * _hitAt, Vector2.Right, 1.5f, 120f);
        Beat?.Invoke("break");
    }

    /// <summary>Takes the wall down quietly: it has done its work.</summary>
    public void Lower()
    {
        if (_stage != Stage.Up)
        {
            return;
        }

        if (_showLeft <= 0f)
        {
            Finish();
            return;
        }

        _stage = Stage.Lowering;
        _since = 0f;
        _last = -1f;
        Beat?.Invoke("lower");
    }

    /// <summary>Gone at once, with nothing to see.</summary>
    public void Stop()
    {
        ClearShards();
        _stage = Stage.Off;
        _fx.Visible = false;
        _flash.Visible = false;
        _hitFx.Hide();
        _breakFx.Hide();
        _hit = -1f;
        _showLeft = 0f;
        _held = 0f;
        Array.Fill(_body, -1f);
        Unlean();
    }

    public void Pose(float delta)
    {
        _delta = delta;
        if (_stage == Stage.Off)
        {
            WarmUp();
        }
        else
        {
            _last = _since;
            _since += delta;
            _clock += delta;
        }

        // The body goes by its own clocks: it is still staggering when the last piece has gone.
        bool moving = false;
        for (int i = 0; i < _body.Length; i++)
        {
            if (_body[i] < 0f)
            {
                continue;
            }

            _body[i] += delta;
            if (_body[i] > BodyLength)
            {
                _body[i] = -1f;
            }
            else
            {
                moving = true;
            }
        }

        _held = Mathf.MoveToward(_held, _stage == Stage.Up && _showLeft > 0f && _since > OpenTime ? 1f : 0f, delta * 4f);
        if (!moving && _held <= 0f)
        {
            Unlean();
            return;
        }

        _lean.Clear();
        foreach ((int bone, BonePuppet.Channel channel, Clock clock, MoveCurve curve) in _tracks)
        {
            float time = _body[(int)clock];
            if (time >= 0f)
            {
                _lean[(bone, channel)] = _lean.GetValueOrDefault((bone, channel)) + curve.At(time);
            }
        }

        foreach ((int bone, BonePuppet.Channel channel, float offset) in _braced)
        {
            _lean[(bone, channel)] = _lean.GetValueOrDefault((bone, channel)) + offset * _held;
        }

        Unlean(false);
        foreach (((int bone, BonePuppet.Channel channel), float offset) in _lean)
        {
            _puppet.Lean(bone, channel, offset);
        }

        _leaning = true;
    }

    public void Draw()
    {
        if (_stage == Stage.Off)
        {
            return;
        }

        _hitFx.Update(_delta);
        _breakFx.Update(_delta);
        switch (_stage)
        {
            case Stage.Up:
                DrawWall();
                break;
            case Stage.Lowering:
            {
                float gone = _since / FadeTime;
                if (gone >= 1f)
                {
                    Finish();
                    return;
                }

                _flow += _delta * 2.5f;
                Show(1f + 0.12f * gone, (1f - gone) * (1f - gone), 0f);
                break;
            }
            case Stage.Broken:
                DrawShards();
                break;
        }
    }

    private void DrawWall()
    {
        float open = _since - OpenFrom;
        if (Crossed(OpenTime))
        {
            Beat?.Invoke("open");
        }

        // A point of light, and the wall springs out of it; the first rings leave in a rush.
        float settled = Mathf.Clamp(open / 0.6f, 0f, 1f);
        _flow += _delta * Mathf.Lerp(5.5f, 0.9f, settled);
        float grow = open <= 0f ? 0f : MoveCurve.Shape(open / 0.17f, Ease.Back);
        float power = open <= 0f ? 0f : 1f + 1.3f * Mathf.Max(0f, 1f - open / 0.4f) + 0.08f * Mathf.Sin(_clock * 2.2f);

        float kick = 0f;
        if (_hit >= 0f)
        {
            // It gives under the blow and springs back.
            power += 1.3f * Mathf.Exp(-_hit * 6f);
            kick = 150f * Mathf.Exp(-_hit * 10f) * Mathf.Cos(_hit * 38f);
            _sheetPaint.SetShaderParameter(HitName, new Vector3(_hitAt.X, _hitAt.Y, _hit));
            _sheetPaint.SetShaderParameter(HitPowerName, Mathf.Exp(-_hit * 2.6f));
            _hit += _delta;
            if (_hit > 0.8f)
            {
                _hit = -1f;
            }
        }

        if (_hit < 0f)
        {
            _sheetPaint.SetShaderParameter(HitName, new Vector3(0f, 0f, -1f));
        }

        if (_showLeft > 0f)
        {
            _showLeft = Mathf.Max(0f, _showLeft - _delta);
            float fade = Mathf.Clamp(_showLeft / HideFade, 0f, 1f);
            _sheet.Visible = _showLeft > 0f;
            Show(grow, power * fade * fade, kick);
        }
        else
        {
            _sheet.Visible = false;
        }

        float lit = (_since - 0.1f) / 0.24f;
        _flash.Visible = lit is > 0f and < 1f;
        if (_flash.Visible)
        {
            float spread = MoveCurve.Shape(lit, Ease.Out);
            _flash.Position = Centre;
            _flash.Scale = new Vector2(Squash * 1.6f, 1f) * Mathf.Lerp(3f, 26f, spread);
            _flash.Modulate = new Color(_palette.Hot, 0.9f * (1f - lit * lit));
        }
    }

    private void Show(float grow, float power, float kick)
    {
        _wall.Transform = Place(kick);
        _sheetPaint.SetShaderParameter(GrowName, grow);
        _sheetPaint.SetShaderParameter(PowerName, power);
        _sheetPaint.SetShaderParameter(FlowName, _flow);
        _sheetPaint.SetShaderParameter(ClockName, _clock);
    }

    /// <summary>From the wall's own flat space to the sprite's: squeezed, because it is seen from the side.</summary>
    private static Transform2D Place(float kick) =>
        new(new Vector2(Squash, 0f), new Vector2(0f, 1f), Centre + new Vector2(kick, 0f));

    private Vector2 OnWall(Vector2? from)
    {
        if (from is not { } point)
        {
            return new Vector2(0f, 80f);
        }

        float height = (_sprite.GetGlobalTransform().AffineInverse() * point).Y - Centre.Y;
        return new Vector2(0f, Mathf.Clamp(height, -Radius * 0.55f, Radius * 0.55f));
    }

    // ---- Breaking ----------------------------------------------------------------------------------

    /// <summary>Cuts the wall up along cracks running out from one point, like a pane hit by a stone: spokes,
    /// and rings of cracks across them, none of it regular.</summary>
    private void Shatter(Vector2 at)
    {
        ClearShards();
        _random.Randomize();
        // The pieces keep the picture the wall had at the moment it broke.
        _shardPaint.SetShaderParameter(GrowName, 1f);
        _shardPaint.SetShaderParameter(FlowName, _flow);
        _shardPaint.SetShaderParameter(ClockName, _clock);
        _shardPaint.SetShaderParameter(HitName, new Vector3(0f, 0f, -1f));

        const int spokes = 13;
        float[] rings = [0f, 230f, 540f, 950f, 1450f, 2050f, 2800f, 3900f];
        float first = _random.Randf() * Mathf.Tau;
        Vector2[,] web = new Vector2[rings.Length, spokes];
        for (int ring = 0; ring < rings.Length; ring++)
        {
            for (int spoke = 0; spoke < spokes; spoke++)
            {
                float angle = first + (spoke + _random.RandfRange(-0.27f, 0.27f)) * Mathf.Tau / spokes;
                web[ring, spoke] = at + Vector2.Right.Rotated(angle) * rings[ring] * _random.RandfRange(0.82f, 1.18f);
            }
        }

        for (int spoke = 0; spoke < spokes; spoke++)
        {
            int next = (spoke + 1) % spokes;
            for (int ring = 0; ring < rings.Length - 1; ring++)
            {
                Vector2 a = web[ring, spoke];
                Vector2 b = web[ring + 1, spoke];
                Vector2 c = web[ring + 1, next];
                Vector2 d = web[ring, next];
                if (ring == 0)
                {
                    AddShard(at, at, b, c);
                }
                else if (ring >= 2 && _random.Randf() < 0.8f)
                {
                    // The big outer pieces break across once more.
                    if (_random.Randf() < 0.5f)
                    {
                        AddShard(at, a, b, c);
                        AddShard(at, a, c, d);
                    }
                    else
                    {
                        AddShard(at, a, b, d);
                        AddShard(at, b, c, d);
                    }
                }
                else
                {
                    AddShard(at, a, b, c, d);
                }
            }
        }
    }

    private void AddShard(Vector2 crack, params Vector2[] corners)
    {
        Vector2 middle = Vector2.Zero;
        bool any = false;
        foreach (Vector2 corner in corners)
        {
            middle += corner / corners.Length;
            any |= Out(corner) < Radius;
        }

        if (!any && Out(middle) >= Radius)
        {
            return; // wholly off the wall
        }

        Polygon2D node = new() { Polygon = corners, Material = _shardPaint };
        _pieces.AddChild(node);

        // Blown out from the crack and away from whoever struck it (the rig faces left, so that is to the
        // right); the pieces nearest the blow go first and fastest.
        Vector2 way = middle - crack;
        float far = way.Length();
        way = far > 1f ? way / far : Vector2.Up;
        float near = 1f - Mathf.Clamp(far / 2600f, 0f, 1f);
        float burst = Mathf.Lerp(2200f, 6500f, near) * _random.RandfRange(0.6f, 1.3f);
        _shards.Add(new Shard
        {
            Node = node,
            Middle = middle,
            Speed = new Vector2(way.X * burst * 0.5f + Mathf.Lerp(1200f, 5200f, near) * _random.RandfRange(0.5f, 1.3f),
                way.Y * burst - _random.RandfRange(0f, 900f)),
            Spin = _random.RandfRange(2.5f, 9f) * (_random.Randf() < 0.5f ? -1f : 1f),
            Flip = _random.RandfRange(5f, 15f),
            Delay = far / 30000f,
            Life = _random.RandfRange(0.42f, 0.85f)
        });
    }

    private void DrawShards()
    {
        if (Crossed(CrackHold))
        {
            Beat?.Invoke("burst");
        }

        float flying = _since - CrackHold;
        // White hot as it cracks, cooling as it scatters.
        _shardPaint.SetShaderParameter(PowerName, flying < 0f ? 2.6f : 1f + 1.4f * Mathf.Max(0f, 1f - flying / 0.25f));
        Transform2D wall = Place(0f);
        bool any = false;
        foreach (Shard shard in _shards)
        {
            float age = flying - shard.Delay;
            if (age >= shard.Life)
            {
                shard.Node.Visible = false;
                continue;
            }

            any = true;
            if (age <= 0f)
            {
                // Cracked through: every piece a little smaller than its hole.
                shard.Node.Transform = wall * new Transform2D(0f, shard.Middle)
                                            * new Transform2D(0f, Vector2.One * 0.93f, 0f, Vector2.Zero)
                                            * new Transform2D(0f, -shard.Middle);
                continue;
            }

            // Thrown, slowed by the air, pulled down; turning, and tumbling so that it shows its face.
            const float drag = 2.6f;
            Vector2 moved = shard.Speed * ((1f - Mathf.Exp(-drag * age)) / drag) + new Vector2(0f, 3200f * age * age);
            float face = Mathf.Lerp(Squash, 0.85f, Mathf.Clamp(age / 0.22f, 0f, 1f)) * Mathf.Cos(shard.Flip * age);
            float shrink = 0.93f * (1f - 0.35f * age / shard.Life);
            shard.Node.Transform = new Transform2D(0f, wall * shard.Middle + moved)
                                   * new Transform2D(new Vector2(face, 0f), new Vector2(0f, 1f), Vector2.Zero)
                                   * new Transform2D(shard.Spin * age, Vector2.One * shrink, 0f, Vector2.Zero)
                                   * new Transform2D(0f, -shard.Middle);
            float left = 1f - age / shard.Life;
            shard.Node.Color = new Color(1f, 1f, 1f, Mathf.Clamp(left / 0.5f, 0f, 1f));
        }

        if (!any)
        {
            Finish();
        }
    }

    private void Finish()
    {
        ClearShards();
        _stage = Stage.Off;
        _fx.Visible = false;
        _flash.Visible = false;
        Beat?.Invoke("gone");
    }

    private void ClearShards()
    {
        foreach (Shard shard in _shards)
        {
            shard.Node.QueueFree();
        }

        _shards.Clear();
    }

    /// <summary>The same sum as the shader's <c>poly</c>.</summary>
    private static float Out(Vector2 point)
    {
        float side = Mathf.Tau / Sides;
        float angle = Mathf.PosMod(point.Angle() + side * 0.5f, side) - side * 0.5f;
        return point.Length() * Mathf.Cos(angle);
    }

    private void Unlean(bool done = true)
    {
        if (!_leaning)
        {
            return;
        }

        foreach ((int bone, BonePuppet.Channel channel, Clock _, MoveCurve _) in _tracks)
        {
            _puppet.Lean(bone, channel, 0f);
        }

        foreach ((int bone, BonePuppet.Channel channel, float _) in _braced)
        {
            _puppet.Lean(bone, channel, 0f);
        }

        _leaning = !done;
    }

    /// <summary>The first few frames of the sprite's life: the wall is drawn once, all but invisible, so that
    /// its paint is not mixed in the middle of a fight.</summary>
    private void WarmUp()
    {
        if (_warm <= 0)
        {
            return;
        }

        _warm--;
        _fx.Visible = _warm > 0;
        _fx.Modulate = new Color(1f, 1f, 1f, 0.01f);
        Show(1f, 0.05f, 0f);
    }

    private bool Crossed(float moment) => _last < moment && _since >= moment;
}
