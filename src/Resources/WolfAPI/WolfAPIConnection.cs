using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace Resources.WolfAPI;

public partial class WolfApi
{
    private static readonly TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(10);

    private static volatile bool _isReachable = true;

    /// <summary>False from the moment Wolf can't be reached until it answers again.</summary>
    public static bool IsReachable => _isReachable;

    public static string SocketPath =>
        System.Environment.GetEnvironmentVariable("WOLF_SOCKET_PATH") ?? "/etc/wolf/cfg/wolf.sock";

    [Signal]
    public delegate void ConnectionLostEventHandler();

    /// <summary>Wolf can be reached again. What was loaded before may be out of date.</summary>
    [Signal]
    public delegate void ReconnectedEventHandler();

    /// <summary>Asks Wolf for something small to see whether it can be reached.</summary>
    public static async Task<bool> CheckConnection()
    {
        try
        {
            using var timeout = new CancellationTokenSource(ConnectionTimeout);
            using var response = await HttpClient.GetAsync($"{Api}/sessions", timeout.Token);
            SetReachable(true);
        }
        catch (OperationCanceledException)
        {
            // Wolf is there but busy, which says nothing new.
        }
        catch (HttpRequestException e)
        {
            if (_isReachable)
                Logger.LogError("Can't connect to Wolf at {0}: {1}", SocketPath, e.Message);
            SetReachable(false);
        }
        return _isReachable;
    }

    // An answer with an error status also raises this exception, but then Wolf could be reached.
    private static async Task CheckConnectionAfter(Exception e)
    {
        if (e is HttpRequestException { StatusCode: null })
            await CheckConnection();
    }

    private static void SetReachable(bool isReachable)
    {
        if (_isReachable == isReachable) return;
        _isReachable = isReachable;
        EmitDeferred(isReachable ? SignalName.Reconnected : SignalName.ConnectionLost);
    }

    // Also called from background tasks.
    private static void EmitDeferred(StringName signal) =>
        Singleton.CallDeferred(GodotObject.MethodName.EmitSignal, signal);
}
