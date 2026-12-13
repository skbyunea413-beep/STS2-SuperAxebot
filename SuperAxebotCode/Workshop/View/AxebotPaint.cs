using System.Globalization;
using Godot;

namespace SuperAxebot.SuperAxebotCode.Workshop.View;

/// <summary>Which pieces of the Axebot a colour applies to.</summary>
public enum PaintGroup
{
    Body,
    Head,
    Arms,
    Legs
}

/// <summary>
/// A paint job. Every value is how far a colour is turned round the colour wheel, as a fraction of a full turn
/// (0..1); 0 leaves the factory colour.
/// </summary>
public sealed class PaintJob
{
    /// <summary>The armour plates.</summary>
    public float Outer { get; set; }

    /// <summary>The glow from inside: grates, slits, the holes in the body.</summary>
    public float Inner { get; set; }

    /// <summary>When true the head, arms and legs each use their own colour instead of <see cref="Outer"/>.</summary>
    public bool Detail { get; set; }

    public float Head { get; set; }
    public float Arms { get; set; }
    public float Legs { get; set; }

    /// <summary>The armour colour a group ends up with.</summary>
    public float OuterFor(PaintGroup group)
    {
        if (!Detail)
        {
            return Outer;
        }

        return group switch
        {
            PaintGroup.Head => Head,
            PaintGroup.Arms => Arms,
            PaintGroup.Legs => Legs,
            _ => Outer
        };
    }

    public void CopyFrom(PaintJob other)
    {
        Outer = other.Outer;
        Inner = other.Inner;
        Detail = other.Detail;
        Head = other.Head;
        Arms = other.Arms;
        Legs = other.Legs;
    }

    /// <summary>One line of text, for saving.</summary>
    public string Write() => string.Join(';', new[] { Outer, Inner, Detail ? 1f : 0f, Head, Arms, Legs }
        .Select(value => value.ToString("0.####", CultureInfo.InvariantCulture)));

    /// <summary>Reads what <see cref="Write"/> wrote; anything unreadable gives factory colours.</summary>
    public static PaintJob Read(string? text)
    {
        PaintJob job = new();
        string[] parts = (text ?? "").Split(';');
        if (parts.Length != 6)
        {
            return job;
        }

        float[] values = new float[6];
        for (int i = 0; i < 6; i++)
        {
            if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]))
            {
                return job;
            }

            values[i] = Mathf.PosMod(values[i], 1f);
        }

        job.Outer = values[0];
        job.Inner = values[1];
        job.Detail = values[2] > 0.5f;
        job.Head = values[3];
        job.Arms = values[4];
        job.Legs = values[5];
        return job;
    }

    /// <summary>What a colour becomes when turned round the wheel. The same sums as the shader, so a slider can
    /// show what it will do.</summary>
    public static Color Turn(Color color, float turns)
    {
        float y = 0.2989f * color.R + 0.5870f * color.G + 0.1140f * color.B;
        float i = 0.5959f * color.R - 0.2774f * color.G - 0.3216f * color.B;
        float q = 0.2115f * color.R - 0.5229f * color.G + 0.3114f * color.B;
        float angle = turns * Mathf.Tau;
        float cos = Mathf.Cos(angle);
        float sin = Mathf.Sin(angle);
        float i2 = i * cos - q * sin;
        float q2 = i * sin + q * cos;
        return new Color(
            Mathf.Clamp(y + 0.956f * i2 + 0.619f * q2, 0f, 1f),
            Mathf.Clamp(y - 0.272f * i2 - 0.647f * q2, 0f, 1f),
            Mathf.Clamp(y - 1.106f * i2 + 1.703f * q2, 0f, 1f),
            color.A);
    }
}

/// <summary>
/// Paints one Axebot sprite. Each of the sprite's pictures gets a small helper node (the Spine runtime's own
/// SpineSlotNode, which the game's scenes use too) carrying a material for its group, so the head, arms, legs
/// and body can each be turned to a different colour. Inside a picture, the glow is told from the armour by
/// its colour: the glow is bright orange, the armour dark rust.
/// </summary>
public sealed class AxebotPainter
{
    private static readonly (PaintGroup Group, string[] Slots)[] Groups =
    [
        (PaintGroup.Body, ["bod", "tummy grate", "hinges"]),
        (PaintGroup.Head, ["head", "head grates"]),
        (PaintGroup.Arms,
        [
            "bottom arm fill", "hammer", "bottom arm left", "arm upper left", "shoulder left", "shoulder joint",
            "top shoulder", "arm 2", "top arm 1", "axe"
        ]),
        (PaintGroup.Legs,
        [
            "bottom leg", "toe 1", "toe 2", "toe 3", "toe 4", "toe 5", "toe 6", "toe 7", "toe 8", "toe 6 top layer",
            "bottom foot", "top foot", "top leg", "leg joint", "leg cover"
        ])
    ];

    /// <summary>Glow and nothing else, drawn with light added to what is behind it.</summary>
    private const string GlowSlot = "tummy glow";

    /// <summary>Shader code for the light of 초신성 수비 (a soft light spreads over the Axebot from the middle
    /// of its body, a slightly brighter film at its head, and the body glows gently for a moment behind it):
    /// the values it is driven by and <c>nova_light(spot)</c>, the light to add at a spot of the canvas.
    /// Shared with what the black hole form draws from code, so that the same light runs over both. With
    /// nothing set it adds nothing.</summary>
    public const string NovaCode = """
        // A front moving out from a point of the canvas. Behind it everything is lit by nova_power; at the
        // front itself a film a few nova_wide across adds nova_film. Both have soft edges.
        uniform vec2 nova_at = vec2(0.0);
        uniform float nova_reach = 0.0;
        uniform float nova_wide = 100.0;
        uniform float nova_power = 0.0;
        uniform float nova_film = 0.0;

        vec3 nova_light(vec2 spot) {
            if (nova_power <= 0.001 && nova_film <= 0.001) {
                return vec3(0.0);
            }

            float behind = (nova_reach - length(spot - nova_at)) / nova_wide;
            float glow = smoothstep(0.0, 1.2, behind);
            float film = smoothstep(0.0, 0.7, behind) * (1.0 - smoothstep(0.7, 2.6, behind));
            return vec3(1.0, 0.97, 0.9) * (glow * nova_power + film * nova_film);
        }

        """;

    private const string ShaderBody = """
        uniform float outer = 0.0;
        uniform float inner = 0.0;
        uniform float all_inner = 0.0;
        uniform bool doll_rust = false;
        uniform float mono_lens_y = 0.0;

        // Gold all over, for a moment (the 초합금 장갑 move): at 1 every tone of the paint is a tone of gold.
        // A glint can be run across it: a band of the canvas, measured along a slant.
        uniform float gild = 0.0;
        uniform float gild_glint_at = 0.0;
        uniform float gild_glint_wide = 0.0;

        // Red hot all over, for a moment (리미터 해제): at 1 every tone of the paint is a tone of glowing iron,
        // hotter in licks that run up the body.
        uniform float heat = 0.0;

        // A lamp beside the Axebot (the rest site's fire). At power 0 there is none and the picture is as
        // painted. Where it is and how far its light gets into a piece are in the canvas's own units.
        uniform vec2 lamp_at = vec2(0.0);
        uniform vec3 lamp_colour : source_color = vec3(1.0, 0.62, 0.28);
        uniform vec3 lamp_shade : source_color = vec3(0.6, 0.6, 0.74);
        uniform float lamp_power = 0.0;
        uniform float lamp_reach = 20.0;
        uniform float lamp_range = 900.0;
        // How bright the fire is over two seconds, read from left to right; white when none is given.
        uniform sampler2D lamp_flicker : repeat_enable, filter_linear;

        const int TAPS = 20;

        // The slot's own tint (and the node's modulate), which the texture is multiplied by as usual.
        varying vec4 tint;
        // Where this spot is on the canvas.
        varying vec2 place;

        void vertex() {
            tint = COLOR;
            place = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
        }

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

        void fragment() {
            vec4 pixel = texture(TEXTURE, UV);
            if (mono_lens_y > 0.0) {
                // The mono-eye slides inside the visor. Work in head-card pixels, so the light
                // and the lens stay together even when the head turns during Final Output.
                const vec2 card = vec2(960.0, 800.0);
                vec2 pos = UV * card;
                // Yaw the rounded face toward the target, keeping the neck and both outer
                // edges seated. The command fin follows the brow as a straight piece.
                float radius = mix(129.0, 155.0, smoothstep(630.0, 694.0, pos.y));
                float side = (pos.x - 480.0) / radius;
                float depth = radius * max(0.0, 1.0 - side * side);
                pos.x -= 0.25 * mix(109.0, depth, smoothstep(521.0, 592.0, pos.y));
                float shift = 51.0 + 4.0 * sin(TIME * 1.9);
                vec2 lens = vec2(451.0 + shift, mono_lens_y);
                float mask = smoothstep(392.0, lens.x - 14.0, pos.x)
                    * (1.0 - smoothstep(lens.x + 10.0, 571.0, pos.x))
                    * (1.0 - smoothstep(10.0, 21.0, abs(pos.y - lens.y)));
                pixel = texture(TEXTURE, (pos - vec2(shift * mask, 0.0)) / card);
                vec2 d = pos - lens;
                pixel.rgb += vec3(1.0, 0.40, 0.68) * exp(-dot(d,d) / 610.0) * 0.42
                    + vec3(0.88, 0.72, 0.80) * exp(-dot(d,d) / 95.0);
            }
            float high = max(pixel.r, max(pixel.g, pixel.b));
            float low = min(pixel.r, min(pixel.g, pixel.b));
            float rich = high > 0.0 ? (high - low) / high : 0.0;
            float orange = pixel.g / max(pixel.r, 0.0001);

            // Glow: either plainly bright, or dimmer but more orange than the rust ever gets.
            float glow = max(smoothstep(0.62, 0.85, high), smoothstep(0.46, 0.56, orange) * smoothstep(0.35, 0.55, high));
            glow = max(all_inner, glow * smoothstep(0.35, 0.6, rich));

            vec3 painted = mix(turn(pixel.rgb, outer), turn(pixel.rgb, inner), glow);
            if (doll_rust) {
                // Age only brown midtones. UV-anchored mottling stays on the panels as they move.
                float brown = smoothstep(0.035, 0.18, pixel.r - pixel.b)
                    * smoothstep(0.10, 0.32, high) * (1.0 - smoothstep(0.70, 0.96, high));
                vec2 p = UV / TEXTURE_PIXEL_SIZE;
                float wear = sin(p.x * 0.19 + sin(p.y * 0.13) * 2.0) * sin(p.y * 0.22 + sin(p.x * 0.18));
                vec3 oxide = vec3(0.54, 0.20, 0.075) * (0.47 + high);
                painted = mix(painted, oxide, brown * (0.115 + 0.09 * wear));
            }
            if (gild > 0.001) {
                float tone = pow(dot(painted, vec3(0.299, 0.587, 0.114)), 0.62);
                vec3 gold = mix(vec3(0.12, 0.050, 0.048), vec3(0.70, 0.34, 0.045), smoothstep(0.21, 0.43, tone));
                gold = mix(gold, vec3(1.0, 0.79, 0.22), smoothstep(0.38, 0.56, tone));
                gold = mix(gold, vec3(1.0, 0.98, 0.78), smoothstep(0.61, 0.86, tone));
                float band = gild_glint_wide > 0.0
                    ? 1.0 - smoothstep(0.0, gild_glint_wide, abs(place.x * 0.8 + place.y * 0.6 - gild_glint_at))
                    : 0.0;
                gold = mix(gold, vec3(1.0, 0.97, 0.78), band * 0.8);
                painted = mix(painted, gold, gild);
            }

            if (heat > 0.001) {
                float lick = sin(place.y * 0.045 + TIME * 13.0 + sin(place.x * 0.03 + TIME * 5.0) * 1.6);
                float tone = clamp(dot(painted, vec3(0.299, 0.587, 0.114)) + lick * 0.12 * heat, 0.0, 1.0);
                vec3 hot = mix(vec3(0.30, 0.02, 0.03), vec3(0.78, 0.09, 0.04), smoothstep(0.05, 0.32, tone));
                hot = mix(hot, vec3(1.0, 0.36, 0.08), smoothstep(0.32, 0.62, tone));
                hot = mix(hot, vec3(1.0, 0.66, 0.22), smoothstep(0.66, 0.95, tone));
                painted = mix(painted, hot, heat * 0.86);
            }

            if (lamp_power > 0.001) {
                // In the lamp's light each piece is cut into flat tones by how near its edges are, walking
                // across the picture towards the lamp and away from it: a bright rim and a lit side facing
                // the lamp, the rest in shade, a deeper rim on the far side. The cuts move as the flame
                // flickers. The glow from inside is left as it is.
                float bright = texture(lamp_flicker, vec2(TIME * 0.5, 0.5)).r;
                float flame = clamp((bright - 0.6) / 0.4, 0.0, 1.0);
                vec2 sway = vec2(sin(TIME * 6.1) + sin(TIME * 2.7 + 1.0), sin(TIME * 4.3 + 2.0)) * lamp_reach * 0.45;
                vec2 to_lamp = lamp_at + sway - place;
                float gap = length(to_lamp);
                float reach = lamp_reach * mix(0.72, 1.12, flame);

                // One step of the walk, turned from the canvas's units into the picture's own.
                mat2 on_canvas = mat2(dFdx(place), dFdy(place));
                mat2 on_picture = mat2(dFdx(UV), dFdy(UV));
                vec2 stride = on_picture * inverse(on_canvas) * (to_lamp / max(gap, 0.001)) * (reach / float(TAPS));

                // How many steps it takes to leave the piece each way; TAPS + 1 when the walk stays inside.
                float toward = float(TAPS) + 1.0;
                float away = float(TAPS) + 1.0;
                float before_toward = 1.0;
                float before_away = 1.0;
                for (int i = 1; i <= TAPS; i++) {
                    float step_no = float(i);
                    if (toward > float(TAPS)) {
                        float here = textureLod(TEXTURE, UV + stride * step_no, 0.0).a;
                        if (here < 0.5) {
                            toward = step_no - 1.0 + clamp((before_toward - 0.5) / max(before_toward - here, 0.001), 0.0, 1.0);
                        }

                        before_toward = here;
                    }

                    if (away > float(TAPS)) {
                        float here = textureLod(TEXTURE, UV - stride * step_no, 0.0).a;
                        if (here < 0.5) {
                            away = step_no - 1.0 + clamp((before_away - 0.5) / max(before_away - here, 0.001), 0.0, 1.0);
                        }

                        before_away = here;
                    }
                }

                float taps = float(TAPS);
                float facing = smoothstep(-0.6, 0.6, away - toward);
                float lit_side = facing * (1.0 - smoothstep(taps - 0.6, taps + 0.6, toward));
                float rim = 1.0 - smoothstep(taps * 0.3 - 0.6, taps * 0.3 + 0.6, toward);
                float deep = (1.0 - facing) * (1.0 - smoothstep(taps * 0.6 - 0.6, taps * 0.6 + 0.6, away));

                float close = (1.0 - smoothstep(lamp_range * 0.35, lamp_range, gap)) * mix(0.8, 1.0, flame);
                vec3 tone = painted * lamp_shade;
                tone = mix(tone, tone * 0.82, deep);
                // Light laid over the paint, as the game lays its own firelight over its characters.
                vec3 lit_tone = mix(painted * (vec3(1.0) + lamp_colour * 0.7), lamp_colour, 0.1);
                vec3 rim_tone = mix(painted * (vec3(1.0) + lamp_colour), lamp_colour, 0.3);
                tone = mix(tone, lit_tone, lit_side * close);
                tone = mix(tone, rim_tone, rim * lit_side * close);
                painted = mix(painted, mix(painted, tone, lamp_power), 1.0 - glow);
            }

            painted = min(painted + nova_light(place) * (1.0 - 0.5 * glow), vec3(1.0));
            COLOR = vec4(painted, pixel.a) * tint;
        }
        """;

    private static readonly StringName Outer = "outer";
    private static readonly StringName Inner = "inner";
    private static readonly StringName AllInner = "all_inner";
    private static readonly StringName LampAt = "lamp_at";
    private static readonly StringName LampColour = "lamp_colour";
    private static readonly StringName LampShade = "lamp_shade";
    private static readonly StringName LampPower = "lamp_power";
    private static readonly StringName LampReach = "lamp_reach";
    private static readonly StringName LampRange = "lamp_range";
    private static readonly StringName LampFlicker = "lamp_flicker";
    private static readonly StringName SlotName = "slot_name";
    private static readonly StringName NormalMaterial = "normal_material";
    private static readonly StringName AdditiveMaterial = "additive_material";

    // One compiled copy of each shader, shared by every sprite that is painted at the time. Held weakly here
    // and firmly by each painter, so it goes when the last painter does and nothing is left for the engine to
    // trip over when the game quits.
    private static WeakReference<Shader>? _normalShader;
    private static WeakReference<Shader>? _additiveShader;

    private readonly List<Shader> _shaders = [];

    private readonly ShaderMaterial[] _groupMaterials = new ShaderMaterial[Groups.Length];
    private readonly ShaderMaterial? _glowMaterial;
    private readonly List<ShaderMaterial> _guestMaterials = [];
    private readonly PaintJob _job = new();

    /// <summary>Puts the paint materials on a SpineSprite showing the Axebot.</summary>
    public AxebotPainter(Node2D sprite)
    {
        if (!ClassDB.ClassExists("SpineSlotNode"))
        {
            return;
        }

        for (int i = 0; i < Groups.Length; i++)
        {
            _groupMaterials[i] = NewMaterial(additive: false);
            foreach (string slot in Groups[i].Slots)
            {
                Attach(sprite, slot, NormalMaterial, _groupMaterials[i]);
            }
        }

        _glowMaterial = NewMaterial(additive: true);
        _glowMaterial.SetShaderParameter(AllInner, 1f);
        Attach(sprite, GlowSlot, AdditiveMaterial, _glowMaterial);
    }

    /// <summary>The head's paint, for a picture that stands in for the head. Null without the Spine add-on.</summary>
    public ShaderMaterial? HeadMaterial => _groupMaterials[Array.FindIndex(Groups, group => group.Group == PaintGroup.Head)];

    /// <summary>The arms' paint, for another helper node on one of the arms' pictures: every helper on a
    /// picture has to carry the same paint. Null without the Spine add-on.</summary>
    public ShaderMaterial? ArmsMaterial => _groupMaterials[Array.FindIndex(Groups, group => group.Group == PaintGroup.Arms)];

    /// <summary>The body's paint, for a picture that stands in for a piece of the body (the belly grate when a
    /// move swings it open). Null without the Spine add-on.</summary>
    public ShaderMaterial? BodyMaterial => _groupMaterials[Array.FindIndex(Groups, group => group.Group == PaintGroup.Body)];

    /// <summary>Paints a borrowed piece (another bot's weapon on an arm) in the arms' colour.</summary>
    public void PaintGuest(Node2D sprite)
    {
        ShaderMaterial material = NewMaterial(additive: false);
        sprite.Set(NormalMaterial, material);
        _guestMaterials.Add(material);
        Apply(_job);
    }

    public void Apply(PaintJob job)
    {
        _job.CopyFrom(job);
        for (int i = 0; i < Groups.Length; i++)
        {
            if (_groupMaterials[i] is { } material)
            {
                material.SetShaderParameter(Outer, job.OuterFor(Groups[i].Group));
                material.SetShaderParameter(Inner, job.Inner);
            }
        }

        _glowMaterial?.SetShaderParameter(Inner, job.Inner);
        _guestMaterials.RemoveAll(material => !GodotObject.IsInstanceValid(material));
        foreach (ShaderMaterial material in _guestMaterials)
        {
            // A borrowed piece has its own colours and no glow of ours: the whole of it turns with the arms.
            material.SetShaderParameter(Outer, job.OuterFor(PaintGroup.Arms));
            material.SetShaderParameter(Inner, job.OuterFor(PaintGroup.Arms));
        }
    }

    /// <summary>A lamp beside the Axebot: each piece gets a lit side facing it and a shaded side away from it
    /// (see the shader). The glow from inside is left as it is.</summary>
    /// <param name="at">Where the lamp is, on the canvas (a node's global position).</param>
    /// <param name="colour">Its light.</param>
    /// <param name="shade">What the unlit side is multiplied by.</param>
    /// <param name="reach">How far its light gets into a piece from the edge, in canvas units.</param>
    /// <param name="range">How far from the lamp its light is gone, in canvas units.</param>
    /// <param name="flicker">How bright the flame is over two seconds, left to right; null for a steady one.</param>
    public void SetLamp(Vector2 at, Color colour, Color shade, float reach, float range, Texture2D? flicker)
    {
        _guestMaterials.RemoveAll(material => !GodotObject.IsInstanceValid(material));
        foreach (ShaderMaterial material in Lit())
        {
            material.SetShaderParameter(LampAt, at);
            material.SetShaderParameter(LampColour, colour);
            material.SetShaderParameter(LampShade, shade);
            material.SetShaderParameter(LampReach, reach);
            material.SetShaderParameter(LampRange, range);
            material.SetShaderParameter(LampFlicker, flicker is not null ? Variant.From(flicker) : default);
        }
    }

    /// <summary>Moves the lamp and turns it up or down: 0 is no lamp at all, the Axebot as painted.</summary>
    public void SetLampPower(Vector2 at, float power)
    {
        foreach (ShaderMaterial material in Lit())
        {
            material.SetShaderParameter(LampAt, at);
            material.SetShaderParameter(LampPower, power);
        }
    }

    private IEnumerable<ShaderMaterial> Lit() =>
        _groupMaterials.Where(material => material != null).Concat(_guestMaterials.Where(GodotObject.IsInstanceValid));

    /// <summary>Lets go of the shared shaders (see <see cref="AxebotRig.ReleaseSharedData"/>).</summary>
    public static void Release()
    {
        _normalShader = null;
        _additiveShader = null;
    }

    private static void Attach(Node2D sprite, string slot, StringName property, ShaderMaterial material)
    {
        if (ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is not Node2D node)
        {
            return;
        }

        node.Set(SlotName, slot);
        node.Set(property, material);
        sprite.AddChild(node);
    }

    private ShaderMaterial NewMaterial(bool additive)
    {
        ref WeakReference<Shader>? shared = ref additive ? ref _additiveShader : ref _normalShader;
        if (shared == null || !shared.TryGetTarget(out Shader? shader) || !GodotObject.IsInstanceValid(shader))
        {
            string mode = additive ? "render_mode blend_add;\n" : "";
            shader = new Shader { Code = "shader_type canvas_item;\n" + mode + NovaCode + ShaderBody };
            shared = new WeakReference<Shader>(shader);
        }

        if (!_shaders.Contains(shader))
        {
            _shaders.Add(shader);
        }

        return new ShaderMaterial { Shader = shader };
    }
}
