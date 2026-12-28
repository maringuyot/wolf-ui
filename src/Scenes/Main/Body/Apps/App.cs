using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Resources.WolfAPI;
using Skerga.GodotNodeUtilGenerator;
using WolfUI.Misc;

namespace WolfUI;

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

	private const double UpToDateDuration = 5;
	private const double SpinnerTurnDuration = 1.1;

	private static readonly Texture2D PlayIcon = GD.Load<Texture2D>("res://Icons/Wolf-UI/play.svg");
	private static readonly Texture2D PlayersIcon = GD.Load<Texture2D>("res://Icons/Wolf-UI/players.svg");
	private static readonly Texture2D DownloadIcon = GD.Load<Texture2D>("res://Icons/Wolf-UI/download.svg");
	private static readonly Texture2D ErrorIcon = GD.Load<Texture2D>("res://Icons/Wolf-UI/error.svg");
	private static readonly Texture2D CheckIcon = GD.Load<Texture2D>("res://Icons/Wolf-UI/check.svg");
	private static readonly Texture2D SpinnerIcon = GD.Load<Texture2D>("res://Icons/Wolf-UI/spinner.svg");

	private static readonly Color Accent = new("f2b441");
	private static readonly Color OnAccent = new("1a1406");
	private static readonly Color StripColor = new("2b373f");
	private static readonly Color StripText = new("eef2f3");
	private static readonly Color ErrorColor = new("5c2b24");
	private static readonly Color ErrorText = new("ffd9d0");

	private static ContextMenu Menu => (ContextMenu)Main.Singleton.ContextMenu;

	/// <summary>What was chosen to start the app, to be able to try again.</summary>
	private record StartOptions(bool Coop, List<int>? Pin);

	private Resources.WolfAPI.Lobby? _runningLobby;
	private AppState? _startState;
	private StartOptions _startOptions = new(false, null);
	private Task _cleanup = Task.CompletedTask;
	private bool _isImageOnDisk = true;
	private bool _isUpToDate;
	private bool _isBusy;
	private bool _wasInView;
	private Tween? _fade;

	private App() { }

	public static App Restore()
	{
		return Create();
	}

	private string? Image => Runner?.Image;

	private AppState State
	{
		get
		{
			if (_startState is { } startState) return startState;
			if (WolfApi.GetPullProgress(Image) is not null) return AppState.Downloading;
			if (WolfApi.HasPullFailed(Image)) return AppState.DownloadFailed;
			if (_runningLobby is not null) return _runningLobby.MultiUser ? AppState.CoopRunning : AppState.Running;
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

		if (Main.Singleton.AppList is AppList appList)
		{
			appList.LobbyCreatedEvent += OnLobbyCreated;
			appList.LobbyStoppedEvent += OnLobbyStopped;
		}

		WolfApi.Singleton.ImageUpdated += OnImageUpdated;
		WolfApi.Singleton.ImageAlreadyUptoDate += OnImageUpdated;
		WolfApi.Singleton.ImagePullProgress += OnImagePullProgress;
		WolfApi.Singleton.ImagePullFailed += OnImagePullFailed;

		UpdateState();

		if (Image is null) return;
		var isOnDisk = await WolfApi.IsImageOnDisk(Image);
		if (!IsInstanceValid(this) || !IsInsideTree()) return;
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

		if (Main.Singleton.AppList is not AppList appList) return;
		appList.LobbyCreatedEvent -= OnLobbyCreated;
		appList.LobbyStoppedEvent -= OnLobbyStopped;
	}

	public override void _Process(double delta)
	{
		if (Engine.IsEditorHint()) return;
		if (_startState == AppState.Starting)
			StripIcon.Rotation += (float)(delta * Mathf.Tau / SpinnerTurnDuration);

		if (_wasInView) return;
		if (Main.Singleton.AppList is not AppList appList
		    || !GetGlobalRect().Intersection(appList.GetGlobalRect()).HasArea()) return;

		_wasInView = true;
		LoadArtwork();
	}

	public new void GrabFocus()
	{
		AppButton.GrabFocus();
	}

	public Control FocusTarget => AppButton;

	public Rect2 MenuArea => new(GlobalPosition, new Vector2(Width, Height));

	public void Lift()
	{
		Tile.TopLevel = true;
		Tile.ZIndex = 1;
		Tile.Position = GlobalPosition;
		AppButton.MouseFilter = MouseFilterEnum.Ignore;
		UpdateSelected();
	}

	public void Lower()
	{
		Tile.TopLevel = false;
		Tile.ZIndex = 0;
		Tile.Position = Vector2.Zero;
		AppButton.MouseFilter = MouseFilterEnum.Pass;
		UpdateSelected();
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
		AppName.Size = new Vector2(Width, selected ? 72 : 40);
	}

	private bool IsRunningIn(Resources.WolfAPI.Lobby lobby)
	{
		return lobby.Name == Title || (Runner?.Name is not null && lobby.RunnerStateFolder == StateFolder);
	}

	private string StateFolder => $"profile-data/{WolfApi.ActiveProfile.Id}/{Runner?.Name}";

	private void OnLobbyCreated(object? caller, Resources.WolfAPI.Lobby lobby)
	{
		if (!IsRunningIn(lobby)) return;
		_runningLobby = lobby;
		UpdateState();
	}

	private void OnLobbyStopped(object? caller, string lobbyId)
	{
		if (lobbyId != _runningLobby?.Id) return;
		_runningLobby = null;
		// Either it was stopped from this menu, or it stopped while waiting for the user to read how to come back.
		if (Menu.IsOpenFor(this) && (LobbyActions.IsStopping(lobbyId) || _startState == AppState.Started))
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

	private void HideUpToDateLater()
	{
		_fade = CreateTween();
		_fade.TweenInterval(UpToDateDuration);
		_fade.TweenProperty(Strip, "modulate:a", 0f, 0.4);
		_fade.TweenCallback(Callable.From(() =>
		{
			_isUpToDate = false;
			UpdateState();
		}));
	}

	private void UpdateState()
	{
		var state = State;
		var progress = WolfApi.GetPullProgress(Image) ?? 0;

		// Otherwise it would come back once the app is stopped.
		if (state != AppState.Ready)
			_isUpToDate = false;

		_fade?.Kill();
		Strip.Modulate = Colors.White;
		StripProgress.Visible = state == AppState.Downloading;
		StripProgress.AnchorRight = (float)(progress / 100);
		StripLock.Visible = state == AppState.CoopRunning && _runningLobby!.IsPinLocked;

		StripIcon.PivotOffset = StripIcon.CustomMinimumSize / 2;
		if (state != AppState.Starting)
			StripIcon.Rotation = 0;

		switch (state)
		{
			case AppState.Starting:
				ShowStrip("Starting", SpinnerIcon, Accent, OnAccent);
				break;
			case AppState.Started:
				ShowStrip("Ready", CheckIcon, Accent, OnAccent);
				break;
			case AppState.StartFailed:
				ShowStrip("Couldn’t start", ErrorIcon, ErrorColor, ErrorText);
				break;
			case AppState.Running:
				ShowStrip("Running", PlayIcon, Accent, OnAccent);
				break;
			case AppState.CoopRunning:
				ShowStrip("Co-op running", PlayersIcon, Accent, OnAccent);
				break;
			case AppState.NotDownloaded:
				ShowStrip("Not downloaded", DownloadIcon, StripColor, StripText);
				break;
			case AppState.Downloading when _isImageOnDisk && progress <= 0:
				ShowStrip("Checking…", DownloadIcon, StripColor, StripText);
				break;
			case AppState.Downloading when progress >= 100:
				ShowStrip("Installing…", DownloadIcon, StripColor, Colors.White);
				break;
			case AppState.Downloading:
				ShowStrip($"Downloading {progress:0}%", DownloadIcon, StripColor, Colors.White);
				break;
			case AppState.DownloadFailed:
				ShowStrip("Download failed", ErrorIcon, ErrorColor, ErrorText);
				break;
			case AppState.Ready when _isUpToDate:
				ShowStrip("Up to date", CheckIcon, StripColor, Colors.White);
				HideUpToDateLater();
				break;
			default:
				Strip.Hide();
				break;
		}

		Picture.Modulate = new Color(1, 1, 1, _isImageOnDisk ? 1 : 0.4f);
		AppButton.Disabled = state == AppState.Downloading;

		if (!Menu.IsOpenFor(this) || Menu.IsShowingError || state is AppState.Starting or AppState.Started) return;
		if (state == AppState.Downloading)
			Menu.Close();
		else
			Menu.SetItems(GetMenuItems(), GetMenuNotice());
	}

	private void ShowStrip(string text, Texture2D icon, Color background, Color foreground)
	{
		Strip.Color = background;
		StripIcon.Texture = icon;
		StripLabel.Text = text;
		StripIcon.SelfModulate = StripLock.SelfModulate = StripLabel.SelfModulate = foreground;
		Strip.Show();
	}

	private void OpenMenu()
	{
		if (_isBusy) return;
		Menu.Open(this, GetMenuItems(), GetMenuNotice());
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
		var update = new ContextMenu.Item("Check for update", PullImage, Image is not null);

		return State switch
		{
			AppState.NotDownloaded => [new("Download", PullImage), cancel],
			AppState.DownloadFailed => [new("Try again", PullImage), new("Cancel", DismissFailure)],
			AppState.StartFailed => [new("Try again", () => Start(_startOptions)), new("Cancel", DismissStartFailure)],
			AppState.Running or AppState.CoopRunning =>
				[
					LobbyActions.JoinItem(this, _runningLobby!, "Connect", "Connect"),
					LobbyActions.StopItem(this, _runningLobby!),
					cancel
				],
			_ => [new("Start", () => Start(new StartOptions(false, null))), new("Start co-op", GetCoopForm()), update, cancel]
		};
	}

	private void PullImage()
	{
		Menu.Close();
		if (Image is not null)
			WolfApi.PullImage(Image);
	}

	private void DismissFailure()
	{
		Menu.Cancel();
		WolfApi.ClearPullFailure(Image);
		UpdateState();
	}

	private void DismissStartFailure()
	{
		_startState = null;
		Menu.Cancel();
		UpdateState();
	}

	private MenuForm.Options GetCoopForm()
	{
		return new MenuForm.Options("Start with PIN", pin =>
		{
			Start(new StartOptions(true, pin));
			return Task.FromResult<string?>(null);
		})
		{
			PinLabel = "PIN",
			ConfirmTextWithoutPin = "Start without PIN"
		};
	}

	// Pressing the tile again while an action is running does nothing.
	private async void Start(StartOptions options)
	{
		if (_isBusy) return;
		_isBusy = true;
		var previousPin = _startOptions.Pin;
		_startOptions = options;
		SetStartState(AppState.Starting);
		Menu.OpenStarting(this, Title);

		await _cleanup;
		if (_runningLobby?.Id is { } leftover)
			await StopLeftover(leftover, previousPin);
		var lobbyId = await CreateLobby(options);
		var result = StartingPanel.Result.Closed;
		if (lobbyId is not null && IsPresent)
		{
			SetStartState(AppState.Started);
			result = await Menu.WaitForPlay(Title);
		}
		var response = result == StartingPanel.Result.Play
			? await WolfApi.JoinLobby(lobbyId!, WolfApi.SessionId, options.Pin)
			: null;

		_isBusy = false;
		if (!IsPresent) return;

		if (!WolfApi.IsReachable)
			SetStartState(null);
		else if (result == StartingPanel.Result.Closed || LobbyActions.HasEnded(response))
			OnStartFailed(options);
		else
		{
			SetStartState(null);
			if (Menu.IsOpenFor(this))
				Menu.Close();
			if (result == StartingPanel.Result.Play && response is not { Success: true })
				LobbyActions.ShowJoinError(this, _runningLobby ?? new Resources.WolfAPI.Lobby
				{
					Id = lobbyId, Name = Title, MultiUser = options.Coop, Pin = options.Pin
				}, options.Pin, response);
		}
	}

	// The page can be left or loaded again while waiting for Wolf.
	private bool IsPresent => IsInstanceValid(this) && IsInsideTree();

	private void SetStartState(AppState? state)
	{
		_startState = state;
		UpdateState();
	}

	private void OnStartFailed(StartOptions options)
	{
		// Wolf can keep a session that never got ready, which would be in the way when trying again.
		if (_runningLobby?.Id is { } leftover)
			_cleanup = StopLeftover(leftover, options.Pin);

		if (Menu.IsOpenFor(this))
			Menu.Close();
		SetStartState(AppState.StartFailed);
		OpenMenu();
		SoundEffects.Play(SoundEffects.Sound.Error);
	}

	private static async Task StopLeftover(string lobbyId, List<int>? pin)
	{
		if (await WolfApi.StopLobby(lobbyId, pin) is { Success: true })
			await WolfApi.WaitUntilStopped(lobbyId);
	}

	/// <returns>The ID of the new lobby, or null when the app didn't start.</returns>
	private async Task<string?> CreateLobby(StartOptions options)
	{
		if (Runner?.Name is null) return null;

		var session = await WolfApi.GetSession();
		if (session?.ClientSettings is null) return null;

		return await WolfApi.CreateLobby(new Resources.WolfAPI.Lobby
		{
			ProfileId = WolfApi.ActiveProfile.Id,
			Name = Title,
			MultiUser = options.Coop,
			Pin = options.Pin,
			IconPngPath = WolfApi.GetIconPath(this),
			StopWhenEveryoneLeaves = false,
			RunnerStateFolder = StateFolder,
			Runner = Runner,
			VideoSettings = new VideoSettings
			{
				Width = session.VideoWidth,
				Height = session.VideoHeight,
				RefreshRate = session.VideoRefreshRate,
				RunnerRenderNode = RenderNode,
				WaylandRenderNode = RenderNode,
				VideoProducerBufferCaps = System.Environment.GetEnvironmentVariable("WOLF_VIDEO_BUFFER_CAPS") ?? ""
			},
			AudioSettings = new AudioSettings
			{
				ChannelCount = session.AudioChannelCount
			},
			ClientSettings = session.ClientSettings
		});
	}
}
