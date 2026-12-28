using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Godot;

namespace Resources.WolfAPI;

public partial class WolfApi
{
    //TODO Create Class for the Inspect return. 
    public static async Task InspectImage(string imageName)
    {
        var response = await HttpClient.GetAsync($"{Api}/docker/images/inspect?image_name={imageName}");
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return;
        }
        if (response.StatusCode == HttpStatusCode.OK)
        {
            //GD.Print(message);
        }
        return;
    }

    // Also the key of the cached answer.
    private static string InspectUrl(string imageName) => $"{Api}/docker/images/inspect?image_name={imageName}";

    public static async Task<bool> IsImageOnDisk(string imageName, int retryCount = 0)
    {
        var cacheKey = InspectUrl(imageName);

        if (_cache.Contains(cacheKey))
        {
            return _cache.Get(cacheKey) as string != string.Empty;
        }

        if (retryCount >= 5)
        {
            Logger.LogError("Api call failed 5 times: /docker/images/inspect?image_name={0}... ABORT", imageName);
            return false;
        }

        try
        {
            var response = await HttpClient.GetAsync(cacheKey);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                _cache.Add(cacheKey, string.Empty, WolfAPICachePolicy);
                return false;
            }

            if (!response.IsSuccessStatusCode)
            {
                // retry and never cache errors
                Logger.LogWarning("Api call failed: /docker/images/inspect?image_name={0}, {1}... Retrying", imageName,
                    response.StatusCode);
                await Task.Delay(TimeSpan.FromMilliseconds(250 * (retryCount + 1)));
                return await IsImageOnDisk(imageName, retryCount + 1);
            }

            var str = await response.Content.ReadAsStringAsync();
            _cache.Add(cacheKey, str, WolfAPICachePolicy);
            return true;
        }
        catch (HttpRequestException e)
        {
            Logger.LogWarning("Api call failed: /docker/images/inspect?image_name={0}, {1}... Retrying", imageName,
                e.Message);
            return await IsImageOnDisk(imageName, retryCount + 1);
        }
        catch (Exception e)
        {
            Console.WriteLine(e.Message);
            return await IsImageOnDisk(imageName, retryCount + 1);
        }
    }

    private sealed record PullImageResponse
    {
        [JsonInclude, JsonPropertyName("success")]
        public bool? Success { get; init; }
        [JsonInclude, JsonPropertyName("layer_id")]
        public string? LayerId { get; init; }
        [JsonInclude, JsonPropertyName("current_progress")]
        public long CurrentProgress { get; init; }
        [JsonInclude, JsonPropertyName("total")]
        public long Total { get; init; }
    }

    // Kept here so that they survive leaving the app grid. Written from the background tasks below.
    private static readonly ConcurrentDictionary<string, double> PullProgress = new();
    private static readonly ConcurrentDictionary<string, bool> FailedPulls = new();

    /// <summary>The progress of a running pull in percent, or null when the image isn't being pulled.</summary>
    public static double? GetPullProgress(string? imageName) =>
        imageName is not null && PullProgress.TryGetValue(imageName, out var progress) ? progress : null;

    public static bool HasPullFailed(string? imageName) => imageName is not null && FailedPulls.ContainsKey(imageName);

    public static void ClearPullFailure(string? imageName)
    {
        if (imageName is not null)
            FailedPulls.TryRemove(imageName, out _);
    }

    /// <summary>
    /// Pulls an image in the background. Ends with one of the signals ImageUpdated, ImageAlreadyUptoDate or ImagePullFailed.
    /// </summary>
    public static void PullImage(string imageName)
    {
        if (!PullProgress.TryAdd(imageName, 0))
            return;
        ClearPullFailure(imageName);

        _ = Task.Run(async () =>
        {
            StringName result;
            try
            {
                result = await PullImageAsync(imageName);
            }
            catch (Exception e)
            {
                Logger.LogError("Pulling image {0} failed: {1}", imageName, e.Message);
                result = SignalName.ImagePullFailed;
            }

            if (result == SignalName.ImagePullFailed)
                FailedPulls[imageName] = true;
            PullProgress.TryRemove(imageName, out _);
            Singleton.CallDeferred(GodotObject.MethodName.EmitSignal, result, imageName);
        });
    }

    // In bytes. The progress would jump around before the size of the first real layer is known.
    private const long MinPullSize = 1000;

    // Returns the signal that tells how the pull ended.
    private static async Task<StringName> PullImageAsync(string imageName)
    {
        EmitSignalDeferredImagePullProgress(imageName, 0.0);

        Logger.LogInformation("Pulling image: {0}", imageName);

        var reqMsg = new HttpRequestMessage(HttpMethod.Post, $"{Api}/docker/images/pull")
        {
            Content = new StringContent(JsonSerializer.Serialize(new { image_name = imageName }))
        };

        var response = await HttpClient.SendAsync(reqMsg, HttpCompletionOption.ResponseHeadersRead);
        Logger.LogInformation("Pull request: {0}", response.StatusCode);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            Logger.LogError("Cant Pull Image: {0}, {1}", imageName, response.StatusCode);
            return SignalName.ImagePullFailed;
        }

        var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new StreamReader(stream);

        Dictionary<string, (long Downloaded, long Total)> layers = [];
        var hasDownloaded = false;
        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync();
            if (line is null)
                continue;

            var parsed = JsonSerializer.Deserialize<PullImageResponse>(line, JsonOptions);
            if (parsed is null)
                continue;

            if (parsed.Success == false)
                break;

            if (parsed.Success == true)
            {
                _cache.Set(InspectUrl(imageName), "exists", WolfAPICachePolicy);

                Logger.LogInformation("Image: {0} {1}", imageName, hasDownloaded ? "was Updated" : "is already up to Date");
                return hasDownloaded ? SignalName.ImageUpdated : SignalName.ImageAlreadyUptoDate;
            }

            hasDownloaded = true;

            if (parsed.LayerId is null)
                continue;

            // Unpacking a layer counts from zero again, so only its highest value is the download.
            var downloaded = Math.Max(parsed.CurrentProgress, layers.GetValueOrDefault(parsed.LayerId).Downloaded);
            layers[parsed.LayerId] = (downloaded, parsed.Total);

            var total = layers.Values.Sum(l => l.Total);
            if (total <= MinPullSize) continue;

            // Stays at 100 while the last layers are unpacked.
            var percentProgress = Math.Min(100.0 * layers.Values.Sum(l => l.Downloaded) / total, 100);
            EmitSignalDeferredImagePullProgress(imageName, percentProgress);
        }

        Logger.LogError("Pulling image {0} ended without success", imageName);
        return SignalName.ImagePullFailed;

        void EmitSignalDeferredImagePullProgress(string argImageName, double progress)
        {
            PullProgress[argImageName] = progress;
            Singleton.CallDeferred(GodotObject.MethodName.EmitSignal, SignalName.ImagePullProgress, argImageName, progress);
        }
    }
}
