using Godot;
using Resources.WolfAPI;
using System.Collections.Generic;
using Skerga.GodotNodeUtilGenerator;
using LobbyInfo = Resources.WolfAPI.Lobby;

namespace WolfUI;

[Tool, SceneAutoConfigure]
public partial class Lobby : Control, IRowItem, IMenuOwner
{
    public const int CardHeight = 136;
    public const int WideCard = 620;
    public const int NarrowCard = 500;

    private record Sizes(int Width, int NameSize, int CreatorSize, int TextLeft, int TextRight, int CountLeft, int CountRight);

    private static readonly Sizes Wide = new(WideCard, 32, 25, 26, 26, 10, 32);
    private static readonly Sizes Narrow = new(NarrowCard, 30, 24, 24, 20, 8, 28);

    private static ContextMenu Menu => Main.Singleton.Menu;

    public Control FocusTarget => LobbyMainButton;

    public Rect2 MenuArea => GetGlobalRect();

    private LobbyInfo _lobby;
    private int _playerCount;
#nullable disable
    private Lobby(){}
#nullable enable
    public static Lobby New(LobbyInfo lobby)
    {
        var obj = Create();
        obj._lobby = lobby;
        if (lobby.Id is null || lobby.Name is null)
            return obj;

        obj.Name = lobby.Id;
        obj.AppNameLabel.Text = lobby.Name;
        return obj;
    }

    public void UpdateCreatorName(IReadOnlyDictionary<string, string> profileNames)
    {
        var id = _lobby.ProfileId ?? _lobby.StartedByProfileId ?? "";
        CreatorNameLabel.Visible = profileNames.TryGetValue(id, out var name);
        CreatorNameLabel.Text = $"Started by {name}";
    }

    public void SetNarrow(bool narrow)
    {
        var sizes = narrow ? Narrow : Wide;
        CustomMinimumSize = new Vector2(sizes.Width, CardHeight);
        AppNameLabel.AddThemeFontSizeOverride("font_size", sizes.NameSize);
        CreatorNameLabel.AddThemeFontSizeOverride("font_size", sizes.CreatorSize);
        TextMargin.AddThemeConstantOverride("margin_left", sizes.TextLeft);
        TextMargin.AddThemeConstantOverride("margin_right", sizes.TextRight);
        CountMargin.AddThemeConstantOverride("margin_left", sizes.CountLeft);
        CountMargin.AddThemeConstantOverride("margin_right", sizes.CountRight);
    }

    public override void _Ready()
    {
        if (Engine.IsEditorHint())
            return;

        LockIcon.Visible = _lobby.IsPinLocked;

        LobbyMainButton.Pressed += OpenMenu;
        LobbyMainButton.FocusEntered += UpdateSelected;
        LobbyMainButton.FocusExited += UpdateSelected;

        AddPlayers(_lobby?.ConnectedSessions?.Count ?? 1);

        WolfApi.Singleton.LobbyJoinEvent += OnJoinLobby;
        WolfApi.Singleton.LobbyLeaveEvent += OnLeaveLobby;

        AddChild(new ViewWatcher(Main.Singleton.Users, LoadPicture));
    }

    private async void LoadPicture()
    {
        if (string.IsNullOrEmpty(_lobby.IconPngPath)) return;
        var picture = await WolfApi.GetIcon(_lobby.IconPngPath);
        if (IsInstanceValid(this))
            LobbyIcon.Texture = picture;
    }

    public override void _ExitTree()
    {
        if (Engine.IsEditorHint())
            return;

        WolfApi.Singleton.LobbyJoinEvent -= OnJoinLobby;
        WolfApi.Singleton.LobbyLeaveEvent -= OnLeaveLobby;
    }

    public void Lift()
    {
        LobbyMainButton.SetAnchorsPreset(LayoutPreset.TopLeft);
        LobbyMainButton.Lift(GlobalPosition);
        LobbyMainButton.Size = Size;
        LobbyMainButton.MouseFilter = MouseFilterEnum.Ignore;
        UpdateSelected();
    }

    public void Lower()
    {
        LobbyMainButton.Lower();
        LobbyMainButton.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        LobbyMainButton.MouseFilter = MouseFilterEnum.Stop;
        UpdateSelected();
    }

    // The card stays selected while the focus is in its menu.
    private void UpdateSelected()
    {
        FocusRing.Visible = LobbyMainButton.HasFocus() || Menu.IsOpenFor(this);
    }

    private void OnJoinLobby(string lobbyId)
    {
        if (lobbyId == _lobby?.Id) AddPlayers(1);
    }

    private void OnLeaveLobby(string lobbyId)
    {
        if (lobbyId == _lobby?.Id) AddPlayers(-1);
    }

    private void AddPlayers(int count)
    {
        _playerCount += count;
        PlayerCountLabel.Text = _playerCount.ToString();
    }

    private void OpenMenu()
    {
        if (_lobby.Id is null) return;
        Menu.Open(this,
        [
            LobbyActions.JoinItem(this, _lobby, "Join", "Join session"),
            LobbyActions.StopItem(this, _lobby),
            new ContextMenu.Item("Close", Menu.Cancel)
        ]);
    }
}
