using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 초합금 장갑 (Super Alloy), the power-up: seven gems, one of each colour of the rainbow, come out of nowhere
/// and circle the Axebot, faster and faster, while it draws itself in and shakes; they close on its chest and
/// go in, and the light of all seven bursts out of it as from a prism: rays of every colour and rings running
/// out. Then the power is on it: arms thrown down and out, chest up, head back, a jagged blaze standing off
/// its whole body, stones lifting off the floor, and for that moment every plate of it is gold
/// (<see cref="FlashTime"/>: when the card's effect belongs). The blaze dies down and it stands as it was.
///
/// The user's brief (2026-12-06): "어디선가 많이 본 일곱 색깔의 보석이 주변을 빙 돌더니 프리즘같은 무지개빛
/// 아름다운 번쩍임과 함께 초사이어인 같은 기 폭발이 일며 포즈를 취하며 순간 황금색으로 빛나는거야".
/// Batched vector strokes, sparks and pressure waves sit on either side
/// of the original rig. Its paint shader turns each plate gold without replacing the artwork.
/// </summary>
public sealed class AlloyAwakening : IAxebotMove
{
    /// <summary>Seconds from the start until the gems go in and the light bursts out.</summary>
    public const float FlashTime = 1.6f;

    /// <summary>Seconds until the Axebot is back in its idle stance.</summary>
    public const float Length = 3.6f;

    private const int Gems = 7;
    private const float Appear = 0.08f; // the first gem is there
    private const float AppearGap = 0.045f; // ...and each next one this long after
    private const float Gather = 1.28f; // the ring of them starts to close
    /// <summary>Seconds in at which the pose after the flash is let go.</summary>
    public const float Rest = 2.85f;
    private const float GildOff = 2.5f; // the gold starts to leave
    private const float GildGone = 3.15f;

    // The ring the gems run round, in the sprite's own units (the Axebot stands about 2800 tall).
    private const float RingWide = 2150f;
    private const float RingDeep = 560f;
    private const float GemSize = 215f;

    private static readonly Color Ink = new("17141c");
    private static readonly Color[] Rainbow =
    [
        new("e8413c"), new("f08a2a"), new("f2d43a"), new("4fc850"), new("38c8d8"), new("3f78e8"), new("9a52e0")
    ];

    private static readonly Color DustShadow = new("432535");
    private static readonly Color DustBody = new("8e5841");
    private static readonly Color DustLight = new("e39954");
    private static readonly Color ArcLight = new("fff9cc");
    private static readonly Color StoneFace = new("925445");
    private static readonly Color AuraDeep = new("d97819");
    private static readonly Color AuraMid = new("ffbd23");
    private static readonly Color AuraHot = new("ffed89");

    private readonly ShapeBatch _light = new();
    private readonly ShapeBatch _near = new();

    private static readonly (string Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] Body =
    [
        // Looks up at them; draws itself in; then up on its toes with it.
        ("cog", BonePuppet.Channel.Y, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, 30f, Ease.Out), new Key(0.7f, -60f), new Key(Gather, -150f),
            new Key(FlashTime - 0.03f, -215f, Ease.In), new Key(FlashTime + 0.1f, 150f, Ease.Out),
            new Key(FlashTime + 0.3f, 110f), new Key(Rest, 100f), new Key(Length, 0f))),
        ("cog", BonePuppet.Channel.X, new MoveCurve(
            new Key(0f, 0f), new Key(0.7f, -30f), new Key(FlashTime - 0.03f, -60f), new Key(FlashTime + 0.12f, 40f, Ease.Out),
            new Key(Rest, 30f), new Key(Length, 0f))),
        ("body", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, -6f, Ease.Out), new Key(0.75f, 8f), new Key(Gather, 16f),
            new Key(FlashTime - 0.03f, 22f, Ease.In), new Key(FlashTime + 0.11f, -16f, Ease.Back),
            new Key(Rest, -12f), new Key(Length, 0f))),
        ("head", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.28f, -14f, Ease.Out), new Key(0.8f, 6f), new Key(FlashTime - 0.03f, 18f),
            new Key(FlashTime + 0.14f, -27f, Ease.Back), new Key(Rest, -22f), new Key(Length, 0f))),
        // The axe arm, nearest the viewer: hugged in, then thrown down and out, bent, the fist low.
        ("arm_upper_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.3f, 14f, Ease.Out), new Key(0.8f, -14f), new Key(FlashTime - 0.03f, -26f),
            new Key(FlashTime + 0.11f, 62f, Ease.Out), new Key(FlashTime + 0.3f, 52f), new Key(Rest, 48f), new Key(Length, 0f))),
        ("arm_lower_r", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.8f, -26f), new Key(FlashTime - 0.03f, -40f),
            new Key(FlashTime + 0.15f, -62f, Ease.Back), new Key(Rest, -54f), new Key(Length, 0f))),
        ("axe", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(FlashTime, 0f), new Key(FlashTime + 0.18f, 30f, Ease.Back), new Key(Rest, 24f), new Key(Length, 0f))),
        // The hammer arm, on the far side: the same, the other way.
        ("arm_upper_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.8f, -10f), new Key(FlashTime - 0.03f, -17f),
            new Key(FlashTime + 0.11f, -58f, Ease.Out), new Key(Rest, -50f), new Key(Length, 0f))),
        ("arm_lower_l", BonePuppet.Channel.Rotation, new MoveCurve(
            new Key(0f, 0f), new Key(0.8f, -18f), new Key(FlashTime - 0.03f, -30f),
            new Key(FlashTime + 0.15f, 64f, Ease.Back), new Key(Rest, 54f), new Key(Length, 0f)))
    ];

    private struct Stone
    {
        public Vector2 At;
        public float Rise;
        public float Size;
        public float Turn;
        public float Spin;
        public float From;
    }

    private struct Sliver
    {
        public float X;
        public float Y;
        public float Speed;
        public float Long;
        public float Born;
    }

    private static readonly StringName NormalMaterial = "normal_material";
    private static readonly StringName Gild = "gild";
    private static readonly StringName GlintAt = "gild_glint_at";
    private static readonly StringName GlintWide = "gild_glint_wide";

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly (int Bone, BonePuppet.Channel Channel, MoveCurve Curve)[] _tracks;
    private readonly int _cog;
    private readonly int _body;
    private readonly int _armR;
    private readonly int _armL;
    private readonly Node2D? _back;
    private readonly Node2D _behind = new() { Visible = false };
    private readonly Node2D _front = new() { Visible = false };
    private readonly List<ShaderMaterial> _paints = [];
    private readonly Stone[] _stones = new Stone[12];
    private readonly Sliver[] _slivers = new Sliver[16];
    private readonly RandomNumberGenerator _dice = new() { Seed = 11 };

    private float _time = -1f;
    private float _last;
    private Vector2 _chest;

    /// <summary>"gems", "spin", "gather", "flash", "end".</summary>
    public event Action<string>? Beat;

    public bool Playing => _time >= 0f;

    public AlloyAwakening(Node2D sprite, BonePuppet puppet)
    {
        _sprite = sprite;
        _puppet = puppet;
        _tracks = Body.Select(track => (puppet.Bone(track.Bone), track.Channel, track.Curve)).ToArray();
        _cog = puppet.Bone("cog");
        _body = puppet.Bone("body");
        _armR = puppet.Bone("arm_upper_r");
        _armL = puppet.Bone("arm_upper_l");
        _behind.Connect(CanvasItem.SignalName.Draw, Callable.From(DrawBehind));
        _front.Connect(CanvasItem.SignalName.Draw, Callable.From(DrawFront));

        // Behind the body: hung on the rig's first picture (its shadow), which everything else is drawn over.
        if (ClassDB.ClassExists("SpineSlotNode") && ClassDB.Instantiate("SpineSlotNode").AsGodotObject() is Node2D back)
        {
            back.Set("slot_name", "shadow");
            sprite.AddChild(back);
            back.AddChild(_behind);
            _back = back;
        }
        else
        {
            sprite.AddChild(_behind);
        }

        sprite.AddChild(_front);
    }

    public void SetColours(FurnacePalette palette)
    {
        // The gems are the rainbow and the power is gold, whatever the furnace burns.
    }

    public void Start()
    {
        Stop();
        _time = 0f;
        _last = -1f;
        _behind.Visible = true;
        _front.Visible = true;
        FindPaints(_sprite);
        for (int i = 0; i < _stones.Length; i++)
        {
            _stones[i] = new Stone
            {
                At = new Vector2(_dice.RandfRange(-1900f, 1900f), _dice.RandfRange(-60f, 60f)),
                Rise = _dice.RandfRange(500f, 1500f), Size = _dice.RandfRange(60f, 130f),
                Turn = _dice.RandfRange(0f, Mathf.Tau), Spin = _dice.RandfRange(-3f, 3f), From = _dice.RandfRange(0f, 0.45f)
            };
        }

        for (int i = 0; i < _slivers.Length; i++)
        {
            _slivers[i] = NewSliver(_dice.RandfRange(0f, 0.5f));
        }
    }

    public void Stop()
    {
        if (!Playing)
        {
            return;
        }

        _time = -1f;
        _puppet.Clear();
        _behind.Visible = false;
        _front.Visible = false;
        SetGild(0f, 0f, 0f);
        _paints.Clear();
    }

    public void Pose(float delta)
    {
        if (!Playing)
        {
            return;
        }

        _last = _time;
        _time += delta;
        if (_time >= Length)
        {
            Beat?.Invoke("end");
            Stop();
            return;
        }

        float t = _time;
        foreach ((int bone, BonePuppet.Channel channel, MoveCurve curve) in _tracks)
        {
            _puppet.Set(bone, channel, curve.At(t));
        }

        // Drawing it in: the whole machine shakes harder and harder until it bursts.
        float pressure = MoveKit.Window(t, 0.7f, FlashTime, 0.8f, 0.03f);
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 108f) * 24f * pressure);
        _puppet.Add(_cog, BonePuppet.Channel.Y, Mathf.Sin(t * 97f + 2f) * 11f * pressure);
        _puppet.Add(_body, BonePuppet.Channel.Rotation, Mathf.Sin(t * 91f + 1f) * 1.7f * pressure);

        // Held, straining with it.
        float held = MoveKit.Window(t, FlashTime + 0.12f, Rest + 0.2f, 0.05f, 0.3f);
        _puppet.Add(_cog, BonePuppet.Channel.X, Mathf.Sin(t * 83f) * 9f * held);
        _puppet.Add(_cog, BonePuppet.Channel.Y, Mathf.Sin(t * 67f + 1f) * 6f * held);
        _puppet.Add(_armR, BonePuppet.Channel.Rotation, Mathf.Sin(t * 47f) * 2.4f * held);
        _puppet.Add(_armL, BonePuppet.Channel.Rotation, Mathf.Sin(t * 44f + 2f) * 2.2f * held);

        foreach ((float at, string beat) in new[] { (Appear, "gems"), (0.8f, "spin"), (Gather, "gather"), (FlashTime, "flash") })
        {
            if (_last < at && t >= at)
            {
                Beat?.Invoke(beat);
            }
        }
    }

    public void Draw()
    {
        if (!Playing)
        {
            return;
        }

        float t = _time;
        _chest = _puppet.Where(_cog) + new Vector2(0f, -330f);
        if (_back != null)
        {
            _behind.Transform = _back.Transform.AffineInverse();
        }

        // The gold: on at the burst, off again as the blaze dies; a glint runs down across it once.
        float gold = MoveKit.Window(t, FlashTime, GildGone, 0.05f, GildGone - GildOff);
        Transform2D onScreen = _sprite.GetGlobalTransform();
        float size = onScreen.Y.Length();
        Vector2 middle = onScreen * _chest;
        float across = middle.X * 0.8f + middle.Y * 0.6f;
        float sweep = (t - FlashTime - 0.12f) / 0.42f;
        SetGild(gold, across + Mathf.Lerp(-2300f, 2300f, sweep) * size, sweep is > 0f and < 1f ? 300f * size : 0f);

        for (int i = 0; i < _slivers.Length; i++)
        {
            if (t - _slivers[i].Born > 0.5f)
            {
                _slivers[i] = NewSliver(t);
            }
        }

        _behind.QueueRedraw();
        _front.QueueRedraw();
    }

    private Sliver NewSliver(float born) => new()
    {
        X = _dice.RandfRange(-1500f, 1500f), Y = _dice.RandfRange(-2300f, 0f), Speed = _dice.RandfRange(3800f, 7500f),
        Long = _dice.RandfRange(260f, 620f), Born = born
    };

    /// <summary>Every paint material the sprite's pieces are drawn with: the helpers on its pictures, and any
    /// borrowed piece hung under them.</summary>
    private void FindPaints(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if ((child.IsClass("SpineSlotNode") || child.IsClass("SpineSprite"))
                && child.Get(NormalMaterial).AsGodotObject() is ShaderMaterial paint && !_paints.Contains(paint))
            {
                _paints.Add(paint);
            }

            FindPaints(child);
        }
    }

    private void SetGild(float gold, float glintAt, float glintWide)
    {
        foreach (ShaderMaterial paint in _paints)
        {
            if (GodotObject.IsInstanceValid(paint))
            {
                paint.SetShaderParameter(Gild, gold);
                paint.SetShaderParameter(GlintAt, glintAt);
                paint.SetShaderParameter(GlintWide, glintWide);
            }
        }
    }

    /// <summary>How far round the ring the gems have run.</summary>
    private static float Run(float t)
    {
        float run = Mathf.Max(0f, t - Appear);
        return 4.2f * run + 3.4f * run * run * run;
    }

    /// <summary>Where a gem is, how near the viewer (-1 far side of the ring, 1 near side) and how big.</summary>
    private (Vector2 At, float Near, float Size) Gem(int index, float t)
    {
        float angle = Run(t) + Mathf.Tau * index / Gems;
        float close = 1f - MoveCurve.Shape((t - Gather) / (FlashTime - Gather), Ease.In);
        float near = Mathf.Sin(angle);
        float bob = 70f * Mathf.Sin(t * 5f + index * 1.9f) * close;
        // The ring sits at the waist and comes up to the chest as it closes.
        Vector2 middle = _chest + new Vector2(0f, 420f * close);
        Vector2 at = middle + new Vector2(Mathf.Cos(angle) * RingWide, near * RingDeep + bob) * close;
        float pop = MoveCurve.Shape((t - Appear - AppearGap * index) / 0.16f, Ease.Back);
        return (at, near, GemSize * pop * (1f + 0.2f * near) * Mathf.Lerp(0.5f, 1f, close));
    }

    private void DrawBehind()
    {
        float t = _time;
        if (t < 0f)
        {
            return;
        }

        Blaze(t);
        Prism(t);
        GemsOn(_light, t, false);
        _light.Flush(_behind);
    }

    private void DrawFront()
    {
        float t = _time;
        if (t < 0f)
        {
            return;
        }

        GemsOn(_near, t, true);

        float age = t - FlashTime;
        if (age is >= 0f and < 0.40f)
        {
            float wave = MoveCurve.Shape(age / 0.40f, Ease.Out);
            float fade = 1f - age / 0.40f;
            float radius = 370f + 3400f * wave;
            for (int i = 0; i < Gems; i++)
            {
                float a = i * Mathf.Tau / Gems + 0.2f * wave;
                Color colour = Rainbow[i].Lerp(Colors.White, 0.52f);
                _near.Arc(_chest, radius, a, a + Mathf.Tau / Gems, 12, new Color(colour, fade), 96f * fade);
            }
            float flash = 1f - MoveCurve.Shape(age / 0.16f, Ease.InOut);
            _near.Halo(_chest, 0f, 2950f, new Color(Colors.White, flash), new Color(AuraHot, 0f));
        }

        // Slivers of light streaming up past it while the power is on.
        float on = MoveKit.Window(t, FlashTime + 0.05f, Rest + 0.25f, 0.1f, 0.35f);
        if (on > 0f)
        {
            GroundWave(age, on);
            Spark(age, on);
            foreach (Sliver sliver in _slivers)
            {
                float rise = (t - sliver.Born) / 0.5f;
                if (rise is <= 0f or >= 1f) continue;
                float scale = on * Mathf.Sin(Mathf.Pi * rise);
                Vector2 at = new(_chest.X + sliver.X + 125f * Mathf.Sin(t * 9f + sliver.X),
                    sliver.Y - sliver.Speed * rise * 0.5f);
                Vector2 tip = new(sliver.X * 0.042f, -sliver.Long * scale);
                Vector2 w = Vector2.Right * (35f * scale);
                _near.Quad(at - w, at + tip, at + w, at - tip * 0.24f, new Color(ArcLight, on));
            }
        }

        // Stones off the floor, hanging in it, and dropped when it goes.
        float lift = MoveKit.Window(t, FlashTime, Rest + 0.35f, 0.25f, 0.2f);
        if (lift > 0f)
        {
            foreach (Stone stone in _stones)
            {
                float up = MoveCurve.Shape((t - FlashTime - stone.From) / 0.7f, Ease.Out) * (t < Rest + 0.15f ? 1f : lift);
                if (up <= 0f)
                {
                    continue;
                }

                Vector2 at = new(_chest.X + stone.At.X, stone.At.Y - stone.Rise * up + 30f * Mathf.Sin(t * 4f + stone.Turn));
                Vector2 along = Vector2.FromAngle(stone.Turn + stone.Spin * t) * (stone.Size * 0.86f * lift);
                Vector2 side = along.Orthogonal() * 0.72f;
                Vector2 cut = at - along * 0.27f - side * 0.93f;
                _near.Quad(at + along, at + side, at - along, cut, Ink);
                _near.Triangle(at - along, cut, at + along * 0.46f, StoneFace);
                _near.Triangle(at - along, cut, at - along * 0.5f, AuraHot);
            }
        }
        _near.Flush(_front);
    }

    /// <summary>The gems on one side of the body: the far half of the ring behind it, the near half in front.</summary>
    private void GemsOn(ShapeBatch batch, float t, bool near)
    {
        if (t >= FlashTime) return;

        // Sample along the orbit. Split each ribbon at the side of the body, so even
        // when the gems are moving fast a tail never jumps from back to front.
        const int steps = 10;
        for (int i = 0; i < Gems; i++)
        {
            var head = Gem(i, t);
            if (head.Size <= 12f) continue;
            var prev = head;
            Vector2 edge = default;
            Color start = new(Rainbow[i].Lerp(Colors.White, 0.25f), 0.88f);
            for (int j = 1; j <= steps; j++)
            {
                float u = j / (float)steps;
                var tail = Gem(i, t - u * 0.088f);
                if (tail.Size <= 0f) break;
                Vector2 normal = (prev.At - tail.At).Normalized().Orthogonal();
                if (j == 1) edge = normal * (head.Size * 0.50f);
                Vector2 end = normal * (tail.Size * 0.50f * (1f - u));
                Color finish = new(Rainbow[i], 0.85f * (1f - u));
                if ((prev.Near + tail.Near >= 0f) == near)
                {
                    batch.Triangle(prev.At + edge, prev.At - edge, tail.At + end, start, start, finish);
                    batch.Triangle(prev.At - edge, tail.At - end, tail.At + end, start, finish, finish);
                }
                prev = tail;
                edge = end;
                start = finish;
            }
        }

        for (int i = 0; i < Gems; i++)
        {
            (Vector2 at, float depth, float size) = Gem(i, t);
            if (size <= 12f || (depth >= 0f) != near) continue;
            batch.Place(new Transform2D(0.25f * Mathf.Sin(t * 4f + i), new Vector2(size, size), 0f, at));
            Jewel(batch, Rainbow[i]);
            batch.Unplace();
        }
    }

    private static void Jewel(ShapeBatch batch, Color colour)
    {
        Vector2 a = new(-0.5f, -0.72f), b = new(0.5f, -0.72f), c = new(0.92f, -0.2f), d = new(0f, 1f), e = new(-0.92f, -0.2f);
        Vector2 f = new(-0.3f, -0.2f), g = new(0.3f, -0.2f);
        batch.Halo(Vector2.Zero, 0f, 1.85f, new Color(colour, 0.58f), new Color(colour, 0f));
        batch.Quad(a * 1.14f, b * 1.14f, c * 1.14f, e * 1.14f, Ink);
        batch.Triangle(e * 1.14f, c * 1.14f, d * 1.16f, Ink);
        batch.Quad(a, b, c, e, colour.Lerp(Colors.White, 0.38f));
        batch.Triangle(a, f, e, colour.Lerp(Colors.White, 0.12f));
        batch.Triangle(b, c, g, colour.Darkened(0.12f));
        batch.Triangle(e, f, d, colour);
        batch.Triangle(f, g, d, colour.Lerp(Colors.White, 0.2f));
        batch.Triangle(g, c, d, colour.Darkened(0.3f));
        batch.Quad(new(-0.32f, -0.62f), new(0.05f, -0.62f), new(-0.08f, -0.42f), new(-0.4f, -0.42f),
            colour.Lerp(Colors.White, 0.88f));
    }

    // The seven colours refract only at the tips, leaving the centre of the flash nearly white.
    private void Prism(float t)
    {
        float age = t - FlashTime;
        float draw = MoveKit.Window(age, -0.24f, 0.32f, 0.24f, 0.32f);
        if (draw <= 0f) return;
        float strike = MoveCurve.Shape(age / 0.12f, Ease.Out);
        _light.Halo(_chest, 0f, 2100f + 2400f * strike, new Color(AuraHot, draw), new Color(AuraMid, 0f));
        if (age < 0f) return;

        for (int i = 0; i < Gems * 2; i++)
        {
            float angle = Mathf.Tau * i / (Gems * 2) + 0.21f + 0.17f * strike;
            Vector2 way = Vector2.FromAngle(angle);
            Vector2 across = way.Orthogonal();
            float length = (3200f + 2300f * Hash(i)) * strike;
            float width = (130f + 260f * Hash(i + 32)) * draw;
            Vector2 end = _chest + way * length;
            Vector2 shoulder = _chest + way * length * 0.52f;
            Color colour = new(Rainbow[i % Gems].Lerp(AuraHot, 0.22f), draw * 0.86f);
            Color tip = new(colour, 0f);
            Color white = new(Colors.White, draw);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 edge = shoulder + across * (width * side);
                _light.Triangle(_chest, shoulder, edge, white, white, colour);
                _light.Triangle(shoulder, edge, end, white, colour, tip);
            }
        }
    }

    // Each stroke follows a quadratic curve from the floor to its tip. The broad
    // strokes overlap like cels. Narrow slices break away on the next exposure.
    private void Blaze(float t)
    {
        float age = t - FlashTime;
        if (age <= 0f || t >= Rest + 0.38f) return;
        float open = MoveCurve.Shape(age / 0.155f, Ease.Out);
        float release = MoveCurve.Shape((t - Rest + 0.09f) / 0.47f, Ease.InOut);
        float kick = Mathf.Exp(-age * 9f);
        float frame = Mathf.Floor(age * 15f) / 15f;
        float breath = Mathf.Sin(14f * frame);
        float width = 1f + 0.32f * kick + 0.028f * breath - 0.15f * release;
        float height = open * (1f + 0.035f * Mathf.Sin(16f * frame) + 0.08f * kick);
        _light.Place(new Transform2D(0f, new Vector2(width, -height), 0f, new Vector2(_chest.X, -32f)));

        // A low kick out to either side, taller hooks at the shoulders and an off-centre crown.
        for (int layer = 0; layer < 3; layer++)
        {
            Color fill = layer switch { 0 => AuraDeep, 1 => AuraMid, _ => AuraHot };
            float inset = 1f - layer * 0.125f;
            float top = 1f - layer * 0.085f;
            float peel = Mathf.Clamp(release * (1f + 0.23f * layer), 0f, 1f);
            if (peel >= 1f) break;
            float sway = Mathf.Sin(frame * 10f - layer * 0.6f);
            Plume(new(0, 0), new(-540 * sway, 2180), new((110 + 320 * sway) * inset, (4390 + 170 * breath) * top),
                1950 * inset, peel, fill);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float x = sign * inset;
                float a = Mathf.Sin(13f * frame + sign * 1.7f - 0.35f * layer);
                float b = Mathf.Sin(19f * frame - sign * 0.8f + 0.3f * layer);
                Plume(new(230 * x, 0), new(870 * x, 1340), new((1170 + 210 * b) * x, (3780 + 380 * a - sign * 150) * top),
                    1460 * inset, peel, fill);
                Plume(new(520 * x, 0), new(1700 * x, 1220), new((1730 + 150 * a) * x, (2990 + 430 * b + sign * 180) * top),
                    1160 * inset, peel, fill);
                Plume(new(650 * x, 0), new(1450 * x, 510), new((2210 + 140 * b) * x, (1950 - 380 * a) * top),
                    890 * inset, peel, fill);
                Plume(new(260 * x, 10), new(1290 * x, 165), new((2050 - 250 * a) * x, (640 + 190 * b) * top),
                    680 * inset, peel, fill);
            }
        }

        // Detached ink-like slashes. Vary the timing on each side of the pose.
        for (int side = -1; side <= 1; side += 2)
        {
            float tilt = Mathf.Sin(14f * frame + side * 2f);
            Plume(new(520 * side, 0), new(1190 * side, 640),
                new((1240 + 160 * tilt) * side, 2380 - 360 * tilt), 285, release, ArcLight);
            Plume(new(465 * side, 1570), new(740 * side, 2250),
                new((665 - 170 * tilt) * side, 3110 + 300 * tilt), 148, release, ArcLight);
            for (int i = 0; i < 5; i++)
            {
                float life = (frame * (1.63f + i * 0.12f) + i * 0.29f + side * 0.13f + 1f) % 1f;
                float h = 360f + life * 2970f;
                float x = (1190f + Mathf.Sin(life * 3.75f) * 615f + (i % 3) * 200f) * side;
                float thin = Mathf.Sin(life * Mathf.Pi);
                Plume(new(x - 450 * side, h - 580), new(x + 120 * side, h - 170),
                    new(x + side * (450 - 540 * life), h + 240 + 700 * thin),
                    (i % 2 == 0 ? 170 : 87) * thin, release, i % 2 == 0 ? AuraMid : ArcLight);
            }
        }
        _light.Unplace();
    }

    private void Plume(Vector2 root, Vector2 bend, Vector2 tip, float width, float peel, Color colour)
    {
        Vector2 left = root, right = root;
        for (int j = 0; j <= 12; j++)
        {
            float u = Mathf.Lerp(peel, 1f, j / 12f);
            float v = 1f - u;
            Vector2 p = v * v * root + 2f * v * u * bend + u * u * tip;
            float half = width * 2f * v * (u - peel) * (1.48f - 1.29f * u);
            Vector2 a = p - Vector2.Right * half, b = p + Vector2.Right * half;
            if (j > 0) _light.Quad(left, right, b, a, colour);
            left = a;
            right = b;
        }
    }

    // The leading edge of the shock skims the ground and splits as it runs out.
    private void GroundWave(float age, float power)
    {
        float progress = MoveCurve.Shape(age / 0.48f, Ease.Out);
        float life = 1f - Mathf.Clamp(age / 0.48f, 0f, 1f);
        if (life > 0f)
        {
            float r = 550f + 3150f * progress;
            _near.Place(new Transform2D(0f, new Vector2(1f, 0.14f), 0f, new Vector2(_chest.X, -55f)));
            _near.Arc(Vector2.Zero, r * 0.94f, 0f, Mathf.Tau, 64, new Color(AuraMid, life), 210f * life);
            _near.Arc(Vector2.Zero, r, 0f, Mathf.Tau, 64, new Color(Colors.White, life), 36f + 118f * life);
            _near.Unplace();
        }
        for (int i = 0; i < 15; i++)
        {
            float seed = Hash(i + 10);
            float ageOf = (age - 0.14f * seed) / (0.42f + Hash(i) * 0.33f);
            if (ageOf is <= 0f or >= 1f) continue;
            float sign = (i % 2) * 2 - 1;
            float distance = (1350f + seed * 1420f) * MoveCurve.Shape(ageOf, Ease.Out);
            Vector2 center = new(_chest.X + sign * (750f + distance), -55f - ageOf * ageOf * seed * 375f);
            float radius = (120f + seed * 151f) * Mathf.Sin(Mathf.Pi * Mathf.Sqrt(ageOf)) * power;
            for (int k = 0; k < 3; k++)
            {
                Vector2 at = center + new Vector2(sign * (k - 1) * radius, -radius * (k == 1 ? 0.51f : 0.12f));
                float size = radius * (k == 1 ? 1f : 0.64f);
                _near.Circle(at, size, new Color(DustShadow, 0.78f));
                _near.Circle(at - new Vector2(sign * 0.16f, 0.21f) * size, size * 0.86f, new Color(DustBody, 0.93f));
                _near.Circle(at - new Vector2(sign * 0.34f, 0.48f) * size, size * 0.55f, new Color(DustLight, 0.72f));
            }
        }
    }

    private void Spark(float age, float power)
    {
        // Brief white-gold branches around the shoulders. Only the crackle steps between frames.
        int beat = Mathf.FloorToInt(age * 10f);
        if (beat % 4 == 3) return;
        float side = beat % 3 == 0 ? -1f : 1f;
        float y = -750f - 1300f * Hash(beat + 50);
        Vector2 at = new(_chest.X + side * 1230f, y);
        for (int i = 0; i < 7; i++)
        {
            float seed = Hash(beat * 11 + i);
            Vector2 to = new(_chest.X + side * (1350f + seed * 640f), y - (i + 1) * 192f);
            if (i % 3 == 1) to.Y += 268f;
            _near.Line(at, to, new Color(AuraDeep, power), 58f);
            _near.Line(at, to, new Color(Colors.White, power), 29f);
            if (i == 3)
                _near.Triangle(to, to + new Vector2(side * 388f, -262f), to + new Vector2(0f, 31f), AuraHot with { A = power });
            at = to;
        }
    }

    private static float Hash(float seed)
    {
        float value = Mathf.Sin(seed * 12.9898f) * 43758.5453f;
        return value - Mathf.Floor(value);
    }
}
