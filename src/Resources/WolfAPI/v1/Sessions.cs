using System;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Resources.WolfAPI;

public partial class WolfApi
{
    public static async Task<Session?> GetSession()
    {
        var sessions = await WolfApi.GetAsync<SessionsResponse>("/sessions");
        if (sessions?.Sessions is null) return null;
        var currSession = sessions.Sessions.FirstOrDefault(session => session.ClientId == SessionId);
        if (currSession is not null) return currSession;
        Logger.LogWarning("No owned Session found. Is this run without Wolf?");

        return new Session
        {
            VideoWidth = 1920,
            VideoHeight = 1080,
            VideoRefreshRate = 60,
            AudioChannelCount = 2,
            ClientSettings = new ClientSettings()
        };
    }
    
    /// <summary>The user's device is connected to the stream. Raised once, and only after <see cref="WatchStream"/>.</summary>
    [Signal]
    public delegate void StreamConnectedEventHandler();

    private static bool _isStreamConnected;
    private static string? _clientIp;

    /// <summary>Starts looking for <see cref="StreamConnected"/>. Returns false if there is no stream.</summary>
    public static async Task<bool> WatchStream()
    {
        _clientIp = (await GetSession())?.ClientIp;
        return _clientIp is not null;
    }

    private static void OnStreamResumed(string dataJson)
    {
        using var document = JsonDocument.Parse(dataJson);
        if (document.RootElement.GetProperty("session_id").ToString() == SessionId)
            SetStreamConnected();
    }

    // Devices keep sending these while they are connected. The other event is missed if it comes before Wolf-UI listens.
    private static void OnVideoPing(string dataJson)
    {
        if (_isStreamConnected || _clientIp is null) return;
        using var document = JsonDocument.Parse(dataJson);
        if (document.RootElement.GetProperty("client_ip").GetString() == _clientIp)
            SetStreamConnected();
    }

    private static void SetStreamConnected()
    {
        if (_isStreamConnected) return;
        _isStreamConnected = true;
        Singleton.EmitSignal(SignalName.StreamConnected);
    }

    public static async void StopSession(string sessionId)
    {
        var url = "/session/stop";
        try
        {
            var data = $$"""
                         {
                             "session_id": "{{sessionId}}"
                         }
                         """;
            Logger.LogDebug("API call POST: {0} - {1}", url, data);
            StringContent content = new(data);
            var result = await HttpClient.PostAsync($"{Api}{url}", content);
            var returnData = await result.Content.ReadAsStringAsync();
            Logger.LogDebug("API answer from: {0} - {1}", url, returnData);
        }
        catch (Exception e)
        {
            Logger.LogError("Error POST request failed: {0} Message: {1}", url, e.Message);
        }
    }
}
