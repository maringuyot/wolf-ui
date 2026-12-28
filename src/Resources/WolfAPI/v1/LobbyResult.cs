using System;

namespace Resources.WolfAPI;

/// <summary>What came of joining or stopping a lobby.</summary>
public enum LobbyResult
{
    Success,
    WrongPin,

    /// <summary>Someone is in the lobby, and it isn't for several users.</summary>
    InUse,

    /// <summary>Wolf doesn't know the lobby any more.</summary>
    Ended,

    /// <summary>Any other error, or no answer at all.</summary>
    Failed
}

public partial class WolfApi
{
    // Wolf has no error codes. These are parts of its messages, from api/endpoints.cpp and sessions/lobbies.cpp.
    private static readonly (string Text, LobbyResult Result)[] LobbyErrors =
    [
        ("PIN", LobbyResult.WrongPin),
        ("full", LobbyResult.InUse),
        ("not found", LobbyResult.Ended),
        ("Invalid lobby ID", LobbyResult.Ended)
    ];

    private static LobbyResult GetLobbyResult(ErrorResponse? response)
    {
        if (response is null) return LobbyResult.Failed;
        if (response.Success) return LobbyResult.Success;

        foreach (var (text, result) in LobbyErrors)
            if (response.Error?.Contains(text, StringComparison.OrdinalIgnoreCase) == true)
                return result;
        return LobbyResult.Failed;
    }
}
