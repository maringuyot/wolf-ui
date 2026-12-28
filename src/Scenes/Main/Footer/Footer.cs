using Godot;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

/// <summary>What the accept and cancel buttons do now, to show at the bottom of the screen.</summary>
/// <param name="Accept">Null when the button does nothing, which hides its hint.</param>
/// <param name="Cancel">Only shown while <see cref="InputActions"/> is asked for this button.</param>
public readonly record struct ButtonHints(string? Accept, string Cancel)
{
    public static readonly ButtonHints Default = new("Select", "Close");
}

/// <summary>Shows the button hints of whatever is in front: the menu, or else the page.</summary>
[SceneAutoConfigure(GenerateNewMethod = false)]
public partial class Footer : PanelContainer
{
    public override void _Ready()
    {
        ProcessPriority = 1; // After the menu and the pages, so that their changes show right away.
    }

    public override void _Process(double delta)
    {
        var hints = GetHints();
        AcceptHint.Visible = hints.Accept is not null;
        AcceptHintLabel.Text = hints.Accept ?? "";
        CancelHintLabel.Text = hints.Cancel;
    }

    private static ButtonHints GetHints()
    {
        var main = Main.Singleton;
        if (main.Menu.Visible) return main.Menu.Hints;
        if (main.Apps.Visible && !main.IsConnectionLost) return main.Apps.Hints;
        return ButtonHints.Default;
    }
}
