using Godot;

namespace SuperAxebot.SuperAxebotCode.Select.View;

/// <summary>How the select screen's Axebot holds itself at one moment. Angles are turns away from the way it
/// was painted (clockwise on the screen is positive), lengths are pixels of the painting.</summary>
public struct SelectPose
{
    /// <summary>The body, away from where it rests.</summary>
    public Vector2 Body;

    /// <summary>The body's tilt; everything that hangs from it goes along.</summary>
    public float Lean;

    public float Head;
    public float ArmL;
    public float ElbowL;
    public float ArmR;
    public float ElbowR;

    /// <summary>The feet, away from where they stand.</summary>
    public Vector2 FootL;
    public Vector2 FootR;

    /// <summary>1: the feet stay on the floor whatever the body does. 0: they are carried along with it.</summary>
    public float Planted;

    public static SelectPose Blend(in SelectPose from, in SelectPose to, float share) => new()
    {
        Body = from.Body.Lerp(to.Body, share),
        Lean = Mathf.Lerp(from.Lean, to.Lean, share),
        Head = Mathf.Lerp(from.Head, to.Head, share),
        ArmL = Mathf.Lerp(from.ArmL, to.ArmL, share),
        ElbowL = Mathf.Lerp(from.ElbowL, to.ElbowL, share),
        ArmR = Mathf.Lerp(from.ArmR, to.ArmR, share),
        ElbowR = Mathf.Lerp(from.ElbowR, to.ElbowR, share),
        FootL = from.FootL.Lerp(to.FootL, share),
        FootR = from.FootR.Lerp(to.FootR, share),
        Planted = Mathf.Lerp(from.Planted, to.Planted, share)
    };

    /// <summary>The same pose as a mirror shows it: what the left side did, the right side does.</summary>
    public readonly SelectPose Mirrored() => new()
    {
        Body = new Vector2(-Body.X, Body.Y),
        Lean = -Lean,
        Head = -Head,
        ArmL = -ArmR,
        ElbowL = -ElbowR,
        ArmR = -ArmL,
        ElbowR = -ElbowL,
        FootL = new Vector2(-FootR.X, FootR.Y),
        FootR = new Vector2(-FootL.X, FootL.Y),
        Planted = Planted
    };
}

/// <summary>
/// The select screen's Axebot: the front-on painting cut into pieces (art/tools/select_parts.py) and hung on
/// joints. The body is put where the pose says. The legs reach for their feet, so that the feet stay on the
/// floor while the body moves. Head, arms and the tools on them are sprung: each is drawn toward the pose but
/// lags behind whatever moves it and swings past before it settles, the heavy tools slowest.
///
/// <see cref="Root"/> sits where the middle of the body rests; one unit inside it is one pixel of the painting.
/// </summary>
public sealed class SelectRig
{
    /// <summary>A piece that lags and swings: its angle chases a target.</summary>
    private sealed class Sprung
    {
        public required Node2D Node;
        /// <summary>The way the piece points from its joint, as painted.</summary>
        public float Points;
        /// <summary>How fast it comes back (turns of the spring a second) and how soon it stops swinging
        /// (1 would not swing at all).</summary>
        public float Quickness;
        public float Calm;
        /// <summary>How far its joint's speed drags it behind, and the most that may be.</summary>
        public float Drag;
        public float Most;
        public float Angle;
        public float Speed;
        public Vector2 Joint;
        public Vector2 Moving;
        public bool Placed;
    }

    /// <summary>A leg: a tube from the hip to the knee, a cone from the knee to the foot.</summary>
    private sealed class Leg
    {
        public required Node2D Upper;
        public required Node2D Lower;
        public Vector2 Hip;       // all from the body's middle, as painted
        public Vector2 Foot;
        public float UpperLength;
        public float LowerLength;
        public float UpperPoints;
        public float LowerPoints;
        public float Bend;        // which side the knee goes: +1 or -1
    }

    // Where the feet stand in the painting: the middle of each cone's base.
    private static readonly Vector2 FootLeft = new(395f, 1300f);
    private static readonly Vector2 FootRight = new(1140f, 1300f);
    // Where each tool's weight is: the way the cone points from its elbow.
    private static readonly Vector2 AxeAt = new(215f, 260f);
    private static readonly Vector2 HammerAt = new(1375f, 285f);

    public Node2D Root { get; } = new();

    /// <summary>The paint all its pieces share: heat, colour of the iron.</summary>
    public ShaderMaterial Paint { get; }

    private readonly Dictionary<string, Node2D> _joints = [];
    private readonly Dictionary<string, Sprite2D> _pictures = [];
    private readonly Vector2 _middle;
    private readonly Node2D _body;
    private readonly Sprung _head;
    private readonly Sprung _armL;
    private readonly Sprung _elbowL;
    private readonly Sprung _armR;
    private readonly Sprung _elbowR;
    private readonly Leg _legL;
    private readonly Leg _legR;

    public SelectRig(Func<string, Texture2D> picture, ShaderMaterial paint)
    {
        Paint = paint;
        Dictionary<string, SelectRigPart> parts = SelectRigParts.All.ToDictionary(part => part.Name);
        _middle = parts["body"].Joint;
        // Pieces come in the order they are drawn; each hangs from one that came before it.
        foreach (SelectRigPart part in SelectRigParts.All)
        {
            Node2D joint = new() { Name = part.Name };
            if (part.Parent == "")
            {
                Root.AddChild(joint);
            }
            else
            {
                joint.Position = part.Joint - parts[part.Parent].Joint;
                _joints[part.Parent].AddChild(joint);
            }

            Sprite2D sprite = new() { Texture = picture(part.Name), Centered = false, Position = part.Corner - part.Joint, Material = paint };
            joint.AddChild(sprite);
            // A piece is drawn under whatever hangs from it.
            joint.MoveChild(sprite, 0);
            _joints[part.Name] = joint;
            _pictures[part.Name] = sprite;
        }

        _body = _joints["body"];
        float Way(Vector2 from, Vector2 to) => (to - from).Angle();
        _head = new Sprung { Node = _joints["head"], Points = -Mathf.Pi / 2f, Quickness = 3.2f, Calm = 0.32f, Drag = 0.00011f, Most = 0.3f };
        _armL = new Sprung
        {
            Node = _joints["arm_l_upper"], Points = Way(parts["arm_l_upper"].Joint, parts["arm_l_lower"].Joint),
            Quickness = 3.4f, Calm = 0.4f, Drag = 0.00009f, Most = 0.35f
        };
        _elbowL = new Sprung
        {
            Node = _joints["arm_l_lower"], Points = Way(parts["arm_l_lower"].Joint, AxeAt),
            Quickness = 2.3f, Calm = 0.27f, Drag = 0.00017f, Most = 0.6f
        };
        _armR = new Sprung
        {
            Node = _joints["arm_r_upper"], Points = Way(parts["arm_r_upper"].Joint, parts["arm_r_lower"].Joint),
            Quickness = 3.4f, Calm = 0.4f, Drag = 0.00009f, Most = 0.35f
        };
        _elbowR = new Sprung
        {
            Node = _joints["arm_r_lower"], Points = Way(parts["arm_r_lower"].Joint, HammerAt),
            Quickness = 2.1f, Calm = 0.25f, Drag = 0.00019f, Most = 0.6f
        };
        _legL = MakeLeg(parts, "leg_l", FootLeft);
        _legR = MakeLeg(parts, "leg_r", FootRight);
    }

    private Leg MakeLeg(Dictionary<string, SelectRigPart> parts, string name, Vector2 foot)
    {
        Vector2 hip = parts[name + "_upper"].Joint;
        Vector2 knee = parts[name + "_lower"].Joint;
        return new Leg
        {
            Upper = _joints[name + "_upper"], Lower = _joints[name + "_lower"],
            Hip = hip - _middle, Foot = foot - _middle,
            UpperLength = hip.DistanceTo(knee), LowerLength = knee.DistanceTo(foot),
            UpperPoints = (knee - hip).Angle(), LowerPoints = (foot - knee).Angle(),
            Bend = Mathf.Sign((foot - hip).Cross(knee - hip))
        };
    }

    /// <summary>Where a point of the painting is now, in the space <see cref="Root"/>'s parent draws in.</summary>
    public Vector2 On(string piece, Vector2 painted)
    {
        Sprite2D sprite = _pictures[piece];
        SelectRigPart part = SelectRigParts.All.First(candidate => candidate.Name == piece);
        Node2D? stage = Root.GetParent<Node2D>();
        Vector2 global = sprite.GlobalTransform * (painted - part.Corner);
        return stage == null ? global : stage.GlobalTransform.AffineInverse() * global;
    }

    /// <summary>Moves toward a pose by one frame. With <paramref name="snap"/> it is in the pose at once, at
    /// rest.</summary>
    public void Apply(in SelectPose pose, float delta, bool snap = false)
    {
        _body.Position = pose.Body;
        _body.Rotation = pose.Lean;
        Reach(_legL, pose, pose.FootL);
        Reach(_legR, pose, pose.FootR);
        // Measured in the space the robot stands in, so that a shaken screen does not set the arms swinging.
        Transform2D back = Root.GetParent() is Node2D stage ? stage.GlobalTransform.AffineInverse() : Transform2D.Identity;
        // Down each chain in turn: a piece has to be placed before what hangs from it can tell how it moves.
        Swing(_head, pose.Head, delta, snap, back);
        Swing(_armL, pose.ArmL, delta, snap, back);
        Swing(_elbowL, pose.ElbowL, delta, snap, back);
        Swing(_armR, pose.ArmR, delta, snap, back);
        Swing(_elbowR, pose.ElbowR, delta, snap, back);
    }

    private static void Swing(Sprung piece, float target, float delta, bool snap, Transform2D back)
    {
        Vector2 joint = back * piece.Node.GlobalPosition;
        if (snap || !piece.Placed || delta <= 0f)
        {
            piece.Placed = true;
            piece.Joint = joint;
            piece.Moving = Vector2.Zero;
            piece.Angle = target;
            piece.Speed = 0f;
            piece.Node.Rotation = target;
            return;
        }

        piece.Moving = piece.Moving.Lerp((joint - piece.Joint) / delta, 0.5f);
        piece.Joint = joint;
        // Turning the piece clockwise carries its far end this way; a joint moving that way leaves the far
        // end behind, which is a turn the other way.
        Node2D carrier = piece.Node.GetParent<Node2D>();
        Vector2 points = Vector2.FromAngle(carrier.GlobalRotation - back.Rotation + piece.Angle + piece.Points);
        Vector2 clockwise = new(-points.Y, points.X);
        target -= Mathf.Clamp(piece.Moving.Dot(clockwise) * piece.Drag, -piece.Most, piece.Most);

        float pull = Mathf.Tau * piece.Quickness;
        // In small steps: a long frame must not throw the spring.
        int steps = Mathf.Max(1, Mathf.CeilToInt(delta / 0.004f));
        float step = delta / steps;
        for (int i = 0; i < steps; i++)
        {
            piece.Speed += (-pull * pull * (piece.Angle - target) - 2f * piece.Calm * pull * piece.Speed) * step;
            piece.Angle += piece.Speed * step;
        }

        piece.Node.Rotation = piece.Angle;
    }

    /// <summary>Turns a leg's two pieces so that its foot is where it should be, the knee going outward.</summary>
    private void Reach(Leg leg, in SelectPose pose, Vector2 footAway)
    {
        Vector2 hip = pose.Body + leg.Hip.Rotated(pose.Lean);
        Vector2 carried = pose.Body + leg.Foot.Rotated(pose.Lean);
        Vector2 foot = carried.Lerp(leg.Foot, pose.Planted) + footAway;
        Vector2 toFoot = foot - hip;
        float far = Mathf.Clamp(toFoot.Length(), Mathf.Abs(leg.UpperLength - leg.LowerLength) + 1f, leg.UpperLength + leg.LowerLength - 0.5f);
        float open = Mathf.Acos(Mathf.Clamp(
            (leg.UpperLength * leg.UpperLength + far * far - leg.LowerLength * leg.LowerLength) / (2f * leg.UpperLength * far), -1f, 1f));
        float upper = toFoot.Angle() + open * leg.Bend;
        Vector2 knee = hip + Vector2.FromAngle(upper) * leg.UpperLength;
        Vector2 reached = hip + toFoot.Normalized() * far;
        float lower = (reached - knee).Angle();
        float upperTurn = upper - leg.UpperPoints;
        leg.Upper.Rotation = upperTurn - pose.Lean;
        leg.Lower.Rotation = lower - leg.LowerPoints - upperTurn;
    }

    /// <summary>The body's picture, for whoever breaks it up.</summary>
    public Sprite2D BodyPicture => _pictures["body"];

    /// <summary>Takes every piece but the body off the robot and puts it into another node just where it is,
    /// each on a holder that sits at the piece's middle, so that it can be thrown and spun.</summary>
    public List<Node2D> TakeApart(Node2D into)
    {
        List<Node2D> holders = [];
        Transform2D back = into.GlobalTransform.AffineInverse();
        foreach ((string name, Sprite2D sprite) in _pictures)
        {
            if (name == "body")
            {
                continue;
            }

            Vector2 half = sprite.Texture.GetSize() * 0.5f;
            Transform2D placed = back * sprite.GlobalTransform;
            Node2D holder = new() { Name = name, Position = placed * half, Rotation = placed.Rotation, Scale = placed.Scale };
            into.AddChild(holder);
            sprite.GetParent().RemoveChild(sprite);
            sprite.Position = -half;
            holder.AddChild(sprite);
            holders.Add(holder);
        }

        return holders;
    }
}
