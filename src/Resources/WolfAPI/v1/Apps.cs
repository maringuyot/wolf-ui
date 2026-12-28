using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using WolfUI;

namespace Resources.WolfAPI;

public partial class WolfApi
{
    public static async Task<AppsRequest?> GetApps()
    {
        var message = await GetAsync<AppsRequest>($"{Api}/apps");
        return message ?? new AppsRequest(){ Success = false, Apps = [] };
    }
    /// <returns>Null when Wolf couldn't tell.</returns>
    public static async Task<List<App>?> GetApps(Profile usedProfile)
    {
        var profiles = await GetProfiles();
        if (profiles is null) return null;

        var used = profiles.Find(p => p.Id is not null && p.Id == usedProfile.Id);
        if (used is null)
            Logger.LogError("Profile: {0} not found", usedProfile.ProfileName ?? "NULL");

        foreach (var profile in profiles)
        {
            if (profile != used)
                profile.FreeApps();
            profile.Free();
        }
        return used?.Apps ?? [];
    }
    public static async Task<ErrorResponse> AddApp(App app)
    {
        var message = await PostAsync($"/apps/add", app);
        if (message == null) return new ErrorResponse() { Success = false };
        var response = JsonSerializer.Deserialize<ErrorResponse>(message);
        return response ?? new ErrorResponse() { Success = false };
    }

    public static async Task<ErrorResponse> DeleteApp(string appId)
    {
        var message = await PostAsync($"/apps/add", appId);
        if (message == null) return new ErrorResponse() { Success = false };
        var response = JsonSerializer.Deserialize<ErrorResponse>(message);
        return response ?? new ErrorResponse() { Success = false };
    }
}