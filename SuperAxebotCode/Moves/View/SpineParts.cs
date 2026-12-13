using Godot;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// Somebody else's Spine sprite, made ready to come apart: for every part of it a copy of the sprite that
/// shows only that part's pictures, held in the same pose, to be put exactly where the original stands and
/// shown at the moment the part comes off (the original then stops showing those pictures: <see cref="Hide"/>).
/// Which pictures make a part is given by whoever knows the rig, or else worked out from where the bones are.
///
/// The original's animation is stopped while this lives, so the copies and it stay in the same pose;
/// <see cref="Release"/> lets it go on, shows all its pictures again and takes the copies away.
/// </summary>
internal sealed class SpineParts
{
    public sealed class Part
    {
        public required Node2D Node;
        public required GodotObject Skeleton;
        public required GodotObject[] Slots; // the copy's pictures, all of them...
        public required bool[] Mine; // ...and which are this part
        public required int[] Members;
    }

    /// <summary>An Axebot's parts by the names of its pictures, from the feet up: the order they go in when
    /// it is pulled in feet first. The head is last; pictures nobody named go with the body.</summary>
    public static readonly string[][] AxebotFeetFirst =
    [
        ["bottom leg", "toe 4", "toe 3", "toe 2", "toe 1", "bottom foot"],
        ["top leg", "toe 5", "toe 6", "toe 7", "toe 8", "top foot", "toe 6 top layer", "leg joint"],
        ["hammer"],
        ["axe"],
        ["bottom arm fill", "bottom arm left"],
        ["arm 2"],
        ["arm upper left", "shoulder left"],
        ["top arm 1", "top shoulder", "shoulder joint"],
        ["bod", "tummy grate", "tummy glow", "hinges", "leg cover"],
        ["head", "head grates"]
    ];

    private static readonly StringName SetColor = "set_color";
    private static readonly StringName BeforePose = "before_world_transforms_change";
    private static readonly StringName[] PaintNames = ["normal_material", "additive_material", "multiply_material", "screen_material"];
    private static readonly Color Unseen = new(1f, 1f, 1f, 0f);

    private readonly Node2D _sprite;
    private readonly GodotObject[] _slots;
    private readonly GodotObject?[] _bones;
    private readonly Color[] _colours;
    private readonly bool[] _hidden;
    private readonly int[] _shadows;
    private readonly GodotObject? _state;
    private readonly float _pace;
    private int[] _head = []; // the head's pictures, when a head card is worn over them

    public List<Part> Parts { get; } = [];

    /// <summary>The original's own skeleton, for whoever wants to move its bones.</summary>
    public GodotObject Skeleton { get; }

    /// <summary>The middle of all of it, in the sprite's own space.</summary>
    public Vector2 Middle { get; }

    private SpineParts(Node2D sprite, GodotObject skeleton, GodotObject[] slots, GodotObject?[] bones, Color[] colours, int[] shadows,
        Vector2 middle)
    {
        _sprite = sprite;
        Skeleton = skeleton;
        _slots = slots;
        _bones = bones;
        _colours = colours;
        _hidden = new bool[slots.Length];
        _shadows = shadows;
        Middle = middle;
        _state = sprite.Call("get_animation_state").AsGodotObject();
        _pace = _state?.Call("get_time_scale").AsSingle() ?? 1f;
    }

    /// <summary>
    /// A sprite is taken apart in the pose it is caught in. Caught in the middle of a clip that plays once (a
    /// companion still dropping in, or in the middle of its own attack), that pose is wherever the clip has
    /// it: in mid-air, as often as not. This runs such a clip on to its end within <paramref name="within"/>
    /// seconds, and returns what to call when that time is up (its pace is put back). Null when there is
    /// nothing to wait for: it is not a Spine sprite, or it is in a clip that goes round, or at the end of one.
    /// </summary>
    public static Action? Hurry(Node2D sprite, float within)
    {
        if (!GodotObject.IsInstanceValid(sprite) || !sprite.HasMethod("get_animation_state")
            || sprite.Call("get_animation_state").AsGodotObject() is not { } state
            || state.Call("get_current", 0).AsGodotObject() is not { } playing
            || playing.Call("get_loop").AsBool())
        {
            return null;
        }

        float left = playing.Call("get_animation_end").AsSingle() - playing.Call("get_track_time").AsSingle();
        if (left < 0.04f)
        {
            return null;
        }

        float pace = state.Call("get_time_scale").AsSingle();
        state.Call("set_time_scale", Mathf.Max(pace, left / Mathf.Max(within, 0.01f)));
        return () =>
        {
            if (GodotObject.IsInstanceValid(state))
            {
                state.Call("set_time_scale", pace);
            }
        };
    }

    /// <summary>Null when it is not a Spine sprite or shows nothing.</summary>
    /// <param name="parent">What the copies are drawn on. They are left out of sight.</param>
    /// <param name="groups">The names of the pictures making up each part, in the order wanted; null works
    /// the parts out, outermost first and the middle last.</param>
    /// <param name="rest">Which of <paramref name="groups"/> takes the pictures nobody named.</param>
    /// <param name="most">No more parts than this.</param>
    /// <param name="each">Called for every copy before it poses itself, each frame: to move its bones.</param>
    public static SpineParts? Of(Node2D sprite, Node parent, string[][]? groups, int rest, int most, Action<Part>? each = null)
    {
        if (!ClassDB.ClassExists("SpineSprite") || !sprite.HasMethod("get_skeleton")
            || sprite.Call("get_skeleton").AsGodotObject() is not { } skeleton
            || sprite.Call("get_skeleton_data_res").AsGodotObject() is not { } data)
        {
            return null;
        }

        GodotObject[] slots = skeleton.Call("get_slots").AsGodotArray().Select(slot => slot.AsGodotObject()).ToArray();
        int count = slots.Length;
        string[] names = new string[count];
        Vector2[] places = new Vector2[count];
        GodotObject?[] bones = new GodotObject?[count];
        Color[] colours = new Color[count];
        List<int> usable = [];
        List<int> shadows = [];
        // A head card worn over the head (HeadMount) keeps the head's own pictures see-through: they are a
        // part all the same, and its copy wears the card.
        bool card = HeadMount.WornOn(sprite);
        List<int> head = [];
        for (int i = 0; i < count; i++)
        {
            GodotObject slot = slots[i];
            names[i] = slot.Call("get_data").AsGodotObject()?.Call("get_name").AsString() ?? "";
            colours[i] = slot.Call("get_color").AsColor();
            bool worn = card && HeadMount.Slots.Contains(names[i]);
            if (slot.Call("get_attachment").AsGodotObject() == null || (colours[i].A < 0.02f && !worn))
            {
                continue;
            }

            if (worn)
            {
                head.Add(i);
            }

            if (names[i].Contains("shadow", StringComparison.OrdinalIgnoreCase))
            {
                // Its shadow is no part of it.
                shadows.Add(i);
                continue;
            }

            if (slot.Call("get_bone").AsGodotObject() is { } bone)
            {
                bones[i] = bone;
                places[i] = new Vector2(bone.Call("get_world_x").AsSingle(), bone.Call("get_world_y").AsSingle());
                usable.Add(i);
            }
        }

        if (usable.Count == 0)
        {
            return null;
        }

        List<List<int>> parts = groups == null ? [] : Named(groups, rest, names, usable);
        if (parts.Count < 3)
        {
            parts = Clustered(places, usable, most);
        }

        // Fewer wanted than there are: neighbours in the list go as one.
        for (int at = 0; parts.Count > most && parts.Count > 1;)
        {
            if (at + 1 >= parts.Count - 1)
            {
                at = 0;
            }

            parts[at].AddRange(parts[at + 1]);
            parts.RemoveAt(at + 1);
            at += 2;
        }

        Vector2 middle = usable.Aggregate(Vector2.Zero, (sum, slot) => sum + places[slot]) / usable.Count;
        SpineParts made = new(sprite, skeleton, slots, bones, colours, shadows.ToArray(), middle) { _head = head.ToArray() };

        // The pose it is caught in: its animation and how far into it, held still from now on.
        string animation = "";
        float into = 0f;
        if (made._state?.Call("get_current", 0).AsGodotObject() is { } playing)
        {
            animation = playing.Call("get_animation").AsGodotObject()?.Call("get_name").AsString() ?? "";
            into = playing.Call("get_track_time").AsSingle();
        }

        made._state?.Call("set_time_scale", 0f);
        foreach (List<int> members in parts)
        {
            if (ClassDB.Instantiate("SpineSprite").AsGodotObject() is not Node2D copy)
            {
                break;
            }

            copy.Call("set_skeleton_data_res", data);
            CopyPaint(sprite, copy);
            // Paint given picture by picture (the game's scenes and the workshop both do it with these helpers).
            foreach (Node child in sprite.GetChildren())
            {
                if (child.IsClass("SpineSlotNode") && ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is Node2D helper)
                {
                    helper.Set("slot_name", child.Get("slot_name"));
                    CopyPaint(child, helper);
                    if (members.Any(i => names[i] == child.Get("slot_name").AsString()))
                        DollMount.CopyPiece(child, helper);
                    copy.AddChild(helper);
                }
            }

            GodotObject? state = copy.Call("get_animation_state").AsGodotObject();
            if (animation != "" && state != null)
            {
                state.Call("set_animation", animation, true, 0).AsGodotObject()?.Call("set_track_time", into);
                state.Call("set_time_scale", 0f);
            }

            if (copy.Call("get_skeleton").AsGodotObject() is not { } copied)
            {
                copy.QueueFree();
                continue;
            }

            Part part = new()
            {
                Node = copy,
                Skeleton = copied,
                Slots = copied.Call("get_slots").AsGodotArray().Select(slot => slot.AsGodotObject()).ToArray(),
                Mine = new bool[count],
                Members = members.ToArray()
            };
            foreach (int slot in members)
            {
                part.Mine[slot] = true;
            }

            if (members.Any(head.Contains))
            {
                HeadMount.CopyTo(sprite, copy);
            }

            // Out of sight until it comes off: the first frame it would show the whole of the original.
            copy.Modulate = Unseen;
            copy.Connect(BeforePose, Callable.From((GodotObject _) =>
            {
                each?.Invoke(part);
                for (int i = 0; i < part.Slots.Length && i < part.Mine.Length; i++)
                {
                    if (!part.Mine[i])
                    {
                        part.Slots[i].Call(SetColor, Unseen);
                    }
                }
            }));
            parent.AddChild(copy);
            copy.GlobalTransform = sprite.GlobalTransform;
            made.Parts.Add(part);
        }

        return made;
    }

    /// <summary>Where a part is right now on the original, bones moved by hand and all, in the sprite's own
    /// space: the middle of the bones its pictures hang on.</summary>
    public Vector2 Where(Part part)
    {
        Vector2 sum = Vector2.Zero;
        int counted = 0;
        foreach (int slot in part.Members)
        {
            if (_bones[slot] is { } bone)
            {
                sum += new Vector2(bone.Call("get_world_x").AsSingle(), bone.Call("get_world_y").AsSingle());
                counted++;
            }
        }

        return counted == 0 ? Middle : sum / counted;
    }

    /// <summary>From now on the original does not show this part.</summary>
    public void Hide(Part part)
    {
        foreach (int slot in part.Members)
        {
            _hidden[slot] = true;
        }

        if (part.Members.Any(_head.Contains) && GodotObject.IsInstanceValid(_sprite) && HeadMount.Of(_sprite) is { } card)
        {
            card.Away = true;
        }
    }

    /// <summary>Call each frame once the original's animation has posed it: keeps the parts that have come
    /// off out of sight, and its shadow as faint as told.</summary>
    public void Push(float shadow)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_hidden[i])
            {
                _slots[i].Call(SetColor, Unseen);
            }
        }

        foreach (int slot in _shadows)
        {
            Color colour = _colours[slot];
            _slots[slot].Call(SetColor, new Color(colour, colour.A * shadow));
        }
    }

    /// <summary>The original as it was, its animation running again; the copies gone.</summary>
    public void Release()
    {
        if (GodotObject.IsInstanceValid(_sprite))
        {
            _state?.Call("set_time_scale", _pace);
            if (_head.Length > 0 && HeadMount.Of(_sprite) is { } card)
            {
                card.Away = false;
            }

            for (int i = 0; i < _slots.Length; i++)
            {
                if (_hidden[i] || _shadows.Contains(i))
                {
                    _slots[i].Call(SetColor, _colours[i]);
                }
            }
        }

        foreach (Part part in Parts)
        {
            if (GodotObject.IsInstanceValid(part.Node))
            {
                part.Node.QueueFree();
            }
        }

        Parts.Clear();
    }

    private static void CopyPaint(GodotObject from, GodotObject to)
    {
        foreach (StringName paint in PaintNames)
        {
            Variant material = from.Get(paint);
            if (material.VariantType == Variant.Type.Object && material.AsGodotObject() != null)
            {
                to.Set(paint, material);
            }
        }
    }

    /// <summary>The parts as somebody who knows the rig named them.</summary>
    private static List<List<int>> Named(string[][] groups, int rest, string[] names, List<int> usable)
    {
        List<List<int>> parts = [];
        List<int>? takesRest = null;
        HashSet<int> taken = [];
        for (int i = 0; i < groups.Length; i++)
        {
            string[] group = groups[i];
            List<int> part = usable.Where(slot => group.Contains(names[slot]) && taken.Add(slot)).ToList();
            if (part.Count > 0)
            {
                parts.Add(part);
                if (i == rest)
                {
                    takesRest = part;
                }
            }
        }

        if (parts.Count > 0)
        {
            (takesRest ?? parts[^1]).AddRange(usable.Where(slot => !taken.Contains(slot)));
        }

        return parts;
    }

    /// <summary>The parts worked out: pictures whose bones are near each other go together. Outermost first,
    /// the middle last.</summary>
    private static List<List<int>> Clustered(Vector2[] places, List<int> usable, int most)
    {
        Vector2 middle = usable.Aggregate(Vector2.Zero, (sum, slot) => sum + places[slot]) / usable.Count;
        List<Vector2> seeds = [places[usable.MaxBy(slot => places[slot].DistanceSquaredTo(middle))]];
        while (seeds.Count < most)
        {
            int far = usable.MaxBy(slot => seeds.Min(seed => seed.DistanceSquaredTo(places[slot])));
            if (seeds.Min(seed => seed.DistanceSquaredTo(places[far])) < 60f * 60f)
            {
                break;
            }

            seeds.Add(places[far]);
        }

        List<List<int>> parts = seeds.Select(_ => new List<int>()).ToList();
        foreach (int slot in usable)
        {
            int nearest = 0;
            for (int i = 1; i < seeds.Count; i++)
            {
                if (seeds[i].DistanceSquaredTo(places[slot]) < seeds[nearest].DistanceSquaredTo(places[slot]))
                {
                    nearest = i;
                }
            }

            parts[nearest].Add(slot);
        }

        Vector2 Middle(List<int> part) => part.Aggregate(Vector2.Zero, (sum, slot) => sum + places[slot]) / part.Count;
        return parts.Where(part => part.Count > 0).OrderByDescending(part => Middle(part).DistanceSquaredTo(middle)).ToList();
    }
}
