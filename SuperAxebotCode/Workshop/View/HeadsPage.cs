using Godot;

namespace SuperAxebot.SuperAxebotCode.Workshop.View;

/// <summary>
/// The head page of the workshop screen: every head there is, laid out as a paged 3×4 grid of dark tiles with the
/// head's picture and name on each. The head being worn has a gold ring round its tile. Clicking a tile wears it.
/// When more than 12 heads are unlocked, a pager bar at the bottom (and the mouse wheel) flips between pages.
///
/// Like the rest of this folder it is built from ordinary Godot nodes and their signals.
/// </summary>
internal sealed class HeadsPage
{
    private const int Columns = 3;
    private const int RowsPerPage = 4;
    private const int PageSize = Columns * RowsPerPage;
    private const float Gap = 10f;
    private const float SinglePageTileHeight = 138f;
    private const float PagedTileHeight = 126f;
    private const float NameHeight = 32f;
    private const float PagerHeight = 40f;

    private static readonly Color TileDark = new(0f, 0f, 0f, 0.38f);
    private static readonly Color TileLit = new(0.1f, 0.3f, 0.34f, 0.75f);
    private static readonly Color ArrowDisabled = new(WorkshopView.Cream, 0.25f);

    private readonly Func<string> _selected;
    private readonly List<Tile> _tiles = [];
    private readonly Control _pager = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly Button[] _pageArrows = new Button[2];
    private readonly Polygon2D[] _pageArrowMarks = new Polygon2D[2];
    private readonly bool[] _pageArrowLit = new bool[2];
    private readonly Label _pageLabel = new();
    private int _page;

    private int PageCount => Math.Max(1, (_tiles.Count + PageSize - 1) / PageSize);

    private sealed class Tile
    {
        public required WorkshopHead Head;
        public required Button Button;
        public required Control Face;
        public required Control Ring;
        public required Label Name;

        /// <summary>The pointer or the controller focus is on it.</summary>
        public bool Lit;
    }

    public Control Root { get; } = new() { MouseFilter = Control.MouseFilterEnum.Ignore };

    /// <summary>A head was clicked.</summary>
    public event Action<WorkshopHead>? Picked;

    /// <summary>The pointer or the focus moved onto a head, or the page turned.</summary>
    public event Action? Pointed;

    /// <param name="state">Its heads are listed; which one is worn is read from it, never written.</param>
    public HeadsPage(WorkshopState state, Vector2 size, bool skins = false)
    {
        _selected = () => skins ? state.Skin : state.Head;
        List<WorkshopHead> items = skins ? state.Skins : state.Heads;
        Root.Size = size;
        bool paged = items.Count > PageSize;
        float tileHeight = skins && !paged ? 194f : paged ? PagedTileHeight : SinglePageTileHeight;
        Vector2 tileSize = new((size.X - Gap * (Columns - 1)) / Columns, tileHeight);

        for (int i = 0; i < items.Count; i++)
        {
            int slotInPage = i % PageSize;
            Tile tile = Build(items[i], tileSize);
            tile.Button.Position = new Vector2(
                slotInPage % Columns * (tileSize.X + Gap),
                slotInPage / Columns * (tileHeight + Gap));
        }

        BuildPager(size, RowsPerPage * (tileHeight + Gap) + 4f);

        int wornIndex = items.FindIndex(head => head.Id == _selected());
        _page = wornIndex >= 0 ? wornIndex / PageSize : 0;

        Refresh();
    }

    /// <summary>Turns the head list forward or backward by <paramref name="delta"/> pages.</summary>
    public void TurnPage(int delta)
    {
        int next = Math.Clamp(_page + delta, 0, PageCount - 1);
        if (next == _page)
        {
            return;
        }

        _page = next;
        foreach (Tile tile in _tiles)
        {
            tile.Lit = false;
        }

        Pointed?.Invoke();
        Refresh();
    }

    /// <summary>Shows the active page and which head is worn. Call after the choice or page changes.</summary>
    public void Refresh()
    {
        int start = _page * PageSize;
        int end = start + PageSize;
        for (int i = 0; i < _tiles.Count; i++)
        {
            Tile tile = _tiles[i];
            bool shown = i >= start && i < end;
            tile.Button.Visible = shown;
            if (!shown)
            {
                tile.Lit = false;
                continue;
            }

            bool worn = tile.Head.Id == _selected();
            tile.Ring.Visible = worn;
            tile.Face.Modulate = tile.Lit || worn ? TileLit : TileDark;
            tile.Name.AddThemeColorOverride("font_color", tile.Lit || worn ? WorkshopView.Gold : WorkshopView.Cream);
        }

        bool paged = PageCount > 1;
        _pager.Visible = paged;
        if (!paged)
        {
            return;
        }

        _pageLabel.Text = $"{_page + 1} / {PageCount}";
        bool[] enabled = [_page > 0, _page < PageCount - 1];
        for (int side = 0; side < 2; side++)
        {
            _pageArrows[side].Disabled = !enabled[side];
            _pageArrows[side].MouseFilter = enabled[side] ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
            if (!enabled[side])
            {
                _pageArrowLit[side] = false;
            }

            _pageArrowMarks[side].Color = !enabled[side]
                ? ArrowDisabled
                : _pageArrowLit[side] ? WorkshopView.Gold : WorkshopView.Cream;
        }
    }

    private void BuildPager(Vector2 areaSize, float y)
    {
        _pager.Position = new Vector2(0f, y);
        _pager.Size = new Vector2(areaSize.X, PagerHeight);
        Root.AddChild(_pager);

        float centerX = areaSize.X * 0.5f;
        const float labelWidth = 96f;
        const float arrowWidth = 88f;

        _pageLabel.Position = new Vector2(centerX - labelWidth * 0.5f, 0f);
        _pageLabel.Size = new Vector2(labelWidth, PagerHeight);
        _pageLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _pageLabel.VerticalAlignment = VerticalAlignment.Center;
        _pageLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
        WorkshopView.StyleLabel(_pageLabel, 24, WorkshopView.Cream, WorkshopView.TealOutline, 8);
        _pager.AddChild(_pageLabel);

        for (int side = 0; side < 2; side++)
        {
            int dir = side == 0 ? -1 : 1;
            int idx = side;
            Button button = new()
            {
                Position = new Vector2(side == 0 ? centerX - labelWidth * 0.5f - arrowWidth : centerX + labelWidth * 0.5f, 0f),
                Size = new Vector2(arrowWidth, PagerHeight),
                FocusMode = Control.FocusModeEnum.All
            };
            WorkshopView.ClearButtonStyle(button);

            float tipX = side == 0 ? 34f : 54f;
            float baseX = side == 0 ? 56f : 32f;
            Polygon2D mark = new()
            {
                Polygon = [new Vector2(baseX, 8f), new Vector2(tipX, PagerHeight * 0.5f), new Vector2(baseX, PagerHeight - 8f)],
                Color = WorkshopView.Cream
            };
            button.AddChild(mark);

            void LightArrow(bool lit)
            {
                if (lit && !_pageArrowLit[idx] && !button.Disabled)
                {
                    Pointed?.Invoke();
                }

                _pageArrowLit[idx] = lit;
                Refresh();
            }

            button.MouseEntered += () => LightArrow(true);
            button.MouseExited += () => LightArrow(button.HasFocus());
            button.FocusEntered += () => LightArrow(true);
            button.FocusExited += () => LightArrow(false);
            button.Pressed += () => TurnPage(dir);

            _pager.AddChild(button);
            _pageArrows[side] = button;
            _pageArrowMarks[side] = mark;
        }
    }

    private Tile Build(WorkshopHead head, Vector2 size)
    {
        Button button = new() { Size = size, FocusMode = Control.FocusModeEnum.All };
        WorkshopView.ClearButtonStyle(button);

        // The game's small rounded patch, darkened: a hollow in the stone slab.
        Control face = WorkshopView.Framed("tiny_nine_patch.png", size, 16, 16, 16, 16, Colors.White);
        button.AddChild(face);

        if ((head.Icon ?? head.Card) is { } picture)
        {
            button.AddChild(new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Texture = picture, SelfModulate = head.Locked ? new Color(0.14f, 0.14f, 0.14f) : Colors.White,
                Position = new Vector2(12f, 8f),
                Size = new Vector2(size.X - 24f, size.Y - NameHeight - 10f),
                MouseFilter = Control.MouseFilterEnum.Ignore
            });
        }

        Label name = new()
        {
            Text = head.Name,
            Position = new Vector2(0f, size.Y - NameHeight),
            Size = new Vector2(size.X, NameHeight - 4f),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        WorkshopView.StyleLabel(name, 20, WorkshopView.Cream, WorkshopView.TealOutline, 8);
        button.AddChild(name);

        Panel ring = new() { Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
        StyleBoxFlat line = new() { DrawCenter = false, BorderColor = WorkshopView.Gold };
        line.SetBorderWidthAll(3);
        line.SetCornerRadiusAll(14);
        ring.AddThemeStyleboxOverride("panel", line);
        button.AddChild(ring);

        Tile tile = new() { Head = head, Button = button, Face = face, Ring = ring, Name = name };
        void Light(bool lit)
        {
            if (lit && !tile.Lit)
            {
                Pointed?.Invoke();
            }

            tile.Lit = lit;
            Refresh();
        }

        button.MouseEntered += () => Light(true);
        button.MouseExited += () => Light(button.HasFocus());
        button.FocusEntered += () => Light(true);
        button.FocusExited += () => Light(false);
        if (head.Locked)
        {
            button.Disabled = true;
            button.FocusMode = Control.FocusModeEnum.None;
            button.Modulate = new Color(0.62f, 0.62f, 0.62f, 0.8f);
        }
        else button.Pressed += () => Picked?.Invoke(head);
        Root.AddChild(button);
        _tiles.Add(tile);
        return tile;
    }
}
