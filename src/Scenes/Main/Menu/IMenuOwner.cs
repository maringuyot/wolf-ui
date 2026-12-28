using Godot;

namespace WolfUI;

/// <summary>A tile that <see cref="ContextMenu"/> can open beside.</summary>
public interface IMenuOwner
{
    /// <summary>The control that gets the focus back when the menu closes.</summary>
    Control FocusTarget { get; }

    /// <summary>The menu opens to the right or left of this area, and level with its top.</summary>
    Rect2 MenuArea { get; }

    /// <summary>The menu then opens below the area instead, and level with its right side.</summary>
    bool OpensBelow => false;

    /// <summary>Shows the tile above the dimmed screen. Called again when the tile moves.</summary>
    void Lift();

    void Lower();
}
