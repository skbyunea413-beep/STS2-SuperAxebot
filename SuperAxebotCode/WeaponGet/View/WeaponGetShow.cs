using Godot;
using SuperAxebot.SuperAxebotCode.Moves.View;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.WeaponGet.View;

/// <summary>The words of the show.</summary>
/// <param name="Banner">On the ribbon at the top ("무기 획득!").</param>
/// <param name="Name">The weapon's name.</param>
/// <param name="Description">What it does, as BBCode.</param>
/// <param name="Skip">The small line that says a click skips it.</param>
public sealed record WeaponGetTexts(string Banner, string Name, string Description, string Skip);

/// <summary>What the show is dressed in. All of it may be missing: the show then draws its own.</summary>
public sealed record WeaponGetLook(Font? Font, Texture2D? HatchDoor, Texture2D? Banner, Texture2D? Panel,
    Texture2D? Forge, Texture2D? Portrait, Texture2D? BlockIcon, Texture2D? StrengthIcon, Texture2D? EnergyIcon,
    Texture2D? CardEmblem, Texture2D? Shield, Texture2D? Weak, Texture2D? Slippery, Texture2D? Heal, Texture2D? Star)
{
    // Resolve the same art in the game's resources and the standalone preview. A missing picture is optional.
    public static WeaponGetLook Load(string disc, Font? font, Func<string, Texture2D?> game, Func<string, Texture2D?> mod)
    {
        string boss = disc switch
        {
            "WaterfallGiant" => "waterfall_giant", "TheKin" => "the_kin", "CeremonialBeast" => "ceremonial_beast",
            "LagavulinMatriarch" => "lagavulin_matriarch", "SoulFysh" => "soul_fysh", "EmperorCrab" => "kaiser_crab",
            "KnowledgeDemon" => "knowledge_demon", "TheInsatiable" => "the_insatiable", _ => "vantom"
        };
        return new(font, mod("moves/hatch_door.png"), game("ui/reward_screen/reward_banner.png"),
            game("ui/reward_screen/reward_panel.png"), mod("select/background.png"), game($"ui/run_history/{boss}_boss.png"),
            disc == "EmperorCrab" ? game("ui/combat/block.png") : null,
            disc is "CeremonialBeast" or "LagavulinMatriarch" ? game("powers/strength_power.png") : null,
            disc == "KnowledgeDemon" ? mod("charui/big_energy.png") : null,
            disc == "KnowledgeDemon" ? mod("charui/character_icon_axebot.png") : null,
            disc is "SoulFysh" or "WaterfallGiant" ? game("vfx/vfx_block/vfx_block_02.png") : null,
            disc == "Vantom" ? game("powers/weak_power.png") : null,
            disc == "Vantom" ? game("powers/slippery_power.png") : null,
            disc == "TheInsatiable" ? game("vfx/vfx_heal/cross_asset.png") : null,
            disc == "CeremonialBeast" ? game("vfx/starry_impact/starry_impact_small_star.png") : null);
    }
}

/// <summary>
/// "무기 획득!": what plays when a boss is beaten and its disc goes into the furnace. Over a dark room, under
/// the game's own ribbon, the Axebot drops in, big; the boss's disc comes spinning to it, the belly grate
/// opens and takes it; the Axebot shudders, and the new power bursts through it: its glow changes colour and
/// the weapon's name is written beside it with what it does. Then the view draws back and a training dummy
/// comes on. Its response and the effects on the Axebot show what the disc does
/// (<see cref="WeaponAct"/>). The stuff runs down over the whole screen and is gone, and the game is there
/// again. A click skips to that.
///
/// What is particular to each boss's weapon is its <see cref="WeaponKit"/>. Discs already in the furnace have
/// their brews in what comes out as well, as they will in a fight.
///
/// This class uses the engine only, never the game's classes, so the same file runs in the game and in
/// tools/workshop_preview, which films it. Put <see cref="Root"/> over everything, filling the screen; listen
/// to <see cref="Beat"/> for sounds; when <see cref="Covered"/> comes, whatever lies under the show may be
/// changed unseen; free the root at <see cref="Done"/>.
/// </summary>
public sealed class WeaponGetShow
{
    // When things happen, in seconds.
    private const float BannerAt = 0.15f;
    private const float HeroAt = 0.45f;
    private const float HeroFalls = 0.3f;
    private const float DiscAt = 1.2f; // the disc comes on
    private const float DiscHovers = 1.9f; // ...and hangs in front of the Axebot
    private const float IntakeAt = 1.95f; // the Axebot opens up for it
    private const float SurgeAt = IntakeAt + DiscIntake.SurgeTime;
    private const float NameAt = SurgeAt + 0.22f;
    private const float PullAt = 6.15f; // the view draws back
    private const float PullFor = 0.7f;
    private const float EruptAt = 7.35f;
    private const float HopFor = 0.47f; // the companion: springing away from its target
    private const float FirstHop = 0.68f; // ...and in over the Axebot on to the first
    private const float StompAfter = 1.17f; // ...which it lands on this long after the eruption starts
    private const float CardsAfter = 1.05f;
    private const float CardFlies = 0.92f;
    private const float MoteAfter = 0.5f; // what was in an enemy leaves it this long after it is hit
    private const float MoteFlies = 0.5f;

    /// <summary>How tall the Axebot's rig stands, in its own units.</summary>
    private const float RigTall = 2800f;
    private const float WipeFor = 0.55f; // the ink is down over everything in this long
    private const float DrainAfter = 0.7f; // ...and starts to leave this long after it started
    private const float DrainFor = 0.6f;

    // Where things stand, as shares of the screen, and how big the Axebot is (its rig's scale on a screen
    // 1080 high).
    private const float BigSize = 0.31f;
    private const float FightSize = 0.2f;
    private static readonly Vector2 BigSpot = new(0.27f, 0.93f);
    private static readonly Vector2 FightSpot = new(0.2f, 0.8f);
    private const float DummySpot = 0.71f;

    private static readonly Color Cream = new(1f, 0.965f, 0.886f);
    private static readonly Color Gold = new("efc851");
    private static readonly Color Drenched = new(0.17f, 0.15f, 0.22f);
    private static readonly Color Healing = new(0.5f, 0.98f, 0.42f);

    private const string BackPaint = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform sampler2D grain : repeat_enable, filter_linear;
        uniform sampler2D forge : source_color, filter_linear, repeat_disable;
        uniform bool has_forge = false;
        uniform float shown = 1.0;
        uniform float clock = 0.0;
        // The floor: how far down the screen it starts, and how much of it is to be seen.
        uniform float floor_at = 0.8;
        uniform float floor_shown = 0.0;
        // The colour of the weapon, once it is taken, in the light behind everything.
        uniform vec4 weapon : source_color = vec4(0.45, 0.31, 0.68, 1.0);
        uniform float taken = 0.0;
        // How far the lights are up: the weapon is shown off in a lit room, so that black ink can be seen.
        uniform float lit = 0.0;

        void fragment() {
            float n = texture(grain, UV * vec2(1.6, 0.9) + vec2(clock * 0.012, clock * 0.007)).r;
            float m = texture(grain, UV * vec2(0.7, 0.5) - vec2(clock * 0.009, 0.0)).r;
            vec3 room = mix(vec3(0.03, 0.03, 0.05), vec3(0.075, 0.068, 0.11), smoothstep(0.35, 0.7, n * 0.6 + m * 0.4));
            float middle = smoothstep(0.8, 0.0, length((UV - vec2(0.5, 0.52)) * vec2(1.0, 1.3)));
            room += vec3(0.055, 0.045, 0.08) * middle;
            room += weapon.rgb * 0.16 * middle * taken;
            room = mix(room, room * 1.6 + vec3(0.2, 0.185, 0.27), lit);
            float under = smoothstep(floor_at - 0.002, floor_at + 0.002, UV.y);
            vec3 ground = mix(vec3(0.1, 0.092, 0.13), vec3(0.04, 0.038, 0.06), clamp((UV.y - floor_at) / (1.0 - floor_at), 0.0, 1.0));
            ground = mix(ground, ground * 1.5 + vec3(0.25, 0.23, 0.32), lit);
            room = mix(room, ground, under * floor_shown);
            if (has_forge) {
                // Keep the painted floor under the feet as the camera pulls back.
                float y = UV.y < floor_at ? UV.y * 0.82 / floor_at
                    : 0.82 + (UV.y - floor_at) * 0.18 / (1.0 - floor_at);
                vec3 paint = texture(forge, vec2(mix(0.5, UV.x, 0.91 + lit * 0.09), y)).rgb;
                room = room * 0.62 + paint * (0.72 + 0.18 * lit);
            }
            room *= 1.0 - mix(0.55, 0.3, lit) * smoothstep(0.45, 0.95, length(UV - 0.5) * 1.25);
            COLOR = vec4(room, shown);
        }
        """;

    private const string CurtainPaint = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform sampler2D grain : repeat_enable, filter_linear;
        uniform vec4 ink : source_color = vec4(0.0, 0.0, 0.0, 1.0);
        uniform vec4 body : source_color = vec4(0.1, 0.1, 0.1, 1.0);
        uniform vec4 sheen : source_color = vec4(1.0);
        // 0..1: how far down its front has come, and how far its back end has followed.
        uniform float lead = 0.0;
        uniform float trail = 0.0;
        uniform float shape = 1.78;

        void fragment() {
            // It comes down in runs: some columns well ahead of the rest.
            float n = texture(grain, vec2(UV.x * 1.3, 0.3)).r;
            float m = smoothstep(0.5, 0.7, texture(grain, vec2(UV.x * 4.0, 0.7)).r);
            float front = lead * 1.5 - 0.4 + 0.24 * n + 0.13 * m;
            float back = trail * 1.5 - 0.4 + 0.16 * n + 0.2 * m;
            float on = step(UV.y, front) * step(back, UV.y);
            vec2 at = vec2(UV.x * shape, UV.y);
            vec3 colour = mix(ink.rgb, body.rgb, smoothstep(0.5, 0.56, texture(grain, at * 0.7 + vec2(0.0, -lead * 0.3)).r));
            // Wet along its front edge.
            colour = mix(colour, sheen.rgb, 0.8 * step(front - UV.y, 0.012) * step(0.006, front - UV.y) * step(0.4, n));
            COLOR = vec4(colour, on);
        }
        """;

    private const string DiscPaint = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform vec4 ink : source_color = vec4(0.0, 0.0, 0.0, 1.0);
        uniform vec4 body : source_color = vec4(0.1, 0.1, 0.1, 1.0);
        uniform vec4 sheen : source_color = vec4(1.0);
        // The sign on its label: which boss it came from.
        uniform int emblem = 0;
        uniform bool portrait = false;

        float line(vec2 p, vec2 a, vec2 b) {
            vec2 pa = p - a;
            vec2 ba = b - a;
            return length(pa - ba * clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0));
        }

        float sign_of(vec2 p) {
            float far = length(p);
            float turn = atan(p.y, p.x);
            if (emblem == 1) {
                // Falling water: three lines that waver.
                float x = p.x + 0.05 * sin(p.y * 16.0);
                return step(min(abs(x), min(abs(x - 0.21), abs(x + 0.21))), 0.055) * step(abs(p.y), 0.4);
            }
            if (emblem == 2) {
                // Three of a kind.
                float near = min(length(p - vec2(0.0, -0.26)), min(length(p - vec2(-0.25, 0.16)), length(p - vec2(0.25, 0.16))));
                return step(near, 0.135);
            }
            if (emblem == 3) {
                // Antlers.
                vec2 q = vec2(abs(p.x), p.y);
                float near = min(line(q, vec2(0.0, 0.4), vec2(0.3, -0.3)),
                    min(line(q, vec2(0.15, 0.05), vec2(0.42, -0.04)), line(q, vec2(0.24, -0.16), vec2(0.1, -0.4))));
                return step(near, 0.05);
            }
            if (emblem == 4) {
                // A closed eye, lashes down.
                vec2 q = vec2(abs(p.x), p.y);
                float lid = step(abs(length(p - vec2(0.0, -0.24)) - 0.44), 0.05) * step(0.0, p.y);
                float lash = step(min(line(q, vec2(0.0, 0.25), vec2(0.0, 0.43)), line(q, vec2(0.21, 0.2), vec2(0.29, 0.37))), 0.04);
                return max(lid, lash);
            }
            if (emblem == 5) {
                // A flame.
                float bowl = step(length(p - vec2(0.0, 0.14)), 0.25);
                float tip = step(p.y, 0.14) * step(-0.46, p.y) * step(abs(p.x), 0.25 * (p.y + 0.46) / 0.6);
                return max(bowl, tip) * step(0.11, length(p - vec2(0.0, 0.2)));
            }
            if (emblem == 6) {
                // A pincer, open at the top.
                return step(0.22, far) * step(far, 0.42) * step(0.55, abs(turn + 1.5708));
            }
            if (emblem == 7) {
                // An open eye.
                return step(length(p - vec2(0.0, 0.36)), 0.54) * step(length(p + vec2(0.0, 0.36)), 0.54) * step(0.21, far);
            }
            if (emblem == 8) {
                // A ring of teeth.
                float tooth = 1.0 - abs(fract(turn / 6.2832 * 7.0) - 0.5) * 2.0;
                return step(far, 0.47) * step(0.41 - 0.21 * tooth, far);
            }
            // A crescent.
            return step(length(p - vec2(-0.03, 0.0)), 0.5) * step(0.42, length(p - vec2(0.2, -0.08)));
        }

        void fragment() {
            // A record with a hole through it: a pale rim, grooves, and a sign for its label.
            vec2 p = UV * 2.0 - 1.0;
            float far = length(p);
            float disc = smoothstep(1.0, 0.97, far) * smoothstep(0.1, 0.13, far);
            vec3 colour = mod(far * 14.0, 2.0) < 1.0 ? ink.rgb : body.rgb;
            colour = far > 0.86 && far < 0.94 ? sheen.rgb : colour;
            colour = far < 0.56 ? ink.rgb : colour;
            if (portrait) {
                // A lighter enamel centre for the boss portrait, with a narrow metal lip.
                colour = mix(colour, mix(body.rgb, sheen.rgb, 0.54 - 0.19 * p.y), 1.0 - smoothstep(0.64, 0.67, far));
                colour = mix(colour, sheen.rgb, 1.0 - smoothstep(0.012, 0.026, abs(far - 0.67)));
                disc = smoothstep(1.0, 0.97, far);
            } else {
                colour = mix(colour, sheen.rgb, sign_of(p) * step(0.16, far));
            }
            colour += sheen.rgb * pow(abs(dot(normalize(p + 0.0001), vec2(0.6, 0.8))), 16.0) * 0.22 * step(0.68, far);
            COLOR = vec4(colour, disc);
        }
        """;

    private static readonly StringName Shown = "shown";
    private static readonly StringName ClockName = "clock";
    private static readonly StringName FloorAt = "floor_at";
    private static readonly StringName FloorShown = "floor_shown";
    private static readonly StringName Taken = "taken";
    private static readonly StringName LitName = "lit";
    private static readonly StringName Lead = "lead";
    private static readonly StringName Trail = "trail";
    private static readonly StringName ShapeName = "shape";

    // Use the dummy rig directly. Its game scene is a plain Node2D and cannot be cast to NCreatureVisuals.
    internal sealed class Dummy
    {
        public const float Height = 412f;
        public readonly Node2D Node = new() { Visible = false };
        private readonly Node2D _sprite;
        public float HitAt = -1f;
        public float RecoverAt = -1f;
        public Node2D? Prop;
        public bool Stomped;

        private Dummy(Node2D sprite)
        {
            _sprite = sprite;
            sprite.Scale = Vector2.One * 0.34f;
            sprite.Position = Vector2.Up * 29f;
            Node.AddChild(sprite);
            React(false);
        }

        public static Dummy? Create()
        {
            if (AxebotRig.CreateSprite("battleworn_dummy/battleworn_dummy", "battleworn_dummy_skel_data.tres") is not { } sprite)
            {
                return null;
            }
            if (sprite.Call("get_skeleton").AsGodotObject() is { } skeleton
                && skeleton.Call("get_data").AsGodotObject()?.Call("find_skin", "v2").AsGodotObject() is { } skin)
            {
                skeleton.Call("set_skin", skin);
                skeleton.Call("set_slots_to_setup_pose");
            }
            return new Dummy(sprite);
        }

        public void React(bool hurt)
        {
            _sprite.Call("get_animation_state").AsGodotObject()?.Call("set_animation", hurt ? "hurt" : "idle_loop", !hurt, 0);
        }
    }

    private readonly WeaponKit _kit;
    private readonly BrewLook _stuff;
    private readonly EruptionBrew[] _brews;
    private readonly PaintJob _paint;
    private readonly PaintJob _inkPaint = new();
    private readonly AxebotRig? _buddy;
    private readonly Node2D[] _cards = [];
    private readonly Node2D? _targetBadge;
    private readonly Sprite2D? _surgeShield;
    private readonly Node2D? _benefitBadge;
    private float _healedAt = -1f;
    private readonly AxebotRig? _rig;
    private readonly AxebotMoves? _moves;
    private readonly Dummy? _dummy;
    private readonly RandomNumberGenerator _random = new();
    private readonly Action _onFrame;

    private readonly ColorRect _back;
    private readonly ShaderMaterial _backPaint;
    private readonly Node2D _stage = new();
    private readonly Node2D _discNode = new() { Visible = false };
    private readonly Sprite2D _disc;
    private readonly Sprite2D _discGlow;
    private readonly CpuParticles2D _dust;
    private readonly ColorRect _flash;
    private readonly Control _banner;
    private readonly Label _name;
    private readonly Control _plaque = new() { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
    private readonly TextureRect? _portrait;
    private readonly RichTextLabel _words;
    private readonly Label _skip;
    private readonly ColorRect _curtain;
    private readonly ShaderMaterial _curtainPaint;

    private Vector2 _screen;
    private float _k = 1f;
    private float _clock = -1f;
    private float _last;
    private float _wipeAt;
    private float _shake;
    private bool _flooded;
    private bool _covered;
    private bool _done;
    private Vector2 _discFrom;

    public Control Root { get; } = new() { MouseFilter = Control.MouseFilterEnum.Stop };

    /// <summary>The moments of the show as they pass, for sounds: "banner", "land", "disc", "open", "slam",
    /// "surge", "name", "enemies", "erupt", "burst", "dry", "shut", "flood", "covered", "done"; and, for the
    /// weapons that have them, "stomp" (the companion lands on somebody), "card", "heal".</summary>
    public event Action<string>? Beat;

    /// <summary>The ink has the whole screen: what lies under the show may be changed unseen.</summary>
    public event Action? Covered;

    /// <summary>It is over: free <see cref="Root"/>.</summary>
    public event Action? Done;

    /// <param name="texts">The words.</param>
    /// <param name="look">The game's ribbon and font, and the grate's picture.</param>
    /// <param name="kit">Which weapon it is.</param>
    /// <param name="owned">The brews of the discs already in the furnace, oldest first: they come out with the
    /// new one when it is shown off.</param>
    /// <param name="paint">The Axebot's paint.</param>
    /// <param name="head">The head it wears, if not its own.</param>
    public WeaponGetShow(WeaponGetTexts texts, WeaponGetLook look, WeaponKit kit, IReadOnlyList<EruptionBrew> owned,
        PaintJob paint, Texture2D? head, DollSkin? skin = null)
    {
        _kit = kit;
        _paint = paint;
        _stuff = BrewLook.Of(kit.Brew, FurnacePalette.From(kit.Colour));
        _brews = owned.Where(brew => brew != kit.Brew).Append(kit.Brew).ToArray();
        _wipeAt = EruptAt + GreatEruption.Length + kit.Act switch
        {
            WeaponAct.Buddy => 1.05f,
            WeaponAct.Sleep => 1.5f,
            WeaponAct.Pierce => 1f,
            WeaponAct.Lore => 1.1f,
            WeaponAct.Devour => 1.12f,
            WeaponAct.Wash or WeaponAct.Launch => 0.6f,
            _ => 0.75f
        };
        _random.Randomize();
        MoveArt art = new();
        Root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // The glow the Axebot's body takes on: its own, turned round the wheel until it is nearest the
        // weapon's colour.
        float turn = Enumerable.Range(0, 100).Select(i => i / 100f)
            .MinBy(turns => HueApart(PaintJob.Turn(FurnacePalette.FactoryGlow, turns), kit.Colour));
        _inkPaint.CopyFrom(paint);
        _inkPaint.Inner = turn;

        _backPaint = new ShaderMaterial { Shader = new Shader { Code = BackPaint } };
        _backPaint.SetShaderParameter("grain", art.Noise);
        _backPaint.SetShaderParameter("weapon", kit.Colour);
        if (look.Forge != null)
        {
            _backPaint.SetShaderParameter("forge", look.Forge);
            _backPaint.SetShaderParameter("has_forge", true);
        }
        _back = Fill(new ColorRect { Material = _backPaint });
        Root.AddChild(_back);
        Root.AddChild(_stage);

        _dummy = Dummy.Create();
        if (_dummy != null)
        {
            _stage.AddChild(_dummy.Node);
        }
        else
        {
            // Keep the reward and its description if a future game build moves the rig.
            _wipeAt = PullAt;
        }

        _rig = AxebotRig.Create();
        if (_rig != null)
        {
            _rig.Node.Visible = false;
            _stage.AddChild(_rig.Node);
            _rig.SetPaint(paint);
            _rig.PrepareHead();
            _rig.SetHead(head);
            _rig.SetSkin(skin);
            _moves = AxebotMoves.Attach(_rig.Node, look.HatchDoor, _rig.BodyPaint);
            _moves?.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, paint.Inner));
            if (_moves != null)
            {
                _moves.DiscIntake.Beat += beat =>
                {
                    if (beat is "open" or "slam")
                    {
                        Tell(beat);
                        _shake = Mathf.Max(_shake, beat == "slam" ? 9f : 4f);
                    }
                };
                _moves.GreatEruption.Beat += beat =>
                {
                    if (beat is "burst" or "dry" or "slam")
                    {
                        Tell(beat == "slam" ? "shut" : beat);
                        _shake = Mathf.Max(_shake, beat == "burst" ? 20f : beat == "slam" ? 6f : 0f);
                    }
                };
            }
        }

        _dust = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Explosiveness = 0.9f, Amount = 22, Lifetime = 0.6f, Texture = art.Soft,
            Direction = Vector2.Up, Spread = 88f, Gravity = new Vector2(0f, -40f), InitialVelocityMin = 120f,
            InitialVelocityMax = 620f, DampingMin = 500f, DampingMax = 900f, ScaleAmountMin = 0.7f, ScaleAmountMax = 1.6f,
            ScaleAmountCurve = MoveKit.Shape((0f, 0.4f), (0.4f, 1f), (1f, 1.2f)),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.2f, 1f],
                Colors = [new Color(0.4f, 0.38f, 0.46f, 0f), new Color(0.4f, 0.38f, 0.46f, 0.4f), new Color(0.4f, 0.38f, 0.46f, 0f)]
            }
        };
        _stage.AddChild(_dust);

        // Extra props for each demonstration.
        Color pale = kit.DiscPale;
        Color dark = new(0.1f, 0.07f, 0.05f);
        switch (kit.Act)
        {
            case WeaponAct.Buddy:
                // The companion: a small Axebot in the same paint.
                _buddy = AxebotRig.Create();
                if (_buddy != null)
                {
                    _buddy.Node.Visible = false;
                    _buddy.SetPaint(paint);
                    _buddy.SetSkin(skin);
                    _stage.AddChild(_buddy.Node);
                }

                break;
            case WeaponAct.Launch when _dummy != null:
                _dummy.Prop = look.Star is { } star
                    ? new Sprite2D
                    {
                        Texture = star, Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }
                    }
                    : Flat(pale, new(0f, -60f), new(9f, -9f), new(60f, 0f), new(9f, 9f), new(0f, 60f), new(-9f, 9f), new(-60f, 0f), new(-9f, -9f));
                break;
            case WeaponAct.Wash when look.Shield != null:
                _surgeShield = new Sprite2D { Texture = look.Shield, Visible = false };
                _stage.AddChild(_surgeShield);
                break;
            case WeaponAct.Pierce when _dummy != null:
                if (look.Shield is { } shieldArt)
                {
                    _dummy.Prop = new Node2D();
                    _dummy.Prop.AddChild(new Sprite2D { Texture = shieldArt, Scale = Vector2.One * (164f / shieldArt.GetHeight()) });
                }
                else
                {
                    Vector2[] rim = [new(-56f, -72f), new(56f, -72f), new(56f, 8f), new(0f, 82f), new(-56f, 8f)];
                    _dummy.Prop = Flat(new Color(0.42f, 0.55f, 0.76f), rim);
                    _dummy.Prop.AddChild(Rim(new Color(0.84f, 0.91f, 1f), 9f, rim));
                }
                break;
            case WeaponAct.Lore:
                // Two cards from the draw pile, then the energy refund.
                _cards = new Node2D[2];
                for (int i = 0; i < _cards.Length; i++)
                {
                    if (look.Panel is { } panel && look.CardEmblem is { } emblem)
                    {
                        _cards[i] = new Node2D();
                        _cards[i].AddChild(new Sprite2D { Texture = panel, Scale = new Vector2(116f, 156f) / panel.GetSize() });
                        _cards[i].AddChild(new Sprite2D { Texture = emblem, Scale = Vector2.One * (78f / emblem.GetWidth()) });
                        continue;
                    }
                    Vector2[] rim = [new(-48f, -66f), new(48f, -66f), new(48f, 66f), new(-48f, 66f)];
                    Node2D card = Flat(kit.DiscBody, rim);
                    card.AddChild(Rim(pale, 8f, rim));
                    card.AddChild(Flat(kit.Colour, new(0f, -30f), new(20f, 0f), new(0f, 30f), new(-20f, 0f)));
                    card.Visible = false;
                    _cards[i] = card;
                }

                break;
            case WeaponAct.Devour when _dummy != null:
                Sprite2D mote = new() { Texture = art.Soft, Modulate = Healing };
                mote.AddChild(new Sprite2D { Texture = art.Lump, Modulate = new Color(0.86f, 1f, 0.8f), Scale = Vector2.One * 0.61f });
                _dummy.Prop = mote;
                break;
        }

        // Time the start-of-combat effect separately from the on-hit effects.
        _benefitBadge = kit.Act switch
        {
            WeaponAct.Guard => Badge(look.BlockIcon, "6", Cream, true),
            WeaponAct.Launch => Badge(look.StrengthIcon, "+1", Cream),
            WeaponAct.Lore => Badge(look.EnergyIcon, "+1", Cream),
            WeaponAct.Drench => Badge(look.Slippery, "1", Cream),
            WeaponAct.Devour => Badge(look.Heal, "+4", Healing),
            _ => null
        };
        _targetBadge = kit.Act switch
        {
            WeaponAct.Drench => Badge(look.Weak, "2", Cream),
            WeaponAct.Sleep => Badge(look.StrengthIcon, "-2", new Color("ff9583")),
            WeaponAct.Buddy => Badge(null, "6", new Color("ffbb77")),
            _ => null
        };

        Node2D Badge(Texture2D? texture, string value, Color tint, bool centred = false)
        {
            Node2D badge = new() { Visible = false };
            if (texture != null)
            {
                badge.AddChild(new Sprite2D
                {
                    Texture = texture, Scale = Vector2.One * (88f / Mathf.Max(texture.GetWidth(), texture.GetHeight()))
                });
            }

            Label amount = Letter(value, look.Font, tint, dark);
            amount.AddThemeFontSizeOverride("font_size", texture == null ? 58 : 40);
            amount.AddThemeConstantOverride("outline_size", 8);
            amount.Size = new Vector2(110f, 66f);
            amount.Position = centred || texture == null ? new Vector2(-55f, -30f) : new Vector2(-22f, -4f);
            amount.HorizontalAlignment = HorizontalAlignment.Center;
            amount.VerticalAlignment = VerticalAlignment.Center;
            badge.AddChild(amount);
            _stage.AddChild(badge);
            return badge;
        }

        foreach (Node2D node in _cards.Append(_dummy?.Prop).OfType<Node2D>())
        {
            node.Visible = false;
            _stage.AddChild(node);
        }

        // The disc: a glow behind it, and the record itself, turned edge-on and round again as it spins.
        ShaderMaterial discPaint = new() { Shader = new Shader { Code = DiscPaint } };
        discPaint.SetShaderParameter("ink", kit.DiscDark);
        discPaint.SetShaderParameter("body", kit.DiscBody);
        discPaint.SetShaderParameter("sheen", kit.DiscPale);
        discPaint.SetShaderParameter("emblem", kit.Emblem);
        _discGlow = new Sprite2D
        {
            Texture = art.Soft, Modulate = new Color(kit.Colour, 0.75f),
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }
        };
        _disc = new Sprite2D { Texture = art.Soft, Material = discPaint };
        _discNode.AddChild(_discGlow);
        _discNode.AddChild(_disc);
        if (look.Portrait is { } portrait)
        {
            discPaint.SetShaderParameter("portrait", true);
            // Only the rim spins. Hold the boss upright while the coin faces the player.
            _discNode.AddChild(new Sprite2D { Texture = portrait, Name = "Boss" });
        }
        _stage.AddChild(_discNode);

        _flash = Fill(new ColorRect { Color = Colors.Transparent });
        Root.AddChild(_flash);

        // The ribbon and what is written on it, as the game writes on its own.
        _banner = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        if (look.Banner != null)
        {
            _banner.AddChild(Fill(new TextureRect
            {
                Texture = look.Banner, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
            }));
        }
        else
        {
            _banner.AddChild(Fill(new ColorRect { Color = new Color(0.62f, 0.5f, 0.36f) }));
        }

        Label title = Fill(new Label
        {
            Text = texts.Banner, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        });
        title.Name = "Title";
        Style(title, look.Font, Cream, new Color(0.29f, 0.235f, 0.165f, 0.75f));
        _banner.AddChild(title);
        Root.AddChild(_banner);

        Root.AddChild(_plaque);
        if (look.Panel != null)
        {
            _plaque.AddChild(Fill(new NinePatchRect
            {
                Texture = look.Panel, PatchMarginLeft = 104, PatchMarginRight = 104,
                PatchMarginTop = 104, PatchMarginBottom = 104, AxisStretchVertical = NinePatchRect.AxisStretchMode.Tile
            }));
        }
        if (look.Portrait != null)
        {
            _portrait = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Texture = look.Portrait,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _plaque.AddChild(_portrait);
        }
        _name = new Label
        {
            Text = texts.Name, MouseFilter = Control.MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center
        };
        Style(_name, look.Font, Gold, new Color("191722"));
        _plaque.AddChild(_name);
        _words = new RichTextLabel
        {
            BbcodeEnabled = true, Text = texts.Description, FitContent = true, ScrollActive = false,
            MouseFilter = Control.MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        if (look.Font != null)
        {
            _words.AddThemeFontOverride("normal_font", look.Font);
        }

        _words.AddThemeColorOverride("default_color", Cream);
        _words.AddThemeColorOverride("font_outline_color", new Color(0.1f, 0.07f, 0.05f));
        _words.AddThemeConstantOverride("line_separation", 5);
        _plaque.AddChild(_words);

        _skip = new Label { Text = texts.Skip, MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Right };
        Style(_skip, look.Font, new Color(Cream, 0.78f), new Color(0.1f, 0.07f, 0.05f, 0.5f));
        Root.AddChild(_skip);

        _curtainPaint = new ShaderMaterial { Shader = new Shader { Code = CurtainPaint } };
        _curtainPaint.SetShaderParameter("grain", art.Noise);
        _curtainPaint.SetShaderParameter("ink", _stuff.Body);
        _curtainPaint.SetShaderParameter("body", _stuff.Core);
        _curtainPaint.SetShaderParameter("sheen", _stuff.Sheen);
        _curtain = Fill(new ColorRect { Material = _curtainPaint, Visible = false });
        Root.AddChild(_curtain);

        Root.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true })
            {
                Skip();
            }
        };

        _onFrame = Frame;
        Root.TreeEntered += () => Root.GetTree().ProcessFrame += _onFrame;
        Root.TreeExiting += () => Root.GetTree().ProcessFrame -= _onFrame;
    }

    /// <summary>Goes straight to the ink that ends it.</summary>
    public void Skip()
    {
        if (_clock > 0.6f && _clock < _wipeAt)
        {
            _wipeAt = _clock;
        }
    }

    private static T Fill<T>(T control) where T : Control
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        control.MouseFilter = Control.MouseFilterEnum.Ignore;
        return control;
    }

    private static void Style(Label label, Font? font, Color colour, Color outline)
    {
        if (font != null)
        {
            label.AddThemeFontOverride("font", font);
        }

        label.AddThemeColorOverride("font_color", colour);
        label.AddThemeColorOverride("font_outline_color", outline);
    }

    /// <summary>A flat shape, in pixels on a screen 1080 high.</summary>
    private static Polygon2D Flat(Color colour, params Vector2[] points) => new() { Polygon = points, Color = colour };

    /// <summary>A closed line round a shape.</summary>
    private static Line2D Rim(Color colour, float width, Vector2[] points) =>
        new() { Points = points, Closed = true, DefaultColor = colour, Width = width, JointMode = Line2D.LineJointMode.Round };

    private static Label Letter(string text, Font? font, Color colour, Color outline)
    {
        Label letter = new() { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        Style(letter, font, colour, outline);
        return letter;
    }

    private static float HueApart(Color a, Color b)
    {
        float apart = Mathf.Abs(a.H - b.H);
        return Mathf.Min(apart, 1f - apart);
    }

    private void Tell(string beat) => Beat?.Invoke(beat);

    private bool Crossed(float moment) => _last < moment && _clock >= moment;

    /// <summary>Sizes everything to the screen, once it is known.</summary>
    private void Lay()
    {
        _screen = Root.Size;
        _k = _screen.Y / 1080f;
        float k = _k;

        _banner.Size = new Vector2(760f, 188f) * k;
        Label title = _banner.GetNode<Label>("Title");
        title.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(46f * k));
        title.AddThemeConstantOverride("outline_size", Mathf.RoundToInt(16f * k));
        // The ribbon's face sits above the middle of its picture.
        title.OffsetBottom = -44f * k;

        // Measure translated titles before placing the description. The panel scales as one piece,
        // keeping its painted corners and text margins in the same proportions on smaller windows.
        float width = Mathf.Min(916f, 0.49f * _screen.X / k);
        float inset = _portrait == null ? 88f : 202f;
        float available = width - inset - 78f;
        Font face = _name.GetThemeFont("font");
        float titleWidth = face.GetStringSize(_name.Text, fontSize: 72).X;
        int size = Mathf.FloorToInt(72f * Mathf.Min(1f, available / Mathf.Max(1f, titleWidth)));
        _name.AddThemeFontSizeOverride("font_size", Mathf.Max(1, size));
        _name.AddThemeConstantOverride("outline_size", 12);
        _name.Position = new Vector2(inset, 68f);
        _name.Size = new Vector2(available, 100f);
        if (_portrait != null)
        {
            _portrait.Position = new Vector2(82f, 68f);
            _portrait.Size = new Vector2(100f, 100f);
        }
        _words.AddThemeFontSizeOverride("normal_font_size", 36);
        _words.AddThemeConstantOverride("outline_size", 7);
        _words.Size = new Vector2(width - 176f, 10f);
        _plaque.Size = new Vector2(width, 260f + Mathf.Max(90f, _words.GetContentHeight()));
        _plaque.Scale = Vector2.One * k;
        _skip.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(24f * k));
        _skip.AddThemeConstantOverride("outline_size", Mathf.RoundToInt(6f * k));
        _skip.Size = new Vector2(600f * k, 40f * k);
        _skip.Position = _screen - new Vector2(640f, 70f) * k;

        _disc.Scale = Vector2.One * (190f * k / _disc.Texture.GetSize().X);
        if (_discNode.GetNodeOrNull<Sprite2D>("Boss") is { } boss)
        {
            boss.Scale = Vector2.One * (106f * k / boss.Texture.GetSize().X);
        }
        _discGlow.Scale = Vector2.One * (520f * k / _discGlow.Texture.GetSize().X);
        _dust.Scale = Vector2.One * k;
        _curtainPaint.SetShaderParameter(ShapeName, _screen.X / _screen.Y);
        _discFrom = new Vector2(_screen.X * 1.06f, _screen.Y * 0.16f);
    }

    private void Frame()
    {
        if (_done)
        {
            return;
        }

        try
        {
            Step();
        }
        catch (Exception exception)
        {
            // It lies over the whole game and takes every click: if it breaks, it must get out of the way.
            GD.PushError($"The weapon get show broke and was ended: {exception}");
            _done = true;
            Root.Visible = false;
            Root.MouseFilter = Control.MouseFilterEnum.Ignore;
            Covered?.Invoke();
            Done?.Invoke();
        }
    }

    private void Step()
    {
        if (_clock < 0f)
        {
            if (Root.Size.Y < 1f)
            {
                return;
            }

            Lay();
            _clock = 0f;
            _last = -1f;
        }
        else
        {
            _last = _clock;
            _clock += (float)Root.GetProcessDeltaTime();
        }

        float t = _clock;
        float k = _k;

        // The room.
        float pull = MoveCurve.Shape(Mathf.Clamp((t - PullAt) / PullFor, 0f, 1f), Ease.InOut);
        _backPaint.SetShaderParameter(Shown, _covered ? 0f : Mathf.Clamp(t / 0.25f, 0f, 1f));
        _backPaint.SetShaderParameter(ClockName, t);
        _backPaint.SetShaderParameter(FloorAt, Mathf.Lerp(BigSpot.Y, FightSpot.Y, pull) - 0.035f);
        _backPaint.SetShaderParameter(FloorShown, 0.35f + 0.65f * pull);
        _backPaint.SetShaderParameter(Taken, Mathf.Clamp((t - SurgeAt) / 0.3f, 0f, 1f));
        _backPaint.SetShaderParameter(LitName, pull);

        _shake = Mathf.Max(0f, _shake - 60f * (float)Root.GetProcessDeltaTime());
        _stage.Position = new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * _shake * k;

        // The ribbon drops in and stays.
        float dropped = MoveCurve.Shape(Mathf.Clamp((t - BannerAt) / 0.38f, 0f, 1f), Ease.Back);
        _banner.Position = new Vector2((_screen.X - _banner.Size.X) * 0.5f, Mathf.Lerp(-_banner.Size.Y, 36f * k, dropped));
        if (Crossed(BannerAt))
        {
            Tell("banner");
        }

        Hero(t, pull);
        Disc(t);
        Words(t);
        Target(t);
        Extras(t);

        // The power coming through lights the whole room for a moment, in the weapon's colour.
        float lit = (t - SurgeAt) / 0.32f;
        _flash.Color = lit is >= 0f and < 1f
            ? new Color(_kit.Colour.Lerp(Colors.White, 0.25f), 0.5f * (1f - lit) * (1f - lit))
            : Colors.Transparent;

        if (Crossed(SurgeAt))
        {
            _rig?.SetPaint(_inkPaint);
            _moves?.SetGlow(_kit.Colour);
            _shake = Mathf.Max(_shake, 22f);
            Tell("surge");
        }

        _skip.Visible = t > 0.8f && t < _wipeAt;
        Wipe(t);
    }

    private void Hero(float t, float pull)
    {
        if (_rig == null)
        {
            return;
        }

        float k = _k;
        float size = Mathf.Lerp(BigSize, FightSize, pull) * k;
        Vector2 spot = BigSpot.Lerp(FightSpot, pull) * _screen;
        // Dropped in from above; heavy when it lands.
        float fallen = Mathf.Clamp((t - HeroAt) / HeroFalls, 0f, 1f);
        float landed = t - (HeroAt + HeroFalls);
        float squash = landed >= 0f ? Mathf.Exp(-landed * 11f) * Mathf.Cos(landed * 20f) : 0f;
        _rig.Node.Visible = t >= HeroAt;
        _rig.Node.Position = spot + new Vector2(0f, -1.25f * _screen.Y * (1f - fallen * fallen));
        _rig.Node.Scale = new Vector2(-size * (1f + 0.1f * squash), size * (1f - 0.14f * squash));
        if (Crossed(HeroAt + HeroFalls))
        {
            _dust.Position = spot;
            _dust.Restart();
            _dust.Emitting = true;
            _shake = Mathf.Max(_shake, 16f);
            Tell("land");
        }

        if (Crossed(IntakeAt))
        {
            _moves?.DiscIntake.Start();
        }

        // The Axebot is the better for what it swallowed: it lights up green for a moment.
        float healed = _healedAt < 0f ? 0f : Mathf.Exp(-(t - _healedAt) * 8f);
        _rig.Node.Modulate = Colors.White.Lerp(new Color(0.7f, 1.4f, 0.68f), 0.6f * healed);

        if (Crossed(EruptAt) && _moves != null && _dummy != null)
        {
            // Aim past the dummy only for the piercing beam. All other attacks stop at the target.
            Vector2 aim = _kit.Act == WeaponAct.Pierce
                ? new Vector2(1.25f * _screen.X, FightSpot.Y * _screen.Y + 108f * _k)
                : Stands(_kit.Act == WeaponAct.Wash ? 0.32f : 0.55f);
            _moves.PlayGreatEruption(Root.GetGlobalTransform() * aim, _brews);
            Tell("erupt");
        }
    }

    private Vector2 Stands(float up) =>
        new(DummySpot * _screen.X, _screen.Y * FightSpot.Y - up * Dummy.Height * _k);

    private void Disc(float t)
    {
        float k = _k;
        float gone = IntakeAt + DiscIntake.TakeTime;
        _discNode.Visible = t >= DiscAt && t < gone && _rig != null;
        if (!_discNode.Visible || _moves == null)
        {
            return;
        }

        if (Crossed(DiscAt))
        {
            Tell("disc");
        }

        Vector2 mouth = _moves.DiscIntake.MouthGlobal - _stage.Position;
        Vector2 hover = mouth + new Vector2(330f, -150f) * k;
        float came = MoveCurve.Shape(Mathf.Clamp((t - DiscAt) / (DiscHovers - DiscAt), 0f, 1f), Ease.Out);
        Vector2 at = _discFrom.Lerp(hover, came) + new Vector2(0f, -170f * k * Mathf.Sin(came * Mathf.Pi));
        at += new Vector2(0f, Mathf.Sin(t * 5f) * 9f * k * came);
        // Spinning like a tossed coin, slower and slower, until it faces us.
        float turns = (1f - came) * (1f - came) * 9f;
        float face = Mathf.Cos(turns * Mathf.Tau);
        float size = 1f;
        // Drawn in: off its place, faster and faster, smaller, spinning flat.
        float drawn = Mathf.Clamp((t - (IntakeAt + 0.26f)) / (gone - (IntakeAt + 0.26f)), 0f, 1f);
        if (drawn > 0f)
        {
            float pulled = drawn * drawn;
            at = at.Lerp(mouth, pulled);
            size = Mathf.Lerp(1f, 0.3f, pulled);
            face = Mathf.Cos(drawn * drawn * 5f * Mathf.Tau);
        }

        _discNode.Position = at;
        _discNode.Scale = new Vector2(size * (Mathf.Abs(face) < 0.06f ? 0.06f * (face < 0f ? -1f : 1f) : face), size);
        _disc.Rotation = t * 1.4f;
        _discGlow.Modulate = new Color(_kit.Colour, 0.6f + 0.2f * Mathf.Sin(t * 9f));
    }

    private void Words(float t)
    {
        float k = _k;
        float away = 1f - Mathf.Clamp((t - PullAt) / 0.3f, 0f, 1f);
        float written = Mathf.Clamp((t - NameAt) / 0.22f, 0f, 1f);
        _plaque.Visible = t >= NameAt && away > 0f;
        if (!_plaque.Visible)
        {
            return;
        }
        if (Crossed(NameAt))
        {
            Tell("name");
        }

        float enter = MoveCurve.Shape(written, Ease.Out);
        _plaque.Position = new Vector2(_screen.X * 0.73f, _screen.Y * 0.51f)
            - _plaque.Size * k * 0.5f + new Vector2(46f * (1f - enter), -18f * (1f - away)) * k;
        _plaque.Modulate = new Color(1f, 1f, 1f, written * away);
        float told = MoveCurve.Shape(Mathf.Clamp((t - NameAt - 0.12f) / 0.24f, 0f, 1f), Ease.Out);
        _words.Position = new Vector2(88f, 182f + 12f * (1f - told));
        _words.Modulate = new Color(1f, 1f, 1f, told);
    }

    private void Target(float t)
    {
        if (_dummy is not { } victim)
        {
            return;
        }

        float k = _k;
        float height = Dummy.Height * k;
        if (Crossed(PullAt + 0.15f))
        {
            Tell("enemies");
        }

        float hit = _kit.Act == WeaponAct.Pierce ? 0.49f : GreatEruption.HitTime;
        if (Crossed(EruptAt + hit))
        {
            victim.HitAt = t;
            victim.React(true);
            victim.RecoverAt = t + 0.38f;
            _shake = Mathf.Max(_shake, _kit.Act == WeaponAct.Launch ? 17f : 9f);
        }

        if (victim.RecoverAt >= 0f && t >= victim.RecoverAt)
        {
            victim.React(false);
            victim.RecoverAt = -1f;
        }

        // Roll in from the right and rock to a stop.
        float since = t - (PullAt + 0.15f);
        float come = MoveCurve.Shape(Mathf.Clamp(since / 0.5f, 0f, 1f), Ease.Out);
        bool seen = since >= 0f;
        Vector2 stands = Stands(0f);
        Vector2 at = new(Mathf.Lerp(_screen.X + 0.3f * _screen.Y, stands.X, come), stands.Y);
        float tip = since is >= 0.5f and < 1.1f ? -5f * Mathf.Exp(-(since - 0.5f) * 7f) * Mathf.Cos((since - 0.5f) * 22f) : since < 0.5f && since >= 0f ? 5f * come : 0f;
        Vector2 size = Vector2.One * k;
        Color tint = Colors.White;
        Vector2 middle = stands + new Vector2(0f, -0.5f * height);

        if (victim.HitAt >= 0f)
        {
            // A flash of the brew colour and a short recoil over the Spine hurt clip.
            float wet = t - victim.HitAt;
            float sent = Mathf.Exp(-wet * 5f);
            Vector2 rattle = new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * 7f * k * Mathf.Max(0f, 1f - wet / 0.30f);
            // (Ink blackens; anything else lights it up in its own colour.)
            Color lit = _stuff.Body * (1.55f / Mathf.Max(0.2f, Mathf.Max(_stuff.Body.R, Mathf.Max(_stuff.Body.G, _stuff.Body.B))));
            Color struck = _kit.Act == WeaponAct.Drench ? Drenched : lit;
            tint = Colors.White.Lerp(new Color(struck, Colors.White.A), 0.8f * Mathf.Exp(-wet * 4.5f));
            at += new Vector2(40f * k * sent, 0f) + rattle;
            tip += 9f * sent;

            switch (_kit.Act)
            {
                case WeaponAct.Drench:
                {
                    // Weakened: it sags, and stays sagged.
                    float sag = MoveCurve.Shape(Mathf.Clamp((wet - 0.35f) / 0.5f, 0f, 1f), Ease.InOut);
                    tip += -7f * sag + 1.5f * sag * Mathf.Sin(t * 3.1f);
                    size *= new Vector2(1f + 0.05f * sag, 1f - 0.09f * sag);
                    break;
                }
                case WeaponAct.Wash:
                    // Off its feet and away on the flood, turning over as it goes.
                    at += new Vector2((wet * wet * 2600f + wet * 420f) * k, -Mathf.Abs(Mathf.Sin(wet * 8f)) * 30f * k * Mathf.Min(1f, wet * 3f));
                    tip += 170f * wet;
                    break;
                case WeaponAct.Buddy:
                {
                    // Landed on from above: flat for a moment, then never quite as tall again.
                    float stomped = t - (EruptAt + StompAfter);
                    if (stomped >= 0f)
                    {
                        float flat = Mathf.Exp(-stomped * 6f) * Mathf.Cos(stomped * 17f);
                        size *= new Vector2(1.07f + 0.3f * flat, 0.85f - 0.42f * flat);
                        if (!victim.Stomped)
                        {
                            victim.Stomped = true;
                            _shake = Mathf.Max(_shake, 13f);
                            victim.React(true);
                            victim.RecoverAt = t + 0.36f;
                            Tell("stomp");
                        }
                    }

                    break;
                }
                case WeaponAct.Launch:
                {
                    // Into the sky, spinning, smaller and smaller; and a twinkle where it went.
                    at += new Vector2(560f, -2700f) * k * wet;
                    tip += 900f * wet;
                    size *= 1f / (1f + 2.4f * wet);
                    seen = wet < 0.5f;
                    float twinkle = (wet - 0.5f) / 0.28f;
                    if (victim.Prop is { } star)
                    {
                        star.Visible = twinkle is >= 0f and < 1f;
                        star.Position = new Vector2(stands.X + 300f * k, 0.09f * _screen.Y);
                        star.Scale = Vector2.One * k * 1.1f * Mathf.Sin(Mathf.Clamp(twinkle, 0f, 1f) * Mathf.Pi);
                        star.Rotation = twinkle * 0.8f;
                    }

                    break;
                }
                case WeaponAct.Sleep:
                {
                    // The strength goes out of it: smaller, and it nods off where it stands.
                    float sag = MoveCurve.Shape(Mathf.Clamp((wet - 0.3f) / 0.7f, 0f, 1f), Ease.InOut);
                    size *= Mathf.Lerp(1f, 0.8f, sag) * new Vector2(1f + 0.04f * sag, 1f - 0.07f * sag);
                    tip += -13f * sag + 2.4f * sag * Mathf.Sin(t * 2.2f);
                    break;
                }
                case WeaponAct.Pierce:
                {
                    // Thrown back from behind its shield, and over on to its back.
                    float thrown = 1f - Mathf.Exp(-wet * 6f);
                    float over = MoveCurve.Shape(Mathf.Clamp((wet - 0.25f) / 0.4f, 0f, 1f), Ease.In);
                    at += new Vector2(46f * k * thrown + 22f * k * over, -24f * k * over);
                    tip += 12f * thrown + 74f * over;
                    // Shaken to its soul: it flickers.
                    tint = new Color(tint, Colors.White.A * (wet < 0.4f ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(wet * 48f)) : 1f));
                    break;
                }
                case WeaponAct.Guard:
                {
                    // One stronger impact; the accompanying Block appears on the Axebot.
                    float down = MoveCurve.Shape(Mathf.Clamp(wet / 0.34f, 0f, 1f), Ease.Out);
                    tip += 32f * down;
                    at += new Vector2(65f * k * down, 0f);
                    break;
                }
                case WeaponAct.Devour:
                {
                    // Swallowed whole; and what was in it flies to the Axebot.
                    float gulp = MoveCurve.Shape(Mathf.Clamp((wet - 0.26f) / 0.26f, 0f, 1f), Ease.In);
                    size *= new Vector2((1f - gulp) * (1f + 0.5f * Mathf.Sin(gulp * Mathf.Pi)), 1f - gulp);
                    tip += 50f * gulp;
                    at = at.Lerp(middle, gulp);
                    seen = gulp < 1f;
                    float flown = (wet - MoteAfter) / MoteFlies;
                    if (victim.Prop is Sprite2D mote)
                    {
                        Vector2 chest = FightSpot * _screen + new Vector2(0f, -0.45f * RigTall * FightSize * k);
                        float gone = MoveCurve.Shape(Mathf.Clamp(flown, 0f, 1f), Ease.InOut);
                        mote.Visible = flown is >= 0f and < 1f;
                        mote.Position = middle.Lerp(chest, gone) + new Vector2(0f, -0.2f * _screen.Y * Mathf.Sin(gone * Mathf.Pi));
                        mote.Scale = Vector2.One * (92f * k / mote.Texture.GetSize().X) * (1f + 0.2f * Mathf.Sin(t * 30f));
                        mote.Rotation = t * 9f;
                    }

                    if (flown >= 1f && _healedAt < 0f)
                    {
                        _healedAt = t;
                        Tell("heal");
                    }

                    break;
                }
            }
        }

        if (_kit.Act == WeaponAct.Pierce && victim.Prop is { } shield)
        {
            // The beam knocks the dummy back but leaves the shield intact.
            float raised = t - (EruptAt - 0.36f);
            float dropped = victim.HitAt < 0f ? 0f : Mathf.Max(0f, t - victim.HitAt - 0.85f);
            shield.Visible = raised >= 0f && dropped < 0.6f;
            shield.Position = stands + new Vector2(-0.3f * height - 46f * k, -0.72f * height + 1900f * k * dropped * dropped);
            shield.Scale = Vector2.One * k * 1.25f * MoveCurve.Shape(Mathf.Clamp(raised / 0.18f, 0f, 1f), Ease.Back);
            shield.RotationDegrees = -60f * dropped;
        }

        victim.Node.Visible = seen;
        victim.Node.Position = at;
        victim.Node.RotationDegrees = tip;
        victim.Node.Scale = size;
        victim.Node.Modulate = tint;
    }

    /// <summary>What an act has besides the enemies: the companion, the cards, the sign of healing.</summary>
    private void Extras(float t)
    {
        float k = _k;
        float ground = _screen.Y * FightSpot.Y;
        if (_buddy != null && _dummy != null)
        {
            float landed = t - (EruptAt + StompAfter);
            bool incoming = landed < 0f;
            _buddy.Node.Visible = landed >= -FirstHop && landed < HopFor;
            if (_buddy.Node.Visible)
            {
                Vector2 contact = Stands(0.94f);
                Vector2 from = incoming ? new Vector2(-0.07f * _screen.X, ground - 0.1f * _screen.Y) : contact;
                Vector2 to = incoming ? contact : new Vector2(1.1f * _screen.X, ground - 0.3f * _screen.Y);
                float through = incoming ? 1f + landed / FirstHop : landed / HopFor;
                float tall = RigTall * FightSize * 0.5f * k;
                float size = FightSize * 0.5f * k;
                Vector2 feet = from.Lerp(to, through)
                               + new Vector2(0f, -(incoming ? 0.35f : 0.17f) * _screen.Y * Mathf.Sin(through * Mathf.Pi));
                float turned = through * Mathf.Tau;
                // Turned about its middle, not its feet.
                _buddy.Node.Position = feet + new Vector2(0f, -0.5f * tall) + new Vector2(0f, 0.5f * tall).Rotated(turned);
                _buddy.Node.Rotation = turned;
                _buddy.Node.Scale = new Vector2(-size, size);
            }
        }

        for (int i = 0; i < _cards.Length && _dummy != null; i++)
        {
            // The draw pile is on the lower left. Deal into two distinct hand positions.
            Node2D card = _cards[i];
            float leaves = EruptAt + CardsAfter + i * 0.21f;
            float flown = (t - leaves) / CardFlies;
            Vector2 start = new(0.055f * _screen.X, 1.05f * _screen.Y);
            Vector2 hand = new((0.45f + 0.1f * i) * _screen.X, 1.16f * _screen.Y);
            float gone = MoveCurve.Shape(Mathf.Clamp(flown, 0f, 1f), Ease.InOut);
            card.Visible = flown is >= 0f and < 1f;
            card.Position = start.Lerp(hand, gone) + new Vector2(0f, -0.34f * _screen.Y * Mathf.Sin(gone * Mathf.Pi));
            // Tilt the cards just enough to catch the light without hiding either draw.
            float face = 1f - 0.32f * Mathf.Sin(gone * Mathf.Pi);
            card.Scale = new Vector2(face, 1f) * k * (0.86f + 0.68f * gone);
            card.RotationDegrees = -50f * (1f - gone) + 12f * (i == 0 ? -1f : 1f);
            if (Crossed(leaves))
            {
                Tell("card");
            }
        }

        if (_surgeShield is { } shield)
        {
            // The shield stays on the caster: the torrent scales with Block without spending it.
            float age = t - EruptAt;
            float pulse = Mathf.Exp(-Mathf.Abs(age - 0.43f) * 7f);
            float opacity = Mathf.Clamp((age + 0.56f) / 0.22f, 0f, 1f) * Mathf.Clamp((1.55f - age) / 0.42f, 0f, 1f);
            shield.Visible = opacity > 0f;
            shield.Position = FightSpot * _screen + new Vector2(272f + 35f * pulse, -278f) * k;
            shield.Scale = new Vector2(0.78f, 1f) * ((245f + 45f * pulse) * k / shield.Texture.GetHeight());
            shield.Modulate = new Color(1f, 1f + pulse * 0.6f, 1f + pulse, opacity * (0.67f + 0.2f * pulse));
        }

        if (_benefitBadge != null)
        {
            float start = _kit.Act switch
            {
                WeaponAct.Drench => EruptAt - 0.60f,
                WeaponAct.Devour => _healedAt < 0f ? float.PositiveInfinity : _healedAt,
                WeaponAct.Lore => EruptAt + 1.50f,
                _ => EruptAt + 1.05f
            };
            FloatBadge(_benefitBadge, t - start, FightSpot * _screen + new Vector2(276f, -437f) * k);
        }
        if (_targetBadge != null && _dummy is { } target)
        {
            float start = _kit.Act == WeaponAct.Buddy ? EruptAt + StompAfter : target.HitAt + 0.32f;
            float age = target.HitAt < 0f ? -1f : t - start;
            FloatBadge(_targetBadge, age, Stands(1f) + new Vector2(100f, -60f) * k);
        }
    }

    private void FloatBadge(Node2D badge, float age, Vector2 anchor)
    {
        badge.Visible = age is >= 0f and < 1.18f;
        if (!badge.Visible)
        {
            return;
        }
        float pop = MoveCurve.Shape(Mathf.Clamp(age / 0.20f, 0f, 1f), Ease.Back);
        badge.Position = anchor + Vector2.Up * ((18f * pop + 30f * age) * _k);
        badge.Scale = Vector2.One * _k * 1.27f * pop;
        badge.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp((1.18f - age) / 0.30f, 0f, 1f));
    }

    private void Wipe(float t)
    {
        float wiped = (t - _wipeAt) / WipeFor;
        _curtain.Visible = wiped >= 0f;
        if (wiped < 0f)
        {
            return;
        }

        if (!_flooded)
        {
            _flooded = true;
            Tell("flood");
        }

        float drained = (t - _wipeAt - DrainAfter) / DrainFor;
        _curtainPaint.SetShaderParameter(Lead, Mathf.Clamp(wiped, 0f, 1f));
        _curtainPaint.SetShaderParameter(Trail, MoveCurve.Shape(Mathf.Clamp(drained, 0f, 1f), Ease.In));
        if (!_covered && wiped >= 1.08f)
        {
            _covered = true;
            _moves?.StopAll();
            _stage.Visible = false;
            _banner.Visible = false;
            _plaque.Visible = false;
            _flash.Visible = false;
            _back.Visible = false;
            Tell("covered");
            Covered?.Invoke();
        }

        if (drained >= 1f)
        {
            _done = true;
            _curtain.Visible = false;
            Root.MouseFilter = Control.MouseFilterEnum.Ignore;
            Tell("done");
            Done?.Invoke();
        }
    }
}
