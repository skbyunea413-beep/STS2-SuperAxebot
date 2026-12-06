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
/// <param name="Banner">The game's own ribbon (the one over its rewards).</param>
/// <param name="Font">The game's bold font for the language.</param>
/// <param name="HatchDoor">The belly grate's picture (images/moves/hatch_door.png).</param>
public sealed record WeaponGetLook(Texture2D? Banner, Font? Font, Texture2D? HatchDoor);

/// <summary>Somebody to try the weapon on.</summary>
/// <param name="Node">Its picture, with its feet at its own origin, already at the size and facing it should
/// have. The show puts it on its stage and moves it.</param>
/// <param name="Height">How tall it stands on the screen, in pixels.</param>
public sealed record WeaponGetVictim(Node2D Node, float Height);

/// <summary>
/// "무기 획득!": what plays when a boss is beaten and its disc goes into the furnace. Over a dark room, under
/// the game's own ribbon, the Axebot drops in, big; the boss's disc comes spinning to it, the belly grate
/// opens and takes it; the Axebot shudders, and the new power bursts through it: its glow changes colour and
/// the weapon's name is written beside it with what it does. Then the view draws back, some enemies are
/// pushed on, and the Axebot shows the weapon off on them: what they do then says what the disc does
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
    private const float SecondAfter = GreatEruption.DryTime + 0.1f; // a weapon that fires twice: the second
    private const float HopFor = 0.3f; // the companion: from one enemy's head to the next
    private const float FirstHop = 0.55f; // ...and in over the Axebot on to the first
    private const float StompAfter = 0.95f; // ...which it lands on this long after the eruption starts
    private const float CardsAfter = 1.05f;
    private const float CardFlies = 0.75f;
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
    private static readonly float[] VictimSpots = [0.57f, 0.71f, 0.85f];

    private static readonly Color Cream = new(1f, 0.965f, 0.886f);
    private static readonly Color Gold = new("efc851");
    private static readonly Color Drenched = new(0.17f, 0.15f, 0.22f);
    private static readonly Color Healing = new(0.5f, 0.98f, 0.42f);

    private const string BackPaint = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform sampler2D grain : repeat_enable, filter_linear;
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
            colour = mix(colour, sheen.rgb, sign_of(p) * step(0.16, far));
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

    private sealed class Victim
    {
        public required Node2D Node;
        public float Height;
        public Vector2 Size;
        public Color Tint;
        public float Spot;
        public float HitAt = -1f;

        /// <summary>How many of the eruptions have reached it.</summary>
        public int Hits;

        /// <summary>What the act gives it: a shield, a ring of signs, a twinkle where it left, what flies out
        /// of it.</summary>
        public Node2D? Prop;
        public Label[] Zs = [];
        public bool Told;
    }

    /// <summary>One eruption of the demonstration.</summary>
    /// <param name="At">When it starts.</param>
    /// <param name="Lead">How far into its build-up it starts (a second one starts part way in).</param>
    /// <param name="Back">Swept from the last enemy to the first, not the first to the last.</param>
    private readonly record struct Shot(float At, float Lead, bool Back);

    private readonly WeaponGetTexts _texts;
    private readonly WeaponKit _kit;
    private readonly BrewLook _stuff;
    private readonly EruptionBrew[] _brews;
    private readonly Shot[] _shots;
    private readonly PaintJob _paint;
    private readonly PaintJob _inkPaint = new();
    private readonly AxebotRig? _buddy;
    private readonly Node2D[] _cards = [];
    private readonly Node2D? _plus;
    private float _healedAt = -1f;
    private readonly AxebotRig? _rig;
    private readonly AxebotMoves? _moves;
    private readonly List<Victim> _victims = [];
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
    private readonly ColorRect _rule;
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
    /// <param name="victims">Who it is shown off on: up to three.</param>
    public WeaponGetShow(WeaponGetTexts texts, WeaponGetLook look, WeaponKit kit, IReadOnlyList<EruptionBrew> owned,
        PaintJob paint, Texture2D? head, IReadOnlyList<WeaponGetVictim> victims)
    {
        _texts = texts;
        _kit = kit;
        _paint = paint;
        _stuff = BrewLook.Of(kit.Brew, FurnacePalette.From(kit.Colour));
        _brews = owned.Where(brew => brew != kit.Brew).Append(kit.Brew).ToArray();
        _shots = kit.Act == WeaponAct.Twice
            ? [new Shot(EruptAt, 0f, false), new Shot(EruptAt + SecondAfter, GreatEruption.AgainFrom, true)]
            : [new Shot(EruptAt, 0f, false)];
        _wipeAt = _shots[^1].At - _shots[^1].Lead + GreatEruption.Length + kit.Act switch
        {
            WeaponAct.Buddy => 1.05f,
            WeaponAct.Sleep => 1.5f,
            WeaponAct.Pierce => 1f,
            WeaponAct.Lore => 0.95f,
            WeaponAct.Devour => 0.85f,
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
        _back = Fill(new ColorRect { Material = _backPaint });
        Root.AddChild(_back);
        Root.AddChild(_stage);

        foreach ((WeaponGetVictim victim, int i) in victims.Take(VictimSpots.Length).Select((victim, i) => (victim, i)))
        {
            _victims.Add(new Victim
            {
                Node = victim.Node, Height = victim.Height, Size = victim.Node.Scale, Tint = victim.Node.Modulate,
                Spot = VictimSpots[i]
            });
            victim.Node.Visible = false;
            _stage.AddChild(victim.Node);
        }

        _rig = AxebotRig.Create();
        if (_rig != null)
        {
            _rig.Node.Visible = false;
            _stage.AddChild(_rig.Node);
            _rig.SetPaint(paint);
            _rig.PrepareHead();
            _rig.SetHead(head);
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

        // What the act needs besides the enemies themselves.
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
                    _stage.AddChild(_buddy.Node);
                }

                break;
            case WeaponAct.Launch:
                // A twinkle where each one left.
                foreach (Victim victim in _victims)
                {
                    victim.Prop = Flat(pale, new(0f, -60f), new(9f, -9f), new(60f, 0f), new(9f, 9f), new(0f, 60f), new(-9f, 9f), new(-60f, 0f), new(-9f, -9f));
                }

                break;
            case WeaponAct.Sleep:
                foreach (Victim victim in _victims)
                {
                    victim.Zs = [Letter("Z", look.Font, pale, dark), Letter("Z", look.Font, pale, dark)];
                }

                break;
            case WeaponAct.Pierce:
                // A shield for each.
                foreach (Victim victim in _victims)
                {
                    Vector2[] rim = [new(-56f, -72f), new(56f, -72f), new(56f, 8f), new(0f, 82f), new(-56f, 8f)];
                    Node2D shield = Flat(new Color(0.42f, 0.55f, 0.76f), rim);
                    shield.AddChild(Rim(new Color(0.84f, 0.91f, 1f), 9f, rim));
                    shield.AddChild(Flat(new Color(0.84f, 0.91f, 1f), new(-8f, -44f), new(8f, -44f), new(8f, 40f), new(0f, 50f), new(-8f, 40f)));
                    victim.Prop = shield;
                }

                break;
            case WeaponAct.Lore:
                // A ring of signs round each, and two cards for the hand.
                foreach (Victim victim in _victims)
                {
                    Node2D ring = new();
                    ring.AddChild(Rim(pale, 0.11f, Enumerable.Range(0, 40).Select(i => Vector2.Right.Rotated(i * Mathf.Tau / 40f)).ToArray()));
                    ring.AddChild(Rim(pale, 0.09f, Enumerable.Range(0, 3).Select(i => Vector2.Up.Rotated(i * Mathf.Tau / 3f) * 0.7f).ToArray()));
                    for (int i = 0; i < 12; i++)
                    {
                        Vector2 out_ = Vector2.Right.Rotated(i * Mathf.Tau / 12f);
                        ring.AddChild(new Line2D { Points = [out_ * 1.12f, out_ * (i % 3 == 0 ? 1.5f : 1.28f)], DefaultColor = pale, Width = 0.1f });
                    }

                    victim.Prop = ring;
                }

                _cards = new Node2D[2];
                for (int i = 0; i < _cards.Length; i++)
                {
                    Vector2[] rim = [new(-48f, -66f), new(48f, -66f), new(48f, 66f), new(-48f, 66f)];
                    Node2D card = Flat(kit.DiscBody, rim);
                    card.AddChild(Rim(pale, 8f, rim));
                    card.AddChild(Flat(kit.Colour, new(0f, -30f), new(20f, 0f), new(0f, 30f), new(-20f, 0f)));
                    card.Visible = false;
                    _cards[i] = card;
                }

                break;
            case WeaponAct.Devour:
                // What was in each of them, and what it does for the Axebot.
                foreach (Victim victim in _victims)
                {
                    Sprite2D mote = new() { Texture = art.Lump, Modulate = Healing };
                    mote.AddChild(new Sprite2D { Texture = art.Lump, Modulate = new Color(0.86f, 1f, 0.8f), Scale = Vector2.One * 0.5f });
                    victim.Prop = mote;
                }

                _plus = Flat(Healing, new(-10f, -32f), new(10f, -32f), new(10f, -10f), new(32f, -10f), new(32f, 10f), new(10f, 10f),
                    new(10f, 32f), new(-10f, 32f), new(-10f, 10f), new(-32f, 10f), new(-32f, -10f), new(-10f, -10f));
                _plus.Visible = false;
                break;
        }

        foreach (Node node in _victims.Select(victim => (Node?)victim.Prop).Concat(_cards).Append(_plus).OfType<Node>())
        {
            ((Node2D)node).Visible = false;
            _stage.AddChild(node);
        }

        foreach (Label letter in _victims.SelectMany(victim => victim.Zs))
        {
            letter.Visible = false;
            _stage.AddChild(letter);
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

        _name = new Label { Text = texts.Name, MouseFilter = Control.MouseFilterEnum.Ignore };
        Style(_name, look.Font, Gold, new Color(0.1f, 0.07f, 0.05f));
        Root.AddChild(_name);
        _rule = new ColorRect { Color = Gold, MouseFilter = Control.MouseFilterEnum.Ignore };
        Root.AddChild(_rule);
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
        Root.AddChild(_words);

        _skip = new Label { Text = texts.Skip, MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Right };
        Style(_skip, look.Font, new Color(Cream, 0.5f), new Color(0.1f, 0.07f, 0.05f, 0.5f));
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

        _name.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(104f * k));
        _name.AddThemeConstantOverride("outline_size", Mathf.RoundToInt(22f * k));
        _words.AddThemeFontSizeOverride("normal_font_size", Mathf.RoundToInt(38f * k));
        _words.AddThemeConstantOverride("outline_size", Mathf.RoundToInt(10f * k));
        _words.Size = new Vector2(0.4f * _screen.X, 10f);
        _skip.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(24f * k));
        _skip.AddThemeConstantOverride("outline_size", Mathf.RoundToInt(6f * k));
        _skip.Size = new Vector2(600f * k, 40f * k);
        _skip.Position = _screen - new Vector2(640f, 70f) * k;

        _disc.Scale = Vector2.One * (190f * k / _disc.Texture.GetSize().X);
        _discGlow.Scale = Vector2.One * (520f * k / _discGlow.Texture.GetSize().X);
        _dust.Scale = Vector2.One * k;
        _curtainPaint.SetShaderParameter(ShapeName, _screen.X / _screen.Y);
        _discFrom = new Vector2(_screen.X * 1.06f, _screen.Y * 0.16f);
        foreach (Label letter in _victims.SelectMany(victim => victim.Zs))
        {
            letter.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(58f * k));
            letter.AddThemeConstantOverride("outline_size", Mathf.RoundToInt(12f * k));
        }

        foreach (Victim victim in _victims)
        {
            victim.Node.Position = new Vector2(_screen.X * 1.3f, _screen.Y * FightSpot.Y);
        }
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
        Victims(t, pull);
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

        for (int i = 0; i < _shots.Length; i++)
        {
            Shot shot = _shots[i];
            if (!Crossed(shot.At) || _moves == null)
            {
                continue;
            }

            if (_victims.Count == 0)
            {
                _moves.PlayGreatEruption(null, _brews, again: i > 0);
            }
            else if (_kit.Act == WeaponAct.Pierce)
            {
                // Straight through all of them and off the screen.
                // (The stream leaves level and comes down: aimed under the floor out there, it is at their
                // middles, and their shields', where they stand.)
                _moves.PlayGreatEruption(Root.GetGlobalTransform() * new Vector2(1.25f * _screen.X, Stands(_victims[0], 0f).Y + 110f * _k), _brews);
            }
            else
            {
                // At their middles (their feet, to wash them away), and along the line of them.
                float up = _kit.Act == WeaponAct.Wash ? 0.32f : 0.5f;
                Victim first = shot.Back ? _victims[^1] : _victims[0];
                Victim last = shot.Back ? _victims[0] : _victims[^1];
                Transform2D onScreen = Root.GetGlobalTransform();
                _moves.PlayGreatEruption(onScreen * Stands(first, up), _brews, _victims.Count > 1 ? onScreen * Stands(last, up) : null,
                    again: i > 0);
            }

            Tell("erupt");
        }
    }

    /// <summary>Where an enemy stands for the demonstration: a point this far up it (0 its feet, 1 its head).</summary>
    private Vector2 Stands(Victim victim, float up) =>
        new(victim.Spot * _screen.X, _screen.Y * FightSpot.Y - up * victim.Height);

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
        Vector2 at = new(_screen.X * 0.5f, _screen.Y * 0.37f);
        _name.Visible = t >= NameAt && away > 0f;
        _name.Position = at + new Vector2(70f * k * (1f - MoveCurve.Shape(written, Ease.Out)), 0f);
        _name.Modulate = new Color(1f, 1f, 1f, written * away);
        if (Crossed(NameAt))
        {
            Tell("name");
        }

        // Ruled under, from the left.
        float ruled = MoveCurve.Shape(Mathf.Clamp((t - NameAt - 0.12f) / 0.3f, 0f, 1f), Ease.Out);
        float tall = _name.GetMinimumSize().Y;
        _rule.Visible = _name.Visible;
        _rule.Position = at + new Vector2(0f, tall + 2f * k);
        _rule.Size = new Vector2(Mathf.Max(_name.GetMinimumSize().X + 40f * k, 0.36f * _screen.X) * ruled, 6f * k);
        _rule.Modulate = new Color(1f, 1f, 1f, away);

        float told = Mathf.Clamp((t - NameAt - 0.45f) / 0.3f, 0f, 1f);
        _words.Visible = told > 0f && away > 0f;
        _words.Position = at + new Vector2(4f * k, tall + 30f * k + 14f * k * (1f - told));
        _words.Modulate = new Color(1f, 1f, 1f, told * away);
    }

    private void Victims(float t, float pull)
    {
        float k = _k;
        float ground = _screen.Y * FightSpot.Y;
        if (Crossed(PullAt + 0.15f) && _victims.Count > 0)
        {
            Tell("enemies");
        }

        // Where each eruption is pointed now, as the move itself sweeps it: who it has reached is hit.
        for (int s = 0; s < _shots.Length && _victims.Count > 0; s++)
        {
            Shot shot = _shots[s];
            float gush = t - shot.At + shot.Lead;
            float reached;
            bool there;
            if (_kit.Act == WeaponAct.Pierce)
            {
                // It does not stop at anyone: its front runs the length of the screen.
                there = gush >= 0.43f;
                reached = Mathf.Lerp(FightSpot.X, 1.25f, Mathf.Clamp((gush - 0.43f) / 0.13f, 0f, 1f));
            }
            else
            {
                there = gush >= GreatEruption.HitTime;
                float swept = MoveCurve.Shape(
                    Mathf.Clamp((gush - GreatEruption.HitTime) / (0.9f - GreatEruption.HitTime), 0f, 1f), Ease.InOut);
                reached = Mathf.Lerp(_victims[shot.Back ? ^1 : 0].Spot, _victims[shot.Back ? 0 : ^1].Spot, swept);
            }

            foreach (Victim victim in _victims)
            {
                bool on = shot.Back ? reached <= victim.Spot + 0.03f : reached >= victim.Spot - 0.03f;
                if (victim.Hits == s && there && gush < 1.1f && on)
                {
                    victim.Hits = s + 1;
                    victim.HitAt = t;
                    _shake = Mathf.Max(_shake, _kit.Act == WeaponAct.Launch ? 17f : 9f);
                }
            }
        }

        for (int i = 0; i < _victims.Count; i++)
        {
            Victim victim = _victims[i];
            // Pushed on from the side, one after another, and rocking to a stop.
            float since = t - (PullAt + 0.15f + i * 0.13f);
            float come = MoveCurve.Shape(Mathf.Clamp(since / 0.5f, 0f, 1f), Ease.Out);
            bool seen = since >= 0f;
            Vector2 stands = new(victim.Spot * _screen.X, ground + (i % 2) * 16f * k);
            Vector2 at = new(Mathf.Lerp(_screen.X + 0.3f * _screen.Y, stands.X, come), stands.Y);
            float tip = since is >= 0.5f and < 1.1f ? -5f * Mathf.Exp(-(since - 0.5f) * 7f) * Mathf.Cos((since - 0.5f) * 22f) : since < 0.5f && since >= 0f ? 5f * come : 0f;
            Vector2 size = victim.Size;
            Color tint = victim.Tint;
            Vector2 head = stands + new Vector2(0f, -victim.Height);
            Vector2 middle = stands + new Vector2(0f, -0.5f * victim.Height);

            if (victim.HitAt >= 0f)
            {
                // Every one of them is struck first: the colour of the stuff for a moment, driven back on
                // its heels, rattled. Nothing stays on it.
                float wet = t - victim.HitAt;
                float sent = Mathf.Exp(-wet * 5f);
                Vector2 rattle = new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * 7f * k * Mathf.Max(0f, 1f - wet / 0.45f);
                // (Ink blackens; anything else lights it up in its own colour.)
                Color lit = _stuff.Body * (1.55f / Mathf.Max(0.2f, Mathf.Max(_stuff.Body.R, Mathf.Max(_stuff.Body.G, _stuff.Body.B))));
                Color struck = _kit.Act == WeaponAct.Drench ? Drenched : lit;
                tint = victim.Tint.Lerp(new Color(struck, victim.Tint.A), 0.8f * Mathf.Exp(-wet * 4.5f));
                at += new Vector2(40f * k * sent, 0f) + rattle;
                tip += 9f * sent;

                switch (_kit.Act)
                {
                    case WeaponAct.Drench:
                    {
                        // Weakened: it sags, and stays sagged.
                        float sag = MoveCurve.Shape(Mathf.Clamp((wet - 0.35f) / 0.5f, 0f, 1f), Ease.InOut);
                        tip += -7f * sag + 1.5f * sag * Mathf.Sin(t * 3.1f + i);
                        size *= new Vector2(1f + 0.05f * sag, 1f - 0.09f * sag);
                        break;
                    }
                    case WeaponAct.Wash:
                        // Off its feet and away on the flood, turning over as it goes.
                        at += new Vector2((wet * wet * 2600f + wet * 420f) * k, -Mathf.Abs(Mathf.Sin(wet * 8f + i)) * 30f * k * Mathf.Min(1f, wet * 3f));
                        tip += 170f * wet;
                        break;
                    case WeaponAct.Buddy:
                    {
                        // Landed on from above: flat for a moment, then never quite as tall again.
                        float stomped = t - (EruptAt + StompAfter + i * HopFor);
                        if (stomped >= 0f)
                        {
                            float flat = Mathf.Exp(-stomped * 6f) * Mathf.Cos(stomped * 17f);
                            size *= new Vector2(1.07f + 0.3f * flat, 0.85f - 0.42f * flat);
                            if (!victim.Told)
                            {
                                victim.Told = true;
                                _shake = Mathf.Max(_shake, 13f);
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
                            star.Position = new Vector2(stands.X + 300f * k, 0.09f * _screen.Y + i * 22f * k);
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
                        tip += -13f * sag + 2.4f * sag * Mathf.Sin(t * 2.2f + i);
                        for (int z = 0; z < victim.Zs.Length; z++)
                        {
                            Label letter = victim.Zs[z];
                            float asleep = wet - 1f - z * 0.5f;
                            float risen = asleep < 0f ? 0f : asleep / 1f % 1f;
                            letter.Visible = asleep >= 0f;
                            letter.Scale = Vector2.One * (0.55f + 0.75f * risen);
                            letter.Position = stands + new Vector2(-0.2f * victim.Height, -0.8f * victim.Height * 0.8f)
                                              + new Vector2(-(30f + 70f * risen) * k + Mathf.Sin(risen * 7f) * 9f * k, -(30f + 150f * risen) * k);
                            letter.Modulate = new Color(1f, 1f, 1f, Mathf.Sin(risen * Mathf.Pi));
                        }

                        break;
                    }
                    case WeaponAct.Pierce:
                    {
                        // Thrown back from behind its shield, and over on to its back.
                        float thrown = 1f - Mathf.Exp(-wet * 6f);
                        float over = MoveCurve.Shape(Mathf.Clamp((wet - 0.25f) / 0.4f, 0f, 1f), Ease.In);
                        at += new Vector2(80f * k * thrown + 50f * k * over, 0f);
                        tip += 12f * thrown + 74f * over;
                        // Shaken to its soul: it flickers.
                        tint = new Color(tint, victim.Tint.A * (wet < 0.4f ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(wet * 48f)) : 1f));
                        break;
                    }
                    case WeaponAct.Twice:
                        if (victim.Hits > 1)
                        {
                            // The second time it goes down and stays down.
                            float down = MoveCurve.Shape(Mathf.Clamp(wet / 0.3f, 0f, 1f), Ease.Out);
                            float bounce = wet > 0.3f ? Mathf.Exp(-(wet - 0.3f) * 9f) * Mathf.Sin((wet - 0.3f) * 21f) : 0f;
                            tip += 84f * down - 9f * bounce;
                            at += new Vector2(90f * k * down, 0f);
                        }

                        break;
                    case WeaponAct.Lore:
                        if (victim.Prop is { } ring)
                        {
                            // Read like a book: a ring of signs turns round it, and is gone.
                            float drawn = MoveCurve.Shape(Mathf.Clamp(wet / 0.2f, 0f, 1f), Ease.Back);
                            float closing = Mathf.Clamp((wet - 0.75f) / 0.25f, 0f, 1f);
                            ring.Visible = closing < 1f;
                            ring.Position = head + new Vector2(0f, -0.12f * victim.Height);
                            ring.Scale = Vector2.One * 0.27f * victim.Height * drawn * (1f - closing);
                            ring.Rotation = wet * 1.7f + i;
                        }

                        break;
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

                        if (flown >= 1f && !victim.Told)
                        {
                            victim.Told = true;
                            _healedAt = t;
                            Tell("heal");
                        }

                        break;
                    }
                }
            }

            if (_kit.Act == WeaponAct.Pierce && victim.Prop is { } shield)
            {
                // Each puts its shield up as the furnace builds, and the shield is still there, whole, when
                // its owner is not behind it any more; then it falls.
                float raised = t - (EruptAt + 0.05f + i * 0.07f);
                float dropped = victim.HitAt < 0f ? 0f : Mathf.Max(0f, t - victim.HitAt - 0.85f);
                shield.Visible = raised >= 0f && dropped < 0.6f;
                shield.Position = stands + new Vector2(-0.3f * victim.Height - 46f * k, -0.5f * victim.Height + 1900f * k * dropped * dropped);
                shield.Scale = Vector2.One * k * 1.25f * MoveCurve.Shape(Mathf.Clamp(raised / 0.18f, 0f, 1f), Ease.Back);
                shield.RotationDegrees = -60f * dropped;
            }

            victim.Node.Visible = seen;
            victim.Node.Position = at;
            victim.Node.RotationDegrees = tip;
            victim.Node.Scale = size;
            victim.Node.Modulate = tint;
        }
    }

    /// <summary>What an act has besides the enemies: the companion, the cards, the sign of healing.</summary>
    private void Extras(float t)
    {
        float k = _k;
        float ground = _screen.Y * FightSpot.Y;
        if (_buddy != null)
        {
            // It comes in over the Axebot's head, turning over in the air, and goes from one enemy's head to
            // the next, and off.
            List<Vector2> stops = [new Vector2(-0.07f * _screen.X, ground - 0.1f * _screen.Y)];
            stops.AddRange(_victims.Select(victim => new Vector2(victim.Spot * _screen.X, ground - 0.86f * victim.Height)));
            stops.Add(new Vector2(1.1f * _screen.X, ground - 0.3f * _screen.Y));
            float landsFirst = EruptAt + StompAfter;
            float into = t - (landsFirst - FirstHop);
            int hop = into < FirstHop ? 0 : 1 + Mathf.FloorToInt((t - landsFirst) / HopFor);
            _buddy.Node.Visible = into >= 0f && hop < stops.Count - 1;
            if (_buddy.Node.Visible)
            {
                float through = hop == 0 ? into / FirstHop : (t - landsFirst) / HopFor % 1f;
                float tall = RigTall * FightSize * 0.5f * k;
                float size = FightSize * 0.5f * k;
                Vector2 feet = stops[hop].Lerp(stops[hop + 1], through)
                               + new Vector2(0f, -(hop == 0 ? 0.36f : 0.17f) * _screen.Y * Mathf.Sin(through * Mathf.Pi));
                float turned = through * Mathf.Tau;
                // Turned about its middle, not its feet.
                _buddy.Node.Position = feet + new Vector2(0f, -0.5f * tall) + new Vector2(0f, 0.5f * tall).Rotated(turned);
                _buddy.Node.Rotation = turned;
                _buddy.Node.Scale = new Vector2(-size, size);
            }
        }

        for (int i = 0; i < _cards.Length && _victims.Count > 0; i++)
        {
            // Out of an enemy and down into the hand, off the bottom of the screen, turning as it comes.
            Node2D card = _cards[i];
            float leaves = EruptAt + CardsAfter + i * 0.17f;
            float flown = (t - leaves) / CardFlies;
            Victim from = i == 0 ? _victims[0] : _victims[^1];
            Vector2 start = new(from.Spot * _screen.X, ground - 0.5f * from.Height);
            Vector2 hand = new((0.36f + 0.1f * i) * _screen.X, 1.14f * _screen.Y);
            float gone = MoveCurve.Shape(Mathf.Clamp(flown, 0f, 1f), Ease.InOut);
            card.Visible = flown is >= 0f and < 1f;
            card.Position = start.Lerp(hand, gone) + new Vector2(0f, -0.34f * _screen.Y * Mathf.Sin(gone * Mathf.Pi));
            // One turn over on the way; face on at both ends.
            float face = Mathf.Cos(Mathf.Clamp((gone - 0.25f) / 0.4f, 0f, 1f) * Mathf.Tau);
            card.Scale = new Vector2(Mathf.Abs(face) < 0.08f ? 0.08f : face, 1f) * k * (1.1f + 1.3f * gone);
            card.RotationDegrees = -50f * (1f - gone) + 12f * (i == 0 ? -1f : 1f);
            if (Crossed(leaves))
            {
                Tell("card");
            }
        }

        if (_plus != null)
        {
            float risen = _healedAt < 0f ? -1f : (t - _healedAt) / 0.7f;
            _plus.Visible = risen is >= 0f and < 1f;
            _plus.Position = FightSpot * _screen + new Vector2(0.03f * _screen.X, -(1.02f * RigTall * FightSize + 20f + 70f * risen) * k);
            _plus.Scale = Vector2.One * k * (1.5f + 0.5f * Mathf.Sin(Mathf.Clamp(risen, 0f, 1f) * Mathf.Pi));
            _plus.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp((1f - risen) / 0.3f, 0f, 1f));
        }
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
            _name.Visible = false;
            _rule.Visible = false;
            _words.Visible = false;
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
