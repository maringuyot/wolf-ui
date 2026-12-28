using System;
using Godot;

namespace WolfUI;

/// <summary>
/// Keeps track of a page that loads its content, which can start again before the previous time has finished.
/// Shows placeholders when it takes long enough to notice.
/// </summary>
public sealed class PageLoader(Node page, Action showPlaceholders)
{
    private const double PlaceholderDelay = 0.3;

    private int _lastLoad;

    public bool IsLoading { get; private set; }

    /// <returns>A number to recognize this time by.</returns>
    public int Start()
    {
        IsLoading = true;
        ShowPlaceholdersLater(++_lastLoad);
        return _lastLoad;
    }

    /// <returns>False when the page started loading again meanwhile. What was loaded is then out of date.</returns>
    public bool Finish(int load)
    {
        if (!IsLast(load)) return false;
        IsLoading = false;
        return true;
    }

    public bool IsLast(int load) => load == _lastLoad;

    private async void ShowPlaceholdersLater(int load)
    {
        var timer = page.GetTree().CreateTimer(PlaceholderDelay);
        await page.ToSignal(timer, SceneTreeTimer.SignalName.Timeout);
        if (IsLoading && IsLast(load))
            showPlaceholders();
    }
}
