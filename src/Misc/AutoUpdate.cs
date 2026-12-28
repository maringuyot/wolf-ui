using System.Linq;
using Resources.WolfAPI;

namespace WolfUI;

public partial class Main
{
    private bool _hasCheckedForUpdate;

    // Pulls the latest image of Wolf-UI once, as soon as Wolf can be reached.
    private async void SelfUpdateAsync()
    {
        var autoupdateEnable = (System.Environment.GetEnvironmentVariable("WOLF_UI_AUTOUPDATE") ?? "True") == "True";
        if (!autoupdateEnable || _hasCheckedForUpdate) return;
        _hasCheckedForUpdate = true;

        var response = await WolfApi.GetApps();
        if (response is not { Success: true })
        {
            _hasCheckedForUpdate = false;
            return;
        }

        var apps = response.Apps ?? [];
        var image = apps.Select(app => app.Runner).FirstOrDefault(runner =>
            runner?.Image?.Contains("wolf-ui") == true &&
            runner.Env?.Contains("WOLF_UI_AUTOUPDATE=True") == true)?.Image;
        apps.ForEach(app => app.Free());
        if (image is null) return;

        WolfApi.Singleton.ImageUpdated += updated =>
        {
            if (updated == image)
                ((UpdateButton)UpdateButton).ShowUpdate();
        };
        WolfApi.PullImage(image);
    }
}
