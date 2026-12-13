using Godot;

namespace SuperAxebot.SuperAxebotCode.Workshop.View;

/// <summary>
/// The Axebot's Spine body with arms that come off. Each arm can be pulled out of its shoulder by any amount,
/// hidden, or given another bot's piece in place of its own weapon head (a <see cref="Graft"/>). A rig can also
/// show one arm alone, which is how a loose arm in storage or in flight is drawn: it is the real Spine arm, not
/// a picture of it.
///
/// The Spine runtime has no C# classes, so everything goes through Call().
/// </summary>
public sealed class AxebotRig
{
    /// <summary>A limb that can come off.</summary>
    /// <param name="Bone">Root bone of the limb; moving it moves the whole arm.</param>
    /// <param name="Slots">The limb's pictures, weapon head included.</param>
    /// <param name="HeadSlot">The weapon head's picture, which a graft replaces.</param>
    /// <param name="HeadBone">The bone the weapon head hangs on.</param>
    /// <param name="Pull">Direction the limb leaves in, in the rig's own space (the rig faces left, y is down).</param>
    /// <param name="Reach">How far it goes when fully out, in rig units.</param>
    public sealed record Limb(string Bone, string[] Slots, string HeadSlot, string HeadBone, Vector2 Pull, float Reach);

    /// <summary>Another bot's piece worn in place of a limb's weapon head.</summary>
    /// <param name="Rig">Folder and file stem under res://animations/monsters, e.g. "stabbot/stabbot".</param>
    /// <param name="DataFile">The packed skeleton resource next to it, e.g. "stabbot_spine_data.tres".</param>
    /// <param name="Slots">Which of the donor's pictures to show. "slot=drawing" names a slot that shows nothing as
    /// the donor stands (a weapon it only draws in a move), and the drawing to put in it.</param>
    /// <param name="AnchorBone">The donor bone that lands on the limb's head bone.</param>
    /// <param name="Scale">Donor size relative to the Axebot's rig units.</param>
    /// <param name="Rotation">Degrees, relative to the head bone.</param>
    /// <param name="Offset">Shift along the head bone's own axes, in Axebot rig units.</param>
    /// <param name="Skins">The donor's skins to wear, put together, when its pieces are a skin's (the Cubex
    /// Construct's moss and eye); null for a donor drawn the same in every skin.</param>
    /// <param name="Flip">Worn mirrored, for a piece that would otherwise hang upside down (the boar's head).</param>
    public sealed record Graft(string Rig, string DataFile, string[] Slots, string AnchorBone, float Scale, float Rotation, Vector2 Offset,
        string[]? Skins = null, bool Flip = false);

    public const int AxeArm = 0;
    public const int HammerArm = 1;

    public static readonly Limb[] Limbs =
    [
        new("arm_upper_r", ["arm 2", "top arm 1", "axe"], "axe", "axe", new Vector2(-1f, -0.3f).Normalized(), 620f),
        new("arm_upper_l", ["bottom arm fill", "hammer", "bottom arm left", "arm upper left"], "hammer", "hammer_extension",
            new Vector2(-0.45f, -1f).Normalized(), 560f)
    ];

    /// <summary>The Spine runtime has no C# bindings, so everything goes through Call by name. The names are
    /// made once: turning a string into a name on every call leaves an object behind each time, hundreds per
    /// frame, and clearing those up shows as a stutter.</summary>
    private static class Method
    {
        public static readonly StringName FindBone = "find_bone";
        public static readonly StringName FindSlot = "find_slot";
        public static readonly StringName GetA = "get_a";
        public static readonly StringName GetAnimationState = "get_animation_state";
        public static readonly StringName GetB = "get_b";
        public static readonly StringName GetC = "get_c";
        public static readonly StringName GetD = "get_d";
        public static readonly StringName GetParent = "get_parent";
        public static readonly StringName GetSkeleton = "get_skeleton";
        public static readonly StringName GetSlots = "get_slots";
        public static readonly StringName GetWorldX = "get_world_x";
        public static readonly StringName GetWorldY = "get_world_y";
        public static readonly StringName GetX = "get_x";
        public static readonly StringName GetY = "get_y";
        public static readonly StringName IsSkeletonDataLoaded = "is_skeleton_data_loaded";
        public static readonly StringName LoadFromAtlasFile = "load_from_atlas_file";
        public static readonly StringName LoadFromFile = "load_from_file";
        public static readonly StringName SetAnimation = "set_animation";
        public static readonly StringName SetAttachment = "set_attachment";
        public static readonly StringName SetColor = "set_color";
        public static readonly StringName SetSkeletonDataRes = "set_skeleton_data_res";
        public static readonly StringName SetTimeScale = "set_time_scale";
        public static readonly StringName SetUpdateMode = "set_update_mode";
        public static readonly StringName SetX = "set_x";
        public static readonly StringName SetY = "set_y";
    }

    private const string MonsterFolder = "res://animations/monsters/";
    private const string IdleAnimation = "idle_loop";

    private sealed class LimbState
    {
        public GodotObject? Bone;
        public GodotObject? Parent;
        public GodotObject? HeadBone;
        public GodotObject?[] Slots = [];
        public int HeadSlotIndex = -1;
        public float Separation;
        public bool Visible = true;
        public Vector2 Base;
        public Vector2 Written;
        public bool HasWritten;
        public Vector2 SocketLocal;
        public Vector2 LimbLocal;
        public Vector2 HeadLocal;
        public Graft? Graft;
        /// <summary>A helper node the Spine runtime keeps on the weapon head's picture: it rides the head's
        /// bone and is drawn where that picture is drawn, among the body's other pictures. A borrowed piece
        /// hangs under it, so the far arm's piece is behind the body and the near arm, as its hammer is.</summary>
        public Node2D? Seat;
        public Node2D? Mount;
        public Node2D? Donor;
        public int MountFrames;
        public int DonorPasses;
        public bool DonorAnchored;
    }

    private readonly LimbState[] _limbs = new LimbState[Limbs.Length];
    private readonly GodotObject[] _allSlots;
    private readonly bool _moving;
    private readonly AxebotPainter _painter;
    private readonly HeadMount _head;
    private DollMount? _costume;
    private DollSkin? _skin;
    private readonly PaintJob _underPaint = new();
    private readonly Graft?[] _underArms = new Graft?[2];
    private Texture2D? _underHead;
    private int? _solo;
    private GodotObject?[]? _soloSlots;
    private int _reads;
    private bool _frozen;

    // Reading a skeleton's raw files is slow, so every sprite of the same bot shares one copy. Only needed
    // outside the game: in the game the engine itself keeps the packed skeleton for as long as a sprite uses it.
    private static readonly Dictionary<string, GodotObject> RawDataCache = [];

    private const int UpdateModeManual = 2;

    /// <summary>True once the bones' places are known and any grafted piece has been put on.</summary>
    public bool Settled => _reads >= 3;

    /// <summary>The SpineSprite node. Flip it by giving it a negative x scale.</summary>
    public Node2D Node { get; }

    private AxebotRig(Node2D node, GodotObject skeleton, bool moving)
    {
        Node = node;
        _moving = moving;
        _painter = new AxebotPainter(node);
        _allSlots = skeleton.Call(Method.GetSlots).AsGodotArray().Select(slot => slot.AsGodotObject()).ToArray();
        _head = new HeadMount(node, skeleton, _painter.HeadMaterial);
        for (int i = 0; i < Limbs.Length; i++)
        {
            Limb limb = Limbs[i];
            GodotObject? bone = skeleton.Call(Method.FindBone, limb.Bone).AsGodotObject();
            _limbs[i] = new LimbState
            {
                Bone = bone,
                Parent = bone?.Call(Method.GetParent).AsGodotObject(),
                HeadBone = skeleton.Call(Method.FindBone, limb.HeadBone).AsGodotObject(),
                Slots = limb.Slots.Select(name => skeleton.Call(Method.FindSlot, name).AsGodotObject()).ToArray(),
                HeadSlotIndex = Array.IndexOf(limb.Slots, limb.HeadSlot)
            };

            // Hung on now rather than when a piece is first worn: the runtime re-sorts its pictures when a
            // helper is added, a hitch better spent while the body is being built.
            if (ClassDB.ClassExists("SpineSlotNode") && ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is Node2D seat)
            {
                seat.Set("slot_name", limb.HeadSlot);
                // The painter's own helper is on this picture too; two helpers on one picture take turns, frame
                // by frame, at saying what it is drawn with, so this one must say the same (see HeadMount).
                if (_painter.ArmsMaterial is { } paint)
                {
                    seat.Set("normal_material", paint);
                }

                node.AddChild(seat);
                _limbs[i].Seat = seat;
            }
        }

        // "before": the idle animation has posed the bones and the runtime has not yet worked out where
        // everything ends up, which is the moment to move a bone by hand. "changed": final positions are known.
        node.Connect("before_world_transforms_change", Callable.From((GodotObject _) => PushLimbs()));
        node.Connect("world_transforms_changed", Callable.From((GodotObject _) => ReadPositions()));
    }

    /// <summary>Builds the body, or returns null when the Spine runtime or the Axebot's files are missing.</summary>
    /// <param name="moving">False freezes the idle loop, for an arm lying in storage.</param>
    public static AxebotRig? Create(bool moving = true)
    {
        if (CreateSprite("axebot/axe_bot", "axebot_skel_data.tres") is not { } node)
        {
            return null;
        }

        GodotObject? skeleton = node.Call(Method.GetSkeleton).AsGodotObject();
        GodotObject? animation = node.Call(Method.GetAnimationState).AsGodotObject();
        if (skeleton == null || animation == null)
        {
            node.QueueFree();
            return null;
        }

        animation.Call(Method.SetAnimation, IdleAnimation, true, 0);
        if (!moving)
        {
            animation.Call(Method.SetTimeScale, 0f);
        }

        return new AxebotRig(node, skeleton, moving);
    }

    /// <summary>Lets go of the shared skeletons. Call when the screen closes: holding Spine data until the
    /// program ends crashes the engine on the way out.</summary>
    public static void ReleaseSharedData()
    {
        RawDataCache.Clear();
        AxebotPainter.Release();
    }

    /// <summary>Repaints the body, and any borrowed piece it wears.</summary>
    public void SetPaint(PaintJob job)
    {
        _underPaint.CopyFrom(job);
        if (_skin == null) _painter.Apply(job);
    }

    public void SetSkin(DollSkin? skin)
    {
        if (_skin == skin) return;
        _costume?.Remove();
        _costume = null;
        _skin = skin;
        _painter.Apply(skin == null ? _underPaint : new PaintJob());
        if (skin == null) _head.Wear(_underHead);
        else _head.Wear(skin.Head, DollSkin.HeadLean);
        for (int i = 0; i < _limbs.Length; i++)
            ShowGraft(i, skin == null ? _underArms[i] : null);
        if (skin != null) _costume = new DollMount(Node, _painter, skin);
    }

    /// <summary>The painter, for whoever lights the body with a lamp (<see cref="AxebotPainter.SetLamp"/>).</summary>
    public AxebotPainter Painter => _painter;

    /// <summary>The body's paint, for a picture that stands in for a piece of the body.</summary>
    public ShaderMaterial? BodyPaint => _painter.BodyMaterial;

    /// <summary>0 = docked, 1 = fully pulled out.</summary>
    public void SetSeparation(int limb, float amount) => _limbs[limb].Separation = amount;

    /// <summary>Hides or shows a limb (hidden while the arm itself is flying across the screen).</summary>
    public void SetLimbVisible(int limb, bool visible) => _limbs[limb].Visible = visible;

    /// <summary>Shows this limb and nothing else: a loose arm.</summary>
    public void ShowOnly(int limb) => _solo = limb;

    /// <summary>The head's pictures: the head itself and the glowing grates on its face.</summary>
    public static readonly string[] HeadSlots = HeadMount.Slots;

    /// <summary>Shows only the named pictures (the head alone, say), arms included in what is hidden.</summary>
    public void ShowOnlySlots(string[] names)
    {
        GodotObject? skeleton = Node.Call(Method.GetSkeleton).AsGodotObject();
        _soloSlots = names.Select(name => skeleton?.Call(Method.FindSlot, name).AsGodotObject()).ToArray();
    }

    /// <summary>Wears a head card (see <see cref="HeadMount"/>) in place of the Axebot's own head; null puts
    /// its own head back.</summary>
    public void SetHead(Texture2D? card)
    {
        _underHead = card;
        if (_skin == null) _head.Wear(card);
    }

    /// <summary>Gets ready to wear head cards, so the first change of head does not hitch.</summary>
    public void PrepareHead() => _head.Prepare();

    /// <summary>Holds the head card above its seat: 1 is lifted clear, 0 is seated.</summary>
    public void SetHeadDrop(float amount) => _head.SetDrop(amount);

    /// <summary>Where the head sits on the body, in screen (canvas) coordinates.</summary>
    public Vector2 NeckPosition => Node.GetGlobalTransform() * HeadMount.SeatAt;

    /// <summary>Swaps the limb's weapon head for another bot's piece; null puts its own head back.</summary>
    public void SetGraft(int limb, Graft? graft)
    {
        _underArms[limb] = graft;
        if (_skin == null) ShowGraft(limb, graft);
    }

    private void ShowGraft(int limb, Graft? graft)
    {
        LimbState state = _limbs[limb];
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
        if (graft == null || CreateSprite(graft.Rig, graft.DataFile) is not { } donor)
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
            .Select(name => name.Split('=') is [var slot, var drawing] ? (slot, drawing) : (name, (string?)null)).ToArray();
        GodotObject?[] shown = wanted.Select(piece => skeleton.Call(Method.FindSlot, piece.Slot).AsGodotObject()).ToArray();
        GodotObject? anchor = skeleton.Call(Method.FindBone, graft.AnchorBone).AsGodotObject();
        donor.Connect("before_world_transforms_change", Callable.From((GodotObject _) =>
        {
            if (state.Donor != donor || state.DonorPasses >= 3)
            {
                return;
            }

            state.DonorPasses++;

            // Hide everything, then show the wanted pieces again. (The runtime hands out a new wrapper object
            // each time a slot is asked for, so the two lists cannot be compared.)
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

            // Keep the donor's anchor bone on the mount's origin.
            if (anchor != null)
            {
                donor.Position = -new Vector2(anchor.Call(Method.GetWorldX).AsSingle(), anchor.Call(Method.GetWorldY).AsSingle());
            }

            state.DonorAnchored = true;
        }));

        // Transparent (rather than Visible = false) until placed: a hidden SpineSprite skips updating its
        // skeleton transforms, slots, and attachments, which can leave the graft stuck hidden or unanchored.
        Node2D mount = new() { Modulate = new Color(1f, 1f, 1f, 0f) };
        mount.AddChild(donor);
        (state.Seat ?? Node).AddChild(mount);
        _painter.PaintGuest(donor);
        state.Mount = mount;
        state.Donor = donor;
        if (_frozen)
        {
            _frozen = false;
            Node.Call(Method.SetUpdateMode, 0);
        }
    }

    /// <summary>The shoulder the limb plugs into, in screen (canvas) coordinates.</summary>
    public Vector2 SocketPosition(int limb) => Node.GetGlobalTransform() * _limbs[limb].SocketLocal;

    /// <summary>The limb's plug end, in screen (canvas) coordinates. Equal to the socket when docked.</summary>
    public Vector2 LimbPosition(int limb) => Node.GetGlobalTransform() * _limbs[limb].LimbLocal;

    /// <summary>The limb's weapon head, in screen (canvas) coordinates.</summary>
    public Vector2 HeadPosition(int limb) => Node.GetGlobalTransform() * _limbs[limb].HeadLocal;

    /// <summary>Roughly the middle of the limb, in the rig's own space (for centring a loose arm).</summary>
    public Vector2 LimbCenterLocal(int limb) => (_limbs[limb].LimbLocal + _limbs[limb].HeadLocal) * 0.5f;

    internal static Node2D? CreateSprite(string rig, string dataFile)
    {
        if (!ClassDB.ClassExists("SpineSprite") || LoadSkeletonData(rig, dataFile) is not { } data)
        {
            return null;
        }

        if (ClassDB.Instantiate("SpineSprite").AsGodotObject() is not Node2D node)
        {
            return null;
        }

        node.Call(Method.SetSkeletonDataRes, data);
        return node;
    }

    private static GodotObject? LoadSkeletonData(string rig, string dataFile)
    {
        if (RawDataCache.TryGetValue(rig, out GodotObject? cached) && GodotObject.IsInstanceValid(cached))
        {
            return cached;
        }

        string folder = MonsterFolder + rig[..(rig.LastIndexOf('/') + 1)];
        string packedPath = folder + dataFile;
        if (ResourceLoader.Exists(packedPath)
            && ResourceLoader.Load(packedPath) is { } packed
            && packed.Call(Method.IsSkeletonDataLoaded).AsBool())
        {
            return packed;
        }

        // Outside the game nothing has imported the skeleton, so read the Spine files as they are.
        string raw = MonsterFolder + rig;
        if (!Godot.FileAccess.FileExists(raw + ".atlas") || !Godot.FileAccess.FileExists(raw + ".skel"))
        {
            return null;
        }

        GodotObject? atlas = ClassDB.Instantiate("SpineAtlasResource").AsGodotObject();
        GodotObject? file = ClassDB.Instantiate("SpineSkeletonFileResource").AsGodotObject();
        GodotObject? data = ClassDB.Instantiate("SpineSkeletonDataResource").AsGodotObject();
        if (atlas == null || file == null || data == null)
        {
            return null;
        }

        atlas.Call(Method.LoadFromAtlasFile, raw + ".atlas");
        file.Call(Method.LoadFromFile, raw + ".skel");
        data.Set("atlas_res", atlas);
        data.Set("skeleton_file_res", file);
        if (!data.Call(Method.IsSkeletonDataLoaded).AsBool())
        {
            return null;
        }

        RawDataCache[rig] = data;
        return data;
    }

    private void PushLimbs()
    {
        Color hidden = new(1f, 1f, 1f, 0f);
        if (_solo != null || _soloSlots != null)
        {
            // Hide everything; the limb's own pictures are shown again just below.
            foreach (GodotObject slot in _allSlots)
            {
                slot.Call(Method.SetColor, hidden);
            }
        }

        for (int i = 0; i < _limbs.Length; i++)
        {
            LimbState state = _limbs[i];
            if (state.Bone == null || state.Parent == null)
            {
                continue;
            }

            // The bone's own position before our push. An animation that keys the bone rewrites it every frame;
            // one that does not leaves last frame's pushed value in place, so compare with what was written.
            Vector2 current = new(state.Bone.Call(Method.GetX).AsSingle(), state.Bone.Call(Method.GetY).AsSingle());
            if (!state.HasWritten || current.DistanceSquaredTo(state.Written) > 0.0001f)
            {
                state.Base = current;
            }

            // Parent's world matrix (from the previous frame, close enough): world = M * local + origin.
            float a = state.Parent.Call(Method.GetA).AsSingle();
            float b = state.Parent.Call(Method.GetB).AsSingle();
            float c = state.Parent.Call(Method.GetC).AsSingle();
            float d = state.Parent.Call(Method.GetD).AsSingle();
            Vector2 push = Limbs[i].Pull * Limbs[i].Reach * state.Separation;
            float det = a * d - b * c;
            Vector2 localPush = Mathf.Abs(det) < 0.000001f
                ? Vector2.Zero
                : new Vector2((d * push.X - b * push.Y) / det, (-c * push.X + a * push.Y) / det);

            Vector2 written = state.Base + localPush;
            state.Bone.Call(Method.SetX, written.X);
            state.Bone.Call(Method.SetY, written.Y);
            state.Written = written;
            state.HasWritten = true;

            bool shown = state.Visible && _soloSlots == null && (_solo == null || _solo == i);
            Color tint = shown ? Colors.White : hidden;
            for (int s = 0; s < state.Slots.Length; s++)
            {
                state.Slots[s]?.Call(Method.SetColor, s == state.HeadSlotIndex && state.Graft != null ? hidden : tint);
            }
        }

        if (_soloSlots != null)
        {
            foreach (GodotObject? slot in _soloSlots)
            {
                slot?.Call(Method.SetColor, Colors.White);
            }
        }

        _head.Push(_solo == null && _soloSlots == null);
    }

    private void ReadPositions()
    {
        for (int i = 0; i < _limbs.Length; i++)
        {
            LimbState state = _limbs[i];
            if (state.Bone == null || state.HeadBone == null)
            {
                continue;
            }

            state.LimbLocal = new Vector2(state.Bone.Call(Method.GetWorldX).AsSingle(), state.Bone.Call(Method.GetWorldY).AsSingle());
            state.SocketLocal = state.LimbLocal - Limbs[i].Pull * Limbs[i].Reach * state.Separation;
            state.HeadLocal = new Vector2(state.HeadBone.Call(Method.GetWorldX).AsSingle(), state.HeadBone.Call(Method.GetWorldY).AsSingle());

            if (state.Mount is { } mount && state.Graft is { } graft)
            {
                Vector2 along = new(state.HeadBone.Call(Method.GetA).AsSingle(), state.HeadBone.Call(Method.GetC).AsSingle());
                Vector2 across = new(state.HeadBone.Call(Method.GetB).AsSingle(), state.HeadBone.Call(Method.GetD).AsSingle());
                Transform2D worn = new(Mathf.DegToRad(graft.Rotation), new Vector2(graft.Scale, graft.Flip ? -graft.Scale : graft.Scale), 0f, graft.Offset);
                if (mount.GetParent() == Node)
                {
                    // No seat: the piece is put on the head's bone by hand.
                    worn = new Transform2D(along, across, state.HeadLocal) * worn;
                }
                else
                {
                    // The seat rides the bone, but only its place, turn and size: it is never mirrored, and
                    // the Axebot's arm bones are. What the seat leaves out is put back here, worked out from
                    // the bone alone, so it does not matter which of the two is brought up to date first.
                    Transform2D seat = new(along.Angle(), new Vector2(along.Length(), across.Length()), 0f, Vector2.Zero);
                    worn = seat.AffineInverse() * new Transform2D(along, across, Vector2.Zero) * worn;
                }

                mount.Transform = worn;
                state.MountFrames++;
                bool donorReady = state.DonorPasses >= 3 && state.DonorAnchored;
                bool showMount = state.MountFrames > 2 && donorReady && state.Visible && _soloSlots == null && (_solo == null || _solo == i);
                mount.Modulate = showMount ? Colors.White : new Color(1f, 1f, 1f, 0f);
            }
        }

        // An arm lying in storage never changes once it is laid out, so stop the runtime working on it at all.
        _reads++;
        bool donorsReady = _limbs.All(state => state.Donor == null || (state.DonorPasses >= 3 && state.DonorAnchored));
        if (!_moving && !_frozen && _reads >= 6 && donorsReady)
        {
            _frozen = true;
            Node.Call(Method.SetUpdateMode, UpdateModeManual);
            foreach (LimbState state in _limbs)
            {
                state.Donor?.Call(Method.SetUpdateMode, UpdateModeManual);
            }
        }
    }
}
