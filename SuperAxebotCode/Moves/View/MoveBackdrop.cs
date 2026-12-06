using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// What a big move does to the whole screen behind the fighters: the light goes down, streaks climb while
/// power gathers, streaks tear past sideways in a charge, and everything goes bright for a moment at a blow.
///
/// A move owns one of these and drives it, but cannot know where "behind the fighters" is: whoever sets the
/// moves up puts <see cref="Node"/> there (the game's own layer for effects behind the creatures; the preview's
/// stage). Left out of the tree it does nothing and costs nothing.
/// </summary>
public sealed class MoveBackdrop
{
    private const string Paint = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform vec4 glow : source_color = vec4(1.0, 0.6, 0.2, 1.0);
        uniform vec4 hot : source_color = vec4(1.0, 0.9, 0.7, 1.0);
        uniform sampler2D grain : repeat_enable, filter_linear;
        uniform float dark = 0.0;
        uniform float rise = 0.0;
        uniform float rush = 0.0;
        uniform float flash = 0.0;
        uniform float clock = 0.0;
        uniform float way = 1.0;

        void fragment() {
            vec3 night = vec3(0.035, 0.025, 0.06);
            // Thin streaks climbing: the same cloud picture pulled long.
            float up = texture(grain, vec2(UV.x * 17.0, UV.y * 0.22 + clock * 1.9)).r;
            float climbing = smoothstep(0.66, 0.68, up) * rise;
            // Streaks tearing past.
            float across = texture(grain, vec2(UV.x * 0.16 + clock * 6.0 * way, UV.y * 19.0)).r;
            float tearing = smoothstep(0.6, 0.62, across) * rush;
            float lit = clamp(climbing * 0.45 + tearing * 0.7, 0.0, 1.0);
            vec3 colour = mix(night, glow.rgb, lit);
            float alpha = max(dark * 0.74, lit * 0.8);
            COLOR = vec4(mix(colour, hot.rgb, flash), max(alpha, flash));
        }
        """;

    private static readonly StringName DarkName = "dark";
    private static readonly StringName RiseName = "rise";
    private static readonly StringName RushName = "rush";
    private static readonly StringName FlashName = "flash";
    private static readonly StringName ClockName = "clock";
    private static readonly StringName WayName = "way";

    private readonly ShaderMaterial _paint;

    /// <summary>Put this behind the fighters and in front of the scenery. It fills its parent, and a good
    /// way beyond, so a shaking screen shows no edge.</summary>
    public ColorRect Node { get; }

    public MoveBackdrop(MoveArt art)
    {
        _paint = new ShaderMaterial { Shader = new Shader { Code = Paint } };
        _paint.SetShaderParameter("grain", art.Noise);
        Node = new ColorRect { Material = _paint, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        Node.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Node.OffsetLeft = -500f;
        Node.OffsetTop = -500f;
        Node.OffsetRight = 500f;
        Node.OffsetBottom = 500f;
    }

    public void SetColours(FurnacePalette palette)
    {
        _paint.SetShaderParameter("glow", palette.Mid);
        _paint.SetShaderParameter("hot", palette.Hot);
    }

    /// <param name="dark">0 to 1: how far the light has gone down.</param>
    /// <param name="rise">Streaks climbing.</param>
    /// <param name="rush">Streaks tearing past sideways.</param>
    /// <param name="flash">The whole screen bright.</param>
    /// <param name="toRight">Which way the streaks tear: the way the charge goes on screen.</param>
    public void Show(float dark, float rise, float rush, float flash, float clock, bool toRight)
    {
        bool any = dark > 0.001f || rise > 0.001f || rush > 0.001f || flash > 0.001f;
        Node.Visible = any;
        if (!any)
        {
            return;
        }

        _paint.SetShaderParameter(DarkName, dark);
        _paint.SetShaderParameter(RiseName, rise);
        _paint.SetShaderParameter(RushName, rush);
        _paint.SetShaderParameter(FlashName, flash);
        _paint.SetShaderParameter(ClockName, clock);
        _paint.SetShaderParameter(WayName, toRight ? -1f : 1f);
    }

    public void Hide() => Node.Visible = false;
}
