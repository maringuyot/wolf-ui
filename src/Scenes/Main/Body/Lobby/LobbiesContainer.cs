using System.Collections.Generic;
using System.Linq;
using Godot;
using Resources.WolfAPI;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

[Tool][SceneAutoConfigure]
public partial class LobbiesContainer : VBoxContainer
{
    private const int Separation = 24;

    private static readonly ILogger<LobbiesContainer> Logger = Main.GetLogger<LobbiesContainer>();

    private Dictionary<string, string> _profileNames = [];

    public ScrollRow Row => (ScrollRow)LobbiesRow;

    public override async void _Ready()
    {
        Row.SetSeparation(Separation);
        Row.SetArrowCenter(ScrollRow.VerticalPadding + Lobby.CardHeight / 2f);
        Row.Resized += UpdateLayout;

        if (Engine.IsEditorHint())
        {
            EditorMockupReady();
            return;
        }

        Hide();

        WolfApi.Singleton.LobbyCreatedEvent += AddLobby;
        WolfApi.Singleton.LobbyStoppedEvent += OnLobbyStopped;

        var currLobbies = await WolfApi.GetLobbies();
        foreach (var lobby in currLobbies)
        {
            AddLobby(this, lobby);
        }
    }

    public override void _ExitTree()
    {
        if (Engine.IsEditorHint()) return;
        WolfApi.Singleton.LobbyCreatedEvent -= AddLobby;
        WolfApi.Singleton.LobbyStoppedEvent -= OnLobbyStopped;
    }

    /// <summary>Lobbies only know the ID of the profile that started them.</summary>
    public void SetProfileNames(IEnumerable<Profile> profiles)
    {
        _profileNames = profiles
            .Where(p => p is { Id: not null, ProfileName: not null })
            .GroupBy(p => p.Id!)
            .ToDictionary(g => g.Key, g => g.First().ProfileName!);

        foreach (var lobby in Row.RowItems.OfType<Lobby>())
            lobby.UpdateCreatorName(_profileNames);
    }

    private void EditorMockupReady()
    {
        for(var i = 0; i < 10; ++i)
        {
            var node = Lobby.Create();
            node.Name = $"{i}";
            Row.Items.AddChild(node);
        }
        UpdateLayout();
    }

    // Cards get narrower when they don't all fit. When that isn't enough, the row scrolls.
    private void UpdateLayout()
    {
        var lobbies = Row.RowItems.OfType<Lobby>().ToList();
        Visible = lobbies.Count > 0;

        var narrow = WidthOf(Lobby.WideCard) > Row.AvailableWidth;
        foreach (var lobby in lobbies)
            lobby.SetNarrow(narrow);

        CountLabel.Text = $"({lobbies.Count})";
        CountLabel.Visible = WidthOf(Lobby.NarrowCard) > Row.AvailableWidth;
        return;

        float WidthOf(int card) => lobbies.Count * (card + Separation) - Separation;
    }

    private void AddLobby(object? caller, Resources.WolfAPI.Lobby lobby)
    {
        if (lobby.Id is null || lobby.MultiUser == false)
            return;

        // A lobby created while the list was loading arrives twice.
        if (Row.RowItems.OfType<Lobby>().Any(l => l.Name == lobby.Id))
            return;

        var node = Lobby.New(lobby);
        node.UpdateCreatorName(_profileNames);
        Row.Items.AddChild(node);
        UpdateLayout();
    }

    private void OnLobbyStopped(object? caller, string lobbyId)
    {
        Logger.LogInformation("Lobby stopped {0}", lobbyId);

        var menu = (AppMenu)Main.Singleton.AppMenu;
        foreach (var node in Row.RowItems.OfType<Lobby>().Where(n => n.Name == lobbyId).ToList())
        {
            if (menu.IsOpenFor(node))
                menu.Close();
            Row.Items.RemoveChild(node);
            node.QueueFree();
        }
        UpdateLayout();
    }
}
