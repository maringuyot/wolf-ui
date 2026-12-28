using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

/// <summary>
/// The options of an app, session or profile, shown beside its tile while the rest of the screen is dimmed.
/// </summary>
[SceneAutoConfigure(GenerateNewMethod = false)]
public partial class AppMenu : Control
{
    /// <summary>An option that does something, or that opens a form below itself.</summary>
    public record Item(string Text, Action OnPressed, bool Enabled = true)
    {
        public Item(string text, MenuForm.Options form) : this(text, () => { }) => Form = form;

        public MenuForm.Options? Form { get; }
    }

    public record Notice(string Title, string Text, bool IsError = true);

    private static readonly Color TitleColor = new("ffffff");

    private const int Width = 480;
    private const int TileGap = 32;
    private const int BelowGap = 24;
    private const int SideMargin = 96;
    private const int FooterHeight = 76;
    private const int FooterGap = 16;

    private readonly List<Button> _buttons = [];
    private IReadOnlyList<Item> _items = [];
    private IMenuOwner? _owner;
    private Rect2 _area;
    private bool _opensLeft;
    private bool _isFormOnly;
    private int _openItem = -1;

    private MenuForm FormPart => (MenuForm)Form;
    private StartingPanel StartingPart => (StartingPanel)Starting;

    /// <summary>Raised after the menu closed.</summary>
    public event Action? Closed;

    /// <summary>True while the menu explains what went wrong, which shouldn't change until the user has read it.</summary>
    public bool IsShowingError { get; private set; }

    public bool IsOpenFor(IMenuOwner owner) => Visible && ReferenceEquals(_owner, owner);

    public override void _Ready()
    {
        AddToGroup(HoverFocus.MenuGroup);
        Hide();

        _buttons.AddRange(Items.GetChildren().OfType<Button>());
        for (var i = 0; i < _buttons.Count; i++)
        {
            var (button, index) = (_buttons[i], i);
            button.Pressed += () => OnItemPressed(index);
            button.FocusEntered += () => button.ThemeTypeVariation = "MenuItemSelected";
            button.FocusExited += () => button.ThemeTypeVariation = "MenuItem";
        }

        GuiInput += OnGuiInput;
        Resized += Place;
        Panel.MinimumSizeChanged += Place;
    }

    public override void _Process(double delta)
    {
        if (!Visible || Main.Singleton.IsPopupOpen) return;

        // The tile can still be scrolling into view, or move when others appear.
        if (_owner is GodotObject owner && IsInstanceValid(owner) && _owner.MenuArea != _area)
            Place();

        if (StartingPart.Visible)
        {
            Main.Singleton.AcceptHint.Visible = StartingPart.IsAppReady;
            Main.Singleton.AcceptHintLabel.Text = "Play now";
            Main.Singleton.CancelHintLabel.Text = "Don’t join";
            if (StartingPart.IsAppReady && InputActions.IsActionJustPressed("ui_cancel"))
            {
                SoundEffects.Play(SoundEffects.Sound.Back);
                StartingPart.DontJoin();
            }
            return;
        }

        Main.Singleton.CancelHintLabel.Text = FormPart.Visible ? "Back" : "Close";
        if (InputActions.IsActionJustPressed("ui_cancel"))
            GoBack();
    }

    public void Open(IMenuOwner owner, IReadOnlyList<Item> items, Notice? notice = null)
    {
        Show(owner);
        _isFormOnly = false;
        SetItems(items, notice);
        _buttons.First(b => b is { Visible: true, Disabled: false }).GrabFocus();
    }

    /// <summary>Opens a menu that explains what went wrong. Does nothing when its tile is gone.</summary>
    public void OpenError(IMenuOwner owner, Notice notice, params Item[] items)
    {
        if (owner is not Control control || !IsInstanceValid(control) || !control.IsVisibleInTree()) return;
        Open(owner, items, notice);
        IsShowingError = true;
        SoundEffects.Play(SoundEffects.Sound.Error);
    }

    /// <summary>Shows that an app is starting. The user can't close this until the app is ready.</summary>
    public void OpenStarting(IMenuOwner owner, string? appName)
    {
        Show(owner, StartingPanel.Width);
        Items.Hide();
        StartingPart.Open(appName);
        GetViewport().GuiReleaseFocus();
        Place();
    }

    /// <inheritdoc cref="StartingPanel.WaitForPlay"/>
    public Task<StartingPanel.Result> WaitForPlay(string? appName) => StartingPart.WaitForPlay(appName);

    /// <summary>Opens a menu that only has a form and a button to cancel it.</summary>
    public void OpenForm(IMenuOwner owner, string title, MenuForm.Options form)
    {
        Show(owner);
        _isFormOnly = true;
        SetItems([new Item("Cancel", Cancel)], null);
        Items.MoveChild(FormPart, Message.GetIndex() + 1);
        FormPart.Open(title, form, _buttons[0]);
    }

    /// <summary>Changes the options while the menu is open, keeping the selected one when it is still there.</summary>
    public void SetItems(IReadOnlyList<Item> items, Notice? notice)
    {
        // Don't interrupt someone typing a PIN when the options stay the same.
        if (_openItem >= 0 && items.Select(i => (i.Text, i.Enabled)).SequenceEqual(_items.Select(i => (i.Text, i.Enabled))))
            return;

        var hadForm = _openItem >= 0;
        var selected = _buttons.Find(b => b.HasFocus())?.Text;
        CloseForm(false);
        _items = items;

        Message.Visible = notice is not null;
        MessageTitle.Text = notice?.Title ?? "";
        if (notice?.IsError == false)
            MessageTitle.AddThemeColorOverride("font_color", TitleColor);
        else
            MessageTitle.RemoveThemeColorOverride("font_color");
        MessageText.Text = notice?.Text ?? "";

        var enabled = UpdateButtons();
        if (selected is not null || hadForm)
            (enabled.Find(b => b.Text == selected) ?? enabled[0]).GrabFocus();
        Place();
    }

    /// <summary>Closes the menu because the user doesn't want any of its options.</summary>
    public void Cancel()
    {
        SoundEffects.Play(SoundEffects.Sound.Back);
        Close();
    }

    public void Close()
    {
        if (!Visible) return;
        Hide();
        CloseForm(false);
        IsShowingError = false;
        Main.Singleton.CancelHintLabel.Text = "Close";
        Main.Singleton.AcceptHintLabel.Text = "Select";
        Main.Singleton.AcceptHint.Show();

        var owner = _owner;
        _owner = null;
        if (owner is Node node && IsInstanceValid(node) && node.IsInsideTree())
        {
            owner.Lower();
            owner.FocusTarget.GrabFocus();
        }

        // Last, because whoever waits for the app to be ready may open the menu again.
        StartingPart.Close();
        Closed?.Invoke();
    }

    // Closes one step at a time: the number pad, the form and then the menu.
    private void GoBack()
    {
        SoundEffects.Play(SoundEffects.Sound.Back);
        if (FormPart.Visible && FormPart.GoBack()) return;
        if (_openItem >= 0)
            CloseForm(true);
        else
            Close();
    }

    private void Show(IMenuOwner owner, int width = Width)
    {
        Close();
        _owner = owner;
        Items.Show();
        Panel.CustomMinimumSize = new Vector2(width, 0);
        var area = owner.MenuArea;
        _opensLeft = area.End.X + TileGap + Panel.CustomMinimumSize.X > Size.X - SideMargin;
        Show();
    }

    private void OnItemPressed(int index)
    {
        var item = _items[index];
        if (item.Form is null)
        {
            item.OnPressed();
            return;
        }

        _openItem = index;
        Items.MoveChild(FormPart, _buttons[index].GetIndex());
        FormPart.Open(item.Text, item.Form);
        UpdateButtons();
    }

    private void CloseForm(bool selectItem)
    {
        var index = _openItem;
        _openItem = -1;
        FormPart.Close();
        if (index < 0) return;
        UpdateButtons();
        if (selectItem)
            _buttons[index].GrabFocus();
    }

    // While a form is open it takes the place of its option, and the others can't be selected.
    private List<Button> UpdateButtons()
    {
        for (var i = 0; i < _buttons.Count; i++)
        {
            var item = i < _items.Count ? _items[i] : null;
            var isEnabled = item is { Enabled: true } && _openItem < 0;
            _buttons[i].Visible = item is not null && i != _openItem;
            _buttons[i].Disabled = !isEnabled;
            _buttons[i].FocusMode = isEnabled ? FocusModeEnum.All : FocusModeEnum.None;
            _buttons[i].Text = item?.Text ?? "";
            _buttons[i].Alignment = _isFormOnly ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        }

        var enabled = _buttons.Where(b => b is { Visible: true, Disabled: false }).ToList();
        for (var i = 0; i < enabled.Count; i++)
        {
            enabled[i].FocusNeighborTop = enabled[(i + enabled.Count - 1) % enabled.Count].GetPath();
            enabled[i].FocusNeighborBottom = enabled[(i + 1) % enabled.Count].GetPath();
            enabled[i].FocusNeighborLeft = enabled[i].FocusNeighborRight = enabled[i].GetPath();
        }
        return enabled;
    }

    // Beside the tile and level with its top, moved up only as far as needed to stay above the button hints.
    private void Place()
    {
        if (!Visible || _owner is not GodotObject owner || !IsInstanceValid(owner)) return;

        _owner.Lift();
        _area = _owner.MenuArea;
        Panel.Size = Vector2.Zero; // Shrinks to its content.

        if (_owner.OpensBelow)
        {
            Panel.Position = new Vector2(_area.End.X - Panel.Size.X, _area.End.Y + BelowGap);
            return;
        }

        var x = _opensLeft ? _area.Position.X - TileGap - Panel.Size.X : _area.End.X + TileGap;
        Panel.Position = new Vector2(
            Math.Clamp(x, FooterGap, Math.Max(FooterGap, Size.X - FooterGap - Panel.Size.X)),
            Math.Min(_area.Position.Y, Size.Y - FooterHeight - FooterGap - Panel.Size.Y));
    }

    private void OnGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }
            && !StartingPart.Visible)
            Cancel();
    }
}
