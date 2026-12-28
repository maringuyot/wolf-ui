using Godot;
using System;
using System.Collections.Generic;
using WolfUI;

public class ControlCounter
{
    public required int counter;
    public required Control control;
}

public partial class InputActions : HBoxContainer
{
    [Export] private Control _cancelContainer = null!;
    
    private static Dictionary<string, ControlCounter> _checkCounter =  new Dictionary<string, ControlCounter>();
    private static InputActions _singleton = null!;

    private static readonly StringName ClickableStyle = "ClickableHint";
    private static readonly Color HoverBrightness = new(1.35f, 1.35f, 1.35f);
    private const int ClickPadding = 18;
    private const int ClickHeight = 56;

    private bool _isClickable;
    private Vector2? _mousePosition; // Null while a controller or keyboard is used.
    
    public override void _Ready()
    {
        _singleton ??= this;
        _checkCounter["ui_cancel"] = new ControlCounter()
        {
            counter = 0,
            control = _cancelContainer,
        };
        _cancelContainer.Draw += DrawClickArea;
    }

    // Clicking the cancel hint does the same as its button. Handled here because an open menu covers the hints.
    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouse mouse)
            _mousePosition = mouse.Position;
        else if (@event.IsPressed())
            _mousePosition = null;

        if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } || !IsCancelHovered())
            return;

        Input.ActionPress("ui_cancel");
        Input.ActionRelease("ui_cancel");
        GetViewport().SetInputAsHandled();
    }

    private bool IsCancelHovered()
    {
        return _mousePosition is { } position && _cancelContainer.IsVisibleInTree()
            && ClickArea.HasPoint(position - _cancelContainer.GlobalPosition);
    }

    // Relative to the hint.
    private Rect2 ClickArea => new(
        -ClickPadding,
        (_cancelContainer.Size.Y - ClickHeight) / 2,
        _cancelContainer.Size.X + 2 * ClickPadding,
        ClickHeight);

    // Drawn by the hint itself, so it always moves along with it.
    private void DrawClickArea()
    {
        if (_isClickable)
            _cancelContainer.DrawStyleBox(GetThemeStylebox("normal", ClickableStyle), ClickArea);
    }

    // The hint looks like a button while a mouse is used, because only then it is one.
    private void UpdateClickable()
    {
        _cancelContainer.Modulate = IsCancelHovered() ? HoverBrightness : Colors.White;
        if (_isClickable == _mousePosition is not null) return;
        _isClickable = !_isClickable;
        _cancelContainer.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        foreach (var kv in _checkCounter)
        {
            kv.Value.counter--;
            if (kv.Value.counter == 0)
            {
                kv.Value.control.Hide();
            }
        }
        UpdateClickable();
    }   

    public static bool IsActionJustPressed(string action)
    {
        _checkCounter[action].counter = 2;
        _checkCounter[action].control.Visible = true;
        return Input.IsActionJustPressed(action);
    }
}
