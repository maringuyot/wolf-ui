using Godot;

namespace WolfUI;

/// <summary>What the layout of several pages has in common.</summary>
public static class PageLayout
{
    /// <summary>How long scrolling to another item takes, in seconds.</summary>
    public const double ScrollDuration = 0.3;

    /// <summary>The space left free at both sides of the screen, which scenes get from the same theme type.</summary>
    public static int GetSideMargin(this Control control) => control.GetThemeConstant("margin_left", "PageMargins");
}
