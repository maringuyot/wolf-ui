using System;
using System.Threading.Tasks;
using Godot;
using Resources.WolfAPI;

namespace WolfUI;

public partial class Main
{
    private const double RetryInterval = 2;
    private const double MinRetryFeedback = 0.6;

    private bool _isRetrying;

    private MessageScreen ConnectionMessage => (MessageScreen)ConnectionScreen;

    /// <summary>True while the message that Wolf can't be reached covers the pages.</summary>
    public bool IsConnectionLost => ConnectionPanel.Visible;

    private void WatchConnection()
    {
        WolfApi.Singleton.ConnectionLost += OnConnectionLost;
        WolfApi.Singleton.Reconnected += OnReconnected;

        var retry = new Timer { WaitTime = RetryInterval, Autostart = true };
        retry.Timeout += () =>
        {
            if (IsConnectionLost && !_isRetrying) _ = WolfApi.CheckConnection();
        };
        AddChild(retry);
    }

    private void OnConnectionLost()
    {
        if (WolfApi.IsReachable || IsConnectionLost) return;

        ((ContextMenu)ContextMenu).Close();
        if (IsInstanceValid(Startup)) ((StartupScreen)Startup).Finish();
        HeaderLogo.Hide();
        HeaderLabel.Hide();
        HeaderCount.Hide();
        ActiveProfile.Hide();
        SwitchProfileButton.Hide();
        UpdateButton.Hide();
        CancelHintLabel.Text = "Close";
        AcceptHintLabel.Text = "Select";

        ConnectionPanel.Show();
        ConnectionMessage.Open(new MessageScreen.Content(
            GD.Load<Texture2D>("res://Icons/Wolf-UI/disconnected.svg"),
            "Can’t connect to Wolf",
            "Your profiles and apps can’t load until Wolf-UI can reach Wolf.",
            "Try again",
            Retry,
            $"Wolf-UI looked for Wolf’s socket at {Bold(WolfApi.SocketPath)}\n" +
            $"Check that it’s mounted in the Wolf-UI container and that {Bold("WOLF_SOCKET_PATH")} is correct."), ExitButton);
        ExitButton.FocusNeighborBottom = ConnectionMessage.Button.GetPath();
        ExitButton.FocusNeighborLeft = ExitButton.GetPath();
    }

    /// <summary>Highlights a word in the help of a <see cref="MessageScreen"/>.</summary>
    public static string Bold(string text) => $"[b][color=#ffffff]{text.Replace("[", "[lb]")}[/color][/b]";

    // Failing again is so fast that nothing would seem to happen.
    private async void Retry()
    {
        if (_isRetrying) return;
        _isRetrying = true;
        ConnectionMessage.Button.Text = "Connecting…";
        await Task.WhenAll(WolfApi.CheckConnection(), Task.Delay(TimeSpan.FromSeconds(MinRetryFeedback)));
        ConnectionMessage.Button.Text = "Try again";
        _isRetrying = false;
    }

    // Goes on where the user was, with what Wolf has now.
    private void OnReconnected()
    {
        ((ContextMenu)ContextMenu).Close();
        ConnectionPanel.Hide();
        HeaderLabel.Show();
        ExitButton.FocusNeighborLeft = "";
        ((UpdateButton)UpdateButton).UpdateVisible();

        var users = (UserList)UserList;
        users.ReloadSessions();
        if (AppList is AppList { Visible: true } apps)
            apps.Reload();
        else
            users.Reload();
        SelfUpdateAsync();
    }
}
