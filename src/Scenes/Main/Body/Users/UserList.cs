using Godot;
using Resources.WolfAPI;
using Skerga.GodotNodeUtilGenerator;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace WolfUI;

[Tool][SceneAutoConfigure]
public partial class UserList : Control
{
    private const int LargeSeparation = 96;
    private const int SmallSeparation = 46;
    private const int PlaceholderCount = 3;

    [Export] private ScrollRow Row { get; set; } = null!;
    [Export] private LobbiesContainer Sessions { get; set; } = null!;
    [Export] private MessageScreen EmptyMessage { get; set; } = null!;

    /// <summary>True once the profiles, or the message that there are none, can be shown.</summary>
    public bool IsLoaded { get; private set; }

    /// <summary>Raised each time they have loaded.</summary>
    public event Action? Loaded;

    private readonly PageLoader _loader;

    public UserList()
    {
        _loader = new PageLoader(this, ShowPlaceholders);
    }

    // Called when the node enters the scene tree for the first time.
    public override async void _Ready()
    {
        if (Engine.IsEditorHint())
        {
            EditorMockupReady();
            return;
        }

        Row.Changed += UpdateNeighbors;
        Row.Resized += UpdateLayout;
        Sessions.Row.Changed += UpdateNeighbors;
        Sessions.VisibilityChanged += UpdateNeighbors;

        await LoadUsers();

        Visible = true;

        VisibilityChanged += async () =>
        {
            UpdateNeighbors();
            if (Visible)
            {
                await LoadUsers();
            }
        };
    }

    public override void _Process(double delta)
    {
        if (Engine.IsEditorHint())
        {
            return;
        }

        if (!Visible || Main.Singleton.IsConnectionLost || Main.Singleton.Menu.Visible) return;
        if (GetViewport().GuiGetFocusOwner() is not null) return;
        (EmptyMessage.Visible ? EmptyMessage.Button : Row.FocusTarget)?.GrabFocus();
    }

    public void Reload() => _ = LoadUsers();

    public void ReloadSessions() => _ = Sessions.Reload();

    public Profile? FindProfile(string? id)
    {
        return id is null ? null : Row.RowItems.OfType<Profile>().FirstOrDefault(p => p.Id == id);
    }

    private async Task LoadUsers()
    {
        Main.Singleton.Header.ShowProfilesTitle();

        var load = _loader.Start();
        var profiles = await WolfApi.GetProfiles();
        profiles?.ForEach(p => p.FreeApps());
        if (!_loader.Finish(load))
        {
            profiles?.ForEach(p => p.Free());
            return;
        }

        IsLoaded = true;
        Loaded?.Invoke();
        Row.Clear();
        // Loads again once Wolf can be reached.
        if (profiles is null && !WolfApi.IsReachable) return;
        if (profiles is not { Count: > 0 })
        {
            ShowMessage(profiles is null);
            return;
        }

        EmptyMessage.Hide();
        Sections.Show();
        Sessions.SetProfileNames(profiles);
        AddProfiles(profiles);

        // Coming back from the app grid selects the profile that was open.
        var selected = profiles.Find(p => p.Id == WolfApi.ActiveProfile?.Id) ?? profiles.FirstOrDefault();
        selected?.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void ShowPlaceholders()
    {
        if (Row.RowItems.Any()) return;

        EmptyMessage.Hide();
        Sections.Show();
        for (var i = 0; i < PlaceholderCount; i++)
            Row.Items.AddChild(Placeholder.ForProfile(i));
        Row.SetSeparation(LargeSeparation);
    }

    private void ShowMessage(bool hasFailed)
    {
        Sections.Hide();
        var exit = Main.Singleton.Header.ExitButton;
        EmptyMessage.Open(new MessageScreen.Content(
            UiIcons.NoProfiles,
            hasFailed ? "Couldn’t load the profiles" : "No profiles yet",
            hasFailed ? "Wolf is connected, but it didn’t send its profiles." : "Wolf is connected, but it has no profiles to show.",
            "Try again",
            Reload,
            hasFailed ? "Wolf’s log may tell what went wrong." : $"Add a profile to Wolf’s {MessageScreen.Highlight("config.toml")}, then try again."), exit);
        exit.FocusNeighborBottom = EmptyMessage.Button.GetPath();
    }

    private void AddProfiles(List<Profile> profiles)
    {
        for (var i = 0; i < profiles.Count; i++)
        {
            profiles[i].SetAvatarColor(i);
            Row.Items.AddChild(profiles[i]);
        }
        UpdateLayout();
    }

    // Pictures get smaller when they don't all fit. When that isn't enough, the row scrolls.
    private void UpdateLayout()
    {
        var profiles = Row.RowItems.OfType<Profile>().ToList();
        var largeWidth = profiles.Count * (Profile.LargeDiameter + LargeSeparation) - LargeSeparation;
        var small = largeWidth > Row.AvailableWidth;

        Row.SetSeparation(small ? SmallSeparation : LargeSeparation);
        Row.SetArrowCenter(ScrollRow.VerticalPadding + (small ? Profile.SmallDiameter : Profile.LargeDiameter) / 2f);
        foreach (var profile in profiles)
            profile.SetSmall(small);
    }

    // Up and down move between the exit button, the profiles and the sessions.
    private void UpdateNeighbors()
    {
        var exit = Main.Singleton.Header.ExitButton;
        var profile = Row.FocusTarget;
        var session = Sessions.Visible ? Sessions.Row.FocusTarget : null;

        if (!Visible || EmptyMessage.Visible || Main.Singleton.IsConnectionLost) return;

        var update = Main.Singleton.Header.UpdateButton;
        exit.FocusNeighborBottom = update.FocusNeighborBottom = profile?.GetPath() ?? "";
        foreach (var item in Row.RowItems.OfType<IRowItem>())
        {
            item.FocusTarget.SetVerticalNeighbors(exit, session);
        }
        foreach (var item in Sessions.Row.RowItems.OfType<IRowItem>())
        {
            item.FocusTarget.SetVerticalNeighbors(profile ?? exit);
        }
    }

    private void EditorMockupReady()
    {
        string[] names = ["One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine"];
        AddProfiles(names.Select(Profile.Create).ToList());
    }
}
