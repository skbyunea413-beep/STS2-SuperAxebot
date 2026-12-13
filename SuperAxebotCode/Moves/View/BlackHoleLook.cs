using Godot;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 블랙홀 형상 (Black Hole Form): the change, and how the Axebot stands while the form is on.
///
/// The change (asked for 2026-12-06): the belly grate bangs open on a black hole; the Axebot shakes harder and
/// harder as it pulls; its head is dragged down into it, then one arm and the other; the hole in the belly
/// closes over them and a black hole swells up out of the empty collar where the head was, a flat ring of
/// burning matter spinning out round it; at either end of the ring a knot of dust and fire churns, and out
/// of each an arm shoots and a hand opens at the end of it like a bud.
///
/// The standing look: the black hole floats over the collar with its ring turning; the ring unwinds to either
/// side into two great arms of dark dust with fire down their outer edge, which curl down round the body and
/// end in clawed hands hovering just off the floor. The belly grate hangs open on blackness. (The fourth idea
/// of the second concept sheet, art/gen/blackhole, picked by the user: "only the hands with joints; the
/// turning shape at the black hole and the nebula of the arms as particles", and then "make the hands look
/// more like shimmering particles".)
///
/// Not a move but a state: it stays, like the barrier, while moves come and go (<see cref="Enter"/>,
/// <see cref="Leave"/>). Nothing here is a picture: the hole, the ring, the arms and the hands are flat
/// shapes drawn each frame. A hand is jointed (a palm, a thumb and four fingers of two joints and a claw,
/// posed from code) but is drawn as the same stuff as the arm: each finger is a thin stream with running,
/// ragged edges. All sizes are in the sprite's own space (y down; the Axebot's round body is about 1900
/// across).
///
/// 블랙홀 타격 (Black Hole Strike, asked for 2026-12-06: "both hands clench; a black hole pops out at the
/// middle of each enemy, grows and grows, then softly bursts into black particles and is gone", and then
/// "give it impact: the hole's coming should work as the hit effect; faster; a moment of inverted colour,
/// bang, as it is driven in") is played by
/// the form's own hands (<see cref="Strike"/>): the fists close and are drawn up, squeezing harder as the
/// holes grow, and spring open as they burst. The holes are drawn in front of the enemies, on the fight's
/// own effect layer, and run on by themselves: the card that asked for them is not kept waiting.
/// </summary>
public sealed partial class BlackHoleLook : IAxebotMove
{
    /// <summary>Seconds into the change at which the belly grate bangs open.</summary>
    public const float OpenTime = 0.18f;

    /// <summary>Seconds in at which the black hole comes up out of the collar: the form is on from here.</summary>
    public const float RiseTime = 1.5f;

    /// <summary>Seconds in at which the arms shoot out.</summary>
    public const float ArmsTime = 1.95f;

    /// <summary>Seconds in at which it has all settled into the standing look.</summary>
    public const float Length = 2.95f;

    /// <summary>Seconds into the strike at which the holes pop out on the enemies (the fists are shut): the
    /// moment of the blow. Whoever asked for the strike need wait no longer than this.</summary>
    public const float StrikeHoleTime = 0.1f;

    /// <summary>Seconds into the strike at which the holes burst.</summary>
    public const float StrikeBurstTime = 0.56f;

    /// <summary>Seconds the strike takes, to the hands open and hanging again.</summary>
    public const float StrikeLength = StrikeBurstTime + 0.9f;

    /// <summary>Seconds the burst of 초신성 수비's reflection takes, to the last of its smoke gone.</summary>
    public const float ReflectLength = 1.05f;

    /// <summary>Seconds 초신성 수비's light takes, from its start in the middle to the glow gone.</summary>
    public const float GuardLength = 1.15f;

    private const float GuardFar = 3900f; // how far out the light runs (past the hands)
    private const float GuardWide = 300f; // how soft its edge is
    private const float GuardGlow = 0.3f; // how much light is added behind the front...
    private const float GuardFilm = 0.3f; // ...and how much more by the film at the front

    // Flat shapes drawn from code, with the same light added as the paint shader adds to the body.
    private const string NovaShader = "shader_type canvas_item;\n" + AxebotPainter.NovaCode + """
        varying vec2 place;

        void vertex() {
            place = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
        }

        void fragment() {
            // Not what is black: a black hole stays black whatever light falls on it.
            float lit = smoothstep(0.05, 0.12, max(COLOR.r, max(COLOR.g, COLOR.b)));
            COLOR = vec4(min(COLOR.rgb + nova_light(place) * lit, vec3(1.0)), COLOR.a);
        }
        """;

    private const float StrikeHole = 600f; // a hole on an enemy as it bursts (the sprite's own space)
    private const float Lingers = 0.85f; // seconds the pieces of a burst hole last
    private const float FlipFor = 0.07f; // seconds the colours round a hole are turned inside out as it lands

    // Shows what is behind it with every colour turned to its opposite.
    internal const string FlipShader = """
        shader_type canvas_item;
        uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_nearest;

        void fragment() {
            COLOR = vec4(vec3(1.0) - texture(screen, SCREEN_UV).rgb, 1.0);
        }
        """;
    // What is behind it with its red, green and blue pulled apart sideways, as far as the corner's alpha says.
    internal const string SplitShader = """
        shader_type canvas_item;
        uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear;
        uniform vec2 split = vec2(0.0);

        void fragment() {
            vec2 shift = split * COLOR.a * SCREEN_PIXEL_SIZE;
            COLOR = vec4(texture(screen, SCREEN_UV + shift).r, texture(screen, SCREEN_UV).g, texture(screen, SCREEN_UV - shift).b, 1.0);
        }
        """;
    private const int Motes = 60; // the black pieces a hole bursts into
    private const int Falls = 18; // what a hole on an enemy draws in

    private const float HeadGoes = 0.6f; // the head lets go of the collar...
    private const float HeadGone = 1f; // ...and is down the hole
    private const float ArmGoes = 0.86f;
    private const float ArmGone = 1.24f;
    private const float ArmGap = 0.1f; // the second arm after the first
    private const float Swallowed = 1.36f; // the hole in the belly closes
    private const float Fade = 0.5f; // seconds to go, when the form is taken off

    private const float HoleRise = 420f; // the hole's middle above the collar
    private const float HoleSize = 310f;
    private const float RingWide = 1080f; // the ring's outer half-width...
    private const float RingFlat = 0.27f; // ...and how flat it looks from the side
    private const float RingTilt = -0.19f;
    private const float BellySize = 236f;

    private const int Streaks = 34;
    private const int Shards = 46; // per arm
    private const int Flecks = 18; // per arm
    private const int Stars = 9; // per arm
    private const int Chunks = 64; // per arm: the big pieces it is made of
    private const int Fingers = 4;
    private const int Draughts = 30; // what the belly hole draws in
    private const int Path = 24; // most places along one finger

    private static readonly Color Void = new("07050c");
    private static readonly Color Dust = new("2a1a47");
    private static readonly Color DustLight = new("4a3180");
    private static readonly Color DustDeep = new("170e2a");
    private static readonly Color Ember = new("b8400f");
    private static readonly Color Fire = new("f07a1c");
    private static readonly Color Flame = new("ffb030");
    private static readonly Color Glare = new("ffe27a");
    private static readonly Color Star = new("ffe9b0");
    private static readonly Color MistLight = new("a188de");
    // The threads that whirl round the reflection's burst: pale ones, and a few of deep blue and magenta.
    private static readonly Color Thread = new("f6f0ff");
    private static readonly Color ThreadBlue = new("4b3df0");
    private static readonly Color ThreadPink = new("d63fd2");
    private static readonly StringName Split = "split";

    private static readonly string[] HeadSlots = ["head", "head grates"];
    private static readonly string[][] ArmSlots =
    [
        ["arm 2", "top arm 1", "axe"],
        ["bottom arm fill", "hammer", "bottom arm left", "arm upper left"]
    ];

    private static readonly StringName FindSlot = "find_slot";
    private static readonly StringName SetColor = "set_color";
    private static readonly StringName NormalMaterial = "normal_material";
    private static readonly StringName NovaFilm = "nova_film";
    private static readonly StringName NovaAt = "nova_at";
    private static readonly StringName NovaReach = "nova_reach";
    private static readonly StringName NovaWide = "nova_wide";
    private static readonly StringName NovaPower = "nova_power";

    private struct Streak
    {
        public float Radius; // 0 at the hole's edge, 1 at the ring's rim
        public float Angle;
        public float Long;
        public float Thick;
        public int Tone;
    }

    private struct Shard
    {
        public float Offset; // where it starts along the arm, 0..1
        public float Speed;
        public float Side; // across the arm, -1..1
        public float Long;
        public float Wide;
        public int Tone;
    }

    private struct Mote
    {
        public float Angle; // which way out of the hole
        public float From; // where in the hole it starts, 0 the middle .. 1 the edge
        public float Far; // how far it drifts, in hole sizes
        public float Size; // in hole sizes
        public float Life; // seconds
        public float Late; // seconds after the burst
        public float Spin;
        public int Tone;
    }

    /// <summary>One enemy's hole.</summary>
    private sealed class Blow
    {
        public Vector2 At;
        public Node2D? Victim;
        public Vector2 Home; // where the enemy's body stood, in its parent's terms
        public float Seed;
        public float Age; // seconds since the fists began to close on it
        public float Knock; // -1 or 1: which way along the floor the blow drives the enemy

        /// <summary>0 as the hole pops out .. 1 as it bursts.</summary>
        public float Grown => Mathf.Clamp((Age - StrikeHoleTime) / (StrikeBurstTime - StrikeHoleTime), 0f, 1f);
    }

    /// <summary>What is left of a hole that has burst. It outlasts the strike: the next one may start
    /// while the pieces of the last are still in the air.</summary>
    private sealed class Remains
    {
        public Vector2 At;
        public float Seed;
        public float Size;
        public float After; // seconds since it burst
    }

    private sealed class Arm
    {
        public required float Way; // -1 the arm on the left of the picture, 1 the one on the right
        public required float Late; // seconds after the other
        // The arm is a chain of three lengths hung from the hole: where each one ends, and how fast it moves.
        public Vector2 Shoulder;
        public Vector2 ShoulderSpeed;
        public Vector2 Elbow;
        public Vector2 ElbowSpeed;
        public Vector2 Wrist;
        public Vector2 WristSpeed;
        public bool Placed;
        public Vector2 P0, P1, P2, P3;
        public float Reach; // how much of its length is out, 0..1
        public float Open; // the hand: 0 a bud, 1 open (more than 1 for a moment as it springs open)
        public float Knot; // the knot of dust at the ring's end that it comes out of
        public readonly Shard[] Shards = new Shard[BlackHoleLook.Shards];
        public readonly Shard[] Flecks = new Shard[BlackHoleLook.Flecks];
        public readonly Shard[] Stars = new Shard[BlackHoleLook.Stars];
        public readonly Shard[] Pieces = new Shard[Chunks];
    }

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly FurnaceHatch _hatch;
    private readonly GodotObject?[] _headSlots;
    private readonly GodotObject?[][] _armSlots;
    private readonly int _head;
    private readonly int _cog;
    private readonly int _body;
    private readonly int[] _armBones;
    private readonly Node2D? _back;
    private readonly Node2D _behind = new() { Visible = false };
    private readonly Node2D _front = new() { Visible = false };
    // The reflection's burst, over all that, in this order: a copy of the screen, the colours turned inside
    // out for a moment as it goes off, and the burst.
    private readonly BackBufferCopy _burstCopy = new() { CopyMode = BackBufferCopy.CopyModeEnum.Viewport, Visible = false };
    private readonly Node2D _burstFlip = new() { Visible = false };
    private readonly Node2D _burstOn = new() { Visible = false };
    // ...and over the burst, a second copy of the screen and its colours pulled apart.
    private readonly BackBufferCopy _splitCopy = new() { CopyMode = BackBufferCopy.CopyModeEnum.Viewport, Visible = false };
    private readonly Node2D _burstSplit = new() { Visible = false };
    private readonly ShaderMaterial _splitPaint = new() { Shader = new Shader { Code = SplitShader } };
    private readonly ShapeBatch _splitShapes = new();
    // Everything is drawn through these: one piece of work for each item, not one for each shape.
    private readonly ShapeBatch _frontShapes = new();
    private readonly ShapeBatch _behindShapes = new();
    private readonly ShapeBatch _burstShapes = new();
    private readonly ShapeBatch _flipShapes = new();
    private readonly ShapeBatch _holeShapes = new();
    private ShapeBatch _to; // the one being drawn into
    private readonly Streak[] _streaks = new Streak[Streaks];
    private readonly Shard[] _draughts = new Shard[Draughts];
    private readonly Arm[] _arms = [new Arm { Way = -1f, Late = 0f }, new Arm { Way = 1f, Late = 0.07f }];
    private readonly RandomNumberGenerator _dice = new() { Seed = 29 };

    // One finger's places, worked out and then drawn.
    private readonly Vector2[] _pathAt = new Vector2[Path];
    private readonly Vector2[] _pathWay = new Vector2[Path];
    private readonly float[] _pathHalf = new float[Path];
    private readonly float[] _pathFire = new float[Path];

    private readonly Mote[] _motes = new Mote[Motes];
    private readonly List<Blow> _blows = [];
    private readonly List<Remains> _remains = [];
    private Node2D? _strikeOn; // holds what is drawn on the enemies, in this order:
    private BackBufferCopy? _flipCopy; // a copy of the screen, for...
    private Node2D? _flipOn; // ...the colours turned inside out round a hole as it lands...
    private Node2D? _holesOn; // ...and over that the holes and their pieces
    private float _hands = -1f; // seconds since the fists began to close; less than 0 with no strike on
    private float _opening = -1f; // seconds since the last hole burst; less than 0 while any is growing
    private float _gripFrom; // how shut the hands were as the fists began to close
    private int _struck; // holes made so far, so that no two alike stand side by side
    private float _unit = 1f; // one of the sprite's units on the screen
    private float _grip; // the fists: 0 open, 1 shut
    private float _quick; // how much the arms hurry: 1 while the strike has them
    private float _squeeze; // 0..1 as the holes grow
    private float _rush; // the ring's extra turning while the fists are shut

    private readonly List<ShaderMaterial> _lit = []; // everything the guard's light is added to
    private ShaderMaterial? _nova; // for what is drawn here
    private readonly GammaRay _gamma; // 감마선 대분화: the ball, the beam and what the hands do for them
    private float _blast = -1f; // seconds into the burst of 초신성 수비's reflection
    private float _guard = -1f; // seconds into 초신성 수비
    private float _brace; // the arms drawn in before the body: 0..1

    private bool _wanted;
    private bool _release;
    private bool _shaking;
    private float _age = -1f;
    private float _last;
    private float _off;
    private float _clock;
    private float _delta;
    private float _headIn;
    private readonly float[] _armIn = new float[2];
    private float _holeGrown;
    private float _ringGrown;
    private float _belly;
    private Vector2 _hole;
    private Vector2 _waist;
    private Vector2 _mouth;

    /// <summary>"open" (the grate), "pull", "head", "arm" (twice), "shut", "rise", "arms", "settled"; and of
    /// the strike "grip", "hole", "burst"; of the guard "guard" and "reflect".</summary>
    public event Action<string>? Beat;

    /// <summary>True while the form is on, coming or going.</summary>
    public bool Playing => _age >= 0f;

    /// <summary>True from <see cref="Enter"/> to <see cref="Leave"/>.</summary>
    public bool On => _wanted;

    public BlackHoleLook(Node2D sprite, GodotObject skeleton, BonePuppet puppet, FurnaceHatch hatch)
    {
        _sprite = sprite;
        _gamma = new GammaRay(sprite);
        _gamma.Beat += beat => Beat?.Invoke("gamma_" + beat);
        _puppet = puppet;
        _hatch = hatch;
        _headSlots = HeadSlots.Select(name => skeleton.Call(FindSlot, name).AsGodotObject()).ToArray();
        _armSlots = ArmSlots.Select(names => names.Select(name => skeleton.Call(FindSlot, name).AsGodotObject()).ToArray()).ToArray();
        _head = puppet.Bone("head");
        _cog = puppet.Bone("cog");
        _body = puppet.Bone("body");
        _armBones = [puppet.Bone("arm_upper_r"), puppet.Bone("arm_upper_l")];
        _nearElbow = puppet.Bone("arm_lower_r");
        _farElbow = puppet.Bone("arm_lower_l");
        _behind.Connect(CanvasItem.SignalName.Draw, Callable.From(DrawBehind));
        _front.Connect(CanvasItem.SignalName.Draw, Callable.From(DrawFront));

        // Behind the body: hung on the rig's first picture (its shadow), which everything else is drawn over.
        if (ClassDB.ClassExists("SpineSlotNode") && ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is Node2D back)
        {
            back.Set("slot_name", "shadow");
            sprite.AddChild(back);
            back.AddChild(_behind);
            _back = back;
        }
        else
        {
            sprite.AddChild(_behind);
        }

        sprite.AddChild(_front);
        _to = _frontShapes;
        _burstFlip.Material = new ShaderMaterial { Shader = new Shader { Code = FlipShader } };
        _burstFlip.Connect(CanvasItem.SignalName.Draw, Callable.From(DrawBurstFlip));
        _burstOn.Connect(CanvasItem.SignalName.Draw, Callable.From(DrawBurst));
        sprite.AddChild(_burstCopy);
        _castGlitch.Material = new ShaderMaterial { Shader = new Shader { Code = CastGlitchShader } };
        _castGlitch.Connect(CanvasItem.SignalName.Draw, Callable.From(DrawGlitch));
        sprite.AddChild(_castGlitch);
        AttachRupture();
        sprite.AddChild(_burstFlip);
        sprite.AddChild(_burstOn);
        _burstSplit.Material = _splitPaint;
        _burstSplit.Connect(CanvasItem.SignalName.Draw, Callable.From(DrawBurstSplit));
        sprite.AddChild(_splitCopy);
        sprite.AddChild(_burstSplit);

        for (int i = 0; i < Streaks; i++)
        {
            float radius = _dice.Randf();
            _streaks[i] = new Streak
            {
                Radius = radius, Angle = _dice.RandfRange(0f, Mathf.Tau), Long = _dice.RandfRange(0.5f, 1.5f),
                Thick = _dice.RandfRange(34f, 84f),
                // Pale gold next to the hole, fire in the middle, embers and dust at the rim.
                Tone = radius < 0.28f ? (_dice.Randf() < 0.6f ? 3 : 2)
                    : radius < 0.7f ? (_dice.Randf() < 0.65f ? 1 : 2)
                    : _dice.Randf() < 0.45f ? 0 : _dice.Randf() < 0.5f ? 1 : 4
            };
        }

        for (int i = 0; i < Draughts; i++)
        {
            _draughts[i] = new Shard
            {
                Offset = _dice.Randf(), Speed = _dice.RandfRange(1.5f, 2.6f), Side = _dice.RandfRange(0f, Mathf.Tau),
                Long = _dice.RandfRange(200f, 420f), Wide = _dice.RandfRange(22f, 46f),
                Tone = _dice.Randf() < 0.5f ? _dice.RandiRange(1, 3) : _dice.RandiRange(4, 5)
            };
        }

        for (int i = 0; i < Motes; i++)
        {
            // The big ones start well inside and do not go far; the small ones come off the edge and drift.
            bool big = i % 3 == 0;
            _motes[i] = new Mote
            {
                Angle = Mathf.Tau * i / Motes + _dice.RandfRange(-0.2f, 0.2f),
                From = big ? _dice.RandfRange(0.1f, 0.6f) : _dice.RandfRange(0.45f, 1f),
                Far = big ? _dice.RandfRange(0.5f, 1.1f) : _dice.RandfRange(0.9f, 2.3f),
                Size = big ? _dice.RandfRange(0.4f, 0.58f) : _dice.RandfRange(0.16f, 0.34f),
                Life = big ? _dice.RandfRange(0.36f, 0.55f) : _dice.RandfRange(0.45f, 0.74f),
                Late = big ? 0f : _dice.RandfRange(0f, 0.05f),
                Spin = _dice.RandfRange(-2.4f, 2.4f),
                // Black, nearly all of it; a few of dust, so that it shows against a dark room.
                Tone = i % 7 == 3 ? 4 : i % 11 == 5 ? 5 : i % 2 == 0 ? 7 : 6
            };
        }

        foreach (Arm arm in _arms)
        {
            for (int i = 0; i < arm.Shards.Length; i++)
            {
                float side = _dice.RandfRange(-1f, 1f);
                arm.Shards[i] = new Shard
                {
                    Offset = _dice.Randf(), Speed = _dice.RandfRange(0.42f, 0.8f), Side = side,
                    Long = _dice.RandfRange(220f, 480f), Wide = _dice.RandfRange(34f, 80f),
                    // Fire runs along the arm's outer edge, dust fills the rest.
                    Tone = side > 0.35f ? _dice.RandiRange(1, 3) : side > -0.2f ? (_dice.Randf() < 0.3f ? 1 : 5) : _dice.RandiRange(5, 6)
                };
            }

            for (int i = 0; i < arm.Flecks.Length; i++)
            {
                arm.Flecks[i] = new Shard
                {
                    Offset = _dice.Randf(), Speed = _dice.RandfRange(0.3f, 0.6f), Side = _dice.Randf() < 0.5f ? -1f : 1f,
                    Long = _dice.RandfRange(50f, 110f), Wide = _dice.RandfRange(120f, 330f), Tone = _dice.Randf() < 0.3f ? 1 : 4
                };
            }

            for (int i = 0; i < arm.Pieces.Length; i++)
            {
                // Three in eight are fire, along the outer edge; the rest dust, across the whole width.
                bool fire = i % 8 < 3;
                arm.Pieces[i] = new Shard
                {
                    Offset = _dice.Randf(), Speed = _dice.RandfRange(0.09f, 0.24f),
                    Side = fire ? _dice.RandfRange(0.5f, 1.1f) : _dice.RandfRange(-1.05f, 0.55f),
                    Long = _dice.RandfRange(330f, 580f), Wide = _dice.RandfRange(120f, 220f),
                    Tone = fire ? _dice.RandiRange(0, 2) : _dice.RandiRange(4, 6)
                };
            }

            for (int i = 0; i < arm.Stars.Length; i++)
            {
                arm.Stars[i] = new Shard
                {
                    Offset = _dice.RandfRange(0.18f, 0.97f), Speed = _dice.RandfRange(1.5f, 3.5f), Side = _dice.RandfRange(-0.7f, 0.2f),
                    Long = _dice.RandfRange(24f, 46f), Wide = _dice.RandfRange(0f, Mathf.Tau)
                };
            }
        }
    }

    public void SetColours(FurnacePalette palette)
    {
        // A black hole burns the colour it burns, whatever the furnace was painted.
    }

    /// <summary>Puts the form on. It stays until <see cref="Leave"/>.</summary>
    /// <param name="change">True plays the whole change, from the grate banging open
    /// (<see cref="Length"/> seconds; the hole is up at <see cref="RiseTime"/>); false starts where the head
    /// and arms are already gone and the hole comes up.</param>
    public void Enter(bool change = true)
    {
        _wanted = true;
        _off = 0f;
        EndCast();
        _casting = change;
        if (change) _castFrame = _sprite.GetGlobalTransformWithCanvas();
        _age = change ? 0f : RiseTime;
        _last = _age - 0.001f;
        _shaking = true;
        _behind.Visible = true;
        _front.Visible = true;
        foreach (Arm arm in _arms)
        {
            arm.Placed = false;
        }
    }

    /// <summary>Takes the form off: the arms are drawn back in, the hole goes, and the Axebot's own head and
    /// arms are back.</summary>
    public void Leave() => _wanted = false;

    /// <summary>Does nothing: the form outlasts whatever move is cut short. See <see cref="Leave"/>.</summary>
    public void Stop()
    {
    }

    /// <summary>초신성 수비 (asked for 2026-12-06: "the whole body shines white for a moment and it spreads out
    /// over the surface with a white film at its head"; the first take, a hard flash of red, green and blue
    /// with a ring of bands going out through the air, hurt the eyes: "no shock wave; just the body glowing
    /// gently, as if spreading over its surface"). A soft light spreads out from the middle of the body over
    /// everything the Axebot has (the body, the legs, the hole, the arms out to the hands), a slightly
    /// brighter film at its head; what it has passed glows gently, and the glow dies away. Nothing is drawn
    /// in the air. The arms are drawn in a little before the body meanwhile. <see cref="GuardLength"/>
    /// seconds; holds nothing up.</summary>
    public void Guard()
    {
        _lit.Clear();
        FindPaints(_sprite);
        _nova ??= new ShaderMaterial { Shader = new Shader { Code = NovaShader } };
        _lit.Add(_nova);
        _front.Material = _nova;
        _behind.Material = _nova;
        _guard = 0f;
        Beat?.Invoke("guard");
    }

    /// <summary>초신성 수비 throws back what it blocks, and this is the throwing back (asked for 2026-12-06,
    /// after a picture of four elemental bursts out of a role-playing game: "one like the fourth, in our own
    /// colours: out of the middle of the Axebot's body, a burst round a core, with a shock wave wound round
    /// it like a ribbon, and smoke"). A black core pops out at the middle of the body with a four-pointed
    /// star in it and a burning rim (the ball of fire and fat tongues first drawn round it were taken out
    /// the same day: "take out that sunflower, petal thing; cleanly, only the lines of the burst");
    /// three ribbons of fire wind round it on tilted rings, widening; a great many thin threads of light
    /// whirl round it and thin away, with the colours of it all pulled apart into red, green and blue (the
    /// puffs of smoke first drawn there were "too casual"; see <see cref="Threads"/>); splinters fly. As it goes off, for a few frames, everything in a jagged star round it is shown in its
    /// opposite colours (asked for the same day: "this one too should burst with a moment of inverted
    /// colour"). <see cref="ReflectLength"/> seconds; holds nothing up. Drawn over the form, so only with the
    /// form on.</summary>
    public void Reflect()
    {
        _blast = 0f;
        Beat?.Invoke("reflect");
    }

    /// <summary>감마선 대분화 with the hands of the form: see <see cref="View.GammaRay"/>. The hands are
    /// brought before the hatch, one above the ball and one below, wrists behind it and fingers hooked round
    /// it; as it goes they are thrown wide, fingers straight, and driven back. The beats are the ray's own
    /// with "gamma_" before them.</summary>
    /// <returns>False if a beam already out was only kept out longer: there is nothing to wait for.</returns>
    public bool Gamma(IReadOnlyList<Vector2> targets, IReadOnlyList<Node2D?>? victims = null, Node? layer = null) =>
        Playing && _gamma.Start(targets, victims, layer);

    /// <summary>Seconds into 감마선 대분화, or less than 0 when there is none.</summary>
    public float GammaClock => _gamma.Clock;

    /// <summary>Every paint material the sprite's pieces are drawn with.</summary>
    private void FindPaints(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if ((child.IsClass("SpineSlotNode") || child.IsClass("SpineSprite") || child is Sprite2D)
                && child.Get(child is Sprite2D ? CanvasItem.PropertyName.Material : NormalMaterial).AsGodotObject() is ShaderMaterial paint
                && !_lit.Contains(paint) && paint.Shader?.Code.Contains("nova_light") == true)
            {
                _lit.Add(paint);
            }

            FindPaints(child);
        }
    }

    private void PoseGuard(float delta)
    {
        if (_guard < 0f)
        {
            return;
        }

        _guard += delta;
        float g = _guard;
        bool over = g >= GuardLength;

        // The light runs out from the middle, slowing as it nears the hands; the film at its head thins as
        // it goes, and the glow it leaves dies away once it is all the way out.
        float run = Mathf.Clamp(g / 0.7f, 0f, 1f);
        float reach = GuardFar * run * (1.5f - 0.5f * run);
        float glow = over ? 0f : GuardGlow * MoveKit.Window(g, 0f, GuardLength, 0.12f, 0.6f);
        float film = over ? 0f : GuardFilm * MoveKit.Window(g, 0f, 0.7f, 0.08f, 0.45f);
        _brace = over ? 0f : 0.5f * MoveKit.Window(g, 0f, 0.6f, 0.22f, 0.45f);

        Transform2D onScreen = _sprite.GetGlobalTransform();
        float size = onScreen.Y.Length();
        Vector2 middle = onScreen * Middle;
        foreach (ShaderMaterial lit in _lit)
        {
            if (GodotObject.IsInstanceValid(lit))
            {
                lit.SetShaderParameter(NovaAt, middle);
                lit.SetShaderParameter(NovaReach, reach * size);
                lit.SetShaderParameter(NovaWide, GuardWide * size);
                lit.SetShaderParameter(NovaPower, glow);
                lit.SetShaderParameter(NovaFilm, film);
            }
        }

        if (over)
        {
            _guard = -1f;
            _lit.Clear();
            _front.Material = null;
            _behind.Material = null;
        }
    }

    /// <summary>The middle of the Axebot's round body, which the light runs out from (the sprite's own space).</summary>
    private Vector2 Middle => Playing ? _waist : new Vector2(0f, -1150f);

    /// <summary>블랙홀 타격: both hands clench; a black hole is driven into the middle of each enemy
    /// (<see cref="StrikeHoleTime"/> seconds in: the blow, and the hole's coming is the hit effect: the
    /// colours round it turn inside out for a few frames, points of fire and black are thrown out, the enemy
    /// is knocked back), swells, and at <see cref="StrikeBurstTime"/> bursts softly into black pieces that
    /// drift off and dwindle to nothing. It holds nothing up and nothing cuts it
    /// short (the user, 2026-12-06: "it is a strike, the show must not get in the way"): every hole runs on
    /// its own clock, so a second strike straight after the first adds its holes to those still growing, and
    /// the fists stay shut until the last has burst. Without the form on there are no hands to clench, and
    /// only the holes are played.</summary>
    /// <param name="targets">The middles of the enemies, in screen (canvas) coordinates.</param>
    /// <param name="victims">The enemies' bodies: they shake harder as their hole grows, and are put back
    /// where they were as it bursts.</param>
    /// <param name="layer">What the holes are drawn on: something in front of the enemies. Null draws them
    /// in front of whatever the Axebot stands among.</param>
    public void Strike(IReadOnlyList<Vector2> targets, IReadOnlyList<Node2D?>? victims = null, Node? layer = null)
    {
        if ((layer ?? _sprite.GetParent()) is not { } parent || targets.Count == 0)
        {
            return;
        }

        if (_strikeOn == null || !GodotObject.IsInstanceValid(_strikeOn))
        {
            _strikeOn = new Node2D();
            // The game's screens copy the screen for their own effects earlier in the frame; without a copy
            // of its own, what reads the screen here would be handed that old one.
            _flipCopy = new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport, Visible = false };
            _flipOn = new Node2D { Material = new ShaderMaterial { Shader = new Shader { Code = FlipShader } }, Visible = false };
            _holesOn = new Node2D();
            _flipOn.Connect(CanvasItem.SignalName.Draw, Callable.From(DrawFlip));
            _holesOn.Connect(CanvasItem.SignalName.Draw, Callable.From(DrawStrike));
            _strikeOn.AddChild(_flipCopy);
            _strikeOn.AddChild(_flipOn);
            _strikeOn.AddChild(_holesOn);
        }

        if (_strikeOn.GetParent() != parent)
        {
            // Another layer: what was still playing on the old one is dropped.
            foreach (Blow blow in _blows)
            {
                Release(blow);
            }

            _blows.Clear();
            _remains.Clear();
            _strikeOn.GetParent()?.RemoveChild(_strikeOn);
            parent.AddChild(_strikeOn);
        }

        if (_blows.Count == 0 && _remains.Count == 0)
        {
            // Drawn in screen coordinates as they stand now; after that it rides whatever its layer does.
            parent.MoveChild(_strikeOn, -1);
            _strikeOn.GlobalTransform = Transform2D.Identity;
        }

        _strikeOn.Visible = true;
        _unit = _sprite.GetGlobalTransform().Y.Length();
        for (int i = 0; i < targets.Count; i++)
        {
            Node2D? victim = victims != null && i < victims.Count ? victims[i] : null;
            // An enemy with a hole in it already is being shaken about where it stood: that is its place.
            Blow? holder = victim == null ? null : _blows.FirstOrDefault(blow => blow.Victim == victim);
            _blows.Add(new Blow
            {
                At = targets[i], Victim = victim, Home = holder?.Home ?? victim?.Position ?? Vector2.Zero,
                Seed = _struck++ % 9 * 2.4f, Knock = targets[i].X < _sprite.GlobalPosition.X ? -1f : 1f
            });
        }

        if (_hands < 0f || _opening >= 0f)
        {
            // The fists close from however open the hands are.
            _gripFrom = Mathf.Max(_grip, 0f);
            _hands = 0f;
        }

        _opening = -1f;
        Beat?.Invoke("grip");
    }

    /// <summary>Puts an enemy back where it stood, and lets go of it.</summary>
    private static void Release(Blow blow)
    {
        if (blow.Victim is { } victim && GodotObject.IsInstanceValid(victim))
        {
            victim.Position = blow.Home;
        }

        blow.Victim = null;
    }

    private void PoseStrike(float delta)
    {
        for (int i = _remains.Count - 1; i >= 0; i--)
        {
            _remains[i].After += delta;
            if (_remains[i].After >= Lingers)
            {
                _remains.RemoveAt(i);
            }
        }

        bool popped = false;
        bool burst = false;
        float most = 0f;
        for (int i = _blows.Count - 1; i >= 0; i--)
        {
            Blow blow = _blows[i];
            float last = blow.Age;
            blow.Age += delta;
            popped |= last < StrikeHoleTime && blow.Age >= StrikeHoleTime;
            if (blow.Age >= StrikeBurstTime)
            {
                _remains.Add(new Remains { At = blow.At, Seed = blow.Seed, Size = StrikeHole * _unit, After = blow.Age - StrikeBurstTime });
                Release(blow);
                _blows.RemoveAt(i);
                burst = true;
                continue;
            }

            float grown = blow.Grown;
            most = Mathf.Max(most, grown);
            if (blow.Age >= StrikeHoleTime && blow.Victim is { } victim)
            {
                if (!GodotObject.IsInstanceValid(victim))
                {
                    blow.Victim = null;
                    continue;
                }

                // The hole is driven into it: it is knocked back and shaken hard, and goes on shaking as the
                // hole swells. Moved in its own parent's terms, so that it still follows if the fight moves it
                // meanwhile.
                float since = blow.Age - StrikeHoleTime;
                float knock = 170f * _unit * Mathf.Exp(-since / 0.07f);
                float shake = _unit * (80f * Mathf.Exp(-since / 0.1f) + 34f * grown * grown);
                victim.Position = blow.Home + new Vector2(blow.Knock * knock, 0f)
                                  + new Vector2(Mathf.Sin(blow.Age * 97f + blow.Seed), Mathf.Sin(blow.Age * 83f + blow.Seed * 2f) * 0.5f) * shake;
            }
        }

        if (_strikeOn != null && GodotObject.IsInstanceValid(_strikeOn))
        {
            _strikeOn.Visible = _blows.Count > 0 || _remains.Count > 0;
            bool landing = _blows.Any(blow => blow.Age is >= StrikeHoleTime and < StrikeHoleTime + FlipFor);
            _flipCopy!.Visible = landing;
            _flipOn!.Visible = landing;
            _flipOn.QueueRedraw();
            _holesOn!.QueueRedraw();
        }

        if (popped)
        {
            Beat?.Invoke("hole");
        }

        if (burst)
        {
            Beat?.Invoke("burst");
        }

        if (_hands < 0f)
        {
            return;
        }

        // The fists shut at once and stay shut, squeezing, while any hole is growing; when the last has
        // burst the hands spring open.
        _hands += delta;
        _opening = _blows.Count > 0 ? -1f : _opening < 0f ? 0f : _opening + delta;
        if (_opening < 0f)
        {
            _grip = Mathf.Lerp(_gripFrom, 1f, MoveCurve.Shape(_hands / 0.1f, Ease.Out));
            _quick = 1f;
            _squeeze = Mathf.MoveToward(_squeeze, most, delta * 5f);
        }
        else if (_opening < 0.9f)
        {
            _grip = 1f - MoveCurve.Shape(_opening / 0.42f, Ease.Back);
            _quick = 1f - MoveCurve.Shape((_opening - 0.25f) / 0.6f, Ease.InOut);
        }
        else
        {
            _hands = -1f;
            _opening = -1f;
            _grip = 0f;
            _quick = 0f;
            _squeeze = 0f;
        }

        _rush += delta * 5f * Mathf.Max(_grip, 0f);
    }

    /// <summary>The blow itself: for a few frames as a hole lands, everything in a jagged star round it is
    /// shown in its opposite colours (asked for 2026-12-06: "a moment of inverted colour, bang, as it is
    /// driven in"). The hole is drawn over this and stays black.</summary>
    private void DrawFlip()
    {
        if (_flipOn is not { } on)
        {
            return;
        }

        const int Points = 22;
        Vector2[] corner = new Vector2[3];
        foreach (Blow blow in _blows)
        {
            float since = blow.Age - StrikeHoleTime;
            if (since is < 0f or >= FlipFor)
            {
                continue;
            }

            // Biggest as it lands; its points draw in after that.
            float along = since / FlipFor;
            float full = StrikeHole * _unit;
            Vector2 Point(int i)
            {
                i %= Points;
                float far = i % 2 == 0
                    ? full * (1.95f + 0.5f * Mathf.Sin(i * 2.1f + blow.Seed)) * (1f - 0.4f * along)
                    : full * 1.18f;
                return blow.At + Vector2.FromAngle(blow.Seed + Mathf.Tau * i / Points) * far;
            }

            // As a fan from the middle: a star is too much for the engine's own cutting.
            corner[0] = blow.At;
            for (int i = 0; i < Points; i++)
            {
                corner[1] = Point(i);
                corner[2] = Point(i + 1);
                on.DrawColoredPolygon(corner, Colors.White);
            }
        }
    }

    /// <summary>The enemies' holes. In screen coordinates: every size is one of the sprite's, times
    /// <see cref="_unit"/>.</summary>
    private void DrawStrike()
    {
        if (_holesOn is not { } on)
        {
            return;
        }

        ShapeBatch shapes = _holeShapes;
        shapes.Clear();
        float t = _clock;
        float u = _unit;
        foreach (Remains remains in _remains)
        {
            // It bursts, softly: the black falls apart into pieces that drift out, slow, turn and dwindle.
            // What is left of the hole itself sinks away under them.
            Vector2 at = remains.At;
            float full = remains.Size;
            float after = remains.After;
            float left = 1f - MoveCurve.Shape(after / 0.3f, Ease.Out);
            if (left > 0.02f)
            {
                shapes.Circle(at, full * left, Void);
            }

            foreach (Mote mote in _motes)
            {
                float age = (after - mote.Late) / mote.Life;
                if (age is <= 0f or >= 1f)
                {
                    continue;
                }

                float gone = MoveCurve.Shape(age, Ease.Out);
                Vector2 way = Vector2.FromAngle(mote.Angle + remains.Seed + 0.5f * gone * Mathf.Sign(mote.Spin));
                Vector2 place = at + way * full * (mote.From * 0.9f + mote.Far * gone) + new Vector2(0f, -90f * u * age * age);
                // Whole as it comes away; then it dwindles, slowly at first.
                float big = full * mote.Size * (1f - age * age) * Mathf.Min(1f, age * 9f + 0.5f);
                if (big < 1.5f)
                {
                    continue;
                }

                Vector2 along = Vector2.FromAngle(mote.Angle * 3f + mote.Spin * age * 1.6f);
                Chip(shapes, place, along * big, along.Orthogonal() * big * 0.62f, Tone(mote.Tone));
            }
        }

        foreach (Blow blow in _blows)
        {
            float since = blow.Age - StrikeHoleTime;
            if (since < 0f)
            {
                continue;
            }

            float grown = blow.Grown;
            Vector2 at = blow.At;
            // It is driven in: there at once, bigger than it will be, and slammed down to size within a few
            // frames; then it swells until it bursts.
            float pop = Mathf.Min(1f, since / 0.05f);
            float full = StrikeHole * u;
            float size = full * (Mathf.Lerp(0.7f, 1f, grown * grown) + 0.55f * Mathf.Exp(-since / 0.04f));
            size *= 1f + 0.03f * Mathf.Sin(t * 31f + blow.Seed) * (1f + 2f * grown);

            // What the blow throws out: long points of fire and of black, straight out from where it landed.
            float thrown = since / 0.17f;
            if (thrown < 1f)
            {
                for (int i = 0; i < 12; i++)
                {
                    Vector2 out_ = Vector2.FromAngle(blow.Seed * 1.7f + Mathf.Tau * i / 12f + 0.2f * Mathf.Sin(i * 3.3f));
                    float far = full * (1.05f + (1.5f + 0.6f * Mathf.Sin(i * 2.7f + blow.Seed)) * MoveCurve.Shape(thrown, Ease.Out));
                    float long_ = full * (0.8f + 0.3f * Mathf.Sin(i * 1.9f)) * (1f - thrown);
                    Chip(shapes, at + out_ * far, out_ * long_, out_.Orthogonal() * full * 0.12f * (1f - thrown),
                        Tone(i % 3 == 0 ? 3 : i % 3 == 1 ? 1 : 7));
                }
            }

            {
                // What it draws in from all round, faster as it nears; more of it as the hole grows.
                float reach = size * 2.6f + 300f * u;
                for (int i = 0; i < Falls; i++)
                {
                    Shard draught = _draughts[i];
                    float fall = (draught.Offset + blow.Seed * 0.13f + t * draught.Speed * 1.7f) % 1f;
                    float far = Mathf.Lerp(reach, size * 0.7f, fall * fall);
                    Vector2 way = Vector2.FromAngle(draught.Side + blow.Seed + fall * 1.1f);
                    float show = Mathf.Sin(Mathf.Pi * fall) * pop * (0.55f + 0.45f * grown) * u;
                    if (show * draught.Wide > 1.2f)
                    {
                        Vector2 inward = way.Rotated(0.5f);
                        Chip(shapes, at + way * far, inward * draught.Long * (0.35f + 0.6f * fall) * show, inward.Orthogonal() * draught.Wide * show,
                            Tone(i % 3 == 0 ? draught.Tone : i % 3 == 1 ? 4 : 6));
                    }
                }

                // The light that cannot quite get away, round its edge, and a small whirl of burning matter.
                float rim = size * 0.1f + 6f * u;
                shapes.Circle(at, size + rim, Ember);
                shapes.Arc(at, size + rim * 0.6f, t * 2.2f + blow.Seed, t * 2.2f + blow.Seed + 4.3f, 40, Flame, rim * 0.9f);
                shapes.Arc(at, size + rim * 0.65f, t * -3f + blow.Seed, t * -3f + blow.Seed + 2.1f, 24, Glare, rim * 0.6f);
                for (int i = 0; i < 9; i++)
                {
                    Streak streak = _streaks[i * 3 + 1];
                    float radius = size * Mathf.Lerp(1.3f, 1.95f, streak.Radius);
                    float from = streak.Angle + blow.Seed + t * (15f - 6f * streak.Radius);
                    const int Steps = 7;
                    for (int step = 0; step < Steps; step++)
                    {
                        float thick = streak.Thick * 1.5f * u * pop * (0.5f + 0.5f * grown) * Mathf.Sin(Mathf.Pi * (step + 0.5f) / Steps);
                        float one = from + streak.Long * step / Steps;
                        float other = from + streak.Long * (step + 1) / Steps;
                        shapes.Line(at + Vector2.FromAngle(one) * radius, at + Vector2.FromAngle(other) * radius, Tone(streak.Tone), thick);
                    }
                }

                shapes.Circle(at, size, Void);
            }
        }

        shapes.Flush(on);
    }

    /// <summary>A diamond, on the enemies' layer.</summary>
    private static void Chip(ShapeBatch on, Vector2 at, Vector2 along, Vector2 across, Color colour)
    {
        if (Mathf.Abs(along.Cross(across)) > 1f)
        {
            on.Quad(at + along, at + across, at - along, at - across, colour);
        }
    }

    public void Pose(float delta)
    {
        PoseStrike(delta);
        PoseGuard(delta);
        _gamma.Pose(delta);
        if (_blast >= 0f)
        {
            _blast += delta;
            if (_blast >= ReflectLength)
            {
                _blast = -1f;
            }
        }

        if (!Playing)
        {
            if (_release)
            {
                if (HeadMount.Of(_sprite) is { } worn)
                {
                    worn.Away = false;
                }

                Show(_headSlots, true);
                Show(_armSlots[0], true);
                Show(_armSlots[1], true);
                _hatch.Engage(false);
                _release = false;
            }

            return;
        }

        _delta = delta;
        _clock += delta;
        _last = _age;
        _age += delta;
        if (!_wanted)
        {
            _off = Mathf.MoveToward(_off, 1f, delta / Fade);
            if (_off >= 1f)
            {
                End();
                return;
            }
        }

        float a = _age;
        if (_casting && (a >= CastEnd || !_wanted)) EndCast();
        // Going: everything is let go of in turn, the arms first and the hole last.
        float holeLeft = 1f - MoveCurve.Shape((_off - 0.4f) / 0.6f, Ease.InOut);
        bool back = _off > 0.62f;

        // The grate bangs open, and hangs open on nothing.
        _hatch.Engage(true);
        _hatch.SetOpen(0.86f * MoveCurve.Shape((a - OpenTime) / 0.2f, Ease.Back) * holeLeft);
        _hatch.SetColours(new FurnacePalette(DustDeep, Void, Void, Void));
        _hatch.SetFire(0f, _clock);
        _belly = MoveCurve.Shape((a - OpenTime - 0.04f) / 0.26f, Ease.Back) * (1f - MoveCurve.Shape((a - Swallowed) / 0.22f, Ease.InOut));

        if (_casting)
        {
            float pulse = MoveKit.Window(a, Tear - 0.07f, Tear + 0.23f, 0.10f, 0.20f);
            _belly *= 1f + 0.39f * pulse + 0.23f * MoveKit.Window(a, 0.64f, Swallowed, 0.25f, 0.08f);
        }

        // What is dragged in: the head, then an arm, then the other.
        _headIn = back ? 0f : MoveCurve.Shape((a - HeadGoes) / (HeadGone - HeadGoes), Ease.In);
        Drag(_head, _headIn, 60f);
        Show(_headSlots, _headIn < 1f);
        if (HeadMount.Of(_sprite) is { } card)
        {
            // A card worn for a head rides the head's bone, so it is dragged down with it; then it is put away.
            card.Away = _headIn >= 1f;
        }
        for (int i = 0; i < 2; i++)
        {
            float from = ArmGoes + ArmGap * i;
            _armIn[i] = back ? 0f : MoveCurve.Shape((a - from) / (ArmGone - ArmGoes), Ease.In);
            Drag(_armBones[i], _armIn[i], i == 0 ? -35f : 35f);
            Show(_armSlots[i], _armIn[i] < 1f);
        }

        // It shakes harder and harder while the hole pulls, and jolts as the new head and the arms come.
        if (a < Length)
        {
            float pull = Mathf.Clamp((a - 0.2f) / 0.95f, 0f, 1f) * (a < Swallowed + 0.1f ? 1f : 0f);
            if (_casting)
            {
                Resist(a, pull);
            }
            else
            {
                float rise = MoveKit.Window(a, RiseTime, RiseTime + 0.34f, 0.03f, 0.3f);
                float burst = MoveKit.Window(a, ArmsTime, ArmsTime + 0.4f, 0.03f, 0.36f);
                _puppet.Set(_cog, BonePuppet.Channel.X, Mathf.Sin(a * 96f) * 30f * pull + Mathf.Sin(a * 71f) * 16f * (rise + burst));
                _puppet.Set(_cog, BonePuppet.Channel.Y, Mathf.Sin(a * 83f + 1f) * 14f * pull - 80f * rise + 40f * burst);
                _puppet.Set(_body, BonePuppet.Channel.Rotation, Mathf.Sin(a * 89f) * 1.8f * pull);
            }
        }
        else if (_gamma.Playing)
        {
            // 감마선 대분화: it shudders as the ball is gathered, and the beam drives it back, buzzing.
            Vector2 thrown = _gamma.Shake;
            _puppet.Set(_cog, BonePuppet.Channel.X, thrown.X);
            _puppet.Set(_cog, BonePuppet.Channel.Y, thrown.Y);
            _puppet.Set(_body, BonePuppet.Channel.Rotation, thrown.X * 0.03f * _gamma.Side);
            _shaking = true;
        }
        else if (_shaking)
        {
            _puppet.Set(_cog, BonePuppet.Channel.X, 0f);
            _puppet.Set(_cog, BonePuppet.Channel.Y, 0f);
            _puppet.Set(_body, BonePuppet.Channel.Rotation, 0f);
            _shaking = false;
        }

        foreach ((float at, string beat) in new[]
                 {
                     (OpenTime, "open"), (Tear, "pull"), (HeadGone, "head"), (ArmGone, "arm"), (ArmGone + ArmGap, "arm"),
                     (Swallowed, "shut"), (RiseTime, "rise"), (ArmsTime, "arms"), (Length, "settled")
                 })
        {
            if (_last < at && a >= at)
            {
                Beat?.Invoke(beat);
            }
        }
    }

    /// <summary>A piece on its way down the hole: drawn out thin, turning, and gone to nothing as it arrives.
    /// Where it is carried to is settled in <see cref="Draw"/>, once this frame's places are known.</summary>
    private void Drag(int bone, float gone, float spin)
    {
        bool going = gone is > 0f and < 1f;
        // A bone lies along its own x: thin first, short last, so the far end trails behind, drawn out.
        _puppet.Set(bone, BonePuppet.Channel.ScaleX, going ? -0.96f * gone : 0f);
        _puppet.Set(bone, BonePuppet.Channel.ScaleY, going ? -0.96f * Mathf.Sqrt(gone) : 0f);
        _puppet.Set(bone, BonePuppet.Channel.Rotation, going ? spin * gone * gone : 0f);
    }

    private static void Show(GodotObject?[] slots, bool shown)
    {
        Color tint = shown ? Colors.White : new Color(1f, 1f, 1f, 0f);
        foreach (GodotObject? slot in slots)
        {
            slot?.Call(SetColor, tint);
        }
    }

    private void End()
    {
        EndCast();
        _age = -1f;
        _behind.Visible = false;
        _front.Visible = false;
        _burstCopy.Visible = false;
        _burstFlip.Visible = false;
        _burstOn.Visible = false;
        _splitCopy.Visible = false;
        _burstSplit.Visible = false;
        _blast = -1f;
        _gamma.Stop();
        _release = true;
        _puppet.Carry(_head, null);
        _puppet.Carry(_armBones[0], null);
        _puppet.Carry(_armBones[1], null);
        if (_shaking)
        {
            _puppet.Set(_cog, BonePuppet.Channel.X, 0f);
            _puppet.Set(_cog, BonePuppet.Channel.Y, 0f);
            _puppet.Set(_body, BonePuppet.Channel.Rotation, 0f);
            _shaking = false;
        }
    }

    public void Draw()
    {
        if (!Playing)
        {
            return;
        }

        if (_back != null)
        {
            _behind.Transform = _back.Transform.AffineInverse();
        }

        float t = _clock;
        float a = _age;
        _waist = _puppet.Where(_cog);
        _mouth = _hatch.MouthPosition;
        Vector2 collar = _puppet.Where(_head);
        if (_casting && a < Swallowed)
        {
            float thrust = MoveKit.Window(a, Tear - 0.075f, Swallowed, 0.11f, 0.27f);
            float jar = MoveKit.Window(a, Tear - 0.045f, 0.55f, 0.08f, 0.195f);
            _mouth += new Vector2(-161f * thrust - 132f * jar, -70f * thrust - 26f * jar);
        }

        // The pieces being dragged in: tugged at first, the hold breaking, then all the way.
        Tow(_head, collar, _headIn, MoveKit.Window(a, 0.3f, HeadGoes, 0.25f, 0.001f));
        for (int i = 0; i < 2; i++)
        {
            Tow(_armBones[i], _puppet.Where(_armBones[i]), _armIn[i], MoveKit.Window(a, 0.4f, ArmGoes + ArmGap * i, 0.3f, 0.001f));
        }

        // The new head comes up out of the collar.
        float holeLeft = 1f - MoveCurve.Shape((_off - 0.4f) / 0.6f, Ease.InOut);
        _holeGrown = MoveCurve.Shape((a - RiseTime) / 0.34f, Ease.Back) * holeLeft;
        _ringGrown = MoveCurve.Shape((a - RiseTime - 0.08f) / 0.5f, Ease.Out) * holeLeft;
        float up = MoveCurve.Shape((a - RiseTime) / 0.4f, Ease.Out);
        _hole = collar + new Vector2(0f, -HoleRise * up + 26f * Mathf.Sin(t * 1.3f) * up);

        float armsLeft = Mathf.Clamp(1f - _off * 2.2f, 0f, 1f);
        float cup = _gamma.Cup;
        foreach (Arm arm in _arms)
        {
            float since = a - ArmsTime - arm.Late;
            arm.Reach = MoveCurve.Shape(since / 0.42f, Ease.Out) * armsLeft;
            arm.Open = MoveCurve.Shape((since - 0.22f) / 0.6f, Ease.Back);
            arm.Knot = MoveKit.Window(a, RiseTime + 0.12f, ArmsTime + arm.Late + 0.4f, 0.3f, 0.35f) * holeLeft;

            // The arm comes out of the middle of the hole and is a chain hung from it: each length is slow to
            // follow the one before, so whatever the body does runs down the arm and reaches the hand late.
            // And the whole arm bends slowly in toward the body and straightens again, each in its own time.
            float bend = 0.18f * Mathf.Sin(t * 0.75f + arm.Way * 0.9f) + 0.04f * Mathf.Sin(t * 1.9f + arm.Way) - 0.05f;
            Vector2 lower = new Vector2(arm.Way * 700f, 900f).Rotated(arm.Way * bend);
            Vector2 fore = new Vector2(arm.Way * -380f, 1220f).Rotated(arm.Way * bend * 2f);
            Vector2 shoulder = _hole + new Vector2(arm.Way * 1500f, -560f);
            if (_brace > 0f)
            {
                // The guard: both arms are drawn in a little before the body, unhurried.
                lower = lower.Lerp(new Vector2(arm.Way * 640f, 800f), _brace);
                fore = fore.Lerp(new Vector2(arm.Way * -760f, 760f), _brace);
            }

            if (_quick > 0f)
            {
                // The strike: the fists are drawn up beside the body and in, and closer in as they squeeze.
                float grip = Mathf.Clamp(_grip, -0.25f, 1f);
                lower = lower.Lerp(new Vector2(arm.Way * (600f - 110f * _squeeze), 560f), grip);
                fore = fore.Lerp(new Vector2(arm.Way * (-520f - 130f * _squeeze), 600f), grip);
            }

            if (cup > 0f)
            {
                // 감마선 대분화: the hand on the side the beam goes is held above the ball and the other below,
                // wrists behind it, each hand pointing on past it; the fingers hook round it from there.
                float side = _gamma.Side;
                float above = arm.Way * side > 0f ? -1f : 1f;
                Vector2 wrist = _mouth + new Vector2(side * (GammaRay.Ahead - GammaRay.WristBehind - _gamma.Back), above * _gamma.Gap);
                Vector2 pointing = new Vector2(side * 0.94f, above * 0.34f) * 780f;
                lower = lower.Lerp(wrist - pointing - shoulder, cup);
                fore = fore.Lerp(pointing, cup);
            }

            if (!arm.Placed)
            {
                arm.Shoulder = shoulder;
                arm.Elbow = shoulder + lower;
                arm.Wrist = arm.Elbow + fore;
                arm.ShoulderSpeed = arm.ElbowSpeed = arm.WristSpeed = Vector2.Zero;
                arm.Placed = true;
            }

            float step = Mathf.Min(_delta, 0.05f);
            float hurry = 1f + Mathf.Max(Mathf.Max(6.5f * _quick, 2.4f * _brace), 7f * cup);
            Follow(ref arm.Shoulder, ref arm.ShoulderSpeed, shoulder, 3.6f * hurry, step);
            Follow(ref arm.Elbow, ref arm.ElbowSpeed, arm.Shoulder + lower, 2.7f * hurry, step);
            Follow(ref arm.Wrist, ref arm.WristSpeed, arm.Elbow + fore, 2.1f * hurry, step);
            // A fist squeezed hard trembles, harder the longer it squeezes.
            float tremble = Mathf.Max(_grip, 0f) * (0.35f + 0.65f * _squeeze) * (_blows.Count > 0 ? 1f : 0f);
            Vector2 shiver = new Vector2(Mathf.Sin(t * 67f + arm.Way), Mathf.Sin(t * 59f + arm.Way * 2f)) * 26f * tremble;
            arm.P0 = _hole;
            arm.P1 = arm.Shoulder;
            arm.P2 = arm.Elbow + shiver * 0.4f;
            arm.P3 = arm.Wrist + shiver;
        }

        _gamma.Draw(_mouth);
        _behind.QueueRedraw();
        _front.QueueRedraw();
        bool burst = _blast >= 0f;
        bool flip = burst && _blast < FlipFor;
        UpdateRupture(a - Tear);
        _fault = _casting && !burst ? Fault(a) : 0f;
        _castGlitch.Visible = _fault > 0f;
        if (_castGlitch.Visible) _castGlitch.QueueRedraw();
        _burstCopy.Visible = flip || _castGlitch.Visible;
        _burstFlip.Visible = flip;
        if (flip)
        {
            _burstFlip.QueueRedraw();
        }

        if (burst || _burstOn.Visible)
        {
            _burstOn.Visible = burst;
            _burstOn.QueueRedraw();
        }

        // The colours pulled apart: hardest as it goes off, easing away with the threads.
        float pull = burst ? MoveKit.Window(_blast, 0f, 0.98f, 0.03f, 0.6f) : 0f;
        bool split = pull > 0.02f;
        _splitCopy.Visible = split;
        _burstSplit.Visible = split;
        if (split)
        {
            float unit = _sprite.GetGlobalTransform().Y.Length();
            _splitPaint.SetShaderParameter(Split, new Vector2(1f, 0.2f) * 78f * unit * pull);
            _burstSplit.QueueRedraw();
        }
    }

    /// <summary>A soft spring: the place goes after its target and swings a little past it.
    /// Uses sub-stepped implicit Euler so high pace (e.g. GammaRay hurry=8) stays unconditionally stable even at 2x-5x
    /// TimeScale or low FPS, where explicit Euler blows up to infinity.</summary>
    /// <param name="pace">How quick it is (radians a second): the smaller, the later it arrives.</param>
    private static void Follow(ref Vector2 at, ref Vector2 speed, Vector2 target, float pace, float step)
    {
        if (!float.IsFinite(at.X) || !float.IsFinite(at.Y) || !float.IsFinite(speed.X) || !float.IsFinite(speed.Y))
        {
            at = target;
            speed = Vector2.Zero;
            return;
        }

        if (step <= 0f || pace <= 0f)
        {
            return;
        }

        const float zeta = 0.55f;
        int subSteps = Math.Clamp((int)MathF.Ceiling(pace * step / 0.25f), 1, 16);
        float dt = step / subSteps;
        float w2dt = pace * pace * dt;
        float denom = 1f + 2f * zeta * pace * dt + w2dt * dt;
        for (int i = 0; i < subSteps; i++)
        {
            speed = (speed + (target - at) * w2dt) / denom;
            at += speed * dt;
        }
    }

    private void Tow(int bone, Vector2 socket, float gone, float tug)
    {
        if (gone >= 1f || (gone <= 0f && tug <= 0f))
        {
            _puppet.Carry(bone, null);
            return;
        }

        // Before it lets go it is only pulled at, in jerks.
        float way = gone > 0f ? Mathf.Max(gone, 0.05f) : tug * (0.03f + 0.02f * Mathf.Sin(_age * 47f));
        _puppet.Carry(bone, (_mouth - socket) * way);
    }

    private void DrawBehind()
    {
        if (!Playing)
        {
            return;
        }

        _to = _behindShapes;
        _to.Clear();
        if (_casting) CastSky();
        if (_ringGrown > 0f)
        {
            Ring(near: false);
        }

        _to.Flush(_behind);
    }

    private void DrawFront()
    {
        if (!Playing)
        {
            return;
        }

        _to = _frontShapes;
        _to.Clear();
        float t = _clock;
        if (_casting) CastFront();
        Belly(t);

        // The arms first: they come out of the middle of the hole, which is drawn over where they start.
        foreach (Arm arm in _arms)
        {
            if (arm.Knot > 0.01f)
            {
                // What an arm comes out of: dust and fire churning out from behind the hole, on its side.
                Knot(_hole + new Vector2(arm.Way * 300f, -30f) * _holeGrown, 600f * arm.Knot, t, arm.Way);
            }

            if (arm.Reach <= 0f)
            {
                continue;
            }

            Stream(arm, t);
            if (arm.Reach < 1f)
            {
                // The head of the arm as it shoots out: a churning knot that the hand opens out of.
                Knot(Along(arm, arm.Reach), 460f * Mathf.Sin(Mathf.Pi * arm.Reach), t, arm.Way * 2f);
            }

            Hand(arm, t);
        }

        if (_holeGrown > 0.01f)
        {
            // The hole: nothing, with the light that cannot quite get away round its edge.
            float size = HoleSize * _holeGrown * (1f + 0.02f * Mathf.Sin(t * 7f));
            _to.Circle(_hole, size + 34f, Ember);
            _to.Arc(_hole, size + 20f, t * 0.6f, t * 0.6f + 4.4f, 40, Flame, 30f);
            _to.Arc(_hole, size + 22f, t * -0.9f + 1f, t * -0.9f + 2.5f, 24, Glare, 22f);
            _to.Circle(_hole, size, Void);
        }

        if (_ringGrown > 0f)
        {
            Ring(near: true);
        }

        _to.Flush(_front);
    }

    private void DrawBurst()
    {
        _to = _burstShapes;
        _to.Clear();
        if (Playing && _blast >= 0f)
        {
            Blast(_blast);
        }

        _to.Flush(_burstOn);
    }

    /// <summary>Where the burst's colours are pulled apart: all of it round the middle of the body, fading
    /// to nothing toward the rim so that no edge shows.</summary>
    private void DrawBurstSplit()
    {
        if (!Playing || _blast < 0f)
        {
            return;
        }

        Color whole = Colors.White;
        Color none = new(1f, 1f, 1f, 0f);
        _splitShapes.Halo(_waist, 0f, 1300f, whole, whole);
        _splitShapes.Halo(_waist, 1300f, 2700f, whole, none);
        _splitShapes.Flush(_burstSplit);
    }

    /// <summary>The blow of the reflection's burst (asked for 2026-12-06: "this one too should burst with a
    /// moment of inverted colour"): for a few frames as it goes off, everything in a jagged star round the
    /// middle of the body is shown in its opposite colours. The burst itself is drawn over this.</summary>
    private void DrawBurstFlip()
    {
        float along = _blast / FlipFor;
        if (!Playing || along is < 0f or >= 1f)
        {
            return;
        }

        const int Points = 22;
        Vector2 Point(int i)
        {
            i %= Points;
            float far = i % 2 == 0 ? (1900f + 480f * Mathf.Sin(i * 2.1f + 0.7f)) * (1f - 0.4f * along) : 1150f;
            return _waist + Vector2.FromAngle(0.3f + Mathf.Tau * i / Points) * far;
        }

        for (int i = 0; i < Points; i++)
        {
            _flipShapes.Triangle(_waist, Point(i), Point(i + 1), Colors.White);
        }

        _flipShapes.Flush(_burstFlip);
    }

    /// <summary>The burst of the reflection, round the middle of the body. See <see cref="Reflect"/>.</summary>
    private void Blast(float b)
    {
        Vector2 at = _waist;

        // The far halves of the ribbons, behind everything else of it.
        Ribbons(at, b, near: false);

        // The far halves of the threads.
        Threads(at, b, near: false);

        // Thin rings, thrown out fast and gone.
        for (int i = 0; i < 2; i++)
        {
            float age = (b - 0.02f - 0.07f * i) / 0.34f;
            if (age is > 0f and < 1f)
            {
                float radius = Mathf.Lerp(300f, 1750f + 350f * i, MoveCurve.Shape(age, Ease.Out));
                _to.Arc(at, radius, 0f, Mathf.Tau, 56, new Color(i == 0 ? Thread : MistLight, 0.8f * (1f - age)), 26f * (1f - age) + 6f);
            }
        }

        // The core: black, a burning rim, and a four-pointed star in it.
        float core = MoveCurve.Shape(b / 0.11f, Ease.Back) * (1f - MoveCurve.Shape((b - 0.5f) / 0.3f, Ease.In));
        if (core > 0.02f)
        {
            float size = 300f * core * (1f + 0.03f * Mathf.Sin(b * 40f));
            _to.Circle(at, size + 70f * core, Ember);
            _to.Circle(at, size + 44f * core, Flame);
            _to.Arc(at, size + 50f * core, b * 5f, b * 5f + 2.4f, 24, Glare, 34f * core);
            _to.Circle(at, size, Void);
            float beat = 1f + 0.12f * Mathf.Sin(b * 26f);
            Vector2 up = Vector2.FromAngle(-Mathf.Pi * 0.5f + 0.5f * b);
            Diamond(at, up * size * 0.82f * beat, up.Orthogonal() * size * 0.2f, Glare);
            Diamond(at, up.Orthogonal() * size * 0.82f * beat, up * size * 0.2f, Glare);
            Diamond(at, up.Rotated(0.785f) * size * 0.3f, up.Rotated(2.356f) * size * 0.3f, Star);
        }

        Ribbons(at, b, near: true);
        Threads(at, b, near: true);

        // The flare as it goes off: a long thin star of four points, there for a few frames.
        float flare = MoveKit.Window(b, 0f, 0.2f, 0.025f, 0.15f);
        if (flare > 0.02f)
        {
            Diamond(at, new Vector2(1900f * flare, 0f), new Vector2(0f, 70f * flare), Thread);
            Diamond(at, new Vector2(0f, 1350f * flare), new Vector2(60f * flare, 0f), Thread);
        }

        // Splinters: small sharp pieces thrown clear of it all, turning.
        for (int i = 0; i < 20; i++)
        {
            float age = (b - 0.03f - 0.015f * (i % 3)) / (0.5f + 0.09f * (i % 4));
            if (age is <= 0f or >= 1f)
            {
                continue;
            }

            Vector2 way = Vector2.FromAngle(i * 2.399f + 1.1f);
            float far = Mathf.Lerp(350f, 1500f + 600f * Hash(i, 3), MoveCurve.Shape(age, Ease.Out));
            float size = (70f + 60f * Hash(i, 5)) * (1f - age);
            Vector2 along = way.Rotated(2.5f * age * (i % 2 == 0 ? 1f : -1f));
            Diamond(at + way * far, along * size * 1.9f, along.Orthogonal() * size * 0.42f,
                (i % 5) switch { 0 => Flame, 1 => ThreadPink, 2 => ThreadBlue, _ => Thread });
        }
    }

    /// <summary>A number from 0 to 1 that is always the same for the same two whole numbers.</summary>
    private static float Hash(int i, int k)
    {
        float value = Mathf.Sin(i * 12.9898f + k * 78.233f) * 43758.547f;
        return value - Mathf.Floor(value);
    }

    /// <summary>What the burst leaves whirling round the core (asked for 2026-12-06, after a film of a glass
    /// orb going off: puffs of smoke were "too casual"; "the rainbow burst here is what I wanted"): a great
    /// many thin threads of light, each running round the core on a flattened ring of its own, the inner ones
    /// fastest, thrown out wide at once and then thinning away. Pale for the most part, a few deep blue and
    /// magenta; the rainbow is the colours of all of it being pulled apart (<see cref="DrawBurstSplit"/>).
    /// The far half of each ring is drawn before the burst and the near half over it.</summary>
    private void Threads(Vector2 at, float b, bool near)
    {
        const int Count = 76;
        const int Steps = 10;
        float thrown = MoveCurve.Shape((b - 0.03f) / 0.2f, Ease.Out);
        if (thrown <= 0f)
        {
            return;
        }

        float turned = 1.5f * MoveCurve.Shape(b / 0.9f, Ease.Out) + 0.7f * b;
        for (int i = 0; i < Count; i++)
        {
            float late = Hash(i, 7);
            float life = MoveKit.Window(b, 0.03f + 0.06f * late, 0.98f - 0.25f * late, 0.05f, 0.4f);
            float thick = Mathf.Lerp(16f, 50f, Hash(i, 6)) * life;
            if (thick < 3f)
            {
                continue;
            }

            float where = Mathf.Pow(Hash(i, 1), 1.25f);
            float radius = Mathf.Lerp(360f, 1560f, where) * Mathf.Lerp(0.25f, 1f, thrown) * (1f + 0.14f * b);
            // Nearly all lie one way, as a disc seen from the side; one in seven cuts across it.
            float tilt = -0.14f + 0.3f * (Hash(i, 3) - 0.5f) + (i % 7 == 0 ? 0.75f : 0f);
            float flat = 0.4f + 0.16f * (Hash(i, 2) - 0.5f);
            float way = i % 5 == 0 ? -1f : 1f;
            float from = Mathf.Tau * Hash(i, 4) + way * (2.2f + 4.6f * (1f - where)) * turned;
            float span = Mathf.Lerp(0.7f, 2.3f, Hash(i, 5)) * way;
            Color colour = (i % 8) switch { 1 => MistLight, 2 or 5 => ThreadBlue, 6 => ThreadPink, 3 => Glare, _ => Thread };
            Transform2D ring = new Transform2D(tilt, at) * new Transform2D(new Vector2(1f, 0f), new Vector2(0f, flat), Vector2.Zero);
            for (int step = 0; step < Steps; step++)
            {
                float u0 = (float)step / Steps;
                float u1 = (float)(step + 1) / Steps;
                float a0 = from + span * u0;
                float a1 = from + span * u1;
                // sin < 0 is the far side, which shows higher up.
                if (Mathf.Sin((a0 + a1) * 0.5f) > 0f != near)
                {
                    continue;
                }

                // Thin at its tail, thickest near its head.
                float half0 = thick * 0.5f * Mathf.Sin(Mathf.Pi * Mathf.Pow(u0, 1.6f));
                float half1 = thick * 0.5f * Mathf.Sin(Mathf.Pi * Mathf.Pow(u1, 1.6f));
                Vector2 at0 = ring * (Vector2.FromAngle(a0) * radius);
                Vector2 at1 = ring * (Vector2.FromAngle(a1) * radius);
                Vector2 across0 = ring.BasisXform(Vector2.FromAngle(a0 + Mathf.Pi * 0.5f)).Normalized().Orthogonal();
                Vector2 across1 = ring.BasisXform(Vector2.FromAngle(a1 + Mathf.Pi * 0.5f)).Normalized().Orthogonal();
                _to.Quad(at0 + across0 * half0, at1 + across1 * half1, at1 - across1 * half1, at0 - across0 * half0, colour);
            }
        }
    }

    /// <summary>The shock wave, wound round the core like ribbon: three lengths of it, each running round a
    /// tilted ring of its own that widens, thick in its middle and drawn out to nothing at either end. The
    /// far half of each ring is drawn before the burst and the near half over it.</summary>
    private void Ribbons(Vector2 at, float b, bool near)
    {
        float along = (b - 0.05f) / 0.7f;
        if (along is <= 0f or >= 1f)
        {
            return;
        }

        const int Steps = 26;
        float wide = MoveCurve.Shape(along, Ease.Out);
        float left = 1f - along * along;
        for (int ribbon = 0; ribbon < 3; ribbon++)
        {
            float tilt = ribbon switch { 0 => -0.42f, 1 => 0.5f, _ => 0.06f };
            float flat = ribbon switch { 0 => 0.36f, 1 => 0.3f, _ => 0.46f };
            float radius = Mathf.Lerp(480f, 1380f + 200f * ribbon, wide);
            float from = ribbon * 2.2f + (ribbon == 1 ? -1f : 1f) * (1.2f + 5.2f * wide);
            float span = 2.9f * (ribbon == 1 ? -1f : 1f);
            Transform2D ring = new Transform2D(tilt, at) * new Transform2D(new Vector2(1f, 0f), new Vector2(0f, flat), Vector2.Zero);
            for (int pass = 0; pass < 3; pass++)
            {
                // Its shadow of dust, a little behind it; the ribbon; and a hot line down the middle of it.
                float lag = pass == 0 ? -0.22f * Mathf.Sign(span) : 0f;
                float body = pass switch { 0 => 1.25f, 1 => 1f, _ => 0.36f };
                Color colour = pass switch { 0 => DustLight, 1 => ribbon == 1 ? Fire : Flame, _ => Glare };
                for (int i = 0; i < Steps; i++)
                {
                    float u0 = (float)i / Steps;
                    float u1 = (float)(i + 1) / Steps;
                    float a0 = from + lag + span * u0;
                    float a1 = from + lag + span * u1;
                    // sin < 0 is the far side, which shows higher up.
                    if (Mathf.Sin((a0 + a1) * 0.5f) > 0f != near)
                    {
                        continue;
                    }

                    // As wide on the screen wherever it is on its ring: a band seen flat on, not a hoop.
                    float half0 = 105f * body * left * Mathf.Sin(Mathf.Pi * u0);
                    float half1 = 105f * body * left * Mathf.Sin(Mathf.Pi * u1);
                    Vector2 at0 = ring * (Vector2.FromAngle(a0) * radius);
                    Vector2 at1 = ring * (Vector2.FromAngle(a1) * radius);
                    // Across the ring's own run at each end, so one piece meets the next without a notch.
                    Vector2 across0 = ring.BasisXform(Vector2.FromAngle(a0 + Mathf.Pi * 0.5f)).Normalized().Orthogonal();
                    Vector2 across1 = ring.BasisXform(Vector2.FromAngle(a1 + Mathf.Pi * 0.5f)).Normalized().Orthogonal();
                    Fill([at0 + across0 * half0, at1 + across1 * half1, at1 - across1 * half1, at0 - across0 * half0], colour);
                }
            }
        }
    }

    private static Color Tone(int tone) => tone switch
    {
        0 => Ember,
        1 => Fire,
        2 => Flame,
        3 => Glare,
        4 => Dust,
        5 => DustLight,
        7 => Void,
        _ => DustDeep
    };

    /// <summary>The black hole in the belly while it pulls: what it draws in, its burning rim, and the gulp
    /// as each piece goes down. Once it has closed, the grate just hangs open on black.</summary>
    private void Belly(float t)
    {
        float a = _age;
        float pull = MoveKit.Window(a, OpenTime + 0.05f, Swallowed + 0.05f, 0.25f, 0.2f);
        if (pull > 0.01f)
        {
            // Streaks of everything nearby, falling in from all round, faster as they near.
            foreach (Shard draught in _draughts)
            {
                float fall = (draught.Offset + t * draught.Speed) % 1f;
                float far = Mathf.Lerp(2100f, 120f, fall * fall);
                Vector2 way = Vector2.FromAngle(draught.Side + fall * 0.9f);
                float size = Mathf.Sin(Mathf.Pi * fall) * pull;
                if (size * draught.Wide > 5f)
                {
                    Diamond(_mouth + way * far, way * draught.Long * (0.4f + fall) * size, way.Orthogonal() * draught.Wide * size, _casting ? CastTone(draught.Tone) : Tone(draught.Tone));
                }
            }
        }

        if (_belly <= 0.02f)
        {
            return;
        }

        // A gulp as each piece goes down.
        float gulp = 0f;
        foreach (float at in new[] { HeadGone, ArmGone, ArmGone + ArmGap })
        {
            gulp += MoveKit.Window(a, at - 0.03f, at + 0.2f, 0.03f, 0.2f);
        }

        float size_ = BellySize * _belly * (1f + 0.12f * gulp + 0.03f * Mathf.Sin(t * 31f));
        // The belly is seen a little from the side: the hole is taller than it is wide.
        _to.Place(new Transform2D(Mathf.DegToRad(-5f), new Vector2(0.8f, 1f), 0f, _mouth));
        _to.Circle(Vector2.Zero, size_ + 46f, _casting ? Cinder : Ember);
        _to.Arc(Vector2.Zero, size_ + 26f, t * 2.4f, t * 2.4f + 4.2f, 36, _casting ? Rust : Flame, 40f);
        _to.Arc(Vector2.Zero, size_ + 30f, t * -3.1f, t * -3.1f + 2.2f, 24, _casting ? Copper : Glare, 28f);
        for (int i = 0; i < 9; i++)
        {
            // A small ring of its own, whirling.
            Streak streak = _streaks[i * 3];
            float radius = size_ * Mathf.Lerp(1.28f, 2.1f, streak.Radius);
            float from = streak.Angle + t * (9f - 4f * streak.Radius);
            const int Steps = 7;
            for (int step = 0; step < Steps; step++)
            {
                // Thick in the middle of its length and thin at the ends, like the streaks of the big ring.
                float thick = streak.Thick * 1.1f * _belly * Mathf.Sin(Mathf.Pi * (step + 0.5f) / Steps);
                float one = from + streak.Long * step / Steps;
                float other = from + streak.Long * (step + 1) / Steps;
                _to.Line(Vector2.FromAngle(one) * radius, Vector2.FromAngle(other) * radius, _casting ? CastTone(streak.Tone) : Tone(streak.Tone), thick);
            }
        }

        _to.Circle(Vector2.Zero, size_, Void);
        _to.Unplace();
    }

    /// <summary>Half of the ring of burning matter: the far half is drawn behind the body and the hole, the
    /// near half over them. Each streak runs round at its own speed, the inner ones fastest; as the ring
    /// first spins out it runs faster still.</summary>
    private void Ring(bool near)
    {
        float t = _clock + _rush + 1.6f * (1f - _ringGrown) * (1f - _ringGrown);
        float grown = _ringGrown;
        float tilt = RingTilt + 0.035f * Mathf.Sin(_clock * 0.9f);
        Transform2D ring = new Transform2D(tilt, _hole) * new Transform2D(new Vector2(1f, 0f), new Vector2(0f, RingFlat), Vector2.Zero);
        foreach (Streak streak in _streaks)
        {
            float radius = Mathf.Lerp(HoleSize * 1.32f, RingWide, streak.Radius) * grown;
            float speed = 2.6f * Mathf.Pow(HoleSize * 1.32f / Mathf.Max(radius, 1f), 1.2f) + 0.5f;
            float from = streak.Angle + t * Mathf.Min(speed, 9f);
            int steps = Mathf.Max(3, (int)(streak.Long * 9f));
            Color colour = Tone(streak.Tone);
            for (int i = 0; i < steps; i++)
            {
                float a = from + streak.Long * i / steps;
                float b = from + streak.Long * (i + 1) / steps;
                // sin < 0 is the far side, which shows higher up.
                if (Mathf.Sin((a + b) * 0.5f) > 0f != near)
                {
                    continue;
                }

                // Thick in the middle of its length, thin at the ends.
                float thick = streak.Thick * grown * Mathf.Sin(Mathf.Pi * (i + 0.5f) / steps);
                if (thick < 5f)
                {
                    continue;
                }

                _to.Line(ring * (Vector2.FromAngle(a) * radius), ring * (Vector2.FromAngle(b) * radius), colour,
                    thick * (0.55f + 0.45f * Mathf.Abs(Mathf.Cos(a))));
            }
        }
    }

    /// <summary>A churning knot of dust and fire: what an arm comes out of, and the head of it as it goes.</summary>
    private void Knot(Vector2 at, float size, float t, float seed)
    {
        if (size < 30f)
        {
            return;
        }

        for (int i = 0; i < 14; i++)
        {
            float turn = i * 2.4f + seed * 1.3f + t * (i % 2 == 0 ? 2.2f : -1.7f);
            float far = size * (0.25f + 0.55f * (0.5f + 0.5f * Mathf.Sin(t * 3.7f + i * 1.9f + seed)));
            Vector2 way = Vector2.FromAngle(turn);
            float big = size * (0.32f + 0.2f * Mathf.Sin(t * 5.3f + i * 2.7f));
            Diamond(at + way * far, way.Orthogonal() * big * 1.5f, way * big * 0.55f, Tone(i % 5 == 0 ? 1 : i % 5 == 1 ? 5 : i % 5 == 2 ? 4 : i % 5 == 3 ? 2 : 6));
        }
    }

    private static Vector2 Along(Arm arm, float u)
    {
        float v = 1f - u;
        return v * v * v * arm.P0 + 3f * v * v * u * arm.P1 + 3f * v * u * u * arm.P2 + u * u * u * arm.P3;
    }

    private static Vector2 Heading(Arm arm, float u)
    {
        float v = 1f - u;
        Vector2 way = 3f * v * v * (arm.P1 - arm.P0) + 6f * v * u * (arm.P2 - arm.P1) + 3f * u * u * (arm.P3 - arm.P2);
        return way.LengthSquared() < 0.01f ? Vector2.Down : way.Normalized();
    }

    /// <summary>How wide the arm is at a place along it: thin where it leaves the ring, thick at the elbow.</summary>
    private static float Girth(float u) => Mathf.Lerp(120f, 400f, Mathf.SmoothStep(0.05f, 0.5f, u)) * (1f - 0.2f * Mathf.Clamp((u - 0.75f) / 0.25f, 0f, 1f));

    /// <summary>An arm: not one thing but a drift of pieces. A thin body of dust runs down its middle; over
    /// that, big pieces of dust and (along its outer edge) of fire are carried slowly down it, each swelling,
    /// turning and shifting on its own time, so the whole arm never stops working; then the white heat running
    /// in the fire, small shards carried fast, flecks torn off, and a few stars.</summary>
    private void Stream(Arm arm, float t)
    {
        const int Steps = 22;
        float reach = arm.Reach;

        // "Outer" is the side away from the body: the arm's left on one side, its right on the other.
        Vector2 Outer(float u) => Heading(arm, u).Orthogonal() * arm.Way;

        Vector2[] quad = new Vector2[4];
        for (int pass = 0; pass < 2; pass++)
        {
            if (pass == 1)
            {
                Pieces(arm, t, fire: false);
                Pieces(arm, t, fire: true);
            }

            for (int i = 0; i < Steps; i++)
            {
                float a = reach * i / Steps;
                float b = reach * (i + 1) / Steps;
                Vector2 at = Along(arm, a);
                Vector2 to = Along(arm, b);
                Vector2 outA = Outer(a);
                Vector2 outB = Outer(b);
                float girthA = Girth(a) * (1f + 0.2f * Mathf.Sin(a * 19f - t * 3.1f + arm.Way));
                float girthB = Girth(b) * (1f + 0.2f * Mathf.Sin(b * 19f - t * 3.1f + arm.Way));
                if (pass == 0)
                {
                    // The body of dust down the middle, so the pieces have something behind them.
                    float insideA = Girth(a) * (1f + 0.25f * Mathf.Sin(a * 23f - t * 2.3f + 2f));
                    float insideB = Girth(b) * (1f + 0.25f * Mathf.Sin(b * 23f - t * 2.3f + 2f));
                    quad[0] = at + outA * girthA * 0.66f;
                    quad[1] = to + outB * girthB * 0.66f;
                    quad[2] = to - outB * insideB * 0.7f;
                    quad[3] = at - outA * insideA * 0.7f;
                    Fill(quad, Dust);
                }
                else
                {
                    // The white heat running in the fire, in broken lengths.
                    float run = Mathf.Sin(a * 31f - t * 6f + arm.Way * 2f);
                    if (run > 0.25f)
                    {
                        quad[0] = at + outA * girthA * 0.9f;
                        quad[1] = to + outB * girthB * 0.9f;
                        quad[2] = to + outB * girthB * 0.72f;
                        quad[3] = at + outA * girthA * 0.72f;
                        Fill(quad, run > 0.7f ? Glare : Flame);
                    }
                }
            }
        }

        // Flecks torn off the edges, drifting out and going out.
        foreach (Shard fleck in arm.Flecks)
        {
            float age = (fleck.Offset + t * fleck.Speed) % 1f;
            float u = (fleck.Offset * 7.3f % 1f) * reach;
            Vector2 at = Along(arm, u) + Outer(u) * fleck.Side * (Girth(u) + fleck.Wide * age) + new Vector2(0f, -120f * age);
            float size = fleck.Long * (1f - age);
            if (size > 8f)
            {
                Vector2 way = Heading(arm, u) * size;
                Diamond(at, way, way.Orthogonal() * 0.6f, Tone(fleck.Tone));
            }
        }

        // Shards carried down the arm.
        foreach (Shard shard in arm.Shards)
        {
            float u = (shard.Offset + t * shard.Speed) % 1f;
            if (u > reach)
            {
                continue;
            }

            float show = Mathf.Sin(Mathf.Pi * u);
            Vector2 way = Heading(arm, u);
            Vector2 at = Along(arm, u) + Outer(u) * shard.Side * Girth(u) * 0.92f;
            if (show * shard.Wide > 6f)
            {
                Diamond(at, way * shard.Long * (0.5f + 0.5f * show), way.Orthogonal() * shard.Wide * show, Tone(shard.Tone));
            }
        }

        foreach (Shard star in arm.Stars)
        {
            if (star.Offset > reach)
            {
                continue;
            }

            float twinkle = 0.55f + 0.45f * Mathf.Sin(t * star.Speed + star.Wide);
            Vector2 at = Along(arm, star.Offset) + Outer(star.Offset) * star.Side * Girth(star.Offset);
            Twinkle(at, star.Long * twinkle);
        }
    }

    /// <summary>The big pieces an arm is made of: dust ones across its width, fire ones along its outer edge.</summary>
    private void Pieces(Arm arm, float t, bool fire)
    {
        foreach (Shard piece in arm.Pieces)
        {
            if (piece.Tone <= 3 != fire)
            {
                continue;
            }

            float u = (piece.Offset + t * piece.Speed) % 1f;
            if (u > arm.Reach)
            {
                continue;
            }

            float own = piece.Offset * 40f;
            // Small where the arm leaves the hole and where it runs into the hand; swelling and sinking between.
            float show = Mathf.Sqrt(Mathf.Sin(Mathf.Pi * u)) * (0.72f + 0.28f * Mathf.Sin(t * 2.3f + own)) * Girth(u) / 400f;
            if (show < 0.08f)
            {
                continue;
            }

            Vector2 way = Heading(arm, u);
            float side = piece.Side + 0.13f * Mathf.Sin(t * 1.7f + own * 1.7f);
            Vector2 at = Along(arm, u) + way.Orthogonal() * arm.Way * side * Girth(u);
            way = way.Rotated(0.3f * Mathf.Sin(t * 1.3f + own * 0.6f));
            Diamond(at, way * piece.Long * show, way.Orthogonal() * piece.Wide * show, Tone(piece.Tone));
        }
    }

    /// <summary>A hand: the arm's own stuff, gathered into a palm and run out along a thumb and four fingers.
    /// The fingers are jointed (two joints and a hooked claw each) and each works on its own time, but nothing
    /// of the hand has a hard edge: palm and fingers are streams like the arm, their edges running, tongues
    /// of fire standing off their backs, shards carried through them to the claw tips. It comes out of the
    /// arm's head as a bud, fingers folded, and springs open.</summary>
    private void Hand(Arm arm, float t)
    {
        float open = arm.Open;
        float grown = Mathf.Lerp(0.3f, 1f, Mathf.Clamp(open, 0f, 1.15f)) * Mathf.Clamp(arm.Reach * 3f, 0f, 1f);
        if (grown <= 0.02f)
        {
            return;
        }

        // Turning by a positive angle times this turns "down" toward the body.
        float turn = arm.Way;
        // The wrist does not work: the hand carries on the way the end of the arm is going, turned in a
        // little, and it is the fingers that move. While it is on its way out it points where the arm goes.
        float settled = Mathf.Clamp(open, 0f, 1f);
        float heading = Mathf.LerpAngle(Heading(arm, arm.Reach).Angle(), Heading(arm, 1f).Rotated(turn * 0.28f).Angle(), settled);
        Vector2 down = Vector2.FromAngle(heading);
        Vector2 inward = down.Rotated(turn * Mathf.Pi * 0.5f);
        Vector2 palm = Along(arm, arm.Reach) + down * 300f * grown;
        Vector2 At(float x, float y) => palm + (inward * x + down * y) * grown;

        // The palm: its outline never still.
        Vector2[] plate =
        [
            At(-330f, -330f), At(-90f, -400f), At(230f, -350f), At(420f, -140f),
            At(430f, 130f), At(270f, 310f), At(-250f, 320f), At(-450f, 70f)
        ];
        for (int i = 0; i < plate.Length; i++)
        {
            plate[i] = palm + (plate[i] - palm) * (1f + 0.09f * Mathf.Sin(t * 4.3f + i * 1.9f + turn) + 0.05f * Mathf.Sin(t * 9.1f + i * 3.1f));
        }

        Fill(plate, Dust);
        // Its outer edge alight, the fire's inner edge running.
        float lickA = 1f + 0.35f * Mathf.Sin(t * 8.3f + turn);
        float lickB = 1f + 0.35f * Mathf.Sin(t * 7.1f + 2f);
        float lickC = 1f + 0.35f * Mathf.Sin(t * 9.7f + 4f);
        Fill([plate[1], plate[0], plate[0] + (inward * 110f + down * 20f) * grown * lickA, plate[1] + down * 80f * grown * lickB], Fire);
        Fill([plate[0], plate[7], plate[7] + inward * 150f * grown * lickB, plate[0] + (inward * 110f + down * 20f) * grown * lickA], Fire);
        Fill([plate[7], plate[6], plate[6] + (inward * 90f - down * 60f) * grown * lickC, plate[7] + inward * 150f * grown * lickB], Ember);
        Fill([plate[0] + inward * 40f * grown, plate[7] + inward * 50f * grown, plate[7] + inward * 105f * grown * lickC, plate[0] + inward * 85f * grown * lickA], Flame);
        // Tongues of it standing off the back of the hand.
        for (int i = 0; i < 5; i++)
        {
            Vector2 foot = i < 3 ? plate[0].Lerp(plate[7], i / 3f + 0.15f) : plate[7].Lerp(plate[6], (i - 3) / 2f + 0.2f);
            Tongue(foot, (-inward * 0.9f + Vector2.Up * 0.7f).Normalized(), down, 150f * grown, t, i * 1.7f + turn);
        }

        // The current through it: shards carried from the wrist to the knuckles.
        for (int i = 0; i < 9; i++)
        {
            float run = (i * 0.37f + t * (0.6f + 0.07f * (i % 3))) % 1f;
            float across = -300f + 620f * (i * 0.618f % 1f);
            float show = Mathf.Sin(Mathf.Pi * run) * grown;
            if (show > 0.05f)
            {
                Diamond(At(across * (0.7f + 0.3f * run), Mathf.Lerp(-330f, 280f, run)), down * 150f * show, inward * 38f * show,
                    Tone(i % 4 == 0 ? 1 : i % 4 == 1 ? 5 : i % 4 == 2 ? 6 : 5));
            }
        }

        Twinkle(At(60f, -60f), (34f + 14f * Mathf.Sin(t * 2.3f + turn)) * grown);
        Twinkle(At(-110f, 60f), (20f + 9f * Mathf.Sin(t * 3.1f + 2f)) * grown);

        // Folded as a bud: every finger curled right in, and none spread. A fist is the same, full size.
        float fold = 1f - open + 0.86f * _grip - 0.25f * _brace + _gamma.Curl;

        // The thumb, on the body's side, hooked across.
        // Now and then the whole hand closes a little, slowly, and opens again.
        float clench = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 0.55f + turn * 1.3f)), 6f) * 0.42f;
        float thumbCurl = 0.34f + 0.22f * Mathf.Sin(t * 1.5f + turn * 1.7f) + clench + 0.9f * fold;
        Finger(At(360f, -60f), down.Rotated(turn * (1f - 0.5f * Mathf.Max(fold, 0f))), thumbCurl, 230f, 190f, 400f, 190f, grown, turn, t, 9f);

        // The fingers, fanned along the palm's lower edge; the outer ones lag the inner.
        for (int i = 0; i < Fingers; i++)
        {
            float across = (i - (Fingers - 1) * 0.5f) / ((Fingers - 1) * 0.5f); // -1 outer .. 1 inner
            float spread = (across * 0.36f - 0.2f) * (1f - 0.8f * Mathf.Max(fold, 0f));
            // A wave runs across the fingers, one after another, as fingers drum.
            float curl = 0.32f + 0.25f * Mathf.Sin(t * 1.7f - i * 0.95f + turn * 0.6f) + 0.07f * Mathf.Sin(t * 3.9f + i * 2f)
                         + clench + 0.95f * fold;
            float size = 1f - 0.14f * Mathf.Abs(across);
            Finger(At(across * 310f, 270f - 40f * Mathf.Abs(across)), down.Rotated(turn * spread), curl,
                330f * size, 280f * size, 560f * size, 220f * size, grown, turn, t, i * 2.3f + turn);
        }

        // Flecks coming off the whole hand and going out.
        for (int i = 0; i < 10; i++)
        {
            float age = (i * 0.29f + t * (0.55f + 0.05f * (i % 4))) % 1f;
            Vector2 from = At(-420f + 840f * (i * 0.618f % 1f), -300f + 900f * (i * 0.381f % 1f));
            float size = (1f - age) * 70f * grown;
            if (size > 8f)
            {
                Vector2 drift = (-inward * 0.5f + Vector2.Up).Normalized();
                Diamond(from + drift * 420f * age, drift * size, drift.Orthogonal() * size * 0.5f, Tone(i % 3 == 0 ? 2 : i % 3 == 1 ? 4 : 1));
            }
        }
    }

    /// <summary>One finger: two joints of dust, each turned further in than the last, with a burning back (the
    /// side away from the body), and then a claw of fire hooked further in still. Its places are worked out
    /// joint by joint and then drawn as one thin stream.</summary>
    /// <param name="turn">1 or -1: the sign of a turn toward the body.</param>
    /// <param name="seed">So no two fingers run in step.</param>
    private void Finger(Vector2 from, Vector2 heading, float curl, float first, float second, float claw, float thick,
        float grown, float turn, float t, float seed)
    {
        const int PerJoint = 3;
        const int Pieces = 7;
        float half = thick * 0.5f * grown;
        int count = 0;
        Vector2 at = from;
        Vector2 way = heading.Rotated(turn * curl * 0.5f);
        float width = half * 1.2f;
        for (int joint = 0; joint < 2; joint++)
        {
            float length = (joint == 0 ? first : second) * grown;
            float next = half * (joint == 0 ? 1f : 0.82f);
            for (int i = 0; i < PerJoint; i++)
            {
                float along = (float)i / PerJoint;
                _pathAt[count] = at + way * length * along;
                _pathWay[count] = way;
                _pathHalf[count] = Mathf.Lerp(width, next, along);
                _pathFire[count] = joint == 0 ? 0.5f : Mathf.Lerp(0.5f, 0.66f, along);
                count++;
            }

            at += way * length;
            width = next;
            way = way.Rotated(turn * curl);
        }

        for (int i = 0; i <= Pieces; i++)
        {
            // The claw: all fire, turned a little further in piece by piece, down to a point that flickers.
            _pathAt[count] = at;
            _pathWay[count] = way;
            _pathHalf[count] = half * 0.9f * (1f - (float)i / Pieces);
            _pathFire[count] = 2f;
            count++;
            float flicker = i >= Pieces - 2 ? 1f + 0.3f * Mathf.Sin(t * 13f + seed) : 1f;
            at += way * claw * grown / Pieces * flicker;
            way = way.Rotated(turn * (curl * 0.36f + 0.12f));
        }

        // The outer side (the back of the finger) and the inner, each with an edge that runs.
        Vector2 Back(int i) => _pathWay[i].Rotated(-turn * Mathf.Pi * 0.5f);
        Vector2 Outer(int i) => _pathAt[i] + Back(i) * _pathHalf[i] * (1f + 0.3f * Mathf.Sin(i * 1.7f - t * 8f + seed));
        Vector2 Inner(int i) => _pathAt[i] - Back(i) * _pathHalf[i] * (1f + 0.3f * Mathf.Sin(i * 2.3f - t * 6.1f + seed * 1.3f));

        for (int i = 0; i < count - 1; i++)
        {
            Vector2 outA = Outer(i);
            Vector2 outB = Outer(i + 1);
            Vector2 inA = Inner(i);
            Vector2 inB = Inner(i + 1);
            bool blade = _pathFire[i] > 1f;
            Fill([outA, outB, inB, inA], blade ? (i < 2 * PerJoint + 2 ? Ember : Fire) : Dust);
            if (blade)
            {
                // The edge of the blade, on the inside of the hook.
                Fill([outA.Lerp(inA, 0.5f), outB.Lerp(inB, 0.5f), inB, inA], i < 2 * PerJoint + 4 ? Flame : Glare);
            }
            else
            {
                float a = _pathFire[i];
                float b = _pathFire[i + 1] > 1f ? 0.8f : _pathFire[i + 1];
                Fill([outA, outB, outB.Lerp(inB, b), outA.Lerp(inA, a)], Fire);
                if (Mathf.Sin(i * 2.9f - t * 10f + seed) > -0.2f)
                {
                    Fill([outA.Lerp(inA, a * 0.3f), outB.Lerp(inB, b * 0.3f), outB.Lerp(inB, b * 0.7f), outA.Lerp(inA, a * 0.7f)], Flame);
                }
            }
        }

        // The knuckles, and a tongue of fire standing off the back of each joint.
        for (int joint = 0; joint < 2; joint++)
        {
            int knuckle = (joint + 1) * PerJoint;
            float size = _pathHalf[knuckle] * (0.9f + 0.12f * Mathf.Sin(t * 5f + seed + joint));
            Diamond(_pathAt[knuckle], _pathWay[knuckle] * size * 1.5f, Back(knuckle) * size * 0.7f, DustDeep);
            int middle = joint * PerJoint + 1;
            Tongue(Outer(middle), (Back(middle) + Vector2.Up * 0.8f).Normalized(), _pathWay[middle], _pathHalf[middle] * 1.5f, t, seed + joint * 2.1f);
        }

        // Shards carried down it to the tip.
        for (int i = 0; i < 3; i++)
        {
            float run = (i * 0.37f + seed * 0.11f + t * 0.9f) % 1f;
            if (run < 0f)
            {
                run += 1f;
            }

            float where = run * (count - 2);
            int index = Mathf.Clamp((int)where, 0, count - 2);
            Vector2 middle = _pathAt[index].Lerp(_pathAt[index + 1], where - index);
            float size = Mathf.Lerp(_pathHalf[index], _pathHalf[index + 1], where - index) * Mathf.Sin(Mathf.Pi * run);
            if (size > 6f)
            {
                Diamond(middle, _pathWay[index] * size * 1.8f, Back(index) * size * 0.45f, run < 0.5f ? DustLight : Glare);
            }
        }
    }

    /// <summary>A tongue of fire standing off an edge, its length never still.</summary>
    private void Tongue(Vector2 foot, Vector2 way, Vector2 along, float size, float t, float seed)
    {
        float tall = size * (0.55f + 0.45f * Mathf.Sin(t * 9f + seed) + 0.2f * Mathf.Sin(t * 17f + seed * 2f));
        if (tall < 12f)
        {
            return;
        }

        Vector2 half = along.Normalized() * size * 0.42f;
        Fill([foot - half, foot + way * tall, foot + half], Fire);
        Fill([foot - half * 0.45f, foot + way * tall * 0.6f, foot + half * 0.45f], Flame);
    }

    private void Twinkle(Vector2 at, float size)
    {
        Diamond(at, new Vector2(size, 0f), new Vector2(0f, size * 0.3f), Star);
        Diamond(at, new Vector2(size * 0.3f, 0f), new Vector2(0f, size), Star);
    }

    private void Diamond(Vector2 at, Vector2 along, Vector2 across, Color colour) =>
        Fill([at + along, at + across, at - along, at - across], colour);

    /// <summary>A flat shape of three or more corners, added to what is being drawn (<see cref="_to"/>). Its
    /// thinnest slivers are left out.</summary>
    private void Fill(ReadOnlySpan<Vector2> points, Color colour) => _to.Fan(points, colour, 60f);
}
