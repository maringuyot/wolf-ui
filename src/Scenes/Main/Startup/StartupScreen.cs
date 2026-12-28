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

    /// <summary>A part of a phase, from when it started.</summary>
    private readonly record struct Span(double Start, double Duration);

    // During the intro.
    private static readonly Span MoonAppears = new(0, 0.3);
    private static readonly Span WolfRises = new(0.2, 0.4);
    private static readonly Span LogoMakesPlace = new(0.55, 0.3);
    private static readonly Span NameAppears = new(0.65, 0.25);
    private static readonly Span SubtitleAppears = new(0.7, 0.25);

    // During the reveal.
    private static readonly Span TitleGlides = new(0, 0.45);
    private static readonly Span SubtitleLeaves = new(0, 0.2);
    private static readonly Span PageAppears = new(0.15, 0.4);

    private const float PulseDepth = 0.55f; // How much of the logo fades away while waiting.
    private const float MoonStartScale = 0.9f;
    private const float WolfStartDepth = 0.75f; // Of the height of the logo.
    private const float NameSlide = 10;
    private const float LogoScale = 3.2f;
    private const float LogoCenterOffset = -40;
    private const float SubtitleOffset = 150; // From the center of the logo to the baseline.
    private const int SubtitleSize = 36;
    private const float PageOffset = 16;
    private const string Subtitle = "Games on Whales";

    private static readonly ILogger<StartupScreen> Logger = Main.GetLogger<StartupScreen>();

    [Export] private Texture2D _logo = null!;
    [Export] private Texture2D _wolf = null!;

    private static Header Header => Main.Singleton.Header;

    private Phase _phase = Phase.Connecting;
    private double _time; // Since the phase started.
    private double? _connectedTime;

    public override void _Ready()
    {
        Header.Title.Modulate = Colors.Transparent;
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
                Main.Singleton.Users.Position = new Vector2(0, PageOffset * (1 - Progress(PageAppears)));
                if (_time >= RevealTime)
                {
                    Finish();
                    return;
                }
                break;
        }

        if (_phase == Phase.Holding && Main.Singleton.Users.IsLoaded)
            Start(Phase.Reveal);
        QueueRedraw();
    }

    /// <summary>Shows the page right away.</summary>
    public void Finish()
    {
        if (IsQueuedForDeletion()) return;
        Header.Title.Modulate = Colors.White;
        Main.Singleton.Users.Position = Vector2.Zero;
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
        var reveal = _phase == Phase.Reveal;
        var background = ((StyleBoxFlat)GetThemeStylebox("panel", "Panel")).BgColor;
        DrawRect(new Rect2(Vector2.Zero, Size), background with { A = reveal ? 1 - Progress(PageAppears) : 1 });
        if (_phase == Phase.Connecting) return;

        var pulse = _phase == Phase.Holding
            ? 1 - PulseDepth * (1 - Mathf.Cos((float)(_time / PulseTime * Mathf.Tau))) / 2
            : 1;
        var title = MeasureTitle(reveal ? Progress(TitleGlides, Tween.EaseType.InOut) : 0);
        DrawLogo(title, background, pulse);
        DrawName(title, pulse);
        DrawSubtitle();
    }

    /// <summary>Where the logo and name are now.</summary>
    /// <param name="Baseline">Where the name starts, measured from the position before scaling.</param>
    /// <param name="Size">Of the logo and name together, before scaling.</param>
    private readonly record struct Title(Vector2 Position, float Scale, Vector2 LogoSize, Vector2 Baseline, Vector2 Size);

    // Everything is measured from its place in the header, where it ends up.
    private Title MeasureTitle(float glide)
    {
        var logo = Header.HeaderLogo.GetGlobalRect();
        var label = Header.HeaderLabel;
        var font = label.GetThemeFont("font");
        var fontSize = label.GetThemeFontSize("font_size");

        var baseline = new Vector2(label.GlobalPosition.X, label.GetGlobalRect().GetCenter().Y) - logo.Position;
        baseline.Y += (font.GetAscent(fontSize) - font.GetDescent(fontSize)) / 2;
        var size = new Vector2(baseline.X + font.GetStringSize(label.Text, fontSize: fontSize).X, logo.Size.Y);

        var start = Center - size * LogoScale / 2;
        return new Title(start.Lerp(logo.Position, glide), Mathf.Lerp(LogoScale, 1, glide), logo.Size, baseline, size);
    }

    // The logo starts in the center, and makes place for the name.
    private void DrawLogo(Title title, Color background, float opacity)
    {
        var intro = _phase == Phase.Intro;
        var offset = intro
            ? (title.Size.X - title.LogoSize.X) / 2 * (1 - Progress(LogoMakesPlace, Tween.EaseType.InOut))
            : 0;
        var rect = new Rect2(title.Position + new Vector2(offset * title.Scale, 0), title.LogoSize * title.Scale);

        if (!intro || _time >= WolfRises.Start + WolfRises.Duration)
        {
            DrawTextureRect(_logo, rect, false, Colors.White with { A = opacity });
            return;
        }

        // The wolf has the color of the background, so it is only visible in front of the moon.
        var moon = Progress(MoonAppears);
        var radius = rect.Size.X / 2 * Mathf.Lerp(MoonStartScale, 1, moon);
        DrawCircle(rect.GetCenter(), radius, Colors.White with { A = moon }, antialiased: true);
        var depth = (1 - Progress(WolfRises)) * WolfStartDepth * rect.Size.Y;
        DrawTextureRect(_wolf, new Rect2(rect.Position + new Vector2(0, depth), rect.Size), false, background);
    }

    private void DrawName(Title title, float opacity)
    {
        var label = Header.HeaderLabel;
        var progress = _phase == Phase.Intro ? Progress(NameAppears) : 1;
        var offset = new Vector2(-NameSlide * (1 - progress), 0);
        DrawText(label.GetThemeFont("font"), title.Position + (title.Baseline + offset) * title.Scale, label.Text,
            label.GetThemeFontSize("font_size") * title.Scale, label.GetThemeColor("font_color") with { A = progress * opacity });
    }

    private void DrawSubtitle()
    {
        var opacity = _phase switch
        {
            Phase.Intro => Progress(SubtitleAppears),
            Phase.Reveal => 1 - Progress(SubtitleLeaves),
            _ => 1
        };
        var font = Header.HeaderCount.GetThemeFont("font");
        var width = font.GetStringSize(Subtitle, fontSize: SubtitleSize).X;
        DrawText(font, Center + new Vector2(-width / 2, SubtitleOffset), Subtitle, SubtitleSize,
            Header.HeaderCount.GetThemeColor("font_color") with { A = opacity });
    }

    private Vector2 Center => Size / 2 + new Vector2(0, LogoCenterOffset);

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
    private float Progress(Span span, Tween.EaseType ease = Tween.EaseType.Out)
    {
        var time = Mathf.Clamp(_time - span.Start, 0, span.Duration);
        return (float)Tween.InterpolateValue(0f, 1f, time, span.Duration, Tween.TransitionType.Cubic, ease);
    }
}
