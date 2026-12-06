using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Workshop;

/// <summary>
/// The workshop screen as the game's overlay stack wants it: a node that fades in over the room, hides while
/// the map is open and goes away when closed. Everything visible is built by <see cref="WorkshopView"/>.
/// </summary>
public partial class NWorkshopScreen : Control, IOverlayScreen
{
    private readonly TaskCompletionSource _closed = new();
    private Tween? _fade;

    public WorkshopView View { get; private set; } = null!;

    /// <summary>Completes when the player presses Done (or the screen is torn down some other way).</summary>
    public Task Closed => _closed.Task;

    public NetScreenType ScreenType => NetScreenType.CardSelection;

    public bool UseSharedBackstop => true;

    public Control? DefaultFocusedControl => View.DoneButton;

    public static NWorkshopScreen Create(WorkshopView view)
    {
        NWorkshopScreen screen = new() { View = view };
        screen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        screen.AddChild(view.Root);
        view.DonePressed += () => screen._closed.TrySetResult();
        screen.TreeExiting += () => screen._closed.TrySetResult();
        return screen;
    }

    public void AfterOverlayOpened()
    {
        Modulate = Colors.Transparent;
        _fade?.Kill();
        _fade = CreateTween();
        _fade.TweenProperty(this, "modulate:a", 1f, 0.2);
    }

    public void AfterOverlayClosed()
    {
        _fade?.Kill();
        this.QueueFreeSafely();
    }

    public void AfterOverlayShown() => Visible = true;

    public void AfterOverlayHidden() => Visible = false;
}
