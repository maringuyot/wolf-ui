using System;
using Godot;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

/// <summary>Fills a page that has nothing to show with an explanation and a button.</summary>
[SceneAutoConfigure(GenerateNewMethod = false)]
public partial class MessageScreen : CenterContainer
{
    /// <param name="Icon">Drawn in its own colors.</param>
    /// <param name="Help">What the owner of the server can do about it, one paragraph per line. BBCode is allowed.</param>
    public record Content(Texture2D Icon, string Title, string Text, string ButtonText, Action OnPressed, string Help);

    private Action? _onPressed;

    /// <summary>What to focus while the message is shown.</summary>
    public Button Button => ActionButton;

    public override void _Ready()
    {
        ActionButton.Pressed += () => _onPressed?.Invoke();
        ActionButton.FocusEntered += () => ActionButton.ThemeTypeVariation = "MessageButtonSelected";
        ActionButton.FocusExited += () => ActionButton.ThemeTypeVariation = "MessageButton";

        var self = ActionButton.GetPath();
        ActionButton.FocusNeighborLeft = ActionButton.FocusNeighborRight = ActionButton.FocusNeighborBottom = self;
    }

    public void Open(Content content, Control above)
    {
        _onPressed = content.OnPressed;
        Icon.Texture = content.Icon;
        TitleLabel.Text = content.Title;
        TextLabel.Text = content.Text;
        ActionButton.Text = content.ButtonText;
        HelpText.Text = content.Help;

        ActionButton.FocusNeighborTop = above.GetPath();
        Show();
        ActionButton.GrabFocus();
    }
}
