using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Resources.WolfAPI;
using Skerga.GodotNodeUtilGenerator;
using WolfUI.Misc;

namespace WolfUI;

[GlobalClass, Tool, SceneAutoConfigure]
public partial class App : Control, IRestorable<App>
{
	private enum AppState
	{
		Ready,
		NotDownloaded,
		Downloading,
		DownloadFailed,
		Running,
		CoopRunning
	}

	public const int Width = 264;
	public const int Height = 406;

	private const double UpToDateDuration = 5;

	private static readonly Texture2D PlayIcon = GD.Load<Texture2D>("res://Icons/Wolf-UI/play.svg");
	private static readonly Texture2D PlayersIcon = GD.Load<Texture2D>("res://Icons/Wolf-UI/players.svg");
	private static readonly Texture2D DownloadIcon = GD.Load<Texture2D>("res://Icons/Wolf-UI/download.svg");
	private static readonly Texture2D ErrorIcon = GD.Load<Texture2D>("res://Icons/Wolf-UI/error.svg");
	private static readonly Texture2D CheckIcon = GD.Load<Texture2D>("res://Icons/Wolf-UI/check.svg");

	private static readonly Color Accent = new("f2b441");
	private static readonly Color OnAccent = new("1a1406");
	private static readonly Color StripColor = new("2b373f");
	private static readonly Color StripText = new("eef2f3");
	private static readonly Color ErrorColor = new("5c2b24");
	private static readonly Color ErrorText = new("ffd9d0");

	private static AppMenu Menu => (AppMenu)Main.Singleton.AppMenu;

	private Resources.WolfAPI.Lobby? _runningLobby;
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
		if (Engine.IsEditorHint() || _wasInView) return;
		if (Main.Singleton.AppList is not AppList appList
		    || !GetGlobalRect().Intersection(appList.GetGlobalRect()).HasArea()) return;

		_wasInView = true;
		LoadArtwork();
	}

	public new void GrabFocus()
	{
		AppButton.GrabFocus();
	}

	/// <summary>Shows the tile above the dimmed screen while its menu is open.</summary>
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

		switch (state)
		{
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

		if (!Menu.IsOpenFor(this)) return;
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

	private AppMenu.Notice? GetMenuNotice()
	{
		return State == AppState.DownloadFailed
			? new AppMenu.Notice("Download failed", $"Wolf couldn’t download {Title}.")
			: null;
	}

	private AppMenu.Item[] GetMenuItems()
	{
		var cancel = new AppMenu.Item("Cancel", Menu.Close);
		var update = new AppMenu.Item("Check for update", PullImage, Image is not null);

		return State switch
		{
			AppState.NotDownloaded => [new("Download", PullImage), cancel],
			AppState.DownloadFailed => [new("Try again", PullImage), new("Cancel", DismissFailure)],
			AppState.Running or AppState.CoopRunning =>
				[new("Connect", Connect), new("Stop", Stop), cancel],
			_ => [new("Start", Start), new("Start co-op", StartCoop), update, cancel]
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
		Menu.Close();
		WolfApi.ClearPullFailure(Image);
		UpdateState();
	}

	private async void Start()
	{
		if (!BeginAction()) return;
		await CreateAndJoin(false, null);
		_isBusy = false;
	}

	private async void StartCoop()
	{
		if (!BeginAction()) return;

		var usePin = await QuestionDialogue.OpenDialogue("Pin", "Add Pin to Lobby?",
			new Dictionary<string, bool> { { "Yes", true }, { "No", false } },
			new Dictionary<string, System.Func<bool>> { { "No", () => InputActions.IsActionJustPressed("ui_cancel") } });
		var pin = usePin ? await PinInput.RequestPin() : null;
		if (pin is not { Count: 0 }) // Empty when the user cancels.
			await CreateAndJoin(true, pin);
		_isBusy = false;
	}

	private async void Connect()
	{
		var lobby = _runningLobby;
		if (lobby?.Id is null || !BeginAction()) return;

		var pin = lobby.IsPinLocked ? await PinInput.RequestPin() : null;
		if (pin is not { Count: 0 })
			await Join(lobby.Id, pin);
		_isBusy = false;
	}

	private async void Stop()
	{
		var lobby = _runningLobby;
		if (lobby?.Id is null || !BeginAction()) return;

		var pin = lobby.IsPinLocked ? await PinInput.RequestPin() : null;
		if (pin is not { Count: 0 })
			await WolfApi.StopLobby(lobby.Id, pin); // The tile changes once Wolf reports the session as stopped.
		_isBusy = false;
	}

	// Pressing the tile again while an action is running does nothing.
	private bool BeginAction()
	{
		Menu.Close();
		if (_isBusy) return false;
		_isBusy = true;
		return true;
	}

	private async Task CreateAndJoin(bool coop, List<int>? pin)
	{
		if (Runner?.Name is null) return;

		var session = await WolfApi.GetSession();
		if (session?.ClientSettings is null) return;

		var lobbyId = await WolfApi.CreateLobby(new Resources.WolfAPI.Lobby
		{
			ProfileId = WolfApi.ActiveProfile.Id,
			Name = Title,
			MultiUser = coop,
			Pin = pin,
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

		if (lobbyId is not null)
			await Join(lobbyId, pin);
	}

	private async Task Join(string lobbyId, List<int>? pin)
	{
		var response = await WolfApi.JoinLobby(lobbyId, WolfApi.SessionId, pin);
		if (response?.Success != false) return;

		await QuestionDialogue.OpenDialogue($"Couldn’t connect to {Title}", response.Error ?? "",
			new Dictionary<string, bool> { { "OK", true } });
	}
}
