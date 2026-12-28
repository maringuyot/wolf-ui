using System.Threading.Tasks;
using System.Collections.Generic;
using WolfUI;

namespace Resources.WolfAPI;


public partial class WolfApi
{
    /// <returns>Null when Wolf couldn't tell. The profiles are nodes: free the ones that aren't used.</returns>
    public static async Task<List<Profile>?> GetProfiles()
    {
        var profiles = await GetAsync<ProfilesResponse>($"{Api}/profiles");

        if (profiles?.Profiles is not null && profiles.Success) return profiles.Profiles;
        Logger.LogError("Error retrieving Profiles");
        return null;
    }
}