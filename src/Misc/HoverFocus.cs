using Godot;

namespace WolfUI;

/// <summary>
/// Moves the focus to the control under the mouse, so mouse, keyboard and controller share a single highlight.
/// Only reacts when the mouse moves: a resting mouse never takes the focus away from the controller.
/// </summary>
public partial class HoverFocus : Node
{
    /// <summary>While the focus is inside a control of this group, the mouse can't move it out by hovering.</summary>
    public static readonly StringName MenuGroup = "menu";

    private static readonly StringName[] HoverColors = ["font_hover_color", "icon_hover_color"];
    private static readonly StringName[] FocusColors = ["font_focus_color", "icon_focus_color"];

    /// <summary>True while the mouse, rather than a key or button, is moving the focus.</summary>
    public static bool IsMovingFocus { get; private set; }

    private bool _mouseMoved;
    private Button? _focusedButton;

    public override void _Ready()
    {
        Main.Singleton.GetViewport().GuiFocusChanged += OnFocusChanged;
        Main.Singleton.TopLayer.GuiFocusChanged += OnFocusChanged;
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion && motion.Relative != Vector2.Zero)
            _mouseMoved = true;
    }

    public override void _Process(double delta)
    {
        if (!_mouseMoved) return;
        _mouseMoved = false;

        var topLayer = Main.Singleton.TopLayer;
        var viewport = topLayer.GetParent<Control>().Visible ? topLayer : Main.Singleton.GetViewport();

        var target = viewport.GuiGetHoveredControl();
        while (target is not null && target.FocusMode != Control.FocusModeEnum.All)
            target = target.GetParentOrNull<Control>();

        if (target is null || target.HasFocus()) return;
        if (GetMenu(viewport.GuiGetFocusOwner()) is { } menu && !menu.IsAncestorOf(target)) return;

        GrabFocusWithoutScrolling(target);
    }

    private static Node? GetMenu(Node? node)
    {
        while (node is not null && !node.IsInGroup(MenuGroup))
            node = node.GetParent();
        return node;
    }

    // Scrolling here would move the content away from under the mouse.
    private static void GrabFocusWithoutScrolling(Control target)
    {
        Node? node = target;
        while (node is not null and not ScrollContainer)
            node = node.GetParent();

        var scroll = node as ScrollContainer;
        var (horizontal, vertical) = (scroll?.ScrollHorizontal ?? 0, scroll?.ScrollVertical ?? 0);

        IsMovingFocus = true;
        target.GrabFocus();
        IsMovingFocus = false;

        if (scroll is null) return;
        scroll.ScrollHorizontal = horizontal;
        scroll.ScrollVertical = vertical;
    }

    // Godot prefers the hover colors over the focus colors, which would be unreadable on the highlight.
    private void OnFocusChanged(Control control)
    {
        if (IsInstanceValid(_focusedButton))
            foreach (var color in HoverColors)
                _focusedButton!.RemoveThemeColorOverride(color);

        _focusedButton = control as Button;
        if (_focusedButton is null) return;

        for (var i = 0; i < HoverColors.Length; i++)
            _focusedButton.AddThemeColorOverride(HoverColors[i], _focusedButton.GetThemeColor(FocusColors[i]));
    }
}
