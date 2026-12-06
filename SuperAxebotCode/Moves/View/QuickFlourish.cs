using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// Two small things for cards that have no move of their own (the rest of them just get the rig's own buff
/// motion, the axe and the hammer struck together twice: see <c>AxebotMoveCmd.Buff</c>). Nothing waits for
/// either, and either gives way to any real move.
/// <list type="bullet">
/// <item><see cref="Kind.Vent"/> (리미터 해제): the Axebot clenches and goes red hot, then lets it out: steam
/// shoots up out of its head and both shoulders like a whistle blowing, its body glowing red and the air
/// round it wavering with the heat, a second or so.</item>
/// <item><see cref="Kind.Blast"/> (동료 폭파): it braces, and something goes up somewhere else (the companion).</item>
/// </list>
/// The blast is the furnace's (<see cref="FurnaceBlast"/>), and the steam is made of the same lumps as its
/// fire; the red is the body paint's own <c>heat</c> (<c>AxebotPaint</c>).
/// </summary>
public sealed class QuickFlourish : IAxebotMove
{
    public enum Kind
    {
        Vent,
        Blast
    }

    /// <summary>Seconds until the Axebot is back in its idle stance after <see cref="Kind.Vent"/>.</summary>
    public const float VentLength = 1.1f;

    private const float VentFor = 1.5f; // how long the last of the steam is given to wear away

    /// <summary>Seconds until the Axebot is back in its idle stance after <see cref="Kind.Blast"/>.</summary>
    public const float BraceLength = 0.42f;

    private const float Blow = 0.22f; // the steam is let out
    private const float Shut = 0.82f; // ...and cut off
    private const float Pop = 0.1f; // the blast is set off
    private const float Lock = 0.2f; // the brace is deepest
    private const float BlastFor = 1.3f; // how long the blast is kept going after it is set off

    // What reads the screen and gives it back shaken sideways in bands that run upward: hot air.
    private const string HazeShader = """
        shader_type canvas_item;
        uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear;
        uniform float power = 0.0;
        uniform float reach = 6.0;

        void fragment() {
            vec2 off = UV - vec2(0.5);
            float mask = (1.0 - smoothstep(0.22, 0.5, length(off))) * power;
            float wave = sin(UV.y * 34.0 + TIME * 17.0) * 0.6 + sin(UV.y * 67.0 + TIME * 26.0 + UV.x * 9.0) * 0.4;
            vec2 shift = vec2(wave * reach, sin(UV.x * 29.0 + TIME * 12.0) * reach * 0.3) * mask * SCREEN_PIXEL_SIZE;
            COLOR = vec4(texture(screen, SCREEN_UV + shift).rgb, 1.0);
        }
        """;

    private static readonly StringName NormalMaterial = "normal_material";
    private static readonly StringName Heat = "heat";
    private static readonly StringName Power = "power";
    private static readonly StringName ReachName = "reach";
    private static readonly Color Ember = new(1f, 0.42f, 0.1f);
    private static readonly Color EmberHot = new(1f, 0.68f, 0.26f);

    // Offsets from the idle loop.
    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] VentBody =
    [
        ("cog", BonePuppet.Channel.Y, new MoveCurve(
            new Key(0f, 0f), new Key(0.12f, -120f, Ease.Out), new Key(Blow, -140f), new Key(Blow + 0.1f, 60f, Ease.Back), new Key(Shut, 30f),
            new Key(VentLength, 0f))),
        ("body", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.12f, 7f, Ease.Out), new Key(Blow, 8f), new Key(Blow + 0.1f, -10f, Ease.Out), new Key(Shut, -7f),
            new Key(VentLength, 0f))),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.12f, 9f, Ease.Out), new Key(Blow, 10f), new Key(Blow + 0.1f, -18f, Ease.Back), new Key(Shut, -14f),
            new Key(VentLength, 0f))),
        ("arm_upper_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.12f, 16f, Ease.Out), new Key(Blow, 18f), new Key(Blow + 0.1f, -34f, Ease.Back), new Key(Shut, -26f),
            new Key(VentLength, 0f))),
        ("arm_upper_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.12f, 18f, Ease.Out), new Key(Blow, 20f), new Key(Blow + 0.1f, -30f, Ease.Back), new Key(Shut, -22f),
            new Key(VentLength, 0f)))
    ];

    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] BraceBody =
    [
        ("cog", BonePuppet.Channel.Y, new MoveCurve(new Key(0f, 0f), new Key(0.1f, 30f, Ease.Out), new Key(Lock, -120f, Ease.In), new Key(Lock + 0.07f, -95f), new Key(BraceLength, 0f))),
        ("body", BonePuppet.Channel.Rotation, new MoveCurve(new Key(0f, 0f), new Key(Lock, 6f, Ease.In), new Key(BraceLength, 0f))),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(new Key(0f, 0f), new Key(0.1f, -6f, Ease.Out), new Key(Lock, 8f, Ease.In), new Key(BraceLength, 0f))),
        ("arm_upper_l", BonePuppet.Channel.Rotation, new MoveCurve(new Key(0f, 0f), new Key(0.1f, -18f, Ease.Out), new Key(Lock, 16f, Ease.In), new Key(BraceLength, 0f))),
        ("arm_upper_r", BonePuppet.Channel.Rotation, new MoveCurve(new Key(0f, 0f), new Key(0.1f, -16f, Ease.Out), new Key(Lock, 20f, Ease.In), new Key(BraceLength, 0f)))
    ];

    /// <summary>How red hot the body is.</summary>
    private static readonly MoveCurve Glow = new(
        new Key(0.02f, 0f), new Key(Blow, 0.85f, Ease.In), new Key(Blow + 0.08f, 1f), new Key(Shut - 0.1f, 0.9f), new Key(VentLength - 0.04f, 0f));

    /// <summary>How hard the steam blows: 0 none, 1 full.</summary>
    private static readonly MoveCurve Steam = new(
        new Key(Blow, 0f), new Key(Blow + 0.07f, 1.15f, Ease.Out), new Key(Blow + 0.16f, 1f), new Key(Shut - 0.08f, 0.95f), new Key(Shut, 0f, Ease.In));

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly (int Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] _vent;
    private readonly (int Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] _brace;
    private readonly int _cog;
    private readonly int _torso;
    private readonly int _headBone;
    private readonly int _armL;
    private readonly int _armR;
    private readonly Node2D _on = new() { Visible = false };
    private readonly BackBufferCopy _hazeCopy = new() { CopyMode = BackBufferCopy.CopyModeEnum.Viewport, Visible = false };
    private readonly ColorRect _haze = new() { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
    private readonly ShaderMaterial _hazePaint = new() { Shader = new Shader { Code = HazeShader } };
    private readonly ShapeBatch _shapes = new();
    private readonly FurnaceBlast _blast;
    private readonly List<ShaderMaterial> _paints = [];
    private readonly Node2D _steam = new();
    private readonly Jet[] _jets;

    private Kind _kind;
    private Vector2? _where;
    private float _time = -1f;
    private float _last;
    private float _delta;
    private float _unit = 0.15f;
    private bool _gone;
    private bool _still;

    /// <summary>"blow" (the steam is let out), "shut" (it is cut off), "blast".</summary>
    public event Action<string>? Beat;

    public bool Playing => _time >= 0f;

    public QuickFlourish(Node2D sprite, BonePuppet puppet, MoveArt art)
    {
        _sprite = sprite;
        _puppet = puppet;
        _vent = VentBody.Select(row => (puppet.Bone(row.Bone), row.Channel, row.Curve)).ToArray();
        _brace = BraceBody.Select(row => (puppet.Bone(row.Bone), row.Channel, row.Curve)).ToArray();
        _cog = puppet.Bone("cog");
        _torso = puppet.Bone("body");
        _headBone = puppet.Bone("head");
        _armL = puppet.Bone("arm_upper_l");
        _armR = puppet.Bone("arm_upper_r");
        _on.Connect(CanvasItem.SignalName.Draw, Callable.From(() => _shapes.Flush(_on)));
        _haze.Material = _hazePaint;
        // What reads the screen needs a copy of it made just before.
        _on.AddChild(_hazeCopy);
        _on.AddChild(_haze);
        ShaderMaterial lump = new() { Shader = new Shader { Code = FurnaceBlast.FirePaint } };
        lump.SetShaderParameter("grain", art.Noise);
        _jets = [MakeJet(art, lump), MakeJet(art, lump), MakeJet(art, lump)];
        foreach (Jet jet in _jets)
        {
            _steam.AddChild(jet.Holder);
        }

        _on.AddChild(_steam);
        _blast = new FurnaceBlast(art) { Glare = 0.08f };
        _on.AddChild(_blast.Root);
    }

    public void SetColours(FurnacePalette palette) => _blast.SetColours(palette);

    /// <summary>Starts it from the top.</summary>
    /// <param name="where">For <see cref="Kind.Blast"/>: where it goes up, on the screen.</param>
    /// <param name="layer">What to draw on: something in front of everybody. The sprite's own parent if none.</param>
    public void Start(Kind kind, Vector2? where = null, Node? layer = null)
    {
        Stop();
        if (!GodotObject.IsInstanceValid(_on) || (layer ?? _sprite.GetParent()) is not { } parent)
        {
            return;
        }

        if (_on.GetParent() != parent)
        {
            _on.GetParent()?.RemoveChild(_on);
            parent.AddChild(_on);
        }

        parent.MoveChild(_on, -1);
        _on.GlobalTransform = Transform2D.Identity;
        _on.Visible = true;
        _unit = _sprite.GetGlobalTransform().Y.Length();
        _kind = kind;
        _where = where;
        _gone = false;
        _still = false;
        _steam.Visible = kind == Kind.Vent;
        _steam.Scale = Vector2.One * _unit;
        foreach (Jet jet in _jets)
        {
            jet.Clear();
        }

        if (kind == Kind.Vent)
        {
            FindPaints(_sprite);
        }

        _time = 0f;
        _last = -0.001f;
    }

    public void Stop()
    {
        if (!Playing)
        {
            return;
        }

        _time = -1f;
        _puppet.Clear();
        SetHeat(0f);
        _paints.Clear();
        if (GodotObject.IsInstanceValid(_on))
        {
            _on.Visible = false;
            _hazeCopy.Visible = false;
            _haze.Visible = false;
            _steam.Visible = false;
            foreach (Jet jet in _jets)
            {
                jet.Blow(false);
            }

            _blast.Hide();
        }
    }

    private void FindPaints(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if ((child.IsClass("SpineSlotNode") || child.IsClass("SpineSprite"))
                && child.Get(NormalMaterial).AsGodotObject() is ShaderMaterial paint && !_paints.Contains(paint))
            {
                _paints.Add(paint);
            }

            FindPaints(child);
        }
    }

    private void SetHeat(float heat)
    {
        foreach (ShaderMaterial paint in _paints)
        {
            if (GodotObject.IsInstanceValid(paint))
            {
                paint.SetShaderParameter(Heat, heat);
            }
        }
    }

    private bool Crossed(float moment) => _last < moment && _time >= moment;

    public void Pose(float delta)
    {
        if (!Playing)
        {
            return;
        }

        _delta = delta;
        _last = _time;
        _time += delta;
        float t = _time;
        if (_kind == Kind.Vent)
        {
            if (t >= VentFor)
            {
                Stop();
                return;
            }

            if (t >= VentLength)
            {
                // Only the last of the steam is left: the body is let go, once.
                if (!_still)
                {
                    _still = true;
                    _puppet.Clear();
                    SetHeat(0f);
                }

                return;
            }

            foreach ((int bone, BonePuppet.Channel channel, MoveCurve curve) in _vent)
            {
                _puppet.Set(bone, channel, curve.At(t));
            }

            // Straining as it heats, rattling as it blows.
            float strain = MoveKit.Window(t, 0.04f, Blow, 0.08f, 0.02f) * 0.6f + Mathf.Clamp(Steam.At(t), 0f, 1f);
            _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 97f) * 16f * strain);
            _puppet.Add(_cog, BonePuppet.Channel.Y, Mathf.Sin(t * 83f + 1f) * 11f * strain);
            _puppet.Add(_torso, BonePuppet.Channel.Rotation, Mathf.Sin(t * 71f) * 1.8f * strain);
            _puppet.Add(_headBone, BonePuppet.Channel.Rotation, Mathf.Sin(t * 61f + 2f) * 3.5f * strain);
            SetHeat(Mathf.Clamp(Glow.At(t), 0f, 1f));
            if (Crossed(Blow))
            {
                Beat?.Invoke("blow");
            }

            if (Crossed(Shut))
            {
                Beat?.Invoke("shut");
            }

            return;
        }

        if (t >= (_where != null ? BlastFor : BraceLength))
        {
            Stop();
            return;
        }

        if (t >= BraceLength)
        {
            // Only the blast is left: the body is let go, once.
            if (!_still)
            {
                _still = true;
                _puppet.Clear();
            }

            return;
        }

        foreach ((int bone, BonePuppet.Channel channel, MoveCurve curve) in _brace)
        {
            _puppet.Set(bone, channel, curve.At(t));
        }
    }

    public void Draw()
    {
        if (!Playing || !GodotObject.IsInstanceValid(_on))
        {
            return;
        }

        float t = _time;
        float u = _unit;
        Transform2D sprite = _sprite.GetGlobalTransform();
        if (_kind == Kind.Blast)
        {
            if (!_gone && t >= Pop && _where is { } at)
            {
                _gone = true;
                _blast.Go(at, u * 0.9f);
                Beat?.Invoke("blast");
            }

            _blast.Update(_delta);
            _on.QueueRedraw();
            return;
        }

        Vector2 belly = sprite * _puppet.Where(_torso);
        float glow = t < VentLength ? Mathf.Clamp(Glow.At(t), 0f, 1f) : 0f;

        // ---- The air round it wavers ----------------------------------------------------------------------
        bool hot = glow > 0.02f;
        _hazeCopy.Visible = hot;
        _haze.Visible = hot;
        if (hot)
        {
            Vector2 size = new Vector2(3600f, 4400f) * u;
            _haze.Position = belly + new Vector2(-0.5f * size.X, -0.62f * size.Y);
            _haze.Size = size;
            _hazePaint.SetShaderParameter(Power, glow);
            _hazePaint.SetShaderParameter(ReachName, 46f * u);
        }

        // ---- Sparks off the hot iron ----------------------------------------------------------------------
        for (int i = 0; i < 9; i++)
        {
            float life = (t - 0.06f - 0.07f * i) / (0.34f + 0.2f * Hash(i, 3));
            life -= Mathf.Floor(life / 1.6f) * 1.6f; // each goes up twice
            if (life is <= 0f or >= 1f || glow <= 0.05f)
            {
                continue;
            }

            Vector2 from = belly + new Vector2((Hash(i, 5) - 0.5f) * 1500f, (Hash(i, 7) - 0.6f) * 1100f) * u;
            Vector2 where = from + new Vector2(Mathf.Sin(life * 7f + i) * 70f, -(500f + 900f * Hash(i, 9)) * life) * u;
            float big = (34f + 30f * Hash(i, 11)) * u * Mathf.Sin(Mathf.Pi * life) * glow;
            _shapes.Quad(where - new Vector2(0f, big * 2.4f), where - new Vector2(big * 0.7f, 0f), where + new Vector2(0f, big * 2.4f),
                where + new Vector2(big * 0.7f, 0f), i % 3 == 0 ? EmberHot : Ember);
        }

        // ---- Steam ----------------------------------------------------------------------------------------
        if (t >= Blow && t < VentLength)
        {
            // The mouths ride the body, in the steam's own units (the rig's).
            Vector2 crown = (sprite * _puppet.Where(_headBone)) / u + new Vector2(0f, -330f);
            Vector2 near = (sprite * _puppet.Where(_armR)) / u + new Vector2(0f, -150f);
            Vector2 far = (sprite * _puppet.Where(_armL)) / u + new Vector2(0f, -150f);
            float lean = near.X >= far.X ? 1f : -1f;
            _jets[0].Put(crown, 0f, 1f);
            _jets[1].Put(near, lean * 0.45f, 0.68f);
            _jets[2].Put(far, -lean * 0.45f, 0.68f);
        }

        bool blowing = t >= Blow && t < Shut;
        foreach (Jet jet in _jets)
        {
            jet.Blow(blowing);
        }

        _on.QueueRedraw();
    }

    /// <summary>One jet of steam, shooting along its holder's up: lumps of it thrown out fast and thin, slowing
    /// and swelling into a billow, wearing away to nothing (the blast's own paint: <see cref="FurnaceBlast"/>);
    /// a darker coat behind a lighter one, and streaks of the pressure at the mouth.</summary>
    private static Jet MakeJet(MoveArt art, Material paint)
    {
        Node2D holder = new();
        CpuParticles2D back = new()
        {
            Material = paint, Texture = art.Lump, Emitting = false, Amount = 60, Lifetime = 0.66f, LocalCoords = true,
            Position = new Vector2(90f, 40f), Direction = Vector2.Up, Spread = 13f, Gravity = new Vector2(0f, -2200f),
            InitialVelocityMin = 6000f, InitialVelocityMax = 11000f, DampingMin = 22000f, DampingMax = 30000f,
            TangentialAccelMin = -3500f, TangentialAccelMax = 3500f,
            AngleMin = 0f, AngleMax = 360f, AngularVelocityMin = -120f, AngularVelocityMax = 120f,
            ScaleAmountMin = 10f, ScaleAmountMax = 18f,
            ScaleAmountCurve = MoveKit.Shape((0f, 0.22f), (0.2f, 0.6f), (0.6f, 1f), (1f, 1.15f)),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.14f, 0.62f, 1f],
                Colors = [new Color(0.8f, 0.5f, 0.42f), new Color(0.62f, 0.59f, 0.64f), new Color(0.52f, 0.5f, 0.57f, 0.92f), new Color(0.44f, 0.42f, 0.5f, 0f)]
            }
        };
        CpuParticles2D front = new()
        {
            Material = paint, Texture = art.Lump, Emitting = false, Amount = 64, Lifetime = 0.56f, LocalCoords = true,
            Direction = Vector2.Up, Spread = 10f, Gravity = new Vector2(0f, -2200f),
            InitialVelocityMin = 6500f, InitialVelocityMax = 11500f, DampingMin = 24000f, DampingMax = 32000f,
            TangentialAccelMin = -3000f, TangentialAccelMax = 3000f,
            AngleMin = 0f, AngleMax = 360f, AngularVelocityMin = -150f, AngularVelocityMax = 150f,
            ScaleAmountMin = 7f, ScaleAmountMax = 13f,
            ScaleAmountCurve = MoveKit.Shape((0f, 0.22f), (0.2f, 0.6f), (0.6f, 1f), (1f, 1.1f)),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.12f, 0.6f, 1f],
                Colors = [new Color(1f, 0.8f, 0.66f), new Color(0.95f, 0.93f, 0.91f), new Color(0.88f, 0.87f, 0.89f, 0.92f), new Color(0.82f, 0.82f, 0.86f, 0f)]
            }
        };
        CpuParticles2D lines = new()
        {
            Texture = art.Streak, ParticleFlagAlignY = true, Emitting = false, Amount = 12, Lifetime = 0.2f, LocalCoords = true,
            Direction = Vector2.Up, Spread = 5f, Gravity = Vector2.Zero,
            InitialVelocityMin = 14000f, InitialVelocityMax = 22000f, DampingMin = 20000f, DampingMax = 20000f,
            ScaleAmountMin = 2.5f, ScaleAmountMax = 5f, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (1f, 0.2f)),
            ColorRamp = new Gradient { Offsets = [0f, 1f], Colors = [new Color(1f, 0.97f, 0.94f, 0.85f), new Color(1f, 0.97f, 0.94f, 0f)] }
        };
        holder.AddChild(back);
        holder.AddChild(front);
        holder.AddChild(lines);
        return new Jet(holder, [back, front, lines]);
    }

    private readonly record struct Jet(Node2D Holder, CpuParticles2D[] Parts)
    {
        /// <summary>Where its mouth is and which way it shoots (0 straight up), in the steam's own units.</summary>
        public void Put(Vector2 at, float lean, float size)
        {
            Holder.Position = at;
            Holder.Rotation = lean;
            Holder.Scale = Vector2.One * size;
        }

        public void Blow(bool on)
        {
            foreach (CpuParticles2D part in Parts)
            {
                part.Emitting = on;
            }
        }

        public void Clear()
        {
            foreach (CpuParticles2D part in Parts)
            {
                part.Emitting = false;
                part.Restart();
                part.Emitting = false;
            }
        }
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
}
