using System;
using Godot;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

/// <summary>Fills a page that has nothing to show with an explanation and a button.</summary>
[Tool, SceneAutoConfigure(GenerateNewMethod = false)]
public partial class MessageScreen : CenterContainer
{
    /// <param name="Icon">Drawn in its own colors.</param>
    /// <param name="Help">What the owner of the server can do about it, one paragraph per line. BBCode is allowed.</param>
    public record Content(Texture2D Icon, string Title, string Text, string ButtonText, Action OnPressed, string Help);

    private Action? _onPressed;

    /// <summary>What to focus while the message is shown.</summary>
    public Button Button => ActionButton;

    /// <summary>Makes a part of <see cref="Content.Help"/> stand out.</summary>
    public static string Highlight(string text) => $"[b]{text.Replace("[", "[lb]")}[/b]";

    public override void _Ready()
    {
        if (Engine.IsEditorHint()) return;

        ActionButton.Pressed += () => _onPressed?.Invoke();
        ActionButton.FocusEntered += () => ActionButton.ThemeTypeVariation = "MessageButtonSelected";
        ActionButton.FocusExited += () => ActionButton.ThemeTypeVariation = "MessageButton";

        ActionButton.SetHorizontalNeighbors();
    }

    public void Open(Content content, Control above)
    {
        _onPressed = content.OnPressed;
        Icon.Texture = content.Icon;
        TitleLabel.Text = content.Title;
        TextLabel.Text = content.Text;
        ActionButton.Text = content.ButtonText;

        // The theme can only give bold text another font, not another color.
        var color = HelpText.GetThemeColor("highlight_color", HelpText.ThemeTypeVariation).ToHtml(false);
        HelpText.Text = content.Help.Replace("[b]", $"[b][color={color}]").Replace("[/b]", "[/color][/b]");

        ActionButton.SetVerticalNeighbors(above);
        Show();
        ActionButton.GrabFocus();
    }
}
