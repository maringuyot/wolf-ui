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

        Menu.Close();
        if (IsInstanceValid(Startup)) Startup.Finish();

        ConnectionPanel.Show();
        Header.HidePageParts();
        ConnectionMessage.Open(new MessageScreen.Content(
            GD.Load<Texture2D>("res://Icons/Wolf-UI/disconnected.svg"),
            "Can’t connect to Wolf",
            "Your profiles and apps can’t load until Wolf-UI can reach Wolf.",
            "Try again",
            Retry,
            $"Wolf-UI looked for Wolf’s socket at {Bold(WolfApi.SocketPath)}\n" +
            $"Check that it’s mounted in the Wolf-UI container and that {Bold("WOLF_SOCKET_PATH")} is correct."), Header.ExitButton);
        Header.ExitButton.FocusNeighborBottom = ConnectionMessage.Button.GetPath();
        Header.ExitButton.FocusNeighborLeft = Header.ExitButton.GetPath();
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
        Menu.Close();
        ConnectionPanel.Hide();
        Header.ShowPageParts();
        Header.ExitButton.FocusNeighborLeft = "";

        Users.ReloadSessions();
        if (Apps.Visible)
            Apps.Reload();
        else
            Users.Reload();
        SelfUpdateAsync();
    }
}
