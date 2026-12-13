using Godot;
using static SuperAxebot.SuperAxebotCode.Moves.View.BonePuppet.Channel;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>Loop the duet until play resumes. Time is shared, even when the two Spine
/// sprites update in a different order. Never participates in move completion or hit timing.</summary>
internal sealed class IdleDuet
{
    private const string BeforePose = "before_world_transforms_change";
    private const float LeadIn = 0.16f;
    private const float Phrase = 1.8f;
    private readonly Node2D _hero, _buddy;
    private readonly BonePuppet _puppet;
    private readonly Func<bool> _sameTurn, _free;
    private readonly float _delay;
    private float _quiet, _time;
    private Dancer? _lead, _partner;
    private Callable _hook;

    public IdleDuet(Node2D hero, BonePuppet puppet, Node2D buddy, Func<bool> sameTurn, Func<bool> free, float delay)
    {
        _hero = hero;
        _puppet = puppet;
        _buddy = buddy;
        _sameTurn = sameTurn;
        _free = free;
        _delay = delay;
    }

    private static bool Idle(Node2D sprite) =>
        sprite.Call("get_animation_state").AsGodotObject()?.Call("get_current", 0).AsGodotObject()
            ?.Call("get_animation").AsGodotObject()?.Call("get_name").AsString() == "idle_loop";

    public bool Tick(float delta, bool occupied)
    {
        if (!GodotObject.IsInstanceValid(_buddy) || !_buddy.IsInsideTree() || _buddy.IsQueuedForDeletion()
            || !_sameTurn()) return false;

        if (occupied || !_free() || !_hero.IsVisibleInTree() || !_buddy.IsVisibleInTree()
            || !Idle(_hero) || !Idle(_buddy))
        {
            _quiet = 0f;
            return _lead == null;
        }

        if (_lead == null)
        {
            _quiet += delta;
            if (_quiet < _delay) return true;
            if (_buddy.Call("get_skeleton").AsGodotObject() is not { } skeleton) return false;
            _lead = new Dancer(_hero, _puppet);
            _partner = new Dancer(_buddy, new BonePuppet(skeleton));
            _hook = Callable.From((GodotObject _) =>
            {
                if (_partner == null) return;
                _partner.Pose(_time);
                _partner.Rig.Push();
            });
            _buddy.Connect(BeforePose, _hook);
        }

        _time += delta;
        // Enter only once. Wrap both dancers on the same downbeat, keeping the
        // fractional frame so the tempo stays steady over many repeats.
        if (_time >= LeadIn + Phrase) _time = LeadIn + (_time - LeadIn) % Phrase;
        _lead.Pose(_time);
        return true;
    }

    public void Stop()
    {
        if (_partner == null) return;
        _lead?.RemoveFlash();
        _partner.RemoveFlash();
        _puppet.Clear();
        if (GodotObject.IsInstanceValid(_buddy))
        {
            if (_buddy.IsConnected(BeforePose, _hook)) _buddy.Disconnect(BeforePose, _hook);
            if (_buddy.IsInsideTree())
            {
                _partner.Rig.Clear();
                _partner.Rig.Push();
            }
        }
        _partner = null;
    }

    // The source has 44 exposures at 25 Hz. Frame 6 lasts two ticks.
    // Land on ticks 1, 12, 23, 34 and 45. The peaks hold for four ticks.
    private static readonly MoveCurve Rise = new(new(0, 0), new(1, 0.49f, Ease.Linear),
        new(2, 0.73f, Ease.Linear), new(4, 1, Ease.Out), new(8, 1),
        new(10, 0.49f, Ease.In), new(11, 0, Ease.Linear));
    private static readonly MoveCurve Lift = new(new(1, 0), new(2, 0.58f), new(4, 1),
        new(8, 1), new(9, 0.46f), new(10, 0.42f), new(11, 0));
    private static readonly MoveCurve Shift = new(new(0, -1), new(7, -1), new(11, 1),
        new(18, 1), new(22, -1));

    // Offsets for the two shoulders, elbows and the near wrist. Reach, sweep across,
    // throw elbows out, then tuck and curl. The last pose is the loop seam.
    private readonly record struct Arms(float Axe, float Elbow, float Wrist, float Hammer, float Forearm);
    private static readonly (float Tick, Arms Pose)[] Keys =
    [
        (0,  new(83, -25, -17, -36, 71)),
        (2,  new(70, -20, -19, -51, 65)),
        (3,  new(28, -36, -13, -72, 46)),
        (5,  new(-23, 19, 16, -77, 47)),
        (8,  new(-23, 19, 16, -77, 47)),
        (10, new(-41, 41, 19, -49, 54)),
        (12, new(-49, 57, 20, -44, 53)),
        (14, new(-41, 67, 24, -63, 50)),
        (16, new(-30, 55, 10, -78, 68)),
        (19, new(-30, 55, 10, -78, 68)),
        (20, new(16, 27, 8, -74, 71)),
        (22, new(80, -17, -20, -30, 90)),
        (23, new(85, -18, -20, -34, 88)),
        (27, new(122, -13, 3, -79, 133)),
        (30, new(122, -13, 3, -79, 133)),
        (32, new(76, 0, -15, -33, 122)),
        (34, new(34, -8, 7, 25, 93)),
        (36, new(22, 10, 8, 24, 88)),
        (38, new(33, -63, 7, -6, -30)),
        (41, new(33, -63, 7, -6, -30)),
        (43, new(43, -23, 10, 16, 80)),
        (45, new(83, -25, -17, -36, 71))
    ];

    private static Arms At(float t)
    {
        for (int i = 1; i < Keys.Length; i++)
        {
            var (end, b) = Keys[i];
            if (t > end) continue;
            var (start, a) = Keys[i - 1];
            float u = MoveCurve.Shape((t - start) / (end - start), Ease.InOut);
            return new(Mathf.Lerp(a.Axe, b.Axe, u), Mathf.Lerp(a.Elbow, b.Elbow, u),
                Mathf.Lerp(a.Wrist, b.Wrist, u), Mathf.Lerp(a.Hammer, b.Hammer, u),
                Mathf.Lerp(a.Forearm, b.Forearm, u));
        }
        return Keys[^1].Pose;
    }

    private sealed class Dancer(Node2D sprite, BonePuppet rig)
    {
        public BonePuppet Rig => rig;
        private readonly int _hip = rig.Bone("cog"), _body = rig.Bone("body"), _head = rig.Bone("head");
        private readonly int _near = rig.Bone("leg_ik_r"), _far = rig.Bone("leg_l_ik");
        private readonly int _upper = rig.Bone("arm_upper_r"), _lower = rig.Bone("arm_lower_r"), _axe = rig.Bone("axe");
        private readonly int _hammer = rig.Bone("arm_upper_l"), _elbow = rig.Bone("arm_lower_l");

        private readonly int _shaft = rig.Bone("hammer_extension");
        private readonly ShapeBatch _sparks = new();
        private Node2D? _flash;
        private int _clink;
        private float _age;
        private Vector2? _origin;

        public void RemoveFlash()
        {
            if (_flash == null || !GodotObject.IsInstanceValid(_flash)) return;
            _flash.Hide();
            _flash.QueueFree();
        }

        // The heads meet on the way into the two claps, before the knees bottom out.
        private void Clink(float tick)
        {
            int beat = tick >= 33.25f ? 2 : 1;
            _age = (tick - (beat == 1 ? 9.75f : 33.25f)) * 0.04f;
            if (_age < 0f || _age >= 0.18f)
            {
                _flash?.Hide();
                return;
            }
            if (_flash == null)
            {
                _flash = new Node2D { ZIndex = 1 };
                _flash.Draw += DrawClink;
                sprite.AddChild(_flash);
            }
            if (_clink != beat)
            {
                _clink = beat;
                _origin = null;
            }
            _flash.Show();
            _flash.QueueRedraw();
        }

        private void DrawClink()
        {
            // Read the finished Spine pose once. The sparks stay where contact happened.
            Vector2 blade = rig.Where(_axe) + rig.Along(_axe) * 340f;
            Vector2 at = _origin ??= blade.Lerp(rig.Where(_shaft), 0.52f);
            float p = Mathf.Clamp(_age / 0.18f, 0f, 1f);
            float flash = 1f - MoveCurve.Shape((_age - 0.024f) / 0.065f, Ease.Out);
            Color ice = new(0.65f, 0.85f, 1f);
            if (flash > 0)
            {
                _sparks.Halo(at, 0f, 295f * flash, new Color(ice, 0.89f), new Color(ice, 0f));
                for (int i = 0; i < 2; i++)
                {
                    Vector2 ray = Vector2.FromAngle(-0.36f + i * Mathf.Pi * 0.5f);
                    Vector2 tip = ray * ((i == 0 ? 280f : 193f) * flash);
                    Vector2 w = ray.Orthogonal() * (37f * flash);
                    _sparks.Quad(at + tip, at + w, at - tip, at - w, Colors.White);
                }
            }
            for (int i = 0; i < 8; i++)
            {
                Vector2 dir = Vector2.FromAngle(i * 2.4f + _clink * 0.61f);
                float reach = 330f + (i * 137 % 302);
                float size = 1f - p;
                Vector2 center = at + dir * (reach * MoveCurve.Shape(p, Ease.Out)) + Vector2.Down * (78f * p * p);
                Vector2 tip = dir * ((i % 3 == 0 ? 156f : 84f) * size);
                Vector2 w = dir.Orthogonal() * (22f * size);
                _sparks.Quad(center + tip, center + w, center - tip, center - w,
                    new Color(i % 3 == 0 ? Colors.White : ice, 1f - p * p));
            }
            _sparks.Flush(_flash!);
        }

        public void Pose(float time)
        {
            float t = Mathf.Clamp((time - LeadIn) * 25f, 0f, 45f);
            Clink(t);
            float blend = MoveCurve.Shape(time / LeadIn, Ease.InOut);
            float step = Mathf.Max(0, t - 1);
            float beat = step % 11f;
            float side = Shift.At(step % 22f);
            float rise = Rise.At(beat);
            float lift = Lift.At(beat);
            bool right = step % 22f < 11f;
            float lean = -side * (9f + 6f * rise);
            rig.Set(_hip, X, -side * (168f + 172f * rise) * blend);
            rig.Set(_hip, Y, (-395f + 534f * rise) * blend);
            rig.Set(_body, Rotation, lean * blend);
            // The eyes look back over the planted leg on beats two and four.
            // Turn through a narrow profile without collapsing the helmet.
            float turn = Shift.At((step + 0.65f) % 22f);
            float profile = MathF.CopySign(Mathf.Max(0.36f, Mathf.Abs(turn)), -turn);
            rig.Set(_head, Rotation, (side * 17f + (1f - rise) * 10f) * blend);
            rig.Set(_head, ScaleY, (profile - 1f) * blend);
            rig.Set(_near, Y, right ? 0 : 820f * lift * blend);
            rig.Set(_far, Y, right ? 792f * lift * blend : 0);
            rig.Set(_near, X, (119f + (right ? 0 : 82f * lift)) * blend);
            rig.Set(_far, X, (-119f + (right ? 172f * lift : 0)) * blend);

            Arms arms = At(t), hands = At((t + 45f - 0.48f) % 45f);
            rig.Set(_upper, Rotation, (arms.Axe - lean) * blend);
            rig.Set(_lower, Rotation, hands.Elbow * blend);
            rig.Set(_axe, Rotation, hands.Wrist * blend);
            rig.Set(_hammer, Rotation, (arms.Hammer - lean) * blend);
            rig.Set(_elbow, Rotation, hands.Forearm * blend);
        }
    }
}
