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
    public const int SidePadding = 96;
    public const int VerticalPadding = 14;
    private const double ScrollDuration = 0.2;

    [Export] public bool CenterItems { get; set; }
    [Export] public int FadeWidth { get; set; } = 130;

    /// <summary>Raised when items are added, removed or selected.</summary>
    public event Action? Changed;

    private Control? _lastItem;
    private Tween? _tween;
    private int _scrollTarget;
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
    public float AvailableWidth => Size.X - 2 * SidePadding;

    public override void _Ready()
    {
        Items.Alignment = CenterItems ? BoxContainer.AlignmentMode.Center : BoxContainer.AlignmentMode.Begin;
        LeftFade.OffsetRight = FadeWidth;
        RightFade.OffsetLeft = -FadeWidth;

        if (Engine.IsEditorHint()) return;

        var bar = Scroller.GetHScrollBar();
        bar.Changed += UpdateArrows;
        bar.ValueChanged += _ => UpdateArrows();

        LeftArrow.Pressed += () => ScrollByPage(-1);
        RightArrow.Pressed += () => ScrollByPage(1);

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
            arrow.OffsetTop = y - 36;
            arrow.OffsetBottom = y + 36;
        }
    }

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
        LeftArrow.Visible = LeftFade.Visible = Scroller.ScrollHorizontal > 0;
        RightArrow.Visible = RightFade.Visible = Scroller.ScrollHorizontal < MaxScroll;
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
            UpdateNeighbors();
            Changed?.Invoke();
        }).CallDeferred();
    }

    private void UpdateNeighbors()
    {
        var targets = RowItems.OfType<IRowItem>().Select(i => i.FocusTarget).ToList();
        for (var i = 0; i < targets.Count; i++)
        {
            targets[i].FocusNeighborLeft = targets[Math.Max(i - 1, 0)].GetPath();
            targets[i].FocusNeighborRight = targets[Math.Min(i + 1, targets.Count - 1)].GetPath();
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
        var scroll = _tween?.IsRunning() == true ? _scrollTarget : Scroller.ScrollHorizontal;
        var left = Items.Position.X + item.Position.X;
        var right = left + item.Size.X;

        if (left - FadeWidth < scroll)
            ScrollTo(left - FadeWidth);
        else if (right + FadeWidth > scroll + Scroller.Size.X)
            ScrollTo(right + FadeWidth - Scroller.Size.X);
    }

    private void ScrollByPage(int direction)
    {
        var scroll = _tween?.IsRunning() == true ? _scrollTarget : Scroller.ScrollHorizontal;
        ScrollTo(scroll + direction * (Scroller.Size.X - 2 * FadeWidth));
    }

    private void ScrollTo(float position)
    {
        _scrollTarget = Math.Clamp((int)position, 0, MaxScroll);
        _tween?.Kill();
        if (_scrollTarget == Scroller.ScrollHorizontal) return;

        _tween = CreateTween();
        _tween.TweenProperty(Scroller, "scroll_horizontal", _scrollTarget, ScrollDuration)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }
}
