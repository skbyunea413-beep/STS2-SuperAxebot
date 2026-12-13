using Godot;

namespace SuperAxebot.SuperAxebotCode.Workshop.View;

/// <summary>
/// A replacement head on an Axebot Spine sprite. The head is a flat picture on a card (art/tools/cut_heads.py
/// makes them): every card is the same size, with the middle of the collar's underside at the same spot and
/// the collar the same width, so one set of numbers seats any of them where the Axebot's own collar is.
///
/// The card hangs under one of the Spine add-on's own helper nodes on the head's slot, so it rides the head's
/// bone through every animation and is drawn where the head is in the pile: an arm passing in front of the
/// head still passes in front. The Axebot's own head is made see-through while a card is worn.
/// </summary>
public sealed class HeadMount
{
    /// <summary>The head's own pictures: the head itself and the glowing grates on its face.</summary>
    public static readonly string[] Slots = ["head", "head grates"];

    /// <summary>The spot on a card that lands on the body: the middle of the collar's underside.</summary>
    public static readonly Vector2 CardSeat = new(480f, 770f);

    // The numbers below are for the idle loop's first frame, in the rig's own space (the rig faces left, y is
    // down). They are turned into the head bone's own terms once; from then on the card follows the bone.

    /// <summary>Where the head slot's helper node sits on that frame.</summary>
    public static readonly Transform2D Rest = new(Mathf.DegToRad(-104.54f), new Vector2(58.51f, -1935.1f));

    /// <summary>Where the card's seat goes.</summary>
    public static readonly Vector2 SeatAt = new(58.5f, -1822f);

    /// <summary>How far the card leans forward, in degrees, as the Axebot's own collar does.</summary>
    private const float Lean = 12f;

    /// <summary>Rig units per card pixel.</summary>
    private const float Size = 2.45f;

    private static readonly StringName SlotName = "slot_name";
    private static readonly StringName FindSlot = "find_slot";
    private static readonly StringName GetSkeleton = "get_skeleton";
    private static readonly StringName SetColor = "set_color";

    private static readonly Dictionary<ulong, HeadMount> Known = [];

    private readonly Node2D _sprite;
    private readonly GodotObject?[] _slots;
    private readonly ShaderMaterial? _paint;
    private Node2D? _node;
    private Sprite2D? _picture;
    private float _drop;
    private float _lean = Lean;
    private bool _mirrored;
    private static readonly StringName GetScaleY = "get_scale_y";

    /// <param name="sprite">The SpineSprite showing the Axebot.</param>
    /// <param name="skeleton">Its skeleton.</param>
    /// <param name="paint">The head's paint (<see cref="AxebotPainter.HeadMaterial"/>), so a card takes the
    /// head's colour.</param>
    public HeadMount(Node2D sprite, GodotObject skeleton, ShaderMaterial? paint)
    {
        _sprite = sprite;
        _paint = paint;
        // Asked for once: the runtime hands out a new wrapper object each time.
        _slots = Slots.Select(name => skeleton.Call(FindSlot, name).AsGodotObject()).ToArray();
        // A SpineSlotNode follows rotation and unsigned scale. Restore the sign when the
        // head turns away in Final Output, even for a helmet or a full costume.
        if (_slots[0]?.Call("get_bone").AsGodotObject() is { } bone)
        {
            sprite.Connect("world_transforms_changed", Callable.From((GodotObject _) =>
            {
                if (_picture == null) return;
                bool mirrored = bone.Call(GetScaleY).AsSingle() < 0;
                if (_mirrored == mirrored) return;
                _mirrored = mirrored;
                Place();
            }));
        }
    }

    /// <summary>A mount on a sprite nobody else looks after (the character in a fight): it keeps the Axebot's
    /// own head hidden by itself. Null without the Spine add-on.</summary>
    public static HeadMount? Attach(Node2D sprite, ShaderMaterial? paint)
    {
        if (!sprite.HasMethod(GetSkeleton) || sprite.Call(GetSkeleton).AsGodotObject() is not { } skeleton)
        {
            return null;
        }

        HeadMount mount = new(sprite, skeleton, paint);
        // After the animation has posed everything and before the runtime works out the result.
        sprite.Connect("before_world_transforms_change", Callable.From((GodotObject _) => mount.Push(true)));
        ulong id = sprite.GetInstanceId();
        Known[id] = mount;
        sprite.TreeExited += () => Known.Remove(id);
        return mount;
    }

    /// <summary>The mount hung on this sprite by <see cref="Attach"/>, if any.</summary>
    public static HeadMount? Of(Node2D sprite) => Known.GetValueOrDefault(sprite.GetInstanceId());

    /// <summary>True when this sprite wears a card: its own head pictures are see-through then, which is no
    /// sign that it has no head.</summary>
    public static bool WornOn(Node2D sprite) => Of(sprite) is { Worn: true };

    /// <summary>Puts the card one sprite wears on a copy of that sprite too (a move that takes the sprite apart
    /// makes such copies, and the head that flies off must be the one that was worn). Null when no card is
    /// worn.</summary>
    public static HeadMount? CopyTo(Node2D from, Node2D copy)
    {
        if (Of(from) is not { _picture.Texture: { } card } worn)
        {
            return null;
        }

        HeadMount? made = Attach(copy, worn._paint);
        made?.Wear(card, worn._lean);
        return made;
    }

    /// <summary>True while a card is worn.</summary>
    public bool Worn => _picture != null;

    /// <summary>True puts the worn card out of sight without taking it off (the head is gone for now: 블랙홀
    /// 형상). The Axebot's own head stays hidden too, as it is while a card is worn.</summary>
    public bool Away { get; set; }

    /// <summary>Wears a card; null puts the Axebot's own head back. The card is drawn facing right and is
    /// turned round with the rest of the body.</summary>
    public void Wear(Texture2D? card, float lean = Lean)
    {
        _lean = lean;
        if (card == null)
        {
            _picture?.QueueFree();
            _picture = null;
            return;
        }

        Prepare();
        if (_node == null)
        {
            return;
        }

        if (_picture == null)
        {
            _picture = new Sprite2D { Centered = false, Offset = -CardSeat, Material = _paint };
            _node.AddChild(_picture);
        }

        _picture.Texture = card;
        Place();
    }

    /// <summary>Hangs the helper node on the sprite ahead of time. The Spine runtime re-sorts its pictures when
    /// one is added, a hitch better spent while the screen opens than at the first change of head.</summary>
    public void Prepare()
    {
        if (_node != null || !ClassDB.ClassExists("SpineSlotNode") || ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is not Node2D node)
        {
            return;
        }

        node.Set(SlotName, Slots[0]);
        if (_paint != null)
        {
            // The painter has a helper of its own on this picture, and with two helpers on one picture the
            // runtime takes its material from each in turn, frame by frame: without the paint here too, the
            // head showed painted on one frame and in factory colours on the next.
            node.Set("normal_material", _paint);
        }

        _sprite.AddChild(node);
        _node = node;
    }

    /// <summary>Holds the card above its seat: 1 is lifted clear and a little swollen, 0 is seated.</summary>
    public void SetDrop(float amount)
    {
        _drop = amount;
        Place();
    }

    /// <summary>Call every frame once the animation has posed the sprite. Hides the Axebot's own head while a
    /// card is worn and shows it again afterwards.</summary>
    /// <param name="whole">False while the sprite shows something else alone (a loose arm): the head's own
    /// pictures are then left as they are and the card is put away.</param>
    public void Push(bool whole)
    {
        if (_picture != null)
        {
            _picture.Visible = whole && !Away;
        }

        if (!whole)
        {
            return;
        }

        Color tint = _picture != null ? new Color(1f, 1f, 1f, 0f) : Colors.White;
        foreach (GodotObject? slot in _slots)
        {
            slot?.Call(SetColor, tint);
        }
    }

    private void Place()
    {
        if (_picture == null)
        {
            return;
        }

        // The card is drawn facing right and the rig faces left: mirrored, then leant the way the collar leans.
        float lean = Mathf.DegToRad(_lean);
        Transform2D seat = new(
            new Vector2(-Mathf.Cos(lean), Mathf.Sin(lean)) * Size,
            new Vector2(Mathf.Sin(lean), Mathf.Cos(lean)) * Size,
            SeatAt);
        // In the card's own terms, with the seat at the origin: up is -y.
        float swell = 1f + 0.1f * _drop;
        Transform2D lifted = new(new Vector2(swell, 0f), new Vector2(0f, swell), new Vector2(0f, -70f * _drop));
        Transform2D local = Rest.AffineInverse() * seat * lifted;
        _picture.Transform = _mirrored ? new Transform2D(Vector2.Right, Vector2.Up, Vector2.Zero) * local : local;
    }
}
