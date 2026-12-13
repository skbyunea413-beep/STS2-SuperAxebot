using Godot;
using static SuperAxebot.SuperAxebotCode.Moves.View.BonePuppet.Channel;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>최종 출력. One leisurely pass over the head with the axe, at piston speed with the other arm.</summary>
public sealed class FinalOutputRush : IAxebotMove
{
    private const float First = 0.35f;
    private const float Beat = 0.112f;
    private const float Recovery = 0.48f;
    private static readonly MoveCurve Step = new(new(0, 0), new(0.1f, -0.04f), new(0.32f, 1, Ease.Out));
    private static readonly MoveCurve Brow = new(new(0, 0), new(0.19f, 14), new(0.39f, -7), new(0.72f, -35), new(0.89f, -29));
    private static readonly MoveCurve Comb = new(new(0, 0), new(0.12f, 17), new(0.39f, -38),
        new(0.53f, -50), new(0.82f, -119), new(1.02f, -143, Ease.Out));
    private static readonly MoveCurve Wrist = new(new(0, 0), new(0.12f, -18), new(0.36f, -40),
        new(0.56f, -26), new(0.82f, 18), new(1.02f, 32));
    private static readonly MoveCurve Blade = new(new(0, 0), new(0.38f, -45), new(0.57f, -77),
        new(0.84f, -65), new(1.02f, -38));

    private readonly Node2D _sprite;
    private readonly BonePuppet _rig;
    private readonly int _body, _head, _axeArm, _axeElbow, _axe, _hammerArm, _hammerElbow, _shaft;
    private readonly Node2D _fx = new() { ZIndex = 3, Visible = false };
    private readonly ImpactFx _impact;
    private readonly Sprite2D _shine, _cross;
    private Vector2 _home, _travel;
    private float _aim;
    private int _hits, _beats, _next;
    public event Action<bool>? Struck;
    public bool Playing { get; private set; }
    public float Clock { get; private set; }
    public float LastImpact => First + (_beats - 1) * Beat + 0.065f;

    public FinalOutputRush(Node2D sprite, BonePuppet rig, MoveArt art)
    {
        _sprite = sprite;
        _rig = rig;
        _body = rig.Bone("body");
        _head = rig.Bone("head");
        _axeArm = rig.Bone("arm_upper_r");
        _axeElbow = rig.Bone("arm_lower_r");
        _axe = rig.Bone("axe");
        _hammerArm = rig.Bone("arm_upper_l");
        _hammerElbow = rig.Bone("arm_lower_l");
        _shaft = rig.Bone("hammer_extension");
        sprite.AddChild(_fx);
        _impact = new ImpactFx(_fx, art);
        CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _shine = new Sprite2D { Texture = art.Streak, Material = add };
        _cross = new Sprite2D { Texture = art.Streak, Material = add };
        _fx.AddChild(_shine);
        _fx.AddChild(_cross);
    }

    public void SetColours(FurnacePalette palette)
    {
        _impact.SetColours(palette);
        _shine.Modulate = _cross.Modulate = palette.Hot;
    }

    public void Start(Vector2 target, int count)
    {
        _hits = Math.Max(1, count);
        _beats = Math.Max(8, _hits);
        _next = 0;
        _home = _sprite.Position;
        Vector2 local = _sprite.ToLocal(target);
        _travel = _sprite.Transform.BasisXform(new Vector2(local.X + 1620f, 0));
        _aim = Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(local.Y + 1750f, 1500f)), -22f, 27f);
        Clock = 0;
        Playing = true;
        _fx.Visible = true;
    }

    private float Contact(int beat) => beat >= _beats - 1 ? LastImpact : First + Beat * beat;

    // A low-X play still gets the whole flurry. Only X of the contacts carry the card's damage.
    public float DamageTime(int hit) => _hits == 1 ? LastImpact
        : Contact(Mathf.RoundToInt((float)hit / (_hits - 1) * (_beats - 1)));

    public void Pose(float delta)
    {
        if (!Playing) return;
        Clock += delta;
        float t = Clock;
        float after = t - LastImpact;
        if (after >= Recovery)
        {
            Stop();
            return;
        }

        float hold = 1 - MoveCurve.Shape((after - 0.13f) / 0.33f, Ease.InOut);
        float step = Step.At(t) * hold;
        float hop = MoveKit.Window(t, 0.1f, 0.32f, 0.11f, 0.11f)
            + MoveKit.Window(after, 0.13f, 0.46f, 0.16f, 0.17f);
        _sprite.Position = _home + _travel * step + _sprite.Transform.BasisXform(Vector2.Up * (hop * 130f));

        // Hold the chin up through the last hammer stroke. Turn edge-on behind the rising axe.
        float turn = MoveCurve.Shape((t - 0.24f) / 0.21f, Ease.InOut)
            * (1 - MoveCurve.Shape((after - 0.18f) / 0.19f, Ease.InOut));
        float lean = -7f * step + 10f * MoveKit.Window(t, 0, 0.29f, 0.12f, 0.17f);
        _rig.Set(_body, Rotation, lean);
        _rig.Set(_head, Rotation, Brow.At(t) * hold - lean);
        _rig.Set(_head, ScaleY, -1.94f * turn);
        _rig.Set(_head, X, 65f * turn);
        _rig.Set(_axeArm, Rotation, Comb.At(t) * hold - lean);
        _rig.Set(_axeElbow, Rotation, Wrist.At(t) * hold);
        _rig.Set(_axe, Rotation, Blade.At(t) * hold);

        // Cock, punch, hang for one frame, recoil. Leave a longer gap before the emphatic last hit.
        int beat = Mathf.Clamp(Mathf.FloorToInt((t - First + 0.06f) / Beat), 0, _beats - 1);
        // Snap to full extension even if a fast frame stepped over the contact pose.
        if (_next < _beats && t >= Contact(_next))
        {
            while (_next + 1 < _beats && t >= Contact(_next + 1)) _next++;
            beat = _next;
        }
        float offset = t - Contact(beat);
        bool last = beat == _beats - 1;
        float thrust = MoveCurve.Shape(1 + offset / (last ? 0.085f : 0.052f), Ease.InOut)
            * (1 - MoveCurve.Shape((offset - (last ? 0.11f : 0.025f)) / (last ? 0.17f : 0.04f), Ease.InOut));
        if (beat == _next && offset >= 0) thrust = 1;
        float ready = MoveCurve.Shape(t / 0.23f, Ease.Out) * hold;
        float aim = _aim + (last ? 0 : (beat % 3 - 1) * 7f);
        _rig.Set(_hammerArm, Rotation, (47f - lean) * ready + (-98f + aim) * thrust);
        _rig.Set(_hammerElbow, Rotation, -52f * ready + 118f * thrust);
        _rig.Set(_shaft, X, (last ? 330f : 235f) * thrust);
        _impact.Update(delta);
    }

    public void Draw()
    {
        if (!Playing) return;
        if (_next < _beats && Clock >= Contact(_next))
        {
            bool last = ++_next == _beats;
            _impact.Fire(_rig.Where(_shaft) + Vector2.Left * 90f, Vector2.Left, last ? 0.62f : 0.24f);
            Struck?.Invoke(last);
        }
        float wink = MoveKit.Window(Clock, 0.84f, 1.12f, 0.055f, 0.225f);
        _shine.Position = _cross.Position = _rig.Where(_head) + new Vector2(120, -340);
        _shine.Rotation = -1.36f;
        _cross.Rotation = 0.21f;
        _shine.Scale = new Vector2(2.8f, 7f) * wink;
        _cross.Scale = new Vector2(2.3f, 3.2f) * wink;
    }

    public void Stop()
    {
        if (!Playing) return;
        Playing = false;
        _sprite.Position = _home;
        _rig.Clear();
        _impact.Hide();
        _fx.Visible = false;
    }
}
