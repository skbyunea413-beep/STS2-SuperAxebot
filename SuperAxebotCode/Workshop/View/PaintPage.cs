using Godot;

namespace SuperAxebot.SuperAxebotCode.Workshop.View;

/// <summary>
/// The paint page of the workshop screen: a list laid out like the game's settings screen (a name on the left,
/// the control on the right, a thin line between rows). Each colour is a bar showing every colour the piece can
/// be turned to, with the game's gold slider knob on it.
///
/// Like the rest of this folder it is built from ordinary Godot nodes and their signals.
/// </summary>
internal sealed class PaintPage
{
    private const float RowHeight = 64f;
    private const float RowGap = 8f;
    private const float NameWidth = 150f;
    private const float BarWidth = 300f;
    private const float BarPad = 18f;
    private const float BarThickness = 18f;

    /// <summary>How far one press of left or right turns a colour: 5 degrees.</summary>
    private const float Step = 1f / 72f;

    private const string KnobPicture = "res://images/atlases/ui_atlas.sprites/scrollbar_train_large.tres";
    private const string TickedPicture = "res://images/atlases/ui_atlas.sprites/checkbox_ticked.tres";
    private const string UntickedPicture = "res://images/atlases/ui_atlas.sprites/checkbox_unticked.tres";
    private const string TrackPicture = "res://images/ui/combat/health_bar_bg.png";

    private static readonly StringName UiLeft = "ui_left";
    private static readonly StringName UiRight = "ui_right";
    private static readonly Color Divider = new(0.909804f, 0.862745f, 0.745098f, 0.25098f);

    // Roughly the Axebot's own rust and its glow: what the bars show being turned.
    private static readonly Color Armour = new(0.66f, 0.29f, 0.17f);
    private static readonly Color Glow = new(1f, 0.6f, 0.2f);

    private readonly PaintJob _job;
    private readonly WorkshopTexts _texts;
    private readonly float _width;
    private readonly List<HueBar> _bars = [];
    private readonly List<Control> _dividers = [];
    private readonly HueBar _outer;
    private readonly HueBar[] _details;
    private readonly Button _detail;
    private readonly Control _sheet;
    private readonly TextureRect? _tick;
    private readonly Label _tickFallback = new();
    private readonly Texture2D? _knob = Picture(KnobPicture);
    private readonly Texture2D? _ticked = Picture(TickedPicture);
    private readonly Texture2D? _unticked = Picture(UntickedPicture);
    private readonly StyleBoxTexture? _track;

    private sealed class HueBar
    {
        public required Control Row;
        public required Control Bar;
        public required Label Name;
        public required Label Value;
        public required Func<float> Get;
        public required Action<float> Set;
        public required Color Base;
        public bool Dragging;

        /// <summary>The pointer or the controller focus is on it.</summary>
        public bool Lit;
    }

    public Control Root { get; } = new() { MouseFilter = Control.MouseFilterEnum.Ignore };

    /// <summary>The paint job was edited.</summary>
    public event Action? Changed;

    /// <summary>Something clicked: a switch flipped or a colour moved a notch.</summary>
    public event Action? Ticked;

    /// <param name="job">Edited in place.</param>
    public PaintPage(PaintJob job, WorkshopTexts texts, Vector2 size)
    {
        _job = job;
        _texts = texts;
        _width = size.X;
        Root.Size = size;

        if (Picture(TrackPicture) is { } track)
        {
            _track = new StyleBoxTexture { Texture = track, ModulateColor = new Color(0f, 0f, 0f, 0.55f) };
            _track.SetTextureMarginAll(7f);
            _track.TextureMarginLeft = 9f;
            _track.TextureMarginRight = 9f;
        }

        // A soft dark sheet behind the list, as on the settings screen.
        _sheet = WorkshopView.Framed("tiny_nine_patch.png", new Vector2(size.X + 28f, 10f), 16, 16, 16, 16, new Color(0f, 0f, 0f, 0.3f));
        _sheet.Position = new Vector2(-14f, -10f);
        if (_sheet is NinePatchRect)
        {
            _sheet.Modulate = new Color(0f, 0f, 0f, 0.3f);
        }

        Root.AddChild(_sheet);

        _outer = AddBar(texts.PaintOuter, Armour, () => _job.Outer, value => _job.Outer = value);
        AddBar(texts.PaintInner, Glow, () => _job.Inner, value => _job.Inner = value);

        _detail = new Button { Size = new Vector2(_width, RowHeight), FocusMode = Control.FocusModeEnum.All };
        WorkshopView.ClearButtonStyle(_detail);
        Label detailName = RowName(texts.PaintDetail, _width - 80f);
        _detail.AddChild(detailName);
        if (_ticked != null && _unticked != null)
        {
            _tick = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                Position = new Vector2(_width - 64f, 4f),
                Size = new Vector2(56f, 56f),
                PivotOffset = new Vector2(28f, 28f),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _detail.AddChild(_tick);
        }
        else
        {
            _tickFallback.Position = new Vector2(_width - 64f, 0f);
            _tickFallback.Size = new Vector2(56f, RowHeight);
            _tickFallback.HorizontalAlignment = HorizontalAlignment.Center;
            _tickFallback.VerticalAlignment = VerticalAlignment.Center;
            _tickFallback.MouseFilter = Control.MouseFilterEnum.Ignore;
            SettingsLabel(_tickFallback, 30, WorkshopView.Cream);
            _detail.AddChild(_tickFallback);
        }

        Light(_detail, on =>
        {
            detailName.AddThemeColorOverride("font_color", on ? WorkshopView.Gold : WorkshopView.Cream);
            if (_tick != null)
            {
                _tick.Scale = on ? new Vector2(1.1f, 1.1f) : Vector2.One;
            }
        });
        _detail.Pressed += () =>
        {
            _job.Detail = !_job.Detail;
            if (_job.Detail && _job.Head == 0f && _job.Arms == 0f && _job.Legs == 0f)
            {
                // Never set: the pieces start out from the colour they have now.
                _job.Head = _job.Arms = _job.Legs = _job.Outer;
            }

            Refresh();
            Ticked?.Invoke();
            Changed?.Invoke();
        };
        AddRow(_detail);

        _details =
        [
            AddBar(texts.PaintHead, Armour, () => _job.Head, value => _job.Head = value),
            AddBar(texts.PaintArms, Armour, () => _job.Arms, value => _job.Arms = value),
            AddBar(texts.PaintLegs, Armour, () => _job.Legs, value => _job.Legs = value)
        ];

        Vector2 resetSize = new(250f, 60f);
        Button reset = new()
        {
            Position = new Vector2((_width - resetSize.X) * 0.5f, size.Y - resetSize.Y),
            Size = resetSize,
            FocusMode = Control.FocusModeEnum.All
        };
        WorkshopView.ClearButtonStyle(reset);
        Control face = WorkshopView.Framed("reward_screen/reward_skip_button.png", resetSize, 0, 0, 0, 0, new Color(0.2f, 0.42f, 0.48f));
        reset.AddChild(face);
        Label resetLabel = new()
        {
            Text = texts.PaintReset, Size = resetSize, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        WorkshopView.StyleLabel(resetLabel, 24, WorkshopView.Cream, WorkshopView.TealOutline, 10);
        reset.AddChild(resetLabel);
        WorkshopView.HoverGlow(reset, face);
        reset.Pressed += () =>
        {
            _job.CopyFrom(new PaintJob());
            Refresh();
            Ticked?.Invoke();
            Changed?.Invoke();
        };
        Root.AddChild(reset);

        Refresh();
    }

    /// <summary>Brings every control in line with the paint job.</summary>
    public void Refresh()
    {
        _outer.Name.Text = _job.Detail ? _texts.PaintBody : _texts.PaintOuter;
        _sheet.Size = new Vector2(_sheet.Size.X, (_job.Detail ? 6f : 3f) * (RowHeight + RowGap) + 12f);
        foreach (HueBar bar in _bars)
        {
            bar.Value.Text = $"{Mathf.RoundToInt(bar.Get() * 360f) % 360}°";
            bar.Bar.QueueRedraw();
        }

        foreach (HueBar bar in _details)
        {
            bar.Row.Visible = _job.Detail;
        }

        // The line under the switch only makes sense with rows below it.
        for (int i = 0; i < _dividers.Count; i++)
        {
            _dividers[i].Visible = i < 2 || _job.Detail;
        }

        if (_tick != null)
        {
            _tick.Texture = _job.Detail ? _ticked : _unticked;
        }

        _tickFallback.Text = _job.Detail ? "■" : "□";
    }

    // ---- Rows ----------------------------------------------------------------------------------------------

    private int _rowCount;

    private void AddRow(Control row)
    {
        row.Position = new Vector2(0f, _rowCount * (RowHeight + RowGap));
        if (_rowCount > 0)
        {
            ColorRect line = new()
            {
                Color = Divider,
                Position = new Vector2(0f, row.Position.Y - RowGap * 0.5f - 1f),
                Size = new Vector2(_width, 2f),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            Root.AddChild(line);
            _dividers.Add(line);
        }

        Root.AddChild(row);
        _rowCount++;
    }

    private Label RowName(string text, float width)
    {
        Label name = new()
        {
            Text = text,
            Size = new Vector2(width, RowHeight),
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        SettingsLabel(name, 28, WorkshopView.Cream);
        return name;
    }

    /// <summary>One colour: its name, how far it is turned in degrees, and the bar.</summary>
    private HueBar AddBar(string text, Color baseColor, Func<float> get, Action<float> set)
    {
        Control row = new() { Size = new Vector2(_width, RowHeight), MouseFilter = Control.MouseFilterEnum.Ignore };
        Label name = RowName(text, NameWidth);
        row.AddChild(name);

        Label value = new()
        {
            Position = new Vector2(_width - BarWidth - 74f, 0f),
            Size = new Vector2(70f, RowHeight),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        SettingsLabel(value, 24, new Color(WorkshopView.Cream, 0.8f));
        row.AddChild(value);

        Control bar = new()
        {
            Position = new Vector2(_width - BarWidth, 0f),
            Size = new Vector2(BarWidth, RowHeight),
            FocusMode = Control.FocusModeEnum.All,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        row.AddChild(bar);

        HueBar hue = new() { Row = row, Bar = bar, Name = name, Value = value, Get = get, Set = set, Base = baseColor };
        bar.Draw += () => DrawBar(hue);
        bar.GuiInput += input => OnBarInput(hue, input);
        Light(bar, on =>
        {
            hue.Lit = on;
            name.AddThemeColorOverride("font_color", on ? WorkshopView.Gold : WorkshopView.Cream);
            bar.QueueRedraw();
        });
        _bars.Add(hue);
        AddRow(row);
        return hue;
    }

    private void OnBarInput(HueBar hue, InputEvent input)
    {
        switch (input)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } click:
                hue.Dragging = click.Pressed;
                if (click.Pressed)
                {
                    hue.Bar.GrabFocus();
                    MoveTo(hue, FromX(click.Position.X));
                }

                hue.Bar.AcceptEvent();
                break;
            case InputEventMouseMotion motion when hue.Dragging:
                MoveTo(hue, FromX(motion.Position.X));
                break;
            default:
                if (input.IsActionPressed(UiLeft, true))
                {
                    MoveTo(hue, Mathf.Snapped(hue.Get(), Step) - Step);
                    Ticked?.Invoke();
                    hue.Bar.AcceptEvent();
                }
                else if (input.IsActionPressed(UiRight, true))
                {
                    MoveTo(hue, Mathf.Snapped(hue.Get(), Step) + Step);
                    Ticked?.Invoke();
                    hue.Bar.AcceptEvent();
                }

                break;
        }
    }

    private static float FromX(float x) => (x - BarPad) / (BarWidth - BarPad * 2f);

    private void MoveTo(HueBar hue, float value)
    {
        // The far right end is one notch short of a full turn, which would be the factory colour again.
        value = Mathf.Clamp(value, 0f, 1f - Step * 0.2f);
        if (Mathf.IsEqualApprox(value, hue.Get()))
        {
            return;
        }

        hue.Set(value);
        Refresh();
        Changed?.Invoke();
    }

    // ---- Drawing -------------------------------------------------------------------------------------------

    private void DrawBar(HueBar hue)
    {
        Control bar = hue.Bar;
        float left = BarPad;
        float right = bar.Size.X - BarPad;
        float middle = bar.Size.Y * 0.5f;
        float half = BarThickness * 0.5f;

        // The dark groove the game's own sliders sit in, then every colour the piece can take, left to right.
        if (_track != null)
        {
            bar.DrawStyleBox(_track, new Rect2(left - 5f, middle - half - 4f, right - left + 10f, BarThickness + 8f));
        }
        else
        {
            DrawPill(bar, left - 4f, right + 4f, middle, half + 4f, _ => new Color(0f, 0f, 0f, 0.6f));
        }

        Color baseColor = hue.Base;
        DrawPill(bar, left, right, middle, half, turn => PaintJob.Turn(baseColor, turn));

        float x = Mathf.Lerp(left, right, hue.Get());
        float grow = hue.Lit ? 1.15f : 1f;
        if (_knob != null)
        {
            Vector2 size = new Vector2(32f, 48f) * grow;
            bar.DrawTextureRect(_knob, new Rect2(new Vector2(x, middle) - size * 0.5f, size), false);
        }
        else
        {
            bar.DrawCircle(new Vector2(x, middle), 15f * grow, WorkshopView.Outline);
            bar.DrawCircle(new Vector2(x, middle), 12f * grow, WorkshopView.Gold);
        }
    }

    /// <summary>A bar with round ends, coloured along its length.</summary>
    private static void DrawPill(Control canvas, float left, float right, float middle, float radius, Func<float, Color> colorAt)
    {
        const int steps = 120;
        Vector2[] points = new Vector2[(steps + 1) * 2];
        Color[] colors = new Color[points.Length];
        for (int i = 0; i <= steps; i++)
        {
            float along = i / (float)steps;
            float x = Mathf.Lerp(left, right, along);
            float fromEnd = Mathf.Min(x - left, right - x);
            float inset = Mathf.Max(0f, radius - fromEnd);
            float height = Mathf.Max(1.5f, Mathf.Sqrt(Mathf.Max(0f, radius * radius - inset * inset)));
            points[i] = new Vector2(x, middle - height);
            points[points.Length - 1 - i] = new Vector2(x, middle + height);
            colors[i] = colors[points.Length - 1 - i] = colorAt(along);
        }

        canvas.DrawPolygon(points, colors);
    }

    // ---- Small helpers -------------------------------------------------------------------------------------

    private static Texture2D? Picture(string path) =>
        ResourceLoader.Exists(path) ? ResourceLoader.Load(path) as Texture2D : null;

    /// <summary>The settings screen's row lettering: cream with a soft drop shadow.</summary>
    private static void SettingsLabel(Label label, int size, Color color)
    {
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.5f));
        label.AddThemeConstantOverride("shadow_offset_x", 3);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
    }

    /// <summary>Calls back when the pointer or the controller focus arrives on a control or leaves it.</summary>
    private static void Light(Control control, Action<bool> set)
    {
        control.MouseEntered += () => set(true);
        control.MouseExited += () => set(control.HasFocus());
        control.FocusEntered += () => set(true);
        control.FocusExited += () => set(false);
    }
}
