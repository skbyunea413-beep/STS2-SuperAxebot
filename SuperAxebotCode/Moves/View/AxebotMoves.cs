using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// The moves an Axebot sprite can play beyond the animations its rig came with. One of these is hung on a
/// sprite when it is made (<see cref="Attach"/>); a card then finds it again from the sprite (<see cref="Of"/>)
/// and plays a move by name.
///
/// A move here is body, grate and effects together, all on the game's own untouched rig: nothing is added to
/// the Spine files. This class uses the engine only, never the game's classes, so the same files run in the
/// game and in tools/workshop_preview, which films a move without starting the game.
/// </summary>
public sealed class AxebotMoves
{
    private static readonly StringName GetSkeleton = "get_skeleton";
    private static readonly Dictionary<ulong, AxebotMoves> Known = [];

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly MoveArt _art;
    private AxebotFaceoff? _intro;
    private IdleDuet? _duet;
    private readonly FurnaceHatch _hatch;
    private ulong _lastPoseFrame = ulong.MaxValue;

    /// <summary>Playback speed multiplier applied to active moves (1.0 in Normal, 1.5 in Fast, higher when catching up).</summary>
    public float SpeedScale { get; set; } = 1f;

    /// <summary>Accumulated process delta time (already scaled by <see cref="Engine.TimeScale"/>) across Spine updates.</summary>
    public float Elapsed { get; private set; }

    private readonly IAxebotMove[] _all;

    /// <summary>The moves that are one at a time: starting one cuts the others short. (The barrier is not one
    /// of them: it stands while they play.)</summary>
    private readonly IAxebotMove[] _acts;

    /// <summary>대분화: the furnace emptied at the enemy through the belly grate.</summary>
    public GreatEruption GreatEruption { get; }

    /// <summary>대 분 화! (the Ancient 대분화): one beam as thick as the Axebot is tall, through every enemy
    /// at once, all of them blown back along it.</summary>
    public GrandEruption GrandEruption { get; }

    /// <summary>로켓 펀치: an arm fired at the enemy, reeled in on lightning with the enemy on the end of it,
    /// and the other arm's windmill to send the enemy home.</summary>
    public RocketPunch RocketPunch { get; }

    /// <summary>드릴 돌파: a drill bigger than the Axebot, grown on its arm and driven clean through the enemy,
    /// which goes up in a blast behind it.</summary>
    public DrillBreak DrillBreak { get; }

    /// <summary>동료 난타: the companion boxed to pieces, every part knocked off it flying at an enemy.</summary>
    public BuddyBarrage BuddyBarrage { get; }

    /// <summary>동료 흡입: the companion drawn into the furnace through the belly grate, part by part, and the
    /// belly rubbed after.</summary>
    public BuddyGulp BuddyGulp { get; }

    /// <summary>동료 희생포: the companion drawn into the furnace whole and fired out of it again as the
    /// shell, through every enemy, to go up at the far end.</summary>
    public SacrificeCannon SacrificeCannon { get; }

    /// <summary>메가톤 타격: the hammer grows to several times the Axebot's size and comes down on one
    /// enemy on its end.</summary>
    public MegatonStrike MegatonStrike { get; }

    /// <summary>황금 망치 타격: a golden rocket hammer bigger than the Axebot, brought down on its rockets
    /// on the whole row of enemies.</summary>
    public GoldenHammerBlow GoldenHammerStrike { get; }
    public RoadRollerFinish Roller { get; }

    /// <summary>변신 돌진: the Axebot comes apart, falls together as a badly built truck, charges, and breaks up
    /// on the enemy; its parts come home one by one.</summary>
    public TruckRush TruckRush { get; }

    /// <summary>철벽 돌격: kick the companion at an enemy, then roll back into formation.</summary>
    public ArmoredChargeMove ArmoredCharge { get; }

    /// <summary>싱크로 킥: the Axebot and its companion leap as one, a close-up of the pair covers the fight
    /// for a moment, and they come down on the enemy feet first, side by side.</summary>
    public SynchroKick SynchroKick { get; }

    /// <summary>Taking a boss's disc into the furnace, for the "weapon get" show.</summary>
    public DiscIntake DiscIntake { get; }

    /// <summary>The small thing done for 리미터 해제 (steam out of the head, the body red hot) and for 동료 폭파
    /// (the companion goes up): see <see cref="PlayFlourish"/>.</summary>
    public QuickFlourish Flourish { get; }

    /// <summary>고철 주머니: the belly grate open, both arms going round, scrap dug out of the furnace and
    /// flung at the enemy piece after piece.</summary>
    public ScrapPouch ScrapPouch { get; }
    public FinalOutputRush FinalOutput { get; }

    /// <summary>초합금 장갑: seven gems circle the Axebot and go into it, their light bursts out as from a
    /// prism, and it stands in a blaze, gold all over for a moment.</summary>
    public AlloyAwakening AlloyAwakening { get; }

    /// <summary>배리어: a wall of light in front of the Axebot, which stays up until it is broken or lowered
    /// (<see cref="Barrier.Raise"/>, <see cref="Barrier.Hit"/>, <see cref="Barrier.Break"/>,
    /// <see cref="Barrier.Lower"/>).</summary>
    public Barrier Barrier { get; }

    /// <summary>블랙홀 형상: not a move but how the Axebot stands while the form is on (a black hole for a
    /// head, two great arms of fire and dust). Stays through other moves (<see cref="BlackHoleLook.Enter"/>,
    /// <see cref="BlackHoleLook.Leave"/>).</summary>
    public BlackHoleLook BlackHoleLook { get; }

    private AxebotMoves(Node2D sprite, GodotObject skeleton, Texture2D? hatchDoor, ShaderMaterial? bodyPaint)
    {
        _sprite = sprite;
        MoveArt art = new();
        _art = art;
        _puppet = new BonePuppet(skeleton);
        _hatch = new FurnaceHatch(sprite, skeleton, hatchDoor, bodyPaint, art);
        GreatEruption = new GreatEruption(sprite, _puppet, _hatch, art);
        GrandEruption = new GrandEruption(sprite, _puppet, _hatch, art);
        RocketPunch = new RocketPunch(sprite, _puppet, art);
        Barrier = new Barrier(sprite, _puppet, art);
        DrillBreak = new DrillBreak(sprite, skeleton, _puppet, art);
        BuddyBarrage = new BuddyBarrage(sprite, _puppet, art);
        TruckRush = new TruckRush(sprite, skeleton, _puppet, art);
        BuddyGulp = new BuddyGulp(sprite, _puppet, _hatch, art);
        SacrificeCannon = new SacrificeCannon(sprite, _puppet, _hatch);
        MegatonStrike = new MegatonStrike(sprite, _puppet);
        GoldenHammerStrike = new GoldenHammerBlow(sprite, skeleton, _puppet, art);
        Roller = new RoadRollerFinish(sprite, _puppet);
        ArmoredCharge = new ArmoredChargeMove(sprite, _puppet);
        SynchroKick = new SynchroKick(sprite, skeleton, _puppet, art);
        DiscIntake = new DiscIntake(sprite, _puppet, _hatch, art);
        Flourish = new QuickFlourish(sprite, _puppet, art);
        AlloyAwakening = new AlloyAwakening(sprite, _puppet);
        FinalOutput = new FinalOutputRush(sprite, _puppet, art);
        ScrapPouch = new ScrapPouch(sprite, _puppet, _hatch, art);
        BlackHoleLook = new BlackHoleLook(sprite, skeleton, _puppet, _hatch);
        _acts = [Roller, GreatEruption, GrandEruption, RocketPunch, DrillBreak, BuddyBarrage, TruckRush, BuddyGulp, SacrificeCannon, MegatonStrike, GoldenHammerStrike, ArmoredCharge, SynchroKick, DiscIntake, AlloyAwakening, ScrapPouch, FinalOutput, Flourish];
        _all = [Roller, GreatEruption, GrandEruption, RocketPunch, DrillBreak, BuddyBarrage, TruckRush, BuddyGulp, SacrificeCannon, MegatonStrike, GoldenHammerStrike, ArmoredCharge, SynchroKick, DiscIntake, AlloyAwakening, ScrapPouch, FinalOutput, Flourish, Barrier, BlackHoleLook];

        // "before": the animation has posed the bones and the runtime has not yet worked out where everything
        // ends up, the moment to move a bone by hand. "changed": final positions are known, effects go there.
        sprite.Connect("before_world_transforms_change", Callable.From((GodotObject _) => Pose()));
        sprite.Connect("world_transforms_changed", Callable.From((GodotObject _) => Draw()));
    }

    /// <summary>Gives a SpineSprite showing the Axebot its moves. Null without the Spine add-on.</summary>
    /// <param name="hatchDoor">The belly grate's picture (images/moves/hatch_door.png).</param>
    /// <param name="bodyPaint">The body's paint, from <c>AxebotPainter.BodyMaterial</c>.</param>
    public static AxebotMoves? Attach(Node2D sprite, Texture2D? hatchDoor, ShaderMaterial? bodyPaint)
    {
        if (!sprite.HasMethod(GetSkeleton) || sprite.Call(GetSkeleton).AsGodotObject() is not { } skeleton)
        {
            return null;
        }

        AxebotMoves moves = new(sprite, skeleton, hatchDoor, bodyPaint);
        ulong id = sprite.GetInstanceId();
        Known[id] = moves;
        sprite.TreeExited += () =>
        {
            moves.ArmoredCharge.Stop();
            moves.CancelDuet();
            Known.Remove(id);
        };
        return moves;
    }

    /// <summary>The moves hung on this sprite earlier, if any.</summary>
    public static AxebotMoves? Of(Node2D sprite) => Known.GetValueOrDefault(sprite.GetInstanceId());

    /// <summary>The colour of everything that comes out of the furnace: the glow chosen on the paint page.</summary>
    public void SetGlow(Color glow)
    {
        FurnacePalette palette = FurnacePalette.From(glow);
        foreach (IAxebotMove move in _all)
        {
            move.SetColours(palette);
        }
    }

    /// <summary>Plays 대분화, cutting short any move still running.</summary>
    /// <param name="target">What to hit, in screen (canvas) coordinates; null throws it straight ahead.</param>
    /// <param name="brews">What comes out: the brews of the discs in the furnace, oldest first, all of them
    /// together; none (or null) is plain molten metal.</param>
    /// <param name="sweepTo">If given, the gush is swept from the target along to here while it lasts.</param>
    /// <param name="again">True for another eruption straight after one: see <see cref="View.GreatEruption.Start"/>.</param>
    public void PlayGreatEruption(Vector2? target, IReadOnlyList<EruptionBrew>? brews = null, Vector2? sweepTo = null,
        bool again = false)
    {
        if (again && GreatEruption.Playing)
        {
            GreatEruption.Start(target, brews, sweepTo, again: true);
            return;
        }

        StopAll();
        GreatEruption.Start(target, brews, sweepTo);
    }

    /// <summary>Plays 대 분 화!, cutting short any move still running.</summary>
    /// <param name="targets">The middles of the enemies, in screen (canvas) coordinates.</param>
    /// <param name="victims">The enemies' bodies: blown back while the beam lasts, then put back.</param>
    /// <param name="again">True for another straight after one: see <see cref="View.GrandEruption.Start"/>.</param>
    public void PlayGrandEruption(IReadOnlyList<Vector2>? targets, IReadOnlyList<Node2D?>? victims = null, bool again = false)
    {
        if (!again || !GrandEruption.Playing)
        {
            StopAll();
        }

        GrandEruption.Start(targets, victims);
    }

    /// <summary>Plays 로켓 펀치, cutting short any move still running.</summary>
    /// <param name="target">Where on the enemy the fist lands, in screen (canvas) coordinates.</param>
    /// <param name="victim">The enemy's body, dragged in and knocked back, then put back where it was.</param>
    public void PlayRocketPunch(Vector2? target, Node2D? victim)
    {
        StopAll();
        RocketPunch.Start(target, victim);
    }

    /// <summary>Plays 드릴 돌파, cutting short any move still running.</summary>
    /// <param name="target">The middle of the enemy, in screen (canvas) coordinates.</param>
    /// <param name="victim">The enemy's body: turned into a black shape and shaken, then put back as it was.</param>
    public void PlayDrillBreak(Vector2? target, Node2D? victim)
    {
        StopAll();
        DrillBreak.Start(target, victim);
    }

    /// <summary>Plays 동료 난타, cutting short any move still running. See <see cref="View.BuddyBarrage.Start"/>
    /// for what each thing is.</summary>
    public void PlayBuddyBarrage(Node2D buddy, IReadOnlyList<Vector2> targets, IReadOnlyList<Node2D?>? victims = null,
        IReadOnlyList<int>? plan = null, Node? layer = null, Vector2? centre = null, string[][]? groups = null)
    {
        StopAll();
        BuddyBarrage.Start(buddy, targets, victims, plan, layer, centre, groups);
    }

    /// <summary>Plays 변신 돌진, cutting short any move still running.</summary>
    /// <param name="target">The middle of the enemy, in screen (canvas) coordinates.</param>
    /// <param name="victim">The enemy's body: knocked by the blow, then put back where it was.</param>
    public void PlayTruckRush(Vector2? target, Node2D? victim)
    {
        StopAll();
        TruckRush.Start(target, victim);
    }

    /// <summary>Plays 동료 흡입, cutting short any move still running. See <see cref="View.BuddyGulp.Start"/>
    /// for what each thing is.</summary>
    public void PlayBuddyGulp(Node2D buddy, Node? layer = null, string[][]? groups = null)
    {
        StopAll();
        BuddyGulp.Start(buddy, layer, groups);
    }

    /// <summary>Plays 동료 희생포, cutting short any move still running. See
    /// <see cref="View.SacrificeCannon.Start"/> for what each thing is.</summary>
    public void PlaySacrificeCannon(Node2D buddy, IReadOnlyList<Vector2>? targets = null, IReadOnlyList<Node2D?>? victims = null,
        Node? layer = null)
    {
        StopAll();
        SacrificeCannon.Start(buddy, targets, victims, layer);
    }

    /// <summary>Plays 메가톤 타격, cutting short any move still running. See
    /// <see cref="View.MegatonStrike.Start"/> for what each thing is.</summary>
    public void PlayMegatonStrike(Vector2? target, Node2D? victim = null, IReadOnlyList<Node2D?>? others = null, Node? layer = null)
    {
        StopAll();
        MegatonStrike.Start(target, victim, others, layer);
    }

    /// <summary>Plays 황금 망치 타격, cutting short any move still running. See
    /// <see cref="View.GoldenHammerBlow.Start"/> for what each thing is.</summary>
    public void PlayGoldenHammerStrike(IReadOnlyList<Vector2>? targets = null, IReadOnlyList<Node2D?>? victims = null, Node? layer = null)
    {
        StopAll();
        GoldenHammerStrike.Start(targets, victims, layer);
    }

    public void PlayRoller(Texture2D picture, Vector2[] targets, Node layer)
    {
        StopAll();
        Roller.Start(picture, targets, layer);
    }

    public void PlayArmoredCharge(Node2D buddy, Vector2 target, Node? layer = null)
    {
        StopAll();
        ArmoredCharge.Start(buddy, target, layer);
    }

    /// <summary>Plays 싱크로 킥, cutting short any move still running. See <see cref="View.SynchroKick.Start"/>
    /// for what each thing is.</summary>
    public void PlaySynchroKick(Vector2? target, Node2D? victim, Node2D? buddy = null, Node? layer = null, bool finish = false)
    {
        StopAll();
        SynchroKick.Start(target, victim, buddy, layer, finish);
    }

    /// <summary>Plays 초합금 장갑's power-up, cutting short any move still running.</summary>
    public void PlayAlloyAwakening()
    {
        StopAll();
        AlloyAwakening.Start();
    }

    /// <summary>The opening stance never queues ahead of a card. An attack can cut it short.</summary>
    public void PlayFaceoff(float speed = 1f)
    {
        if (!Busy && _intro == null)
        {
            _intro = new AxebotFaceoff(_sprite, _puppet, speed, _art);
        }
    }

    private void EndFaceoff()
    {
        if (_intro == null) return;
        _intro.Stop();
        _intro = null;
    }

    public void PlayFinalOutput(Vector2 target, int count)
    {
        StopAll();
        FinalOutput.Start(target, count);
    }

    /// <summary>Plays 고철 주머니, cutting short any move still running. See <see cref="View.ScrapPouch.Start"/>
    /// for what each thing is.</summary>
    public void PlayScrapPouch(Vector2? target, int count, Node? layer = null)
    {
        StopAll();
        ScrapPouch.Start(target, count, layer);
    }

    /// <summary>Plays 블랙홀 타격 with the hands of 블랙홀 형상, cutting short any move still running. See
    /// <see cref="View.BlackHoleLook.Strike"/> for what each thing is.</summary>
    public void PlayBlackHoleStrike(IReadOnlyList<Vector2> targets, IReadOnlyList<Node2D?>? victims = null, Node? layer = null)
    {
        StopAll();
        BlackHoleLook.Strike(targets, victims, layer);
    }

    /// <summary>Plays 감마선 대분화 with the hands of 블랙홀 형상, cutting short any other move still running
    /// (not a beam of its own that is still out: that is kept out longer). See
    /// <see cref="View.BlackHoleLook.Gamma"/>.</summary>
    /// <returns>False if there is nothing to wait for.</returns>
    public bool PlayGammaRay(IReadOnlyList<Vector2> targets, IReadOnlyList<Node2D?>? victims = null, Node? layer = null)
    {
        StopAll();
        return BlackHoleLook.Gamma(targets, victims, layer);
    }

    /// <summary>Plays 초신성 수비's light over the Axebot. Cuts nothing short and holds nothing up. See
    /// <see cref="View.BlackHoleLook.Guard"/>.</summary>
    public void PlaySupernovaGuard() => BlackHoleLook.Guard();

    /// <summary>Plays the burst of 초신성 수비's reflection out of the middle of the body. Cuts nothing short
    /// and holds nothing up. See <see cref="View.BlackHoleLook.Reflect"/>.</summary>
    public void PlaySupernovaReflect() => BlackHoleLook.Reflect();

    /// <summary>Whether a move is playing now (the barrier and the black hole's look are not moves).</summary>
    public bool Busy => _acts.Any(move => move.Playing);

    /// <summary>Plays a card's small flourish, unless a real move is still running: that is not cut short for
    /// this. See <see cref="QuickFlourish.Start"/> for what each thing is.</summary>
    public void PlayFlourish(QuickFlourish.Kind kind, Vector2? where = null, Node? layer = null)
    {
        if (_acts.Any(move => move.Playing && move != Flourish))
        {
            return;
        }

        CancelDuet();
        EndFaceoff();
        Flourish.Start(kind, where, layer);
    }

    /// <summary>Cuts short whatever move is playing. The barrier, if it is up, stays up.</summary>
    public void StopAll()
    {
        CancelDuet();
        EndFaceoff();
        foreach (IAxebotMove move in _acts)
        {
            move.Stop();
        }

        SpeedScale = 1f;
    }

    internal void InviteDuet(Node2D buddy, Func<bool> sameTurn, Func<bool> free, float delay = 2.5f)
    {
        CancelDuet();
        if (buddy.HasMethod(GetSkeleton) && buddy.HasMethod("get_animation_state"))
            _duet = new IdleDuet(_sprite, _puppet, buddy, sameTurn, free, delay);
    }

    internal void CancelDuet()
    {
        _duet?.Stop();
        _duet = null;
    }

    private void Pose()
    {
        ulong frame = Engine.GetProcessFrames();
        float rawDelta = frame == _lastPoseFrame ? 0f : (float)_sprite.GetProcessDeltaTime();
        _lastPoseFrame = frame;
        Elapsed += rawDelta;
        if (_duet != null && !_duet.Tick(rawDelta, _intro != null || Busy || Barrier.Playing || BlackHoleLook.Playing))
            CancelDuet();
        if (_intro != null && !_intro.Pose(rawDelta)) EndFaceoff();

        float speed = Mathf.Max(SpeedScale, 0.1f);
        float scaledDelta = rawDelta * speed;
        foreach (IAxebotMove move in _acts)
        {
            move.Pose(scaledDelta);
        }

        Barrier.Pose(rawDelta * Mathf.Min(speed, 2f));
        BlackHoleLook.Pose(scaledDelta);

        if (!Busy && SpeedScale > 2f)
        {
            SpeedScale = 1f;
        }

        _puppet.Push();
        _hatch.Push();
    }

    private void Draw()
    {
        foreach (IAxebotMove move in _all)
        {
            move.Draw();
        }

        _puppet.PushCarried();
    }
}
