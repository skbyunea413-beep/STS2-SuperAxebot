using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// The close-up in the middle of 싱크로 킥: for a second and a bit the fight is covered by two pictures, one
/// after the other. First the two heads side by side, diving; then the double kick coming at the viewer. Fire
/// tears past behind them and streaks run over them, and the last frame is the sole of a foot.
///
/// The pictures are paintings (SuperAxebot/images/moves/synchro_faces.png and synchro_kick.png, made with
/// art/tools/runware_cutin.py): the two robots alone on nothing. Everything that moves is done here.
///
/// The move that owns this drives it, but cannot know what is "in front of everything": whoever sets the
/// moves up puts <see cref="Node"/> there, covering the screen, and hands over the pictures. Without either it
/// is not <see cref="Ready"/> and the move goes on without a close-up.
/// </summary>
public sealed class SynchroCutIn
{
    /// <summary>How long the heads are shown, in seconds.</summary>
    public const float FacesFor = 0.72f;

    /// <summary>How long the kick is shown.</summary>
    public const float KickFor = 0.6f;

    /// <summary>The whole close-up.</summary>
    public const float Length = FacesFor + KickFor;

    /// <summary>After it, the light it ended in fades over the fight for this long.</summary>
    public const float Tail = 0.08f;

    // Everything inside is laid out for a screen this size, middle at 0, and then made to cover the node.
    private static readonly Vector2 Design = new(1920f, 1080f);

    // The way the robots go, on the screen: down to the right. Everything else streams the other way.
    private static readonly Vector2 Way = new Vector2(1f, 0.6f).Normalized();

    private const string BackPaint = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform sampler2D grain : repeat_enable, filter_linear;
        uniform vec4 hot : source_color = vec4(1.0, 0.9, 0.7, 1.0);
        uniform vec4 mid : source_color = vec4(1.0, 0.6, 0.2, 1.0);
        uniform vec4 deep : source_color = vec4(0.7, 0.35, 0.1, 1.0);
        uniform vec4 crust : source_color = vec4(0.2, 0.1, 0.05, 1.0);
        uniform vec2 way = vec2(0.857, 0.514);
        uniform float shape = 1.6;
        uniform float clock = 0.0;

        void fragment() {
            vec2 spot = (UV - 0.5) * vec2(shape, 1.0);
            float along = dot(spot, way);
            float across = dot(spot, vec2(-way.y, way.x));
            // Fire torn out long, in three depths: broad and slow far off, thin and fast close by.
            float far = texture(grain, vec2(along * 0.045 + clock * 0.8, across * 0.9)).r;
            float middle = texture(grain, vec2(along * 0.03 + clock * 1.7 + 0.37, across * 2.3 + 0.2)).r;
            float near = texture(grain, vec2(along * 0.018 + clock * 3.1 + 0.71, across * 5.0 + 0.6)).r;
            vec3 colour = mix(deep.rgb * 0.75, deep.rgb, smoothstep(0.47, 0.49, far));
            colour = mix(colour, crust.rgb, smoothstep(0.59, 0.61, far) * 0.8);
            colour = mix(colour, mid.rgb, smoothstep(0.56, 0.58, middle));
            colour = mix(colour, mix(mid.rgb, hot.rgb, 0.6), smoothstep(0.66, 0.68, near));
            // Brighter where they are headed.
            colour *= 0.78 + 0.34 * smoothstep(-0.7, 0.7, along);
            COLOR = vec4(colour, 1.0);
        }
        """;

    private const string LinesPaint = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform sampler2D grain : repeat_enable, filter_linear;
        uniform vec4 lit : source_color = vec4(1.0, 0.75, 0.4, 1.0);
        uniform vec2 way = vec2(0.857, 0.514);
        uniform float shape = 1.6;
        uniform float clock = 0.0;
        uniform float strength = 1.0;

        void fragment() {
            vec2 spot = (UV - 0.5) * vec2(shape, 1.0);
            float along = dot(spot, way);
            float across = dot(spot, vec2(-way.y, way.x));
            // A few streaks whipping past in front of the picture: most dark, some lit.
            float dark = smoothstep(0.69, 0.71, texture(grain, vec2(along * 0.012 + clock * 4.6, across * 3.4)).r);
            float bright = smoothstep(0.77, 0.79, texture(grain, vec2(along * 0.012 + clock * 5.7 + 0.5, across * 4.2 + 0.3)).r);
            vec3 colour = mix(vec3(0.13, 0.03, 0.05), lit.rgb, bright);
            COLOR = vec4(colour, max(dark * 0.72, bright * 0.8) * strength);
        }
        """;

    // The painting itself: turned to the player's paint (as AxebotPainter does it: glow told from armour by
    // its colour), its slits burning brighter, and dragged out a little behind the way it goes.
    private const string PicturePaint = """
        shader_type canvas_item;

        uniform float outer = 0.0;
        uniform float inner = 0.0;
        uniform float flare = 0.0;
        uniform vec2 smear = vec2(0.0);

        vec3 turn(vec3 colour, float turns) {
            float y = dot(colour, vec3(0.2989, 0.5870, 0.1140));
            float i = dot(colour, vec3(0.5959, -0.2774, -0.3216));
            float q = dot(colour, vec3(0.2115, -0.5229, 0.3114));
            float angle = turns * 6.2831853;
            float i2 = i * cos(angle) - q * sin(angle);
            float q2 = i * sin(angle) + q * cos(angle);
            return clamp(vec3(
                y + 0.956 * i2 + 0.619 * q2,
                y - 0.272 * i2 - 0.647 * q2,
                y - 1.106 * i2 + 1.703 * q2), 0.0, 1.0);
        }

        vec3 painted(vec3 colour) {
            float high = max(colour.r, max(colour.g, colour.b));
            float low = min(colour.r, min(colour.g, colour.b));
            float rich = high > 0.0 ? (high - low) / high : 0.0;
            // In these paintings the slits are the only thing this bright and this strongly coloured (the iron
            // where the fire catches it stops short of it).
            float glow = smoothstep(0.87, 0.96, high) * smoothstep(0.3, 0.55, rich);
            // The painted slits burn nearly white, which no turn of the wheel shows: once the glow is
            // repainted they take the furnace's own orange, turned, at their own brightness.
            float y = dot(colour, vec3(0.2989, 0.5870, 0.1140));
            float repainted = smoothstep(0.02, 0.12, min(fract(inner), 1.0 - fract(inner)));
            vec3 lit = mix(turn(colour, inner), turn(vec3(1.0, 0.58, 0.22) * (0.5 + 0.62 * y), inner), repainted);
            vec3 result = mix(turn(colour, outer), lit, glow);
            // The slits flare: as bright as their own colour goes, never past it into white.
            vec3 full = result / max(max(result.r, max(result.g, result.b)), 0.0001);
            return mix(result, full * (0.78 + 0.22 * flare), glow);
        }

        void fragment() {
            vec4 pixel = texture(TEXTURE, UV);
            // What is further along the way shows here, fainter: the picture dragged out behind itself.
            vec4 trail = vec4(0.0);
            for (int i = 1; i <= 6; i++) {
                vec4 ahead = texture(TEXTURE, UV + smear * float(i) / 6.0);
                float weight = 1.0 - float(i) / 7.0;
                trail += vec4(ahead.rgb * ahead.a, ahead.a) * weight;
            }
            float trailing = min(trail.a / 3.0, 1.0) * 0.4;
            // (Darker than the thing itself: a smear, not a ghost.)
            vec3 trailed = trail.a > 0.0001 ? trail.rgb / trail.a * 0.45 : vec3(0.0);
            float alpha = pixel.a + trailing * (1.0 - pixel.a);
            vec3 colour = alpha > 0.0001 ? (pixel.rgb * pixel.a + trailed * trailing * (1.0 - pixel.a)) / alpha : vec3(0.0);
            // (COLOR arrives already holding the texture's colour: it is replaced, not multiplied.)
            COLOR = vec4(painted(colour), alpha);
        }
        """;

    // The heads: slid in from behind, then drifting on the way they go, slowly nearer. The painting runs off
    // its own left and bottom edges, so those are kept off the screen.
    private static readonly MoveCurve FacesSize = new(new Key(0f, 1.74f), new Key(0.12f, 1.58f, Ease.Out), new Key(FacesFor, 1.67f, Ease.Linear));
    private static readonly MoveCurve FacesX = new(new Key(0f, -250f), new Key(0.12f, -40f, Ease.Out), new Key(FacesFor, -6f, Ease.Linear));
    private static readonly MoveCurve FacesY = new(new Key(0f, -30f), new Key(0.12f, 100f, Ease.Out), new Key(FacesFor, 122f, Ease.Linear));

    // The kick: small and far up to the left, upon the viewer in a moment, hanging there, and then the foot
    // is the whole screen.
    private static readonly MoveCurve KickSize = new(
        new Key(0f, 0.6f), new Key(0.2f, 1.42f, Ease.Out), new Key(0.47f, 1.56f, Ease.Linear), new Key(KickFor, 3.2f, Ease.In));

    private static readonly MoveCurve KickX = new(
        new Key(0f, -340f), new Key(0.2f, 20f, Ease.Out), new Key(0.47f, 52f, Ease.Linear), new Key(KickFor, -740f, Ease.In));

    private static readonly MoveCurve KickY = new(
        new Key(0f, -220f), new Key(0.2f, 10f, Ease.Out), new Key(0.47f, 30f, Ease.Linear), new Key(KickFor, -650f, Ease.In));

    private static readonly StringName ClockName = "clock";
    private static readonly StringName StrengthName = "strength";
    private static readonly StringName FlareName = "flare";
    private static readonly StringName SmearName = "smear";

    private readonly Node2D _stage = new();
    private readonly ColorRect _back;
    private readonly Sprite2D _picture;
    private readonly ColorRect _lines;
    private readonly ColorRect _light;
    private readonly ShaderMaterial _backPaint;
    private readonly ShaderMaterial _linesPaint;
    private readonly ShaderMaterial _picturePaint;
    private Texture2D? _faces;
    private Texture2D? _kick;
    private Color _flash = new(1f, 0.7f, 0.35f);

    /// <summary>Put this in front of everything, covering the screen (a little more does no harm). It shows
    /// nothing until the move plays.</summary>
    public Control Node { get; }

    /// <summary>Whether there is anything to show and somewhere to show it.</summary>
    public bool Ready => _faces != null && _kick != null && Node.IsInsideTree();

    public SynchroCutIn(MoveArt art)
    {
        Node = new Control { Visible = false, ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        Node.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Node.AddChild(_stage);

        // Wider than the screen all round, so that neither the shake nor a screen of another shape shows an edge.
        Vector2 size = Design * 1.3f;
        float shape = size.X / size.Y;
        _backPaint = new ShaderMaterial { Shader = new Shader { Code = BackPaint } };
        _backPaint.SetShaderParameter("grain", art.Noise);
        _backPaint.SetShaderParameter("way", Way);
        _backPaint.SetShaderParameter("shape", shape);
        _back = new ColorRect { Material = _backPaint, Position = -size / 2f, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
        _stage.AddChild(_back);

        _picturePaint = new ShaderMaterial { Shader = new Shader { Code = PicturePaint } };
        _picture = new Sprite2D { Material = _picturePaint };
        _stage.AddChild(_picture);

        _linesPaint = new ShaderMaterial { Shader = new Shader { Code = LinesPaint } };
        _linesPaint.SetShaderParameter("grain", art.Noise);
        _linesPaint.SetShaderParameter("way", Way);
        _linesPaint.SetShaderParameter("shape", shape);
        _lines = new ColorRect { Material = _linesPaint, Position = -size / 2f, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
        _stage.AddChild(_lines);

        _light = new ColorRect { Position = -size / 2f, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
        _stage.AddChild(_light);
    }

    /// <summary>The two paintings. Null takes them away.</summary>
    public void SetPictures(Texture2D? faces, Texture2D? kick)
    {
        _faces = faces;
        _kick = kick;
    }

    public void SetColours(FurnacePalette palette)
    {
        _backPaint.SetShaderParameter("hot", palette.Hot);
        _backPaint.SetShaderParameter("mid", palette.Mid);
        _backPaint.SetShaderParameter("deep", palette.Deep);
        _backPaint.SetShaderParameter("crust", palette.Crust);
        _linesPaint.SetShaderParameter("lit", palette.Mid.Lerp(palette.Hot, 0.4f));
        // What the screen goes to between the pictures and the fight: the furnace's colour, not white.
        _flash = palette.Mid.Lerp(palette.Hot, 0.3f);
    }

    /// <summary>The player's paint, as turns round the colour wheel (see the workshop's PaintJob): the robots
    /// in the paintings wear it too.</summary>
    public void SetPaint(float outer, float inner)
    {
        _picturePaint.SetShaderParameter("outer", outer);
        _picturePaint.SetShaderParameter("inner", inner);
    }

    /// <param name="time">Seconds since the close-up began; outside it nothing is shown.</param>
    /// <param name="toRight">Which way the kick goes on the screen. The paintings go to the right; to the
    /// left everything is shown mirrored.</param>
    public void Show(float time, bool toRight)
    {
        if (time < 0f || time >= Length + Tail || !Ready)
        {
            Hide();
            return;
        }

        Node.Visible = true;
        Vector2 room = Node.Size;
        float cover = Mathf.Max(room.X / Design.X, room.Y / Design.Y);
        _stage.Position = room / 2f;
        _stage.Scale = new Vector2(toRight ? cover : -cover, cover);

        bool over = time >= Length;
        _back.Visible = !over;
        _picture.Visible = !over;
        _lines.Visible = !over;
        if (over)
        {
            _light.Color = new Color(_flash, 1f - (time - Length) / Tail);
            return;
        }

        bool kick = time >= FacesFor;
        float t = kick ? time - FacesFor : time;
        Texture2D picture = (kick ? _kick : _faces)!;
        float size = (kick ? KickSize : FacesSize).At(t);
        Vector2 place = kick ? new Vector2(KickX.At(t), KickY.At(t)) : new Vector2(FacesX.At(t), FacesY.At(t));
        // Buffeted: harder in the kick.
        float rattle = kick ? 9f : 4.5f;
        place += new Vector2(Mathf.Sin(time * 71f), Mathf.Sin(time * 93f + 1f)) * rattle;
        _picture.Texture = picture;
        _picture.Scale = Vector2.One * size;
        _picture.Position = place;

        // Dragged out behind it: most as it arrives.
        float dragged = kick
            ? Mathf.Lerp(40f, 6f, Mathf.Clamp(t / 0.2f, 0f, 1f)) + 60f * Mathf.Clamp((t - 0.47f) / (KickFor - 0.47f), 0f, 1f)
            : Mathf.Lerp(30f, 5f, Mathf.Clamp(t / 0.14f, 0f, 1f));
        _picturePaint.SetShaderParameter(SmearName, Way * dragged / picture.GetSize());
        _picturePaint.SetShaderParameter(FlareName, (kick ? 0.75f : 0.5f) + 0.25f * Mathf.Sin(time * 34f));

        _backPaint.SetShaderParameter(ClockName, time * (kick ? 1.5f : 1f) + (kick ? 3f : 0f));
        _linesPaint.SetShaderParameter(ClockName, time * (kick ? 1.4f : 1f) + (kick ? 2f : 0f));
        _linesPaint.SetShaderParameter(StrengthName, kick ? 1f : 0.85f);

        // Lit for a moment as each picture comes on, and going to light as the foot arrives.
        float lit = 0.75f * Mathf.Max(0f, 1f - t / 0.07f);
        if (kick)
        {
            lit = Mathf.Max(lit, Mathf.Clamp((t - (KickFor - 0.1f)) / 0.1f, 0f, 1f));
        }

        _light.Color = new Color(_flash, lit);
    }

    public void Hide() => Node.Visible = false;
}
