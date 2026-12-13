using Godot;

namespace SuperAxebot.SuperAxebotCode.Workshop.View;

/// <summary>
/// The workshop screen: the Axebot standing on the left with a note beside each arm, and the arms in storage on
/// the right. Every arm on screen is the real Spine arm. Pointing at a stored arm pulls the matching arm a little
/// way out of its shoulder, with sparks and docking marks; clicking makes the two arms trade places.
///
/// Tabs along the top turn to the other pages: choosing a head (<see cref="HeadsPage"/>) and choosing colours
/// (<see cref="PaintPage"/>).
///
/// It is dressed in the game's own reward screen pictures (banner, stone slab, teal buttons, tooltip frame).
///
/// This is a plain class that builds ordinary Godot nodes and listens to their signals, so it needs nothing
/// from the game's code and runs unchanged in the preview project.
/// </summary>
public sealed class WorkshopView
{
    private const float StageWidth = 1920f;
    private const float StageHeight = 1080f;
    private const float RigScale = 0.25f;
    private const float RowArmScale = 0.07f;
    private const float PreviewSeparation = 0.42f;
    private const float RevertHoverSeparation = 0.16f;

    // Distances on the stage, from a shoulder to the plug end of a loose arm.
    /// <summary>An arm leaving the body keeps its lightning at full strength this far out...</summary>
    private const float LeaveSeconds = 0.5f;
    private const float ArriveDelay = 0.2f;
    private const float ArriveSeconds = 0.62f;

    private const float TetherHold = 210f;
    /// <summary>...and the lightning thins out and snaps by here.</summary>
    private const float TetherBreak = 450f;
    /// <summary>An arm coming in starts drawing lightning from the shoulder at this distance...</summary>
    private const float ArcRange = 700f;
    /// <summary>...and the lightning is at full strength from here in.</summary>
    private const float ArcFull = 200f;
    private const float RowHeight = 112f;
    private const float RowStep = RowHeight + 8f;
    /// <summary>How many stored arms the panel has room for. With more than that the list is moved a row at a
    /// time: the mouse wheel over the panel, the two arrows, or focus stepping past either end.</summary>
    private const int RowsShown = 5;

    private const string UiFolder = "res://images/ui/";
    private const string TabPicture = "res://images/packed/common_ui/settings_tab_selected.png";
    private const string TabStrokePicture = "res://images/packed/common_ui/settings_tab_stroke.png";

    /// <summary>How far the Axebot steps towards the middle on the head and paint pages.</summary>
    private const float PaintShift = 170f;

    private static readonly Vector2 RigFeet = new(500f, 968f);
    private static readonly Vector2 PanelPosition = new(1240f, 150f);
    private static readonly Vector2 PanelSize = new(600f, 730f);
    internal static readonly Color Cream = new(1f, 0.964706f, 0.886275f);
    internal static readonly Color Gold = new(0.937255f, 0.784314f, 0.317647f);
    internal static readonly Color Outline = new(0.11f, 0.09f, 0.08f);
    internal static readonly Color TealOutline = new(0.134729f, 0.315898f, 0.341731f);
    private static readonly Color[] RoleColors = [new(1f, 0.5f, 0.42f), new(0.53f, 0.81f, 0.92f)];

    private readonly WorkshopTexts _texts;
    private readonly AxebotRig? _rig;
    private readonly Control _stage = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly Node2D _rigHolder = new();
    private readonly Control _sparks = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly Control _guides = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly Control _fx = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly Control _rows = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly Label _inventoryEmpty = new();
    private readonly Label _dockLabel = new();
    private readonly Label _help = new();
    private readonly PaintPage _paintPage;
    private readonly HeadsPage _headsPage;
    private readonly HeadsPage _skinsPage;
    private readonly TabButton[] _tabs = new TabButton[4];
    private readonly Callout[] _callouts = new Callout[AxebotRig.Limbs.Length];
    private readonly Dictionary<WorkshopPart, Row> _rowOf = [];
    private readonly Button[] _rowArrows = new Button[2];
    private readonly Polygon2D[] _rowArrowMarks = new Polygon2D[2];
    private int _firstRow;
    private float _rowScroll;
    private readonly List<ArmVisual> _arms = [];
    private readonly List<Burst> _bursts = [];
    private readonly List<Flight> _flights = [];
    private readonly RandomNumberGenerator _random = new();

    // Building an arm costs a few frames' worth of time, so none is built during a swap: each docked arm has a
    // loose twin waiting out of sight, and arms move between the body, the air and the storage rows.
    private readonly ArmVisual?[] _spare = new ArmVisual?[AxebotRig.Limbs.Length];
    private readonly Dictionary<WorkshopPart, ArmVisual> _stored = [];
    private readonly Action _onFrame;

    private readonly float[] _separation = new float[AxebotRig.Limbs.Length];
    private readonly float?[] _sequenceSeparation = new float?[AxebotRig.Limbs.Length];

    private WorkshopPart? _hoverPart;
    private WorkshopPart? _dockLabelPart;
    private int? _hoverSlot;
    private bool _busy;
    private double _time;
    private float _shake;
    private double _nextCrackle;
    private float _rigShift;
    private Tween? _headDrop;

    private sealed class Callout
    {
        public required Button Button;
        public required Control Frame;
        public required Label PartName;
        public required RichTextLabel Description;
        public required Label Hint;
    }

    private sealed class TabButton
    {
        public required Button Button;
        public required Control Face;
        public required Control Stroke;
        public required Label Label;

        /// <summary>The pointer or the controller focus is on it.</summary>
        public bool Lit;
        public Tween? Fade;
    }

    private sealed class Row
    {
        public required Button Button;
        public required ArmVisual Arm;

        /// <summary>True once the arm has left the row to be docked.</summary>
        public bool ArmTaken;

        /// <summary>Where the row is in the list, 0 the top one.</summary>
        public int Index;

        /// <summary>How solid the row is drawn for its own reasons (its arm is on the way out).</summary>
        public float Dim = 1f;

        /// <summary>1 inside the part of the list the panel shows, falling to 0 outside it.</summary>
        public float Fade = 1f;
    }

    /// <summary>One loose arm: a whole Axebot rig showing a single limb, kept centred on its holder. Every loose
    /// arm lives on the top layer for the whole visit and is only ever moved: hiding one, or handing it to
    /// another parent, makes the Spine runtime rebuild it, which is a visible hitch.</summary>
    private sealed class ArmVisual
    {
        public required AxebotRig Rig;
        public required Node2D Holder;
        public required int Limb;
        public float Scale;

        /// <summary>True once the arm has been put in place.</summary>
        public bool Ready;

        /// <summary>Where the arm's middle should be, on the stage.</summary>
        public Vector2 Place;

        /// <summary>False parks the arm off the stage.</summary>
        public bool Showing = true;

        public void Update()
        {
            Holder.Position = Showing ? Place : new Vector2(-4000f, -4000f);

            // The limb's place is unknown until the rig has run a frame or two.
            if (!Rig.Settled)
            {
                return;
            }

            Rig.Node.Scale = new Vector2(-Scale, Scale);
            Rig.Node.Position = -(Rig.LimbCenterLocal(Limb) * Rig.Node.Scale);
            Rig.Node.Modulate = Colors.White;
            Ready = true;
        }
    }

    /// <summary>A loose arm in the air during a swap, and how strongly the shoulder's lightning holds it. It is
    /// moved by hand each frame (not by a tween) so the arm and the lightning drawn to it always agree.</summary>
    private sealed class Flight
    {
        public required ArmVisual Arm;
        public required int Slot;

        /// <summary>True for the arm coming in from storage, false for the one leaving the body.</summary>
        public required bool Arriving;
        public required Vector2 From;
        public required Vector2 To;

        /// <summary>How far the middle of the path bows away from the straight line.</summary>
        public Vector2 Bend;
        public required float FromScale;
        public required float ToScale;
        public float Delay;
        public required float Seconds;

        /// <summary>Called once the loose arm is actually on screen (a rig needs a few frames to settle), so
        /// whatever it stands in for can be hidden without a gap.</summary>
        public Action? Shown;
        public Action? Landed;

        public float Age;
        public float Strength;
        public bool Snapped;
    }

    private readonly record struct Burst(Vector2 Position, double Start, float Strength);

    /// <summary>Add this to the tree; it fills its parent.</summary>
    public Control Root { get; } = new() { MouseFilter = Control.MouseFilterEnum.Stop };

    public WorkshopState State { get; }
    public Button DoneButton { get; } = new();

    /// <summary>True once the player has moved any arm.</summary>
    public bool Changed { get; private set; }

    /// <summary>True once the player has chosen another head.</summary>
    public bool HeadChanged { get; private set; }

    /// <summary>True once the player has touched the paint.</summary>
    public bool PaintChanged { get; private set; }

    /// <summary>The page showing.</summary>
    public WorkshopTab Tab { get; private set; }

    public event Action? DonePressed;
    /// <summary>A sound to play, and how loud (0..1).</summary>
    public event Action<WorkshopSound, float>? SoundRequested;

    public WorkshopView(WorkshopState state, WorkshopTexts texts, Font? font)
    {
        State = state;
        _texts = texts;
        _onFrame = OnFrame;

        Root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Theme theme = new() { DefaultFontSize = 24 };
        if (font != null)
        {
            theme.DefaultFont = font;
        }

        Root.Theme = theme;

        ColorRect backdrop = new() { Color = new Color(0f, 0f, 0f, 0.5f), MouseFilter = Control.MouseFilterEnum.Ignore };
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Root.AddChild(backdrop);

        _stage.Size = new Vector2(StageWidth, StageHeight);
        Root.AddChild(_stage);
        foreach (Control layer in new[] { _sparks, _guides, _fx })
        {
            layer.Size = _stage.Size;
        }

        _rigHolder.Position = RigFeet;
        _stage.AddChild(_rigHolder);
        _rig = AxebotRig.Create();
        if (_rig != null)
        {
            // The rig faces left; mirror it. Its feet sit 321 rig units below its origin.
            _rig.Node.Scale = new Vector2(-RigScale, RigScale);
            _rig.Node.Position = new Vector2(-30f, -321f * RigScale);
            _rigHolder.AddChild(_rig.Node);
            for (int slot = 0; slot < State.Installed.Length; slot++)
            {
                _rig.SetGraft(slot, State.Installed[slot].Graft);
            }

            _rig.SetPaint(State.Paint);
            _rig.PrepareHead();
            _rig.SetHead(State.Heads.Find(head => head.Id == State.Head)?.Card);
        }

        _guides.Draw += DrawGuides;
        _stage.AddChild(_guides);

        _sparks.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _sparks.Draw += DrawSparks;
        _stage.AddChild(_sparks);

        BuildHelp();
        for (int slot = 0; slot < _callouts.Length; slot++)
        {
            _callouts[slot] = BuildCallout(slot);
        }

        BuildStorage();
        _paintPage = new PaintPage(State.Paint, _texts, new Vector2(PanelSize.X - 76f, PanelSize.Y - 96f - 44f));
        _paintPage.Root.Position = PanelPosition + new Vector2(38f, 96f);
        _paintPage.Root.Visible = false;
        _paintPage.Changed += () =>
        {
            PaintChanged = true;
            ApplyPaint();
        };
        _paintPage.Ticked += () => SoundRequested?.Invoke(WorkshopSound.Hover, 1f);
        _stage.AddChild(_paintPage.Root);
        _headsPage = new HeadsPage(State, new Vector2(PanelSize.X - 76f, PanelSize.Y - 96f - 44f));
        _headsPage.Root.Position = PanelPosition + new Vector2(38f, 96f);
        _headsPage.Root.Visible = false;
        _headsPage.Picked += PickHead;
        _headsPage.Pointed += () => SoundRequested?.Invoke(WorkshopSound.Hover, 1f);
        _stage.AddChild(_headsPage.Root);
        _skinsPage = new HeadsPage(State, _headsPage.Root.Size, skins: true);
        _skinsPage.Root.Position = _headsPage.Root.Position;
        _skinsPage.Root.Visible = false;
        _skinsPage.Picked += PickSkin;
        _skinsPage.Pointed += () => SoundRequested?.Invoke(WorkshopSound.Hover, 1f);
        _stage.AddChild(_skinsPage.Root);
        BuildDoneButton();
        _tabs[(int)WorkshopTab.Parts] = BuildTab(WorkshopTab.Parts, _texts.TabParts);
        _tabs[(int)WorkshopTab.Heads] = BuildTab(WorkshopTab.Heads, _texts.TabHeads);
        _tabs[(int)WorkshopTab.Paint] = BuildTab(WorkshopTab.Paint, _texts.TabPaint);
        _tabs[(int)WorkshopTab.Skins] = BuildTab(WorkshopTab.Skins, _texts.TabSkins);
        RefreshTabs();

        StyleLabel(_dockLabel, 26, Gold, Outline, 10);
        _dockLabel.Visible = false;
        _stage.AddChild(_dockLabel);
        _stage.AddChild(_fx);

        RefreshCallouts();
        RebuildRows();
        if (State.Skin != "" && !State.Inventory.Any(part => part.IsNew))
        {
            _rigShift = 240f;
            ShowTab(WorkshopTab.Skins);
        }
        for (int slot = 0; slot < State.Installed.Length; slot++)
        {
            _spare[slot] = MakeSpare(State.Installed[slot]);
        }

        Root.Resized += FitStage;
        Root.TreeEntered += () =>
        {
            FitStage();
            Root.GetTree().ProcessFrame += _onFrame;
        };
        Root.TreeExiting += () =>
        {
            Root.GetTree().ProcessFrame -= _onFrame;
            AxebotRig.ReleaseSharedData();
        };
    }

    // ---- What the player (or the preview script) can do ---------------------------------------------------

    /// <summary>Turns to a page. Not while arms are in the air.</summary>
    public void ShowTab(WorkshopTab tab)
    {
        if (_busy || Tab == tab)
        {
            return;
        }

        Tab = tab;
        bool parts = tab == WorkshopTab.Parts;
        _hoverPart = null;
        _hoverSlot = null;
        _rows.Visible = parts;
        _guides.Visible = parts;
        _paintPage.Root.Visible = tab == WorkshopTab.Paint;
        _headsPage.Root.Visible = tab == WorkshopTab.Heads;
        _skinsPage.Root.Visible = tab == WorkshopTab.Skins;
        // Inspect the underlying parts, paint and head without unequipping a costume.
        _rig?.SetSkin(tab == WorkshopTab.Skins ? State.Skins.Find(skin => skin.Id == State.Skin)?.Costume : null);
        _inventoryEmpty.Visible = parts && State.Inventory.Count == 0;
        _help.Size = new Vector2(parts ? 340f : 420f, 160f);
        _help.Text = tab switch
        {
            WorkshopTab.Skins => _texts.SkinsHelp,
            WorkshopTab.Heads => _texts.HeadsHelp,
            WorkshopTab.Paint => _texts.PaintHelp,
            _ => _texts.Help
        };
        foreach (Callout callout in _callouts)
        {
            callout.Button.Visible = parts;
        }

        RefreshTabs();
        SoundRequested?.Invoke(WorkshopSound.Hover, 1f);
    }

    public void PickSkin(WorkshopHead item)
    {
        if (item.Locked || item.Id == State.Skin || !State.Skins.Contains(item)) return;
        State.Skin = item.Id;
        _skinsPage.Refresh();
        _rig?.SetSkin(item.Costume);
        SoundRequested?.Invoke(WorkshopSound.Dock, 0.8f);
    }

    /// <summary>Wears a head (what clicking it on the head page does). The new head drops onto the collar.</summary>
    public void PickHead(WorkshopHead head)
    {
        if (State.Head == head.Id || !State.Heads.Contains(head))
        {
            return;
        }

        State.Head = head.Id;
        HeadChanged = true;
        _headsPage.Refresh();
        _headDrop?.Kill();
        if (_rig is not { } rig)
        {
            return;
        }

        rig.SetHead(head.Card);
        rig.SetHeadDrop(1f);
        SoundRequested?.Invoke(WorkshopSound.Detach, 0.6f);
        _headDrop = Root.CreateTween();
        _headDrop.TweenMethod(Callable.From<float>(rig.SetHeadDrop), 1f, 0f, 0.16)
            .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.In);
        _headDrop.TweenCallback(Callable.From(() =>
        {
            _bursts.Add(new Burst(ToStage(rig.NeckPosition) + new Vector2(0f, -30f), _time, 0.55f));
            _shake = 8f;
            SoundRequested?.Invoke(WorkshopSound.Dock, 0.8f);
        }));
    }

    /// <summary>Changes the paint as dragging the bars would (the preview's script uses this).</summary>
    public void Paint(Action<PaintJob> edit)
    {
        edit(State.Paint);
        PaintChanged = true;
        _paintPage.Refresh();
        ApplyPaint();
    }

    /// <summary>Points at a stored arm, or at nothing.</summary>
    public void HoverPart(WorkshopPart? part)
    {
        if (_hoverPart == part)
        {
            return;
        }

        _hoverPart = part;
        if (part != null)
        {
            SoundRequested?.Invoke(WorkshopSound.Hover, 1f);
        }
    }

    /// <summary>Points at a docked arm's note, or at nothing.</summary>
    public void HoverSlot(int? slot) => _hoverSlot = slot;

    /// <summary>Puts a shoulder's basic arm back (what clicking a docked arm's note does).</summary>
    public void Revert(int slot)
    {
        if (!State.Installed[slot].IsBasic)
        {
            Install(State.Basics[slot]);
        }
    }

    /// <summary>Docks a stored arm. The arm that was there goes to storage.</summary>
    public void Install(WorkshopPart part)
    {
        if (_busy || !State.Inventory.Contains(part))
        {
            return;
        }

        _busy = true;
        int slot = part.Slot;
        WorkshopPart old = State.Installed[slot];
        Vector2 rowSpot = _rowOf.TryGetValue(part, out Row? row) ? CenterOnStage(row.Arm.Holder) : StorageDropPoint();

        bool landed = false;

        // 1. The docked arm pops off towards storage, its lightning stretching with it.
        SoundRequested?.Invoke(WorkshopSound.Crackle, 0.6f);
        Tween tween = Root.CreateTween();
        tween.TweenMethod(Callable.From<float>(value => _sequenceSeparation[slot] = value), _separation[slot], 1f, 0.24)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenCallback(Callable.From(() =>
        {
            // 2. The body's own arm steps aside for two loose ones. The old arm drifts off slowly at first,
            //    dragging the lightning along until it snaps; the new arm sets off a moment later and slows
            //    down as it nears the shoulder, which crackles harder the closer it gets.
            SoundRequested?.Invoke(WorkshopSound.Detach, 1f);
            AddBurst(slot, 0.45f);
            Vector2 bodySpot = BodyArmCenter(slot);
            if (row != null)
            {
                row.Dim = 0.45f;
            }

            // The docked arm's waiting twin leaves; the arm lying on the storage row is the one that comes in.
            ArmVisual? leaving = _spare[slot] ?? MakeArm(old, RigScale, moving: false);
            ArmVisual? arriving = row is { Arm.Rig: not null } ? row.Arm : MakeArm(part, RowArmScale, moving: false);
            _spare[slot] = null;
            if (row != null)
            {
                row.ArmTaken = true;
            }

            if (_rig == null || leaving == null || arriving == null)
            {
                _rig?.SetGraft(slot, part.Graft);
                Land();
                return;
            }

            PutOnStage(leaving, bodySpot, RigScale);
            PutOnStage(arriving, rowSpot, RowArmScale);
            _flights.Add(new Flight
            {
                Arm = leaving, Slot = slot, Arriving = false, From = bodySpot, To = StorageDropPoint(), Bend = new Vector2(0f, -170f),
                FromScale = RigScale, ToScale = RowArmScale, Seconds = LeaveSeconds,
                Shown = () =>
                {
                    if (!landed)
                    {
                        _rig.SetLimbVisible(slot, false);
                    }

                    _rig.SetGraft(slot, part.Graft);
                },
                Landed = () =>
                {
                    // Out of sight until its storage row is made.
                    leaving.Showing = false;
                    _stored[old] = leaving;
                }
            });
            _flights.Add(new Flight
            {
                Arm = arriving, Slot = slot, Arriving = true, From = rowSpot, To = bodySpot, Bend = new Vector2(0f, 40f),
                FromScale = RowArmScale, ToScale = RigScale, Delay = ArriveDelay, Seconds = ArriveSeconds,
                Landed = () =>
                {
                    // The body's own arm takes over; this one waits for the day it is taken off again.
                    arriving.Showing = false;
                    _spare[slot] = arriving;
                    Land();
                }
            });
        }));

        // 3. The new arm hangs just off the shoulder for a beat, then slams home.
        void Land()
        {
            landed = true;
            _rig?.SetGraft(slot, part.Graft);
            _rig?.SetLimbVisible(slot, true);
            Tween dock = Root.CreateTween();
            dock.TweenInterval(0.08);
            dock.TweenMethod(Callable.From<float>(value => _sequenceSeparation[slot] = value), 1f, 0f, 0.15)
                .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.In);
            dock.TweenCallback(Callable.From(() =>
            {
                // The arm that came off takes the place in the list of the one that went on, so the list
                // does not move under the pointer.
                int place = State.Inventory.IndexOf(part);
                if (place >= 0)
                {
                    State.Inventory[place] = old;
                }
                else
                {
                    State.Inventory.Add(old);
                }

                State.Installed[slot] = part;
                _sequenceSeparation[slot] = null;
                _separation[slot] = 0f;
                _busy = false;
                Changed = true;
                _hoverPart = null;
                RefreshCallouts();
                RebuildRows();
                RevealRow(old);
                AddBurst(slot, 1f);
                _shake = 14f;
                SoundRequested?.Invoke(WorkshopSound.Dock, 1f);
            }));
        }
    }

    // ---- Building the fixed pieces -------------------------------------------------------------------------

    private void BuildHelp()
    {
        // Under the tabs, clear of the game's top bar and relic row.
        _help.Text = _texts.Help;
        _help.Position = new Vector2(64f, 252f);
        _help.Size = new Vector2(360f, 140f);
        _help.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        StyleLabel(_help, 24, new Color(Cream, 0.8f), Outline, 8);
        _stage.AddChild(_help);
    }

    /// <summary>A page tab, after the tabs along the top of the game's settings screen: a teal slab that gains
    /// a glowing edge when its page is showing, with lettering that is dim until then.</summary>
    private TabButton BuildTab(WorkshopTab tab, string text)
    {
        Vector2 size = new(173f, 72f);
        Button button = new()
        {
            Position = new Vector2(60f + (int)tab * (size.X + 10f), 168f),
            Size = size,
            PivotOffset = size * 0.5f,
            FocusMode = Control.FocusModeEnum.All
        };
        ClearButtonStyle(button);
        // The glow is a white shape a little bigger than the slab, lying behind it: only its rim shows.
        Control stroke = Framed(TabStrokePicture, size, 0, 0, 0, 0, new Color(0f, 0f, 0f, 0f));
        stroke.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        stroke.Modulate = new Color(0.3648f, 0.9104f, 0.96f, 0.752941f);
        button.AddChild(stroke);

        Control face = Framed(TabPicture, size, 0, 0, 0, 0, new Color(0.17f, 0.36f, 0.4f));
        button.AddChild(face);

        Label label = new()
        {
            Text = text, Size = size, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleLabel(label, 32, Cream, new Color(0f, 0f, 0f, 0.25f), 16);
        button.AddChild(label);

        TabButton made = new() { Button = button, Face = face, Stroke = stroke, Label = label };
        void Set(bool lit)
        {
            made.Lit = lit;
            RefreshTabs();
        }

        button.MouseEntered += () => Set(true);
        button.MouseExited += () => Set(button.HasFocus());
        button.FocusEntered += () => Set(true);
        button.FocusExited += () => Set(false);
        button.Pressed += () => ShowTab(tab);
        _stage.AddChild(button);
        return made;
    }

    private void RefreshTabs()
    {
        for (int i = 0; i < _tabs.Length; i++)
        {
            if (_tabs[i] is not { } tab)
            {
                continue;
            }

            bool selected = (int)Tab == i;
            tab.Stroke.Visible = selected;
            tab.Fade?.Kill();
            Color lettering = selected ? Cream : new Color(Cream, 0.5f);
            Color slab = selected ? new Color(1.1f, 1.1f, 1.1f) : new Color(0.8f, 0.8f, 0.8f);
            if (tab.Lit)
            {
                // Pointed at: gold lettering, a little bigger and brighter, at once.
                tab.Label.Modulate = Gold;
                tab.Face.Modulate = slab * 1.25f;
                tab.Button.Scale = new Vector2(1.05f, 1.05f);
                continue;
            }

            // Let go of: eases back over half a second.
            tab.Fade = tab.Button.CreateTween().SetParallel();
            tab.Fade.TweenProperty(tab.Button, "scale", Vector2.One, 0.5).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            tab.Fade.TweenProperty(tab.Label, "modulate", lettering, 0.5).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            tab.Fade.TweenProperty(tab.Face, "modulate", slab, 0.5).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
        }
    }

    /// <summary>Puts the paint job on the body and on every loose arm.</summary>
    private void ApplyPaint()
    {
        _rig?.SetPaint(State.Paint);
        foreach (ArmVisual arm in _arms)
        {
            arm.Rig?.SetPaint(State.Paint);
        }
    }

    /// <summary>The note beside a docked arm, dressed as one of the game's tooltips.</summary>
    private Callout BuildCallout(int slot)
    {
        Button button = new()
        {
            Position = new Vector2(880f, slot == AxebotRig.AxeArm ? 590f : 300f),
            Size = new Vector2(336f, 204f),
            FocusMode = Control.FocusModeEnum.All
        };
        ClearButtonStyle(button);
        Control frame = Framed("hover_tip.png", button.Size, 55, 43, 91, 32, new Color(0.1f, 0.14f, 0.17f, 0.96f));
        button.AddChild(frame);

        Label title = new()
        {
            Text = $"{_texts.SlotNames[slot]} · {_texts.SlotRoles[slot]}",
            Position = new Vector2(22f, 14f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        title.AddThemeFontSizeOverride("font_size", 22);
        title.AddThemeColorOverride("font_color", RoleColors[slot]);
        button.AddChild(title);

        Label partName = new() { Position = new Vector2(22f, 44f), Size = new Vector2(280f, 36f), MouseFilter = Control.MouseFilterEnum.Ignore };
        partName.AddThemeFontSizeOverride("font_size", 28);
        partName.AddThemeColorOverride("font_color", Gold);
        button.AddChild(partName);

        RichTextLabel description = new()
        {
            BbcodeEnabled = true,
            ScrollActive = false,
            Position = new Vector2(22f, 84f),
            Size = new Vector2(280f, 62f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        description.AddThemeFontSizeOverride("normal_font_size", 21);
        description.AddThemeColorOverride("default_color", Cream);
        description.AddThemeConstantOverride("line_separation", -2);
        button.AddChild(description);

        Label hint = new()
        {
            Text = _texts.DetachHint,
            Position = new Vector2(22f, 150f),
            Size = new Vector2(280f, 24f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        hint.AddThemeFontSizeOverride("font_size", 17);
        hint.AddThemeColorOverride("font_color", new Color(Cream, 0.55f));
        button.AddChild(hint);

        button.Pressed += () => Revert(slot);
        button.MouseEntered += () => HoverSlot(slot);
        button.MouseExited += () => HoverSlot(null);
        button.FocusEntered += () => HoverSlot(slot);
        button.FocusExited += () => HoverSlot(null);
        _stage.AddChild(button);
        return new Callout { Button = button, Frame = frame, PartName = partName, Description = description, Hint = hint };
    }

    private void BuildStorage()
    {
        Control slab = Framed("reward_screen/reward_panel.png", PanelSize, 0, 0, 0, 0, new Color(0.16f, 0.25f, 0.3f, 0.97f));
        slab.Position = PanelPosition;
        _stage.AddChild(slab);

        Vector2 bannerSize = new(700f, 126f);
        Control banner = Framed("reward_screen/reward_banner.png", bannerSize, 0, 0, 0, 0, new Color(0.78f, 0.62f, 0.42f));
        banner.Position = new Vector2(PanelPosition.X + (PanelSize.X - bannerSize.X) * 0.5f, PanelPosition.Y - 62f);
        _stage.AddChild(banner);

        Label title = new()
        {
            Text = _texts.Title,
            Position = banner.Position + new Vector2(0f, 4f),
            Size = new Vector2(bannerSize.X, 84f),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        StyleLabel(title, 46, Cream, new Color(0.36f, 0.24f, 0.12f), 14);
        _stage.AddChild(title);

        _rows.Position = PanelPosition + new Vector2(38f, 96f);
        _stage.AddChild(_rows);

        // An arrow above the list and one below it, each shown only while there are more arms that way.
        for (int end = 0; end < 2; end++)
        {
            int by = end == 0 ? -1 : 1;
            Vector2 size = new(160f, 30f);
            Button arrow = new() { Size = size, FocusMode = Control.FocusModeEnum.None, Visible = false };
            ClearButtonStyle(arrow);
            arrow.Position = PanelPosition + new Vector2((PanelSize.X - size.X) * 0.5f, end == 0 ? 64f : 96f + RowsShown * RowStep - 6f);
            float tip = end == 0 ? 5f : 25f;
            float foot = end == 0 ? 25f : 5f;
            Polygon2D mark = new() { Polygon = [new Vector2(56f, foot), new Vector2(80f, tip), new Vector2(104f, foot)], Color = Cream };
            arrow.AddChild(mark);
            arrow.MouseEntered += () => mark.Color = Gold;
            arrow.MouseExited += () => mark.Color = Cream;
            arrow.Pressed += () => ScrollRows(by);
            _stage.AddChild(arrow);
            _rowArrows[end] = arrow;
            _rowArrowMarks[end] = mark;
        }

        // The wheel reaches here from whatever it was over (a wheel turn is passed up by buttons).
        Root.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { Pressed: true } click)
            {
                return;
            }

            int by = click.ButtonIndex switch { MouseButton.WheelUp => -1, MouseButton.WheelDown => 1, _ => 0 };
            if (by == 0 || !new Rect2(PanelPosition, PanelSize).HasPoint(_stage.GetLocalMousePosition()))
            {
                return;
            }

            if (Tab == WorkshopTab.Parts)
            {
                ScrollRows(by);
                Root.AcceptEvent();
            }
            else if (Tab is WorkshopTab.Heads or WorkshopTab.Skins)
            {
                (Tab == WorkshopTab.Skins ? _skinsPage : _headsPage).TurnPage(by);
                Root.AcceptEvent();
            }
        };

        _inventoryEmpty.Text = _texts.InventoryEmpty;
        _inventoryEmpty.Position = PanelPosition + new Vector2(0f, 300f);
        _inventoryEmpty.Size = new Vector2(PanelSize.X, 40f);
        _inventoryEmpty.HorizontalAlignment = HorizontalAlignment.Center;
        StyleLabel(_inventoryEmpty, 26, new Color(Cream, 0.6f), TealOutline, 10);
        _stage.AddChild(_inventoryEmpty);
    }

    private void BuildDoneButton()
    {
        Vector2 size = new(304f, 74f);
        DoneButton.Position = new Vector2(PanelPosition.X + (PanelSize.X - size.X) * 0.5f, PanelPosition.Y + PanelSize.Y + 16f);
        DoneButton.Size = size;
        ClearButtonStyle(DoneButton);
        Control face = Framed("reward_screen/reward_skip_button.png", size, 0, 0, 0, 0, new Color(0.2f, 0.42f, 0.48f));
        DoneButton.AddChild(face);

        Label label = new() { Text = _texts.Done, Size = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        StyleLabel(label, 30, Cream, TealOutline, 12);
        DoneButton.AddChild(label);

        HoverGlow(DoneButton, face);
        DoneButton.Pressed += () =>
        {
            if (!_busy)
            {
                DonePressed?.Invoke();
            }
        };
        _stage.AddChild(DoneButton);
    }

    private void RebuildRows()
    {
        // Rows whose arm is still in storage stay as they are; building an arm is the expensive part.
        foreach ((WorkshopPart part, Row row) in _rowOf.ToArray())
        {
            if (State.Inventory.Contains(part))
            {
                continue;
            }

            if (!row.ArmTaken && row.Arm.Rig != null)
            {
                _arms.Remove(row.Arm);
                row.Arm.Holder.QueueFree();
            }

            _rows.RemoveChild(row.Button);
            row.Button.QueueFree();
            _rowOf.Remove(part);
        }

        _inventoryEmpty.Visible = Tab == WorkshopTab.Parts && State.Inventory.Count == 0;
        for (int i = 0; i < State.Inventory.Count; i++)
        {
            WorkshopPart part = State.Inventory[i];
            if (!_rowOf.TryGetValue(part, out Row? row))
            {
                _stored.Remove(part, out ArmVisual? landed);
                row = BuildRow(part, landed);
                if (row == null)
                {
                    continue;
                }

                _rows.AddChild(row.Button);
                _rowOf[part] = row;
            }

            row.Dim = 1f;
            row.Index = i;
        }

        ScrollRows(0);
        PlaceRows(0f);
    }

    /// <summary>Moves the list of stored arms by this many rows (kept within what there is).</summary>
    public void ScrollRows(int by)
    {
        int first = Math.Clamp(_firstRow + by, 0, Math.Max(0, State.Inventory.Count - RowsShown));
        if (first != _firstRow && by != 0)
        {
            SoundRequested?.Invoke(WorkshopSound.Hover, 1f);
        }

        _firstRow = first;
    }

    /// <summary>Moves the list just far enough for this arm's row to be among the ones shown.</summary>
    private void RevealRow(WorkshopPart part)
    {
        if (!_rowOf.TryGetValue(part, out Row? row))
        {
            return;
        }

        if (row.Index < _firstRow)
        {
            ScrollRows(row.Index - _firstRow);
        }
        else if (row.Index >= _firstRow + RowsShown)
        {
            ScrollRows(row.Index - (_firstRow + RowsShown - 1));
        }
    }

    /// <summary>Puts every row where the list's place says (sliding there; at once when delta is 0), and lets
    /// the rows outside the panel's room fade out. The row next beyond either end is kept, unseen, so that
    /// focus can step onto it, which brings it in (<see cref="RevealRow"/>).</summary>
    private void PlaceRows(float delta)
    {
        float target = _firstRow * RowStep;
        _rowScroll = delta <= 0f ? target : Mathf.Lerp(_rowScroll, target, 1f - Mathf.Exp(-18f * delta));
        if (Mathf.Abs(_rowScroll - target) < 0.5f)
        {
            _rowScroll = target;
        }

        float last = (RowsShown - 1) * RowStep;
        foreach (Row row in _rowOf.Values)
        {
            float y = row.Index * RowStep - _rowScroll;
            float outside = Mathf.Max(-y, y - last);
            row.Fade = Mathf.Clamp(1f - outside / (RowHeight * 0.55f), 0f, 1f);
            row.Button.Position = new Vector2(0f, y);
            row.Button.Modulate = new Color(1f, 1f, 1f, row.Dim * row.Fade);
            row.Button.Visible = outside < RowStep + 1f;
            row.Button.MouseFilter = row.Fade > 0.9f ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        }

        bool parts = Tab == WorkshopTab.Parts;
        _rowArrows[0].Visible = parts && _firstRow > 0;
        _rowArrows[1].Visible = parts && _firstRow < State.Inventory.Count - RowsShown;
        float bob = 3f * Mathf.Sin((float)_time * 5f);
        _rowArrowMarks[0].Position = new Vector2(0f, -bob);
        _rowArrowMarks[1].Position = new Vector2(0f, bob);
    }

    /// <summary>One stored arm: the game's teal reward button with the real arm lying on it.</summary>
    /// <param name="landed">The arm itself when it has just flown in from the body; otherwise one is built.</param>
    private Row? BuildRow(WorkshopPart part, ArmVisual? landed = null)
    {
        Vector2 size = new(PanelSize.X - 76f, RowHeight);
        Button button = new() { Size = size, FocusMode = Control.FocusModeEnum.All };
        ClearButtonStyle(button);
        Control face = Framed("reward_screen/reward_item_button.png", size, 0, 0, 0, 0, new Color(0.2f, 0.5f, 0.55f));
        button.AddChild(face);

        ArmVisual? arm = landed ?? MakeArm(part, RowArmScale, moving: false);
        if (arm != null)
        {
            arm.Scale = RowArmScale;
            arm.Showing = true;
        }

        Label name = new() { Text = part.Name, Position = new Vector2(168f, 10f), Size = new Vector2(size.X - 190f, 38f), MouseFilter = Control.MouseFilterEnum.Ignore };
        StyleLabel(name, 28, Cream, TealOutline, 12);
        button.AddChild(name);

        Label role = new()
        {
            Text = $"{_texts.SlotNames[part.Slot]} · {_texts.SlotRoles[part.Slot]}",
            Position = new Vector2(168f, 10f),
            Size = new Vector2(size.X - 190f, 38f),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleLabel(role, 19, RoleColors[part.Slot], TealOutline, 8);
        button.AddChild(role);

        RichTextLabel description = new()
        {
            BbcodeEnabled = true,
            ScrollActive = false,
            Text = part.Description,
            Position = new Vector2(168f, 50f),
            Size = new Vector2(size.X - 190f, 58f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        description.AddThemeFontSizeOverride("normal_font_size", 21);
        description.AddThemeColorOverride("default_color", Cream);
        description.AddThemeColorOverride("font_outline_color", TealOutline);
        description.AddThemeConstantOverride("outline_size", 8);
        description.AddThemeConstantOverride("line_separation", -2);
        button.AddChild(description);

        if (part.IsNew)
        {
            Label badge = new() { Text = _texts.NewBadge, Position = new Vector2(12f, 2f), MouseFilter = Control.MouseFilterEnum.Ignore };
            StyleLabel(badge, 19, Gold, TealOutline, 8);
            button.AddChild(badge);
        }

        HoverGlow(button, face);
        button.Pressed += () => Install(part);
        button.MouseEntered += () => HoverPart(part);
        button.MouseExited += () => HoverPart(null);
        button.FocusEntered += () =>
        {
            HoverPart(part);
            RevealRow(part);
        };
        button.FocusExited += () => HoverPart(null);
        return arm == null ? new Row { Button = button, Arm = PlaceholderArm(part, button) } : new Row { Button = button, Arm = arm };
    }

    private void RefreshCallouts()
    {
        for (int slot = 0; slot < _callouts.Length; slot++)
        {
            WorkshopPart part = State.Installed[slot];
            Callout callout = _callouts[slot];
            callout.PartName.Text = part.Name;
            callout.Description.Text = part.Description;
            callout.Hint.Visible = !part.IsBasic;
            // Basic arms have no detach prompt. Keep space for a wrapped translation.
            float height = part.IsBasic ? 160f : 204f;
            callout.Button.Size = callout.Frame.Size = new Vector2(336f, height);
        }
    }

    // ---- Loose arms ----------------------------------------------------------------------------------------

    private ArmVisual? MakeArm(WorkshopPart part, float scale, bool moving)
    {
        if (AxebotRig.Create(moving) is not { } rig)
        {
            return null;
        }

        rig.ShowOnly(part.Slot);
        rig.SetGraft(part.Slot, part.Graft);
        rig.SetPaint(State.Paint);
        // See-through rather than hidden until it is in place: a hidden rig is never worked out at all.
        rig.Node.Modulate = new Color(1f, 1f, 1f, 0f);
        Node2D holder = new() { Position = new Vector2(-4000f, -4000f) };
        holder.AddChild(rig.Node);
        _fx.AddChild(holder);
        ArmVisual arm = new() { Rig = rig, Holder = holder, Limb = part.Slot, Scale = scale };
        _arms.Add(arm);
        return arm;
    }

    /// <summary>Stands in for an arm when the Spine files are missing, so the row still works.</summary>
    private ArmVisual PlaceholderArm(WorkshopPart part, Button button)
    {
        Node2D holder = new() { Position = new Vector2(84f, RowHeight * 0.5f) };
        button.AddChild(holder);
        return new ArmVisual { Rig = null!, Holder = holder, Limb = part.Slot };
    }

    /// <summary>A loose copy of a docked arm, parked out of sight until that arm is taken off.</summary>
    private ArmVisual? MakeSpare(WorkshopPart part)
    {
        if (MakeArm(part, RigScale, moving: false) is { } arm)
        {
            arm.Showing = false;
            return arm;
        }

        return null;
    }

    /// <summary>Brings a loose arm onto the stage.</summary>
    private static void PutOnStage(ArmVisual arm, Vector2 position, float scale)
    {
        arm.Place = position;
        arm.Scale = scale;
        arm.Showing = true;
    }

    /// <summary>Where a storage row's arm lies, on the stage.</summary>
    private Vector2 RowArmSpot(Button row) => ToStage(row.GetGlobalTransform() * new Vector2(84f, RowHeight * 0.5f));

    /// <summary>The plug end of a loose arm, on the stage.</summary>
    private Vector2 PlugEnd(ArmVisual arm) =>
        arm.Ready ? ToStage(arm.Rig.LimbPosition(arm.Limb)) : arm.Holder.Position;

    /// <summary>Moves each loose arm along its path and works out how strongly it is tied to its shoulder.</summary>
    private void UpdateFlights(float delta)
    {
        float incoming = 0f;
        for (int i = _flights.Count - 1; i >= 0; i--)
        {
            Flight flight = _flights[i];
            if (!flight.Arm.Ready)
            {
                continue;
            }

            flight.Shown?.Invoke();
            flight.Shown = null;
            flight.Age += delta;
            float progress = Mathf.Clamp((flight.Age - flight.Delay) / flight.Seconds, 0f, 1f);

            // Leaving: slow start, then away. Arriving: fast, slowing down into the shoulder.
            float eased = flight.Arriving ? 1f - Mathf.Pow(1f - progress, 3f) : progress * progress * progress;
            Vector2 middle = flight.From.Lerp(flight.To, 0.5f) + flight.Bend;
            flight.Arm.Place = flight.From.Lerp(middle, eased).Lerp(middle.Lerp(flight.To, eased), eased);
            flight.Arm.Scale = Mathf.Lerp(flight.FromScale, flight.ToScale, eased);

            if (progress >= 1f)
            {
                _flights.RemoveAt(i);
                flight.Landed?.Invoke();
                continue;
            }

            Vector2 socket = SocketOnStage(flight.Slot);
            Vector2 plug = PlugEnd(flight.Arm);
            float distance = plug.DistanceTo(socket);
            if (flight.Arriving)
            {
                flight.Strength = Mathf.SmoothStep(ArcRange, ArcFull, distance);
                incoming = Mathf.Max(incoming, flight.Strength);
            }
            else if (!flight.Snapped)
            {
                flight.Strength = 1f - Mathf.SmoothStep(TetherHold, TetherBreak, distance);
                if (flight.Strength <= 0.02f)
                {
                    flight.Snapped = true;
                    flight.Strength = 0f;
                    _bursts.Add(new Burst(socket.Lerp(plug, 0.5f), _time, 0.2f));
                }
            }
        }

        // The closer the new arm, the louder and the faster the crackle.
        if (incoming > 0.1f && _time >= _nextCrackle)
        {
            SoundRequested?.Invoke(WorkshopSound.Crackle, 0.25f + 0.6f * incoming);
            _nextCrackle = _time + Mathf.Lerp(0.2f, 0.08f, incoming);
        }
    }

    /// <summary>Where the middle of the body's own arm is right now, on the stage.</summary>
    private Vector2 BodyArmCenter(int slot) =>
        _rig != null ? ToStage(_rig.Node.GetGlobalTransform() * _rig.LimbCenterLocal(slot)) : FallbackSocket(slot);

    // ---- Every frame ---------------------------------------------------------------------------------------

    private void OnFrame()
    {
        if (!Root.IsVisibleInTree())
        {
            return;
        }

        float delta = (float)Root.GetProcessDeltaTime();
        _time += delta;

        int? previewSlot = !_busy && _hoverPart != null && Tab == WorkshopTab.Parts ? _hoverPart.Slot : null;
        int? revertSlot = !_busy && _hoverPart == null && _hoverSlot is { } hovered && !State.Installed[hovered].IsBasic ? hovered : null;
        for (int slot = 0; slot < _separation.Length; slot++)
        {
            if (_sequenceSeparation[slot] is { } driven)
            {
                _separation[slot] = driven;
            }
            else
            {
                float target = previewSlot == slot
                    ? PreviewSeparation + 0.025f * Mathf.Sin((float)_time * 11f)
                    : revertSlot == slot ? RevertHoverSeparation : 0f;
                _separation[slot] = Mathf.Lerp(_separation[slot], target, 1f - Mathf.Exp(-14f * delta));
            }

            _rig?.SetSeparation(slot, _separation[slot]);
        }

        UpdateFlights(delta);
        PlaceRows(delta);
        foreach (Row row in _rowOf.Values)
        {
            if (!row.ArmTaken && row.Arm.Rig != null)
            {
                // The arms lie on a layer of their own, so they are put away by hand with their rows, and
                // with the rows the list has moved out of the panel's room.
                row.Arm.Place = RowArmSpot(row.Button);
                row.Arm.Showing = Tab == WorkshopTab.Parts && row.Fade > 0.5f;
            }
        }

        foreach (ArmVisual arm in _arms)
        {
            arm.Update();
        }

        _shake = Mathf.MoveToward(_shake, 0f, delta * 70f);
        _rigShift = Mathf.Lerp(_rigShift, Tab == WorkshopTab.Parts ? 0f : Tab == WorkshopTab.Skins ? 240f : PaintShift, 1f - Mathf.Exp(-9f * delta));
        // Leave the top hat clear of the tab strip, keeping the feet anchored.
        _rigHolder.Scale = Vector2.One * (Tab == WorkshopTab.Skins ? 0.835f : 1f);
        _rigHolder.Position = RigFeet + new Vector2(
            _rigShift + Mathf.Sin((float)_time * 97f) * _shake,
            Mathf.Cos((float)_time * 83f) * _shake * 0.5f);

        _dockLabel.Visible = previewSlot != null;
        if (previewSlot is { } docking)
        {
            if (_dockLabelPart != _hoverPart)
            {
                _dockLabelPart = _hoverPart;
                _dockLabel.Text = $"{_texts.DockPending}  ▸  {_hoverPart!.Name}";
            }

            _dockLabel.Position = SocketOnStage(docking) + new Vector2(-_dockLabel.Size.X * 0.5f, -112f);
            _dockLabel.Modulate = new Color(1f, 1f, 1f, 0.7f + 0.3f * Mathf.Sin((float)_time * 13f));
        }

        _bursts.RemoveAll(burst => _time - burst.Start > 0.5);
        _sparks.QueueRedraw();
        _guides.QueueRedraw();
    }

    private void FitStage()
    {
        Vector2 size = Root.Size;
        float scale = Mathf.Min(size.X / StageWidth, size.Y / StageHeight);
        if (scale <= 0f)
        {
            return;
        }

        _stage.Scale = new Vector2(scale, scale);
        _stage.Position = (size - new Vector2(StageWidth, StageHeight) * scale) * 0.5f;
    }

    // ---- Drawing -------------------------------------------------------------------------------------------

    /// <summary>A line from each note to its arm, and the docking marks around a shoulder that is about to
    /// receive an arm.</summary>
    private void DrawGuides()
    {
        for (int slot = 0; slot < _callouts.Length; slot++)
        {
            Button button = _callouts[slot].Button;
            Vector2 start = button.Position + new Vector2(6f, button.Size.Y * 0.42f);
            Vector2 head = _rig != null ? ToStage(_rig.HeadPosition(slot)) : FallbackSocket(slot);
            float separation = _separation[slot];
            float focus = Mathf.Clamp(separation * 4f, 0f, 1f);
            Color ink = new(RoleColors[slot].Lerp(Gold, focus), 0.68f + 0.32f * focus);
            Vector2 bend = start + Vector2.Left * 34f;
            _guides.DrawPolyline([head, bend, start], new Color(Outline, 0.65f), 6f, true);
            _guides.DrawPolyline([head, bend, start], ink, 2.5f, true);
            _guides.DrawCircle(head, 8f, Outline);
            _guides.DrawCircle(head, 5.5f, ink);

            if (separation < 0.04f)
            {
                continue;
            }

            // A broken ring turning around the shoulder, and arrowheads running from the arm back to it.
            Vector2 socket = SocketOnStage(slot);
            float spin = (float)_time * 2.4f;
            const int dashes = 8;
            float radius = 46f + 6f * Mathf.Sin((float)_time * 6f);
            for (int i = 0; i < dashes; i++)
            {
                float from = spin + i * Mathf.Tau / dashes;
                _guides.DrawArc(socket, radius, from, from + Mathf.Tau / dashes * 0.55f, 8, Outline, 8f, true);
                _guides.DrawArc(socket, radius, from, from + Mathf.Tau / dashes * 0.55f, 8, Gold, 4f, true);
            }

            // While arms are in the air the arrows run from the one coming in.
            Flight? arriving = _flights.Find(flight => flight.Slot == slot && flight.Arriving);
            Vector2 limb = arriving != null ? PlugEnd(arriving.Arm) : LimbOnStage(slot);
            Vector2 toSocket = socket - limb;
            float distance = toSocket.Length();
            if (distance < 30f)
            {
                continue;
            }

            Vector2 direction = toSocket / distance;
            Vector2 side = direction.Orthogonal();
            const int arrows = 3;
            for (int i = 0; i < arrows; i++)
            {
                float along = ((float)_time * 1.6f + i / (float)arrows) % 1f;
                Vector2 tip = limb + direction * (distance * along);
                float alpha = Mathf.Sin(along * Mathf.Pi);
                _guides.DrawColoredPolygon(
                    [tip + direction * 17f, tip - direction * 12f + side * 15f, tip - direction * 12f - side * 15f],
                    new Color(Outline, alpha));
                _guides.DrawColoredPolygon(
                    [tip + direction * 12f, tip - direction * 8f + side * 10f, tip - direction * 8f - side * 10f],
                    new Color(Gold, alpha));
            }
        }
    }

    /// <summary>The lightning between a shoulder and whichever arm is near it (its own pulled-out arm, an arm
    /// leaving, an arm coming in), and the flash when an arm docks. Drawn additively, so overlapping strokes
    /// glow.</summary>
    private void DrawSparks()
    {
        int step = (int)(_time * 18.0);
        for (int slot = 0; slot < _separation.Length; slot++)
        {
            Vector2 socket = SocketOnStage(slot);
            bool inFlight = false;
            foreach (Flight flight in _flights)
            {
                if (flight.Slot != slot)
                {
                    continue;
                }

                inFlight = true;
                if (flight.Strength <= 0.02f)
                {
                    continue;
                }

                // A weak tie flickers: each bolt only shows some of the time.
                Vector2 plug = PlugEnd(flight.Arm);
                ulong seed = (ulong)(slot * 977 + step * 7919 + (flight.Arriving ? 53 : 11));
                DrawLightning(socket, plug, flight.Strength, 0.15f + 0.85f * flight.Strength, seed);
                if (flight.Arriving)
                {
                    DrawSocketCrackle(socket, plug, flight.Strength, seed);
                }
            }

            // The body's own arm is hidden while loose arms stand in for it.
            float separation = _separation[slot];
            if (inFlight || separation < 0.04f)
            {
                continue;
            }

            Vector2 limb = LimbOnStage(slot);
            float strength = Mathf.Clamp(separation * 2.2f, 0.35f, 1f);
            ulong bodySeed = (ulong)(slot * 977 + step * 7919);
            DrawLightning(socket, limb, strength, 0.55f + 0.45f * strength, bodySeed);
            DrawSocketCrackle(socket, limb, _sequenceSeparation[slot] != null ? 1f : 0.35f, bodySeed);
        }

        foreach (Burst burst in _bursts)
        {
            float age = (float)(_time - burst.Start) / 0.5f;
            float fade = 1f - age;
            float size = burst.Strength;
            _sparks.DrawCircle(burst.Position, 90f * size * (1f - age * 0.6f), new Color(1f, 0.75f, 0.4f, 0.45f * fade * fade));
            _sparks.DrawCircle(burst.Position, 40f * size * fade, new Color(1f, 1f, 1f, 0.9f * fade));
            _sparks.DrawArc(burst.Position, (40f + 220f * age) * size, 0f, Mathf.Tau, 48, new Color(1f, 0.85f, 0.55f, 0.8f * fade), 5f * fade + 1f, true);
            RandomNumberGenerator rng = Seeded((ulong)(burst.Start * 1000.0) + 3);
            for (int i = 0; i < 12; i++)
            {
                Vector2 direction = Vector2.Right.Rotated(rng.Randf() * Mathf.Tau);
                float reach = rng.RandfRange(80f, 260f) * size;
                _sparks.DrawLine(
                    burst.Position + direction * reach * age * 0.7f,
                    burst.Position + direction * reach * Mathf.Min(1f, age * 0.7f + 0.25f),
                    new Color(1f, 0.9f, 0.6f, 0.9f * fade), 2.5f, true);
            }
        }
    }

    /// <summary>Jagged bolts from a shoulder to an arm's plug end, with sparks and a glow at both ends.</summary>
    private void DrawLightning(Vector2 socket, Vector2 plug, float strength, float chance, ulong seed)
    {
        for (int bolt = 0; bolt < 3; bolt++)
        {
            RandomNumberGenerator rng = Seeded(seed + 1 + (ulong)bolt * 131);
            if (rng.Randf() > chance)
            {
                continue;
            }

            Vector2[] points = Bolt(socket, plug, rng);
            _sparks.DrawPolyline(points, new Color(0.2f, 0.6f, 1f, 0.28f * strength), 12f, true);
            _sparks.DrawPolyline(points, new Color(0.45f, 0.85f, 1f, 0.6f * strength), 5f, true);
            _sparks.DrawPolyline(points, new Color(1f, 1f, 1f, 0.9f * strength), 2f, true);
        }

        RandomNumberGenerator dots = Seeded(seed + 5);
        for (int i = 0; i < 6; i++)
        {
            Vector2 at = (dots.Randf() < 0.5f ? socket : plug) + new Vector2(dots.RandfRange(-34f, 34f), dots.RandfRange(-34f, 34f));
            _sparks.DrawCircle(at, dots.RandfRange(1.5f, 4f), new Color(1f, 0.85f, 0.55f, 0.8f * strength));
        }

        _sparks.DrawCircle(socket, 26f, new Color(0.3f, 0.7f, 1f, 0.16f * strength));
        _sparks.DrawCircle(plug, 20f, new Color(0.3f, 0.7f, 1f, 0.14f * strength));
    }

    /// <summary>Short forks of electricity jumping off the shoulder itself, mostly towards the arm: few and
    /// short when the arm is far, many and long when it is about to dock.</summary>
    private void DrawSocketCrackle(Vector2 socket, Vector2 plug, float strength, ulong seed)
    {
        RandomNumberGenerator rng = Seeded(seed + 9001);
        float toward = (plug - socket).Angle();
        int forks = 1 + Mathf.RoundToInt(6f * strength);
        for (int fork = 0; fork < forks; fork++)
        {
            float angle = toward + rng.RandfRange(-1.5f, 1.5f);
            float length = rng.RandfRange(24f, 40f + 80f * strength);
            Vector2 start = socket + Vector2.Right.Rotated(rng.Randf() * Mathf.Tau) * rng.RandfRange(0f, 16f);
            Vector2 end = start + Vector2.Right.Rotated(angle) * length;
            Vector2 side = (end - start).Orthogonal().Normalized();
            Vector2[] points =
            [
                start,
                start.Lerp(end, 0.35f) + side * rng.RandfRange(-12f, 12f),
                start.Lerp(end, 0.7f) + side * rng.RandfRange(-12f, 12f),
                end
            ];
            _sparks.DrawPolyline(points, new Color(0.45f, 0.85f, 1f, 0.55f * strength), 5f, true);
            _sparks.DrawPolyline(points, new Color(1f, 1f, 1f, 0.6f + 0.4f * strength), 2f, true);
        }

        float pulse = 0.75f + 0.25f * rng.Randf();
        _sparks.DrawCircle(socket, (22f + 30f * strength) * pulse, new Color(0.35f, 0.75f, 1f, 0.22f * strength));
        _sparks.DrawCircle(socket, 9f + 9f * strength, new Color(1f, 1f, 1f, 0.5f * strength));
    }

    /// <summary>The one random generator, restarted from a seed: the same seed draws the same lightning, so a
    /// bolt holds still for a few frames instead of boiling. (Making a new generator per bolt per frame left a
    /// pile of throwaway objects behind.)</summary>
    private RandomNumberGenerator Seeded(ulong seed)
    {
        _random.Seed = seed;
        return _random;
    }

    private static Vector2[] Bolt(Vector2 from, Vector2 to, RandomNumberGenerator rng)
    {
        const int segments = 9;
        Vector2 span = to - from;
        Vector2 side = span.Orthogonal().Normalized();
        float wobble = Mathf.Clamp(span.Length() * 0.22f, 10f, 46f);
        Vector2[] points = new Vector2[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float along = i / (float)segments;
            float taper = Mathf.Sin(along * Mathf.Pi);
            points[i] = from + span * along + side * (rng.RandfRange(-1f, 1f) * wobble * taper);
        }

        return points;
    }

    // ---- Small helpers ------------------------------------------------------------------------------------

    private void AddBurst(int slot, float strength) => _bursts.Add(new Burst(SocketOnStage(slot), _time, strength));

    private Vector2 SocketOnStage(int slot) => _rig != null ? ToStage(_rig.SocketPosition(slot)) : FallbackSocket(slot);

    private Vector2 LimbOnStage(int slot) => _rig != null ? ToStage(_rig.LimbPosition(slot)) : FallbackSocket(slot) + new Vector2(-120f * _separation[slot], 0f);

    private static Vector2 FallbackSocket(int slot) => RigFeet + (slot == AxebotRig.AxeArm ? new Vector2(-170f, -540f) : new Vector2(-40f, -560f));

    private static Vector2 StorageDropPoint() => PanelPosition + new Vector2(120f, PanelSize.Y * 0.5f);

    private Vector2 CenterOnStage(Node2D node) => ToStage(node.GetGlobalTransform().Origin);

    private Vector2 ToStage(Vector2 canvasPoint) => _stage.GetGlobalTransform().AffineInverse() * canvasPoint;

    /// <summary>One of the game's own UI pictures stretched to a size (as a nine-patch when margins are given),
    /// or a flat box of the fallback colour when the picture is not there.</summary>
    internal static Control Framed(string file, Vector2 size, int left, int top, int right, int bottom, Color fallback)
    {
        string path = file.StartsWith("res://") ? file : UiFolder + file;
        if (ResourceLoader.Exists(path) && ResourceLoader.Load(path) is Texture2D texture)
        {
            if (left + top + right + bottom > 0)
            {
                return new NinePatchRect
                {
                    Texture = texture,
                    Size = size,
                    PatchMarginLeft = left,
                    PatchMarginTop = top,
                    PatchMarginRight = right,
                    PatchMarginBottom = bottom,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
            }

            // Expand mode first: until it is set, the picture's own size is the smallest the node will take.
            return new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                Texture = texture,
                Size = size,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
        }

        Panel panel = new() { Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
        StyleBoxFlat box = new() { BgColor = fallback, BorderColor = fallback.Darkened(0.5f) };
        box.SetBorderWidthAll(3);
        box.SetCornerRadiusAll(12);
        panel.AddThemeStyleboxOverride("panel", box);
        return panel;
    }

    internal static void StyleLabel(Label label, int size, Color color, Color outline, int outlineSize)
    {
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", outline);
        label.AddThemeConstantOverride("outline_size", outlineSize);
    }

    /// <summary>The button draws nothing itself; its picture is a child.</summary>
    internal static void ClearButtonStyle(Button button)
    {
        StyleBoxEmpty empty = new();
        foreach (string state in new[] { "normal", "hover", "pressed", "focus", "disabled", "hover_pressed" })
        {
            button.AddThemeStyleboxOverride(state, empty);
        }
    }

    /// <summary>Brightens a button's picture while the pointer or the controller focus is on it, as the game's
    /// own buttons do.</summary>
    internal static void HoverGlow(Button button, Control face)
    {
        void Set(bool on) => face.Modulate = on ? new Color(1.25f, 1.25f, 1.25f) : Colors.White;
        button.MouseEntered += () => Set(true);
        button.MouseExited += () => Set(false);
        button.FocusEntered += () => Set(true);
        button.FocusExited += () => Set(false);
    }
}
