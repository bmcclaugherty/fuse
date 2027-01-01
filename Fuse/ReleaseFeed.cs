using System.Net;
using System.Text.Json;

namespace Fuse;

sealed record StableRelease(Version Version)
{
    public string Tag => $"v{Version}";
    // Never open URLs or run commands supplied in release metadata.
    public string Page => $"https://github.com/bmcclaugherty/fuse/releases/tag/{Tag}";
}

sealed class ReleaseFeed(HttpClient client)
{
    public const string Latest="https://api.github.com/repos/bmcclaugherty/fuse/releases/latest";
    public static readonly Version Current=new(typeof(ReleaseFeed).Assembly.GetName().Version!.ToString(3));

    public static HttpClient CreateClient() => new(new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false })
    {
        Timeout=TimeSpan.FromSeconds(20),
        MaxResponseContentBufferSize=1024*1024
    };

    public async Task<StableRelease> LatestStable(CancellationToken token)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,Latest);
        request.Headers.UserAgent.ParseAdd("Fuse-Windows/" + Current);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response=await client.SendAsync(request,token).ConfigureAwait(false);
        if (response.StatusCode!=HttpStatusCode.OK)
            throw new HttpRequestException("GitHub could not provide a release.",null,response.StatusCode);
        var json=await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
        using var document=JsonDocument.Parse(json);
        var root=document.RootElement;
        if(root.ValueKind!=JsonValueKind.Object ||
           !root.TryGetProperty("draft",out var draft) || draft.ValueKind!=JsonValueKind.False ||
           !root.TryGetProperty("prerelease",out var preview) || preview.ValueKind!=JsonValueKind.False ||
           !root.TryGetProperty("tag_name",out var tag) || tag.ValueKind!=JsonValueKind.String)
            throw new InvalidDataException("No stable release metadata.");
        var name=tag.GetString();
        if (name is not {Length: >= 6 and <= 32} || name[0]!='v' ||
            !Version.TryParse(name[1..],out var version) || version.Build<0 || version.Revision!=-1 ||
            $"v{version}"!=name)
            throw new InvalidDataException("Unexpected release version.");
        return new(version);
    }
}

sealed record UpdateState(DateTime NextCheckUtc=default,string? SkippedTag=null)
{
    public bool Due(DateTime now) => now>=NextCheckUtc || NextCheckUtc>now.AddDays(1);
    public bool ShouldPrompt(StableRelease release,Version current,bool manual) =>
        release.Version>current && (manual || release.Tag!=SkippedTag);

    public static UpdateState Load(string path)
    {
        try { return JsonSerializer.Deserialize<UpdateState>(File.ReadAllText(path)) ?? new(); }
        catch(Exception e) when(e is JsonException or IOException or UnauthorizedAccessException) { return new(); }
    }
    public bool Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temp=path+".tmp";
            File.WriteAllText(temp,JsonSerializer.Serialize(this));
            File.Move(temp,path,true);
            return true;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException) { return false; }
    }
}
