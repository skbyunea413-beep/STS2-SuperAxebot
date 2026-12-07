using Godot;
using SuperAxebot.SuperAxebotCode.Moves.View;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Shop.View;

/// <summary>
/// The Axebot that keeps shop: sat where the merchant sits, in the merchant's own robe and hood, as if nobody
/// would notice, and rattling. Nothing is drawn for it: the robe and the hood are the pieces of the game's
/// merchant (its arms and legs are hidden), and the Axebot is the game's own rig, sat down from code
/// (<see cref="BonePuppet"/>) in two copies: one whole behind the robe, and one in front of it that shows only
/// what sticks out of a robe: the legs, the axe arm and the head. The hood goes on top of that head, so it
/// is a second copy of the merchant that shows the hood alone.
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

    /// <summary>The merchant's own arms and legs, and their outlines (the skin shown under the pointer).</summary>
    private static readonly string[] MerchantLimbs =
    [
        "l_leg", "r_leg", "r_foot", "left_arm", "left_hand_1", "right_arm",
        "l_leg_s", "r_leg_s", "r_foot_s", "left arm s", "left hand 1 s", "right_arm_s",
        // The hood too: it is worn further forward, by the copy in front.
        "head", "head s", "head_highlight"
    ];

    /// <summary>What the copy of the merchant in front does not show: all of it but the hood ("head").</summary>
    private static readonly string[] NotTheHood =
    [
        "l_bottom_s", "r_bottom_s", "l_leg_s", "r_leg_s", "r_foot_s", "left arm s", "l_top_s", "left hand 1 s",
        "right_arm_s", "right_top_s", "head s", "l_bottom", "r_bottom", "l_leg", "r_leg", "r_foot", "left_arm",
        "l_top", "left_hand_1", "left_highlight", "right_arm", "right_top", "right_highlight", "head_highlight"
    ];

    /// <summary>What of the Axebot is in front of the robe: both legs, and the arm with the axe.</summary>
    private static readonly string[] OutOfTheRobe =
    [
        "bottom leg", "toe 4", "toe 3", "toe 2", "toe 1", "bottom foot",
        "leg joint", "top leg", "toe 5", "toe 6", "toe 7", "toe 8", "top foot", "toe 6 top layer",
        "arm 2", "top arm 1", "axe", "head", "head grates"
    ];

    /// <summary>How much of its own size the hood is worn at.</summary>
    private const float HoodSize = 1.22f;

    /// <summary>How much of its own size the robe is worn at.</summary>
    private static readonly Vector2 RobeSize = new(1.4f, 1f);

    /// <summary>How far the hood is moved from where the merchant wears it (the merchant's units, y up), and
    /// how far it is turned (degrees counter-clockwise).</summary>
    private static readonly Vector2 HoodAt = new(-40f, -140f);

    private const float HoodTurn = 0f;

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
    private GodotObject?[] _hoodHidden = [];
    private BonePuppet? _hood;
    private int _hoodRoot = -1;
    private int _hoodBone = -1;
    private readonly ulong _began = Time.GetTicksMsec();
    private float _rattleAt = -10f;
    private float _nextRattle = 2.5f;

    /// <param name="merchant">The game's merchant: a Spine sprite, already in the room.</param>
    /// <param name="behind">An Axebot to sit behind the robe.</param>
    /// <param name="front">Another, for what is in front of it.</param>
    public RobedAxebot(Node2D merchant, AxebotRig behind, AxebotRig front)
    {
        GodotObject skeleton = merchant.Call("get_skeleton").AsGodotObject()!;
        _hidden = MerchantLimbs.Select(name => skeleton.Call("find_slot", name).AsGodotObject()).ToArray();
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

        // The hood, on top of everything: the merchant over again, with nothing but its hood shown.
        if (ClassDB.ClassExists("SpineSprite") && ClassDB.Instantiate("SpineSprite").AsGodotObject() is Node2D hood)
        {
            hood.Name = "RobedAxebotHood";
            hood.Call("set_skeleton_data_res", merchant.Get("skeleton_data_res"));
            hood.Transform = merchant.Transform;
            parent.AddChild(hood);
            parent.MoveChild(hood, Front.GetIndex() + 1);
            if (hood.Call("get_skeleton").AsGodotObject() is { } bones)
            {
                hood.Call("get_animation_state").AsGodotObject()?.Call("set_animation", "idle_loop", true, 0);
                _hoodHidden = NotTheHood.Select(name => bones.Call("find_slot", name).AsGodotObject()).ToArray();
                _hood = new BonePuppet(bones);
                _hoodRoot = _hood.Bone("bone");
                _hoodBone = _hood.Bone("head");
                hood.Connect("before_world_transforms_change", Callable.From((GodotObject _) => Hood()));
            }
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

    /// <summary>The merchant's turn: its arms and legs are not there, and its hood sits on an anvil.</summary>
    private void Drape()
    {
        Color gone = new(1f, 1f, 1f, 0f);
        foreach (GodotObject? slot in _hidden)
        {
            slot?.Call("set_color", gone);
        }

        // The robe is taken in to the Axebot's size, and the hood let down onto its anvil of a head.
        float shake = Shake(Now);
        _robe.Set(_robeRoot, BonePuppet.Channel.ScaleX, RobeSize.X - 1f);
        _robe.Set(_robeRoot, BonePuppet.Channel.ScaleY, RobeSize.Y - 1f);
        _robe.Set(_robeRoot, BonePuppet.Channel.Rotation, 1.2f * shake);
        _robe.Push();
    }

    /// <summary>The hood's turn: let down onto the anvil, and shaken with it.</summary>
    private void Hood()
    {
        Color gone = new(1f, 1f, 1f, 0f);
        foreach (GodotObject? slot in _hoodHidden)
        {
            slot?.Call("set_color", gone);
        }

        float shake = Shake(Now);
        _hood!.Set(_hoodRoot, BonePuppet.Channel.ScaleX, HoodSize - 1f);
        _hood.Set(_hoodRoot, BonePuppet.Channel.ScaleY, HoodSize - 1f);
        _hood.Set(_hoodBone, BonePuppet.Channel.X, HoodAt.X + 10f * shake);
        _hood.Set(_hoodBone, BonePuppet.Channel.Y, HoodAt.Y + 8f * Mathf.Abs(shake));
        _hood.Set(_hoodBone, BonePuppet.Channel.Rotation, HoodTurn - 6f * shake);
        _hood.Push();
    }
}
