using Godot;
using Resources.WolfAPI;

namespace WolfUI;

/// <summary>
/// Shows the logo when Wolf-UI starts, which then moves to its place in the header while the profiles appear.
/// Waits until the user can see it, and until the profiles are loaded. Any button skips it.
/// </summary>
[GlobalClass]
public partial class StartupScreen : Control
{
    private enum Phase
    {
        Connecting,
        Intro,
        Holding,
        Reveal
    }

    // All times are in seconds.
    private const double MaxConnectingTime = 3;
    private const double DelayAfterConnecting = 0.5; // Wolf doesn't tell when the first picture has arrived.
    private const double IntroTime = 1.25;
    private const double RevealTime = 0.55;
    private const double PulseTime = 1.6;
    private const double MaxFrameTime = 0.05; // Loading can take long frames, which would skip a part.

    private const float LogoScale = 3.2f;
    private const float LogoCenterOffset = -40;
    private const float SubtitleOffset = 150; // From the center of the logo to the baseline.
    private const int SubtitleSize = 36;
    private const float PageOffset = 16;
    private const string Subtitle = "Games on Whales";

    private static readonly ILogger<StartupScreen> Logger = Main.GetLogger<StartupScreen>();

    [Export] private Texture2D _logo = null!;
    [Export] private Texture2D _wolf = null!;

    private Phase _phase = Phase.Connecting;
    private double _time; // Since the phase started.
    private double? _connectedTime;

    public override void _Ready()
    {
        Main.Singleton.HeaderLogo.Modulate = Colors.Transparent;
        Main.Singleton.HeaderLabel.Modulate = Colors.Transparent;
        Show();
        CheckSession();
    }

    // Without a session, there is no stream to wait for.
    private async void CheckSession()
    {
        var hasSession = await WolfApi.WatchStream();
        if (!hasSession && IsInstanceValid(this) && _phase == Phase.Connecting)
            Start(Phase.Intro);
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
        _time += Mathf.Min(delta, MaxFrameTime);
        switch (_phase)
        {
            case Phase.Connecting:
                if (WolfApi.IsStreamConnected)
                    _connectedTime ??= _time;
                if (_time < (_connectedTime + DelayAfterConnecting ?? MaxConnectingTime)) return;
                Logger.LogInformation("The user {0}", _connectedTime is { } time
                    ? $"was connected after {time:0.0} s"
                    : $"didn't seem to connect within {MaxConnectingTime} s");
                Start(Phase.Intro);
                break;
            case Phase.Intro when _time >= IntroTime:
                Start(Phase.Holding);
                break;
            case Phase.Reveal:
                ((UserList)Main.Singleton.UserList).Position = new Vector2(0, PageOffset * (1 - Progress(0.15, 0.4)));
                if (_time >= RevealTime)
                {
                    Finish();
                    return;
                }
                break;
        }
        if (_phase == Phase.Holding && ((UserList)Main.Singleton.UserList).IsLoaded)
            Start(Phase.Reveal);
        QueueRedraw();
    }

    /// <summary>Shows the page right away.</summary>
    public void Finish()
    {
        if (IsQueuedForDeletion()) return;
        Main.Singleton.HeaderLogo.Modulate = Colors.White;
        Main.Singleton.HeaderLabel.Modulate = Colors.White;
        ((UserList)Main.Singleton.UserList).Position = Vector2.Zero;
        Hide();
        QueueFree();
    }

    private void Start(Phase phase)
    {
        _phase = phase;
        _time = 0;
    }

    public override void _Draw()
    {
        var background = ((StyleBoxFlat)GetThemeStylebox("panel", "Panel")).BgColor;
        var reveal = _phase == Phase.Reveal;
        DrawRect(new Rect2(Vector2.Zero, Size), background with { A = reveal ? 1 - Progress(0.15, 0.4) : 1 });
        if (_phase == Phase.Connecting) return;

        // Everything is measured from its place in the header, where it ends up.
        var logo = Main.Singleton.HeaderLogo.GetGlobalRect();
        var label = Main.Singleton.HeaderLabel;
        var font = label.GetThemeFont("font");
        var fontSize = label.GetThemeFontSize("font_size");
        var name = label.Text;
        var nameWidth = font.GetStringSize(name, fontSize: fontSize).X;
        var nameOffset = new Vector2(label.GlobalPosition.X, label.GetGlobalRect().GetCenter().Y) - logo.Position;
        nameOffset.Y += (font.GetAscent(fontSize) - font.GetDescent(fontSize)) / 2;
        var fullSize = new Vector2(nameOffset.X + nameWidth, logo.Size.Y);

        var center = Size / 2 + new Vector2(0, LogoCenterOffset);
        var glide = reveal ? Progress(0, 0.45, Tween.EaseType.InOut) : 0;
        var scale = Mathf.Lerp(LogoScale, 1, glide);
        var position = (center - fullSize * LogoScale / 2).Lerp(logo.Position, glide);

        var intro = _phase == Phase.Intro;
        var isRisen = !intro || _time >= 0.6;
        var pulse = _phase == Phase.Holding ? 0.725f + 0.275f * Mathf.Cos((float)(_time / PulseTime * Mathf.Tau)) : 1;

        // The logo starts in the center, and makes place for the name.
        var logoOffset = intro ? (fullSize.X - logo.Size.X) / 2 * (1 - Progress(0.55, 0.3, Tween.EaseType.InOut)) : 0;
        var logoRect = new Rect2(position + new Vector2(logoOffset * scale, 0), logo.Size * scale);
        if (isRisen)
            DrawTextureRect(_logo, logoRect, false, Colors.White with { A = pulse });
        else
        {
            var moon = Progress(0, 0.3);
            var rise = (1 - Progress(0.2, 0.4)) * 0.75f * logoRect.Size.Y;
            DrawCircle(logoRect.GetCenter(), logoRect.Size.X / 2 * (0.9f + 0.1f * moon), Colors.White with { A = moon }, antialiased: true);
            DrawTextureRect(_wolf, new Rect2(logoRect.Position + new Vector2(0, rise), logoRect.Size), false, background);
        }

        var nameProgress = intro ? Progress(0.65, 0.25) : 1;
        var namePosition = position + (nameOffset + new Vector2(-10 * (1 - nameProgress), 0)) * scale;
        DrawText(font, namePosition, name, fontSize * scale, label.GetThemeColor("font_color") with { A = nameProgress * pulse });

        var subtitleAlpha = intro ? Progress(0.7, 0.25) : reveal ? 1 - Progress(0, 0.2) : 1;
        var subtitleFont = Main.Singleton.HeaderCount.GetThemeFont("font");
        var subtitleWidth = subtitleFont.GetStringSize(Subtitle, fontSize: SubtitleSize).X;
        DrawText(subtitleFont, center + new Vector2(-subtitleWidth / 2, SubtitleOffset), Subtitle, SubtitleSize,
            Main.Singleton.HeaderCount.GetThemeColor("font_color") with { A = subtitleAlpha });
    }

    // Scaling a whole font size keeps the text sharp at every size.
    private void DrawText(Font font, Vector2 position, string text, float size, Color color)
    {
        if (color.A <= 0) return;
        var wholeSize = Mathf.RoundToInt(size);
        DrawSetTransform(position, 0, Vector2.One * (size / wholeSize));
        DrawString(font, Vector2.Zero, text, fontSize: wholeSize, modulate: color);
        DrawSetTransform(Vector2.Zero);
    }

    // From 0 to 1 within a part of the current phase.
    private float Progress(double start, double duration, Tween.EaseType ease = Tween.EaseType.Out)
    {
        var time = Mathf.Clamp(_time - start, 0, duration);
        return (float)Tween.InterpolateValue(0f, 1f, time, duration, Tween.TransitionType.Cubic, ease);
    }
}
