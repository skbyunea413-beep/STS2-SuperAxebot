using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>How a value arrives at a key.</summary>
public enum Ease
{
    /// <summary>Even speed.</summary>
    Linear,

    /// <summary>Starts slow, arrives at full speed (a slam).</summary>
    In,

    /// <summary>Leaves at full speed, slows into the key (a throw coming to rest).</summary>
    Out,

    /// <summary>Slow at both ends.</summary>
    InOut,

    /// <summary>Like <see cref="Out"/> but swings a little past the key and comes back.</summary>
    Back
}

/// <summary>One key of a <see cref="MoveCurve"/>: at this time the value is this, reached in this manner.</summary>
public readonly record struct Key(float Time, float Value, Ease Ease = Ease.InOut);

/// <summary>A value over time, given as a handful of keys. Before the first key and after the last it holds.</summary>
public sealed class MoveCurve(params Key[] keys)
{
    public float At(float time)
    {
        if (keys.Length == 0)
        {
            return 0f;
        }

        if (time <= keys[0].Time)
        {
            return keys[0].Value;
        }

        for (int i = 1; i < keys.Length; i++)
        {
            if (time < keys[i].Time)
            {
                float span = keys[i].Time - keys[i - 1].Time;
                float along = span <= 0f ? 1f : (time - keys[i - 1].Time) / span;
                return Mathf.Lerp(keys[i - 1].Value, keys[i].Value, Shape(along, keys[i].Ease));
            }
        }

        return keys[^1].Value;
    }

    public static float Shape(float along, Ease ease)
    {
        along = Mathf.Clamp(along, 0f, 1f);
        switch (ease)
        {
            case Ease.In:
                return along * along * along;
            case Ease.Out:
            {
                float left = 1f - along;
                return 1f - left * left * left;
            }
            case Ease.InOut:
                return along * along * (3f - 2f * along);
            case Ease.Back:
            {
                const float swing = 1.9f;
                float left = along - 1f;
                return 1f + (swing + 1f) * left * left * left + swing * left * left;
            }
            default:
                return along;
        }
    }
}
