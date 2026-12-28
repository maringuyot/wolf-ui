using System;
using Godot;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

/// <summary>The strip at the bottom of an app's artwork that tells what the app is doing.</summary>
[Tool, SceneAutoConfigure(GenerateNewMethod = false)]
public partial class AppStrip : ColorRect
{
    /// <summary>The colors to use. Each has a theme type with the same name after "Strip".</summary>
    public enum Style
    {
        Active,
        Neutral,
        Error
    }

    /// <param name="Spins">Whether the icon turns around.</param>
    /// <param name="IsLocked">Whether a lock is shown after the text.</param>
    /// <param name="Progress">Shown as a bar behind the text, in percent.</param>
    public record Content(
        string Text, Texture2D Icon, Style Style, bool Spins = false, bool IsLocked = false, double? Progress = null);

    private const double SpinnerTurnDuration = 1.1;
    private const double FadeDuration = 0.4;

    private Tween? _fade;

    public override void _Ready()
    {
        StripIcon.PivotOffset = StripIcon.CustomMinimumSize / 2;
        SetProcess(false);
    }

    public override void _Process(double delta)
    {
        StripIcon.Rotation += (float)(delta * Mathf.Tau / SpinnerTurnDuration);
    }

    /// <param name="content">Null hides the strip.</param>
    public void Update(Content? content)
    {
        _fade?.Kill();
        Modulate = Colors.White;
        Visible = content is not null;
        SetProcess(content is { Spins: true });
        if (content is null) return;

        var style = $"Strip{content.Style}";
        var textColor = GetThemeColor("font_color", style);
        Color = GetThemeColor("background", style);
        StripIcon.SelfModulate = StripLock.SelfModulate = textColor;
        StripLabel.AddThemeColorOverride("font_color", textColor);

        StripLabel.Text = content.Text;
        StripIcon.Texture = content.Icon;
        StripLock.Visible = content.IsLocked;
        StripProgress.Visible = content.Progress is not null;
        StripProgress.AnchorRight = (float)(content.Progress ?? 0) / 100;
        if (!content.Spins)
            StripIcon.Rotation = 0;
    }

    /// <summary>Fades out after some time, unless the strip shows something else by then.</summary>
    public void FadeOutAfter(double seconds, Action onFinished)
    {
        _fade = CreateTween();
        _fade.TweenInterval(seconds);
        _fade.TweenProperty(this, "modulate:a", 0f, FadeDuration);
        _fade.TweenCallback(Callable.From(onFinished));
    }
}
