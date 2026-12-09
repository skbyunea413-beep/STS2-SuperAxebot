using Godot;

namespace SuperAxebot.SuperAxebotCode.Workshop.View;

/// <summary>
/// Grafts borrowed monster arms onto an existing Axebot Spine sprite (the character in combat), without touching
/// bone positions or other arm slots so combat animations (<c>attack</c>, <c>die</c>, <c>RocketPunch</c>, etc.)
/// keep driving the arm normally while the grafted weapon head rides the <c>axe</c> and <c>hammer_extension</c>
/// bones in the right draw order.
/// </summary>
public sealed class ArmGraftMount
{
    private static class Method
    {
        public static readonly StringName FindBone = "find_bone";
        public static readonly StringName FindSlot = "find_slot";
        public static readonly StringName GetA = "get_a";
        public static readonly StringName GetB = "get_b";
        public static readonly StringName GetC = "get_c";
        public static readonly StringName GetD = "get_d";
        public static readonly StringName GetSkeleton = "get_skeleton";
        public static readonly StringName GetSlots = "get_slots";
        public static readonly StringName GetWorldX = "get_world_x";
        public static readonly StringName GetWorldY = "get_world_y";
        public static readonly StringName SetAttachment = "set_attachment";
        public static readonly StringName SetColor = "set_color";
    }

    private sealed class LimbMount
    {
        public GodotObject? HeadBone;
        public GodotObject? HeadSlot;
        public Node2D? Seat;
        public Node2D? Mount;
        public Node2D? Donor;
        public AxebotRig.Graft? Graft;
        public int MountFrames;
        public int DonorPasses;
        public bool DonorAnchored;
        public bool Away;
    }

    private static readonly Dictionary<ulong, ArmGraftMount> Known = [];

    private readonly Node2D _sprite;
    private readonly AxebotPainter? _painter;
    private readonly LimbMount[] _limbs = new LimbMount[AxebotRig.Limbs.Length];

    private ArmGraftMount(Node2D sprite, GodotObject skeleton, AxebotPainter? painter)
    {
        _sprite = sprite;
        _painter = painter;

        for (int i = 0; i < AxebotRig.Limbs.Length; i++)
        {
            AxebotRig.Limb limb = AxebotRig.Limbs[i];
            LimbMount state = new()
            {
                HeadBone = skeleton.Call(Method.FindBone, limb.HeadBone).AsGodotObject(),
                HeadSlot = skeleton.Call(Method.FindSlot, limb.HeadSlot).AsGodotObject()
            };

            if (ClassDB.ClassExists("SpineSlotNode") && ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is Node2D seat)
            {
                seat.Set("slot_name", limb.HeadSlot);
                if (painter?.ArmsMaterial is { } paint)
                {
                    // Share the painter's material on the same slot to prevent frame-to-frame paint flicker.
                    seat.Set("normal_material", paint);
                }

                sprite.AddChild(seat);
                state.Seat = seat;
            }

            _limbs[i] = state;
        }

        sprite.Connect("before_world_transforms_change", Callable.From((GodotObject _) => HideReplacedHeads()));
        sprite.Connect("world_transforms_changed", Callable.From((GodotObject _) => PlaceMounts()));
    }

    /// <summary>Attaches an arm graft mount to a combat Axebot Spine sprite.</summary>
    public static ArmGraftMount? Attach(Node2D sprite, AxebotPainter? painter)
    {
        if (!sprite.HasMethod(Method.GetSkeleton) || sprite.Call(Method.GetSkeleton).AsGodotObject() is not { } skeleton)
        {
            return null;
        }

        ArmGraftMount mount = new(sprite, skeleton, painter);
        ulong id = sprite.GetInstanceId();
        Known[id] = mount;
        sprite.TreeExited += () => Known.Remove(id);
        return mount;
    }

    /// <summary>The mount previously attached to this sprite, if any.</summary>
    public static ArmGraftMount? Of(Node2D sprite) => Known.GetValueOrDefault(sprite.GetInstanceId());

    /// <summary>Applies both shoulders' grafts (null restores the default axe or hammer).</summary>
    public void Wear(AxebotRig.Graft? axeGraft, AxebotRig.Graft? hammerGraft)
    {
        SetGraft(AxebotRig.AxeArm, axeGraft);
        SetGraft(AxebotRig.HammerArm, hammerGraft);
    }

    /// <summary>True puts a limb's graft out of sight without taking it off: a move has put something else
    /// in the hand's place for now (a drill, a hammer grown huge, a copy of the arm that flies off).</summary>
    public void SetAway(int limb, bool away)
    {
        if (limb >= 0 && limb < _limbs.Length)
        {
            _limbs[limb].Away = away;
        }
    }

    /// <summary>Puts the graft one sprite wears on a limb on a copy of that sprite too (a move that takes the
    /// sprite apart makes such copies, and the arm that flies off must be the one that was worn). Null when
    /// that limb has no graft.</summary>
    public static ArmGraftMount? CopyTo(Node2D from, Node2D copy, int limb)
    {
        if (Of(from) is not { } worn || limb < 0 || limb >= worn._limbs.Length || worn._limbs[limb].Graft is not { } graft)
        {
            return null;
        }

        // The copy's arm takes the very paint the worn one has: the painter keeps every paint it hands out,
        // and a move makes copies each time it plays.
        Variant paint = worn._limbs[limb].Donor is { } donor && GodotObject.IsInstanceValid(donor) ? donor.Get("normal_material") : default;
        ArmGraftMount? made = Attach(copy, worn._painter);
        made?.SetGraft(limb, graft, paint.VariantType == Variant.Type.Object ? paint.AsGodotObject() as Material : null);
        return made;
    }

    public void SetGraft(int limb, AxebotRig.Graft? graft) => SetGraft(limb, graft, null);

    private void SetGraft(int limb, AxebotRig.Graft? graft, Material? paint)
    {
        if (limb < 0 || limb >= _limbs.Length)
        {
            return;
        }

        LimbMount state = _limbs[limb];
        if (state.Graft == graft)
        {
            return;
        }

        if (state.Mount is { } oldMount)
        {
            oldMount.GetParent()?.RemoveChild(oldMount);
            oldMount.QueueFree();
        }

        state.Mount = null;
        state.Donor = null;
        state.MountFrames = 0;
        state.DonorPasses = 0;
        state.DonorAnchored = false;
        state.Graft = graft;

        if (graft == null)
        {
            state.HeadSlot?.Call(Method.SetColor, Colors.White);
            return;
        }

        if (AxebotRig.CreateSprite(graft.Rig, graft.DataFile) is not { } donor)
        {
            state.Graft = null;
            return;
        }

        GodotObject? skeleton = donor.Call(Method.GetSkeleton).AsGodotObject();
        if (skeleton == null)
        {
            donor.QueueFree();
            state.Graft = null;
            return;
        }

        if (graft.Skins is { Length: > 0 } skins && skeleton.Call("get_data").AsGodotObject() is { } data
            && donor.Call("new_skin", "graft").AsGodotObject() is { } worn)
        {
            foreach (string skin in skins)
            {
                if (data.Call("find_skin", skin).AsGodotObject() is { } part)
                {
                    worn.Call("add_skin", part);
                }
            }

            skeleton.Call("set_skin", worn);
            skeleton.Call("set_slots_to_setup_pose");
        }

        GodotObject[] slots = skeleton.Call(Method.GetSlots).AsGodotArray().Select(slot => slot.AsGodotObject()).ToArray();
        (string Slot, string? Drawing)[] wanted = graft.Slots
            .Select(name => name.Split('=') is [var slot, var drawing] ? (slot, drawing) : (name, (string?)null))
            .ToArray();
        GodotObject?[] shown = wanted.Select(piece => skeleton.Call(Method.FindSlot, piece.Slot).AsGodotObject()).ToArray();
        GodotObject? anchor = skeleton.Call(Method.FindBone, graft.AnchorBone).AsGodotObject();

        donor.Connect("before_world_transforms_change", Callable.From((GodotObject _) =>
        {
            if (state.Donor != donor || state.DonorPasses >= 3)
            {
                return;
            }

            state.DonorPasses++;
            foreach (GodotObject slot in slots)
            {
                slot.Call(Method.SetColor, new Color(1f, 1f, 1f, 0f));
            }

            foreach (GodotObject? slot in shown)
            {
                slot?.Call(Method.SetColor, Colors.White);
            }

            foreach ((string slot, string? drawing) in wanted)
            {
                if (drawing != null)
                {
                    skeleton.Call(Method.SetAttachment, slot, drawing);
                }
            }
        }));

        donor.Connect("world_transforms_changed", Callable.From((GodotObject _) =>
        {
            if (state.Donor != donor)
            {
                return;
            }

            if (anchor != null)
            {
                donor.Position = -new Vector2(
                    anchor.Call(Method.GetWorldX).AsSingle(),
                    anchor.Call(Method.GetWorldY).AsSingle());
            }

            state.DonorAnchored = true;
        }));

        Node2D mount = new() { Modulate = new Color(1f, 1f, 1f, 0f) };
        mount.AddChild(donor);
        (state.Seat ?? _sprite).AddChild(mount);
        if (paint != null)
        {
            donor.Set("normal_material", paint);
        }
        else
        {
            _painter?.PaintGuest(donor);
        }

        state.Mount = mount;
        state.Donor = donor;
    }

    private void HideReplacedHeads()
    {
        Color hidden = new(1f, 1f, 1f, 0f);
        foreach (LimbMount state in _limbs)
        {
            if (state.Graft != null)
            {
                state.HeadSlot?.Call(Method.SetColor, hidden);
            }
        }
    }

    private void PlaceMounts()
    {
        foreach (LimbMount state in _limbs)
        {
            if (state.Mount is not { } mount || state.Graft is not { } graft || state.HeadBone == null)
            {
                continue;
            }

            Vector2 along = new(state.HeadBone.Call(Method.GetA).AsSingle(), state.HeadBone.Call(Method.GetC).AsSingle());
            Vector2 across = new(state.HeadBone.Call(Method.GetB).AsSingle(), state.HeadBone.Call(Method.GetD).AsSingle());
            if (along.LengthSquared() < 1e-6f || across.LengthSquared() < 1e-6f)
            {
                mount.Modulate = new Color(1f, 1f, 1f, 0f);
                continue;
            }

            Transform2D worn = new(Mathf.DegToRad(graft.Rotation), new Vector2(graft.Scale, graft.Flip ? -graft.Scale : graft.Scale), 0f, graft.Offset);
            if (mount.GetParent() == _sprite)
            {
                Vector2 headLocal = new(
                    state.HeadBone.Call(Method.GetWorldX).AsSingle(),
                    state.HeadBone.Call(Method.GetWorldY).AsSingle());
                worn = new Transform2D(along, across, headLocal) * worn;
            }
            else
            {
                Transform2D seat = new(along.Angle(), new Vector2(along.Length(), across.Length()), 0f, Vector2.Zero);
                worn = seat.AffineInverse() * new Transform2D(along, across, Vector2.Zero) * worn;
            }

            mount.Transform = worn;
            state.MountFrames++;
            bool ready = state.MountFrames > 2 && state.DonorPasses >= 3 && state.DonorAnchored;
            mount.Modulate = ready && !state.Away ? Colors.White : new Color(1f, 1f, 1f, 0f);
        }
    }
}
