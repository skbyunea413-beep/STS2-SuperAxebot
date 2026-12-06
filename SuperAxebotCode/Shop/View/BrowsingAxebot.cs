using Godot;
using SuperAxebot.SuperAxebotCode.Moves.View;
using SuperAxebot.SuperAxebotCode.Workshop.View;
using Key = SuperAxebot.SuperAxebotCode.Moves.View.Key;

namespace SuperAxebot.SuperAxebotCode.Shop.View;

/// <summary>
/// The Axebot at the merchant's: stood before the wares, leaning in to look them over, then straightening up,
/// at a loss, and scratching its anvil of a head with its axe, hard enough to strike sparks. It is the game's
/// own rig posed from code on top of the idle loop (<see cref="BonePuppet"/>), in the workshop's paint, head
/// and arms, as the one at the rest site is.
///
/// The arm finds the head by working out its two turns from where the head's top is (the rig's own measures,
/// taken with the preview's "--shopprobe"): the head can nod while it is being scratched and the axe stays on it.
/// </summary>
public sealed class BrowsingAxebot
{
    /// <summary>How many units of the merchant room one rig unit is.</summary>
    public const float StandSize = 0.135f;

    private const float Round = 15.5f; // one go of looking and scratching, in seconds
    private const float ScratchFrom = 6.85f;
    private const float ScratchTo = 8.75f;
    private const float Strokes = 3.7f; // back and forth, a second

    // The rig's own measures, in the sprite's space (it faces left there: forward is -x, up is -y) as it
    // stands: the body's pivot, the head's, the axe arm's shoulder and elbow, and the middle of the axe head.
    private static readonly Vector2 HeadPivot = new(34f, -1960f);
    private static readonly Vector2 Shoulder = new(497f, -1739f);
    private static readonly Vector2 Elbow = new(62f, -1249f);
    private static readonly Vector2 Blade = new(-623f, -1338f);

    /// <summary>Where the axe scratches, from the head's pivot: the top of the anvil, towards its heel.</summary>
    private static readonly Vector2 Itch = new(150f, -505f);

    private const float ScratchReach = 135f; // how far the axe goes each way along the anvil

    // Leaning in over the wares (the body, degrees forward): a look, a closer look further along, up to think
    // while it scratches, then down again for the thing at its feet.
    private static readonly MoveCurve Lean = new(
        new Key(0f, 7f), new Key(1.3f, 12f), new Key(3.1f, 11f), new Key(4.2f, 16f), new Key(5.6f, 15f),
        new Key(6.4f, -3f, Ease.Back), new Key(8.9f, -2f), new Key(10.2f, 9f), new Key(11.4f, 19f), new Key(13.6f, 18f),
        new Key(15.5f, 7f));

    // The head, degrees down: it looks along the wares, tips back when it is at a loss, peers at the last one.
    private static readonly MoveCurve Nod = new(
        new Key(0f, 8f), new Key(1.3f, 15f), new Key(2.2f, 13f), new Key(3.1f, -3f), new Key(4.2f, 19f), new Key(5.6f, 16f),
        new Key(6.3f, -9f, Ease.Back), new Key(6.9f, 3f), new Key(8.8f, 3f), new Key(9.4f, -4f), new Key(10.2f, 6f),
        new Key(11.4f, 21f), new Key(12.3f, 17f), new Key(13.0f, 21f), new Key(13.6f, 20f), new Key(15.5f, 8f));

    // The body comes forward over the wares (rig units, forward is negative) and down a little.
    private static readonly MoveCurve Step = new(
        new Key(0f, 0f), new Key(1.3f, -40f), new Key(4.2f, -110f), new Key(5.6f, -100f), new Key(6.4f, 30f, Ease.Out),
        new Key(8.9f, 30f), new Key(11.4f, -150f), new Key(13.6f, -140f), new Key(15.5f, 0f));

    // The axe arm: 0 where the idle loop has it, 1 on the head.
    private static readonly MoveCurve Reach = new(
        new Key(0f, 0f), new Key(6.2f, 0f), new Key(6.85f, 1f, Ease.Out), new Key(8.75f, 1f), new Key(9.5f, 0f));

    /// <summary>The spot on the ground the Axebot stands on. Flip it with a negative x scale.</summary>
    public Node2D Root { get; } = new() { Name = "BrowsingAxebot" };

    /// <summary>The underlying rig, to change its arms, head or paint.</summary>
    public AxebotRig Rig => _rig;

    private readonly AxebotRig _rig;
    private readonly BonePuppet _puppet;
    private readonly Node2D _sparks = new() { Name = "Sparks" };
    private readonly List<Spark> _flying = [];
    private readonly int _cog;
    private readonly int _body;
    private readonly int _head;
    private readonly int _arm;
    private readonly int _forearm;
    private readonly int _axe;
    private readonly int _otherArm;
    private readonly float _armAngle;
    private readonly float _forearmAngle;
    private readonly float _armLength;
    private readonly float _forearmLength;
    private double _time;
    private ulong _last;
    private int _strokes;
    private bool _fallen;

    private struct Spark
    {
        public Vector2 At;
        public Vector2 Speed;
        public float Age;
        public float Life;
        public float Size;
        public Color Colour;
    }

    /// <param name="rig">The Axebot, already painted and wearing its head and arms.</param>
    /// <param name="size">How many of the room's units one rig unit is.</param>
    public BrowsingAxebot(AxebotRig rig, float size)
    {
        _rig = rig;
        // The rig faces left; the wares are to the right.
        rig.Node.Scale = new Vector2(-size, size);
        Root.AddChild(rig.Node);
        // In the rig's own space, so that the sparks are mirrored and sized with it.
        rig.Node.AddChild(_sparks);
        _sparks.Draw += DrawSparks;

        _puppet = new BonePuppet(rig.Node.Call("get_skeleton").AsGodotObject()!);
        _cog = _puppet.Bone("cog");
        _body = _puppet.Bone("body");
        _head = _puppet.Bone("head");
        _arm = _puppet.Bone("arm_upper_r");
        _forearm = _puppet.Bone("arm_lower_r");
        _axe = _puppet.Bone("axe");
        _otherArm = _puppet.Bone("arm_upper_l");
        _armAngle = (Elbow - Shoulder).Angle();
        _forearmAngle = (Blade - Elbow).Angle();
        _armLength = Shoulder.DistanceTo(Elbow);
        _forearmLength = Elbow.DistanceTo(Blade);
        _time = GD.RandRange(0.0, 5.0);
        rig.Node.Connect("before_world_transforms_change", Callable.From((GodotObject _) => Pose()));
    }

    /// <summary>Starts the loop at this moment of it (for a film): 0 is the first look.</summary>
    public void Seek(float time) => _time = time;

    /// <summary>The run is over: the Axebot falls apart where it stands, as it does in a fight.</summary>
    public void Fall()
    {
        if (_fallen)
        {
            return;
        }

        _fallen = true;
        _puppet.Clear();
        _puppet.Push();
        _rig.Node.Call("get_animation_state").AsGodotObject()?.Call("set_animation", "die", false, 0);
    }

    private void Pose()
    {
        ulong now = Time.GetTicksMsec();
        float delta = _last == 0 ? 0f : Mathf.Min((now - _last) / 1000f, 0.1f);
        _last = now;
        if (_fallen)
        {
            return;
        }

        _time += delta;
        float t = (float)(_time % Round);

        float lean = Lean.At(t);
        float nod = Nod.At(t);
        float reach = Reach.At(t);
        bool scratching = t >= ScratchFrom && t < ScratchTo;
        // The strokes: full at once, dying away over the last third of a second.
        float hard = scratching ? Mathf.Clamp((ScratchTo - t) / 0.3f, 0f, 1f) : 0f;
        float stroke = scratching ? Mathf.Sin((t - ScratchFrom) * Mathf.Tau * Strokes) * hard : 0f;

        // The head is shoved about by the axe, and the body shakes with the arm.
        nod += stroke * 2.6f;
        _puppet.Set(_cog, BonePuppet.Channel.X, Step.At(t) + stroke * 9f);
        _puppet.Set(_cog, BonePuppet.Channel.Y, -Mathf.Abs(lean) * 2.2f + Mathf.Abs(stroke) * 7f);
        _puppet.Set(_body, BonePuppet.Channel.Rotation, lean + stroke * 0.9f);
        _puppet.Set(_head, BonePuppet.Channel.Rotation, nod);
        // The hammer hangs back a little while the other arm is up.
        _puppet.Set(_otherArm, BonePuppet.Channel.Rotation, -14f * reach);

        // Where the axe has to be: the itch, carried round the head's pivot by the nod, and along the anvil
        // by the stroke. A turn of the bone by so many degrees takes a direction that many degrees back, as
        // angles are counted in the sprite's space (y down).
        float turned = -Mathf.DegToRad(nod);
        Vector2 target = HeadPivot + (Itch + new Vector2(stroke * ScratchReach, 0f)).Rotated(turned);
        (float arm, float forearm) = Turns(target);
        _puppet.Set(_arm, BonePuppet.Channel.Rotation, arm * reach);
        _puppet.Set(_forearm, BonePuppet.Channel.Rotation, forearm * reach);
        _puppet.Push();

        // A burst of sparks each time the axe turns back.
        int strokes = scratching ? Mathf.FloorToInt((t - ScratchFrom) * Strokes * 2f + 0.5f) : 0;
        if (scratching && strokes != _strokes && hard > 0.5f)
        {
            Strike(strokes % 2 == 0 ? 1f : -1f);
        }

        _strokes = strokes;
        Fly(delta);
    }

    /// <summary>The turns of the upper arm and the forearm, in degrees on top of how they stand, that put the
    /// middle of the axe head on a spot (the sprite's space, the body as it stands). The elbow goes out behind.</summary>
    private (float Arm, float Forearm) Turns(Vector2 spot)
    {
        Vector2 to = spot - Shoulder;
        float far = Mathf.Clamp(to.Length(), Mathf.Abs(_armLength - _forearmLength) + 1f, _armLength + _forearmLength - 1f);
        float bend = Mathf.Acos(Mathf.Clamp((_armLength * _armLength + far * far - _forearmLength * _forearmLength) / (2f * _armLength * far), -1f, 1f));
        // Of the two ways to bend, the one with the elbow further back (+x).
        float one = to.Angle() + bend;
        float other = to.Angle() - bend;
        float upper = Mathf.Cos(one) > Mathf.Cos(other) ? one : other;
        Vector2 elbow = Shoulder + Vector2.FromAngle(upper) * _armLength;
        float lower = (Shoulder + to.Normalized() * far - elbow).Angle();
        float arm = -Mathf.RadToDeg(Mathf.AngleDifference(_armAngle, upper));
        float forearm = -Mathf.RadToDeg(Mathf.AngleDifference(_forearmAngle, lower)) - arm;
        return (arm, Mathf.Wrap(forearm, -180f, 180f));
    }

    /// <summary>Where the middle of the axe head is now, in the sprite's space: out past the bone the axe
    /// hangs on, along the forearm.</summary>
    private Vector2 BladeNow()
    {
        Vector2 wrist = _puppet.Where(_axe);
        Vector2 along = wrist - _puppet.Where(_forearm);
        return along.LengthSquared() < 1f ? wrist : wrist + along.Normalized() * 290f;
    }

    private void Strike(float way)
    {
        Vector2 from = BladeNow() + new Vector2(0f, 60f);
        for (int i = 0; i < 7; i++)
        {
            // Thrown along the anvil, the way the axe was going, and up.
            float angle = Mathf.DegToRad((float)GD.RandRange(-70.0, -15.0));
            Vector2 speed = new Vector2(Mathf.Cos(angle) * way, Mathf.Sin(angle)) * (float)GD.RandRange(1500.0, 3200.0);
            _flying.Add(new Spark
            {
                At = from, Speed = speed, Life = (float)GD.RandRange(0.2, 0.36), Size = (float)GD.RandRange(34.0, 56.0),
                Colour = i % 2 == 0 ? new Color(1f, 0.62f, 0.16f) : new Color(1f, 0.8f, 0.3f)
            });
        }
    }

    private void Fly(float delta)
    {
        if (_flying.Count == 0)
        {
            return;
        }

        for (int i = _flying.Count - 1; i >= 0; i--)
        {
            Spark spark = _flying[i];
            spark.Age += delta;
            if (spark.Age >= spark.Life)
            {
                _flying.RemoveAt(i);
                continue;
            }

            spark.Speed += new Vector2(0f, 9000f) * delta;
            spark.At += spark.Speed * delta;
            _flying[i] = spark;
        }

        _sparks.QueueRedraw();
    }

    private void DrawSparks()
    {
        foreach (Spark spark in _flying)
        {
            // A short thick stroke along its flight, thinning as it dies.
            float left = 1f - spark.Age / spark.Life;
            Vector2 tail = spark.Speed.Normalized() * (110f + spark.Speed.Length() * 0.05f) * left;
            _sparks.DrawLine(spark.At - tail, spark.At, spark.Colour, spark.Size * (0.4f + 0.6f * left));
        }
    }
}
