using Godot;

namespace WolfUI;

public static class ControlExtensions
{
    private const int LiftedZIndex = 1; // Above the dimmed screen, but below the menu.

    /// <summary>Sets what up and down select. The highlight stays on the control where there is nothing.</summary>
    public static void SetVerticalNeighbors(this Control control, Control? top = null, Control? bottom = null)
    {
        control.FocusNeighborTop = (top ?? control).GetPath();
        control.FocusNeighborBottom = (bottom ?? control).GetPath();
    }

    /// <summary>Sets what left and right select. The highlight stays on the control where there is nothing.</summary>
    public static void SetHorizontalNeighbors(this Control control, Control? left = null, Control? right = null)
    {
        control.FocusNeighborLeft = (left ?? control).GetPath();
        control.FocusNeighborRight = (right ?? control).GetPath();
    }

    /// <summary>Shows a control above the screen that a menu dims, at the given place on the screen.</summary>
    public static void Lift(this Control control, Vector2 globalPosition)
    {
        control.TopLevel = true;
        control.ZIndex = LiftedZIndex;
        control.GlobalPosition = globalPosition;
    }

    /// <summary>Undoes <see cref="Lift"/>. The caller puts the control back in its place.</summary>
    public static void Lower(this Control control)
    {
        control.TopLevel = false;
        control.ZIndex = 0;
    }
}
