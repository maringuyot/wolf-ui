using System.Collections.Generic;
using Godot;

namespace WolfUI;

/// <summary>
/// Keeps moving the highlight while a direction is held on a controller. Godot only does this for keyboards.
/// </summary>
public partial class ControllerRepeat : Node
{
    private const double Delay = 0.4;
    private const double Interval = 0.08;

    private static readonly StringName[] Directions = ["ui_left", "ui_right", "ui_up", "ui_down"];

    private readonly HashSet<StringName> _pressed = [];
    private StringName? _held; // The last direction pressed.
    private double _timeLeft;

    public override void _Input(InputEvent @event)
    {
        if (@event is not (InputEventJoypadButton or InputEventJoypadMotion)) return;

        foreach (var direction in Directions)
        {
            if (!@event.IsAction(direction)) continue;
            if (!@event.IsActionPressed(direction))
                Release(direction);
            else if (_pressed.Add(direction)) // A stick keeps sending events while it is held.
            {
                _held = direction;
                _timeLeft = Delay;
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_held is null) return;
        if (!Input.IsActionPressed(_held)) // The controller was disconnected.
        {
            Release(_held);
            return;
        }

        _timeLeft -= delta;
        if (_timeLeft > 0) return;
        _timeLeft += Interval;
        GetViewport().PushInput(new InputEventAction { Action = _held, Pressed = true });
    }

    private void Release(StringName direction)
    {
        _pressed.Remove(direction);
        if (_held == direction)
            _held = null;
    }
}
