using Godot;

namespace WolfUI;

/// <summary>The icons that are chosen in code. The others are set in the scenes.</summary>
public static class UiIcons
{
    public static Texture2D Check => Load("check");
    public static Texture2D Disconnected => Load("disconnected");
    public static Texture2D Download => Load("download");
    public static Texture2D Error => Load("error");
    public static Texture2D NoApps => Load("no-apps");
    public static Texture2D NoProfiles => Load("no-profiles");
    public static Texture2D Play => Load("play");
    public static Texture2D Players => Load("players");
    public static Texture2D Spinner => Load("spinner");

    // Godot keeps loaded resources while they are used, so this only reads the file the first time.
    private static Texture2D Load(string name) => GD.Load<Texture2D>($"res://Icons/Wolf-UI/{name}.svg");
}
