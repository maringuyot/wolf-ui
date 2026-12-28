using Godot;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

/// <summary>The title of the page at the top left, and the active profile and buttons at the top right.</summary>
[SceneAutoConfigure(GenerateNewMethod = false)]
public partial class Header : MarginContainer
{
    private const int MaxProfileNameWidth = 360;

    [Export] public UpdateButton UpdateButton { get; private set; } = null!;

    public override void _Ready()
    {
        SwitchProfileButton.Pressed += () => Main.Singleton.Users.Show();
    }

    public void ShowProfilesTitle()
    {
        HeaderLabel.Text = "Wolf";
        HeaderLogo.Show();
        HeaderCount.Hide();
        HideProfile();
    }

    /// <summary>The title of the app grid, with the profile it belongs to and the button to leave it.</summary>
    public void ShowAppsTitle(Profile profile)
    {
        HeaderLabel.Text = "Apps";
        HeaderLogo.Hide();
        ShowProfile(profile);
    }

    /// <param name="count">Shown after the title, or null to hide it.</param>
    public void SetCount(int? count)
    {
        HeaderCount.Text = $"({count})";
        HeaderCount.Visible = count is not null;
    }

    /// <summary>Only leaves the exit button, while no page can be shown.</summary>
    public void HidePageParts()
    {
        HeaderLabel.Hide();
        HeaderLogo.Hide();
        HeaderCount.Hide();
        HideProfile();
        UpdateButton.UpdateVisible();
    }

    /// <summary>Undoes <see cref="HidePageParts"/>. The page then has to show its title again.</summary>
    public void ShowPageParts()
    {
        HeaderLabel.Show();
        UpdateButton.UpdateVisible();
    }

    private void ShowProfile(Profile profile)
    {
        ActiveProfileArt.SelfModulate = profile.Art.SelfModulate;
        ActiveProfilePicture.SelfModulate = profile.ProfileIcon.SelfModulate;
        ActiveProfilePicture.Texture = profile.ProfileIcon.Texture;

        // As wide as the name, up to a maximum. A label that can be cut off doesn't ask for any width itself.
        ActiveProfileName.Text = profile.ProfileName ?? "";
        var nameWidth = ActiveProfileName.GetThemeFont("font")
            .GetStringSize(ActiveProfileName.Text, fontSize: ActiveProfileName.GetThemeFontSize("font_size")).X;
        ActiveProfileName.CustomMinimumSize = new Vector2(Mathf.Min(Mathf.Ceil(nameWidth), MaxProfileNameWidth), 0);

        ActiveProfile.Show();
        SwitchProfileButton.Show();
    }

    private void HideProfile()
    {
        ActiveProfile.Hide();
        SwitchProfileButton.Hide();
    }
}
