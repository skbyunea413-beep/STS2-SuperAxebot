using Godot;

namespace SuperAxebot.SuperAxebotCode.Workshop.View;

/// <summary>
/// The head page of the workshop screen: every head there is, laid out as a grid of dark tiles with the head's
/// picture and name on each. The head being worn has a gold ring round its tile. Clicking a tile wears it.
///
/// Like the rest of this folder it is built from ordinary Godot nodes and their signals.
/// </summary>
internal sealed class HeadsPage
{
    private const int Columns = 3;
    private const float Gap = 10f;
    private const float TileHeight = 138f;
    private const float NameHeight = 34f;

    private static readonly Color TileDark = new(0f, 0f, 0f, 0.38f);
    private static readonly Color TileLit = new(0.1f, 0.3f, 0.34f, 0.75f);

    private readonly WorkshopState _state;
    private readonly List<Tile> _tiles = [];

    private sealed class Tile
    {
        public required WorkshopHead Head;
        public required Control Face;
        public required Control Ring;
        public required Label Name;

        /// <summary>The pointer or the controller focus is on it.</summary>
        public bool Lit;
    }

    public Control Root { get; } = new() { MouseFilter = Control.MouseFilterEnum.Ignore };

    /// <summary>A head was clicked.</summary>
    public event Action<WorkshopHead>? Picked;

    /// <summary>The pointer or the focus moved onto a head.</summary>
    public event Action? Pointed;

    /// <param name="state">Its heads are listed; which one is worn is read from it, never written.</param>
    public HeadsPage(WorkshopState state, Vector2 size)
    {
        _state = state;
        Root.Size = size;
        Vector2 tileSize = new((size.X - Gap * (Columns - 1)) / Columns, TileHeight);
        for (int i = 0; i < state.Heads.Count; i++)
        {
            Tile tile = Build(state.Heads[i], tileSize);
            ((Control)tile.Face.GetParent()).Position = new Vector2(i % Columns * (tileSize.X + Gap), i / Columns * (TileHeight + Gap));
        }

        Refresh();
    }

    /// <summary>Shows which head is worn. Call after the choice changes.</summary>
    public void Refresh()
    {
        foreach (Tile tile in _tiles)
        {
            bool worn = tile.Head.Id == _state.Head;
            tile.Ring.Visible = worn;
            tile.Face.Modulate = tile.Lit || worn ? TileLit : TileDark;
            tile.Name.AddThemeColorOverride("font_color", tile.Lit || worn ? WorkshopView.Gold : WorkshopView.Cream);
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
                Texture = picture,
                Position = new Vector2(12f, 8f),
                Size = new Vector2(size.X - 24f, size.Y - NameHeight - 10f),
                MouseFilter = Control.MouseFilterEnum.Ignore
            });
        }

        Label name = new()
        {
            Text = head.Name,
            Position = new Vector2(0f, size.Y - NameHeight),
            Size = new Vector2(size.X, NameHeight - 6f),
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

        Tile tile = new() { Head = head, Face = face, Ring = ring, Name = name };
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
        button.Pressed += () => Picked?.Invoke(head);
        Root.AddChild(button);
        _tiles.Add(tile);
        return tile;
    }
}
