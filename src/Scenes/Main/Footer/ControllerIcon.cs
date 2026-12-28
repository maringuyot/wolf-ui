using Godot;

namespace WolfUI;

/// <summary>
/// A button hint that follows the controller in use: the letter or symbol on the button, or the key's name.
/// </summary>
[GlobalClass]
public partial class ControllerIcon : PanelContainer
{
    private static readonly Vector2 ButtonSize = new(38, 38);
    private static readonly Vector2 SymbolSize = new(20, 20);

#nullable disable
    [Export]
    ControllerMap controllerMap;
    [Export]
    ControllerMap.ControllerButton buttonIcon;
#nullable enable

    private readonly Label _label = new()
    {
        ThemeTypeVariation = "HintBadgeLabel",
        HorizontalAlignment = HorizontalAlignment.Center
    };

    private readonly TextureRect _symbol = new()
    {
        CustomMinimumSize = SymbolSize,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        SizeFlagsVertical = SizeFlags.ShrinkCenter
    };

    public override void _Ready()
    {
        AddChild(_label);
        AddChild(_symbol);
        controllerMap.IconSetChanged += UpdateIcon;
        UpdateIcon();
    }

    public override void _ExitTree()
    {
        controllerMap.IconSetChanged -= UpdateIcon;
    }

    private void UpdateIcon()
    {
        var controller = controllerMap.Controller;
        var symbol = GetSymbol(controller, buttonIcon);

        ThemeTypeVariation = controller == ControllerMap.ControllerType.None ? "HintKey" : "HintButton";
        CustomMinimumSize = ButtonSize;
        _label.Text = GetText(controller, buttonIcon);
        _label.Visible = symbol is null;
        _symbol.Visible = symbol is not null;
        if (symbol is not null)
            _symbol.Texture = GD.Load<Texture2D>($"res://Icons/Wolf-UI/{symbol}.svg");
    }

    // Pictures, because text is moved to whole pixels, which shows when it should be in the middle of a circle.
    private static string? GetSymbol(ControllerMap.ControllerType controller, ControllerMap.ControllerButton button)
    {
        if (controller == ControllerMap.ControllerType.None) return null;
        var isPlayStation = controller == ControllerMap.ControllerType.PS;
        return button switch
        {
            ControllerMap.ControllerButton.Accept => isPlayStation ? "ps-cross" : "button-a",
            ControllerMap.ControllerButton.Cancel => isPlayStation ? "ps-circle" : "button-b",
            ControllerMap.ControllerButton.Back when isPlayStation => "ps-triangle",
            _ => null
        };
    }

    private static string GetText(ControllerMap.ControllerType controller, ControllerMap.ControllerButton button)
    {
        var keyboard = controller == ControllerMap.ControllerType.None;
        return button switch
        {
            ControllerMap.ControllerButton.Accept => keyboard ? "Enter" : "A",
            ControllerMap.ControllerButton.Cancel => keyboard ? "Esc" : "B",
            ControllerMap.ControllerButton.Back when keyboard => "Backspace",
            ControllerMap.ControllerButton.Back => controller == ControllerMap.ControllerType.Switch ? "X" : "Y",
            _ => button.ToString()
        };
    }
}
