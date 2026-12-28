using Godot;

namespace WolfUI;

/// <summary>A pulsing shape that stands in for a profile or an app while the list is loading.</summary>
public partial class Placeholder : Control
{
    /// <summary>Lists that load faster than this don't show placeholders, in seconds.</summary>
    public const double Delay = 0.3;

    private const double PulseDuration = 0.8;

    // Different widths, so that they look like names.
    private static readonly int[] ProfileNameWidths = [110, 96, 124];
    private static readonly int[] AppNameWidths = [92, 138, 104, 84, 98, 190, 70, 200, 118, 212, 126, 96];

    private Placeholder() { }

    public static Placeholder ForProfile(int index)
    {
        const int size = Profile.LargeDiameter;
        var width = ProfileNameWidths[index % ProfileNameWidths.Length];

        var placeholder = new Placeholder { CustomMinimumSize = new Vector2(size, Profile.LargeHeight) };
        placeholder.AddShape("PlaceholderCircle", 0, 0, size, size);
        placeholder.AddShape("PlaceholderText", (size - width) / 2, size + 40, width, 34);
        return placeholder;
    }

    public static Placeholder ForApp(int index)
    {
        var placeholder = new Placeholder { CustomMinimumSize = new Vector2(App.Width, App.Height) };
        placeholder.AddShape("PlaceholderTile", 0, 0, App.Width, App.ArtHeight);
        placeholder.AddShape("PlaceholderText", 0, App.ArtHeight + 21, AppNameWidths[index % AppNameWidths.Length], 26);
        return placeholder;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        var pulse = CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine);
        pulse.TweenProperty(this, "modulate:a", 0.55, PulseDuration);
        pulse.TweenProperty(this, "modulate:a", 1.0, PulseDuration);
    }

    private void AddShape(StringName style, int x, int y, int width, int height)
    {
        AddChild(new Panel
        {
            ThemeTypeVariation = style,
            Position = new Vector2(x, y),
            Size = new Vector2(width, height),
            MouseFilter = MouseFilterEnum.Ignore
        });
    }
}
