namespace WolfUI;

/// <summary>
/// Sizes that several pages share, at the design size of 1920x1080. The scenes of the header and footer repeat the margin.
/// </summary>
public static class PageLayout
{
    /// <summary>The space left free at both sides of the screen.</summary>
    public const int SideMargin = 96;

    /// <summary>How long scrolling to another item takes, in seconds.</summary>
    public const double ScrollDuration = 0.3;
}
