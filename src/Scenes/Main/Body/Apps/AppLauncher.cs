using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Resources.WolfAPI;
using LobbyInfo = Resources.WolfAPI.Lobby;

namespace WolfUI;

/// <summary>
/// Starts an app: creates its session, waits until it is ready and lets the user join it.
/// The menu shows how that goes, beside the tile of the app.
/// </summary>
public sealed class AppLauncher(App app)
{
    public enum Phase
    {
        None,
        Starting,
        Ready,

        /// <summary>Stays until the user tries again or dismisses it.</summary>
        Failed
    }

    /// <param name="Pin">What others need to join, or null when they don't need one.</param>
    public record Options(bool Coop, List<int>? Pin);

    /// <param name="Answer">Closed when the app never got ready.</param>
    /// <param name="Joined">Only matters when the user wanted to play.</param>
    private record Outcome(string? LobbyId, StartingPanel.Result Answer, LobbyResult Joined);

    private static readonly ILogger<AppLauncher> Logger = Main.GetLogger<AppLauncher>();

    private Options _options = new(false, null);
    private Task _cleanup = Task.CompletedTask;

    /// <summary>Raised when <see cref="CurrentPhase"/> has changed.</summary>
    public event Action? Changed;

    public Phase CurrentPhase { get; private set; }

    /// <summary>True from the moment the app is started until the user has joined it or it failed.</summary>
    public bool IsBusy { get; private set; }

    private static ContextMenu Menu => Main.Singleton.Menu;

    /// <summary>Starts the app again in the same way.</summary>
    public void Retry() => Start(_options);

    /// <summary>Forgets that the app couldn't start.</summary>
    public void DismissFailure() => SetPhase(Phase.None);

    public async void Start(Options options)
    {
        if (IsBusy) return;
        IsBusy = true;
        var outcome = new Outcome(null, StartingPanel.Result.Closed, LobbyResult.Failed);
        try
        {
            outcome = await Launch(options);
        }
        catch (Exception e)
        {
            Logger.LogError("Starting {0} failed: {1}", app.Title ?? "", e);
        }
        finally
        {
            IsBusy = false;
        }

        if (app.IsPresent)
            ShowOutcome(outcome);
    }

    private async Task<Outcome> Launch(Options options)
    {
        var previousPin = _options.Pin;
        _options = options;
        SetPhase(Phase.Starting);
        Menu.OpenStarting(app, app.Title);

        // Only waited for once, so that a failed cleanup doesn't also fail the next tries.
        var cleanup = _cleanup;
        _cleanup = Task.CompletedTask;
        await cleanup;
        if (app.RunningLobby?.Id is { } leftover)
            await StopLeftover(leftover, previousPin);

        var lobbyId = await CreateLobby(options);
        if (lobbyId is null || !app.IsPresent)
            return new Outcome(lobbyId, StartingPanel.Result.Closed, LobbyResult.Failed);

        SetPhase(Phase.Ready);
        var answer = await Menu.WaitForPlay(app.Title);
        var joined = answer == StartingPanel.Result.Play
            ? await WolfApi.JoinLobby(lobbyId, WolfApi.SessionId, options.Pin)
            : LobbyResult.Success;
        return new Outcome(lobbyId, answer, joined);
    }

    private void ShowOutcome(Outcome outcome)
    {
        if (!WolfApi.IsReachable) // Another screen explains that.
        {
            SetPhase(Phase.None);
            return;
        }

        if (outcome.Answer == StartingPanel.Result.Closed || outcome.Joined == LobbyResult.Ended)
        {
            ShowFailure();
            return;
        }

        SetPhase(Phase.None);
        CloseMenu();
        if (outcome.Answer == StartingPanel.Result.Play && outcome.Joined != LobbyResult.Success)
            LobbyActions.ShowJoinError(app, GetLobby(outcome.LobbyId), _options.Pin, outcome.Joined);
    }

    private void ShowFailure()
    {
        // Wolf can keep a session that never got ready, which would be in the way when trying again.
        if (app.RunningLobby?.Id is { } leftover)
            _cleanup = StopLeftover(leftover, _options.Pin);

        CloseMenu();
        SetPhase(Phase.Failed);
        app.OpenMenu();
        SoundEffects.Play(SoundEffects.Sound.Error);
    }

    private void SetPhase(Phase phase)
    {
        CurrentPhase = phase;
        Changed?.Invoke();
    }

    private void CloseMenu()
    {
        if (Menu.IsOpenFor(app))
            Menu.Close();
    }

    // Wolf may not have reported the new session yet.
    private LobbyInfo GetLobby(string? id) => app.RunningLobby ?? new LobbyInfo
    {
        Id = id, Name = app.Title, MultiUser = _options.Coop, Pin = _options.Pin
    };

    private static async Task StopLeftover(string lobbyId, List<int>? pin)
    {
        if (await WolfApi.StopLobby(lobbyId, pin) == LobbyResult.Success)
            await WolfApi.WaitUntilStopped(lobbyId);
    }

    /// <returns>The ID of the new lobby, or null when the app didn't start.</returns>
    private async Task<string?> CreateLobby(Options options)
    {
        if (app.Runner?.Name is null) return null;

        var session = await WolfApi.GetSession();
        if (session?.ClientSettings is null) return null;

        return await WolfApi.CreateLobby(new LobbyInfo
        {
            ProfileId = WolfApi.ActiveProfile.Id,
            Name = app.Title,
            MultiUser = options.Coop,
            Pin = options.Pin,
            IconPngPath = WolfApi.GetIconPath(app),
            StopWhenEveryoneLeaves = false,
            RunnerStateFolder = app.StateFolder,
            Runner = app.Runner,
            VideoSettings = new VideoSettings
            {
                Width = session.VideoWidth,
                Height = session.VideoHeight,
                RefreshRate = session.VideoRefreshRate,
                RunnerRenderNode = app.RenderNode,
                WaylandRenderNode = app.RenderNode,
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
