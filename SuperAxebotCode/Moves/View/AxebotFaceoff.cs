using Godot;
using static SuperAxebot.SuperAxebotCode.Moves.View.BonePuppet.Channel;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>A one-off exchange over the combat banner. The stock rival leads with its hammer,
/// the player draws both arms in, plants both feet and holds the low stance for a breath.</summary>
internal sealed class AxebotFaceoff
{
    public const float Length = 2.42f;
    private const float Plant = 1.16f;
    private const float Rest = 1.94f;
    private const string BeforeWorld = "before_world_transforms_change";

    private static readonly MoveCurve Reach = new(new(0.04f, 0), new(0.17f, -0.13f),
        new(0.39f, 1, Ease.Out), new(1.12f, 1), new(1.48f, 0));
    private static readonly MoveCurve Curl = new(new(0.4f, 0), new(0.53f, 1, Ease.Out), new(0.7f, 0),
        new(0.76f, 0), new(0.87f, 1.1f, Ease.Out), new(1.08f, 0));
    private static readonly MoveCurve DrawIn = new(new(0.6f, 0), new(0.92f, 1), new(1f, 1), new(Plant, 0));
    private static readonly MoveCurve Open = new(new(0.99f, 0), new(Plant, 1.06f, Ease.Out),
        new(1.33f, 1), new(Rest, 1), new(Length - 0.05f, 0));
    private static readonly MoveCurve Weight = new(new(0.75f, 0), new(0.97f, 82), new(Plant, -406, Ease.In),
        new(1.31f, -318, Ease.Out), new(Rest, -336), new(2.28f, 20), new(Length, 0));

    private readonly BonePuppet _rig;
    private readonly GodotObject? _state;
    private readonly float _speed;
    private readonly int _cog, _body, _head, _axeArm, _axeElbow, _axe, _hammerArm, _hammerElbow, _hammer;
    private readonly int _front, _back, _hip, _toes;
    private float _clock;
    private readonly Node2D? _aura;
    private readonly CpuParticles2D? _embers;

    public AxebotFaceoff(Node2D sprite, BonePuppet rig, float speed, MoveArt? art)
    {
        _rig = rig;
        _speed = speed;
        _state = sprite.Call("get_animation_state").AsGodotObject();
        _cog = rig.Bone("cog");
        _body = rig.Bone("body");
        _head = rig.Bone("head");
        _axeArm = rig.Bone("arm_upper_r");
        _axeElbow = rig.Bone("arm_lower_r");
        _axe = rig.Bone("axe");
        _hammerArm = rig.Bone("arm_upper_l");
        _hammerElbow = rig.Bone("arm_lower_l");
        _hammer = rig.Bone("hammer_extension");
        _front = rig.Bone("leg_l_ik");
        _back = rig.Bone("leg_ik_r");
        _hip = rig.Bone("leg_base_r");
        _toes = rig.Bone("foot_r");

        if (art == null) return;
        // Keep the silhouette visible. The heat rises behind the plates, in the actor's own space.
        _aura = new Node2D { ShowBehindParent = true, Visible = false };
        sprite.AddChild(_aura);
        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _aura.AddChild(new Sprite2D
        {
            Texture = art.Soft, Material = add, Modulate = new Color("a30e24"),
            Position = new Vector2(0, -1030), Scale = new Vector2(27f, 25f)
        });
        _embers = new CpuParticles2D
        {
            Emitting = false, LocalCoords = true, Amount = 78, Lifetime = 0.6f, SpeedScale = speed,
            Texture = art.Streak, Material = add, ParticleFlagAlignY = true,
            Position = new Vector2(0, -150), EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(1240, 140), Direction = Vector2.Up, Spread = 15,
            InitialVelocityMin = 2300, InitialVelocityMax = 4900, Gravity = new Vector2(0, -960),
            ScaleAmountMin = 0.9f, ScaleAmountMax = 2.6f,
            ScaleAmountCurve = MoveKit.Shape((0, 0.35f), (0.24f, 1), (1, 0)),
            ColorRamp = new Gradient { Colors = [new Color("ff9c4f"), new Color("e32a37"), new Color("69042b00")],
                Offsets = [0, 0.45f, 1] }
        };
        _aura.AddChild(_embers);
    }

    // The enemy has no player move controller. Touch only its idle pose, then detach.
    public static void Beckon(Node2D sprite, float speed = 1f)
    {
        if (!sprite.HasMethod("get_skeleton") || sprite.Call("get_skeleton").AsGodotObject() is not { } skeleton) return;
        BonePuppet rig = new(skeleton);
        AxebotFaceoff rival = new(sprite, rig, speed, null);
        ulong frame = ulong.MaxValue;
        Callable before = default;
        before = Callable.From((GodotObject _) =>
        {
            ulong now = Engine.GetProcessFrames();
            bool active = rival.Pose(frame == now ? 0 : (float)sprite.GetProcessDeltaTime());
            frame = now;
            if (!active)
            {
                rival.Stop();
                sprite.Disconnect(BeforeWorld, before);
            }
            rig.Push();
        });
        sprite.Connect(BeforeWorld, before);
    }

    public bool Pose(float delta)
    {
        _clock += delta * _speed;
        if (_clock >= (_aura == null ? 1.5f : Length)) return false;
        if (_state?.Call("get_current", 0).AsGodotObject() is { } track
            && track.Call("get_animation").AsGodotObject()?.Call("get_name").AsString() != "idle_loop")
        {
            return false;
        }

        if (_aura == null) Taunt(_clock);
        else Stance(_clock);
        return true;
    }

    private void Taunt(float t)
    {
        float reach = Reach.At(t);
        float curl = Curl.At(t);
        float wrist = Curl.At(t - 0.042f);
        _rig.Set(_cog, X, -84 * reach + 25 * curl);
        _rig.Set(_cog, Y, -55 * reach + 18 * curl);
        _rig.Set(_body, Rotation, 5 * reach - 3 * curl);
        _rig.Set(_head, Rotation, -15 * reach + 7 * wrist);
        _rig.Set(_axeArm, Rotation, 40 * reach);
        _rig.Set(_axeElbow, Rotation, -49 * reach);
        _rig.Set(_axe, Rotation, 16 * reach);
        _rig.Set(_hammerArm, Rotation, -57 * reach + 17 * curl);
        _rig.Set(_hammerElbow, Rotation, 66 * reach - 49 * curl - 12 * wrist);
        _rig.Set(_hammer, X, 168 * reach - 155 * wrist);
    }

    private void Stance(float t)
    {
        float gather = DrawIn.At(t);
        float spread = Open.At(t);
        float wrist = Open.At(t - 0.042f);
        float feet = MoveKit.Window(t, 0.98f, 2.36f, 0.18f, 0.28f);
        float tension = MoveKit.Window(t, Plant, 2.11f, 0.085f, 0.25f);
        float breath = Mathf.Sin(t * 8f) * tension;
        _rig.Set(_front, X, -366 * feet);
        _rig.Set(_back, X, 262 * feet);
        // Foreshorten the rear leg as the hip drops. Keep the toes planted under the shin.
        _rig.Set(_hip, ScaleX, -0.218f * spread);
        _rig.Set(_hip, ScaleY, -0.218f * spread);
        _rig.Set(_toes, Rotation, -8 * spread);
        _rig.Set(_front, Y, 102 * MoveKit.Window(t, 0.94f, Plant, 0.11f, 0.11f));
        _rig.Set(_back, Y, 65 * MoveKit.Window(t, 1f, Plant, 0.08f, 0.08f));
        _rig.Set(_cog, Y, Weight.At(t) + 11 * breath);
        _rig.Set(_cog, X, 52 * gather + 105 * spread);
        _rig.Set(_body, Rotation, 12 * gather + 4 * spread);
        _rig.Set(_head, Rotation, 9 * gather + 7 * spread - 9 * tension);
        _rig.Set(_axeArm, Rotation, -30 * gather + 91 * spread);
        _rig.Set(_axeElbow, Rotation, -24 * gather - 58 * wrist + 2 * breath);
        _rig.Set(_axe, Rotation, -31 * gather - 18 * wrist);
        _rig.Set(_hammerArm, Rotation, 20 * gather - 20 * spread);
        _rig.Set(_hammerElbow, Rotation, -28 * gather + 36 * wrist - 3 * breath);
        _aura!.Visible = tension > 0;
        _aura.Modulate = new Color(1, 1, 1, tension * (0.78f + 0.09f * Mathf.Sin(31 * t)));
        _embers!.Emitting = t >= Plant && t < Rest;
    }

    public void Stop()
    {
        _rig.Clear();
        _aura?.QueueFree();
    }
}
