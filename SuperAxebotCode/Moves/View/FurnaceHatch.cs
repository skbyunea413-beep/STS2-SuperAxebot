using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// The grate on the Axebot's belly, made to open. The rig draws the grate as one picture fixed to the body with
/// no bone of its own, so it cannot swing. While a move wants it open, the rig's picture is made see-through
/// and two things are drawn in its place, under one of the Spine add-on's helper nodes on the same slot (so
/// they ride the body bone and an arm passing in front still passes in front):
/// the furnace mouth, painted by a shader, and a copy of the grate picture that turns about its hinges.
/// </summary>
public sealed class FurnaceHatch
{
    private const string Slot = "tummy grate";

    // The numbers below are for the idle loop's first frame, in the rig's own space (the rig faces left, y is
    // down). They are turned into the body bone's own terms once; from then on everything follows the bone.

    /// <summary>Where the slot's helper node sits on that frame: the body bone.</summary>
    private static readonly Transform2D Rest = new(Mathf.DegToRad(-98.41f), new Vector2(237.97f, -1149.96f));

    /// <summary>The grate picture (images/moves/hatch_door.png) was drawn at this many pixels per rig unit,
    /// with its top left corner here. See the README for the command that draws it.</summary>
    private const float DoorPixelsPerUnit = 0.6f;

    private static readonly Vector2 DoorCorner = new(-540f, -1640f);

    /// <summary>A point on the line the grate turns about: between its two hinges, at its back edge.</summary>
    private static readonly Vector2 Hinge = new(-48f, -1330f);

    /// <summary>How far the grate swings when fully open, in degrees.</summary>
    private const float Swing = 152f;

    /// <summary>The hole the grate covers.</summary>
    private static readonly Vector2 MouthAt = new(-262f, -1278f);

    private static readonly Vector2 MouthRadius = new(182f, 236f);
    private const float MouthLean = -5f;

    private const string MouthShader = """
        shader_type canvas_item;
        uniform vec4 hot : source_color = vec4(1.0);
        uniform vec4 mid : source_color = vec4(1.0, 0.6, 0.2, 1.0);
        uniform vec4 deep : source_color = vec4(0.7, 0.3, 0.1, 1.0);
        uniform vec4 crust : source_color = vec4(0.2, 0.1, 0.05, 1.0);
        uniform float heat = 0.0;
        uniform float churn = 0.0;

        void fragment() {
            vec2 p = UV * 2.0 - 1.0;
            float r = length(p);
            float n = texture(TEXTURE, UV * 0.6 + vec2(churn * 0.35, -churn * 0.5)).r;
            float m = texture(TEXTURE, UV * 1.3 - vec2(churn * 0.2, churn * 0.7)).r;
            float fire = heat * (1.4 - r * 1.05) + (n * 0.6 + m * 0.4 - 0.5) * 0.45;
            vec3 colour = fire > 0.85 ? hot.rgb : fire > 0.5 ? mid.rgb : fire > 0.2 ? deep.rgb : crust.rgb;
            // The lip of the hole: dark iron.
            colour = mix(colour, crust.rgb * 0.55, smoothstep(0.82, 0.88, r));
            COLOR = vec4(colour, smoothstep(1.0, 0.95, r) * COLOR.a);
        }
        """;

    private static readonly StringName SlotName = "slot_name";
    private static readonly StringName FindSlot = "find_slot";
    private static readonly StringName SetColor = "set_color";
    private static readonly StringName Heat = "heat";
    private static readonly StringName Churn = "churn";

    private readonly GodotObject? _slot;
    private readonly Node2D? _node;
    private readonly Sprite2D? _door;
    private readonly Sprite2D? _mouth;
    private readonly ShaderMaterial? _mouthMaterial;
    private bool _engaged;
    private bool _release;
    private float _open;

    /// <param name="sprite">The SpineSprite showing the Axebot.</param>
    /// <param name="door">The grate picture; without it the grate stays shut.</param>
    /// <param name="paint">The body's paint, so the copy of the grate takes the body's colour.</param>
    public FurnaceHatch(Node2D sprite, GodotObject skeleton, Texture2D? door, ShaderMaterial? paint, MoveArt art)
    {
        if (door == null || !ClassDB.ClassExists("SpineSlotNode") || ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is not Node2D node)
        {
            return;
        }

        _slot = skeleton.Call(FindSlot, Slot).AsGodotObject();
        node.Set(SlotName, Slot);
        if (paint != null)
        {
            // The last helper node on a slot decides what the rig's own picture there is drawn with, so this
            // one has to carry the body's paint too or the grate goes back to factory colours.
            node.Set("normal_material", paint);
        }

        sprite.AddChild(node);
        _node = node;

        _mouthMaterial = new ShaderMaterial { Shader = new Shader { Code = MouthShader } };
        Vector2 size = art.Noise.GetSize();
        _mouth = new Sprite2D
        {
            Texture = art.Noise,
            TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
            Material = _mouthMaterial,
            Transform = Rest.AffineInverse()
                        * new Transform2D(Mathf.DegToRad(MouthLean), MouthRadius * 2f / size, 0f, MouthAt)
        };
        node.AddChild(_mouth);

        _door = new Sprite2D { Texture = door, Centered = false, Material = paint };
        node.AddChild(_door);
        Place();
        Show(false);
    }

    /// <summary>The middle of the furnace mouth, in the sprite's own space. Follows the body.</summary>
    public Vector2 MouthPosition => (_node?.Transform ?? Rest) * (Rest.AffineInverse() * MouthAt);

    /// <summary>Takes over the drawing of the grate (true) or hands it back to the rig (false).</summary>
    public void Engage(bool engaged)
    {
        if (_node == null || _engaged == engaged)
        {
            return;
        }

        _engaged = engaged;
        _release = !engaged;
        Show(engaged);
    }

    /// <summary>0 = shut, 1 = swung wide open.</summary>
    public void SetOpen(float amount)
    {
        _open = amount;
        Place();
    }

    public void SetColours(FurnacePalette palette)
    {
        _mouthMaterial?.SetShaderParameter("hot", palette.Hot);
        _mouthMaterial?.SetShaderParameter("mid", palette.Mid);
        _mouthMaterial?.SetShaderParameter("deep", palette.Deep);
        _mouthMaterial?.SetShaderParameter("crust", palette.Crust);
    }

    /// <summary>How fiercely the furnace burns (0 = embers, 1 = white hot) and a clock for its churning.</summary>
    public void SetFire(float heat, float clock)
    {
        _mouthMaterial?.SetShaderParameter(Heat, heat);
        _mouthMaterial?.SetShaderParameter(Churn, clock);
    }

    /// <summary>For one moment draws the mouth almost see-through, so its shader is built before it is needed.</summary>
    public void Warm(bool on)
    {
        if (_mouth == null || _engaged)
        {
            return;
        }

        _mouth.Visible = on;
        _mouth.SelfModulate = new Color(1f, 1f, 1f, on ? 0.01f : 1f);
    }

    /// <summary>Call every frame once the animation has posed the sprite: keeps the rig's own grate hidden
    /// while this one is shown.</summary>
    public void Push()
    {
        if (_engaged)
        {
            _slot?.Call(SetColor, new Color(1f, 1f, 1f, 0f));
        }
        else if (_release)
        {
            _slot?.Call(SetColor, Colors.White);
            _release = false;
        }
    }

    private void Show(bool shown)
    {
        if (_door != null && _mouth != null)
        {
            _door.Visible = shown;
            _mouth.Visible = shown;
            _mouth.SelfModulate = Colors.White;
        }
    }

    private void Place()
    {
        if (_door == null || _mouth == null)
        {
            return;
        }

        // The grate turns about an upright line through its hinges: seen from the side it gets narrower,
        // passes edge-on, and shows its back. The free edge swings toward the viewer, so it drops a little.
        float angle = Mathf.DegToRad(Swing * _open);
        Transform2D turn = new(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.16f), Vector2.Down, Vector2.Zero);
        Transform2D picture = new(0f, Vector2.One / DoorPixelsPerUnit, 0f, DoorCorner);
        _door.Transform = Rest.AffineInverse()
                          * new Transform2D(0f, Hinge) * turn * new Transform2D(0f, -Hinge) * picture;
        // Its back is in shadow.
        float back = Mathf.Clamp(-Mathf.Cos(angle) * 2.5f, 0f, 1f);
        _door.SelfModulate = Colors.White.Lerp(new Color(0.5f, 0.44f, 0.44f), back);
        // Nothing of the hole shows until the grate has left its seat.
        _mouth.Visible = _engaged && _open > 0.015f;
    }
}
