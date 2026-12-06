using Godot;
using SuperAxebot.SuperAxebotCode.Moves.View;

namespace SuperAxebot.SuperAxebotCode.Select.View;

/// <summary>
/// What a blow looks like in the select screen's show: a shockwave. A ring of bent air runs out from the
/// struck spot, everything behind it pushed out of place as it passes, its front edge lit warm; a short hot
/// flash where the tool landed; sparks drawn out into streaks; and, once the pieces go, chips of iron and a
/// puff of soot. No drawn shapes, no outlines.
/// </summary>
internal sealed class SelectImpact
{
    private static readonly Color Fire = new(0.98f, 0.5f, 0.13f);
    private static readonly Color Core = new(1f, 0.82f, 0.38f);
    private static readonly Color[] Iron = [new(0.36f, 0.13f, 0.08f), new(0.52f, 0.2f, 0.1f), new(0.24f, 0.08f, 0.06f)];

    private const string WaveShader = """
        shader_type canvas_item;

        uniform sampler2D screen : hint_screen_texture, filter_linear, repeat_disable;
        // The ring's middle and half its breadth, in shares of the way from the square's middle to its side.
        uniform float reach = 0.0;
        uniform float breadth = 0.15;
        // How far what lies under the ring is pushed outwards, in the same shares.
        uniform float push = 0.03;
        // How bright its front edge is.
        uniform float glow = 0.3;

        void fragment() {
            vec2 from = UV * 2.0 - 1.0;
            float far = length(from);
            float across = (far - reach) / breadth;
            float ring = clamp(1.0 - abs(across), 0.0, 1.0);
            ring = ring * ring * (3.0 - 2.0 * ring);
            // How much of the screen one of this square's sides covers.
            vec2 side = SCREEN_PIXEL_SIZE / vec2(dFdx(UV.x), dFdy(UV.y));
            vec2 bent = SCREEN_UV - normalize(from + vec2(1e-5)) * push * 0.5 * ring * side;
            vec3 seen = texture(screen, bent).rgb;
            // The front edge, a little ahead of the middle.
            float edge = clamp(1.0 - abs(across - 0.35) / 0.45, 0.0, 1.0);
            seen += vec3(1.0, 0.5, 0.16) * glow * edge * edge;
            COLOR = vec4(seen, smoothstep(0.0, 0.12, ring));
        }
        """;

    private const float WaveFor = 0.42f;   // the ring is out in this long
    private const float FlashFor = 0.16f;
    private const float ChipLife = 1.4f;

    private sealed class Chip
    {
        public required Polygon2D Node;
        public Vector2 Velocity;
        public float Spin;
    }

    public Node2D Root { get; } = new();

    private readonly float _size;
    private readonly float _gravity;
    private readonly RandomNumberGenerator _random = new();
    private readonly CpuParticles2D _soot;
    private readonly Node2D _chipLayer = new();
    private readonly CpuParticles2D _streaks;
    private readonly Sprite2D _flash;
    private readonly BackBufferCopy _waveCopy;
    private readonly Sprite2D _wave;
    private readonly ShaderMaterial _wavePaint;
    private readonly List<Chip> _chips = [];
    private Vector2 _way = Vector2.Right;
    private Vector2 _at;
    private float _age = -1f;
    private float _chipAge;

    /// <param name="size">How many stage units one pixel of the robot's painting is.</param>
    /// <param name="gravity">What the robot's own pieces fall with.</param>
    public SelectImpact(MoveArt art, float size, float gravity)
    {
        _size = size;
        _gravity = gravity;
        _random.Randomize();

        _soot = new CpuParticles2D
        {
            Texture = art.Soft, Amount = 9, Lifetime = 0.8f, Emitting = false, OneShot = true, Explosiveness = 0.9f,
            Spread = 50f, Gravity = new Vector2(0f, -120f * size),
            InitialVelocityMin = 300f * size, InitialVelocityMax = 1100f * size, DampingMin = 900f * size, DampingMax = 1500f * size,
            ScaleAmountMin = 3f * size, ScaleAmountMax = 5.5f * size, ScaleAmountCurve = MoveKit.Shape((0f, 0.45f), (1f, 1.4f)),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.15f, 1f],
                Colors = [new Color(0.17f, 0.08f, 0.06f, 0f), new Color(0.17f, 0.08f, 0.06f, 0.5f), new Color(0.22f, 0.12f, 0.1f, 0f)]
            }
        };
        Root.AddChild(_soot);
        Root.AddChild(_chipLayer);

        _flash = new Sprite2D
        {
            Texture = art.Soft, Visible = false,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }
        };
        Root.AddChild(_flash);

        // Sparks drawn out along their way: thick, straight, not round.
        _streaks = new CpuParticles2D
        {
            Texture = art.Streak, Amount = 54, Lifetime = 0.42f, Emitting = false, OneShot = true, Explosiveness = 0.96f,
            ParticleFlagAlignY = true, Spread = 62f, Gravity = new Vector2(0f, 3000f * size),
            InitialVelocityMin = 1500f * size, InitialVelocityMax = 5600f * size, DampingMin = 2600f * size, DampingMax = 4800f * size,
            ScaleAmountMin = 0.9f * size, ScaleAmountMax = 1.9f * size, ScaleAmountCurve = MoveKit.Shape((0f, 1f), (0.6f, 0.7f), (1f, 0f)),
            ColorRamp = new Gradient { Offsets = [0f, 0.35f, 1f], Colors = [Core, Fire, new Color(0.75f, 0.18f, 0.04f)] }
        };
        Root.AddChild(_streaks);

        // The wave goes over everything else: it bends whatever is already drawn under it. It takes its own
        // copy of the screen first. Without one the engine hands it whatever copy was taken earlier in the
        // frame, and the game's screens take such copies for their own effects: the ring then showed an old
        // picture of the screen, a flash of wrong colours (the game's own bending effects sit under a copy
        // each, too).
        _waveCopy = new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport, Visible = false };
        Root.AddChild(_waveCopy);
        _wavePaint = new ShaderMaterial { Shader = new Shader { Code = WaveShader } };
        _wave = new Sprite2D
        {
            Texture = art.Soft, Material = _wavePaint, Visible = false,
            Scale = Vector2.One * (2f * 1150f * size / art.Soft.GetSize().X)
        };
        Root.AddChild(_wave);
    }

    /// <summary>The blow lands at a spot, going a way (a unit vector).</summary>
    public void Strike(Vector2 at, Vector2 way)
    {
        _way = way;
        _age = 0f;
        _at = at;
        foreach (Node2D placed in (Node2D[])[_soot, _streaks, _flash, _wave])
        {
            placed.Position = at;
        }

        _streaks.Direction = way;
        _streaks.Restart();
        _streaks.Emitting = true;
        Pose();
    }

    /// <summary>The struck thing comes apart: chips of it fly, soot puffs out.</summary>
    public void Release()
    {
        _chipAge = 0f;
        for (int i = 0; i < 18; i++)
        {
            float reach = _random.RandfRange(13f, 40f) * _size;
            int corners = _random.Randf() < 0.6f ? 3 : 4;
            Vector2[] shape = new Vector2[corners];
            for (int corner = 0; corner < corners; corner++)
            {
                shape[corner] = Vector2.FromAngle(Mathf.Tau * (corner + _random.RandfRange(-0.25f, 0.25f)) / corners) * reach * _random.RandfRange(0.55f, 1f);
            }

            Polygon2D node = new()
            {
                Polygon = shape, Color = i % 9 == 0 ? Fire : Iron[i % Iron.Length],
                Position = _at + new Vector2(_random.RandfRange(-60f, 60f), _random.RandfRange(-60f, 60f)) * _size,
                Rotation = _random.RandfRange(0f, Mathf.Tau)
            };
            _chipLayer.AddChild(node);
            _chips.Add(new Chip
            {
                Node = node,
                Velocity = _way.Rotated(_random.RandfRange(-0.95f, 0.95f)) * _random.RandfRange(1100f, 3600f) * _size
                    + new Vector2(0f, -_random.RandfRange(200f, 1300f) * _size),
                Spin = _random.RandfRange(-26f, 26f)
            });
        }

        _soot.Direction = _way;
        _soot.Restart();
        _soot.Emitting = true;
    }

    public void Advance(float delta)
    {
        if (_age >= 0f)
        {
            _age += delta;
            Pose();
        }

        if (_chips.Count == 0)
        {
            return;
        }

        _chipAge += delta;
        foreach (Chip chip in _chips)
        {
            chip.Velocity += new Vector2(0f, _gravity * delta);
            chip.Node.Position += chip.Velocity * delta;
            chip.Node.Rotation += chip.Spin * delta;
        }

        if (_chipAge > ChipLife)
        {
            foreach (Chip chip in _chips)
            {
                chip.Node.QueueFree();
            }

            _chips.Clear();
        }
    }

    private void Pose()
    {
        // The flash: there at once, swelling a little, gone.
        float lit = 1f - Mathf.Clamp(_age / FlashFor, 0f, 1f);
        _flash.Visible = lit > 0f;
        _flash.Scale = Vector2.One * _size * Mathf.Lerp(8.5f, 4.5f, lit);
        _flash.Modulate = new Color(1f, 0.5f, 0.14f, 0.85f * lit * lit);

        // The wave: fast at first and slowing, broadening and weakening as it goes.
        float along = Mathf.Clamp(_age / WaveFor, 0f, 1f);
        _wave.Visible = along < 1f;
        _waveCopy.Visible = _wave.Visible;
        if (_wave.Visible)
        {
            float gone = MoveCurve.Shape(along, Ease.Out);
            float breadth = Mathf.Lerp(0.1f, 0.2f, gone);
            _wavePaint.SetShaderParameter("reach", Mathf.Lerp(0.04f, 1f - breadth, gone));
            _wavePaint.SetShaderParameter("breadth", breadth);
            _wavePaint.SetShaderParameter("push", 0.075f * (1f - along));
            _wavePaint.SetShaderParameter("glow", 0.42f * (1f - along) * (1f - along));
        }
        else if (_age > 1f)
        {
            _age = -1f;
        }
    }
}
