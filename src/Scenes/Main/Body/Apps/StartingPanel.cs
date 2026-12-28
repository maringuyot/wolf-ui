using System;
using System.Linq;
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
    public const int Width = 600;

    private const double CountdownDuration = 5;

    private double _timeLeft;
    private TaskCompletionSource<bool>? _ready;

    public bool IsAppReady => _ready is not null;

    public override void _Ready()
    {
        PlayButton.Pressed += () => Finish(true);

        var self = PlayButton.GetPath();
        PlayButton.FocusNeighborTop = PlayButton.FocusNeighborBottom = self;
        PlayButton.FocusNeighborLeft = PlayButton.FocusNeighborRight = self;
    }

    public override void _Process(double delta)
    {
        if (!IsAppReady) return;

        _timeLeft -= delta;
        if (_timeLeft <= 0)
            Finish(true);
        else
            UpdateCountdown();
    }

    public void Open(string? appName)
    {
        TitleLabel.Text = $"Starting {appName}…";
        SubtitleLabel.Text = "This can take up to 20 seconds.";
        PlayButton.Hide();

        string[] keys = Main.Singleton.controllerMap?.Controller switch
        {
            ControllerMap.ControllerType.PS => ["Options", "Up", "R1"],
            ControllerMap.ControllerType.Switch => ["Plus", "Up", "R"],
            _ => ["Start", "Up", "RB"]
        };
        var labels = ControllerKeys.GetChildren().OfType<PanelContainer>().Select(k => k.GetChild<Label>(0)).ToList();
        for (var i = 0; i < keys.Length; i++)
            labels[i].Text = keys[i];

        Show();
    }

    /// <summary>Counts down now that the app is ready, until it ends or the user wants to play.</summary>
    /// <returns>False when the panel was closed instead.</returns>
    public Task<bool> WaitForPlay(string? appName)
    {
        if (!Visible) return Task.FromResult(false);

        _ready = new TaskCompletionSource<bool>();
        _timeLeft = CountdownDuration;
        TitleLabel.Text = $"{appName} is ready";
        UpdateCountdown();
        PlayButton.Show();
        PlayButton.GrabFocus();
        return _ready.Task;
    }

    public void Close()
    {
        Hide();
        Finish(false);
    }

    private void UpdateCountdown()
    {
        var seconds = (int)Math.Ceiling(_timeLeft);
        SubtitleLabel.Text = seconds == 1 ? "Opening in 1 second…" : $"Opening in {seconds} seconds…";
    }

    private void Finish(bool play)
    {
        var ready = _ready;
        _ready = null;
        ready?.TrySetResult(play);
    }
}
