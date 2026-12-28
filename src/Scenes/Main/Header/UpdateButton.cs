using Godot;
using WolfUI;

/// <summary>Appears on the profile screen once a new version of Wolf-UI has been downloaded.</summary>
public partial class UpdateButton : Button, IMenuOwner
{
    private bool _isUpdated;

    private static ContextMenu Menu => (ContextMenu)Main.Singleton.ContextMenu;

    private Panel Ring => GetNode<Panel>("Ring");

    public Control FocusTarget => this;

    public Rect2 MenuArea => GetGlobalRect();

    public bool OpensBelow => true;

    public override void _Ready()
    {
        Hide();
        Pressed += OpenMenu;
        FocusEntered += UpdateRing;
        FocusExited += UpdateRing;
        Callable.From(() => ((Control)Main.Singleton.UserList).VisibilityChanged += UpdateVisible).CallDeferred();
    }

    public void ShowUpdate()
    {
        _isUpdated = true;
        UpdateVisible();
    }

    public void UpdateVisible()
    {
        Visible = _isUpdated && !Main.Singleton.IsConnectionLost && ((Control)Main.Singleton.UserList).Visible;
    }

    public void Lift()
    {
        var position = GlobalPosition;
        TopLevel = true;
        ZIndex = 1;
        GlobalPosition = position;
        MouseFilter = MouseFilterEnum.Ignore;
        UpdateRing();
    }

    public void Lower()
    {
        TopLevel = false;
        ZIndex = 0;
        MouseFilter = MouseFilterEnum.Stop;
        GetParent<Container>().QueueSort();
        UpdateRing();
    }

    private void UpdateRing()
    {
        Ring.Visible = HasFocus() || Menu.IsOpenFor(this);
    }

    private void OpenMenu()
    {
        Menu.Open(this,
        [
            new ContextMenu.Item("Close Wolf-UI", () => GetTree().Quit()),
            new ContextMenu.Item("Later", Menu.Cancel)
        ], new ContextMenu.Notice("Wolf-UI has been updated", "Close it, then open it again to use the new version.", false));
    }
}
