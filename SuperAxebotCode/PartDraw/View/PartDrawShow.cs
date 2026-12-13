using Godot;

namespace SuperAxebot.SuperAxebotCode.PartDraw.View;

/// <summary>How hard the arm is to come by: it decides how far the light climbs before the card is turned,
/// and how big the show is when it is.</summary>
public enum PartDrawRarity
{
    Common,
    Uncommon,
    Rare
}

/// <summary>The arm that is won, as the card's face shows it.</summary>
/// <param name="Name">The arm's name.</param>
/// <param name="RarityName">Its rarity in words ("희귀 부품").</param>
/// <param name="Effect">What it does, as BBCode.</param>
/// <param name="AppliesTo">The small line at the foot of the card: which cards carry it.</param>
/// <param name="Picture">The arm's card picture; a blank panel is drawn if there is none.</param>
public sealed record PartDrawPrize(string Name, string RarityName, string Effect, string AppliesTo, Texture2D? Picture, PartDrawRarity Rarity);

/// <summary>The words of the show.</summary>
/// <param name="Title">Over the three cards ("부품 획득!").</param>
/// <param name="Pick">Under them ("한 장을 고르세요").</param>
/// <param name="Stored">Under the turned card: where the arm has gone.</param>
/// <param name="Continue">The small line that says a click goes on.</param>
public sealed record PartDrawTexts(string Title, string Pick, string Stored, string Continue);

/// <summary>
/// "부품 획득!": how a new arm is come by. The room goes dark and three cards are dealt face down, each
/// marked "?". The player picks one; the other two drop away and the picked one comes to the middle, where
/// it shakes and light leaks out round its edges. The light climbs a step at a time, plain to blue to gold,
/// and stops at the arm's rarity; then the card holds its breath, turns over, and the arm is shown with as
/// much noise as it is rare. A click then puts it away.
///
/// What the arm is was settled before the show: all three cards hold the same one.
///
/// This class uses the engine only, never the game's classes, so the same file runs in the game and in
/// tools/workshop_preview, which films it. Put <see cref="Root"/> over everything, filling the screen; listen
/// to <see cref="Beat"/> for sounds; free the root at <see cref="Done"/>.
/// </summary>
public sealed class PartDrawShow
{
    private const int CardCount = 3;

    // The card at the size it is shown at once turned, in pixels on a screen 1080 high. Face down it is smaller.
    private const float CardW = 420f;
    private const float CardH = 600f;
    private const float Chamfer = 34f;
    private const float SmallSize = 0.72f;
    private const float ChargeSize = 0.9f;

    // When things happen, in seconds from the start of each part of the show.
    private const float DimFor = 0.35f;
    private const float DealAt = 0.15f; // the first card comes on
    private const float DealGap = 0.12f; // ...and each next one this long after
    private const float DealFor = 0.42f;
    private const float GatherFor = 0.45f; // the picked card comes to the middle
    private const float FirstStep = 0.55f; // the light comes on
    private const float StepGap = 0.6f; // ...and climbs this often
    private const float BreathFor = 0.2f; // the card is still for this long before it turns
    private const float FlipFor = 0.26f;
    private const float StampAt = 0.24f;
    private const float StoredAt = 0.6f;
    private const float ContinueAt = 1f;
    private const float LeaveFor = 0.4f;

    private static readonly Color Cream = new(1f, 0.965f, 0.886f);
    private static readonly Color Ink = new("0f0e14");
    private static readonly Color Steel = new("2b2a33");
    private static readonly Color Panel = new("3a3944");
    private static readonly Color Paper = new("26252d");
    private static readonly Color Hazard = new("d8862b");
    private static readonly Color Gold = new("efc851");

    // The colour of the light at each step, and the darker one that goes with it.
    private static readonly Color[] Lights = [new("c9c2ac"), new("4fb0e8"), new("efc851")];
    private static readonly Color[] Darks = [new("5d594f"), new("1f5f8f"), new("a8731c")];
    private static readonly Color Ember = new("f08a2a");

    private static readonly float[] RestTilt = [-4f, 0f, 4f];

    private enum Phase
    {
        Deal,
        Choose,
        Charge,
        Reveal,
        Leave,
        Over
    }

    private sealed class Card
    {
        public required Node2D Node;
        public required Node2D Back;
        public Vector2 At;
        public float Tilt;
        public float Size = SmallSize;
        public float Lift;
        public bool Landed;
    }

    private struct Shard
    {
        public Vector2 At;
        public Vector2 Speed;
        public float Turn;
        public float Spin;
        public float Size;
        public Color Colour;
        public float Age;
        public float Life;
        public float Weight;
        public bool Spark;
    }

    private struct Ring
    {
        public float Age;
        public float Life;
        public float From;
        public float To;
        public float Width;
        public Color Colour;
    }

    private readonly PartDrawPrize _prize;
    private readonly Font _font;
    private readonly Texture2D? _panel;
    private readonly Texture2D? _glow;
    private readonly Texture2D? _sparkArt;
    private readonly TextureRect? _ribbon;
    private readonly int _steps;
    private readonly ColorRect _dim;
    private readonly Node2D _stage = new();
    private readonly Node2D _behind = new();
    private readonly Node2D _front = new();
    private readonly Node2D _face = new() { Visible = false };
    private readonly Card[] _cards = new Card[CardCount];
    private readonly Label _title;
    private readonly Label _pick;
    private readonly Label _stamp;
    private readonly Label _stored;
    private readonly Label _continue;
    private readonly Label _name;
    private readonly Label _rarity;
    private readonly RichTextLabel _effect;
    private readonly Label _applies;
    private readonly List<Shard> _shards = [];
    private readonly List<Ring> _rings = [];
    private readonly RandomNumberGenerator _random = new();
    private readonly Action _onFrame;

    private Phase _phase = Phase.Deal;
    private Vector2 _screen;
    private float _k = 1f;
    private float _clock;
    private float _t; // since this part of the show began
    private float _last;
    private int _hover = -1;
    private int _picked = -1;
    private Vector2 _pickedFrom;
    private float _pickedTilt;
    private float _pickedSize;
    private int _level; // how many steps the light has climbed
    private float _stepAge = 10f;
    private float _rays; // how long the rays are, in pixels on a screen 1080 high
    private float _spin;
    private float _shake;
    private float _sparkle;
    private bool _hurry;
    private bool _turned;

    /// <summary>Fills the screen and takes every click while the show is on.</summary>
    public Control Root { get; } = new() { MouseFilter = Control.MouseFilterEnum.Stop, FocusMode = Control.FocusModeEnum.All };

    /// <summary>Something to make a sound for: "deal", "hover", "pick", "step", "flip", "burst0".."burst2"
    /// (by rarity) and "away".</summary>
    public event Action<string>? Beat;

    /// <summary>The show is over: free <see cref="Root"/>.</summary>
    public event Action? Done;

    /// <summary>True while the three cards lie waiting for a pick.</summary>
    public bool Choosing => _phase == Phase.Choose;

    /// <summary>True once the card is turned and a click would put it away.</summary>
    public bool Waiting => _phase == Phase.Reveal && _t >= ContinueAt;

    public PartDrawShow(PartDrawPrize prize, PartDrawTexts texts, Font? font, Func<string, Texture2D?> picture)
    {
        _prize = prize;
        _font = font ?? ThemeDB.FallbackFont;
        _panel = picture("ui/reward_screen/reward_panel.png");
        _glow = picture("vfx/common/common_glow.png");
        _sparkArt = picture("vfx/starry_impact/starry_impact_small_star.png");
        _steps = (int)prize.Rarity + 1;
        _random.Randomize();
        Root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _dim = new ColorRect { Color = new Color(0.02f, 0.02f, 0.04f, 0f), MouseFilter = Control.MouseFilterEnum.Ignore };
        _dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Root.AddChild(_dim);
        Root.AddChild(_stage);

        // The game's glow and glint textures carry light on black. Only the effect layers add light.
        _behind.Material = _front.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _behind.Draw += DrawBehind;
        _stage.AddChild(_behind);
        for (int i = 0; i < CardCount; i++)
        {
            int index = i;
            Node2D node = new() { Visible = false };
            Node2D back = new();
            back.Draw += () => DrawBack(back, index);
            node.AddChild(back);
            _stage.AddChild(node);
            _cards[i] = new Card { Node = node, Back = back };
        }

        _front.Draw += DrawFront;
        _stage.AddChild(_front);

        // The face: one, moved under whichever card is picked.
        _face.Draw += DrawFace;
        float left = -CardW / 2f + 24f;
        float wide = CardW - 48f;
        Color light = Lights[(int)prize.Rarity];
        _name = Words(prize.Name, Cream, Ink, 38, 9);
        _name.Position = new Vector2(left, -CardH / 2f + 30f);
        _name.Size = new Vector2(wide, 58f);
        _name.ClipText = true;
        _face.AddChild(_name);
        _rarity = Words(prize.RarityName, light, Ink, 29, 8);
        _rarity.Position = new Vector2(left, -CardH / 2f + 381f);
        _rarity.Size = new Vector2(wide, 42f);
        _face.AddChild(_rarity);
        _effect = new RichTextLabel
        {
            BbcodeEnabled = true, ScrollActive = false, FitContent = true,
            Text = $"[center]{prize.Effect}[/center]",
            MouseFilter = Control.MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Position = new Vector2(-CardW / 2f + 16f, -CardH / 2f + 426f), Size = new Vector2(CardW - 32f, 112f)
        };
        _effect.AddThemeFontOverride("normal_font", _font);
        _effect.AddThemeFontOverride("bold_font", _font);
        _effect.AddThemeFontSizeOverride("normal_font_size", 27);
        _effect.AddThemeColorOverride("default_color", Cream);
        _effect.AddThemeColorOverride("font_outline_color", Ink);
        _effect.AddThemeConstantOverride("outline_size", 7);
        _face.AddChild(_effect);
        _applies = Words(prize.AppliesTo, new Color("b5ae9b"), Ink, 23, 6);
        _applies.Position = new Vector2(left, CardH / 2f - 58f);
        _applies.Size = new Vector2(wide, 32f);
        _face.AddChild(_applies);

        if (picture("ui/reward_screen/reward_banner.png") is { } ribbon)
        {
            _ribbon = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Texture = ribbon,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = Colors.Transparent
            };
            Root.AddChild(_ribbon);
        }
        _title = Words(texts.Title, Cream, _ribbon == null ? Ink : new Color("513b2e"), 46, 14);
        Root.AddChild(_title);
        _pick = Words(texts.Pick, Cream, Ink, 46, 11);
        Root.AddChild(_pick);
        _stamp = Words(prize.RarityName + (prize.Rarity == PartDrawRarity.Rare ? "!" : ""), light, Ink, prize.Rarity == PartDrawRarity.Common ? 46 : 60, 16);
        Root.AddChild(_stamp);
        _stored = Words(texts.Stored, Cream, Ink, 30, 9);
        Root.AddChild(_stored);
        _continue = Words(texts.Continue, Cream, Ink, 30, 8);
        _continue.HorizontalAlignment = HorizontalAlignment.Right;
        Root.AddChild(_continue);
        foreach (Label label in new[] { _title, _pick, _stamp, _stored, _continue })
        {
            label.Modulate = Colors.Transparent;
        }

        Root.GuiInput += Input;
        _onFrame = Frame;
        Root.TreeEntered += () =>
        {
            Root.GetTree().ProcessFrame += _onFrame;
            Root.GrabFocus();
        };
        Root.TreeExiting += () => Root.GetTree().ProcessFrame -= _onFrame;
    }

    /// <summary>The pointer is over a card (0 to 2), or over none (-1).</summary>
    public void Hover(int index)
    {
        if (_phase != Phase.Choose || index == _hover)
        {
            return;
        }

        _hover = index is >= 0 and < CardCount ? index : -1;
        if (_hover >= 0)
        {
            Tell("hover");
        }
    }

    /// <summary>A card is picked. Nothing happens unless the three cards are lying waiting.</summary>
    public void Pick(int index)
    {
        if (_phase != Phase.Choose || index is < 0 or >= CardCount)
        {
            return;
        }

        _picked = index;
        _hover = -1;
        Card card = _cards[index];
        _pickedFrom = card.At;
        _pickedTilt = card.Tilt;
        _pickedSize = card.Size;
        // The picked card over the other two, and the face under its back.
        _stage.MoveChild(card.Node, _front.GetIndex() - 1);
        card.Node.AddChild(_face);
        Go(Phase.Charge);
        Tell("pick");
    }

    /// <summary>A click anywhere that is not a pick: hurries the waiting, or puts the turned card away.</summary>
    public void Continue()
    {
        if (_phase == Phase.Charge && _t > GatherFor)
        {
            _hurry = true;
        }
        else if (_phase == Phase.Reveal && _t > 0.8f)
        {
            Go(Phase.Leave);
            Tell("away");
        }
    }

    private void Input(InputEvent input)
    {
        switch (input)
        {
            case InputEventMouseMotion motion:
                Hover(CardUnder(motion.Position));
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
                if (_phase == Phase.Choose)
                {
                    Pick(CardUnder(click.Position));
                }
                else
                {
                    Continue();
                }

                Root.AcceptEvent();
                break;
            default:
                // Keys and a pad: left and right move over the cards, accept picks.
                if (input.IsActionPressed("ui_left") || input.IsActionPressed("ui_right"))
                {
                    int step = input.IsActionPressed("ui_left") ? -1 : 1;
                    Hover(_hover < 0 ? 1 : Mathf.Clamp(_hover + step, 0, CardCount - 1));
                    Root.AcceptEvent();
                }
                else if (input.IsActionPressed("ui_accept"))
                {
                    if (_phase == Phase.Choose)
                    {
                        Pick(_hover < 0 ? 1 : _hover);
                    }
                    else
                    {
                        Continue();
                    }

                    Root.AcceptEvent();
                }

                break;
        }
    }

    private int CardUnder(Vector2 point)
    {
        for (int i = 0; i < CardCount; i++)
        {
            Vector2 half = new Vector2(CardW, CardH) * (0.5f * _cards[i].Size * _k);
            Vector2 from = point - _cards[i].At;
            if (Mathf.Abs(from.X) <= half.X && Mathf.Abs(from.Y) <= half.Y)
            {
                return i;
            }
        }

        return -1;
    }

    private Label Words(string text, Color colour, Color outline, int size, int outlineSize)
    {
        Label label = new()
        {
            Text = text, MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        label.AddThemeFontOverride("font", _font);
        label.AddThemeColorOverride("font_color", colour);
        label.AddThemeColorOverride("font_outline_color", outline);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeConstantOverride("outline_size", outlineSize);
        return label;
    }

    private void Tell(string beat) => Beat?.Invoke(beat);

    private bool Crossed(float moment) => _last < moment && _t >= moment;

    private void Go(Phase phase)
    {
        _phase = phase;
        _t = 0f;
        _last = -1f;
    }

    private Vector2 Spot(int index) => new(_screen.X * (0.5f + 0.21f * (index - 1)), _screen.Y * 0.5f);

    private Vector2 Middle => _screen * 0.5f;

    /// <summary>Sizes everything to the screen, once it is known.</summary>
    private void Lay()
    {
        _screen = Root.Size;
        _k = _screen.Y / 1080f;
        float k = _k;
        Place(_title, 0.10f, 46, 14);
        if (_ribbon != null)
        {
            _ribbon.Size = new Vector2(760f, 188f) * k;
            _ribbon.PivotOffset = _ribbon.Size * 0.5f;
            _ribbon.Position = new Vector2(_screen.X * 0.5f, _screen.Y * 0.10f + 22f * k) - _ribbon.PivotOffset;
        }
        Place(_pick, 0.86f, 46, 11);
        Place(_stamp, 0.5f - (CardH / 2f + 62f) / 1080f, _prize.Rarity == PartDrawRarity.Common ? 46 : 60, 16);
        Place(_stored, 0.5f + (CardH / 2f + 52f) / 1080f, 30, 9);
        _continue.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(30f * k));
        _continue.AddThemeConstantOverride("outline_size", Mathf.RoundToInt(8f * k));
        _continue.Size = new Vector2(600f * k, 48f * k);
        _continue.Position = _screen - new Vector2(650f, 84f) * k;
    }

    /// <summary>A line of words across the whole screen, its middle this far down it.</summary>
    private void Place(Label label, float down, int size, int outline)
    {
        label.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(size * _k));
        label.AddThemeConstantOverride("outline_size", Mathf.RoundToInt(outline * _k));
        float tall = size * 1.6f * _k;
        label.Size = new Vector2(_screen.X, tall);
        label.Position = new Vector2(0f, _screen.Y * down - tall / 2f);
        label.PivotOffset = label.Size / 2f;
    }

    private void Frame()
    {
        if (_phase == Phase.Over)
        {
            return;
        }

        try
        {
            Step();
        }
        catch (Exception exception)
        {
            // It lies over the whole game and takes every click: if it breaks, it must get out of the way.
            GD.PushError($"The part draw show broke and was ended: {exception}");
            End();
        }
    }

    private void End()
    {
        _phase = Phase.Over;
        Root.Visible = false;
        Root.MouseFilter = Control.MouseFilterEnum.Ignore;
        Done?.Invoke();
    }

    private void Step()
    {
        if (Root.Size != _screen)
        {
            Lay();
        }

        float delta = Mathf.Min((float)Root.GetProcessDeltaTime(), 0.05f);
        _clock += delta;
        _last = _t;
        _t += _phase == Phase.Charge && _hurry ? delta * 4f : delta;
        _shake = Mathf.Max(0f, _shake - 40f * delta);
        _stepAge += delta;
        _spin += delta * (0.35f + 0.3f * _level);

        switch (_phase)
        {
            case Phase.Deal:
                Deal();
                break;
            case Phase.Choose:
                Choose(delta);
                break;
            case Phase.Charge:
                Charge();
                break;
            case Phase.Reveal:
                Reveal(delta);
                break;
            case Phase.Leave:
                Leave();
                break;
        }

        Litter(delta);
        _stage.Position = _shake * _k * new Vector2(Mathf.Sin(_clock * 97f), Mathf.Cos(_clock * 113f));
        foreach (Card card in _cards)
        {
            card.Node.Position = card.At;
            card.Node.RotationDegrees = card.Tilt;
            card.Back.QueueRedraw();
        }

        if (_ribbon != null)
        {
            _ribbon.Modulate = _title.Modulate;
            _ribbon.Scale = _title.Scale;
        }
        _behind.QueueRedraw();
        _front.QueueRedraw();
    }

    // The room goes dark and the three cards come up from under the screen, one after another.
    private void Deal()
    {
        _dim.Color = _dim.Color with { A = 0.8f * Mathf.Clamp(_t / DimFor, 0f, 1f) };
        _title.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp((_t - 0.1f) / 0.25f, 0f, 1f));
        _title.Scale = Vector2.One * (1f + 0.5f * (1f - Smooth((_t - 0.1f) / 0.25f)));
        for (int i = 0; i < CardCount; i++)
        {
            Card card = _cards[i];
            float u = Mathf.Clamp((_t - DealAt - DealGap * i) / DealFor, 0f, 1f);
            card.Node.Visible = u > 0f;
            Vector2 spot = Spot(i);
            Vector2 from = new(spot.X + (i - 1) * 70f * _k, _screen.Y + CardH * 0.5f * _k);
            card.At = from.Lerp(spot, BackOut(u));
            card.Tilt = Mathf.Lerp((i - 1) * -20f, RestTilt[i], Smooth(u));
            card.Node.Scale = Vector2.One * (SmallSize * _k);
            if (!card.Landed && u >= 0.75f)
            {
                card.Landed = true;
                Tell("deal");
            }
        }

        if (_t >= DealAt + DealGap * (CardCount - 1) + DealFor + 0.08f)
        {
            Go(Phase.Choose);
        }
    }

    // The three lie there, bobbing; the one under the pointer comes up.
    private void Choose(float delta)
    {
        _pick.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_t / 0.3f, 0f, 1f));
        for (int i = 0; i < CardCount; i++)
        {
            Card card = _cards[i];
            card.Lift = Mathf.MoveToward(card.Lift, i == _hover ? 1f : 0f, delta * 9f);
            float lift = Smooth(card.Lift);
            card.At = Spot(i) + new Vector2(0f, (6f * Mathf.Sin(_clock * 1.6f + i * 1.3f) - 24f * lift) * _k);
            card.Tilt = RestTilt[i] * (1f - lift);
            card.Size = SmallSize * (1f + 0.07f * lift);
            card.Node.Scale = Vector2.One * (card.Size * _k);
        }
    }

    // The other two drop away; the picked one comes to the middle, shakes, and the light climbs.
    private void Charge()
    {
        float away = 1f - Mathf.Clamp(_t / 0.3f, 0f, 1f);
        _title.Modulate = new Color(1f, 1f, 1f, away);
        _pick.Modulate = new Color(1f, 1f, 1f, away);
        for (int i = 0; i < CardCount; i++)
        {
            if (i == _picked)
            {
                continue;
            }

            Card other = _cards[i];
            int side = i < _picked ? -1 : 1;
            other.At = Spot(i) + new Vector2(side * 240f * _t, 2200f * _t * _t - 160f * _t) * _k;
            other.Tilt = RestTilt[i] + side * 80f * _t;
            other.Node.Visible = other.At.Y < _screen.Y + CardH * _k;
        }

        float flipAt = FirstStep + StepGap * _steps + BreathFor;
        for (int step = 0; step < _steps; step++)
        {
            if (Crossed(FirstStep + StepGap * step))
            {
                _level = step + 1;
                _stepAge = 0f;
                Tell("step");
                Scatter(Middle, Lights[step], 8 + 4 * step, 520f + 140f * step, 0.55f);
                _rings.Add(new Ring { Life = 0.32f, From = 250f, To = 420f + 70f * step, Width = 18f, Colour = Lights[step] });
            }
        }

        // Still, and drawn in on itself, for the last moment before it turns.
        float breath = Smooth((_t - (flipAt - BreathFor)) / BreathFor);
        float gather = Smooth(_t / GatherFor);
        float jolt = Mathf.Exp(-9f * _stepAge);
        float tremble = (1f - breath) * Mathf.Clamp((_t - GatherFor) / 0.3f, 0f, 1f) * (2f + 4f * _level);
        Card card = _cards[_picked];
        card.At = _pickedFrom.Lerp(Middle, gather)
                  + tremble * _k * new Vector2(Mathf.Sin(_clock * 83f), 0.6f * Mathf.Sin(_clock * 61f + 1f));
        card.Tilt = Mathf.Lerp(_pickedTilt, 0f, gather) + tremble * 0.16f * Mathf.Sin(_clock * 71f);
        card.Size = Mathf.Lerp(_pickedSize, ChargeSize, gather) * (1f + 0.07f * jolt) * (1f - 0.06f * breath);
        card.Node.Scale = Vector2.One * (card.Size * _k);
        _rays = _level == 0 ? 0f : (300f + 70f * _level + 60f * jolt) * (1f - 0.55f * breath);

        if (_t >= flipAt)
        {
            Go(Phase.Reveal);
            Tell("flip");
        }
    }

    // The card turns over: the arm, with as much noise as it is rare.
    private void Reveal(float delta)
    {
        int rarity = (int)_prize.Rarity;
        Card card = _cards[_picked];
        float turn = Mathf.Clamp(_t / FlipFor, 0f, 1f);
        if (!_turned && turn >= 0.5f)
        {
            _turned = true;
            card.Back.Visible = false;
            _face.Visible = true;
            Tell($"burst{rarity}");
            Color light = Lights[rarity];
            Scatter(Middle, light, 12 + 14 * rarity, 760f + 260f * rarity, 0.7f + 0.15f * rarity);
            if (rarity >= 1)
            {
                Scatter(Middle, Cream, 6 + 6 * rarity, 620f, 0.6f);
                _rings.Add(new Ring { Life = 0.5f, From = 280f, To = 760f, Width = 20f, Colour = light });
            }

            if (rarity >= 2)
            {
                Scatter(Middle, Ember, 22, 1250f, 0.95f);
                _rings.Add(new Ring { Life = 0.75f, From = 200f, To = 1250f, Width = 30f, Colour = Ember });
                _shake = 16f;
            }
        }

        float pop = BackOut(Mathf.Clamp(_t / 0.42f, 0f, 1f));
        card.At = Middle;
        card.Tilt = 0f;
        card.Size = Mathf.Lerp(ChargeSize * 0.94f, 1f, pop);
        card.Node.Scale = new Vector2(Mathf.Max(0.02f, Mathf.Abs(Mathf.Cos(Mathf.Pi * turn))), 1f) * (card.Size * _k);

        // A plain arm's light flares and is gone; a better one's stays, turning.
        float flare = Mathf.Clamp((_t - FlipFor * 0.5f) / 0.18f, 0f, 1f);
        float stay = rarity switch { 0 => 1f - Smooth((_t - 0.35f) / 0.55f), _ => 1f };
        float reach = rarity switch { 0 => 430f, 1 => 600f, _ => 1050f };
        _rays = Mathf.Lerp(_rays, reach * stay, 1f - Mathf.Exp(-14f * delta)) * (flare > 0f ? 1f : 0.98f);

        float stamp = Mathf.Clamp((_t - StampAt) / 0.16f, 0f, 1f);
        _stamp.Modulate = new Color(1f, 1f, 1f, stamp);
        _stamp.Scale = Vector2.One * Mathf.Lerp(2.3f, 1f, stamp * stamp);
        _stamp.RotationDegrees = rarity == 2 ? -3f : 0f;
        if (rarity == 2 && Crossed(StampAt + 0.16f))
        {
            _shake = Mathf.Max(_shake, 8f);
        }

        _stored.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp((_t - StoredAt) / 0.3f, 0f, 1f));
        float ask = Mathf.Clamp((_t - ContinueAt) / 0.3f, 0f, 1f);
        _continue.Modulate = new Color(1f, 1f, 1f, ask * (0.75f + 0.25f * Mathf.Sin(_clock * 2.6f)));

        // Glints drifting up round a better arm.
        if (rarity >= 1 && _turned)
        {
            _sparkle -= delta;
            if (_sparkle <= 0f)
            {
                _sparkle = rarity == 2 ? 0.09f : 0.3f;
                float side = _random.Randf() < 0.5f ? -1f : 1f;
                _shards.Add(new Shard
                {
                    At = Middle + new Vector2(side * (CardW * 0.5f + _random.RandfRange(40f, 280f + 120f * rarity)), _random.RandfRange(-CardH, CardH) * 0.55f) * _k,
                    Speed = new Vector2(0f, -_random.RandfRange(30f, 90f)) * _k,
                    Size = _random.RandfRange(9f, 20f + 6f * rarity), Colour = _random.Randf() < 0.3f ? Cream : Lights[rarity],
                    Life = _random.RandfRange(0.7f, 1.3f), Spark = true
                });
            }
        }
    }

    // Put away: the card drops out of sight and the room comes back.
    private void Leave()
    {
        float u = Mathf.Clamp(_t / LeaveFor, 0f, 1f);
        Card card = _cards[_picked];
        card.At = Middle + new Vector2(0f, 760f * u * u * _k);
        card.Size = 1f - 0.45f * u;
        card.Node.Scale = Vector2.One * (card.Size * _k);
        card.Tilt = 10f * u;
        float left = 1f - Smooth(u);
        _dim.Color = _dim.Color with { A = 0.8f * left };
        _rays *= left;
        foreach (Label label in new[] { _stamp, _stored, _continue })
        {
            label.Modulate = new Color(1f, 1f, 1f, Mathf.Min(label.Modulate.A, left));
        }

        if (u >= 1f)
        {
            End();
        }
    }

    /// <summary>Bits thrown out from a point, in every direction.</summary>
    private void Scatter(Vector2 from, Color colour, int count, float speed, float life)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.Tau * (i + _random.Randf()) / count;
            Vector2 way = Vector2.FromAngle(angle);
            _shards.Add(new Shard
            {
                At = from + way * new Vector2(CardW, CardH) * (0.42f * _k),
                Speed = way * (speed * _random.RandfRange(0.55f, 1f) * _k),
                Turn = _random.Randf() * Mathf.Tau, Spin = _random.RandfRange(-9f, 9f),
                Size = _random.RandfRange(14f, 34f), Colour = colour,
                Life = life * _random.RandfRange(0.7f, 1f), Weight = 900f
            });
        }
    }

    private void Litter(float delta)
    {
        for (int i = _shards.Count - 1; i >= 0; i--)
        {
            Shard shard = _shards[i];
            shard.Age += delta;
            if (shard.Age >= shard.Life)
            {
                _shards.RemoveAt(i);
                continue;
            }

            shard.Speed = shard.Speed * Mathf.Exp(-2.2f * delta) + new Vector2(0f, shard.Weight * _k * delta);
            shard.At += shard.Speed * delta;
            shard.Turn += shard.Spin * delta;
            _shards[i] = shard;
        }

        for (int i = _rings.Count - 1; i >= 0; i--)
        {
            Ring ring = _rings[i];
            ring.Age += delta;
            if (ring.Age >= ring.Life)
            {
                _rings.RemoveAt(i);
                continue;
            }

            _rings[i] = ring;
        }
    }

    private static float Smooth(float u)
    {
        u = Mathf.Clamp(u, 0f, 1f);
        return u * u * (3f - 2f * u);
    }

    /// <summary>Arrives a little past and comes back.</summary>
    private static float BackOut(float u)
    {
        u = Mathf.Clamp(u, 0f, 1f) - 1f;
        return 1f + u * u * (2.4f * u + 1.4f);
    }

    /// <summary>A card's outline: a box with its corners cut, round its own middle.</summary>
    private static Vector2[] Plate(float wide, float tall, float cut)
    {
        float x = wide / 2f;
        float y = tall / 2f;
        return
        [
            new Vector2(-x + cut, -y), new Vector2(x - cut, -y), new Vector2(x, -y + cut), new Vector2(x, y - cut),
            new Vector2(x - cut, y), new Vector2(-x + cut, y), new Vector2(-x, y - cut), new Vector2(-x, -y + cut)
        ];
    }

    private static Vector2[] Moved(Vector2[] points, Vector2 by) => points.Select(point => point + by).ToArray();

    private static Vector2[] Box(float left, float top, float right, float bottom) =>
        [new Vector2(left, top), new Vector2(right, top), new Vector2(right, bottom), new Vector2(left, bottom)];

    // Behind the cards: the rays, and the light that leaks out round the picked card's edges.
    private void DrawBehind()
    {
        if (_picked < 0 || _level == 0)
        {
            return;
        }

        float k = _k;
        Card card = _cards[_picked];
        int rarity = (int)_prize.Rarity;
        Color light = Lights[_level - 1];
        if (_rays > 4f)
        {
            if (_phase is Phase.Reveal or Phase.Leave && rarity == 2)
            {
                Rays(card.At, -_spin * 0.7f, 14, _rays * 1.2f * k, 0.085f, Ember with { A = 0.34f });
            }

            Rays(card.At, _spin, 10, _rays * k, 0.12f, light with { A = 0.55f });
        }

        // Soft light under the selected card. Keep it behind the art and text.
        if (_glow != null)
        {
            Vector2 size = new Vector2(CardW * 2.45f, CardH * 2.1f) * k;
            _behind.DrawTextureRect(_glow, new Rect2(card.At - size * 0.5f, size), false,
                light with { A = Mathf.Clamp(_rays / 540f, 0f, 0.88f) });
        }

        if (_phase == Phase.Charge || (_phase == Phase.Reveal && !_turned))
        {
            float jolt = Mathf.Exp(-9f * _stepAge);
            float edge = 3f + 3f * _level + 9f * jolt + 2f * Mathf.Sin(_clock * 9f);
            _behind.DrawSetTransform(card.At, Mathf.DegToRad(card.Tilt), card.Node.Scale);
            _behind.DrawColoredPolygon(Plate(CardW + edge * 2.6f, CardH + edge * 2.6f, Chamfer + edge), Darks[_level - 1] with { A = 0.75f });
            _behind.DrawColoredPolygon(Plate(CardW + edge * 1.5f, CardH + edge * 1.5f, Chamfer + edge * 0.6f), light);
            _behind.DrawSetTransform(Vector2.Zero);
        }
    }

    private void Rays(Vector2 at, float turn, int count, float reach, float half, Color colour)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = turn + Mathf.Tau * i / count;
            float far = reach * (i % 2 == 0 ? 1f : 0.64f);
            // Vary the widths and let the beams fade out before their ends.
            float spread = half * (0.84f + 0.28f * Mathf.Sin(i * 7.1f));
            Color core = colour with { A = colour.A * (i % 2 == 0 ? 1.15f : 0.72f) };
            Color edge = core with { A = 0f };
            _behind.DrawPolygon(
                [at, at + Vector2.FromAngle(angle - spread) * far, at + Vector2.FromAngle(angle + spread) * far],
                [core, edge, edge]);
        }
    }

    // In front of the cards: the bits thrown out, the rings and the glints.
    private void DrawFront()
    {
        float k = _k;
        foreach (Ring ring in _rings)
        {
            float u = ring.Age / ring.Life;
            float radius = Mathf.Lerp(ring.From, ring.To, 1f - (1f - u) * (1f - u)) * k;
            float width = ring.Width * (1f - u * u * u) * k;
            if (width < 1f)
            {
                continue;
            }

            float alpha = 0.55f * (1f - Smooth(u));
            _front.DrawArc(Middle, radius, 0f, Mathf.Tau, 96, ring.Colour with { A = alpha * 0.23f }, width, true);
            _front.DrawArc(Middle, radius, 0f, Mathf.Tau, 96, ring.Colour with { A = alpha }, width * 0.25f, true);
        }

        foreach (Shard shard in _shards)
        {
            float left = 1f - shard.Age / shard.Life;
            Color colour = shard.Colour with { A = Mathf.Clamp(left / 0.3f, 0f, 1f) };
            float size = shard.Size * k;
            if (shard.Spark)
            {
                // A four-pointed glint: comes up and goes.
                float open = Mathf.Sin(Mathf.Pi * (1f - left));
                float arm = size * open;
                // A newborn or spent glint can have zero area, which Godot cannot triangulate.
                if (arm < 1f)
                {
                    continue;
                }
                if (_sparkArt != null)
                {
                    Vector2 extent = Vector2.One * arm * 2f;
                    _front.DrawTextureRect(_sparkArt, new Rect2(shard.At - extent, extent * 2f), false, colour);
                    continue;
                }
                float waist = arm * 0.22f;
                _front.DrawColoredPolygon(
                [
                    shard.At + new Vector2(0f, -arm), shard.At + new Vector2(waist, -waist), shard.At + new Vector2(arm, 0f),
                    shard.At + new Vector2(waist, waist), shard.At + new Vector2(0f, arm), shard.At + new Vector2(-waist, waist),
                    shard.At + new Vector2(-arm, 0f), shard.At + new Vector2(-waist, -waist)
                ], shard.Colour with { A = Mathf.Clamp(open * 1.5f, 0f, 1f) });
                continue;
            }

            Vector2 along = Vector2.FromAngle(shard.Turn) * size;
            Vector2 across = along.Orthogonal() * 0.45f;
            _front.DrawColoredPolygon([shard.At + along, shard.At - along * 0.6f + across, shard.At - along * 0.6f - across], colour);
        }
    }

    // A card's back: a steel plate marked "?".
    private void DrawBack(Node2D on, int index)
    {
        if (!on.IsVisibleInTree())
        {
            return;
        }

        float lift = Smooth(_cards[index].Lift);
        bool lit = index == _picked && _level > 0;
        Color rim = lit ? Lights[_level - 1] : new Color("8d8778").Lerp(Cream, lift);
        on.DrawColoredPolygon(Moved(Plate(CardW + 14f, CardH + 14f, Chamfer + 5f), new Vector2(12f, 16f)), new Color(0f, 0f, 0f, 0.35f));
        if (_panel is { } panel)
        {
            Color paper = Colors.White.Lerp(rim, lit ? 0.22f : 0f);
            on.DrawTextureRect(panel, new Rect2(-CardW / 2f, -CardH / 2f, CardW, CardH), false,
                paper * new Color(1f + 0.24f * lift, 1f + 0.24f * lift, 1f + 0.18f * lift));
        }
        else
        {
            on.DrawColoredPolygon(Plate(CardW + 14f, CardH + 14f, Chamfer + 5f), Ink);
            on.DrawColoredPolygon(Plate(CardW, CardH, Chamfer), rim);
            on.DrawColoredPolygon(Plate(CardW - 16f, CardH - 16f, Chamfer - 6f), Steel);

            // Warning stripes along the top and the bottom.
            foreach (float top in new[] { -CardH / 2f + 34f, CardH / 2f - 66f })
            {
                float left = -CardW / 2f + 46f;
                float right = CardW / 2f - 46f;
                on.DrawColoredPolygon(Box(left - 5f, top - 5f, right + 5f, top + 37f), Ink);
                on.DrawColoredPolygon(Box(left, top, right, top + 32f), Hazard);
                for (float x = left + 6f; x + 50f <= right; x += 44f)
                {
                    on.DrawColoredPolygon(
                        [new Vector2(x + 24f, top), new Vector2(x + 46f, top), new Vector2(x + 22f, top + 32f), new Vector2(x, top + 32f)], Ink);
                }
            }

            // The panel in the middle, bolted at its corners, and the mark on it.
            on.DrawColoredPolygon(Plate(CardW - 78f, CardH - 196f, 26f), Ink);
            on.DrawColoredPolygon(Plate(CardW - 90f, CardH - 208f, 22f), Panel);
            foreach (Vector2 corner in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) })
            {
                Vector2 bolt = corner * new Vector2(CardW / 2f - 74f, CardH / 2f - 132f);
                on.DrawColoredPolygon(Moved(Plate(22f, 22f, 6f), bolt), Ink);
                on.DrawColoredPolygon(Moved(Plate(12f, 12f, 3f), bolt), rim);
            }
        }

        if (_panel != null)
        {
            // Small brass rules keep the selection mark legible without covering the painted panel.
            Color rule = rim with { A = 0.5f };
            foreach (float y in new[] { -CardH / 2f + 87f, CardH / 2f - 87f })
            {
                on.DrawLine(new Vector2(-120f, y), new Vector2(120f, y), rule, 3f, true);
            }
        }

        float wobble = Mathf.DegToRad(4f * Mathf.Sin(_clock * 2f + index * 1.7f)) * (1f - lift);
        const int size = 250;
        on.DrawSetTransform(Vector2.Zero, wobble, Vector2.One * (1f + 0.08f * lift));
        Vector2 at = new(-CardW / 2f, _font.GetAscent(size) - _font.GetHeight(size) / 2f);
        on.DrawStringOutline(_font, at, "?", HorizontalAlignment.Center, CardW, size, 26, Ink);
        on.DrawString(_font, at, "?", HorizontalAlignment.Center, CardW, size, lit ? Lights[_level - 1] : new Color("c9c2ac").Lerp(Cream, lift));
        on.DrawSetTransform(Vector2.Zero);
    }

    // The card's face: the arm's picture, with its name over it and what it does under it.
    private void DrawFace()
    {
        int rarity = (int)_prize.Rarity;
        Color light = Lights[rarity];
        Color dark = Darks[rarity];
        _face.DrawColoredPolygon(Moved(Plate(CardW + 14f, CardH + 14f, Chamfer + 5f), new Vector2(12f, 16f)), new Color(0f, 0f, 0f, 0.35f));
        if (_panel is { } panel)
        {
            _face.DrawTextureRect(panel, new Rect2(-CardW / 2f, -CardH / 2f, CardW, CardH), false);
        }
        else
        {
            _face.DrawColoredPolygon(Plate(CardW + 14f, CardH + 14f, Chamfer + 5f), Ink);
            _face.DrawColoredPolygon(Plate(CardW, CardH, Chamfer), light);
            _face.DrawColoredPolygon(Plate(CardW - 18f, CardH - 18f, Chamfer - 7f), Paper);
        }

        // The name's bar.
        float top = -CardH / 2f + 26f;
        _face.DrawColoredPolygon(Moved(Plate(CardW - 36f, 70f, 16f), new Vector2(0f, top + 33f)), Ink);
        _face.DrawColoredPolygon(Moved(Plate(CardW - 46f, 60f, 12f), new Vector2(0f, top + 33f)), dark);

        // The picture, in a frame.
        float wide = CardW - 68f;
        float tall = wide * 0.76f;
        float from = -CardH / 2f + 108f;
        _face.DrawColoredPolygon(Box(-wide / 2f - 6f, from - 6f, wide / 2f + 6f, from + tall + 6f), Ink);
        if (_prize.Picture is { } picture)
        {
            _face.DrawTextureRect(picture, new Rect2(-wide / 2f, from, wide, tall), false);
        }
        else
        {
            _face.DrawColoredPolygon(Box(-wide / 2f, from, wide / 2f, from + tall), Panel);
        }

        // A rule between what it is and whose cards carry it.
        float foot = CardH / 2f - 66f;
        _face.DrawColoredPolygon(Box(-CardW / 2f + 60f, foot, CardW / 2f - 60f, foot + 4f), dark);
    }
}
