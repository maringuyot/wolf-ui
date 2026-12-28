using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

/// <summary>An item of a <see cref="ScrollRow"/>.</summary>
public interface IRowItem
{
    /// <summary>The control that takes the focus when the item is selected.</summary>
    Control FocusTarget { get; }
}

/// <summary>
/// A single row of items that scrolls sideways, with fades and arrows on the sides that hide more items.
/// The selected item is kept clear of the fades.
/// </summary>
[Tool, SceneAutoConfigure(GenerateNewMethod = false)]
public partial class ScrollRow : MarginContainer
{
    public const int VerticalPadding = 14; // Room for the highlight around the items.

    // Godot scrolls by a part of the width, which is far too fast for a row as wide as the screen.
    private const float WheelStep = 100;
    private const float TrackpadSpeed = 20; // About as fast as the fingers, because Godot 4.4 sends each movement twice.

    private static readonly StringName[] Directions = ["ui_left", "ui_right", "ui_up", "ui_down"];

    [Export] public bool CenterItems { get; set; }
    [Export] public int FadeWidth { get; set; } = 130;

    /// <summary>Raised when items are added, removed or selected.</summary>
    public event Action? Changed;

    private Control? _lastItem;
    private Tween? _tween;
    private int _scrollTarget;
    private float _scrollRest; // Less than a pixel, from slow movements.
    private bool _changePending;

    public IEnumerable<Control> RowItems => Items.GetChildren().OfType<Control>().Where(c => !c.IsQueuedForDeletion());

    /// <summary>What to focus when entering the row: the item selected last, or else the first one.</summary>
    public Control? FocusTarget
    {
        get
        {
            var item = RowItems.Contains(_lastItem) ? _lastItem : RowItems.FirstOrDefault();
            return (item as IRowItem)?.FocusTarget;
        }
    }

    /// <summary>The width available to items without scrolling.</summary>
    public float AvailableWidth => Size.X - 2 * PageLayout.SideMargin;

    public override void _Ready()
    {
        Items.Alignment = CenterItems ? BoxContainer.AlignmentMode.Center : BoxContainer.AlignmentMode.Begin;
        Padding.AddThemeConstantOverride("margin_left", PageLayout.SideMargin);
        Padding.AddThemeConstantOverride("margin_right", PageLayout.SideMargin);
        Padding.AddThemeConstantOverride("margin_top", VerticalPadding);
        Padding.AddThemeConstantOverride("margin_bottom", VerticalPadding);
        LeftFade.OffsetRight = FadeWidth;
        RightFade.OffsetLeft = -FadeWidth;

        if (Engine.IsEditorHint()) return;

        var bar = Scroller.GetHScrollBar();
        bar.Changed += UpdateArrows;
        bar.ValueChanged += _ => UpdateArrows();

        Scroller.GuiInput += OnScrollInput;
        LeftArrow.Pressed += () => ScrollByPage(-1);
        RightArrow.Pressed += () => ScrollByPage(1);
        LeftArrow.GuiInput += @event => LeaveArrow(LeftArrow, @event);
        RightArrow.GuiInput += @event => LeaveArrow(RightArrow, @event);

        Items.ChildOrderChanged += QueueChanged;
        GetViewport().GuiFocusChanged += OnFocusChanged;
    }

    public override void _ExitTree()
    {
        if (!Engine.IsEditorHint())
            GetViewport().GuiFocusChanged -= OnFocusChanged;
    }

    public void Clear()
    {
        foreach (var item in Items.GetChildren())
        {
            Items.RemoveChild(item);
            item.QueueFree();
        }
        _tween?.Kill();
        Scroller.ScrollHorizontal = 0;
    }

    public void SetSeparation(int separation) => Items.AddThemeConstantOverride("separation", separation);

    /// <summary>Centers the arrows on the given height, measured from the top of the row.</summary>
    public void SetArrowCenter(float y)
    {
        foreach (var arrow in new[] { LeftArrow, RightArrow })
        {
            var height = arrow.Size.Y;
            arrow.OffsetTop = y - height / 2;
            arrow.OffsetBottom = y + height / 2;
        }
    }

    // Where the row is, or is moving to.
    private int CurrentTarget => _tween?.IsRunning() == true ? _scrollTarget : Scroller.ScrollHorizontal;

    private int MaxScroll
    {
        get
        {
            var bar = Scroller.GetHScrollBar();
            return Math.Max(0, (int)(bar.MaxValue - bar.Page));
        }
    }

    private void UpdateArrows()
    {
        ShowArrow(LeftArrow, LeftFade, Scroller.ScrollHorizontal > 0);
        ShowArrow(RightArrow, RightFade, Scroller.ScrollHorizontal < MaxScroll);
    }

    private void ShowArrow(Button arrow, Control fade, bool isVisible)
    {
        if (!isVisible && arrow.HasFocus())
            FocusItemBeside(arrow);
        arrow.Visible = fade.Visible = isVisible;
    }

    // Only the mouse can select an arrow. Any direction then goes back to the items.
    private void LeaveArrow(Button arrow, InputEvent @event)
    {
        if (!Directions.Any(d => @event.IsActionPressed(d, true))) return;
        FocusItemBeside(arrow);
        arrow.AcceptEvent();
    }

    private void FocusItemBeside(Button arrow)
    {
        var inView = RowItems.Where(i => Scroller.GetGlobalRect().Encloses(i.GetGlobalRect())).ToList();
        var item = arrow == LeftArrow ? inView.FirstOrDefault() : inView.LastOrDefault();
        (item as IRowItem)?.FocusTarget.GrabFocus();
    }

    // Several items are often added or removed at once, so update once at the end of the frame.
    private void QueueChanged()
    {
        if (_changePending || !IsInsideTree()) return;
        _changePending = true;
        Callable.From(() =>
        {
            _changePending = false;
            if (!IsInsideTree()) return;
            // Godot only does this when the width that is needed changed, not when it was larger for a moment.
            Items.GetParent<Container>().QueueSort();
            UpdateNeighbors();
            Changed?.Invoke();
        }).CallDeferred();
    }

    private void UpdateNeighbors()
    {
        var targets = RowItems.OfType<IRowItem>().Select(i => i.FocusTarget).ToList();
        for (var i = 0; i < targets.Count; i++)
        {
            targets[i].SetHorizontalNeighbors(targets.ElementAtOrDefault(i - 1), targets.ElementAtOrDefault(i + 1));
        }
    }

    private void OnFocusChanged(Control control)
    {
        var item = RowItems.FirstOrDefault(i => i == control || i.IsAncestorOf(control));
        if (item is null) return;

        _lastItem = item;
        Changed?.Invoke();

        // Scrolling would move the item away from under the mouse.
        if (!HoverFocus.IsMovingFocus)
            EnsureVisible(item);
    }

    private void EnsureVisible(Control item)
    {
        var scroll = CurrentTarget;
        var left = Items.Position.X + item.Position.X;
        var right = left + item.Size.X;

        if (left - FadeWidth < scroll)
            ScrollTo(left - FadeWidth);
        else if (right + FadeWidth > scroll + Scroller.Size.X)
            ScrollTo(right + FadeWidth - Scroller.Size.X);
    }

    private void OnScrollInput(InputEvent @event)
    {
        var distance = @event switch
        {
            InputEventPanGesture pan => pan.Delta.X * TrackpadSpeed,
            InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown or MouseButton.WheelRight } wheel => wheel.Factor * WheelStep,
            InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelLeft } wheel => -wheel.Factor * WheelStep,
            _ => 0
        };
        if (distance == 0) return;

        Scroller.AcceptEvent();
        _scrollRest += distance;
        var pixels = (int)_scrollRest;
        _scrollRest -= pixels;

        // A wheel moves in steps, which are smoothed. A trackpad is smooth already.
        if (@event is InputEventMouseButton)
        {
            ScrollTo(CurrentTarget + pixels);
            return;
        }
        _tween?.Kill();
        Scroller.ScrollHorizontal += pixels;
    }

    private void ScrollByPage(int direction)
    {
        ScrollTo(CurrentTarget + direction * (Scroller.Size.X - 2 * FadeWidth));
    }

    private void ScrollTo(float position)
    {
        _scrollTarget = Math.Clamp((int)position, 0, MaxScroll);
        _tween?.Kill();
        if (_scrollTarget == Scroller.ScrollHorizontal) return;

        _tween = CreateTween();
        _tween.TweenProperty(Scroller, "scroll_horizontal", _scrollTarget, PageLayout.ScrollDuration)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }
}
