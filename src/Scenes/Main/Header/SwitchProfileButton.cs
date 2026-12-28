using System;
using Godot;
using WolfUI;

/// <summary>Goes back to the profiles. The active profile is shown beside it.</summary>
public partial class SwitchProfileButton : Button
{
    private const int MaxNameWidth = 360;

    public override void _Ready()
    {
        Pressed += OnPressed;
    }

    public void ShowProfile(Profile profile)
    {
        Main.Singleton.ActiveProfileArt.SelfModulate = profile.Art.SelfModulate;
        Main.Singleton.ActiveProfilePicture.SelfModulate = profile.ProfileIcon.SelfModulate;
        Main.Singleton.ActiveProfilePicture.Texture = profile.ProfileIcon.Texture;

        var label = Main.Singleton.ActiveProfileName;
        label.Text = profile.ProfileName ?? "";
        var nameWidth = label.GetThemeFont("font").GetStringSize(label.Text, fontSize: label.GetThemeFontSize("font_size")).X;
        label.CustomMinimumSize = new Vector2(Math.Min(Mathf.Ceil(nameWidth), MaxNameWidth), 0);

        Main.Singleton.ActiveProfile.Show();
        Show();
    }

    private static void OnPressed()
    {
        if (Main.Singleton.UserList is UserList node) node.Visible = true;
    }
}
