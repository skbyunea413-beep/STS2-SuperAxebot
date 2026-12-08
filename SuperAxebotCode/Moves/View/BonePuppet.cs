using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// Moves bones of a Spine sprite by hand, on top of whatever animation is playing: each value given here is
/// added to what the animation says. A move (see <see cref="GreatEruption"/>) is played this way, so the rig
/// itself stays the game's own, untouched, and the idle loop keeps breathing underneath.
///
/// Values are the bone's own (local) ones, as Spine counts them: degrees counter-clockwise, y up.
/// </summary>
public sealed class BonePuppet
{
    public enum Channel
    {
        Rotation,
        X,
        Y,

        /// <summary>The bone's scale along and across itself. Like the others the value is added to the
        /// animation's own: -1 on both takes a bone of scale 1 down to nothing, and all that hangs on it.</summary>
        ScaleX,
        ScaleY
    }

    private const int Channels = 5;

    private static readonly StringName FindBone = "find_bone";
    private static readonly StringName GetParent = "get_parent";
    private static readonly StringName GetA = "get_a";
    private static readonly StringName GetB = "get_b";
    private static readonly StringName GetC = "get_c";
    private static readonly StringName GetD = "get_d";
    private static readonly StringName GetWorldX = "get_world_x";
    private static readonly StringName GetWorldY = "get_world_y";
    private static readonly StringName UpdateWorldTransform = "update_world_transform";
    private static readonly StringName[] Getters = ["get_rotation", "get_x", "get_y", "get_scale_x", "get_scale_y"];
    private static readonly StringName[] Setters = ["set_rotation", "set_x", "set_y", "set_scale_x", "set_scale_y"];

    private sealed class Entry
    {
        public required GodotObject Bone;
        public readonly float[] Offset = new float[Channels];
        public readonly float[] Lean = new float[Channels];
        public readonly float[] Base = new float[Channels];
        public readonly float[] Written = new float[Channels];
        public readonly bool[] Touched = new bool[Channels];

        // For a bone carried somewhere by hand (see Carry).
        public GodotObject? Parent;
        public Vector2? Carry;
        public Vector2 Home;
        public Vector2 Put;
        public bool Carried;
    }

    private readonly GodotObject _skeleton;
    private readonly List<Entry> _entries = [];
    private readonly Dictionary<string, int> _byName = [];

    public BonePuppet(GodotObject skeleton)
    {
        _skeleton = skeleton;
    }

    /// <summary>A handle for a bone, -1 when the rig has no such bone (every call with -1 does nothing).</summary>
    public int Bone(string name)
    {
        if (_byName.TryGetValue(name, out int known))
        {
            return known;
        }

        // Asked for once: the runtime hands out a new wrapper object each time.
        int index = -1;
        if (_skeleton.Call(FindBone, name).AsGodotObject() is { } bone)
        {
            index = _entries.Count;
            _entries.Add(new Entry { Bone = bone });
        }

        _byName[name] = index;
        return index;
    }

    /// <summary>How far to move the bone away from the animation's value.</summary>
    public void Set(int bone, Channel channel, float offset)
    {
        if (bone >= 0)
        {
            _entries[bone].Offset[(int)channel] = offset;
        }
    }

    public void Add(int bone, Channel channel, float offset)
    {
        if (bone >= 0)
        {
            _entries[bone].Offset[(int)channel] += offset;
        }
    }

    /// <summary>A second offset, added to the first and left alone by <see cref="Clear"/>: for something that
    /// goes on while moves come and go (the barrier's brace and flinch). Whoever sets it takes it back to 0.</summary>
    public void Lean(int bone, Channel channel, float offset)
    {
        if (bone >= 0)
        {
            _entries[bone].Lean[(int)channel] = offset;
        }
    }

    /// <summary>Carries a bone (and all that hangs on it) this far from where it would be, in the sprite's own
    /// space (y down); null lets it go home. Unlike <see cref="Set"/> on X and Y, the distance is exact however
    /// the bones above it turn: an arm thrown across the screen lands where it is told to.</summary>
    public void Carry(int bone, Vector2? offset)
    {
        if (bone < 0)
        {
            return;
        }

        Entry entry = _entries[bone];
        entry.Parent ??= entry.Bone.Call(GetParent).AsGodotObject();
        entry.Carry = offset;
    }

    /// <summary>Where a bone is in the sprite's own space. Right after <see cref="Push"/> and the runtime's
    /// own pass this is where it would be if it were not carried: its socket.</summary>
    public Vector2 Where(int bone) => bone < 0
        ? Vector2.Zero
        : new Vector2(_entries[bone].Bone.Call(GetWorldX).AsSingle(), _entries[bone].Bone.Call(GetWorldY).AsSingle());

    /// <summary>Which way a bone points in the sprite's own space, as long as the bone is scaled.</summary>
    public Vector2 Along(int bone) => bone < 0
        ? Vector2.Right
        : new Vector2(_entries[bone].Bone.Call(GetA).AsSingle(), _entries[bone].Bone.Call(GetC).AsSingle());

    /// <summary>Back to the animation's own values (takes effect at the next <see cref="Push"/>).</summary>
    public void Clear()
    {
        foreach (Entry entry in _entries)
        {
            Array.Clear(entry.Offset);
            entry.Carry = null;
        }
    }

    /// <summary>Writes the offsets into the bones. Call once the animation has posed the sprite and before the
    /// runtime works out where everything ends up ("before_world_transforms_change").</summary>
    public void Push()
    {
        foreach (Entry entry in _entries)
        {
            if (entry.Carried || entry.Carry != null)
            {
                // Home first, so that the runtime's pass shows where the socket is this frame.
                Vector2 current = new(entry.Bone.Call(Getters[1]).AsSingle(), entry.Bone.Call(Getters[2]).AsSingle());
                if (!entry.Carried || current.DistanceSquaredTo(entry.Put) > 0.0001f)
                {
                    entry.Home = current;
                }

                entry.Bone.Call(Setters[1], entry.Home.X);
                entry.Bone.Call(Setters[2], entry.Home.Y);
                entry.Put = entry.Home;
                entry.Carried = entry.Carry != null;
            }

            for (int channel = 0; channel < Channels; channel++)
            {
                float offset = entry.Offset[channel] + entry.Lean[channel];
                if (offset == 0f && !entry.Touched[channel])
                {
                    continue;
                }

                // The value before our push. An animation that keys the bone rewrites it every frame; one that
                // does not leaves last frame's pushed value in place, so compare with what was written.
                float current = entry.Bone.Call(Getters[channel]).AsSingle();
                if (!entry.Touched[channel] || Mathf.Abs(current - entry.Written[channel]) > 0.0005f)
                {
                    entry.Base[channel] = current;
                }

                float written = entry.Base[channel] + offset;
                entry.Bone.Call(Setters[channel], written);
                entry.Written[channel] = written;
                // Once back at zero the bone is the animation's again.
                entry.Touched[channel] = offset != 0f;
            }
        }
    }

    /// <summary>Moves the carried bones. Call once the runtime has worked out where everything is
    /// ("world_transforms_changed"), having set <see cref="Carry"/> from what <see cref="Where"/> shows; the
    /// runtime is then asked to work everything out once more, so the picture drawn this frame is right.</summary>
    public void PushCarried()
    {
        bool moved = false;
        foreach (Entry entry in _entries)
        {
            if (entry.Carry is not { } carry || entry.Parent == null || carry == Vector2.Zero)
            {
                continue;
            }

            // The parent's matrix: sprite space = M * the bone's own values + the parent's place.
            float a = entry.Parent.Call(GetA).AsSingle();
            float b = entry.Parent.Call(GetB).AsSingle();
            float c = entry.Parent.Call(GetC).AsSingle();
            float d = entry.Parent.Call(GetD).AsSingle();
            float det = a * d - b * c;
            if (Mathf.Abs(det) < 0.000001f)
            {
                continue;
            }

            entry.Put = entry.Home + new Vector2((d * carry.X - b * carry.Y) / det, (-c * carry.X + a * carry.Y) / det);
            entry.Bone.Call(Setters[1], entry.Put.X);
            entry.Bone.Call(Setters[2], entry.Put.Y);
            moved = true;
        }

        if (moved)
        {
            _skeleton.Call(UpdateWorldTransform, 0);
        }
    }
}
