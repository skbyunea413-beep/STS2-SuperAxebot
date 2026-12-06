using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>The colours of the ink the Axebot took from 벤텀: black with a little violet in it, lit pale
/// yellow-green where it shines, as that boss is painted.</summary>
public static class InkColours
{
    public static readonly Color Black = new(0.035f, 0.03f, 0.055f);
    public static readonly Color Body = new(0.085f, 0.07f, 0.13f);
    public static readonly Color Edge = new(0.015f, 0.012f, 0.03f);
    public static readonly Color Sheen = new(0.84f, 0.86f, 0.62f);
    public static readonly Color Violet = new(0.45f, 0.31f, 0.68f);

    /// <summary>What the furnace burns with while it is full of ink.</summary>
    public static readonly FurnacePalette Furnace = new(
        new Color(0.74f, 0.62f, 0.96f), Violet, new Color(0.17f, 0.1f, 0.3f), Edge);

    /// <summary>What it leaves on things.</summary>
    public static readonly BlotLook Blot = new(Black, Body, Sheen, Violet);

    /// <summary>A drop of it in flight: it stays black and is gone at the end.</summary>
    public static Gradient Flying() => new()
    {
        Offsets = [0f, 0.5f, 0.9f, 1f],
        Colors = [Body, Black, Black, new Color(Black, 0f)]
    };
}

/// <summary>The colours of a blot: its two tones, the shine on its rim and the small lights in it.</summary>
public readonly record struct BlotLook(Color Dark, Color Body, Color Sheen, Color Fleck);

/// <summary>
/// Splashes of ink (or of whatever else the furnace is full of): where the gush lands it bursts out, spiked
/// all round, with drops flung clear, and is gone again at once, breaking up as it goes. Nothing is left
/// clinging to what was hit. Each is one flat picture painted by a shader. Put <see cref="Root"/> where they
/// should be layered; places and sizes are in its coordinates.
/// </summary>
public sealed class InkBlots
{
    private const string BlotPaint = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform vec4 ink : source_color = vec4(0.0, 0.0, 0.0, 1.0);
        uniform vec4 body : source_color = vec4(0.1, 0.1, 0.1, 1.0);
        uniform vec4 sheen : source_color = vec4(1.0);
        uniform vec4 fleck : source_color = vec4(0.5, 0.3, 0.7, 1.0);
        uniform float seed = 0.0;
        // 0..1: how far it has burst out; how far the ink has run down out of it; how much is eaten away.
        uniform float grown = 1.0;
        uniform float run = 0.0;
        uniform float gone = 0.0;
        // 1 = lying on the floor: nothing runs out of it.
        uniform float lying = 0.0;

        void fragment() {
            // The picture is two blots wide and three tall: the blot in its top two thirds, room below to run.
            vec2 p = vec2(UV.x * 2.0 - 1.0, UV.y * 3.0 - 1.0);
            float far = length(p);
            float turn = atan(p.y, p.x) / 6.2832 + 0.5;
            // Spikes thrown out all round, long ones and short ones.
            float a = texture(TEXTURE, vec2(turn + seed, seed * 0.61)).r;
            float b = texture(TEXTURE, vec2(turn * 2.0 + seed * 1.7, 0.37 + seed)).r;
            float reach = (0.4 + 0.26 * a + 0.34 * smoothstep(0.5, 0.74, b)) * grown;
            float blot = smoothstep(reach, reach - 0.025, far);
            // Drops flung clear of it.
            float drops = smoothstep(0.74, 0.77, texture(TEXTURE, p * 0.6 + vec2(seed * 3.1, seed)).r)
                * step(far, grown * 0.97) * step(reach, far);
            // Some columns let the ink down: longer in the middle of each, so every run ends round.
            float lets = smoothstep(0.55, 0.68, texture(TEXTURE, vec2(p.x * 2.6 + seed * 2.3, 0.71)).r);
            float length_ = run * (0.5 + 1.5 * texture(TEXTURE, vec2(p.x * 0.8 + seed, 0.2)).r) * sqrt(lets);
            float runs = (1.0 - lying) * step(0.001, lets) * step(abs(p.x), 0.3 * grown)
                * step(0.0, p.y) * smoothstep(0.22 + length_, 0.2 + length_, p.y);
            float shape = max(blot, max(drops, runs));

            // Two blacks, in patches; small far-off lights in it; and a wet shine along its upper left rim.
            vec3 colour = mix(ink.rgb, body.rgb, smoothstep(0.5, 0.56, texture(TEXTURE, p * 0.55 + seed).r));
            colour = mix(colour, fleck.rgb, step(0.84, texture(TEXTURE, p * 3.7 + seed * 1.3).r) * 0.45);
            float lit = smoothstep(0.78, 0.84, dot(normalize(p + vec2(1e-4)), vec2(-0.64, -0.77)))
                * smoothstep(0.015, 0.0, abs(far - 0.3 * grown) - 0.014) * blot;
            colour = mix(colour, sheen.rgb, lit * 0.6);

            float eaten = step(gone * 1.25, texture(TEXTURE, p * 0.45 + seed * 5.0).r + 0.2 * (1.0 - gone));
            COLOR = vec4(colour, shape * eaten * COLOR.a);
        }
        """;

    private static readonly StringName Seed = "seed";
    private static readonly StringName Grown = "grown";
    private static readonly StringName Run = "run";
    private static readonly StringName Gone = "gone";
    private static readonly StringName Lying = "lying";

    private const float BurstFor = 0.07f; // it is out in this long
    private const float GoesAt = 0.4f; // ...and starts to break up this far through its time

    private sealed class Blot
    {
        public required Sprite2D Node;
        public required ShaderMaterial Paint;
        public float Age = -1f;
        public float Stays;
    }

    private readonly Blot[] _blots;
    private readonly Vector2 _picture;
    private readonly RandomNumberGenerator _random = new();
    private int _next;

    public Node2D Root { get; } = new();

    /// <summary>True while any blot is still to be seen.</summary>
    public bool Any { get; private set; }

    public InkBlots(MoveArt art, int count = 18)
    {
        _random.Randomize();
        _picture = art.Noise.GetSize();
        Shader shader = new() { Code = BlotPaint };
        _blots = new Blot[count];
        for (int i = 0; i < count; i++)
        {
            ShaderMaterial paint = new() { Shader = shader };
            Sprite2D node = new()
            {
                Texture = art.Noise, TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled, Material = paint,
                // The middle of the blot at the node's own spot.
                Offset = new Vector2(0f, _picture.Y / 6f), Visible = false
            };
            Root.AddChild(node);
            _blots[i] = new Blot { Node = node, Paint = paint };
        }
    }

    /// <summary>Throws one down.</summary>
    /// <param name="at">Its middle.</param>
    /// <param name="reach">How far its longest spikes go from there.</param>
    /// <param name="look">Its colours.</param>
    /// <param name="stays">Seconds until it is all gone.</param>
    /// <param name="lying">On the floor: flat.</param>
    public void Throw(Vector2 at, float reach, BlotLook look, float stays = 0.4f, bool lying = false)
    {
        Blot blot = _blots[_next];
        _next = (_next + 1) % _blots.Length;
        blot.Age = 0f;
        blot.Stays = stays;
        blot.Node.Position = at;
        blot.Node.Rotation = lying ? 0f : _random.RandfRange(-0.7f, 0.7f);
        blot.Node.Scale = new Vector2(2f * reach / _picture.X, 3f * reach / _picture.Y) * (lying ? new Vector2(1.5f, 0.3f) : Vector2.One);
        blot.Node.Visible = true;
        blot.Paint.SetShaderParameter("ink", look.Dark);
        blot.Paint.SetShaderParameter("body", look.Body);
        blot.Paint.SetShaderParameter("sheen", look.Sheen);
        blot.Paint.SetShaderParameter("fleck", look.Fleck);
        blot.Paint.SetShaderParameter(Seed, _random.Randf() * 7f);
        // Nothing runs down out of a splash.
        blot.Paint.SetShaderParameter(Lying, 1f);
        blot.Paint.SetShaderParameter(Run, 0f);
        Pose(blot);
        Any = true;
    }

    public void Update(float delta)
    {
        if (!Any)
        {
            return;
        }

        bool any = false;
        foreach (Blot blot in _blots)
        {
            if (blot.Age < 0f)
            {
                continue;
            }

            blot.Age += delta;
            if (blot.Age >= blot.Stays)
            {
                blot.Age = -1f;
                blot.Node.Visible = false;
                continue;
            }

            any = true;
            Pose(blot);
        }

        Any = any;
    }

    /// <summary>Takes every blot away at once.</summary>
    public void Clear()
    {
        foreach (Blot blot in _blots)
        {
            blot.Age = -1f;
            blot.Node.Visible = false;
        }

        Any = false;
    }

    private static void Pose(Blot blot)
    {
        float burst = Mathf.Clamp(blot.Age / BurstFor, 0f, 1f);
        float through = Mathf.Clamp(blot.Age / blot.Stays, 0f, 1f);
        // Out fast, and still spreading a little as it breaks up and goes.
        float grown = MoveCurve.Shape(burst, Ease.Out) * (0.88f + 0.3f * through);
        blot.Paint.SetShaderParameter(Grown, grown);
        blot.Paint.SetShaderParameter(Gone, Mathf.Clamp((through - GoesAt) / (1f - GoesAt), 0f, 1f));
    }
}
