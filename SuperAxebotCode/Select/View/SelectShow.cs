using Godot;
using SuperAxebot.SuperAxebotCode.Moves.View;

namespace SuperAxebot.SuperAxebotCode.Select.View;

/// <summary>The paintings the select screen's show is made of: the Axebot's pieces by name
/// (art/tools/select_parts.py) and the room behind it (art/tools/runware_select.py).</summary>
public sealed record SelectPictures(Func<string, Texture2D> Piece, Texture2D Background);

/// <summary>Its one sound (art/tools/make_select_sounds.py): the impact, and the machinery running on after
/// it until it locks, that go with the game's own Axebot sound when the character is picked. May be missing.</summary>
public sealed record SelectSounds(AudioStream? Pick);

/// <summary>
/// What stands behind the character-select screen when the Axebot is picked: an Axebot from the belly up,
/// front-on, seething with heat. Picked, it flares up with a blast and shudders while its works run, until
/// they lock. Every so often it works itself up, until
/// another Axebot comes flying in from the side, tool first, and knocks it to pieces; the newcomer skids into
/// its place, lights up and starts seething in turn. That joke is silent, and comes from the other side each
/// time.
///
/// Written against the engine only, so tools/workshop_preview can film it. Everything is placed in the space
/// of the game's "AnimatedBg" box as it is at 1920x1080: 2560 x 1200, of which about x 470..2215, y 127..1109
/// shows, the info panel over its left half and the character buttons along the bottom middle.
/// </summary>
public sealed class SelectShow
{
    private static readonly Vector2 StageSize = new(2560f, 1200f);

    // Where the background's floor edge is put; where the middle of the robot's body rests; how many stage
    // units one pixel of its painting is.
    private const float FloorLine = 1180f;
    private static readonly Vector2 Place = new(1590f, 940f);
    private const float Size = 1.12f;

    // Points of the painting.
    private static readonly Vector2 HeadTop = new(735f, 200f);
    private static readonly Vector2 Belly = new(757f, 690f);
    private static readonly Vector2 HammerFace = new(1440f, 230f);
    private static readonly Vector2 AxeFace = new(215f, 150f);

    // The joke's clock, in seconds from the moment the robot starts working itself up.
    private const float Hit = 0.95f;          // the newcomer's tool lands
    private const float Flight = 0.15f;       // it is on the screen this long before that
    private const float Hold = 0.09f;         // everything holds still on the blow
    private const float Burst = Hit + Hold;   // the pieces fly
    private const float Touch = Burst + 0.26f; // the newcomer's feet come down
    private const float Ignite = Touch + 0.5f; // it lights up
    private const float Over = Ignite + 1f;

    // How far short of its place, along the way it flies, the newcomer is when its tool lands.
    private const float Short = 1092f * Size;
    // How high above its place it flies: the blow lands at the head, where a close view shows it.
    private const float Rise = 220f * Size;
    private const float Gravity = 4740f * Size;

    // Picked: how far into its sound the blast itself is, when the machinery after it locks shut (both from
    // art/tools/make_select_sounds.py), and how long the robot flares for at each.
    private const float BlastAt = 0.1f;
    private const float LockAt = 2.5f;
    private const float Flare = 0.7f;

    private const string HeatShader = """
        shader_type canvas_item;

        // 0: cold, lights out. 1: seething. Above 1: red hot, about to go.
        uniform float heat = 1.0;
        uniform float clock = 0.0;
        uniform sampler2D grain : repeat_enable, filter_linear;

        varying vec4 tint;

        void vertex() {
            tint = COLOR;
        }

        void fragment() {
            vec4 c = texture(TEXTURE, UV);
            // What glows in the painting: bright and warm, from orange to nearly white; never the iron (too
            // little green in it) or the grey stone (no warmer than it is cold).
            float glow = smoothstep(0.55, 0.9, c.r) * smoothstep(0.35, 0.6, c.g) * smoothstep(0.1, 0.35, c.r - c.b);
            float flicker = texture(grain, UV * 2.4 + vec2(clock * 0.11, -clock * 0.9)).r;
            float warm = clamp(heat, 0.0, 1.0);
            float over = max(heat - 1.0, 0.0);
            vec3 lights = mix(c.rgb * vec3(0.2, 0.17, 0.2),
                              c.rgb + vec3(0.2, 0.11, 0.0) * (0.3 + 0.7 * flicker) * (0.7 + over * 1.6), warm);
            vec3 iron = c.rgb;
            float grey = dot(iron, vec3(0.3, 0.55, 0.15));
            vec3 cold_iron = mix(iron, vec3(grey) * vec3(0.92, 0.95, 1.06), 0.4) * 0.84;
            vec3 hot_iron = iron + c.rgb * vec3(0.5, 0.05, -0.1) * over + vec3(0.09, 0.0, 0.0) * over;
            c.rgb = mix(mix(cold_iron, hot_iron, warm), lights, glow);
            COLOR = c * tint;
        }
        """;

    private const string RoomShader = """
        shader_type canvas_item;

        uniform float heat = 1.0;
        uniform float clock = 0.0;
        // Where the robot is in this picture, and how far its heat reaches, in shares of the picture.
        uniform vec2 centre = vec2(0.7, 0.45);
        uniform vec2 reach = vec2(0.3, 0.7);
        uniform sampler2D grain : repeat_enable, filter_linear;

        void fragment() {
            vec2 away = (UV - centre) / reach;
            float near = clamp(1.0 - dot(away, away), 0.0, 1.0);
            vec2 drift = vec2(texture(grain, UV * vec2(5.0, 3.0) + vec2(0.0, clock * 0.5)).r,
                              texture(grain, UV * vec2(3.0, 5.0) + vec2(0.4, clock * 0.62)).r) - 0.5;
            vec4 c = texture(TEXTURE, UV + drift * 0.014 * near * heat);
            // The robot's glow on the room behind it.
            c.rgb += vec3(0.2, 0.07, 0.0) * near * near * heat * 0.5;
            COLOR = c;
        }
        """;

    /// <summary>One Axebot of the cast.</summary>
    private sealed class Robot
    {
        public required SelectRig Rig;
        /// <summary>+1: it came from the left, flying right. -1: the other way.</summary>
        public float Side = 1f;
        public float Heat = 1f;
        /// <summary>Its own clock, so that no two breathe in step.</summary>
        public float Clock;
        public float Glance;
        public float GlanceAt;
        public float GlanceWay = 1f;
    }

    /// <summary>One piece of a broken robot.</summary>
    private sealed class Piece
    {
        public required Node2D Node;
        public Vector2 Velocity;
        public float Spin;
        public float Reach;
    }

    public Control Root { get; }

    /// <summary>Seconds of plain seething between two rounds of the joke.</summary>
    public (float Min, float Max) Pause { get; set; } = (9f, 13f);

    /// <summary>Seconds from being picked to the first round.</summary>
    public float FirstPause { get; set; } = 3.6f;

    private readonly SelectPictures _pictures;
    private readonly Node2D _stage = new();
    private readonly MoveArt _art = new();
    private readonly RandomNumberGenerator _random = new();
    private readonly Action _onFrame;
    private readonly Shader _heatShader = new() { Code = HeatShader };

    private readonly Sprite2D _room;
    private readonly ShaderMaterial _roomPaint;
    private readonly Sprite2D _aura;
    private readonly Node2D _cast = new();
    private readonly Node2D _wreck = new();
    private readonly List<Piece> _pieces = [];
    private ShaderMaterial? _wreckPaint;
    private readonly CpuParticles2D _steam;
    private readonly CpuParticles2D _jets;
    private readonly CpuParticles2D _embers;
    private readonly SelectImpact _impact;

    private readonly AudioStreamPlayer? _pick;

    private Robot _standing;
    private Robot? _coming;
    private int _round;
    private float _clock;
    private float _gag;        // the joke's clock; past Over the robot just seethes
    private float _untilNext;
    private float _picked;     // seconds since the character was picked
    private float _shake;
    private float _pop;
    private Vector2 _struck;
    private bool _pickDue;

    public SelectShow(SelectPictures pictures, SelectSounds sounds)
    {
        _pictures = pictures;
        _random.Randomize();
        Root = new Control { Name = "AxebotSelectShow", MouseFilter = Control.MouseFilterEnum.Ignore };
        Root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Root.AddChild(_stage);

        _roomPaint = new ShaderMaterial { Shader = new Shader { Code = RoomShader } };
        _roomPaint.SetShaderParameter("grain", _art.Noise);
        _room = new Sprite2D { Texture = pictures.Background, Centered = false, Material = _roomPaint };
        _stage.AddChild(_room);

        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _aura = new Sprite2D { Texture = _art.Soft, Material = add, Position = Place };
        _stage.AddChild(_aura);
        _stage.AddChild(_cast);

        _steam = new CpuParticles2D
        {
            Texture = _art.Soft, Amount = 14, Lifetime = 1.7f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle, EmissionRectExtents = new Vector2(158f, 34f) * Size,
            Direction = Vector2.Up, Spread = 16f, Gravity = new Vector2(0f, -158f * Size),
            InitialVelocityMin = 92f * Size, InitialVelocityMax = 224f * Size, ScaleAmountMin = 2f * Size, ScaleAmountMax = 3.4f * Size,
            ScaleAmountCurve = MoveKit.Shape((0f, 0.5f), (1f, 1.6f)),
            ColorRamp = Fading(new Color(0.93f, 0.87f, 0.8f), 0.2f)
        };
        _stage.AddChild(_steam);
        // What the head lets off as it works itself up: harder, straighter, more of it.
        _jets = new CpuParticles2D
        {
            Texture = _art.Soft, Amount = 26, Lifetime = 0.7f, Emitting = false,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle, EmissionRectExtents = new Vector2(171f, 26f) * Size,
            Direction = Vector2.Up, Spread = 30f, Gravity = new Vector2(0f, -395f * Size),
            InitialVelocityMin = 500f * Size, InitialVelocityMax = 1080f * Size, ScaleAmountMin = 1.6f * Size, ScaleAmountMax = 2.9f * Size,
            ScaleAmountCurve = MoveKit.Shape((0f, 0.45f), (1f, 1.7f)),
            ColorRamp = Fading(new Color(0.96f, 0.9f, 0.82f), 0.26f)
        };
        _stage.AddChild(_jets);
        _embers = new CpuParticles2D
        {
            Texture = _art.Lump, Amount = 24, Lifetime = 1.5f, Material = add,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle, EmissionRectExtents = new Vector2(300f, 290f) * Size,
            Direction = Vector2.Up, Spread = 40f, Gravity = new Vector2(0f, -340f * Size),
            InitialVelocityMin = 80f * Size, InitialVelocityMax = 340f * Size, ScaleAmountMin = 0.105f * Size, ScaleAmountMax = 0.26f * Size,
            ScaleAmountCurve = MoveKit.Shape((0f, 1f), (0.7f, 0.8f), (1f, 0f)),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.5f, 1f],
                Colors = [new Color(1f, 0.8f, 0.36f), new Color(1f, 0.46f, 0.12f), new Color(0.7f, 0.16f, 0.04f, 0f)]
            }
        };
        _stage.AddChild(_embers);

        _stage.AddChild(_wreck);
        _impact = new SelectImpact(_art, Size, Gravity);
        _stage.AddChild(_impact.Root);

        _pick = Player(sounds.Pick);

        _standing = Enter(1f);
        _onFrame = Frame;
        Root.Resized += Fit;
        Root.TreeEntered += () =>
        {
            Fit();
            Begin();
            Root.GetTree().ProcessFrame += _onFrame;
        };
        Root.TreeExiting += () => Root.GetTree().ProcessFrame -= _onFrame;
    }

    // ---- Setting up ---------------------------------------------------------------------------------------

    private static Gradient Fading(Color colour, float alpha) => new()
    {
        Offsets = [0f, 0.2f, 1f],
        Colors = [new Color(colour, 0f), new Color(colour, alpha), new Color(colour, 0f)]
    };

    private AudioStreamPlayer? Player(AudioStream? sound)
    {
        if (sound == null)
        {
            return null;
        }

        AudioStreamPlayer player = new() { Stream = sound };
        // The bus whose volume the game sets from the player's settings.
        if (AudioServer.GetBusIndex("SFX") >= 0)
        {
            player.Bus = "SFX";
        }

        Root.AddChild(player);
        return player;
    }

    /// <summary>A new robot of the cast.</summary>
    private Robot Enter(float side)
    {
        ShaderMaterial paint = new() { Shader = _heatShader };
        paint.SetShaderParameter("grain", _art.Noise);
        _round++;
        SelectRig rig = new(_pictures.Piece, paint);
        rig.Root.Position = Place;
        rig.Root.Scale = Vector2.One * Size;
        _cast.AddChild(rig.Root);
        return new Robot { Rig = rig, Side = side, Clock = _random.RandfRange(0f, 20f), GlanceAt = _random.RandfRange(2f, 4f) };
    }

    private void Fit()
    {
        Vector2 box = Root.Size;
        // The stage keeps its size and its middle; a wider screen only shows more of the room.
        _stage.Position = (box - StageSize) * 0.5f;
        Vector2 picture = _pictures.Background.GetSize();
        // Close in on the room as on the robot: its floor edge is below the screen.
        float scale = Mathf.Max(1.75f, (box.X + 80f) / picture.X);
        _room.Scale = Vector2.One * scale;
        // The painting's floor edge is 0.82 of the way down it.
        _room.Position = new Vector2((StageSize.X - picture.X * scale) * 0.5f, FloorLine - picture.Y * scale * 0.82f);
        _roomPaint.SetShaderParameter("centre", (Place + new Vector2(0f, -184f * Size) - _room.Position) / (picture * scale));
    }

    // ---- Poses --------------------------------------------------------------------------------------------

    private static float Wave(float clock, float period, float lead) => Mathf.Sin(Mathf.Tau * (clock / period + lead));

    // How far the upper arms are raised and the elbows turned in while it just stands.
    private const float ArmUp = 0.42f;
    private const float ElbowIn = 0.16f;

    /// <summary>Standing and seething. Nothing moves in step: each piece has its own period, and what hangs
    /// further out turns later. <paramref name="flex"/> 0..1 is how far it has worked itself up: arms coming
    /// up, everything shaking.</summary>
    private static SelectPose Standing(Robot robot, float flex)
    {
        float clock = robot.Clock;
        float shake = 0.4f + 5.5f * flex;
        Vector2 shiver = new Vector2(Mathf.Sin(clock * 71f) + Mathf.Sin(clock * 113f), Mathf.Sin(clock * 89f)) * 0.5f * shake;
        return new SelectPose
        {
            // A little sunk on its legs, so that there is room to rise.
            Body = new Vector2(5f * Wave(clock, 5.3f, 0.1f), 16f + 8f * Wave(clock, 3.7f, 0f) - 14f * flex) + shiver,
            Lean = 0.014f * Wave(clock, 4.3f, 0.2f),
            Head = 0.04f * Wave(clock, 3.7f, -0.14f) + 0.02f * Wave(clock, 6.1f, 0.3f) + robot.Glance - 0.05f * flex,
            // Both tools held up beside the head, where a close view still has them.
            ArmL = ArmUp + 0.05f * Wave(clock, 4.9f, 0.05f) + 0.2f * flex,
            ElbowL = ElbowIn + 0.07f * Wave(clock, 4.9f, -0.12f) + 0.2f * flex + 0.03f * flex * Mathf.Sin(clock * 47f),
            ArmR = -ArmUp - 0.05f * Wave(clock, 4.5f, 0.4f) - 0.2f * flex,
            ElbowR = -ElbowIn - 0.07f * Wave(clock, 4.5f, 0.22f) - 0.2f * flex - 0.03f * flex * Mathf.Sin(clock * 53f),
            Planted = 1f
        };
    }

    /// <summary>Flying in from the left, hammer first. (From the right it is this in a mirror, axe first.)</summary>
    private static SelectPose Lunge() => new()
    {
        Body = new Vector2(0f, -30f),
        Lean = 0.3f,
        Head = 0.12f,
        // The hammer arm straight out ahead, the hammer's face leading.
        ArmR = -0.22f,
        ElbowR = 0.79f,
        // The axe arm thrown back.
        ArmL = -0.55f,
        ElbowL = -0.35f,
        FootL = new Vector2(-170f, -50f),
        FootR = new Vector2(-230f, -120f),
        Planted = 0f
    };

    /// <summary>Just after the blow: the swing carried through, leaning back against its own speed.</summary>
    private static SelectPose Through() => new()
    {
        Body = new Vector2(0f, 34f),
        Lean = -0.1f,
        Head = -0.1f,
        ArmR = 0.35f,
        ElbowR = 1.15f,
        ArmL = 0.1f,
        ElbowL = 0.2f,
        Planted = 1f
    };

    /// <summary>Lighting up: both arms thrown high, head back.</summary>
    private static SelectPose Roar() => new()
    {
        Body = new Vector2(0f, -8f),
        Head = -0.14f,
        ArmL = 0.55f,
        ElbowL = 0.12f,
        ArmR = -0.55f,
        ElbowR = -0.12f,
        Planted = 1f
    };

    private static SelectPose Facing(SelectPose pose, float side) => side > 0f ? pose : pose.Mirrored();

    // ---- The show -----------------------------------------------------------------------------------------

    private void Begin()
    {
        // Just seething, the first round a little way off.
        _gag = Over;
        _untilNext = FirstPause;
        _picked = 0f;
        _pop = 0.16f;
        _standing.Rig.Apply(Standing(_standing, 0f), 0f, snap: true);
        // The sound waits for the first frame: its player is not in the tree yet.
        _pickDue = true;
    }

    private static bool Reached(float before, float now, float moment) => before < moment && now >= moment;

    /// <summary>1 at a moment after the pick, falling to 0 over the flare's length; 0 before it.</summary>
    private float Flared(float moment) => _picked < moment ? 0f : Mathf.Clamp(1f - (_picked - moment) / Flare, 0f, 1f);

    /// <summary>Whether the head is letting off a burst of steam for one of those moments.</summary>
    private bool Puffing => (_picked >= BlastAt && _picked <= BlastAt + 0.35f) || (_picked >= LockAt && _picked <= LockAt + 0.3f);

    private void Frame()
    {
        float delta = (float)Root.GetProcessDeltaTime();
        _clock += delta;
        float picked = _picked;
        _picked += delta;
        if (_pickDue)
        {
            _pickDue = false;
            _pick?.Play();
        }

        if (Reached(picked, _picked, LockAt))
        {
            // Its works lock: a jolt, a puff.
            _shake = 20f;
            _jets.Restart();
            _jets.Emitting = true;
        }

        if (Reached(picked, _picked, BlastAt))
        {
            // The blast: it flares up.
            _shake = 34f;
            _jets.Restart();
            _jets.Emitting = true;
        }

        float before = _gag;
        if (_gag >= Over)
        {
            // Plain seething; the joke comes round again after a while.
            _untilNext -= delta;
            if (_untilNext <= 0f)
            {
                _gag = 0f;
                before = -1f;
            }
        }
        else
        {
            _gag += delta;
            if (_gag >= Over)
            {
                _untilNext = _random.RandfRange(Pause.Min, Pause.Max);
            }
        }

        if (Reached(before, _gag, Hit - Flight))
        {
            // From the left the first time, then turn about.
            _coming = Enter(_round % 2 == 1 ? 1f : -1f);
            _coming.Heat = 0.45f;
        }

        if (Reached(before, _gag, Hit) && _coming != null)
        {
            Strike();
        }

        if (Reached(before, _gag, Burst))
        {
            Scatter();
        }

        if (Reached(before, _gag, Touch))
        {
            _shake = 18f;
        }

        if (Reached(before, _gag, Ignite))
        {
            _jets.Restart();
            _jets.Emitting = true;
        }

        // Between the blow and the pieces flying, everything holds still.
        if (_gag < Hit || _gag >= Burst)
        {
            PoseStanding(delta);
            if (_coming != null)
            {
                PoseComing();
            }
        }

        _impact.Advance(delta);
        MovePieces(delta);
        Effects();

        _shake = Mathf.Max(0f, _shake - delta * 90f);
        Vector2 jolt = new Vector2(_random.RandfRange(-1f, 1f), _random.RandfRange(-1f, 1f)) * _shake;
        _stage.Position = (Root.Size - StageSize) * 0.5f + jolt;
    }

    /// <summary>The robot whose place this is: seething, working itself up, or just arrived.</summary>
    private void PoseStanding(float delta)
    {
        Robot robot = _standing;
        robot.Clock += delta;
        Glance(robot, delta);
        SelectPose pose;
        Vector2 at = Place;
        float swell = 1f;
        if (_gag < Hit)
        {
            // Working itself up: hotter, arms coming up, shaking.
            float along = _gag / Hit;
            float flex = along * along;
            robot.Heat = 1f + 0.6f * flex;
            pose = Standing(robot, flex);
            swell = 1f + 0.04f * flex;
            if (_coming != null)
            {
                // It hears something.
                pose.Head -= 0.2f * _coming.Side;
            }
        }
        else if (_gag < Over)
        {
            // Arrived: skidding in past its place and back, the swing carried through; then it lights up.
            float since = _gag - Burst;
            float slide = since < 0.24f
                ? Mathf.Lerp(-Short, 92f * Size, MoveCurve.Shape(since / 0.24f, Ease.Out))
                : Mathf.Lerp(92f * Size, 0f, MoveCurve.Shape((since - 0.24f) / 0.34f, Ease.InOut));
            // Down out of the air as it skids.
            float drop = Rise * (1f - MoveCurve.Shape(Mathf.Clamp(since / 0.26f, 0f, 1f), Ease.In));
            at += new Vector2(slide * robot.Side, -drop);
            SelectPose stand = Standing(robot, 0f);
            pose = since < 0.2f
                ? SelectPose.Blend(Facing(Lunge(), robot.Side), Facing(Through(), robot.Side), MoveCurve.Shape(since / 0.2f, Ease.Out))
                : SelectPose.Blend(Facing(Through(), robot.Side), stand, MoveCurve.Shape((since - 0.2f) / 0.45f, Ease.InOut));
            float lit = _gag - Ignite;
            if (lit >= 0f)
            {
                float roar = MoveKit.Window(lit, 0f, 0.75f, 0.1f, 0.4f);
                pose = SelectPose.Blend(pose, Roar(), roar);
                robot.Heat = lit < 0.2f
                    ? Mathf.Lerp(0.45f, 1.35f, MoveCurve.Shape(lit / 0.2f, Ease.Out))
                    : Mathf.Lerp(1.35f, 1f, MoveCurve.Shape((lit - 0.2f) / 0.6f, Ease.InOut));
                swell = 1f + 0.05f * roar;
            }
        }
        else
        {
            // Just seething; when it has just been picked, flaring up with the blast, arms thrown high.
            // While its works run after that it shudders, and when they lock it flares once more.
            float flare = Mathf.Max(Flared(BlastAt), 0.7f * Flared(LockAt));
            float working = MoveKit.Window(_picked, BlastAt, LockAt, 0.3f, 0.08f);
            robot.Heat = 1f + 0.6f * flare * flare + 0.2f * working;
            pose = SelectPose.Blend(Standing(robot, 0.4f * working), Roar(), MoveKit.Window(_picked, BlastAt, BlastAt + 0.6f, 0.05f, 0.35f));
            swell = 1f + 0.05f * flare * flare;
        }

        if (_pop > 0f)
        {
            // Picked: it comes up with a start.
            _pop = Mathf.Max(0f, _pop - delta);
            swell *= 1f + 0.5f * _pop;
        }

        robot.Rig.Root.Position = at;
        robot.Rig.Root.Scale = Vector2.One * Size * swell;
        robot.Rig.Apply(pose, delta);
        robot.Rig.Paint.SetShaderParameter("heat", robot.Heat);
        robot.Rig.Paint.SetShaderParameter("clock", _clock);
    }

    /// <summary>Now and then it tips its head, as if at a noise.</summary>
    private void Glance(Robot robot, float delta)
    {
        if (robot.GlanceAt >= 0f && robot.GlanceAt - delta < 0f)
        {
            robot.GlanceWay = _random.Randf() < 0.5f ? -1f : 1f;
        }

        robot.GlanceAt -= delta;
        float target = 0f;
        if (robot.GlanceAt < 0f)
        {
            target = 0.11f * robot.GlanceWay;
            if (robot.GlanceAt < -0.9f)
            {
                robot.GlanceAt = _random.RandfRange(3.5f, 7f);
            }
        }

        robot.Glance = Mathf.Lerp(robot.Glance, target, 1f - Mathf.Exp(-delta * 9f));
    }

    /// <summary>The newcomer in the air: straight at the other one, tool first. It holds the pose stiffly;
    /// nothing swings until the blow is struck.</summary>
    private void PoseComing()
    {
        Robot robot = _coming!;
        float along = Mathf.Clamp((_gag - (Hit - Flight)) / Flight, 0f, 1f);
        float from = (robot.Side > 0f ? Place.X : StageSize.X - Place.X) + 1180f * Size;
        robot.Rig.Root.Position = Place - new Vector2(Mathf.Lerp(from, Short, along) * robot.Side, Rise);
        robot.Rig.Apply(Facing(Lunge(), robot.Side), 0f, snap: true);
        robot.Rig.Paint.SetShaderParameter("heat", robot.Heat);
        robot.Rig.Paint.SetShaderParameter("clock", _clock);
    }

    private void Effects()
    {
        Robot robot = _standing;
        float heat = robot.Heat;
        // Steam off the head, sparks off the body, wherever they are now.
        _steam.Position = robot.Rig.On("head", HeadTop);
        _jets.Position = _steam.Position;
        _embers.Position = robot.Rig.On("body", Belly);
        _steam.Emitting = heat > 0.7f;
        _embers.Emitting = heat > 0.7f;
        if (_gag < Hit)
        {
            _jets.Emitting = _gag > 0.25f;
        }
        else if ((_gag < Ignite || _gag > Ignite + 0.35f) && !Puffing)
        {
            _jets.Emitting = false;
        }

        float glow = Mathf.Clamp(heat, 0f, 1.6f);
        _aura.Position = _embers.Position;
        _aura.Scale = Vector2.One * Size * (14.5f + 0.8f * Mathf.Sin(_clock * 5.3f) + 5.3f * Mathf.Max(heat - 1f, 0f));
        _aura.Modulate = new Color(1f, 0.42f, 0.1f, (0.22f + 0.05f * Mathf.Sin(_clock * 7.9f)) * glow);
        _roomPaint.SetShaderParameter("heat", glow);
        _roomPaint.SetShaderParameter("clock", _clock);
    }

    // ---- The blow and the pieces ---------------------------------------------------------------------------

    /// <summary>The tool lands: the robot that stood there is in pieces, still in place, the cracks showing
    /// between them; the newcomer has the place now.</summary>
    private void Strike()
    {
        Robot hit = _standing;
        Robot by = _coming!;
        PoseComing();
        _standing = by;
        _coming = null;
        _shake = 38f;

        _struck = by.Side > 0f ? by.Rig.On("arm_r_lower", HammerFace) : by.Rig.On("arm_l_lower", AxeFace);
        _impact.Strike(_struck, new Vector2(by.Side, -0.25f).Normalized());

        foreach (Piece old in _pieces)
        {
            old.Node.QueueFree();
        }

        _pieces.Clear();
        _wreckPaint = hit.Rig.Paint;
        BreakBody(hit.Rig.BodyPicture, by.Side);
        foreach (Node2D holder in hit.Rig.TakeApart(_wreck))
        {
            _pieces.Add(new Piece { Node = holder, Reach = (holder.GetChild<Sprite2D>(0).Texture.GetSize() * holder.Scale).Length() });
        }

        hit.Rig.Root.QueueFree();
        foreach (Piece piece in _pieces)
        {
            // Sprung a little apart already.
            Vector2 away = piece.Node.Position - _struck;
            float near = Mathf.Clamp(1f - away.Length() / (920f * Size), 0f, 1f);
            piece.Node.Position += (away.Normalized() * (8f + 18f * near) + new Vector2(26f * near * by.Side, 0f)) * Size;
            piece.Node.Rotation += _random.RandfRange(-0.05f, 0.05f);
        }
    }

    /// <summary>Cuts the body's picture into the lumps it flies apart in: small where it was struck.</summary>
    private void BreakBody(Sprite2D body, float side)
    {
        Vector2 size = body.Texture.GetSize();
        Transform2D placed = _wreck.GlobalTransform.AffineInverse() * body.GlobalTransform;
        Vector2 blow = new(side > 0f ? size.X * 0.12f : size.X * 0.88f, size.Y * 0.25f);
        List<Vector2> seeds = [];
        int tries = 0;
        while (seeds.Count < 17 && tries++ < 400)
        {
            Vector2 seed = seeds.Count < 9
                ? blow + Vector2.FromAngle(_random.RandfRange(0f, Mathf.Tau)) * size.X * 0.45f * Mathf.Sqrt(_random.Randf())
                : new Vector2(_random.RandfRange(0f, size.X), _random.RandfRange(0f, size.Y));
            if (seed.X > 0f && seed.Y > 0f && seed.X < size.X && seed.Y < size.Y && seeds.All(other => other.DistanceTo(seed) > size.X * 0.11f))
            {
                seeds.Add(seed);
            }
        }

        foreach (Vector2 seed in seeds)
        {
            // The part of the picture nearer to this seed than to any other.
            List<Vector2> cell = [Vector2.Zero, new Vector2(size.X, 0f), size, new Vector2(0f, size.Y)];
            foreach (Vector2 other in seeds)
            {
                if (other != seed && cell.Count >= 3)
                {
                    cell = Keep(cell, (seed + other) * 0.5f, other - seed);
                }
            }

            if (cell.Count < 3)
            {
                continue;
            }

            Vector2 middle = cell.Aggregate(Vector2.Zero, (sum, point) => sum + point) / cell.Count;
            Polygon2D lump = new()
            {
                Texture = body.Texture, Polygon = cell.Select(point => point - middle).ToArray(), UV = cell.ToArray(),
                Material = body.Material, Position = placed * middle, Rotation = placed.Rotation, Scale = placed.Scale
            };
            _wreck.AddChild(lump);
            _pieces.Add(new Piece { Node = lump, Reach = size.Length() * placed.Scale.X * 0.3f });
        }
    }

    /// <summary>The part of a polygon on the near side of the line through a point, across a direction.</summary>
    private static List<Vector2> Keep(List<Vector2> polygon, Vector2 through, Vector2 across)
    {
        List<Vector2> kept = [];
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector2 from = polygon[i];
            Vector2 to = polygon[(i + 1) % polygon.Count];
            float fromSide = (from - through).Dot(across);
            float toSide = (to - through).Dot(across);
            if (fromSide <= 0f)
            {
                kept.Add(from);
            }

            if (fromSide <= 0f != toSide <= 0f)
            {
                kept.Add(from.Lerp(to, fromSide / (fromSide - toSide)));
            }
        }

        return kept;
    }

    /// <summary>The pieces go: away from the blow and along with it.</summary>
    private void Scatter()
    {
        _shake = 28f;
        _impact.Release();
        float side = _standing.Side;
        foreach (Piece piece in _pieces)
        {
            Vector2 away = piece.Node.Position - _struck;
            float near = Mathf.Clamp(1f - away.Length() / (1050f * Size), 0f, 1f);
            Vector2 way = away.Normalized();
            // Away from the blow, but never back into the one who dealt it.
            if (way.X * side < 0f)
            {
                way.X *= -0.35f;
            }

            piece.Velocity = (way * Mathf.Lerp(920f, 3030f, near) * _random.RandfRange(0.7f, 1.3f)
                + new Vector2(side * Mathf.Lerp(1180f, 3160f, near), -_random.RandfRange(400f, 1700f))) * Size;
            // Big pieces turn slowly.
            piece.Spin = _random.RandfRange(-11f, 11f) / Mathf.Clamp(piece.Reach / (500f * Size), 0.4f, 1.8f);
        }
    }

    private void MovePieces(float delta)
    {
        if (_pieces.Count == 0)
        {
            return;
        }

        // Red hot from the blow, cooling as they fly.
        _wreckPaint?.SetShaderParameter("heat", Mathf.Lerp(1.6f, 0.4f, Mathf.Clamp((_gag - Burst) / 0.9f, 0f, 1f)));
        _wreckPaint?.SetShaderParameter("clock", _clock);
        if (_gag >= Hit && _gag < Burst)
        {
            return;
        }

        for (int i = _pieces.Count - 1; i >= 0; i--)
        {
            Piece piece = _pieces[i];
            piece.Velocity += new Vector2(0f, Gravity * delta);
            piece.Node.Position += piece.Velocity * delta;
            piece.Node.Rotation += piece.Spin * delta;
            Vector2 at = piece.Node.Position;
            if (at.Y > StageSize.Y + 800f || at.X < -900f || at.X > StageSize.X + 900f)
            {
                piece.Node.QueueFree();
                _pieces.RemoveAt(i);
            }
        }
    }
}
