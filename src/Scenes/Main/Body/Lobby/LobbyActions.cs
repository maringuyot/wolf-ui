using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Resources.WolfAPI;

namespace WolfUI;

/// <summary>The menu options to join and stop a session, shared by the profile screen and the app grid.</summary>
public static class LobbyActions
{
    private static readonly HashSet<string> Stopping = [];

    private static bool _isJoining;

    private static ContextMenu Menu => (ContextMenu)Main.Singleton.ContextMenu;

    /// <summary>True while a session is being stopped from here, so not by someone else.</summary>
    public static bool IsStopping(string lobbyId) => Stopping.Contains(lobbyId);

    public static bool HasEnded(ErrorResponse? response) =>
        HasError(response, "not found") || HasError(response, "Invalid lobby ID");

    public static ContextMenu.Item JoinItem(IMenuOwner owner, Resources.WolfAPI.Lobby lobby, string text, string confirmText)
    {
        if (!lobby.IsPinLocked)
            return new ContextMenu.Item(text, async void () =>
            {
                Menu.Close();
                await Join(owner, lobby, null);
            });

        return new ContextMenu.Item(text, new MenuForm.Options(confirmText, pin => Join(owner, lobby, pin))
        {
            PinLabel = "Session PIN",
            BusyText = "Connecting…"
        });
    }

    /// <summary>Asks for the PIN of the session, or else for the one of its owner, or else for a confirmation.
    /// The apps of a profile are only shown after entering its PIN, so it isn't asked for again there.</summary>
    public static ContextMenu.Item StopItem(IMenuOwner owner, Resources.WolfAPI.Lobby lobby)
    {
        var options = new MenuForm.Options("Stop session", pin => Stop(owner, lobby, pin))
        {
            Text = lobby.MultiUser ? $"This closes {lobby.Name} for everyone." : $"This closes {lobby.Name}.",
            BusyText = "Stopping…"
        };

        if (lobby.IsPinLocked)
            return new ContextMenu.Item("Stop", options with { PinLabel = "Session PIN" });

        // Wolf doesn't know about this PIN, so it is only checked here.
        var profile = (Main.Singleton.UserList as UserList)?.FindProfile(lobby.ProfileId ?? lobby.StartedByProfileId);
        if (owner is not App && profile?.Pin is { } ownerPin)
            return new ContextMenu.Item("Stop", options with
            {
                PinLabel = "Profile PIN",
                OnConfirm = async pin =>
                    pin!.SequenceEqual(ownerPin) ? await Stop(owner, lobby, null) : MenuForm.IncorrectPin
            });

        return new ContextMenu.Item("Stop", options);
    }

    /// <returns>An error to show next to the PIN, or null.</returns>
    public static async Task<string?> Join(IMenuOwner owner, Resources.WolfAPI.Lobby lobby, List<int>? pin)
    {
        if (_isJoining) return null;
        _isJoining = true;
        var response = await WolfApi.JoinLobby(lobby.Id!, WolfApi.SessionId, pin);
        _isJoining = false;

        if (HasError(response, "PIN")) return MenuForm.IncorrectPin;
        CloseMenu(owner);
        if (response is not { Success: true } && WolfApi.IsReachable)
            ShowJoinError(owner, lobby, pin, response);
        return null;
    }

    public static void ShowJoinError(IMenuOwner owner, Resources.WolfAPI.Lobby lobby, List<int>? pin, ErrorResponse? response)
    {
        if (HasEnded(response))
        {
            ShowEnded(owner, lobby.Name);
            _ = WolfApi.WaitUntilStopped(lobby.Id!); // Removes it from the screen.
            return;
        }

        var retry = new ContextMenu.Item("Try again", async void () =>
        {
            Menu.Close();
            await Join(owner, lobby, pin);
        });
        var isFull = HasError(response, "full");
        var notice = isFull
            ? new ContextMenu.Notice("Already in use", $"{lobby.Name} is open on another device. Leave it there, or stop it here.")
            : new ContextMenu.Notice($"Couldn’t connect to {lobby.Name}", "The session didn’t respond.");

        if (isFull)
            Menu.OpenError(owner, notice, retry, StopItem(owner, lobby), CloseItem(owner));
        else
            Menu.OpenError(owner, notice, retry, CloseItem(owner));
    }

    public static void ShowEnded(IMenuOwner owner, string? name)
    {
        Menu.OpenError(owner, new ContextMenu.Notice("This session has ended", $"{name} was closed before you could join."),
            new ContextMenu.Item("OK", Menu.Cancel));
    }

    // Wolf accepts the request before the session is gone, so this also waits for that.
    private static async Task<string?> Stop(IMenuOwner owner, Resources.WolfAPI.Lobby lobby, List<int>? pin)
    {
        var id = lobby.Id!;
        if (!Stopping.Add(id)) return null;
        var response = await WolfApi.StopLobby(id, pin);
        var isStopped = (response is { Success: true } || HasEnded(response)) && await WolfApi.WaitUntilStopped(id);
        Stopping.Remove(id);

        if (HasError(response, "PIN")) return MenuForm.IncorrectPin;

        CloseMenu(owner);
        if (isStopped || !WolfApi.IsReachable || Menu.Visible) return null; // Visible for something else by now.

        Menu.OpenError(owner, new ContextMenu.Notice($"Couldn’t stop {lobby.Name}", "The session is still running."),
            new ContextMenu.Item("Try again", async void () =>
            {
                Menu.Close();
                await Stop(owner, lobby, pin);
            }),
            CloseItem(owner));
        return null;
    }

    private static bool HasError(ErrorResponse? response, string text) =>
        response is { Success: false } && response.Error?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;

    private static ContextMenu.Item CloseItem(IMenuOwner owner) => new(owner is App ? "Cancel" : "Close", Menu.Cancel);

    private static void CloseMenu(IMenuOwner owner)
    {
        if (Menu.IsOpenFor(owner))
            Menu.Close();
    }
}
