using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 로켓 펀치 (Rocket Punch): the hammer arm is fired off its shoulder like a rocket and lands on the enemy;
/// lightning jumps from the empty shoulder to the arm, as it does when an arm is docked in the workshop, and
/// reels the arm in with the enemy stuck on the end of it; the axe arm, which has been winding up into a
/// windmill all the while, comes round from below and knocks the enemy clean into the sky; it hangs there a
/// moment and comes down on its own spot with a thud.
///
/// The arm really leaves: its root bone is carried across the screen (<see cref="BonePuppet.Carry"/>), so it
/// is the rig's own arm that flies, in its own paint. Only the rendered image of the enemy travels. Its node remains under combat control.
/// </summary>
public sealed class RocketPunch : IAxebotMove
{
    /// <summary>Seconds from the start to the fist landing: the first blow.</summary>
    public const float PunchTime = Punch;

    /// <summary>Seconds from the start to the spinning arm landing: the second, bigger blow.</summary>
    public const float SmashTime = Smash + PunchStop;

    /// <summary>Seconds from the start to the enemy coming down on its spot again.</summary>
    public const float LandTime = Land + PunchStop + SmashStop;

    /// <summary>Seconds until the Axebot is back in its idle stance.</summary>
    public const float Length = End + PunchStop + SmashStop + LandStop;

    // The beats, on the move's own clock, which stands still for a moment as each blow lands.
    private const float Launch = 0.3f;
    private const float Punch = 0.44f;
    private const float Smash = 1.12f;
    private const float PunchStop = 0.045f;
    private const float SmashStop = 0.075f;
    private const float LandStop = 0.05f;
    private const float End = 2.45f;
    private const float Tether = 0.52f; // lightning catches the arm
    private const float Reel = 0.62f; // it starts to pull
    private const float Dock = 0.88f; // arm home, enemy at arm's length
    private const float SpinStart = 0.5f;
    private const float Rise = 0.3f; // the enemy goes up...
    private const float Hang = 0.16f; // ...is gone for a moment...
    private const float Fall = 0.19f; // ...and comes down
    private const float Land = Smash + Rise + Hang + Fall;

    /// <summary>How high the enemy is knocked, in rig units: off the top of the screen in a fight.</summary>
    private const float SkyHeight = 5200f;

    /// <summary>From the shoulder to the face of the hammer when the arm is held out straight, in rig units.</summary>
    private const float FistReach = 1230f;

    /// <summary>How far in front of the shoulder the enemy is held for the smash.</summary>
    private const float HoldReach = 2300f;

    /// <summary>Where the arm goes when nobody is aimed at, from the shoulder (the rig faces left).</summary>
    private static readonly Vector2 DefaultThrow = new(-5600f, 150f);

    /// <summary>Degrees the axe arm turns between starting to spin and the smash: twice round and a bit, ending
    /// held out in front and travelling upward. Then on round to a whole number of turns.</summary>
    private const float SpinFrom = 40f;

    private const float SpinToSmash = -769f;
    private const float SpinToRest = -1080f;

    // ---- The body --------------------------------------------------------------------------------------
    // Offsets from the idle loop. Cock the arm (to 0.26), throw the whole body behind it (0.33), brace, heave
    // back on the lightning (0.62 to 0.86), lunge into the smash (1.12), follow through, stand up.

    private static readonly MoveCurve BodyTurn = new(
        new Key(0f, 0f), new Key(0.26f, -10f, Ease.Out), new Key(0.33f, 13f, Ease.Out), new Key(0.42f, 8f),
        new Key(0.62f, 10f), new Key(0.86f, -13f), new Key(1.04f, -12f), new Key(1.12f, 16f, Ease.In),
        new Key(1.32f, 10f, Ease.Out), new Key(1.55f, -7f), new Key(Land, -6f), new Key(Land + 0.07f, 4f, Ease.Out),
        new Key(End, 0f));

    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Body =
    [
        ("cog", BonePuppet.Channel.X, new MoveCurve(
            new Key(0f, 0f), new Key(0.26f, 85f, Ease.Out), new Key(0.33f, -125f, Ease.Out), new Key(0.42f, -30f),
            new Key(0.62f, -65f), new Key(0.86f, 135f), new Key(0.93f, 95f), new Key(1.05f, 70f),
            new Key(1.12f, -150f, Ease.In), new Key(1.32f, -95f, Ease.Out), new Key(1.7f, -15f), new Key(End, 0f))),
        ("cog", BonePuppet.Channel.Y, new MoveCurve(
            new Key(0f, 0f), new Key(0.26f, -60f, Ease.Out), new Key(0.33f, 20f, Ease.Out), new Key(0.62f, -35f),
            new Key(0.86f, -80f), new Key(1.05f, -100f), new Key(1.12f, 70f, Ease.In), new Key(1.36f, 25f, Ease.Out),
            new Key(Land, 12f), new Key(Land + 0.06f, -70f, Ease.Out), new Key(Land + 0.3f, 0f), new Key(End, 0f))),
        ("body", BonePuppet.Channel.Rotation, BodyTurn),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.26f, 5f, Ease.Out), new Key(0.35f, -9f, Ease.Out), new Key(0.62f, -6f),
            new Key(0.89f, 9f), new Key(1.06f, 6f), new Key(1.14f, -13f, Ease.In), new Key(1.4f, -26f, Ease.Out),
            new Key(Land - Fall, -24f), new Key(Land, 2f, Ease.In), new Key(Land + 0.08f, 12f, Ease.Out),
            new Key(End, 0f))),
        ("arm_lower_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.26f, -20f, Ease.Out), new Key(0.33f, 20f, Ease.Out), new Key(0.5f, 30f),
            new Key(0.64f, 55f), new Key(1.2f, 55f), new Key(1.7f, 0f))),
        ("axe", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0.5f, 0f), new Key(0.7f, 6f), new Key(1.2f, 6f), new Key(1.7f, 0f)))
    ];

    /// <summary>The hammer arm's upper bone: cocked back, snapped out straight, held straight while it is away
    /// (this much is 1), relaxed again once it is home.</summary>
    private static readonly MoveCurve Cock = new(new Key(0f, 0f), new Key(0.25f, 1f, Ease.Out), new Key(0.31f, 0f, Ease.Out));

    private static readonly MoveCurve Straight = new(
        new Key(0.25f, 0f), new Key(0.31f, 1f, Ease.Out), new Key(Dock, 1f), new Key(1.0f, 0.55f, Ease.Out), new Key(1.45f, 0f));

    /// <summary>The axe arm before it starts to spin: thrown back as the other arm goes forward.</summary>
    private static readonly MoveCurve AxeArm = new(
        new Key(0f, 0f), new Key(0.26f, -25f, Ease.Out), new Key(0.33f, 60f, Ease.Out), new Key(SpinStart, SpinFrom));

    private static readonly Color BoltOuter = new(0.2f, 0.6f, 1f);
    private static readonly Color BoltMid = new(0.45f, 0.85f, 1f);

    private const int ArcPoints = 22;

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly (int Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] _tracks;
    private readonly int _hammerArm;
    private readonly int _hammerForearm;
    private readonly int _axeArm;
    private readonly int _axe;

    private readonly Node2D _fx = new();
    private readonly Node2D _bolts;
    private readonly Node2D? _back;
    private readonly Sprite2D _flame;
    private readonly Sprite2D _flameCore;
    private readonly CpuParticles2D _smoke;
    private readonly CpuParticles2D _dust;
    private readonly Line2D _swoosh;
    private readonly ImpactFx _launchFx;
    private readonly ImpactFx _punchFx;
    private readonly ImpactFx _dockFx;
    private readonly ImpactFx _smashFx;
    private readonly ImpactFx _landFx;
    private readonly Sprite2D _quake;
    private float _landed = -1f;
    private readonly RandomNumberGenerator _random = new();
    private readonly Vector2[] _arc = new Vector2[ArcPoints];
    private readonly Vector2[] _one = new Vector2[1];

    private FurnacePalette _palette;
    private float _clock = -1f; // real seconds since the start
    private float _time; // the move's own clock
    private float _last;
    private float _delta;
    private float _bodyTurn;
    private Vector2? _aim;
    private Node2D? _victim;
    private Vector2 _victimGrip;
    private Vector2 _target;
    private Vector2 _hold;
    private bool _holding;
    private Vector2 _socket;
    private Vector2 _plug;
    private float _tie;
    private float _blade;
    private bool _hasBlade;
    private int _warm = 3;
    private RocketRingOut? _finish;
    public bool Finishing => _finish != null;
    public float Clock => _clock;
    public const float ExitTime = SmashTime + RocketRingOut.Exit;
    public const float FinishLength = SmashTime + RocketRingOut.Length;

    public bool ArmFinish(Node behind, Node front)
    {
        if (!Playing || _clock >= SmashTime || !GodotObject.IsInstanceValid(_victim) || Finishing) return false;
        _finish = new RocketRingOut(_sprite, behind, front);
        return true;
    }

    public void ConfirmFinish() => _finish?.Confirm();

    /// <summary>The beats of the move as they pass: "launch", "punch", "tether", "dock", "smash", "land",
    /// "end". For sounds, screen shake and the like.</summary>
    public event Action<string>? Beat;

    public bool Playing => _clock >= 0f;

    public RocketPunch(Node2D sprite, BonePuppet puppet, MoveArt art)
    {
        _sprite = sprite;
        sprite.TreeExiting += ReleaseVictim;
        _puppet = puppet;
        _tracks = Body.Select(track => (puppet.Bone(track.Bone), track.Channel, track.Curve)).ToArray();
        _hammerArm = puppet.Bone("arm_upper_l");
        _hammerForearm = puppet.Bone("arm_lower_l");
        _axeArm = puppet.Bone("arm_upper_r");
        _axe = puppet.Bone("axe");

        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

        // What the rocket leaves behind it.
        _smoke = new CpuParticles2D
        {
            Emitting = false, Amount = 30, Lifetime = 0.55f, LocalCoords = true, Texture = art.Soft,
            Spread = 180f, InitialVelocityMin = 100f, InitialVelocityMax = 700f, Gravity = new Vector2(0f, -500f),
            ScaleAmountMin = 1.6f, ScaleAmountMax = 3.4f, ScaleAmountCurve = MoveKit.Shape((0f, 0.35f), (0.3f, 0.8f), (1f, 1f)),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Points,
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.15f, 1f],
                Colors = [new Color(1f, 0.9f, 0.7f, 0.5f), new Color(0.62f, 0.58f, 0.56f, 0.34f), new Color(0.5f, 0.48f, 0.47f, 0f)]
            }
        };
        _flame = new Sprite2D { Texture = art.Drop, Material = add, Visible = false, Offset = new Vector2(0f, 34f) };
        _flameCore = new Sprite2D { Texture = art.Drop, Material = add, Visible = false, Offset = new Vector2(0f, 34f) };

        // Kicked up where the enemy comes down.
        _dust = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Explosiveness = 0.95f, Amount = 26, Lifetime = 0.75f, LocalCoords = true,
            Texture = art.Soft, Direction = Vector2.Up, Spread = 88f, InitialVelocityMin = 900f, InitialVelocityMax = 5200f,
            DampingMin = 6000f, DampingMax = 6000f, Gravity = new Vector2(0f, -300f),
            ScaleAmountMin = 2f, ScaleAmountMax = 4.5f, ScaleAmountCurve = MoveKit.Shape((0f, 0.4f), (0.3f, 0.85f), (1f, 1f)),
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.2f, 1f],
                Colors = [new Color(0.7f, 0.64f, 0.58f, 0f), new Color(0.7f, 0.64f, 0.58f, 0.42f), new Color(0.6f, 0.56f, 0.52f, 0f)]
            }
        };

        // The smear a fast blade leaves.
        _swoosh = new Line2D
        {
            Width = 340f, WidthCurve = MoveKit.Shape((0f, 0.1f), (0.1f, 1f), (0.5f, 0.6f), (1f, 0.06f)), Material = add, Visible = false,
            Gradient = new Gradient { Offsets = [0f, 0.1f, 0.45f, 1f], Colors = [new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.5f), new Color(1f, 1f, 1f, 0.2f), new Color(1f, 1f, 1f, 0f)] },
            JointMode = Line2D.LineJointMode.Round
        };

        // The shoulder the arm leaves is the one on the far side, so its lightning runs behind the body: it
        // hangs under a helper node on the rig's rearmost picture (the shadow), which puts it at the back of
        // the pile, and is turned back into the sprite's own space every frame (see Draw).
        _bolts = new Node2D { Material = add, Visible = false };
        _bolts.Connect(CanvasItem.SignalName.Draw, Callable.From(DrawBolts));

        _fx.AddChild(_smoke);
        _fx.AddChild(_dust);
        _fx.AddChild(_flame);
        _fx.AddChild(_flameCore);
        _fx.AddChild(_swoosh);
        if (ClassDB.ClassExists("SpineSlotNode") && ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is Node2D back)
        {
            back.Set("slot_name", "shadow");
            sprite.AddChild(back);
            back.AddChild(_bolts);
            _back = back;
        }
        else
        {
            sprite.AddChild(_bolts);
        }
        _launchFx = new ImpactFx(_fx, art);
        _punchFx = new ImpactFx(_fx, art);
        _dockFx = new ImpactFx(_fx, art);
        _smashFx = new ImpactFx(_fx, art);
        _landFx = new ImpactFx(_fx, art);
        _quake = new Sprite2D { Texture = art.Ring, Material = add, Visible = false };
        _fx.AddChild(_quake);
        _fx.Visible = false;
        sprite.AddChild(_fx);
        SetColours(FurnacePalette.From(FurnacePalette.FactoryGlow));
    }

    public void SetColours(FurnacePalette palette)
    {
        _palette = palette;
        foreach (ImpactFx impact in new[] { _launchFx, _punchFx, _dockFx, _smashFx, _landFx })
        {
            impact.SetColours(palette);
        }
    }

    /// <summary>Starts the move from the top.</summary>
    /// <param name="target">Where on the enemy the fist lands, in screen (canvas) coordinates; null fires the
    /// arm straight ahead at nothing.</param>
    /// <param name="victim">The enemy's body, which is dragged in and knocked back; null leaves it alone.</param>
    public void Start(Vector2? target, Node2D? victim)
    {
        Stop();
        _aim = target;
        _victim = target == null ? null : victim;
        if (_victim != null)
        {
            _victim.TreeExiting += ReleaseVictim;
            _victimGrip = target!.Value;
        }

        _clock = 0f;
        _time = 0f;
        _last = -1f;
        _holding = false;
        _hasBlade = false;
        _landed = -1f;
        _tie = 0f;
        _warm = 0;
        _fx.Visible = true;
        _fx.Modulate = Colors.White;
        _bolts.Visible = true;
    }

    public void Stop()
    {
        if (!Playing)
        {
            return;
        }

        _clock = -1f;
        ReleaseVictim();
        _finish?.Stop();
        _finish = null;
        _puppet.Clear();
        _fx.Visible = false;
        _bolts.Visible = false;
        _flame.Visible = false;
        _flameCore.Visible = false;
        _swoosh.Visible = false;
        _quake.Visible = false;
        _smoke.Emitting = false;
        _dust.Emitting = false;
        foreach (ImpactFx impact in new[] { _launchFx, _punchFx, _dockFx, _smashFx, _landFx })
        {
            impact.Hide();
        }
    }

    public void Pose(float delta)
    {
        if (!Playing)
        {
            WarmUp();
            return;
        }

        _clock += delta;
        if (_finish is { Confirmed: false })
            _clock = Mathf.Min(_clock, SmashTime + RocketRingOut.Title - 0.01f);
        _last = _time;
        // The world holds its breath as each blow lands.
        _time = _clock < Punch ? _clock : Mathf.Max(Punch, _clock - PunchStop);
        if (Finishing)
        {
            // Hold the actual contact pose, then follow through without a landing bounce.
            _time = Mathf.Min(End, _time < Smash ? _time : Mathf.Max(Smash, _time - RocketRingOut.Freeze));
        }
        else
        {
            _time = _time < Smash ? _time : Mathf.Max(Smash, _time - SmashStop);
            _time = _time < Land ? _time : Mathf.Max(Land, _time - LandStop);
        }
        _delta = _time - _last;
        if (Finishing ? _clock >= FinishLength : _time >= End)
        {
            Beat?.Invoke("end");
            Stop();
            return;
        }

        float t = _time;
        foreach ((int bone, BonePuppet.Channel channel, MoveCurve curve) in _tracks)
        {
            _puppet.Set(bone, channel, curve.At(t));
        }

        _bodyTurn = BodyTurn.At(t);

        // The hammer arm: elbow drawn back, then out straight along the way to the target for as long as it
        // is off the shoulder. (It hangs on the body, so the body's own lean is taken back out.)
        float cock = Cock.At(t);
        float straight = Straight.At(t);
        Vector2 way = (_target - _socket).Normalized();
        float aim = Mathf.Wrap(Mathf.RadToDeg(Mathf.Atan2(-way.Y, way.X)) - 180f, -180f, 180f);
        aim = Mathf.Clamp(aim, -40f, 40f);
        _puppet.Set(_hammerArm, BonePuppet.Channel.Rotation, 69f * cock + (-51f + aim - _bodyTurn) * straight);
        _puppet.Set(_hammerForearm, BonePuppet.Channel.Rotation, -64f * cock + 66f * straight);

        // The axe arm: a windmill that gathers speed, meets the enemy coming up from below, and runs down.
        float spin = Spin(t);
        if (Finishing && t >= Smash)
        {
            float lift = Mathf.Clamp((t - Smash) / 0.155f, 0f, 1f);
            float recover = Mathf.SmoothStep(Smash + 0.46f, Smash + 0.94f, t);
            spin = SpinToSmash - 49f * lift * (2f - lift);
            spin = Mathf.Lerp(spin, -720f, recover);
        }
        _puppet.Set(_axeArm, BonePuppet.Channel.Rotation, spin);

        // The empty shoulder shakes with the lightning's pull.
        float pull = MoveKit.Window(t, Reel, Dock, 0.05f, 0.03f);
        _puppet.Add(_tracks[0].Bone, BonePuppet.Channel.X, Mathf.Sin(t * 120f) * 10f * pull);
    }

    public void Draw()
    {
        if (!Playing)
        {
            return;
        }

        _finish?.ResetView();
        float t = _time;
        // With the arm's bone sent home by the puppet, this is the bare shoulder.
        _socket = _puppet.Where(_hammerArm);
        if (t < Launch || _last < 0f)
        {
            _target = _aim is { } aim ? _sprite.GetGlobalTransform().AffineInverse() * aim : _socket + DefaultThrow;
        }

        Vector2 span = _target - _socket;
        float distance = Mathf.Max(span.Length(), FistReach + 1f);
        Vector2 way = span / Mathf.Max(span.Length(), 1f);

        // ---- The arm --------------------------------------------------------------------------------
        // Out like a rocket (it is still speeding up when it lands), then, pressed into the enemy, waits for
        // the lightning; that pulls gently at first and then whips it home.
        float away = t < Launch ? 0f
            : t < Punch ? Mathf.Pow((t - Launch) / (Punch - Launch), 1.5f)
            : t < Reel ? 1f
            : t < Dock ? 1f - Mathf.Pow((t - Reel) / (Dock - Reel), 2.2f)
            : 0f;
        float press = t < Punch ? 0f : 80f + 260f * Mathf.Max(0f, 1f - (t - Punch) / 0.14f);
        Vector2 carry = (way * (distance - FistReach + press)) * away;
        _puppet.Carry(_hammerArm, t >= Launch && t < Dock ? carry : null);
        _plug = _socket + (t >= Launch && t < Dock ? carry : Vector2.Zero);
        Vector2 fist = _plug + way * FistReach;

        // ---- The enemy ------------------------------------------------------------------------------
        float hold = Mathf.Min(Finishing ? HoldReach - 190f : HoldReach, distance);
        Vector2 grip = _target;
        float tumble = 0f;
        float squash = 0f;
        if (t >= Punch && t < Reel)
        {
            grip = _target + way * press;
        }
        else if (t >= Reel && t < Smash)
        {
            // Stuck to the fist until it is at arm's length, and left standing there as the arm goes home.
            if (!_holding && (fist - _socket).Dot(way) <= hold)
            {
                _holding = true;
                _hold = _socket + way * hold;
            }

            grip = _holding ? _hold : fist;
        }
        else if (t >= Smash && _finish != null)
        {
            if (!_holding)
            {
                _holding = true;
                _hold = _socket + way * hold;
            }
            Transform2D world = _sprite.GlobalTransform;
            Vector2 shift = _finish.Flight(_clock - SmashTime, world * _hold,
                world.BasisXform(way).X, out tumble);
            grip = _hold + world.AffineInverse().BasisXform(shift);
        }
        else if (t >= Smash && t < Land)
        {
            if (!_holding)
            {
                _holding = true;
                _hold = _socket + way * hold;
            }

            // Knocked into the sky, turning over once on the way up; hangs there out of sight; and comes
            // straight down on its own spot, faster and faster.
            Vector2 sky = _target + Vector2.Up * SkyHeight;
            float since = t - Smash;
            if (since < Rise)
            {
                float risen = MoveCurve.Shape(since / Rise, Ease.Out);
                grip = new Vector2(Mathf.Lerp(_hold.X, sky.X, since / Rise), Mathf.Lerp(_hold.Y, sky.Y, risen));
                tumble = risen;
            }
            else if (since < Rise + Hang)
            {
                grip = sky;
            }
            else
            {
                float fallen = (since - Rise - Hang) / Fall;
                grip = sky.Lerp(_target, fallen * fallen);
            }
        }
        else if (t >= Land)
        {
            // Flattened by its own weight, then a small bounce as it springs back.
            float since = t - Land;
            squash = Mathf.Max(0f, 1f - since / 0.2f);
            squash *= squash;
            grip = _target + Vector2.Up * 150f * Mathf.Sin(Mathf.Pi * Mathf.Clamp((since - 0.07f) / 0.22f, 0f, 1f));
        }

        Transform2D pose = VictimPose(grip - _target, tumble, squash);

        // ---- Effects --------------------------------------------------------------------------------
        if (Crossed(Launch))
        {
            _launchFx.Fire(_socket, -way, 0.75f, 50f);
            Beat?.Invoke("launch");
        }

        if (Crossed(Punch))
        {
            _punchFx.Fire(_target, -way, 1f, 110f);
            Beat?.Invoke("punch");
        }

        if (Crossed(Tether))
        {
            Beat?.Invoke("tether");
        }

        if (Crossed(Dock))
        {
            _dockFx.Fire(_socket, way, 0.6f, 180f);
            Beat?.Invoke("dock");
        }

        if (_finish != null)
        {
            _finish.Frame(_clock - SmashTime, ref pose, Beat);
        }
        else if (Crossed(Smash))
        {
            _smashFx.Fire(_holding ? _hold : fist, (way + Vector2.Up).Normalized(), 1.5f, 80f);
            Beat?.Invoke("smash");
        }

        if (t >= Punch && _victim != null)
        {
            if (!Finishing && t >= Land + 0.29f) ReleaseVictim();
            else DrawVictim(pose);
        }

        if (!Finishing && Crossed(Land))
        {
            if (_victim != null)
            {
                Vector2 feet = _sprite.GetGlobalTransform().AffineInverse() * _victim.GlobalPosition;
                _dust.Position = feet;
                _dust.Restart();
                _dust.Emitting = true;
                _landFx.Fire(feet, Vector2.Up, 1.2f, 85f);
                _landed = 0f;
                _quake.Position = feet;
            }

            Beat?.Invoke("land");
        }

        // The ground answers: a flat ring of dust running out from under it.
        _quake.Visible = _landed is >= 0f and < 0.4f;
        if (_quake.Visible)
        {
            float grown = MoveCurve.Shape(_landed / 0.4f, Ease.Out);
            _quake.Scale = new Vector2(1f, 0.2f) * Mathf.Lerp(3f, 13f, grown);
            _quake.Modulate = new Color(0.9f, 0.85f, 0.78f, 0.6f * (1f - _landed / 0.4f));
            _landed += _delta;
        }

        foreach (ImpactFx impact in new[] { _launchFx, _punchFx, _dockFx, _smashFx, _landFx })
        {
            impact.Update(_delta);
        }

        // The rocket: fire out of the plug end of the arm, and smoke left hanging where it passed.
        bool burning = t >= Launch && t < Punch + 0.03f;
        _flame.Visible = burning;
        _flameCore.Visible = burning;
        if (burning)
        {
            float flicker = 0.85f + 0.3f * _random.Randf();
            float turn = (-way).Angle() - Mathf.Pi * 0.5f;
            _flame.Position = _plug;
            _flame.Rotation = turn;
            _flame.Scale = new Vector2(5f, 9f * flicker);
            _flame.Modulate = new Color(_palette.Mid, 0.95f);
            _flameCore.Position = _plug;
            _flameCore.Rotation = turn;
            _flameCore.Scale = new Vector2(2.8f, 5.5f * flicker);
            _flameCore.Modulate = _palette.Hot;
        }

        _one[0] = _plug - way * 150f;
        _smoke.EmissionPoints = _one;
        _smoke.Emitting = t >= Launch && t < Punch;

        // Lightning between the bare shoulder and the arm: catches, tightens, and is gone when the arm is home.
        _tie = t < Tether || t >= Dock ? 0f : Mathf.Clamp((t - Tether) / 0.05f, 0f, 1f);
        if (_back != null)
        {
            _bolts.Transform = _back.Transform.AffineInverse();
        }

        _bolts.QueueRedraw();

        DrawSwoosh();
    }

    /// <summary>Degrees the axe arm's upper bone is turned from its idle place.</summary>
    private static float Spin(float t)
    {
        if (t < SpinStart)
        {
            return AxeArm.At(t);
        }

        if (t < Smash)
        {
            float wound = (t - SpinStart) / (Smash - SpinStart);
            return Mathf.Lerp(SpinFrom, SpinToSmash, wound * wound);
        }

        // SpinToRest is three whole turns: the same as never having moved.
        return Mathf.Lerp(SpinToSmash, SpinToRest, MoveCurve.Shape((t - Smash) / 0.55f, Ease.Out));
    }

    // Card resolution can start a hurt/curl animation or a layout tween while the
    // target is airborne. A saved world transform would then restore the wrong local
    // position. Never let the game or a follow-up move sample our temporary pose.
    private void DrawVictim(Transform2D world)
    {
        if (_victim == null) return;
        if (!_victim.TopLevel && _victim.GetParent() is CanvasItem parent)
        {
            Transform2D basis = parent.GetGlobalTransform();
            if (Mathf.IsZeroApprox(basis.Determinant())) return;
            world = basis.AffineInverse() * world;
        }
        RenderingServer.CanvasItemSetTransform(_victim.GetCanvasItem(), world);
    }

    private void ReleaseVictim()
    {
        if (_victim is not { } victim) return;
        _victim = null;
        if (!GodotObject.IsInstanceValid(victim)) return;
        victim.TreeExiting -= ReleaseVictim;
        // Keep a confirmed KO beyond the rim until the death animation is removed.
        if (_finish?.Confirmed != true)
            RenderingServer.CanvasItemSetTransform(victim.GetCanvasItem(), victim.Transform);
    }

    private Transform2D VictimPose(Vector2 moved, float turns, float squash)
    {
        if (_victim == null || _time < Punch) return Transform2D.Identity;
        Transform2D home = _victim.GlobalTransform;

        Transform2D toScreen = _sprite.GetGlobalTransform();
        Vector2 shift = toScreen.BasisXform(moved);
        // It turns over the way it is thrown: top first.
        float thrown = Mathf.Sign(toScreen.BasisXform(_target - _hold).X);
        float angle = turns * Mathf.Tau * (thrown == 0f ? 1f : thrown);
        Transform2D pose = new Transform2D(angle, _victimGrip + shift) * new Transform2D(0f, -_victimGrip) * home;
        if (squash > 0f)
        {
            // Wider and shorter, about its feet.
            Vector2 feet = home.Origin + shift;
            Transform2D flat = new(new Vector2(1f + 0.26f * squash, 0f), new Vector2(0f, 1f - 0.34f * squash), Vector2.Zero);
            pose = new Transform2D(0f, feet) * flat * new Transform2D(0f, -feet) * pose;
        }

        return pose;
    }

    private void DrawSwoosh()
    {
        Vector2 shoulder = _puppet.Where(_axeArm);
        Vector2 reach = _puppet.Where(_axe) - shoulder;
        float blade = reach.Angle();
        float step = _hasBlade ? Mathf.Wrap(blade - _blade, -Mathf.Pi, Mathf.Pi) : 0f;
        // While the clock stands still the smear stays as it was.
        if (_delta > 0f || !_hasBlade)
        {
            _blade = blade;
            _hasBlade = true;
        }
        else
        {
            return;
        }

        float speed = _delta > 0f ? Mathf.Abs(step) / _delta : 0f;
        _swoosh.Visible = speed > 9f && _time > SpinStart;
        if (!_swoosh.Visible)
        {
            return;
        }

        // The last tenth of a second of the blade's path, never more than most of a circle.
        float sweep = Mathf.Clamp(step / _delta * 0.1f, -5.2f, 5.2f);
        float radius = reach.Length() + 420f;
        for (int i = 0; i < ArcPoints; i++)
        {
            _arc[i] = shoulder + Vector2.Right.Rotated(blade - sweep * i / (ArcPoints - 1)) * radius;
        }

        _swoosh.Points = _arc;
        _swoosh.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp((speed - 9f) / 14f, 0f, 1f));
    }

    private void DrawBolts()
    {
        if (!Playing || _tie <= 0f)
        {
            return;
        }

        // The same seed for a few frames: a bolt holds still for a moment instead of boiling.
        int step = (int)(_clock * 20f);
        float length = (_plug - _socket).Length();
        bool pulling = _time >= Reel;
        for (int bolt = 0; bolt < 3; bolt++)
        {
            _random.Seed = (ulong)(step * 7919 + bolt * 131 + 1);
            int segments = Mathf.Clamp((int)(length / 420f), 6, 20);
            Vector2 side = (_plug - _socket).Orthogonal().Normalized();
            // Slack when it catches, taut when it pulls.
            float wobble = Mathf.Clamp(length * 0.07f, 50f, 330f) * (pulling ? 0.55f : 1f);
            Vector2[] points = new Vector2[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float along = i / (float)segments;
                points[i] = _socket.Lerp(_plug, along) + side * (_random.RandfRange(-1f, 1f) * wobble * Mathf.Sin(along * Mathf.Pi));
            }

            _bolts.DrawPolyline(points, new Color(BoltOuter, 0.3f * _tie), 105f, true);
            _bolts.DrawPolyline(points, new Color(BoltMid, 0.62f * _tie), 46f, true);
            _bolts.DrawPolyline(points, new Color(1f, 1f, 1f, 0.92f * _tie), 18f, true);
        }

        // Forks jumping off the bare shoulder, and a glow at both ends.
        _random.Seed = (ulong)(step * 7919 + 9001);
        float toward = (_plug - _socket).Angle();
        for (int fork = 0; fork < 6; fork++)
        {
            float angle = toward + _random.RandfRange(-1.5f, 1.5f);
            Vector2 start = _socket + Vector2.Right.Rotated(_random.Randf() * Mathf.Tau) * _random.RandfRange(0f, 130f);
            Vector2 end = start + Vector2.Right.Rotated(angle) * _random.RandfRange(200f, 800f);
            Vector2 across = (end - start).Orthogonal().Normalized();
            Vector2[] points =
            [
                start,
                start.Lerp(end, 0.35f) + across * _random.RandfRange(-90f, 90f),
                start.Lerp(end, 0.7f) + across * _random.RandfRange(-90f, 90f),
                end
            ];
            _bolts.DrawPolyline(points, new Color(BoltMid, 0.55f * _tie), 40f, true);
            _bolts.DrawPolyline(points, new Color(1f, 1f, 1f, 0.9f * _tie), 16f, true);
        }

        _bolts.DrawCircle(_socket, 330f, new Color(BoltOuter, 0.2f * _tie));
        _bolts.DrawCircle(_socket, 110f, new Color(1f, 1f, 1f, 0.5f * _tie));
        _bolts.DrawCircle(_plug, 260f, new Color(BoltOuter, 0.18f * _tie));
    }

    /// <summary>The first few frames of the sprite's life: the effects are drawn once, all but invisible, so
    /// that nothing is built in the middle of the first punch.</summary>
    private void WarmUp()
    {
        if (_warm <= 0)
        {
            return;
        }

        _warm--;
        _fx.Visible = _warm > 0;
        _fx.Modulate = new Color(1f, 1f, 1f, 0.01f);
    }

    private bool Crossed(float moment) => _last < moment && _time >= moment;
}
