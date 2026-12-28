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

    private static readonly Color PinColor = new("ffffff");
    private static readonly Color PlaceholderColor = new("7d8a91");

    /// <summary>Raised when the header of the form is clicked.</summary>
    public event Action? HeaderPressed;

    private Options? _options;
    private List<Button> _keys = [];
    private Control? _below;
    private string _pin = "";
    private bool _isStandalone;
    private bool _isBusy;

    public override void _Ready()
    {
        _keys = Pad.GetChildren().OfType<Button>().ToList();
        foreach (var key in _keys)
        {
            if (key.Text.IsValidInt())
                key.Pressed += () => Type(key.Text);
        }
        ClearKey.Pressed += () => SetPin("");
        DeleteKey.Pressed += DeleteLast;

        PinBox.Pressed += OpenPad;
        PinBox.FocusEntered += UpdatePin;
        PinBox.FocusExited += UpdatePin;
        ConfirmButton.Pressed += Confirm;
        Header.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && !_isStandalone)
                HeaderPressed?.Invoke();
        };
    }

    /// <param name="title">The option the form belongs to.</param>
    /// <param name="options">What to ask for.</param>
    /// <param name="below">The control below the form, when it can be selected. The form then makes up the whole menu.</param>
    public void Open(string title, Options options, Control? below = null)
    {
        _options = options;
        _below = below;
        _isStandalone = below is not null;
        _isBusy = false;

        ThemeTypeVariation = _isStandalone ? "ClearPanelContainer" : "MenuSection";
        foreach (var side in new[] { "margin_left", "margin_right" })
            Margin.AddThemeConstantOverride(side, _isStandalone ? 14 : 20);
        TitleLabel.Text = title;
        TitleLabel.AddThemeFontSizeOverride("font_size", _isStandalone ? 32 : 28);
        Chevron.Visible = !_isStandalone;

        DescriptionLabel.Text = options.Text ?? "";
        DescriptionLabel.Visible = options.Text is not null;

        PinRow.Visible = options.PinLabel is not null;
        PinLabels.Visible = !_isStandalone;
        PinLabel.Text = options.PinLabel ?? "";
        OptionalLabel.Visible = options.IsPinOptional;
        PinBox.FocusMode = options.IsPinOptional ? FocusModeEnum.All : FocusModeEnum.None;
        PinBox.SizeFlagsHorizontal = _isStandalone ? SizeFlags.ExpandFill : SizeFlags.ShrinkEnd;
        PinBox.CustomMinimumSize = new Vector2(190, _isStandalone ? 66 : 60);
        foreach (var key in _keys)
            key.CustomMinimumSize = new Vector2(0, _isStandalone ? 62 : 58);

        Pad.Visible = options is { PinLabel: not null, IsPinOptional: false };
        SetPin("");
        UpdateNeighbors();
        Show();
        FocusFirst();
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
        if (!IsVisibleInTree() || _options?.PinLabel is null || Main.Singleton.IsPopupOpen) return;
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
        PinText.SelfModulate = isEmpty ? PlaceholderColor : PinColor;

        PinBox.ThemeTypeVariation = ErrorRow.Visible ? "PinBoxError"
            : Pad.Visible || PinBox.HasFocus() ? "PinBoxActive"
            : "PinBox";
        ConfirmButton.Text = isEmpty ? _options.ConfirmTextWithoutPin ?? _options.ConfirmText : _options.ConfirmText;
    }

    // Spaced out while there is room, then the last characters only.
    private string Fit(string pin)
    {
        var (spaced, total) = _isStandalone ? (14, 24) : (6, 9);
        return pin.Length <= spaced ? string.Join(' ', pin.ToCharArray()) : pin[^Math.Min(pin.Length, total)..];
    }

    private void ShowError(string error)
    {
        SetPin("");
        ErrorLabel.Text = error;
        ErrorRow.Show();
        UpdatePin();
        FocusFirst();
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
        var error = await options.OnConfirm(_pin.Length == 0 ? null : _pin.Select(c => c - '0').ToList());

        // The form can be closed, or opened for something else, while waiting for Wolf.
        if (!IsInstanceValid(this) || !ReferenceEquals(options, _options)) return;
        _isBusy = false;
        UpdatePin();
        if (error is not null)
            ShowError(error);
    }

    private void UpdateNeighbors()
    {
        var hasBox = _options!.IsPinOptional;
        for (var i = 0; i < _keys.Count; i++)
        {
            var column = i % KeyColumns;
            var above = i >= KeyColumns ? _keys[i - KeyColumns] : hasBox ? PinBox : _keys[i];
            var below = i + KeyColumns < _keys.Count ? _keys[i + KeyColumns] : ConfirmButton;
            SetNeighbors(_keys[i], above, below,
                _keys[column == 0 ? i : i - 1], _keys[column == KeyColumns - 1 ? i : i + 1]);
        }

        SetNeighbors(PinBox, PinBox, Pad.Visible ? _keys[KeyColumns - 1] : ConfirmButton, PinBox, PinBox);

        var aboveConfirm = Pad.Visible ? _keys[^2] : hasBox ? PinBox : ConfirmButton;
        SetNeighbors(ConfirmButton, aboveConfirm, _below ?? ConfirmButton, ConfirmButton, ConfirmButton);
        if (_below is not null)
            SetNeighbors(_below, ConfirmButton, _below, _below, _below);
    }

    private static void SetNeighbors(Control control, Control top, Control bottom, Control left, Control right)
    {
        control.FocusNeighborTop = top.GetPath();
        control.FocusNeighborBottom = bottom.GetPath();
        control.FocusNeighborLeft = left.GetPath();
        control.FocusNeighborRight = right.GetPath();
    }
}
