using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

/// <summary>
/// The options of an app, shown beside its tile while the rest of the screen is dimmed.
/// </summary>
[SceneAutoConfigure(GenerateNewMethod = false)]
public partial class AppMenu : Control
{
    public record Item(string Text, Action OnPressed, bool Enabled = true);
    public record Notice(string Title, string Text);

    private const int TileGap = 32;
    private const int SideMargin = 96;
    private const int FooterHeight = 76;
    private const int FooterGap = 16;

    private readonly List<Button> _buttons = [];
    private IReadOnlyList<Item> _items = [];
    private App? _app;
    private bool _opensLeft;

    public bool IsOpenFor(App app) => Visible && _app == app;

    public override void _Ready()
    {
        AddToGroup(HoverFocus.MenuGroup);
        Hide();

        _buttons.AddRange(Items.GetChildren().OfType<Button>());
        for (var i = 0; i < _buttons.Count; i++)
        {
            var (button, index) = (_buttons[i], i);
            button.Pressed += () => _items[index].OnPressed();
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

        if (InputActions.IsActionJustPressed("ui_cancel"))
            Close();
    }

    public void Open(App app, IReadOnlyList<Item> items, Notice? notice)
    {
        _app = app;
        _opensLeft = app.GlobalPosition.X + App.Width + TileGap + Panel.CustomMinimumSize.X > Size.X - SideMargin;
        Show();
        SetItems(items, notice);
        _buttons.First(b => b is { Visible: true, Disabled: false }).GrabFocus();
    }

    /// <summary>Changes the options while the menu is open, keeping the selected one when it is still there.</summary>
    public void SetItems(IReadOnlyList<Item> items, Notice? notice)
    {
        var selected = _buttons.Find(b => b.HasFocus())?.Text;
        _items = items;

        Message.Visible = notice is not null;
        MessageTitle.Text = notice?.Title ?? "";
        MessageText.Text = notice?.Text ?? "";

        for (var i = 0; i < _buttons.Count; i++)
        {
            var item = i < items.Count ? items[i] : null;
            _buttons[i].Visible = item is not null;
            _buttons[i].Disabled = item is not { Enabled: true };
            _buttons[i].FocusMode = item is { Enabled: true } ? FocusModeEnum.All : FocusModeEnum.None;
            _buttons[i].Text = item?.Text ?? "";
        }

        var enabled = _buttons.Where(b => b is { Visible: true, Disabled: false }).ToList();
        for (var i = 0; i < enabled.Count; i++)
        {
            enabled[i].FocusNeighborTop = enabled[(i + enabled.Count - 1) % enabled.Count].GetPath();
            enabled[i].FocusNeighborBottom = enabled[(i + 1) % enabled.Count].GetPath();
            enabled[i].FocusNeighborLeft = enabled[i].FocusNeighborRight = enabled[i].GetPath();
        }

        if (selected is not null)
            (enabled.Find(b => b.Text == selected) ?? enabled[0]).GrabFocus();
        Place();
    }

    public void Close()
    {
        if (!Visible) return;
        Hide();

        var app = _app;
        _app = null;
        if (!IsInstanceValid(app) || !app!.IsInsideTree()) return;
        app.Lower();
        app.GrabFocus();
    }

    // Beside the tile and level with its top, moved up only as far as needed to stay above the button hints.
    private void Place()
    {
        if (!Visible || !IsInstanceValid(_app)) return;

        _app!.Lift();
        var tile = _app.GlobalPosition;
        Panel.Size = Vector2.Zero; // Shrinks to its content.

        var x = _opensLeft ? tile.X - TileGap - Panel.Size.X : tile.X + App.Width + TileGap;
        Panel.Position = new Vector2(x, Math.Min(tile.Y, Size.Y - FooterHeight - FooterGap - Panel.Size.Y));
    }

    private void OnGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right })
            Close();
    }
}
