using Godot;
using Resources.WolfAPI;
using System;
using System.Collections.Generic;
using System.Linq;
using Skerga.GodotNodeUtilGenerator;
using LobbyInfo = Resources.WolfAPI.Lobby;

namespace WolfUI;

/// <summary>The apps of the active profile, in a grid that scrolls by whole rows.</summary>
[Tool, GlobalClass, SceneAutoConfigure(GenerateNewMethod = false)]
public partial class AppList : Control
{
    private const int TopMargin = 8;
    private const int MinColumnGap = 28;
    private const int RowGap = 36;
    private const int RowHeight = App.Height + RowGap;
    private const float PanPerRow = 2; // Trackpad movement. One would do, but Godot 4.4 sends each movement twice.
    private const int RingSpace = 24; // Keeps the focus ring of the first row inside the scrolled area.

    public event EventHandler<LobbyInfo>? LobbyCreatedEvent;
    public event EventHandler<string>? LobbyStoppedEvent;

    private Tween? _tween;
    private App? _lastApp;
    private int _firstRow;
    private int _visibleRows = 2;
    private float _panDistance;
    private bool _wasCovered;
    private readonly PageLoader _loader;

    private MessageScreen EmptyMessage => (MessageScreen)Message;

    private static ContextMenu Menu => Main.Singleton.Menu;
    private static Header Header => Main.Singleton.Header;
    private List<App> Apps => AppGrid.GetChildren().OfType<App>().Where(a => !a.IsQueuedForDeletion()).ToList();

    public ButtonHints Hints
    {
        get
        {
            var focus = GetViewport().GuiGetFocusOwner();
            return new ButtonHints(focus is not null && AppGrid.IsAncestorOf(focus) ? "Options" : "Select", "Switch profile");
        }
    }

    private int RowCount => (Apps.Count + AppGrid.Columns - 1) / AppGrid.Columns;

    public AppList()
    {
        _loader = new PageLoader(this, ShowPlaceholders);
    }

    public override void _Ready()
    {
        if (Engine.IsEditorHint())
        {
            for (var i = 0; i < 10; i++)
                AppGrid.AddChild(App.Restore());
            return;
        }

        VisibilityChanged += RebuildAppList;
        Resized += UpdateLayout;
        AppScrollContainer.GuiInput += OnScrollInput;
        RowScrollBar.ValueChanged += row => ScrollToRow((int)row);
        GetViewport().GuiFocusChanged += OnFocusChanged;

        WolfApi.Singleton.LobbyCreatedEvent += OnLobbyStarted;
        WolfApi.Singleton.LobbyStoppedEvent += OnLobbyStopped;
    }

    public override void _ExitTree()
    {
        if (Engine.IsEditorHint()) return;

        GetViewport().GuiFocusChanged -= OnFocusChanged;
        WolfApi.Singleton.LobbyCreatedEvent -= OnLobbyStarted;
        WolfApi.Singleton.LobbyStoppedEvent -= OnLobbyStopped;
    }

    public override void _Process(double delta)
    {
        if (Engine.IsEditorHint() || !Visible || Main.Singleton.IsConnectionLost) return;

        var focus = GetViewport().GuiGetFocusOwner();
        var isCovered = Menu.Visible;
        // The press that closes a menu must not leave the page as well.
        var wasCovered = _wasCovered;
        _wasCovered = isCovered;
        if (isCovered) return;

        if (focus is null && !_loader.IsLoading)
            FocusLastApp();

        if (InputActions.IsActionJustPressed("ui_cancel") && !wasCovered)
        {
            Main.Singleton.Users.Show();
            SoundEffects.Play(SoundEffects.Sound.Back);
        }
    }

    /// <summary>Loads the apps again, keeping the selected one.</summary>
    public void Reload() => LoadApps(_lastApp?.Id);

    private void RebuildAppList() => LoadApps(null);

    private async void LoadApps(string? selectedId)
    {
        Menu.Close();
        if (!Visible) return;

        Header.ShowAppsTitle(WolfApi.ActiveProfile);

        var load = _loader.Start();
        Clear();
        EmptyMessage.Hide();
        var apps = await WolfApi.GetApps(WolfApi.ActiveProfile);
        if (!_loader.Finish(load) || !Visible)
        {
            apps?.ForEach(a => a.Free());
            return;
        }

        Clear();
        // Loads again once Wolf can be reached.
        if (apps is null && !WolfApi.IsReachable) return;
        if (apps is not { Count: > 0 })
        {
            ShowMessage(apps is null);
            return;
        }

        for (var i = 0; i < apps.Count; i++)
        {
            apps[i].Name = $"App {i}";
            AppGrid.AddChild(apps[i]);
        }
        _lastApp = selectedId is null ? null : apps.Find(a => a.Id == selectedId);
        UpdateLayout();
        FocusLastApp();

        var lobbies = await WolfApi.GetLobbies();
        if (_loader.IsLast(load))
            lobbies?.ForEach(l => OnLobbyStarted(this, l));
    }

    private void ShowPlaceholders()
    {
        if (!Visible) return;

        UpdateLayout();
        for (var i = 0; i < AppGrid.Columns * _visibleRows; i++)
            AppGrid.AddChild(Placeholder.ForApp(i));
    }

    private void ShowMessage(bool hasFailed)
    {
        var switchProfile = Header.SwitchProfileButton;
        EmptyMessage.Open(new MessageScreen.Content(
            UiIcons.NoApps,
            hasFailed ? "Couldn’t load the apps" : "No apps yet",
            hasFailed ? "Wolf is connected, but it didn’t send the apps." : $"{WolfApi.ActiveProfile.ProfileName}’s profile doesn’t have any apps.",
            hasFailed ? "Try again" : "Switch profile",
            hasFailed ? Reload : () => Main.Singleton.Users.Show(),
            hasFailed ? "Wolf’s log may tell what went wrong." : $"Add apps to this profile in Wolf’s {MessageScreen.Highlight("config.toml")}."), switchProfile);
        foreach (var button in new[] { switchProfile, Header.ExitButton })
            button.FocusNeighborBottom = EmptyMessage.Button.GetPath();
    }

    private void Clear()
    {
        foreach (var child in AppGrid.GetChildren())
        {
            AppGrid.RemoveChild(child);
            child.QueueFree();
        }
        _lastApp = null;
        _firstRow = 0;
        _tween?.Kill();
        AppScrollContainer.ScrollVertical = 0;
        RowScrollBar.Hide();
        Header.SetCount(null);
    }

    private void FocusLastApp()
    {
        if (EmptyMessage.Visible)
        {
            EmptyMessage.Button.GrabFocus();
            return;
        }

        var apps = Apps;
        var app = apps.Find(a => a == _lastApp) ?? apps.FirstOrDefault();
        if (app is not null)
            app.GrabFocus();
        else
            Header.SwitchProfileButton.GrabFocus();
    }

    private void OnLobbyStopped(object? caller, string lobbyId)
    {
        if (Visible)
            LobbyStoppedEvent?.Invoke(this, lobbyId);
    }

    private void OnLobbyStarted(object? sender, LobbyInfo? lobby)
    {
        if (!Visible || lobby is null) return;
        if (lobby.ProfileId != WolfApi.ActiveProfile.Id && lobby.StartedByProfileId != WolfApi.ActiveProfile.Id) return;
        LobbyCreatedEvent?.Invoke(this, lobby);
    }

    // Six columns at 1920x1080. Only whole rows are shown.
    private void UpdateLayout()
    {
        var width = (int)Size.X - 2 * PageLayout.SideMargin;
        var columns = Math.Max(1, (width + MinColumnGap) / (App.Width + MinColumnGap));
        AppGrid.Columns = columns;
        if (columns > 1)
            AppGrid.AddThemeConstantOverride("h_separation", Mathf.RoundToInt((width - columns * App.Width) / (columns - 1f)));

        _visibleRows = Math.Max(1, ((int)Size.Y - TopMargin + RowGap) / RowHeight);
        AppScrollContainer.OffsetBottom = AppScrollContainer.OffsetTop + RingSpace + _visibleRows * RowHeight;

        var rows = RowCount;
        var scrolls = rows > _visibleRows;
        RowScrollBar.Visible = scrolls;
        RowScrollBar.OffsetBottom = RowScrollBar.OffsetTop + _visibleRows * RowHeight - RowGap;
        RowScrollBar.MaxValue = rows;
        RowScrollBar.Page = _visibleRows;
        if (Visible)
            Header.SetCount(scrolls ? Apps.Count : null);

        UpdateNeighbors();
        ScrollToRow(_firstRow);
    }

    // Right at the end of a row goes on to the next row, and down always reaches the last row.
    private void UpdateNeighbors()
    {
        var buttons = Apps.Select(a => a.AppButton).ToList();
        var columns = AppGrid.Columns;
        for (var i = 0; i < buttons.Count; i++)
        {
            var isLastRow = i / columns == (buttons.Count - 1) / columns;
            var below = isLastRow ? i : Math.Min(i + columns, buttons.Count - 1);
            var above = i < columns ? Header.SwitchProfileButton : buttons[i - columns];

            buttons[i].SetHorizontalNeighbors(buttons.ElementAtOrDefault(i - 1), buttons.ElementAtOrDefault(i + 1));
            buttons[i].SetVerticalNeighbors(above, buttons[below]);
        }
    }

    private void OnFocusChanged(Control control)
    {
        if (!Visible) return;

        var apps = Apps;
        var index = apps.FindIndex(a => a.IsAncestorOf(control));
        if (index < 0) return;

        _lastApp = apps[index];
        foreach (var button in new[] { Header.SwitchProfileButton, Header.ExitButton })
            button.FocusNeighborBottom = _lastApp.AppButton.GetPath();

        // Scrolling would move the app away from under the mouse.
        if (HoverFocus.IsMovingFocus) return;
        var row = index / AppGrid.Columns;
        ScrollToRow(Math.Clamp(_firstRow, row - _visibleRows + 1, row));
    }

    private void OnScrollInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                if (wheel.Pressed)
                    ScrollToRow(_firstRow + (wheel.ButtonIndex == MouseButton.WheelDown ? 1 : -1));
                break;

            case InputEventPanGesture pan: // Trackpads report many small movements.
                if (_tween?.IsRunning() == true) break;
                _panDistance += pan.Delta.Y;
                if (Math.Abs(_panDistance) < PanPerRow) break;
                ScrollToRow(_firstRow + Math.Sign(_panDistance));
                _panDistance = 0;
                break;

            default:
                return;
        }
        AppScrollContainer.AcceptEvent();
    }

    private void ScrollToRow(int row)
    {
        _firstRow = Math.Clamp(row, 0, Math.Max(0, RowCount - _visibleRows));
        RowScrollBar.SetValueNoSignal(_firstRow);

        _tween?.Kill();
        var position = _firstRow * RowHeight;
        if (position == AppScrollContainer.ScrollVertical) return;

        _tween = CreateTween();
        _tween.TweenProperty(AppScrollContainer, "scroll_vertical", position, PageLayout.ScrollDuration)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }
}
