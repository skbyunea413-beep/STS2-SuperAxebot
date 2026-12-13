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
        uniform float collar = 0.11;

        varying vec2 at;

        void vertex() {
            at = VERTEX;
        }

        void fragment() {
            float x = at.x, y = at.y;
            float rough = texture(grain, vec2(x * 2.3, y * 0.9)).r - 0.5;
            float ay = abs(y);
            vec3 light = mix(bright.rgb, hot.rgb, heat * 0.18);
            vec3 ember = mix(glow.rgb, hot.rgb, smoothstep(0.53, 1.0, heat));
            vec3 colour;
            float width;
            if (x < collar) {
                // Fixed socket, two broad rims and a recessed band of hot vents.
                float u = x / collar;
                float rim = max(step(u, 0.17), step(0.74, u));
                width = 0.37 + 0.46 * smoothstep(0.14, 0.88, u) + 0.09 * rim;
                float h = y / width;
                colour = mix(shade.rgb, steel.rgb * (0.55 + 0.45 * rim), step(h, -0.17));
                if (abs(h + 0.46) < 0.075) colour = light;
                if (u > 0.29 && u < 0.61) {
                    colour = shade.rgb;
                    if (ay < 0.4 && abs(fract(y * 5.8 + 0.5) - 0.5) < 0.30)
                        colour = mix(glow.rgb * 0.42, ember, heat);
                }
            } else {
                // The thread runs along a tapered shaft. Use the undisturbed profile
                // for the angle, so the shadow, cutting edge and silhouette turn together.
                float u = (x - collar) / (1.0 - collar);
                float cone = pow(max(1.0 - u, 0.0), 0.86);
                float h = clamp(y / max(cone, 0.0001), -1.0, 1.0);
                float phase = u * turns - spin;
                float ridge = fract(phase + asin(h) / TAU);
                float edge = fract(phase + sign(y) * 0.25);
                width = cone * (1.0 - 0.135 * edge);
                // Separate the facets with changes in value and the light inside the groove.
                float plane = h + 0.27 * ridge + rough * 0.045;
                colour = plane < -0.71 ? steel.rgb : plane < -0.23 ? light
                       : plane < 0.17 ? steel.rgb : shade.rgb;
                if (ridge > 0.74) colour = max(shade.rgb, colour * 0.65);
                if (ridge > 0.925 && heat > 0.12) colour = mix(glow.rgb * 0.52, ember, heat);
                if (ridge > 0.07 && ridge < 0.15)
                    colour = mix(steel.rgb, light, step(h, 0.26));
                if (abs(plane + 0.37) < 0.046 && ridge > 0.1 && ridge < 0.64)
                    colour = mix(light, vec3(1.0), 0.76);
                if (u > 0.93) colour = mix(steel.rgb, hot.rgb, step(h, 0.02) * heat);
            }
            float aa = max(fwidth(y), 0.002);
            COLOR = vec4(colour * COLOR.rgb, COLOR.a * (1.0 - smoothstep(width - aa, width + aa, ay)));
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
