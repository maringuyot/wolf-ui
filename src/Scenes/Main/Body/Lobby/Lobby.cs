using Godot;
using Resources.WolfAPI;
using System.Collections.Generic;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

[Tool, SceneAutoConfigure]
public partial class Lobby : Control, IRowItem, IMenuOwner
{
    public const int CardHeight = 136;
    public const int WideCard = 620;
    public const int NarrowCard = 500;

    private static ContextMenu Menu => (ContextMenu)Main.Singleton.ContextMenu;

    public Control FocusTarget => LobbyMainButton;

    public Rect2 MenuArea => GetGlobalRect();

    [Signal]
    private delegate void LobbyEnteredViewEventHandler();
    private bool _wasInView;
    private Resources.WolfAPI.Lobby _lobby;
    private int _playerCount;
#nullable disable
    private Lobby(){}
#nullable enable
    public static Lobby New(Resources.WolfAPI.Lobby lobby)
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
        CustomMinimumSize = new Vector2(narrow ? NarrowCard : WideCard, CardHeight);
        AppNameLabel.AddThemeFontSizeOverride("font_size", narrow ? 30 : 32);
        CreatorNameLabel.AddThemeFontSizeOverride("font_size", narrow ? 24 : 25);
        TextMargin.AddThemeConstantOverride("margin_left", narrow ? 24 : 26);
        TextMargin.AddThemeConstantOverride("margin_right", narrow ? 20 : 26);
        CountMargin.AddThemeConstantOverride("margin_left", narrow ? 8 : 10);
        CountMargin.AddThemeConstantOverride("margin_right", narrow ? 28 : 32);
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
        
        LobbyEnteredView += async () =>
        {
            if (_lobby?.IconPngPath is not null && _lobby.IconPngPath != "")
                LobbyIcon.Texture = await WolfApi.GetIcon(_lobby.IconPngPath);
        };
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
        LobbyMainButton.TopLevel = true;
        LobbyMainButton.ZIndex = 1;
        LobbyMainButton.SetAnchorsPreset(LayoutPreset.TopLeft);
        LobbyMainButton.Position = GlobalPosition;
        LobbyMainButton.Size = Size;
        LobbyMainButton.MouseFilter = MouseFilterEnum.Ignore;
        UpdateSelected();
    }

    public void Lower()
    {
        LobbyMainButton.TopLevel = false;
        LobbyMainButton.ZIndex = 0;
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

    public override void _Process(double delta)
    {
        if (Engine.IsEditorHint())
            return;

        var list = (UserList)Main.Singleton.UserList;
        if (_wasInView || !GetGlobalRect().Intersection(list.GetGlobalRect()).HasArea()) return;
        EmitSignalLobbyEnteredView();
        _wasInView = true;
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
