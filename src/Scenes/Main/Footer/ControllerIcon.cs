using Godot;

namespace WolfUI;

/// <summary>A picture of a button, which follows the controller in use.</summary>
[GlobalClass]
public partial class ControllerIcon : TextureRect
{
#nullable disable
    [Export]
    ControllerMap controllerMap;
    [Export]
    ControllerMap.ControllerButton buttonIcon;
#nullable enable

    // The pictures have different sizes, so one scale keeps the buttons and keys in proportion.
    [Export]
    private float _pictureScale = 0.48f;

    public override void _Ready()
    {
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.KeepAspectCentered;
        controllerMap.IconSetChanged += UpdateIcon;
        UpdateIcon();
    }

    public override void _ExitTree()
    {
        controllerMap.IconSetChanged -= UpdateIcon;
    }

    private void UpdateIcon()
    {
        Texture = controllerMap.GetIcon(buttonIcon);
        CustomMinimumSize = Texture.GetSize() * _pictureScale;
    }
}
