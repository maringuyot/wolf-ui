using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using WolfUI;

namespace Resources.WolfAPI;

public partial class WolfApi
{
    private class StopLobbyRecord
    {
        [JsonInclude, JsonPropertyName("lobby_id")]
        public required string LobbyId { get; set; }

        [JsonInclude, JsonPropertyName("pin"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<int>? Pin { get; set; }
    }
    
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan StoppedEventTimeout = TimeSpan.FromSeconds(60);

    /// <returns>Null when Wolf couldn't tell.</returns>
    public static async Task<List<Lobby>?> GetLobbies()
    {
        var response = await GetAsync<LobbiesResponse>("/lobbies");
        return response is { Success: true } ? response.Lobbies ?? [] : null;
    }

    /// <summary>
    /// Waits for a stopped lobby to leave Wolf's list, which also raises <see cref="LobbyStoppedEvent"/>.
    /// </summary>
    /// <returns>False when it is still there after some time.</returns>
    public static Task<bool> WaitUntilStopped(string lobbyId) => WaitUntilStopped(lobbyId, StopTimeout);

    private static async Task<bool> WaitUntilStopped(string lobbyId, TimeSpan timeout)
    {
        var end = DateTime.UtcNow + timeout;
        while (true)
        {
            if (await GetLobbies() is { } lobbies && lobbies.TrueForAll(l => l.Id != lobbyId))
            {
                Singleton.LobbyStoppedEvent?.Invoke(Singleton, lobbyId);
                return true;
            }
            if (!IsReachable || DateTime.UtcNow >= end) return false;
            await Task.Delay(500);
        }
    }

        /**
        <summary>
        Static Method <c>CreateLobby</c> creates a Lobby based on the passed <c>Lobby</c>.
        </summary>
        <param name="lobby">the object defining the lobby that should be created</param>
        <returns>
        A string containing the Lobbies ID.
        </returns>
    */
    public static async Task<string?> CreateLobby(Lobby lobby)
    {
        var content = await PostAsync("/lobbies/create", lobby);
        return Parse<LobbyCreatedResponse>(content) is { Success: true } response ? response.LobbyId : null;
    }
    
    public static async Task<LobbyResult> JoinLobby(string lobbyId, string sessionId, List<int>? pin = null)
    {
        var lobby = new LobbyJoin()
        {
            LobbyId = lobbyId,
            MoonlightSessionId = sessionId,
            Pin = pin
        };

        var result = await PostAsync("/lobbies/join", lobby);
        return GetLobbyResult(Parse<ErrorResponse>(result));
    }
    public static async Task LeaveLobby(string lobbyId, string sessionId)
    {
        var json = $$"""
         {
             "lobby_id": "{{lobbyId}}",
             "moonlight_session_id": "{{sessionId}}"
         }
        """;

        StringContent content = new(json);
        var result = await HttpClient.PostAsync($"{Api}/lobbies/leave", content);
        Logger.LogInformation("{0}", await result.Content.ReadAsStringAsync());
    }
    
    public static async Task<LobbyResult> StopLobby(string lobbyId, List<int>? pin = null)
    {
        var stopLobby = new StopLobbyRecord()
        {
            LobbyId = lobbyId,
            Pin = pin
        };

        var result = await PostAsync("/lobbies/stop", stopLobby);
        return GetLobbyResult(Parse<ErrorResponse>(result));
    }
}
