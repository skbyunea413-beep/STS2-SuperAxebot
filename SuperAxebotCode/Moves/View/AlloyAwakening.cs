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
/// Everything is drawn here from flat shapes; the gold is the paint shader's (its "gild" value), set on
/// whatever paint materials the sprite's pieces carry.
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
    private const float Floor = 40f;

    private static readonly Color Ink = new("17141c");
    private static readonly Color[] Rainbow =
    [
        new("e8413c"), new("f08a2a"), new("f2d43a"), new("4fc850"), new("38c8d8"), new("3f78e8"), new("9a52e0")
    ];

    private static readonly Color AuraDeep = new("c8721a");
    private static readonly Color AuraMid = new("f0b42a");
    private static readonly Color AuraHot = new("ffe27a");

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
        GemsOn(_behind, t, false);
    }

    private void DrawFront()
    {
        float t = _time;
        if (t < 0f)
        {
            return;
        }

        GemsOn(_front, t, true);

        // Rings of every colour running out from the chest.
        float wave = (t - FlashTime) / 0.5f;
        if (wave is >= 0f and < 1f)
        {
            // One band, the seven side by side, red outermost.
            float out_ = MoveCurve.Shape(wave, Ease.Out);
            float width = 95f * (1f - wave * wave * wave);
            for (int i = 0; i < Gems; i++)
            {
                float radius = 1500f + 4200f * out_ - width * i;
                _front.DrawArc(_chest, radius, 0f, Mathf.Tau, 48, Rainbow[i], width + 4f);
            }
        }

        // Slivers of light streaming up past it while the power is on.
        float on = MoveKit.Window(t, FlashTime + 0.05f, Rest + 0.25f, 0.1f, 0.35f);
        if (on > 0f)
        {
            foreach (Sliver sliver in _slivers)
            {
                float age = (t - sliver.Born) / 0.5f;
                if (age is < 0f or > 1f)
                {
                    continue;
                }

                Vector2 foot = new(_chest.X + sliver.X, sliver.Y - sliver.Speed * age * 0.5f);
                float wide = 34f * on * Mathf.Sin(Mathf.Pi * age);
                if (wide < 3f)
                {
                    continue;
                }

                _front.DrawColoredPolygon(
                    [foot + new Vector2(-wide, 0f), foot + new Vector2(0f, -sliver.Long), foot + new Vector2(wide, 0f), foot + new Vector2(0f, sliver.Long * 0.25f)],
                    AuraHot with { A = 0.85f });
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

                // Twice the size they would be as mere pebbles: they have to be seen.
                Vector2 at = new(_chest.X + stone.At.X, stone.At.Y - stone.Rise * up + 30f * Mathf.Sin(t * 4f + stone.Turn));
                Vector2 along = Vector2.FromAngle(stone.Turn + stone.Spin * t) * stone.Size;
                Vector2 side = along.Orthogonal() * 0.7f;
                _front.DrawColoredPolygon([at + along * 1.25f, at + side * 1.2f, at - along * 1.2f, at - side * 1.2f], Ink);
                _front.DrawColoredPolygon([at + along, at + side, at - along, at - side], new Color("6b5a4e"));
            }
        }
    }

    /// <summary>The gems on one side of the body: the far half of the ring behind it, the near half in front.</summary>
    private void GemsOn(Node2D on, float t, bool near)
    {
        if (t >= FlashTime)
        {
            return;
        }

        for (int i = 0; i < Gems; i++)
        {
            (Vector2 at, float depth, float size) = Gem(i, t);
            if (size <= 12f || depth >= 0f != near)
            {
                continue;
            }

            // What it leaves behind it: where it was a moment ago, thinner each time.
            for (int ghost = 3; ghost >= 1; ghost--)
            {
                float before = t - 0.022f * ghost;
                if (before <= Appear + AppearGap * i)
                {
                    continue;
                }

                (Vector2 was, float _, float wasSize) = Gem(i, before);
                if (wasSize < 12f || at.DistanceSquaredTo(was) < 100f)
                {
                    continue;
                }

                Vector2 way = (at - was).Normalized();
                Vector2 wide = way.Orthogonal() * wasSize * (0.75f - 0.17f * ghost);
                on.DrawColoredPolygon([was + wide, at + wide * 0.9f, at - wide * 0.9f, was - wide], Rainbow[i] with { A = 0.62f - 0.15f * ghost });
            }

            Jewel(on, at, size, Rainbow[i], 0.25f * Mathf.Sin(t * 4f + i));
        }
    }

    /// <summary>A cut gem: a flat top, a wide girdle and a point, in flat facets.</summary>
    private static void Jewel(Node2D on, Vector2 at, float size, Color colour, float tilt)
    {
        Transform2D place = new(tilt, new Vector2(size, size), 0f, at);
        Vector2[] Points(params Vector2[] points) => points.Select(point => place * point).ToArray();
        Vector2 a = new(-0.5f, -0.72f), b = new(0.5f, -0.72f), c = new(0.92f, -0.2f), d = new(0f, 1f), e = new(-0.92f, -0.2f);
        Vector2 f = new(-0.3f, -0.2f), g = new(0.3f, -0.2f);
        on.DrawColoredPolygon(Points(a * 1.22f + new Vector2(0f, 0.02f), b * 1.22f + new Vector2(0f, 0.02f), c * 1.2f, d * 1.22f, e * 1.2f), Ink);
        on.DrawColoredPolygon(Points(a, b, c, e), colour.Lerp(Colors.White, 0.38f));
        on.DrawColoredPolygon(Points(a, f, e), colour.Lerp(Colors.White, 0.12f));
        on.DrawColoredPolygon(Points(b, c, g), colour.Darkened(0.12f));
        on.DrawColoredPolygon(Points(e, f, d), colour);
        on.DrawColoredPolygon(Points(f, g, d), colour.Lerp(Colors.White, 0.2f));
        on.DrawColoredPolygon(Points(g, c, d), colour.Darkened(0.3f));
        on.DrawColoredPolygon(Points(new Vector2(-0.32f, -0.62f), new Vector2(0.05f, -0.62f), new Vector2(-0.08f, -0.42f), new Vector2(-0.4f, -0.42f)),
            colour.Lerp(Colors.White, 0.75f));
    }

    /// <summary>The light of all seven, split as by a prism: a ray of each colour out of the chest, turning.</summary>
    private void Prism(float t)
    {
        float burst = (t - FlashTime) / 0.6f;
        if (burst is < 0f or >= 1f)
        {
            return;
        }

        float open = Mathf.Sin(Mathf.Pi * Mathf.Pow(burst, 0.55f));
        float reach = 8000f * MoveCurve.Shape(burst / 0.22f, Ease.Out);
        float turn = 0.5f + 0.5f * burst;
        // The seven colours in their order, three times round, every other ray short.
        const int rays = Gems * 3;
        for (int i = 0; i < rays; i++)
        {
            float angle = turn + Mathf.Tau * i / rays;
            bool tall = i % 2 == 0;
            float half = (tall ? 0.085f : 0.055f) * open;
            float far = reach * (tall ? 1f : 0.62f);
            if (half < 0.004f || far < 50f)
            {
                // Too thin a shape to draw.
                continue;
            }

            _behind.DrawColoredPolygon(
                [_chest, _chest + Vector2.FromAngle(angle - half) * far, _chest + Vector2.FromAngle(angle + half) * far],
                Rainbow[i % Gems] with { A = 0.94f });
        }
    }

    /// <summary>The blaze standing off the body while the power is on it: jagged, running upward, in three
    /// flat tones, with its foot on the floor.</summary>
    private void Blaze(float t)
    {
        float on = MoveKit.Window(t, FlashTime, Rest + 0.45f, 0.09f, 0.5f);
        if (on <= 0f)
        {
            return;
        }

        // Thrown out wide as it bursts, then standing.
        float swell = 1f + 0.5f * Mathf.Exp(-9f * (t - FlashTime));
        Flame(t, 1f * swell * on, AuraDeep with { A = 0.9f }, 0f);
        Flame(t, 0.8f * swell * on, AuraMid, 1.7f);
        Flame(t, 0.56f * swell * on, AuraHot, 3.1f);

        // Flat on the floor: a ring thrown out as it bursts.
        float wave = (t - FlashTime) / 0.45f;
        if (wave is >= 0f and < 1f)
        {
            float radius = 500f + 3600f * MoveCurve.Shape(wave, Ease.Out);
            _behind.DrawSetTransform(new Vector2(_chest.X, -20f), 0f, new Vector2(1f, 0.16f));
            _behind.DrawArc(Vector2.Zero, radius, 0f, Mathf.Tau, 40, AuraHot with { A = 0.9f }, 700f * (1f - wave));
            _behind.DrawSetTransform(Vector2.Zero);
        }
    }

    private void Flame(float t, float size, Color colour, float offset)
    {
        const int points = 26;
        // The tongues change a dozen times a second, and each change is a step up the body.
        float step = Mathf.Floor(t * 13f);
        Vector2 middle = _chest + new Vector2(0f, 150f);
        Vector2[] outline = new Vector2[points];
        for (int i = 0; i < points; i++)
        {
            float angle = Mathf.Tau * i / points;
            Vector2 way = new(Mathf.Sin(angle), -Mathf.Cos(angle));
            // Taller than wide, and tallest straight up.
            float up = Mathf.Max(0f, way.Y * -1f);
            float reach = Mathf.Lerp(1500f, 3500f, up * up);
            float tongue = Hash(i * 3.7f + step * 1.3f + offset);
            bool tip = (i + (int)step) % 2 == 0;
            reach *= tip ? 0.8f + 0.5f * tongue : 0.55f + 0.14f * tongue;
            Vector2 at = middle + way * reach * size;
            if (tip)
            {
                // A tongue at the side licks upward.
                at.Y -= Mathf.Abs(way.X) * reach * size * 0.5f;
            }

            // Its foot is on the floor: a tongue that would go under it is cut short where it meets it.
            if (at.Y > Floor)
            {
                at = middle + way * ((Floor - middle.Y) / way.Y);
            }

            outline[i] = at;
        }

        for (int i = 0; i < points; i++)
        {
            Vector2 a = outline[i] - middle;
            Vector2 b = outline[(i + 1) % points] - middle;
            if (Mathf.Abs(a.Cross(b)) > 400f)
            {
                _behind.DrawColoredPolygon([middle, outline[i], outline[(i + 1) % points]], colour);
            }
        }
    }

    private static float Hash(float seed)
    {
        float value = Mathf.Sin(seed * 12.9898f) * 43758.5453f;
        return value - Mathf.Floor(value);
    }
}
