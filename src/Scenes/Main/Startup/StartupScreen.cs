using Godot;
using Resources.WolfAPI;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

/// <summary>
/// Shows the logo when Wolf-UI starts, which then moves to its place in the header while the profiles appear.
/// Waits until the user can see it, and until the profiles are loaded. Any button skips it.
/// </summary>
[SceneAutoConfigure(GenerateNewMethod = false)]
public partial class StartupScreen : Control
{
    private static readonly StringName Intro = "intro";
    private static readonly StringName Waiting = "waiting";

    // All times are in seconds.
    private const double DelayAfterConnecting = 0.5; // Wolf doesn't tell when the first picture has arrived.
    private const double MaxFrameTime = 0.05; // Loading can take long frames, which would skip a part.
    private const double GlideTime = 0.45;
    private const double SubtitleFadeTime = 0.2;
    private const double PageDelay = 0.15;
    private const double PageFadeTime = 0.4;

    private const float PageOffset = 16;

    private static readonly ILogger<StartupScreen> Logger = Main.GetLogger<StartupScreen>();

    private static Header Header => Main.Singleton.Header;
    private static UserList Users => Main.Singleton.Users;

    private Tween? _reveal;

    public override void _Ready()
    {
        Header.Title.Modulate = Colors.Transparent;
        // The wolf has the color of the background, so it is only visible in front of the moon.
        Wolf.SelfModulate = ((StyleBoxFlat)Background.GetThemeStylebox("panel")).BgColor;
        Title.Hide();
        SubtitleLabel.Hide();
        Show();

        ConnectTimer.Timeout += PlayIntro;
        Animations.AnimationFinished += OnAnimationFinished;
        WolfApi.Singleton.StreamConnected += OnStreamConnected;
        Users.Loaded += OnUsersLoaded;
        CheckSession();
    }

    public override void _ExitTree()
    {
        WolfApi.Singleton.StreamConnected -= OnStreamConnected;
        Users.Loaded -= OnUsersLoaded;
    }

    public override void _Input(InputEvent @event)
    {
        var isPress = @event switch
        {
            InputEventJoypadMotion motion => Mathf.Abs(motion.AxisValue) > 0.5f,
            InputEventMouseMotion => false,
            _ => @event.IsPressed() && !@event.IsEcho()
        };
        if (!isPress) return;

        GetViewport().SetInputAsHandled();
        Finish();
    }

    public override void _Process(double delta)
    {
        var step = Mathf.Min(delta, MaxFrameTime);
        Animations.Advance(step);
        _reveal?.CustomStep(step);
    }

    /// <summary>Shows the page right away.</summary>
    public void Finish()
    {
        if (IsQueuedForDeletion()) return;
        _reveal?.Kill();
        Header.Title.Modulate = Colors.White;
        Users.Position = Vector2.Zero;
        Hide();
        QueueFree();
    }

    // The timer runs until the intro starts.
    private bool IsConnecting => !ConnectTimer.IsStopped();

    // Without a session, there is no stream to wait for.
    private async void CheckSession()
    {
        var hasSession = await WolfApi.WatchStream();
        if (!hasSession && IsInstanceValid(this) && IsConnecting)
            PlayIntro();
    }

    private void OnStreamConnected()
    {
        if (!IsConnecting) return;
        Logger.LogInformation("The user was connected after {0:0.0} s", ConnectTimer.WaitTime - ConnectTimer.TimeLeft);
        ConnectTimer.Start(DelayAfterConnecting);
    }

    private void PlayIntro()
    {
        ConnectTimer.Stop();
        Animations.Play(Intro);
        Animations.Advance(0);
        Title.Show();
        SubtitleLabel.Show();
    }

    private void OnAnimationFinished(StringName animation)
    {
        if (Users.IsLoaded)
            Reveal();
        else
            Animations.Play(Waiting);
    }

    private void OnUsersLoaded()
    {
        if (Animations.CurrentAnimation == Waiting)
            Reveal();
    }

    // The logo lands exactly on the one in the header, which then takes over.
    private void Reveal()
    {
        Animations.Stop(keepState: true);
        var target = Header.HeaderLogo.GetGlobalRect();
        Users.Position = new Vector2(0, PageOffset);

        _reveal = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _reveal.TweenProperty(Title, "global_position", target.Position, GlideTime).SetEase(Tween.EaseType.InOut);
        _reveal.TweenProperty(Title, "scale", target.Size / Logo.Size, GlideTime).SetEase(Tween.EaseType.InOut);
        _reveal.TweenProperty(Title, "modulate:a", 1, SubtitleFadeTime);
        _reveal.TweenProperty(SubtitleLabel, "modulate:a", 0, SubtitleFadeTime);
        _reveal.TweenProperty(Background, "modulate:a", 0, PageFadeTime).SetDelay(PageDelay);
        _reveal.TweenProperty(Users, "position:y", 0, PageFadeTime).SetDelay(PageDelay);
        _reveal.Finished += Finish;
        _reveal.Pause(); // Moves on in _Process.
    }
}
