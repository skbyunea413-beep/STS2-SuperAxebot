using Godot;
using SuperAxebot.SuperAxebotCode.Moves.View;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Shop.View;

/// <summary>
/// The Axebot that keeps shop: sat where the merchant sits, in the merchant's own robe and hood, as if nobody
/// would notice, and rattling. The robe is the game's merchant's own (its arms, legs and hood are hidden), and
/// the Axebot is the game's own rig, sat down from code (<see cref="BonePuppet"/>) in two copies: one whole
/// behind the robe, and one in front of it that shows only what sticks out of a robe: the legs, the axe arm
/// and the head.
///
/// The hood is worn as a hood is, the head out of its opening, and the merchant's mask lies on the floor
/// beside it (the user, 2026-12-08: "머리를 내놓고 후드를 제대로 쓴 모습으로 ... 가면은 바닥에 두고"). The
/// merchant's hood and mask are one picture, so three were cut out of it (art/tools/make_keeper_hood.py):
/// the hood's dark inside, which goes behind the head; its cloth with a hole where the opening is, which
/// goes in front of the head; and the mask. The two of the hood ride the head's bone.
/// </summary>
public sealed class RobedAxebot
{
    /// <summary>How many units of the merchant room one rig unit of the Axebot is, beside a merchant drawn at
    /// the size the game's room draws it.</summary>
    public const float Size = 0.15f;

    /// <summary>The size the game's room draws the merchant at.</summary>
    private const float MerchantSize = 0.470095f;

    /// <summary>The spot on the ground under the merchant, in the merchant sprite's own space (y down).</summary>
    private static readonly Vector2 SeatAt = new(2690f, 1525f);

    /// <summary>The merchant's own arms and legs, and their outlines (the skin shown under the pointer).
    /// The names are the rig's of game 0.111; 0.114 exported it again with spaces for the underscores
    /// ("l_leg" became "l leg"), so each is looked for both ways (<see cref="Slot"/>).</summary>
    private static readonly string[] MerchantLimbs =
    [
        "l_leg", "r_leg", "r_foot", "left_arm", "left_hand_1", "right_arm",
        "l_leg_s", "r_leg_s", "r_foot_s", "left arm s", "left hand 1 s", "right_arm_s",
        // The hood too: the Axebot wears pictures of its own cut from it.
        "head", "head s", "head_highlight"
    ];

    /// <summary>What of the Axebot is in front of the robe: both legs, and the arm with the axe.</summary>
    private static readonly string[] OutOfTheRobe =
    [
        "bottom leg", "toe 4", "toe 3", "toe 2", "toe 1", "bottom foot",
        "leg joint", "top leg", "toe 5", "toe 6", "toe 7", "toe 8", "top foot", "toe 6 top layer",
        "arm 2", "top arm 1", "axe", "head", "head grates"
    ];

    /// <summary>How much of its own size the robe is worn at.</summary>
    private static readonly Vector2 RobeSize = new(1.4f, 1f);

    // The hood's pictures on the Axebot, by where they go on the idle loop's first frame in the rig's own
    // space (the rig faces left, as the hood does; y is down). From then on they ride the head's bone.

    /// <summary>Rig units per pixel of the hood's pictures.</summary>
    private const float HoodSize = 3.7f;

    /// <summary>Where the middle of the hood's pictures goes.</summary>
    private static readonly Vector2 HoodAt = new(210f, -2150f);

    /// <summary>How far the hood is turned, in degrees clockwise.</summary>
    private const float HoodTurn = 0f;

    /// <summary>Where the mask lies, from the seat, in the room's units at the merchant's usual size.</summary>
    private static readonly Vector2 MaskAt = new(218f, -12f);

    /// <summary>Room units per pixel of the mask's picture: the size the merchant wore it at.</summary>
    private const float MaskSize = 0.47f;

    private const float RattleFor = 0.55f;

    /// <summary>One copy of the Axebot and the handles of the bones it is sat down by.</summary>
    private sealed class Copy
    {
        public readonly BonePuppet Puppet;
        public readonly int Cog, Body, Head, LegR, LegL, ArmR, ForearmR, ArmL, ForearmL;

        public Copy(AxebotRig rig)
        {
            Puppet = new BonePuppet(rig.Node.Call("get_skeleton").AsGodotObject()!);
            Cog = Puppet.Bone("cog");
            Body = Puppet.Bone("body");
            Head = Puppet.Bone("head");
            LegR = Puppet.Bone("leg_ik_r");
            LegL = Puppet.Bone("leg_l_ik");
            ArmR = Puppet.Bone("arm_upper_r");
            ForearmR = Puppet.Bone("arm_lower_r");
            ArmL = Puppet.Bone("arm_upper_l");
            ForearmL = Puppet.Bone("arm_lower_l");
        }
    }

    /// <summary>Behind the merchant's robe: the whole Axebot.</summary>
    public Node2D Behind { get; } = new() { Name = "RobedAxebotBehind" };

    /// <summary>In front of the robe: the legs and the axe arm.</summary>
    public Node2D Front { get; } = new() { Name = "RobedAxebotFront" };

    private readonly GodotObject?[] _hidden;
    private readonly BonePuppet _robe;
    private readonly int _robeRoot;
    private readonly Sprite2D?[] _hood = [null, null];
    private Sprite2D? _hoodOutline;
    private readonly GodotObject _merchant;
    private GodotObject? _headBone;
    private Node2D? _wearer;
    private readonly ulong _began = Time.GetTicksMsec();
    private float _rattleAt = -10f;
    private float _nextRattle = 2.5f;

    /// <param name="merchant">The game's merchant: a Spine sprite, already in the room.</param>
    /// <param name="behind">An Axebot to sit behind the robe.</param>
    /// <param name="front">Another, for what is in front of it.</param>
    /// <param name="hoodBack">The hood's inside (images/shop/keeper_hood_back.png); none, and it goes bareheaded.</param>
    /// <param name="hoodFront">The hood's cloth (keeper_hood_front.png), the same size.</param>
    /// <param name="mask">The mask laid on the floor (keeper_mask.png).</param>
    /// <param name="hoodOutline">The hood's outline under the pointer (keeper_hood_outline.png), the hood's size.</param>
    public RobedAxebot(Node2D merchant, AxebotRig behind, AxebotRig front, Texture2D? hoodBack = null, Texture2D? hoodFront = null,
        Texture2D? mask = null, Texture2D? hoodOutline = null)
    {
        GodotObject skeleton = merchant.Call("get_skeleton").AsGodotObject()!;
        _merchant = skeleton;
        _hidden = Slots(skeleton, MerchantLimbs);
        _robe = new BonePuppet(skeleton);
        _robeRoot = _robe.Bone("bone");
        merchant.Connect("before_world_transforms_change", Callable.From((GodotObject _) => Drape()));

        // Both copies on the merchant's seat, and as much larger or smaller as the merchant is drawn.
        float size = Size * Mathf.Abs(merchant.Scale.Y) / MerchantSize;
        Vector2 seat = merchant.Transform * SeatAt;
        front.ShowOnlySlots(OutOfTheRobe);
        foreach ((Node2D holder, AxebotRig rig) in new[] { (Behind, behind), (Front, front) })
        {
            holder.Position = seat;
            rig.Node.Scale = Vector2.One * size;
            holder.AddChild(rig.Node);
            Copy copy = new(rig);
            rig.Node.Connect("before_world_transforms_change", Callable.From((GodotObject _) => Sit(copy)));
        }

        Node parent = merchant.GetParent();
        parent.AddChild(Behind);
        parent.MoveChild(Behind, merchant.GetIndex());
        parent.AddChild(Front);
        parent.MoveChild(Front, merchant.GetIndex() + 1);

        // The mask, put down on the rug beside it: over the robe, under everything of the Axebot in front.
        float unit = Mathf.Abs(merchant.Scale.Y) / MerchantSize;
        if (mask != null)
        {
            Sprite2D lying = new() { Name = "RobedAxebotMask", Texture = mask, Position = seat + MaskAt * unit, Scale = Vector2.One * MaskSize * unit };
            parent.AddChild(lying);
            parent.MoveChild(lying, Front.GetIndex());
        }

        // The hood: its inside behind the Axebot in front, its cloth before it, so that the head is in it.
        (Texture2D? Picture, string Name, int Before)[] hood = [(hoodBack, "RobedAxebotHoodBack", 0), (hoodFront, "RobedAxebotHoodFront", 1)];
        for (int i = 0; i < hood.Length; i++)
        {
            if (hood[i].Picture is not { } picture)
            {
                continue;
            }

            // See-through until it has been put on the head (the first pose).
            Sprite2D piece = new() { Name = hood[i].Name, Texture = picture, Modulate = new Color(1f, 1f, 1f, 0f) };
            parent.AddChild(piece);
            parent.MoveChild(piece, Front.GetIndex() + hood[i].Before);
            _hood[i] = piece;
        }

        // Its outline goes behind the robe, as the robe's own does: the two are outlined as one.
        if (hoodOutline != null && _hood[0] != null)
        {
            _hoodOutline = new Sprite2D { Name = "RobedAxebotHoodOutline", Texture = hoodOutline, Visible = false };
            parent.AddChild(_hoodOutline);
            parent.MoveChild(_hoodOutline, merchant.GetIndex());
        }

        _headBone = front.Node.Call("get_skeleton").AsGodotObject()?.Call("find_bone", "head").AsGodotObject();
        _wearer = front.Node;
        if (KeeperSleeve.Dress(front.Node))
            front.ShowOnlySlots(OutOfTheRobe.Except(["arm 2", "top arm 1"]).ToArray());
        front.Node.Connect("world_transforms_changed", Callable.From((GodotObject _) => WearHood()));
    }

    /// <summary>A slot of the merchant by its name, whichever way this game's rig spells it.</summary>
    private static GodotObject? Slot(GodotObject skeleton, string name) =>
        skeleton.Call("find_slot", name).AsGodotObject()
        ?? skeleton.Call("find_slot", name.Replace('_', ' ')).AsGodotObject()
        ?? skeleton.Call("find_slot", name.Replace(' ', '_')).AsGodotObject();

    private static GodotObject?[] Slots(GodotObject skeleton, string[] names)
    {
        GodotObject?[] slots = names.Select(name => Slot(skeleton, name)).ToArray();
        string[] missing = names.Where((_, i) => slots[i] == null).ToArray();
        if (missing.Length > 0)
        {
            // Said aloud: a piece that is not found stays in sight, and the merchant shows through.
            GD.PushWarning($"[SuperAxebot] The merchant's rig has no slot named {string.Join(", ", missing)}; has the game changed it?");
        }

        return slots;
    }

    /// <summary>Every frame, once the Axebot in front is posed: the hood's pictures go where its head is.</summary>
    private void WearHood()
    {
        if (_headBone == null || _wearer == null)
        {
            return;
        }

        // Where the head's bone is now, as the Spine add-on's own helper nodes have it (HeadMount.Rest is that
        // on the idle loop's first frame): turned the bone's way, as large as the bone is.
        Vector2 along = new(_headBone.Call("get_a").AsSingle(), _headBone.Call("get_c").AsSingle());
        Vector2 across = new(_headBone.Call("get_b").AsSingle(), _headBone.Call("get_d").AsSingle());
        if (along.LengthSquared() < 1e-6f || across.LengthSquared() < 1e-6f)
        {
            return;
        }

        Transform2D bone = new(along.Angle(), new Vector2(along.Length(), across.Length()), 0f,
            new Vector2(_headBone.Call("get_world_x").AsSingle(), _headBone.Call("get_world_y").AsSingle()));
        Transform2D worn = new(Mathf.DegToRad(HoodTurn), Vector2.One * HoodSize, 0f, HoodAt);
        Transform2D place = Front.Transform * _wearer.Transform * bone * HeadMount.Rest.AffineInverse() * worn;
        foreach (Sprite2D? piece in _hood)
        {
            if (piece != null)
            {
                piece.Transform = place;
                piece.Modulate = Colors.White;
            }
        }

        if (_hoodOutline != null)
        {
            // Outlined when the merchant is: the game puts the merchant in its "outline" skin under the pointer.
            _hoodOutline.Transform = place;
            _hoodOutline.Visible = _merchant.Call("get_skin").AsGodotObject()?.Call("get_name").AsString() == "outline";
        }
    }

    /// <summary>*Rattle*: the Axebot shakes in its robe, as it does when it has something to say.</summary>
    public void Rattle() => _rattleAt = Now;

    private float Now => (Time.GetTicksMsec() - _began) / 1000f;

    /// <summary>How hard it is rattling now, 1 to 0, and which way: a quick shake dying away.</summary>
    private float Shake(float t)
    {
        if (t >= _nextRattle)
        {
            // Now and then by itself.
            _rattleAt = t;
            _nextRattle = t + (float)GD.RandRange(3.5, 7.5);
        }

        float since = t - _rattleAt;
        if (since < 0f || since > RattleFor)
        {
            return 0f;
        }

        float left = 1f - since / RattleFor;
        return Mathf.Sin(since * Mathf.Tau * 17f) * left * left;
    }

    private void Sit(Copy copy)
    {
        float t = Now;
        float shake = Shake(t);
        float breath = Mathf.Sin(t * Mathf.Tau / 4.4f);
        BonePuppet puppet = copy.Puppet;

        // Sat: the body down on the ground, the legs out in front, the arms let down into the lap.
        puppet.Set(copy.Cog, BonePuppet.Channel.X, 40f + 16f * shake);
        puppet.Set(copy.Cog, BonePuppet.Channel.Y, -880f + 12f * breath + 14f * Mathf.Abs(shake));
        puppet.Set(copy.Body, BonePuppet.Channel.Rotation, -3f + 1.2f * breath + 2.2f * shake);
        puppet.Set(copy.Head, BonePuppet.Channel.Rotation, 3f - 5f * shake);
        Leg(puppet, copy.LegR, -950f, 330f, -80f);
        Leg(puppet, copy.LegL, -850f, 300f, -80f);
        puppet.Set(copy.ArmR, BonePuppet.Channel.Rotation, 60f - 1.5f * breath + 4f * shake);
        puppet.Set(copy.ForearmR, BonePuppet.Channel.Rotation, -70f - 6f * shake);
        puppet.Set(copy.ArmL, BonePuppet.Channel.Rotation, 50f - 1.5f * breath - 4f * shake);
        puppet.Set(copy.ForearmL, BonePuppet.Channel.Rotation, -60f + 6f * shake);
        puppet.Push();
    }

    private static void Leg(BonePuppet puppet, int target, float x, float y, float turn)
    {
        puppet.Set(target, BonePuppet.Channel.X, x);
        puppet.Set(target, BonePuppet.Channel.Y, y);
        puppet.Set(target, BonePuppet.Channel.Rotation, turn);
    }

    /// <summary>The merchant's turn: its arms, legs and hood are not there, and its robe is let out.</summary>
    private void Drape()
    {
        Color gone = new(1f, 1f, 1f, 0f);
        foreach (GodotObject? slot in _hidden)
        {
            slot?.Call("set_color", gone);
        }

        // The robe is let out to the Axebot's size.
        float shake = Shake(Now);
        _robe.Set(_robeRoot, BonePuppet.Channel.ScaleX, RobeSize.X - 1f);
        _robe.Set(_robeRoot, BonePuppet.Channel.ScaleY, RobeSize.Y - 1f);
        _robe.Set(_robeRoot, BonePuppet.Channel.Rotation, 1.2f * shake);
        _robe.Push();
    }
}
