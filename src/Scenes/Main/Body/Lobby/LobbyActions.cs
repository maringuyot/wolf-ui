using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Resources.WolfAPI;

namespace WolfUI;

/// <summary>The menu options to join and stop a session, shared by the profile screen and the app grid.</summary>
public static class LobbyActions
{
    private static bool _isJoining;

    private static AppMenu Menu => (AppMenu)Main.Singleton.AppMenu;

    public static AppMenu.Item JoinItem(IMenuOwner owner, Resources.WolfAPI.Lobby lobby, string text, string confirmText)
    {
        if (!lobby.IsPinLocked)
            return new AppMenu.Item(text, async void () =>
            {
                Menu.Close();
                await Join(owner, lobby.Id!, lobby.Name, null);
            });

        return new AppMenu.Item(text, new MenuForm.Options(confirmText, pin => Join(owner, lobby.Id!, lobby.Name, pin))
        {
            PinLabel = "Session PIN"
        });
    }

    /// <summary>Asks for the PIN of the session, or else for the one of its owner, or else for a confirmation.</summary>
    public static AppMenu.Item StopItem(IMenuOwner owner, Resources.WolfAPI.Lobby lobby)
    {
        var text = lobby.MultiUser ? $"This closes {lobby.Name} for everyone." : $"This closes {lobby.Name}.";

        if (lobby.IsPinLocked)
            return new AppMenu.Item("Stop", new MenuForm.Options("Stop session", pin => Stop(owner, lobby, pin))
            {
                Text = text,
                PinLabel = "Session PIN"
            });

        // Wolf doesn't know about this PIN, so it is only checked here.
        var profile = (Main.Singleton.UserList as UserList)?.FindProfile(lobby.ProfileId ?? lobby.StartedByProfileId);
        if (profile?.Pin is { } ownerPin)
            return new AppMenu.Item("Stop", new MenuForm.Options("Stop session", async pin =>
                pin!.SequenceEqual(ownerPin) ? await Stop(owner, lobby, null) : MenuForm.IncorrectPin)
            {
                Text = text,
                PinLabel = "Profile PIN"
            });

        return new AppMenu.Item("Stop", new MenuForm.Options("Stop session", _ => Stop(owner, lobby, null)) { Text = text });
    }

    /// <returns>An error to show next to the PIN, or null.</returns>
    public static async Task<string?> Join(IMenuOwner owner, string lobbyId, string? name, List<int>? pin)
    {
        if (_isJoining) return null;
        _isJoining = true;
        var response = await WolfApi.JoinLobby(lobbyId, WolfApi.SessionId, pin);
        _isJoining = false;
        return await Finish(owner, response, $"Couldn’t connect to {name}");
    }

    // The session disappears once Wolf reports it as stopped.
    private static async Task<string?> Stop(IMenuOwner owner, Resources.WolfAPI.Lobby lobby, List<int>? pin)
    {
        var response = await WolfApi.StopLobby(lobby.Id!, pin);
        return await Finish(owner, response, $"Couldn’t stop {lobby.Name}");
    }

    private static async Task<string?> Finish(IMenuOwner owner, ErrorResponse? response, string errorTitle)
    {
        var error = response is { Success: false } ? response.Error ?? "" : null;
        if (error?.Contains("PIN", StringComparison.OrdinalIgnoreCase) == true)
            return MenuForm.IncorrectPin;

        if (Menu.IsOpenFor(owner))
            Menu.Close();
        if (error is not null)
            await QuestionDialogue.OpenDialogue(errorTitle, error, new Dictionary<string, bool> { { "OK", true } });
        return null;
    }
}
