using Godot;
using System;
using WolfUI;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using WolfUI.Misc;

namespace Resources.WolfAPI;

[GlobalClass]
public partial class WolfApi : Resource
{
    private static string ApiUrl { get; set; } = "http://localhost";
    private static string ApiPath { get; } = "/api/v1";
    private static string Api => $"{ApiUrl}{ApiPath}";

    private static readonly JsonSerializerOptions JsonOptions = new ()
    {
        TypeInfoResolver = new OptInJsonTypeInfoResolver()
    };
    public event EventHandler<Lobby>? LobbyCreatedEvent;
    public event EventHandler<string>? LobbyStoppedEvent;
    
    // private static readonly System.Net.Http.HttpClient _httpClient = new(new SocketsHttpHandler
    // {
    //     ConnectCallback = async (context, token) =>
    //     {
    //         var endpointPath = System.Environment.GetEnvironmentVariable("WOLF_SOCKET_PATH") ?? "/etc/wolf/cfg/wolf.sock";
    //         var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.IP);
    //         var endpoint = new UnixDomainSocketEndPoint(endpointPath);
    //         await socket.ConnectAsync(endpoint);
    //         return new NetworkStream(socket, ownsSocket: true);
    //     }
    // });
    
    private static readonly TokenBucketRateLimiterOptions RateLimiterOptions = new()
    { 
        TokenLimit = 8, 
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        QueueLimit = int.MaxValue, 
        ReplenishmentPeriod = TimeSpan.FromMilliseconds(1), 
        TokensPerPeriod = 2, 
        AutoReplenishment = true
    };
    
    private static readonly System.Net.Http.HttpClient HttpClient = new(
        handler: new ClientSideRateLimitedHandler(
            limiter: new TokenBucketRateLimiter(RateLimiterOptions),
            httpMessageHandler: new SocketsHttpHandler
            {
                ConnectCallback = async (_, token) =>
                {
                    var endpointPath = SocketPath;

                    if (!Path.Exists(endpointPath))
                    {
                        throw new FileNotFoundException(endpointPath);
                    }

                    var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.IP);
                    var endpoint = new UnixDomainSocketEndPoint(endpointPath);
                    await socket.ConnectAsync(endpoint, token);
                    return new NetworkStream(socket, ownsSocket: true);
                }
            }
        )
    );
    
    private static readonly ILogger<WolfApi> Logger = Main.GetLogger<WolfApi>();
    public static string SessionId { get; private set; } = "";

#nullable disable
    public static Profile ActiveProfile { get; set; } = null;
    private static WolfApi _singleton = null;
#nullable enable

    private static bool _startedListening = false;

    public static WolfApi Singleton
    {
        get
        {
            _singleton ??= new WolfApi();
            return _singleton;
        }
    }
    public static void Init()
    {
        _singleton ??= new WolfApi();
    }
    private WolfApi()
    {
        // The background task started below already needs it.
        _singleton = this;
        SessionId = System.Environment.GetEnvironmentVariable("WOLF_SESSION_ID") ?? "";
        if (SessionId == "")
        {
            Logger.LogWarning("session_id not found!");
            SessionId = "123456789";
        }
        ApiEvent += FilterApiEvents;
        
        //Find all Classes implementing IRestorable and register them to use the StaticFactoryConverter for Deserialization
        var interfaceType = typeof(IRestorable<>);
        var implementations = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(s => s.GetTypes())
            .Where(t => t.GetInterface(interfaceType.Name) != null)
            .Where(t => t is { IsAbstract: false, IsInterface: false });    
        foreach (var implementation in implementations)
        {
            var a = typeof(StaticFactoryConverter<>).MakeGenericType(implementation);
            var obj = Activator.CreateInstance(a);
            var ab = obj as JsonConverter;
            if(obj is JsonConverter castedObj)
                JsonOptions.Converters.Add(castedObj);
        }
        
        StartListenToApiEvents();
    }

    private void Register<T>(Type type)
    {
        
    }
    
    private void InvokeEvent<T>(EventHandler<T>? handler, string jsonArgs)
    {
        var argObj = JsonSerializer.Deserialize<T>(jsonArgs, JsonOptions);
        if (argObj is null)
        {
            Logger.LogError("{0} cant be Deserialized to {1}", jsonArgs, typeof(T));
            return;
        }
        handler?.Invoke(this, argObj);
    }
    private void FilterApiEvents(string @event, string data)
    {
        var operations = new Dictionary<string, Action<string>> {
            { "DockerPullImageEndEvent", (_) => {}},
            { "DockerPullImageStartEvent", (_) => {}},
            { "wolf::core::events::PlugDeviceEvent", (_)=>{}},
            { "wolf::core::events::UnplugDeviceEvent", (_)=>{}},
            { "wolf::core::events::PairSignal", (_)=>{}},
            { "wolf::core::events::StartRunner", (_)=>{}},
            { "wolf::core::events::StreamSession", (_)=>{}},
            { "wolf::core::events::StopStreamEvent", (_)=>{}},
            { "wolf::core::events::VideoSession", (_)=>{}},
            { "wolf::core::events::RTPAudioPingEvent", (_)=>{}},
            { "wolf::core::events::AudioSession", (_)=>{}},
            { "wolf::core::events::IDRRequestEvent", (_)=>{}},
            { "wolf::core::events::RTPVideoPingEvent", OnVideoPing},
            { "wolf::core::events::ResumeStreamEvent", OnStreamResumed},
            { "wolf::core::events::PauseStreamEvent", (_)=>{}},
            { "wolf::core::events::SwitchStreamProducerEvents", (_)=>{}},
            { "wolf::core::events::JoinLobbyEvent", InvokeLobbyJoin},
            { "wolf::core::events::LeaveLobbyEvent", InvokeLobbyLeave},
            { "wolf::core::events::CreateLobbyEvent", InvokeLobbyCreated },
            { "wolf::core::events::StopLobbyEvent", InvokeLobbyStopped },
        };

        //var failed = delegate(){ Logger.LogInformation("{Event} - {Data}", @event, data); };

        if (!operations.TryGetValue(@event, out var value))
        {
            Logger.LogWarning("{0} - {1}", @event, data);
            return;
        }

        value(data);
        return;

        void InvokeLobbyCreated(string dataJson) => InvokeEvent(LobbyCreatedEvent, dataJson);
        // Wolf reports a lobby as stopped before it is gone.
        void InvokeLobbyStopped(string dataJson) => _ = WaitUntilStopped(GetLobbyId(dataJson), StoppedEventTimeout);
        void InvokeLobbyJoin(string dataJson) => EmitSignalLobbyJoinEvent(GetLobbyId(dataJson));
        void InvokeLobbyLeave(string dataJson) => EmitSignalLobbyLeaveEvent(GetLobbyId(dataJson));

        static string GetLobbyId(string dataJson)
        {
            using var document = JsonDocument.Parse(dataJson);
            return document.RootElement.GetProperty("lobby_id").GetString() ?? "";
        }
    }

    
    private async void StartListenToApiEvents()
    {
        if (_startedListening)
            return;

        _startedListening = true;

        await Task.Run(async () =>
        {
            while (true)
            {
                var wasListening = false;
                try
                {
                    var stream = await HttpClient.GetStreamAsync($"{Api}/events");
                    wasListening = true;
                    var eventType = string.Empty;
                    using var reader = new StreamReader(stream);
                    while (!reader.EndOfStream)
                    {
                        var line = await reader.ReadLineAsync();
                        if (line is null) continue;
                        if (line == ":keepalive") continue;

                        if (line.StartsWith("event:"))
                            eventType = line["event: ".Length..];

                        if (!line.StartsWith("data:")) continue;
                        
                        var data = line["data: ".Length..];
                        EmitSignalApiEventDeferred(eventType, data);
                    }

                    Logger.LogError("Lost connection to the Wolf API SSE. End of Stream.");
                }
                catch (Exception e)
                {
                    if (IsReachable)
                        Logger.LogError("Lost connection to the Wolf API SSE: {0}", e.Message);
                }

                // Events can have been missed, even when Wolf is back already.
                if (await CheckConnection() && wasListening)
                    EmitDeferred(SignalName.Reconnected);
                await Task.Delay(1000);
            }
        });
        return;

        void EmitSignalApiEventDeferred(string eventType, string data) => CallDeferred(GodotObject.MethodName.EmitSignal, SignalName.ApiEvent, eventType, data);
    }
    
    private static async Task<string?> PostAsync<T>(string url, T obj)
    {
        try
        {
            string data;
            if (obj is string str)
            {
                data = str;
            }
            else
            {
                data = JsonSerializer.Serialize(obj, JsonOptions);
                if(data == "{}") Logger.LogError("Type {0}, has no JsonIncludeAttribute set!", obj is null ? "NULL" : obj.GetType());
            }

            Logger.LogDebug("API call POST: {0} - {1}", url, data);
            StringContent content = new(data);
            var result = await HttpClient.PostAsync($"{Api}{url}", content);
            var returnData = await result.Content.ReadAsStringAsync();
            Logger.LogDebug("API answer from: {0} - {1}", url, returnData);
            return returnData;
        }
        catch (Exception e)
        {
            Logger.LogError("Error POST request failed: {0} Message: {1}", url, e.Message);
            await CheckConnectionAfter(e);
            return null;
        }
    }
    private static T? Parse<T>(string? json) where T : class
    {
        if (json is null) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException e)
        {
            Logger.LogError("Could not Deserialize {0} to {1}: {2}", json, typeof(T), e.Message);
            return null;
        }
    }

    /**
        <summary>
        Static Method <c>GetAsync</c> is a helper that calls <c>url</c> and returns a Deserialized object of a chosen type.
        </summary>
        <param name="url">The url of the API to call</param>
        <returns>
        An object of chosen type containing the data returned by the API.
        </returns>
    */
    private static async Task<T?> GetAsync<T>(string url)
    {
        try
        {
            var resolvedUrl = url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                              url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                ? url
                : $"{Api}{url}";
            var result = await HttpClient.GetStringAsync(resolvedUrl);
            Logger.LogDebug("API call GET: {0} - {1}", resolvedUrl, result);
            var data = JsonSerializer.Deserialize<T>(result, JsonOptions);
            if (data is not null) return data;
            Logger.LogError("Could not Deserialize {0} to {1}", result, typeof(T));
            return default;
        }
        catch (Exception e)
        {
            Logger.LogError("Error GET request failed: {0} Message:{1} - {2}", url, e.GetType(), e.Message);
            await CheckConnectionAfter(e);
            return default(T);
        }

    }

    [Signal]
    private delegate void ApiEventEventHandler(string eventType, string data);
    [Signal]
    public delegate void ImageUpdatedEventHandler(string imageName);
    [Signal]
    public delegate void ImageAlreadyUptoDateEventHandler(string imageName);
    [Signal]
    public delegate void ImagePullProgressEventHandler(string imageName, double progress);
    [Signal]
    public delegate void ImagePullFailedEventHandler(string imageName);

    [Signal]
    public delegate void LobbyJoinEventEventHandler(string lobbyId);    
    [Signal]
    public delegate void LobbyLeaveEventEventHandler(string lobbyId);
}
