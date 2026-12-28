using System.Threading.Tasks;
using Godot;
using Resources.WolfAPI;
using Skerga.GodotNodeUtilGenerator;
using WolfUI.Misc;
using LobbyInfo = Resources.WolfAPI.Lobby;

namespace WolfUI;

/// <summary>The tile of an app: its artwork, name and what it is doing. Pressing it opens its menu.</summary>
[GlobalClass, Tool, SceneAutoConfigure]
public partial class App : Control, IRestorable<App>, IMenuOwner
{
    private enum AppState
    {
        Starting,
        Started,
        StartFailed,
        Ready,
        NotDownloaded,
        Downloading,
        DownloadFailed,
        Running,
        CoopRunning
    }

    public const int Width = 264;
    public const int Height = 406;
    public const int ArtHeight = 352;

    private const int NameHeight = 40;
    private const int SelectedNameHeight = 72;
    private const float NotDownloadedOpacity = 0.4f;
    private const double UpToDateDuration = 5;

    [Export] private AppStrip Strip { get; set; } = null!;

    private readonly AppLauncher _launcher;
    private bool _isImageOnDisk = true;
    private bool _isUpToDate;

    private App()
    {
        _launcher = new AppLauncher(this);
    }

    public static App Restore()
    {
        return Create();
    }

    /// <summary>The session this app runs in, or null when it isn't running.</summary>
    public LobbyInfo? RunningLobby { get; private set; }

    /// <summary>Where the app keeps its data for this profile.</summary>
    public string StateFolder => $"profile-data/{WolfApi.ActiveProfile.Id}/{Runner?.Name}";

    /// <summary>False once the page was left or loaded again, which can happen while waiting for Wolf.</summary>
    public bool IsPresent => IsInstanceValid(this) && IsInsideTree();

    private static ContextMenu Menu => Main.Singleton.Menu;

    private string? Image => Runner?.Image;

    private AppState State
    {
        get
        {
            switch (_launcher.CurrentPhase)
            {
                case AppLauncher.Phase.Starting: return AppState.Starting;
                case AppLauncher.Phase.Ready: return AppState.Started;
                case AppLauncher.Phase.Failed: return AppState.StartFailed;
            }
            if (WolfApi.GetPullProgress(Image) is not null) return AppState.Downloading;
            if (WolfApi.HasPullFailed(Image)) return AppState.DownloadFailed;
            if (RunningLobby is not null) return RunningLobby.MultiUser ? AppState.CoopRunning : AppState.Running;
            return _isImageOnDisk ? AppState.Ready : AppState.NotDownloaded;
        }
    }

    public override async void _Ready()
    {
        if (Engine.IsEditorHint())
            return;

        AppName.Text = Title;
        LetterLabel.Text = string.IsNullOrWhiteSpace(Title) ? "?" : Title.Trim()[..1].ToUpper();

        AppButton.Pressed += OpenMenu;
        AppButton.FocusEntered += UpdateSelected;
        AppButton.FocusExited += UpdateSelected;
        _launcher.Changed += UpdateState;

        Main.Singleton.Apps.LobbyCreatedEvent += OnLobbyCreated;
        Main.Singleton.Apps.LobbyStoppedEvent += OnLobbyStopped;

        WolfApi.Singleton.ImageUpdated += OnImageUpdated;
        WolfApi.Singleton.ImageAlreadyUptoDate += OnImageUpdated;
        WolfApi.Singleton.ImagePullProgress += OnImagePullProgress;
        WolfApi.Singleton.ImagePullFailed += OnImagePullFailed;

        AddChild(new ViewWatcher(Main.Singleton.Apps, LoadArtwork));
        UpdateState();

        if (Image is null) return;
        var isOnDisk = await WolfApi.IsImageOnDisk(Image);
        if (!IsPresent) return;
        _isImageOnDisk = isOnDisk;
        UpdateState();
    }

    public override void _ExitTree()
    {
        if (Engine.IsEditorHint())
            return;

        WolfApi.Singleton.ImageUpdated -= OnImageUpdated;
        WolfApi.Singleton.ImageAlreadyUptoDate -= OnImageUpdated;
        WolfApi.Singleton.ImagePullProgress -= OnImagePullProgress;
        WolfApi.Singleton.ImagePullFailed -= OnImagePullFailed;

        Main.Singleton.Apps.LobbyCreatedEvent -= OnLobbyCreated;
        Main.Singleton.Apps.LobbyStoppedEvent -= OnLobbyStopped;
    }

    public new void GrabFocus()
    {
        AppButton.GrabFocus();
    }

    public Control FocusTarget => AppButton;

    public Rect2 MenuArea => new(GlobalPosition, new Vector2(Width, Height));

    public void Lift()
    {
        Tile.Lift(GlobalPosition);
        AppButton.MouseFilter = MouseFilterEnum.Ignore;
        UpdateSelected();
    }

    public void Lower()
    {
        Tile.Lower();
        Tile.Position = Vector2.Zero;
        AppButton.MouseFilter = MouseFilterEnum.Pass;
        UpdateSelected();
    }

    /// <summary>Opens the options of this app. Does nothing while it is starting.</summary>
    public void OpenMenu()
    {
        if (_launcher.IsBusy) return;
        Menu.Open(this, GetMenuItems(), GetMenuNotice());
    }

    // Until the artwork is loaded, or when there is none, the first letter of the name is shown.
    private async void LoadArtwork()
    {
        var artwork = await WolfApi.GetIcon(this);
        if (artwork is null || !IsInstanceValid(this)) return;
        AppIcon.Texture = artwork;
        Placeholder.Hide();
    }

    // The selected name may use a second line, the others are cut off.
    private void UpdateSelected()
    {
        var selected = AppButton.HasFocus() || Menu.IsOpenFor(this);
        FocusRing.Visible = selected;
        AppName.ThemeTypeVariation = selected ? "AppNameSelected" : "AppName";
        AppName.AutowrapMode = selected ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        AppName.MaxLinesVisible = selected ? 2 : 1;
        AppName.Size = new Vector2(Width, selected ? SelectedNameHeight : NameHeight);
    }

    private bool IsRunningIn(LobbyInfo lobby)
    {
        return lobby.Name == Title || (Runner?.Name is not null && lobby.RunnerStateFolder == StateFolder);
    }

    private void OnLobbyCreated(object? caller, LobbyInfo lobby)
    {
        if (!IsRunningIn(lobby)) return;
        RunningLobby = lobby;
        UpdateState();
    }

    private void OnLobbyStopped(object? caller, string lobbyId)
    {
        if (lobbyId != RunningLobby?.Id) return;
        RunningLobby = null;
        // Either it was stopped from this menu, or it stopped while waiting for the user to read how to come back.
        if (Menu.IsOpenFor(this) && (LobbyActions.IsStopping(lobbyId) || State == AppState.Started))
            Menu.Close();
        UpdateState();
    }

    private void OnImagePullProgress(string image, double progress)
    {
        if (image == Image) UpdateState();
    }

    private void OnImagePullFailed(string image)
    {
        if (image == Image) UpdateState();
    }

    private void OnImageUpdated(string image)
    {
        if (image != Image) return;
        _isUpToDate = _isImageOnDisk; // Not after a first download.
        _isImageOnDisk = true;
        UpdateState();
    }

    private void UpdateState()
    {
        var state = State;

        // Otherwise it would come back once the app is stopped.
        if (state != AppState.Ready)
            _isUpToDate = false;

        Strip.Update(GetStripContent(state));
        if (_isUpToDate)
            Strip.FadeOutAfter(UpToDateDuration, () =>
            {
                _isUpToDate = false;
                UpdateState();
            });

        Picture.Modulate = new Color(1, 1, 1, _isImageOnDisk ? 1 : NotDownloadedOpacity);
        AppButton.Disabled = state == AppState.Downloading;
        UpdateMenu(state);
    }

    private AppStrip.Content? GetStripContent(AppState state)
    {
        return state switch
        {
            AppState.Starting => new("Starting", UiIcons.Spinner, AppStrip.Style.Active, Spins: true),
            AppState.Started => new("Ready", UiIcons.Check, AppStrip.Style.Active),
            AppState.StartFailed => new("Couldn’t start", UiIcons.Error, AppStrip.Style.Error),
            AppState.Running => new("Running", UiIcons.Play, AppStrip.Style.Active),
            AppState.CoopRunning => new("Co-op running", UiIcons.Players, AppStrip.Style.Active,
                IsLocked: RunningLobby!.IsPinLocked),
            AppState.NotDownloaded => new("Not downloaded", UiIcons.Download, AppStrip.Style.Neutral),
            AppState.Downloading => GetDownloadContent(WolfApi.GetPullProgress(Image) ?? 0),
            AppState.DownloadFailed => new("Download failed", UiIcons.Error, AppStrip.Style.Error),
            AppState.Ready when _isUpToDate => new("Up to date", UiIcons.Check, AppStrip.Style.Neutral),
            _ => null
        };
    }

    private AppStrip.Content GetDownloadContent(double progress)
    {
        var text = progress switch
        {
            <= 0 when _isImageOnDisk => "Checking…",
            >= 100 => "Installing…",
            _ => $"Downloading {progress:0}%"
        };
        return new AppStrip.Content(text, UiIcons.Download, AppStrip.Style.Neutral, Progress: progress);
    }

    // Keeps the menu up to date while it is open, except when it shows something the user has to read first.
    private void UpdateMenu(AppState state)
    {
        if (!Menu.IsOpenFor(this) || Menu.IsShowingError || state is AppState.Starting or AppState.Started) return;
        if (state == AppState.Downloading)
            Menu.Close();
        else
            Menu.SetItems(GetMenuItems(), GetMenuNotice());
    }

    private ContextMenu.Notice? GetMenuNotice()
    {
        return State switch
        {
            AppState.DownloadFailed => new ContextMenu.Notice("Download failed", $"Wolf couldn’t download {Title}."),
            AppState.StartFailed => new ContextMenu.Notice($"Couldn’t start {Title}",
                "It stopped before it was ready, or took too long to start."),
            _ => null
        };
    }

    private ContextMenu.Item[] GetMenuItems()
    {
        var cancel = new ContextMenu.Item("Cancel", Menu.Cancel);

        return State switch
        {
            AppState.NotDownloaded => [new("Download", PullImage), cancel],
            AppState.DownloadFailed => [new("Try again", PullImage), new("Cancel", DismissDownloadFailure)],
            AppState.StartFailed => [new("Try again", _launcher.Retry), new("Cancel", DismissStartFailure)],
            AppState.Running or AppState.CoopRunning =>
            [
                LobbyActions.JoinItem(this, RunningLobby!, "Connect", "Connect"),
                LobbyActions.StopItem(this, RunningLobby!),
                cancel
            ],
            _ =>
            [
                new("Start", () => _launcher.Start(new AppLauncher.Options(false, null))),
                new("Start co-op", GetCoopForm()),
                new("Check for update", PullImage, Image is not null),
                cancel
            ]
        };
    }

    private MenuForm.Options GetCoopForm()
    {
        return new MenuForm.Options("Start with PIN", pin =>
        {
            _launcher.Start(new AppLauncher.Options(true, pin));
            return Task.FromResult<string?>(null);
        })
        {
            PinLabel = "PIN",
            ConfirmTextWithoutPin = "Start without PIN"
        };
    }

    private void PullImage()
    {
        Menu.Close();
        if (Image is not null)
            WolfApi.PullImage(Image);
    }

    private void DismissDownloadFailure()
    {
        Menu.Cancel();
        WolfApi.ClearPullFailure(Image);
        UpdateState();
    }

    private void DismissStartFailure()
    {
        Menu.Cancel();
        _launcher.DismissFailure();
    }
}
