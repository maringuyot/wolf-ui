using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

/// <summary>
/// The part of a menu that opens below an option to ask for a PIN, a confirmation or both.
/// </summary>
[SceneAutoConfigure(GenerateNewMethod = false)]
public partial class MenuForm : PanelContainer
{
    /// <param name="ConfirmText">The text of the button that confirms the form.</param>
    /// <param name="OnConfirm">Gets the PIN, or null when there is none. Returns an error to show in the form, or null.</param>
    public record Options(string ConfirmText, Func<List<int>?, Task<string?>> OnConfirm)
    {
        /// <summary>An explanation shown above the PIN.</summary>
        public string? Text { get; init; }

        /// <summary>The label of the PIN box. No PIN is asked for when it is null.</summary>
        public string? PinLabel { get; init; }

        /// <summary>
        /// Set when the PIN is being chosen instead of checked: it can then be left out,
        /// is readable, and the number pad only opens when its box is pressed.
        /// </summary>
        public string? ConfirmTextWithoutPin { get; init; }

        /// <summary>Replaces the text of the button while waiting for Wolf.</summary>
        public string? BusyText { get; init; }

        public bool IsPinOptional => ConfirmTextWithoutPin is not null;
    }

    public const string IncorrectPin = "Incorrect PIN. Try again.";

    private const int MaxPinLength = 50;
    private const int KeyColumns = 3;
    private const int PinBoxWidth = 190;

    /// <param name="PinWidth">How many characters of the PIN fit.</param>
    /// <param name="SpacedPinWidth">How many fit with a space between them.</param>
    private record Layout(StringName Style, int SideMargin, int TitleSize, int PinBoxHeight, int KeyHeight, int PinWidth, int SpacedPinWidth);

    private static readonly Layout BelowOption = new("MenuSection", 20, 28, 60, 58, 9, 6);
    private static readonly Layout WholeMenu = new("ClearPanelContainer", 14, 32, 66, 62, 24, 14);

    private Options? _options;
    private List<Button> _keys = [];
    private Control? _below;
    private string _pin = "";
    private Layout _layout = BelowOption;
    private bool _isBusy;

    public override void _Ready()
    {
        _keys = Pad.GetChildren().OfType<Button>().ToList();
        foreach (var key in _keys)
        {
            key.Pressed += () => SoundEffects.Play(SoundEffects.Sound.Tick);
            if (key.Text.IsValidInt())
                key.Pressed += () => Type(key.Text);
        }
        ClearKey.Pressed += () => SetPin("");
        DeleteKey.Pressed += DeleteLast;

        PinBox.Pressed += OpenPad;
        PinBox.FocusEntered += UpdatePin;
        PinBox.FocusExited += UpdatePin;
        ConfirmButton.Pressed += Confirm;
    }

    /// <param name="title">The option the form belongs to.</param>
    /// <param name="options">What to ask for.</param>
    /// <param name="below">The control below the form, when it can be selected. The form then makes up the whole menu.</param>
    public void Open(string title, Options options, Control? below = null)
    {
        _options = options;
        _below = below;
        _isBusy = false;
        SetLayout(below is null ? BelowOption : WholeMenu);

        TitleLabel.Text = title;
        DescriptionLabel.Text = options.Text ?? "";
        DescriptionLabel.Visible = options.Text is not null;

        PinRow.Visible = options.PinLabel is not null;
        PinLabel.Text = options.PinLabel ?? "";
        OptionalLabel.Visible = options.IsPinOptional;
        PinBox.FocusMode = options.IsPinOptional ? FocusModeEnum.All : FocusModeEnum.None;
        Pad.Visible = options is { PinLabel: not null, IsPinOptional: false };
        SetPin("");
        UpdateNeighbors();
        Show();
        FocusFirst();
    }

    private void SetLayout(Layout layout)
    {
        _layout = layout;
        ThemeTypeVariation = layout.Style;
        Margin.AddThemeConstantOverride("margin_left", layout.SideMargin);
        Margin.AddThemeConstantOverride("margin_right", layout.SideMargin);
        TitleLabel.AddThemeFontSizeOverride("font_size", layout.TitleSize);

        // Without the label beside it, the PIN box takes the whole width.
        PinLabels.Visible = layout == BelowOption;
        PinBox.SizeFlagsHorizontal = PinLabels.Visible ? SizeFlags.ShrinkEnd : SizeFlags.ExpandFill;
        PinBox.CustomMinimumSize = new Vector2(PinBoxWidth, layout.PinBoxHeight);
        foreach (var key in _keys)
            key.CustomMinimumSize = new Vector2(0, layout.KeyHeight);
    }

    public void Close()
    {
        _options = null;
        _pin = "";
        Hide();
    }

    /// <summary>Closes the number pad when it can be closed on its own.</summary>
    /// <returns>False when the whole form should close instead.</returns>
    public bool GoBack()
    {
        if (_options is not { IsPinOptional: true } || !Pad.Visible) return false;
        Pad.Hide();
        UpdateNeighbors();
        UpdatePin();
        PinBox.GrabFocus();
        return true;
    }

    // Typing works wherever the highlight is. It then moves to the button that confirms, so that Enter doesn't add a digit.
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || _options?.PinLabel is null) return;
        if (@event is not InputEventKey { Pressed: true } key) return;

        if (key.Keycode == Key.Backspace)
            DeleteLast();
        else if (key is { Unicode: >= '0' and <= '9', Echo: false })
        {
            Type(((char)key.Unicode).ToString());
            ConfirmButton.GrabFocus();
        }
        else
            return;

        SoundEffects.Play(SoundEffects.Sound.Tick);
        GetViewport().SetInputAsHandled();
    }

    private void FocusFirst()
    {
        if (Pad.Visible)
            _keys[0].GrabFocus();
        else if (_options!.IsPinOptional)
            PinBox.GrabFocus();
        else
            ConfirmButton.GrabFocus();
    }

    private void OpenPad()
    {
        Pad.Show();
        UpdateNeighbors();
        UpdatePin();
        _keys[0].GrabFocus();
    }

    private void Type(string digit)
    {
        if (!_isBusy && _pin.Length < MaxPinLength)
            SetPin(_pin + digit);
    }

    private void DeleteLast() => SetPin(_pin[..Math.Max(_pin.Length - 1, 0)]);

    private void SetPin(string pin)
    {
        if (_isBusy) return;
        _pin = pin;
        ErrorRow.Hide();
        UpdatePin();
    }

    private void UpdatePin()
    {
        if (_options is null || _isBusy) return;

        var isEmpty = _pin.Length == 0;
        var shown = _options.IsPinOptional ? _pin : new string('•', _pin.Length);
        PinText.Text = isEmpty
            ? _options.IsPinOptional ? "None" : "Enter PIN"
            : Fit(shown);
        PinText.ThemeTypeVariation = isEmpty ? "PinTextEmpty" : "PinText";

        PinBox.ThemeTypeVariation = ErrorRow.Visible ? "PinBoxError"
            : Pad.Visible || PinBox.HasFocus() ? "PinBoxActive"
            : "PinBox";
        ConfirmButton.Text = isEmpty ? _options.ConfirmTextWithoutPin ?? _options.ConfirmText : _options.ConfirmText;
    }

    // Spaced out while there is room, then the last characters only.
    private string Fit(string pin)
    {
        return pin.Length <= _layout.SpacedPinWidth
            ? string.Join(' ', pin.ToCharArray())
            : pin[^Math.Min(pin.Length, _layout.PinWidth)..];
    }

    private void ShowError(string error)
    {
        SetPin("");
        ErrorLabel.Text = error;
        ErrorRow.Show();
        UpdatePin();
        FocusFirst();
        SoundEffects.Play(SoundEffects.Sound.Error);
    }

    private async void Confirm()
    {
        if (_isBusy || _options is not { } options) return;
        if (options is { PinLabel: not null, IsPinOptional: false } && _pin.Length == 0)
        {
            ShowError("Enter the PIN first.");
            return;
        }

        _isBusy = true;
        ConfirmButton.Text = options.BusyText ?? options.ConfirmText;
        string? error = null;
        try
        {
            error = await options.OnConfirm(_pin.Length == 0 ? null : _pin.Select(c => c - '0').ToList());
        }
        finally
        {
            if (IsStillOpen())
            {
                _isBusy = false;
                UpdatePin();
            }
        }

        if (error is not null && IsStillOpen())
            ShowError(error);
        return;

        // The form can be closed, or opened for something else, while waiting for Wolf.
        bool IsStillOpen() => IsInstanceValid(this) && ReferenceEquals(options, _options);
    }

    private void UpdateNeighbors()
    {
        var box = _options!.IsPinOptional ? PinBox : null;
        for (var i = 0; i < _keys.Count; i++)
        {
            var isFirst = i % KeyColumns == 0;
            var isLast = i % KeyColumns == KeyColumns - 1;
            _keys[i].SetHorizontalNeighbors(isFirst ? null : _keys[i - 1], isLast ? null : _keys[i + 1]);
            _keys[i].SetVerticalNeighbors(
                _keys.ElementAtOrDefault(i - KeyColumns) ?? box,
                _keys.ElementAtOrDefault(i + KeyColumns) ?? ConfirmButton);
        }

        PinBox.SetHorizontalNeighbors();
        PinBox.SetVerticalNeighbors(bottom: Pad.Visible ? _keys[KeyColumns - 1] : ConfirmButton);

        ConfirmButton.SetHorizontalNeighbors();
        ConfirmButton.SetVerticalNeighbors(Pad.Visible ? _keys[^2] : box, _below);

        _below?.SetHorizontalNeighbors();
        _below?.SetVerticalNeighbors(ConfirmButton);
    }
}
