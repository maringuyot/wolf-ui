using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

/// <summary>
/// The options of an app, session or profile, shown beside its tile while the rest of the screen is dimmed.
/// </summary>
[SceneAutoConfigure(GenerateNewMethod = false)]
public partial class ContextMenu : Control
{
    /// <summary>An option that does something, or that opens a form below itself.</summary>
    public record Item(string Text, Action OnPressed, bool Enabled = true)
    {
        public Item(string text, MenuForm.Options form) : this(text, () => { }) => Form = form;

        public MenuForm.Options? Form { get; }
    }

    public record Notice(string Title, string Text, bool IsError = true);

    private const int Width = 480;
    private const int TileGap = 32;
    private const int BelowGap = 24;
    private const int ScreenGap = 16; // To the sides of the screen and to the button hints.

    [Export] private MenuOptions Options { get; set; } = null!;
    [Export] private StartingPanel Starting { get; set; } = null!;

    private IMenuOwner? _owner;
    private Rect2 _area;
    private bool _opensLeft;

    /// <summary>Raised after the menu closed.</summary>
    public event Action? Closed;

    /// <summary>True while the menu explains what went wrong, which shouldn't change until the user has read it.</summary>
    public bool IsShowingError { get; private set; }

    public ButtonHints Hints => Starting.Visible
        ? Starting.IsAppReady ? new ButtonHints("Play now", "Don’t join") : new ButtonHints(null, null)
        : new ButtonHints("Select", Options.IsFormOpen ? "Back" : "Close");

    public bool IsOpenFor(IMenuOwner owner) => Visible && ReferenceEquals(_owner, owner);

    public override void _Ready()
    {
        AddToGroup(HoverFocus.MenuGroup);
        Hide();

        GuiInput += OnGuiInput;
        Resized += Place;
        Panel.MinimumSizeChanged += Place;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;

        // The tile can still be scrolling into view, or move when others appear.
        if (_owner is GodotObject owner && IsInstanceValid(owner) && _owner.MenuArea != _area)
            Place();

        if (Starting.Visible)
        {
            if (Starting.IsAppReady && Input.IsActionJustPressed("ui_cancel"))
            {
                SoundEffects.Play(SoundEffects.Sound.Back);
                Starting.DontJoin();
            }
            return;
        }

        if (Input.IsActionJustPressed("ui_cancel"))
            GoBack();
    }

    public void Open(IMenuOwner owner, IReadOnlyList<Item> items, Notice? notice = null)
    {
        Show(owner);
        Options.Open(items, notice);
        Place();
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
        Options.Hide();
        Starting.Open(appName);
        GetViewport().GuiReleaseFocus();
        Place();
    }

    /// <inheritdoc cref="StartingPanel.WaitForPlay"/>
    public Task<StartingPanel.Result> WaitForPlay(string? appName) => Starting.WaitForPlay(appName);

    /// <summary>Opens a menu that only has a form and a button to cancel it.</summary>
    public void OpenForm(IMenuOwner owner, string title, MenuForm.Options form)
    {
        Show(owner);
        Options.OpenForm(title, form, new Item("Cancel", Cancel));
        Place();
    }

    /// <summary>Changes the options while the menu is open, keeping the selected one when it is still there.</summary>
    public void SetItems(IReadOnlyList<Item> items, Notice? notice)
    {
        Options.SetItems(items, notice);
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
        Options.CloseForm();
        IsShowingError = false;

        var owner = _owner;
        _owner = null;
        if (owner is Node node && IsInstanceValid(node) && node.IsInsideTree())
        {
            owner.Lower();
            owner.FocusTarget.GrabFocus();
        }

        // Last, because whoever waits for the app to be ready may open the menu again.
        Starting.Close();
        Closed?.Invoke();
    }

    // Closes one step at a time: the number pad, the form and then the menu.
    private void GoBack()
    {
        SoundEffects.Play(SoundEffects.Sound.Back);
        if (!Options.GoBack())
            Close();
    }

    private void Show(IMenuOwner owner, int width = Width)
    {
        Close();
        _owner = owner;
        Panel.CustomMinimumSize = new Vector2(width, 0);
        var area = owner.MenuArea;
        _opensLeft = area.End.X + TileGap + Panel.CustomMinimumSize.X > Size.X - this.GetSideMargin();
        Show();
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
            Math.Clamp(x, ScreenGap, Math.Max(ScreenGap, Size.X - ScreenGap - Panel.Size.X)),
            Math.Min(_area.Position.Y, Size.Y - Main.Singleton.Footer.Size.Y - ScreenGap - Panel.Size.Y));
    }

    private void OnGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }
            && !Starting.Visible)
            Cancel();
    }
}
