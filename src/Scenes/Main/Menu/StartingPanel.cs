using System;
using System.Threading.Tasks;
using Godot;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

/// <summary>
/// Shown while an app is starting. It explains how to come back, so it stays for a countdown once the app is ready.
/// </summary>
[SceneAutoConfigure(GenerateNewMethod = false)]
public partial class StartingPanel : MarginContainer
{
    /// <summary>How the countdown ended. It's closed when the session stops or Wolf can't be reached.</summary>
    public enum Result
    {
        Play,
        DontJoin,
        Closed
    }

    public const int Width = 600;

    private const double CountdownDuration = 5;

    private double _timeLeft;
    private TaskCompletionSource<Result>? _ready;

    public bool IsAppReady => _ready is not null;

    public override void _Ready()
    {
        PlayButton.Pressed += () => Finish(Result.Play);

        PlayButton.SetVerticalNeighbors();
        PlayButton.SetHorizontalNeighbors();
    }

    public override void _Process(double delta)
    {
        if (!IsAppReady) return;

        _timeLeft -= delta;
        if (_timeLeft <= 0)
            Finish(Result.Play);
        else
            UpdateCountdown();
    }

    public void Open(string? appName)
    {
        TitleLabel.Text = $"Starting {appName}…";
        SubtitleLabel.Text = "This can take up to 20 seconds.";
        PlayButton.Hide();

        Show();
    }

    /// <summary>Counts down now that the app is ready, until it ends or the user wants to play.</summary>
    public Task<Result> WaitForPlay(string? appName)
    {
        if (!Visible) return Task.FromResult(Result.Closed);

        _ready = new TaskCompletionSource<Result>();
        _timeLeft = CountdownDuration;
        TitleLabel.Text = $"{appName} is ready";
        UpdateCountdown();
        PlayButton.Show();
        PlayButton.GrabFocus();
        SoundEffects.Play(SoundEffects.Sound.Ready);
        return _ready.Task;
    }

    /// <summary>Ends the countdown without joining. The app keeps running.</summary>
    public void DontJoin() => Finish(Result.DontJoin);

    public void Close()
    {
        Hide();
        Finish(Result.Closed);
    }

    private void UpdateCountdown()
    {
        var seconds = (int)Math.Ceiling(_timeLeft);
        SubtitleLabel.Text = seconds == 1 ? "Opening in 1 second…" : $"Opening in {seconds} seconds…";
    }

    private void Finish(Result result)
    {
        var ready = _ready;
        _ready = null;
        ready?.TrySetResult(result);
    }
}
