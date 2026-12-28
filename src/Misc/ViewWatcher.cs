using System;
using Godot;

namespace WolfUI;

/// <summary>
/// Waits until its parent is first scrolled into view, to only load the pictures that are needed.
/// </summary>
public partial class ViewWatcher : Node
{
    private readonly Control _page;
    private readonly Action _onEntered;

    /// <param name="page">The parent is in view once it is partly inside this page.</param>
    /// <param name="onEntered">Called once.</param>
    public ViewWatcher(Control page, Action onEntered)
    {
        _page = page;
        _onEntered = onEntered;
    }

    public override void _Process(double delta)
    {
        if (!GetParent<Control>().GetGlobalRect().Intersects(_page.GetGlobalRect())) return;
        SetProcess(false);
        QueueFree();
        _onEntered();
    }
}
