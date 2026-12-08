using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>
/// 고철 주머니: the belly grate bangs open and the Axebot digs scrap out of its own furnace as out of a bottomless
/// pocket, both arms going round like windmills, one after the other, each turn scooping at the furnace mouth
/// and flinging what it found at the enemy: gears, nuts, bolts, bent plates, pipes, springs, cans, a wrench.
/// As many pieces hit as the card has blows; as many again fly wide, over its head and behind it, and litter
/// the floor. The grate slams when it is done.
///
/// (Asked for by the user, 2026-12-08: "도라에몽마냥 용광로 속에서 고철을 마구 꺼내는듯한 동작 ... 팔을 마구
/// 휘두르며 마구마구 고철을 던지는 것". The Axebot has no hands: the tools on its forearms do the scooping.)
///
/// The pieces that hit set the pace of the card's damage: <see cref="Struck"/> is raised as each one reaches
/// the enemy. Pieces already thrown fly on and fall when the move itself is over or cut short.
/// </summary>
public sealed class ScrapPouch : IAxebotMove
{
    // The beats, in seconds.
    private const float Open = 0.1f; // the grate bangs open
    private const float FirstThrow = 0.3f; // the first piece leaves the axe
    private const float SlowestGap = 0.13f; // between the first throws
    private const float GapStep = 0.007f; // each gap shorter than the last by this much
    private const float QuickestGap = 0.07f;

    /// <summary>A piece's time in the air, from the arm to the enemy.</summary>
    public const float Flight = 0.2f;

    /// <summary>How far round its turn an arm lets go, counted from the scoop at the furnace mouth (which is
    /// where the idle stance has it): 70 degrees on, pointing ahead and a little up.</summary>
    private const float ReleaseAt = 70f / 360f;

    /// <summary>The same in throws: two throws to a turn, one from each arm.</summary>
    private const float Lead = 2f * ReleaseAt;

    /// <summary>From the axe's root to the blade, in rig units: where its piece leaves it.</summary>
    private const float AxeReach = 380f;

    private const int Kinds = 8;
    private const float Gravity = 2700f; // screen pixels a second, a second, for an Axebot of the usual size
    private const float UsualUnit = 0.14f;

    private static readonly Color Steel = new(0.62f, 0.63f, 0.66f);
    private static readonly Color SteelLight = new(0.8f, 0.81f, 0.83f);
    private static readonly Color SteelDark = new(0.2f, 0.19f, 0.22f);
    private static readonly Color Rust = new(0.58f, 0.33f, 0.22f);
    private static readonly Color RustLight = new(0.74f, 0.47f, 0.3f);
    private static readonly Color Brass = new(0.75f, 0.6f, 0.3f);
    private static readonly Color BrassLight = new(0.9f, 0.78f, 0.46f);

    /// <summary>When piece number <paramref name="index"/> (0 the first) leaves the arm.</summary>
    public static float ThrowTimeFor(int index)
    {
        float time = FirstThrow;
        for (int i = 1; i <= index; i++)
        {
            time += Gap(i);
        }

        return time;
    }

    /// <summary>When it reaches the enemy: its blow's damage is due.</summary>
    public static float StrikeTimeFor(int index) => ThrowTimeFor(index) + Flight;

    /// <summary>Seconds until the Axebot is back in its idle stance after throwing this many.</summary>
    public static float LengthFor(int count)
    {
        count = Mathf.Max(count, 1);
        (float _, float wind) = Rest(count - 1, Gap(count));
        return ThrowTimeFor(count - 1) + wind + Settle;
    }

    private const float Settle = 0.1f;

    private static float Gap(int index) => Mathf.Max(QuickestGap, SlowestGap - GapStep * index);

    /// <summary>From this many throws on, where the arms come to rest (both in the idle stance again: a whole
    /// number of turns) and how long they take to get there, slowing all the way.</summary>
    private static (float To, float For) Rest(float from, float gap)
    {
        float to = 2f * Mathf.Ceil((from + 0.9f + Lead) / 2f) - Lead;
        return (to, Mathf.Clamp(2f * (to - from) * gap, 0.28f, 0.5f));
    }

    private sealed class Piece
    {
        public required Node2D Node;
        public int Blow = -1; // which of the card's blows it is; -1 for one that flies wide
        public bool Last;
        public Vector2 From;
        public Vector2 To;
        public float Arc;
        public float Age;
        public Vector2 At;
        public Vector2 Speed;
        public float Turn;
        public float Spin;
        public float Size;
        public float Floor;
        public bool Loose; // on its own: thrown wide, or bounced off the enemy
        public bool Bounced;
        public float Lain = -1f; // how long it has lain on the floor
    }

    private readonly Node2D _sprite;
    private readonly BonePuppet _puppet;
    private readonly FurnaceHatch _hatch;
    private readonly int _cog;
    private readonly int _torso;
    private readonly int _head;
    private readonly int _armR;
    private readonly int _forearmR;
    private readonly int _armL;
    private readonly int _forearmL;
    private readonly int _axe;
    private readonly int _hammer;
    private readonly int _footR;
    private readonly int _footL;

    private readonly Node2D _fx = new();
    private readonly Node2D _debris = new() { Name = "ScrapPouchDebris" };
    private readonly ImpactFx[] _impacts = new ImpactFx[4];
    private readonly CpuParticles2D[] _spit = new CpuParticles2D[3];
    private readonly RandomNumberGenerator _random = new();
    private readonly List<Piece> _pieces = [];

    private FurnacePalette _palette = FurnacePalette.From(FurnacePalette.FactoryGlow);
    private Color _molten = Colors.White;

    private float _clock = -1f;
    private float _time;
    private float _drawn; // the move's time when its effects were last worked out
    private ulong _flownFrame = ulong.MaxValue;
    private float[] _release = [];
    private int _count;
    private int _thrown;
    private int _scoops;
    private int _nextImpact;
    private int _nextSpit;
    private float _windFrom; // when the arms start to slow
    private float _windC; // how many throws round they were then
    private float _windTo; // ...and where they come to rest
    private float _windFor;
    private bool _slammed;
    private float _unit = UsualUnit;
    private Vector2 _target;
    private Vector2 _ahead = Vector2.Right; // the way the Axebot faces, on screen
    private float _floor;

    /// <summary>The beats of the move as they pass: "open" (the grate), "spin" (the arms start round),
    /// "throw", "hit" (a piece reaches the enemy), "slam" (the grate), "end".</summary>
    public event Action<string>? Beat;

    /// <summary>A piece has reached the enemy: which of the blows (0 the first), and whether it is the last.</summary>
    public event Action<int, bool>? Struck;

    public bool Playing => _clock >= 0f;

    /// <summary>Seconds since the move started.</summary>
    public float Clock => _clock;

    public ScrapPouch(Node2D sprite, BonePuppet puppet, FurnaceHatch hatch, MoveArt art)
    {
        _sprite = sprite;
        _puppet = puppet;
        _hatch = hatch;
        _cog = puppet.Bone("cog");
        _torso = puppet.Bone("body");
        _head = puppet.Bone("head");
        _armR = puppet.Bone("arm_upper_r");
        _forearmR = puppet.Bone("arm_lower_r");
        _armL = puppet.Bone("arm_upper_l");
        _forearmL = puppet.Bone("arm_lower_l");
        _axe = puppet.Bone("axe");
        _hammer = puppet.Bone("hammer_extension");
        _footR = puppet.Bone("leg_ik_r");
        _footL = puppet.Bone("leg_l_ik");

        _fx.Visible = false;
        sprite.AddChild(_fx);
        for (int i = 0; i < _impacts.Length; i++)
        {
            _impacts[i] = new ImpactFx(_fx, art);
        }

        // What the furnace spits as an arm digs into it.
        for (int i = 0; i < _spit.Length; i++)
        {
            _spit[i] = new CpuParticles2D
            {
                Emitting = false, OneShot = true, Explosiveness = 0.95f, Amount = 6, Lifetime = 0.4f, LocalCoords = true,
                Texture = art.Drop, ParticleFlagAlignY = true, Direction = new Vector2(-0.7f, -1f), Spread = 50f,
                Gravity = new Vector2(0f, 9000f), InitialVelocityMin = 1400f, InitialVelocityMax = 4200f, DampingMin = 800f,
                DampingMax = 800f, ScaleAmountMin = 0.9f, ScaleAmountMax = 2f,
                ScaleAmountCurve = MoveKit.Shape((0f, 1f), (0.7f, 0.8f), (1f, 0f))
            };
            _fx.AddChild(_spit[i]);
        }

        // The pieces are drawn where whoever plays the move says; they go when the Axebot does.
        sprite.TreeExiting += () =>
        {
            if (GodotObject.IsInstanceValid(_debris))
            {
                _debris.QueueFree();
            }
        };
        SetColours(_palette);
    }

    public void SetColours(FurnacePalette palette)
    {
        _palette = palette;
        // A picture multiplied by this is the colour of the furnace: just out of it, still glowing.
        _molten = new Color(palette.Mid.R * 2.4f, palette.Mid.G * 2.2f, palette.Mid.B * 2f);
        foreach (ImpactFx impact in _impacts)
        {
            impact.SetColours(palette);
        }

        foreach (CpuParticles2D spit in _spit)
        {
            spit.ColorRamp = palette.Cooling();
        }
    }

    /// <summary>Starts the move from the top.</summary>
    /// <param name="target">The middle of the enemy, in screen (canvas) coordinates; null throws straight ahead.</param>
    /// <param name="count">How many pieces hit: the card's blows.</param>
    /// <param name="layer">What the pieces are drawn on: something in front of the fighters. Null draws them
    /// where the Axebot is drawn.</param>
    public void Start(Vector2? target, int count, Node? layer = null)
    {
        Stop();
        _random.Randomize();
        Transform2D home = _sprite.GetGlobalTransform();
        _unit = home.BasisXform(Vector2.Right).Length();
        // The rig faces left.
        _ahead = home.BasisXform(Vector2.Left).Normalized();
        _floor = home.Origin.Y;
        _target = target ?? home.Origin + _ahead * 5200f * _unit + new Vector2(0f, -1300f * _unit);

        Node parent = layer ?? _sprite.GetParent();
        if (_debris.GetParent() != parent)
        {
            _debris.GetParent()?.RemoveChild(_debris);
            parent.AddChild(_debris);
        }

        _count = Mathf.Max(count, 1);
        _release = new float[_count];
        for (int i = 0; i < _count; i++)
        {
            _release[i] = i == 0 ? FirstThrow : _release[i - 1] + Gap(i);
        }

        _thrown = 0;
        _scoops = 0;
        _slammed = false;
        WindDown(_release[^1], _count - 1, Gap(_count));
        _hatch.Engage(true);
        _clock = 0f;
        _time = 0f;
        _drawn = 0f;
        _fx.Visible = true;
    }

    /// <summary>That will do (the enemy is down): what is in the air flies on, nothing more is thrown, and
    /// the arms come to rest.</summary>
    public void Enough()
    {
        if (!Playing || _thrown == 0 || _thrown >= _count || _time >= _windFrom)
        {
            return;
        }

        float gap = Gap(Mathf.Max(_thrown, 1));
        float c = Round(_time);
        _count = _thrown;
        WindDown(_time, c, gap);
    }

    private void WindDown(float from, float c, float gap)
    {
        _windFrom = from;
        _windC = c;
        (_windTo, _windFor) = Rest(c, gap);
    }

    private float End => _windFrom + _windFor + Settle;

    private float Slam => _windFrom + Mathf.Min(_windFor * 0.6f, 0.22f);

    public void Stop()
    {
        if (!Playing)
        {
            return;
        }

        _clock = -1f;
        _puppet.Clear();
        _hatch.SetOpen(0f);
        _hatch.Engage(false);
        _fx.Visible = false;
        foreach (ImpactFx impact in _impacts)
        {
            impact.Hide();
        }

        foreach (CpuParticles2D spit in _spit)
        {
            spit.Emitting = false;
        }

        // What was on its way to the enemy never gets there as a blow: it drops.
        foreach (Piece piece in _pieces.Where(piece => !piece.Loose))
        {
            piece.Speed = (piece.To - piece.From) / Flight * 0.5f;
            piece.Loose = true;
            piece.Blow = -1;
        }
    }

    // ---- The arms' turning ---------------------------------------------------------------------------------

    /// <summary>How many throws round the arms are at this time: a whole number as each piece leaves
    /// (even ones the axe arm's, odd ones the hammer arm's), -<see cref="Lead"/> standing idle.</summary>
    private float Round(float t)
    {
        if (t >= _windFrom)
        {
            float left = 1f - Mathf.Clamp((t - _windFrom) / _windFor, 0f, 1f);
            return Mathf.Lerp(_windC, _windTo, 1f - left * left);
        }

        if (t <= _release[0])
        {
            // Drawn back a little first, then round and into the first throw at full speed.
            const float back = 0.14f;
            const float dip = 0.3f;
            if (t <= back)
            {
                return -Lead - dip * MoveCurve.Shape(t / back, Ease.Out);
            }

            float along = (t - back) / (_release[0] - back);
            return Mathf.Lerp(-Lead - dip, 0f, along * along);
        }

        for (int i = 1; i < _count; i++)
        {
            if (t < _release[i])
            {
                return i - 1 + (t - _release[i - 1]) / (_release[i] - _release[i - 1]);
            }
        }

        return _count - 1;
    }

    /// <summary>How far the hammer arm is behind the axe arm, in half turns: none standing idle, one while
    /// they throw in turn, two (a whole turn: none again) once they have come to rest.</summary>
    private float Apart(float t)
    {
        if (t >= _windFrom)
        {
            float left = 1f - Mathf.Clamp((t - _windFrom) / _windFor, 0f, 1f);
            return 2f - left * left;
        }

        return MoveCurve.Shape((t - 0.05f) / (_release[0] - 0.05f), Ease.InOut);
    }

    /// <summary>How much the forearm is opened (or folded, below 0) at each point of the turn, in degrees:
    /// as it idles at the scoop, flung out straight as it lets go, folded up over the top and down the back.</summary>
    private static float Forearm(float turn)
    {
        float along = turn - Mathf.Floor(turn);
        (float At, float Value)[] keys = [(0f, 0f), (ReleaseAt, 44f), (0.5f, -42f), (0.82f, -24f), (1f, 0f)];
        for (int i = 1; i < keys.Length; i++)
        {
            if (along <= keys[i].At)
            {
                float part = (along - keys[i - 1].At) / (keys[i].At - keys[i - 1].At);
                return Mathf.Lerp(keys[i - 1].Value, keys[i].Value, MoveCurve.Shape(part, Ease.InOut));
            }
        }

        return 0f;
    }

    // ---- The Axebot's body ---------------------------------------------------------------------------------

    public void Pose(float delta)
    {
        if (!Playing)
        {
            return;
        }

        _clock += delta;
        _time = _clock;
        float t = _time;
        if (t >= End)
        {
            Beat?.Invoke("end");
            Stop();
            return;
        }

        float c = Round(t);
        float busy = MoveCurve.Shape((t - 0.12f) / 0.14f, Ease.InOut) * (1f - MoveCurve.Shape((t - _windFrom) / (_windFor * 0.8f), Ease.InOut));
        float sway = Mathf.Sin(Mathf.Pi * c);

        // Round and round: the axe arm, and the hammer arm half a turn behind it.
        float right = c / 2f + ReleaseAt;
        float left = right + 0.5f * Apart(t);
        _puppet.Set(_armR, BonePuppet.Channel.Rotation, -360f * right);
        _puppet.Set(_forearmR, BonePuppet.Channel.Rotation, Forearm(right));
        _puppet.Set(_armL, BonePuppet.Channel.Rotation, -360f * left);
        _puppet.Set(_forearmL, BonePuppet.Channel.Rotation, Forearm(left));

        // It peers into its belly, crouched; then leans back out of the way of its own arms, hopping with
        // every throw, rocking from one arm to the other, stamping, the head going every which way.
        float peer = MoveKit.Window(t, 0f, FirstThrow, 0.1f, 0.14f);
        float jolt = t >= Slam ? Mathf.Exp(-(t - Slam) * 16f) : 0f;
        _puppet.Set(_cog, BonePuppet.Channel.Y, -110f * peer + 34f * Mathf.Cos(Mathf.Tau * c) * busy - 50f * jolt);
        _puppet.Set(_cog, BonePuppet.Channel.X, 60f * busy + 14f * sway * busy);
        _puppet.Set(_torso, BonePuppet.Channel.Rotation, 11f * peer - 11f * busy + 5.5f * sway * busy + 7f * jolt);
        _puppet.Set(_head, BonePuppet.Channel.Rotation,
            15f * peer + (11f + 9f * Mathf.Sin(Mathf.Pi * c + 0.9f) + 3.5f * Mathf.Sin(t * 43f)) * busy + 9f * jolt);
        _puppet.Set(_footR, BonePuppet.Channel.Y, 85f * Mathf.Max(0f, sway) * busy);
        _puppet.Set(_footL, BonePuppet.Channel.Y, 85f * Mathf.Max(0f, -sway) * busy);

        // The grate: bangs open, stands open, slams. The furnace flares each time an arm goes into it.
        float open = MoveCurve.Shape((t - (Open - 0.04f)) / 0.1f, Ease.Back);
        float shut = Mathf.Clamp((t - (Slam - 0.08f)) / 0.08f, 0f, 1f);
        _hatch.SetOpen(Mathf.Min(open, 1.04f) * (1f - shut * shut * shut));
        _hatch.SetFire(0.75f + 0.45f * (0.5f + 0.5f * Mathf.Cos(Mathf.Tau * (c + Lead))) * busy, t);
    }

    // ---- Everything else -----------------------------------------------------------------------------------

    public void Draw()
    {
        // Once a frame, whoever asks: the pieces fly on after the move is over.
        ulong frame = Engine.GetProcessFrames();
        bool flown = frame == _flownFrame;
        _flownFrame = frame;

        float step = flown ? 0f : (float)_sprite.GetProcessDeltaTime();
        if (Playing)
        {
            step = Mathf.Max(_time - _drawn, 0f);
            float before = _drawn;
            _drawn = _time;
            Transform2D sprite = _sprite.GetGlobalTransform();
            float t = _time;

            if (before < Open && t >= Open)
            {
                Beat?.Invoke("open");
            }

            if (before < 0.16f && t >= 0.16f)
            {
                Beat?.Invoke("spin");
            }

            // Each time an arm passes the furnace mouth it spits.
            int scoops = Mathf.FloorToInt(Round(t) + Lead + 0.001f);
            if (scoops > _scoops && t < _windFrom)
            {
                CpuParticles2D spit = _spit[_nextSpit++ % _spit.Length];
                spit.Position = _hatch.MouthPosition;
                spit.Restart();
                spit.Emitting = true;
            }

            _scoops = Mathf.Max(_scoops, scoops);

            while (_thrown < _count && _release[_thrown] <= t)
            {
                Throw(_thrown, sprite);
                _thrown++;
            }

            if (!_slammed && t >= Slam)
            {
                _slammed = true;
                Beat?.Invoke("slam");
            }

            foreach (ImpactFx impact in _impacts)
            {
                impact.Update(step);
            }
        }

        if (step > 0f && _pieces.Count > 0)
        {
            Fly(step);
        }
    }

    /// <summary>A piece leaves an arm for the enemy, and one or two more go anywhere at all.</summary>
    private void Throw(int index, Transform2D sprite)
    {
        bool axe = index % 2 == 0;
        Vector2 hand = sprite * (axe ? _puppet.Where(_axe) + _puppet.Along(_axe).Normalized() * AxeReach : _puppet.Where(_hammer));
        float size = _unit / UsualUnit;
        Piece blow = Scrap(index);
        blow.Blow = index;
        blow.Last = index == _count - 1;
        blow.From = hand;
        blow.To = _target + new Vector2(_random.RandfRange(-34f, 34f), _random.RandfRange(-80f, 60f)) * size;
        blow.Arc = _random.RandfRange(30f, 120f) * size;
        blow.At = hand;
        _pieces.Add(blow);

        // The ones that fly wide come straight out of the furnace: up, over, ahead, behind.
        Vector2 mouth = sprite * _hatch.MouthPosition;
        int wide = index % 3 == 1 ? 2 : 1;
        for (int i = 0; i < wide; i++)
        {
            Piece stray = Scrap(_random.RandiRange(0, Kinds - 1));
            stray.Loose = true;
            stray.At = i == 0 ? hand : mouth;
            stray.Speed = (_ahead * _random.RandfRange(-620f, 900f) + new Vector2(0f, -_random.RandfRange(520f, 1180f))) * size;
            stray.Floor = _floor + _random.RandfRange(-14f, 30f) * size;
            _pieces.Add(stray);
        }

        Beat?.Invoke("throw");
    }

    private void Fly(float step)
    {
        float size = _unit / UsualUnit;
        Transform2D toSprite = Playing ? _sprite.GetGlobalTransform().AffineInverse() : Transform2D.Identity;
        for (int i = _pieces.Count - 1; i >= 0; i--)
        {
            Piece piece = _pieces[i];
            if (!GodotObject.IsInstanceValid(piece.Node))
            {
                _pieces.RemoveAt(i);
                continue;
            }

            piece.Age += step;
            float alpha = 1f;
            if (!piece.Loose)
            {
                float along = piece.Age / Flight;
                if (along < 1f)
                {
                    piece.At = piece.From.Lerp(piece.To, along) + new Vector2(0f, -piece.Arc * 4f * along * (1f - along));
                }
                else
                {
                    // It clangs off the enemy, tumbles, and drops.
                    piece.At = piece.To;
                    Vector2 way = (piece.To - piece.From).Normalized();
                    if (Playing)
                    {
                        _impacts[_nextImpact++ % _impacts.Length].Fire(toSprite * piece.To, toSprite.BasisXform(-way).Normalized(), 0.42f, 60f);
                    }

                    piece.Loose = true;
                    piece.Speed = new Vector2(-way.X * _random.RandfRange(160f, 520f), -_random.RandfRange(380f, 900f)) * size;
                    piece.Spin = _random.RandfRange(9f, 20f) * (_random.Randf() < 0.5f ? -1f : 1f);
                    piece.Floor = _floor + _random.RandfRange(-10f, 26f) * size;
                    int blow = piece.Blow;
                    piece.Blow = -1;
                    if (blow >= 0)
                    {
                        Beat?.Invoke("hit");
                        Struck?.Invoke(blow, piece.Last);
                    }
                }
            }
            else if (piece.Lain < 0f)
            {
                piece.Speed.Y += Gravity * size * step;
                piece.At += piece.Speed * step;
                if (piece.At.Y >= piece.Floor && piece.Speed.Y > 0f)
                {
                    piece.At.Y = piece.Floor;
                    if (!piece.Bounced && piece.Speed.Y > 420f * size)
                    {
                        piece.Bounced = true;
                        piece.Speed = new Vector2(piece.Speed.X * 0.55f, -piece.Speed.Y * 0.36f);
                        piece.Spin *= 0.5f;
                    }
                    else
                    {
                        piece.Lain = 0f;
                    }
                }
            }
            else
            {
                // It lies there a moment and is gone.
                piece.Lain += step;
                alpha = 1f - Mathf.Clamp((piece.Lain - 0.7f) / 0.3f, 0f, 1f);
                if (alpha <= 0f)
                {
                    piece.Node.QueueFree();
                    _pieces.RemoveAt(i);
                    continue;
                }
            }

            if (piece.Lain < 0f)
            {
                piece.Turn += piece.Spin * step;
            }

            piece.Node.GlobalTransform = new Transform2D(piece.Turn, Vector2.One * piece.Size * size, 0f, piece.At);
            // Out of the furnace glowing; cold by the time it lands.
            Color heat = _molten.Lerp(Colors.White, Mathf.Clamp(piece.Age / 0.28f, 0f, 1f));
            piece.Node.Modulate = new Color(heat.R, heat.G, heat.B, alpha);
        }
    }

    // ---- The scrap -----------------------------------------------------------------------------------------

    /// <summary>One piece of scrap, about sixty pixels across for an Axebot of the usual size, drawn like the
    /// game's own things: a dark edge, a flat colour, a lighter face.</summary>
    private Piece Scrap(int kind)
    {
        Node2D node = new() { Modulate = new Color(1f, 1f, 1f, 0f) };
        switch (((kind % Kinds) + Kinds) % Kinds)
        {
            case 0: // a gear
            {
                Vector2[] teeth = new Vector2[32];
                for (int i = 0; i < teeth.Length; i++)
                {
                    float radius = i % 4 < 2 ? 21f : 15f;
                    teeth[i] = Vector2.Right.Rotated(Mathf.Tau * (i - 0.5f) / teeth.Length) * radius;
                }

                Shape(node, teeth, Steel, SteelLight);
                Shape(node, Oval(Vector2.Zero, 6f, 6f, 10), SteelDark, null, 0f);
                break;
            }
            case 1: // a nut
                Shape(node, Oval(Vector2.Zero, 18f, 18f, 6), Brass, BrassLight);
                Shape(node, Oval(Vector2.Zero, 7.5f, 7.5f, 10), SteelDark, null, 0f);
                break;
            case 2: // a bolt
                Shape(node, [new(-6f, -4f), new(6f, -4f), new(6f, 24f), new(0f, 28f), new(-6f, 24f)], Steel, SteelLight);
                Shape(node, Oval(new Vector2(0f, -10f), 14f, 8f, 6), Steel, SteelLight);
                break;
            case 3: // a torn plate, with its rivets
                Shape(node, [new(-24f, -13f), new(8f, -19f), new(25f, -7f), new(17f, 4f), new(23f, 16f), new(-6f, 19f), new(-20f, 9f)], Rust, RustLight);
                Shape(node, Oval(new Vector2(-12f, -5f), 3.2f, 3.2f, 8), SteelDark, null, 0f);
                Shape(node, Oval(new Vector2(9f, 9f), 3.2f, 3.2f, 8), SteelDark, null, 0f);
                break;
            case 4: // an elbow of pipe
                Shape(node, [new(-26f, -9f), new(4f, -9f), new(14f, -4f), new(18f, 6f), new(18f, 26f), new(2f, 26f), new(2f, 9f), new(-26f, 9f)], Steel, SteelLight);
                Shape(node, Oval(new Vector2(-26f, 0f), 4f, 9f, 10), SteelDark, null, 0f);
                break;
            case 5: // a spring
            {
                Vector2[] coil = new Vector2[11];
                for (int i = 0; i < coil.Length; i++)
                {
                    coil[i] = new Vector2(i % 2 == 0 ? -10f : 10f, -22f + 4.4f * i);
                }

                node.AddChild(new Line2D { Points = coil, Width = 8f, DefaultColor = SteelDark, JointMode = Line2D.LineJointMode.Round, BeginCapMode = Line2D.LineCapMode.Round, EndCapMode = Line2D.LineCapMode.Round });
                node.AddChild(new Line2D { Points = coil, Width = 3.6f, DefaultColor = SteelLight, JointMode = Line2D.LineJointMode.Round });
                break;
            }
            case 6: // a dented can
                Shape(node, [new(-13f, -19f), new(13f, -19f), new(14f, -3f), new(9f, 2f), new(14f, 8f), new(13f, 19f), new(-13f, 19f)], Rust, RustLight);
                Shape(node, [new(-13f, -8f), new(14f, -8f), new(12f, -1f), new(-13f, -1f)], Brass, null, 0f);
                break;
            default: // a wrench
                Shape(node,
                [
                    new(-5f, -8f), new(-13f, -14f), new(-13f, -26f), new(-6f, -30f), new(-6f, -19f), new(6f, -19f), new(6f, -30f),
                    new(13f, -26f), new(13f, -14f), new(5f, -8f), new(5f, 24f), new(0f, 29f), new(-5f, 24f)
                ], Steel, SteelLight);
                break;
        }

        _debris.AddChild(node);
        return new Piece
        {
            Node = node, Size = _random.RandfRange(1.3f, 1.9f), Turn = _random.RandfRange(0f, Mathf.Tau),
            Spin = _random.RandfRange(8f, 19f) * (_random.Randf() < 0.5f ? -1f : 1f), Floor = _floor
        };
    }

    private static Vector2[] Oval(Vector2 middle, float wide, float tall, int corners)
    {
        Vector2[] points = new Vector2[corners];
        for (int i = 0; i < corners; i++)
        {
            float angle = Mathf.Tau * i / corners;
            points[i] = middle + new Vector2(Mathf.Cos(angle) * wide, Mathf.Sin(angle) * tall);
        }

        return points;
    }

    /// <summary>A flat shape with a dark edge round it and, if asked for, a lighter face on its upper left.</summary>
    private static void Shape(Node2D node, Vector2[] outline, Color fill, Color? face, float edge = 2.6f)
    {
        if (edge > 0f && Geometry2D.OffsetPolygon(outline, edge) is { Count: > 0 } grown)
        {
            node.AddChild(new Polygon2D { Polygon = grown[0], Color = SteelDark });
        }

        node.AddChild(new Polygon2D { Polygon = outline, Color = fill });
        if (face is { } light && Geometry2D.OffsetPolygon(outline, -4.5f) is { Count: > 0 } inner)
        {
            // Only where it stays inside the shape once moved toward the light.
            Vector2[] moved = inner[0].Select(point => point + new Vector2(-1.6f, -1.6f)).ToArray();
            if (Geometry2D.IntersectPolygons(moved, outline) is { Count: > 0 } lit)
            {
                node.AddChild(new Polygon2D { Polygon = lit[0], Color = light });
            }
        }
    }
}
