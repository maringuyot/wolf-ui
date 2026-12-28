using Godot;

namespace WolfUI;

/// <summary>A button hint that can be clicked, which does the same as pressing its button.</summary>
[GlobalClass]
public partial class ClickableHint : HBoxContainer
{
    private const int ClickPadding = 18;
    private const int ClickHeight = 56;

    private static readonly StringName Style = "ClickableHint";
    private static readonly Color HoverBrightness = new(1.35f, 1.35f, 1.35f);

    [Export] private StringName _action = "ui_cancel";

    private bool _isClickable;
    private Vector2? _mousePosition; // Null while a controller or keyboard is used.

    private Rect2 ClickArea => new(-ClickPadding, (Size.Y - ClickHeight) / 2, Size.X + 2 * ClickPadding, ClickHeight);

    private bool IsHovered => _mousePosition is { } position && IsVisibleInTree() && ClickArea.HasPoint(position - GlobalPosition);

    // Not in _GuiInput, because an open menu covers the hints.
    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouse mouse)
            _mousePosition = mouse.Position;
        else if (@event.IsPressed())
            _mousePosition = null;

        if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } || !IsHovered)
            return;

        Input.ActionPress(_action);
        Input.ActionRelease(_action);
        GetViewport().SetInputAsHandled();
    }

    // The hint looks like a button while a mouse is used, because only then it is one.
    public override void _Process(double delta)
    {
        Modulate = IsHovered ? HoverBrightness : Colors.White;
        if (_isClickable == _mousePosition is not null) return;
        _isClickable = !_isClickable;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_isClickable)
            DrawStyleBox(GetThemeStylebox("normal", Style), ClickArea);
    }
}
