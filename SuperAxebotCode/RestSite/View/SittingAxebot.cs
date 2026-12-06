using Godot;
using SuperAxebot.SuperAxebotCode.Moves.View;
using SuperAxebot.SuperAxebotCode.Workshop.View;
using Key = SuperAxebot.SuperAxebotCode.Moves.View.Key;

namespace SuperAxebot.SuperAxebotCode.RestSite.View;

/// <summary>The fire the Axebot sits by.</summary>
/// <param name="Flame">The flame itself, followed wherever the room goes; null when it cannot be found.</param>
/// <param name="At">Where the flame is then taken to be: from the seat, in the seat's own units, x towards
/// the fire.</param>
/// <param name="Light">The colour of its light.</param>
/// <param name="Shade">What the side away from it is multiplied by: the colour of the dark around.</param>
public sealed record RestFire(Node2D? Flame, Vector2 At, Color Light, Color Shade);

/// <summary>
/// The Axebot at a rest site: sat on the ground with its legs out towards the fire, weapons in its lap,
/// nodding off and jerking awake. It is the game's own rig, posed from code on top of the idle loop
/// (<see cref="BonePuppet"/>), in the workshop's paint, head and arms. The fire lights it: the paint shader
/// cuts every piece into a lit side and a shaded side by where the flame is (<see cref="AxebotPainter.SetLamp"/>),
/// in step with the flicker of the room's own light.
/// </summary>
public sealed class SittingAxebot
{
    /// <summary>How many units of a rest-site character's scene one rig unit is.</summary>
    public const float SeatSize = 0.4f;

    /// <summary>Where the seat is in a rest-site character's scene: in front of the log the others sit on.</summary>
    public static readonly Vector2 SeatAt = new(-360f, 150f);

    /// <summary>How far the body is set back from the rig's own middle, in rig units: the seat is under it.</summary>
    private const float BodyBack = 300f;

    /// <summary>How far into a piece the light gets from its edge, in rig units.</summary>
    private const float LightReach = 250f;

    private const float FadeFor = 0.7f;
    private const float NodEvery = 9.5f;

    // The head sinks slowly, drops the last bit, and is jerked back up past where it started.
    private static readonly MoveCurve Nod = new(
        new Key(0f, 0f), new Key(4.6f, 0.62f, Ease.InOut), new Key(5.5f, 1f, Ease.In), new Key(5.72f, -0.22f, Ease.Out),
        new Key(6.3f, 0.04f, Ease.InOut), new Key(7.2f, 0f, Ease.InOut));

    /// <summary>The seat: the spot on the ground under the body. Flip it with a negative x scale.</summary>
    public Node2D Root { get; } = new() { Name = "SittingAxebot" };

    /// <summary>The underlying rig, so the rest site can update arms, head, or paint after Modify closes.</summary>
    public AxebotRig Rig => _rig;

    private readonly AxebotRig _rig;
    private readonly BonePuppet _puppet;
    private readonly float _size;
    private readonly int _cog;
    private readonly int _body;
    private readonly int _head;
    private readonly int _legR;
    private readonly int _legL;
    private readonly int _armR;
    private readonly int _forearmR;
    private readonly int _armL;
    private readonly int _forearmL;
    private readonly int[] _toes;
    private readonly Texture2D _flicker = Flicker();
    private RestFire? _fire;
    private float _power;
    private float _wanted;
    private float _lampScale = -1f;
    private double _time;
    private ulong _last;

    /// <param name="rig">The Axebot, already painted and wearing its head and arms.</param>
    /// <param name="size">How many of the seat's units one rig unit is.</param>
    public SittingAxebot(AxebotRig rig, float size)
    {
        _rig = rig;
        _size = size;
        // The rig faces left; sat down it faces the fire, to the right.
        rig.Node.Scale = new Vector2(-size, size);
        rig.Node.Position = new Vector2(BodyBack * size, 0f);
        Root.AddChild(rig.Node);

        GodotObject skeleton = rig.Node.Call("get_skeleton").AsGodotObject()!;
        _puppet = new BonePuppet(skeleton);
        _cog = _puppet.Bone("cog");
        _body = _puppet.Bone("body");
        _head = _puppet.Bone("head");
        _legR = _puppet.Bone("leg_ik_r");
        _legL = _puppet.Bone("leg_l_ik");
        _armR = _puppet.Bone("arm_upper_r");
        _forearmR = _puppet.Bone("arm_lower_r");
        _armL = _puppet.Bone("arm_upper_l");
        _forearmL = _puppet.Bone("arm_lower_l");
        _toes = new[] { "toe_r_1", "toe_r_2", "toe_r_3", "toe_l_1", "toe_l_2", "toe_l_3" }.Select(_puppet.Bone).ToArray();
        _time = GD.RandRange(0.0, NodEvery);
        rig.Node.Connect("before_world_transforms_change", Callable.From((GodotObject _) => Pose()));
    }

    /// <summary>The fire is lit (or, with null, there is none): the Axebot is lit by it from now on.</summary>
    public void Light(RestFire? fire)
    {
        _fire = fire;
        _wanted = fire == null ? 0f : 1f;
        _lampScale = -1f;
    }

    /// <summary>The fire goes out: its light on the Axebot fades.</summary>
    public void PutOut() => _wanted = 0f;

    private void Pose()
    {
        ulong now = Time.GetTicksMsec();
        float delta = _last == 0 ? 0f : Mathf.Min((now - _last) / 1000f, 0.1f);
        _last = now;
        _time += delta;
        float t = (float)_time;

        // Sat: the body down on the ground, the legs out in front with the toes up, the arms let down.
        float breath = Mathf.Sin(t * Mathf.Tau / 4.4f);
        _puppet.Set(_cog, BonePuppet.Channel.X, BodyBack);
        _puppet.Set(_cog, BonePuppet.Channel.Y, -880f + 14f * breath);
        _puppet.Set(_body, BonePuppet.Channel.Rotation, -4f + 1.2f * breath);
        Leg(_legR, -950f, 330f, -80f);
        Leg(_legL, -850f, 300f, -80f);
        _puppet.Set(_armR, BonePuppet.Channel.Rotation, 60f - 1.5f * breath);
        _puppet.Set(_forearmR, BonePuppet.Channel.Rotation, -70f);
        _puppet.Set(_armL, BonePuppet.Channel.Rotation, 50f - 1.5f * breath);
        _puppet.Set(_forearmL, BonePuppet.Channel.Rotation, -60f);

        // Nodding off.
        float nod = Nod.At(t % NodEvery);
        _puppet.Set(_head, BonePuppet.Channel.Rotation, 4f + 15f * nod);
        _puppet.Add(_body, BonePuppet.Channel.Rotation, 2.5f * nod);

        // Toes to the fire, one foot after the other.
        for (int i = 0; i < _toes.Length; i++)
        {
            float wave = Mathf.Sin(t * 1.7f - i * 0.5f - (i >= 3 ? 2.2f : 0f));
            _puppet.Set(_toes[i], BonePuppet.Channel.Rotation, 5f * wave * wave * wave);
        }

        _puppet.Push();
        Lamp(delta);
    }

    private void Leg(int target, float x, float y, float turn)
    {
        _puppet.Set(target, BonePuppet.Channel.X, x);
        _puppet.Set(target, BonePuppet.Channel.Y, y);
        _puppet.Set(target, BonePuppet.Channel.Rotation, turn);
    }

    private void Lamp(float delta)
    {
        _power = Mathf.MoveToward(_power, _wanted, delta / FadeFor);
        if (_fire == null || !Root.IsInsideTree())
        {
            return;
        }

        Transform2D seat = Root.GetGlobalTransform();
        Vector2 flame = _fire.Flame is { } node && GodotObject.IsInstanceValid(node) && node.IsInsideTree()
            ? node.GetGlobalTransform().Origin
            : seat * _fire.At;
        // The length of the seat's up-and-down side, not its "scale": that comes out negative for a seat
        // the room has mirrored, which turned the light to the far side of the Axebot on the right.
        float scale = seat.Y.Length() * _size;
        if (!Mathf.IsEqualApprox(scale, _lampScale))
        {
            _lampScale = scale;
            _rig.Painter.SetLamp(flame, _fire.Light, _fire.Shade, LightReach * scale, 9000f * scale, _flicker);
        }

        _rig.Painter.SetLampPower(flame, _power);
    }

    /// <summary>The dark around a rest site, as the side away from the fire shows it.</summary>
    public static readonly Color Night = new(0.8f, 0.8f, 0.93f);

    /// <summary>The light a fire of this colour throws: thrown on things it is paler than the flame.</summary>
    public static Color LightOf(Color fire) => new Color(fire.R, fire.G, fire.B).Lerp(new Color(1f, 0.93f, 0.8f), 0.3f);

    /// <summary>The colour of the flame at each of the game's rest sites, by the name of its scene: lime in
    /// the Overgrowth, yellow in the Hive, cyan in the Glory and the Underdocks. Null for one not known.</summary>
    public static Color? FlameOf(string scene)
    {
        string name = scene.ToLowerInvariant();
        return name.Contains("overgrowth") ? new Color(0.77f, 1f, 0.3f)
            : name.Contains("hive") ? new Color(0.89f, 0.86f, 0.1f)
            : name.Contains("glory") || name.Contains("underdocks") ? new Color(0.19f, 1f, 0.93f)
            : null;
    }

    /// <summary>How bright the flame is over two seconds, left to right: the same ups and downs as the light
    /// the game's rest sites throw on their walls, which reads its own strip in the same way, so the two
    /// flicker together.</summary>
    public static Texture2D Flicker()
    {
        float[] at = [0f, 0.0607f, 0.1079f, 0.1501f, 0.2327f, 0.3305f, 0.3912f, 0.4587f, 0.5228f, 0.5852f, 0.6695f, 0.7437f, 0.8179f, 0.8836f, 0.9376f, 1f];
        float[] bright = [0.6215f, 1f, 0.8353f, 1f, 0.6196f, 1f, 0.8346f, 0.8942f, 0.8353f, 1f, 0.7553f, 1f, 0.8222f, 1f, 0.8236f, 0.6196f];
        return new GradientTexture1D
        {
            Width = 128,
            Gradient = new Gradient { Offsets = at, Colors = bright.Select(value => new Color(value, value, value)).ToArray() }
        };
    }
}
