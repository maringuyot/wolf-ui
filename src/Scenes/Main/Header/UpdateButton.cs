using Godot;

namespace WolfUI;

/// <summary>Appears on the profile screen once a new version of Wolf-UI has been downloaded.</summary>
public partial class UpdateButton : Button, IMenuOwner
{
    private bool _isUpdated;

    private static ContextMenu Menu => Main.Singleton.Menu;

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
        Main.Singleton.Users.VisibilityChanged += UpdateVisible;
    }

    public void ShowUpdate()
    {
        _isUpdated = true;
        UpdateVisible();
    }

    public void UpdateVisible()
    {
        Visible = _isUpdated && !Main.Singleton.IsConnectionLost && Main.Singleton.Users.Visible;
    }

    public void Lift()
    {
        ControlExtensions.Lift(this, GlobalPosition);
        MouseFilter = MouseFilterEnum.Ignore;
        UpdateRing();
    }

    public void Lower()
    {
        ControlExtensions.Lower(this);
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
