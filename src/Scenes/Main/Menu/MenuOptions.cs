using System.Collections.Generic;
using System.Linq;
using Godot;
using Skerga.GodotNodeUtilGenerator;

namespace WolfUI;

/// <summary>
/// The buttons of a <see cref="ContextMenu"/>, with the message above them and the form that takes the place of an option.
/// </summary>
[SceneAutoConfigure(GenerateNewMethod = false)]
public partial class MenuOptions : VBoxContainer
{
    private const int ItemHeight = 60;

    [Export] private MenuForm Form { get; set; } = null!;

    private readonly List<Button> _buttons = [];
    private IReadOnlyList<ContextMenu.Item> _items = [];
    private bool _isFormOnly;
    private int _openItem = -1; // The option whose form is open.

    public bool IsFormOpen => Form.Visible;

    public void Open(IReadOnlyList<ContextMenu.Item> items, ContextMenu.Notice? notice)
    {
        Show(); // First, because hidden buttons can't take the focus.
        _isFormOnly = false;
        SetItems(items, notice);
        _buttons.First(b => b is { Visible: true, Disabled: false }).GrabFocus();
    }

    /// <summary>Shows only a form, and a single option below it.</summary>
    public void OpenForm(string title, MenuForm.Options form, ContextMenu.Item cancel)
    {
        Show();
        _isFormOnly = true;
        SetItems([cancel], null);
        MoveChild(Form, Message.GetIndex() + 1);
        Form.Open(title, form, _buttons[0]);
    }

    /// <inheritdoc cref="ContextMenu.SetItems"/>
    public void SetItems(IReadOnlyList<ContextMenu.Item> items, ContextMenu.Notice? notice)
    {
        // Don't interrupt someone typing a PIN when the options stay the same.
        if (_openItem >= 0 && items.Select(i => (i.Text, i.Enabled)).SequenceEqual(_items.Select(i => (i.Text, i.Enabled))))
            return;

        var hadForm = _openItem >= 0;
        var selected = _buttons.Find(b => b.HasFocus())?.Text;
        CloseForm();
        _items = items;
        ShowNotice(notice);

        var enabled = UpdateButtons();
        if (selected is not null || hadForm)
            (enabled.Find(b => b.Text == selected) ?? enabled[0]).GrabFocus();
    }

    /// <summary>Closes the number pad, or else the form.</summary>
    /// <returns>False when the whole menu should close instead.</returns>
    public bool GoBack()
    {
        if (Form.Visible && Form.GoBack()) return true;
        if (_openItem < 0) return false;

        var button = _buttons[_openItem];
        CloseForm();
        button.GrabFocus();
        return true;
    }

    public void CloseForm()
    {
        Form.Close();
        if (_openItem < 0) return;
        _openItem = -1;
        UpdateButtons();
    }

    private void ShowNotice(ContextMenu.Notice? notice)
    {
        Message.Visible = notice is not null;
        MessageTitle.Text = notice?.Title ?? "";
        MessageTitle.ThemeTypeVariation = notice is { IsError: true } ? "MenuTitleError" : "MenuTitle";
        MessageText.Text = notice?.Text ?? "";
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
        MoveChild(Form, _buttons[index].GetIndex());
        Form.Open(item.Text, item.Form);
        UpdateButtons();
    }

    private void AddButton()
    {
        var index = _buttons.Count;
        var button = new Button
        {
            Name = $"Item{index + 1}",
            CustomMinimumSize = new Vector2(0, ItemHeight),
            ThemeTypeVariation = "MenuItem"
        };
        button.Pressed += () => OnItemPressed(index);
        button.FocusEntered += () => button.ThemeTypeVariation = "MenuItemSelected";
        button.FocusExited += () => button.ThemeTypeVariation = "MenuItem";
        _buttons.Add(button);
        AddChild(button);
    }

    // While a form is open it takes the place of its option, and the others can't be selected.
    private List<Button> UpdateButtons()
    {
        while (_buttons.Count < _items.Count)
            AddButton();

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
            enabled[i].SetVerticalNeighbors(enabled[(i + enabled.Count - 1) % enabled.Count], enabled[(i + 1) % enabled.Count]);
            enabled[i].SetHorizontalNeighbors();
        }
        return enabled;
    }
}
