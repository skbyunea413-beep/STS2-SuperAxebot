using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// A drill: a collar and a cone with a screw thread cut into it, painted by a shader so that it can turn (a
/// painted picture cannot turn about its own length: here the thread runs along it instead, which is what a
/// turning drill looks like from the side) and can be any size from a spike to something bigger than the
/// Axebot without going soft. Flat tones of steel, like the rig's own axe and hammer; the bottom of the
/// thread glows in the furnace colour.
/// </summary>
internal sealed class DrillProp
{
    private const string Paint = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform vec4 bright : source_color = vec4(0.8, 0.78, 0.74, 1.0);
        uniform vec4 steel : source_color = vec4(0.56, 0.54, 0.54, 1.0);
        uniform vec4 shade : source_color = vec4(0.27, 0.25, 0.28, 1.0);
        uniform vec4 glow : source_color = vec4(1.0, 0.6, 0.2, 1.0);
        uniform vec4 hot : source_color = vec4(1.0, 0.9, 0.7, 1.0);
        uniform sampler2D grain : repeat_enable, filter_linear;
        uniform float turns = 6.0;
        uniform float spin = 0.0;
        uniform float heat = 0.0;
        uniform float collar = 0.07;

        varying vec2 at;

        void vertex() {
            at = VERTEX;
        }

        void fragment() {
            float seen = COLOR.a;
            float x = at.x;
            float y = at.y;
            float rough = texture(grain, vec2(x * 2.3, y * 0.9)).r - 0.5;
            vec3 colour;
            float inside;
            if (x < collar) {
                // The collar it sits in: a plain band of iron with a lip at each end.
                float along = x / collar;
                inside = step(abs(y), 0.6 + 0.06 * step(0.78, along) + 0.06 * step(along, 0.2));
                float lit = 0.6 - y * 0.5 + rough * 0.12;
                colour = lit > 0.72 ? steel.rgb : shade.rgb;
                colour = mix(colour, shade.rgb * 0.7, step(0.78, along) * 0.6);
            } else {
                float along = (x - collar) / (1.0 - collar);
                float width = pow(clamp(1.0 - along, 0.0, 1.0), 0.84);
                // The thread shows on the outline too: a saw edge that runs toward the point as it turns.
                float edge = fract(along * turns + sign(y) * 0.25 - spin);
                width *= 1.0 - 0.1 * edge;
                inside = step(abs(y), width);
                float across = clamp(y / max(width, 0.0001), -1.0, 1.0);
                float ridge = fract(along * turns + asin(across) / TAU - spin);
                // Each turn of the thread: bright where it stands proud, falling away into the groove.
                float tone = mix(1.0, 0.42, ridge) * (0.62 - across * 0.42) + rough * 0.1;
                colour = tone > 0.6 ? bright.rgb : tone > 0.33 ? steel.rgb : shade.rgb;
                // A line of shine along its length.
                colour = mix(colour, bright.rgb, step(abs(across + 0.5), 0.05) * step(ridge, 0.7));
                // The bottom of the groove, where the heat shows.
                float groove = step(ridge, 0.13);
                vec3 ember = mix(shade.rgb * 0.75, mix(glow.rgb, hot.rgb, clamp(heat * 1.4 - 0.6, 0.0, 1.0)), clamp(heat * 1.6, 0.0, 1.0));
                colour = mix(colour, ember, groove);
            }

            COLOR = vec4(colour, inside * seen);
        }
        """;

    private static readonly StringName SpinName = "spin";
    private static readonly StringName HeatName = "heat";

    private static Shader? _shader;

    private readonly Polygon2D _node;
    private readonly ShaderMaterial _paint;

    public DrillProp(Node parent, MoveArt art, float turns)
    {
        _shader ??= new Shader { Code = Paint };
        _paint = new ShaderMaterial { Shader = _shader };
        _paint.SetShaderParameter("grain", art.Noise);
        _paint.SetShaderParameter("turns", turns);
        // Along its length from 0 to 1, across from -1 to 1: Place stretches it to size.
        _node = new Polygon2D
        {
            Polygon = [new Vector2(0f, -1.1f), new Vector2(1f, -1.1f), new Vector2(1f, 1.1f), new Vector2(0f, 1.1f)],
            Material = _paint,
            Visible = false
        };
        parent.AddChild(_node);
    }

    public bool Visible
    {
        get => _node.Visible;
        set => _node.Visible = value;
    }

    public void SetColours(FurnacePalette palette)
    {
        _paint.SetShaderParameter("glow", palette.Mid);
        _paint.SetShaderParameter("hot", palette.Hot);
    }

    /// <param name="from">Where its collar starts, in the parent's space.</param>
    /// <param name="toward">The way it points.</param>
    /// <param name="length">From collar to point.</param>
    /// <param name="radius">Half its thickness at the collar end of the cone.</param>
    public void Place(Vector2 from, Vector2 toward, float length, float radius)
    {
        Vector2 way = toward.Normalized();
        _node.Transform = new Transform2D(way * length, way.Orthogonal() * radius, from);
    }

    /// <summary>As <see cref="Place"/>, for a drill whose parent is not in the space the numbers are in.</summary>
    public void Place(Transform2D space, Vector2 from, Vector2 toward, float length, float radius)
    {
        Vector2 way = toward.Normalized();
        _node.Transform = space * new Transform2D(way * length, way.Orthogonal() * radius, from);
    }

    /// <param name="turned">Whole turns it has made so far.</param>
    /// <param name="heat">0 = cold iron, 1 = the thread glowing white hot.</param>
    public void Turn(float turned, float heat)
    {
        _paint.SetShaderParameter(SpinName, turned);
        _paint.SetShaderParameter(HeatName, heat);
    }

    public void Fade(float alpha) => _node.Color = new Color(1f, 1f, 1f, alpha);
}
