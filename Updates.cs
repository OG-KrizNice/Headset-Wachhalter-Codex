using System;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

[assembly: AssemblyTitle("Headset-Wachhalter")]
[assembly: AssemblyProduct("Headset-Wachhalter")]
[assembly: AssemblyVersion("1.0.1.0")]
[assembly: AssemblyFileVersion("1.0.1.0")]

internal static class Updates
{
    const string Repo="OG-KrizNice/Headset-Wachhalter-Codex";
    const string Asset="Headset-Wachhalter.exe";
    static readonly Version assembly=typeof(Updates).Assembly.GetName().Version;
    internal static readonly Version Current=new Version(assembly.Major,assembly.Minor,assembly.Build);
    internal static string DownloadUrl(Version v){return "https://github.com/"+Repo+"/releases/download/v"+v+"/"+Asset;}
    internal sealed class Release { public string tag_name {get;set;} public bool draft {get;set;} public bool prerelease {get;set;} public FileAsset[] assets {get;set;} }
    internal sealed class FileAsset { public string name {get;set;} public string state {get;set;} }
    internal static async Task<Version> Latest()
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        using(var handler=new HttpClientHandler{AllowAutoRedirect=false})
        using(var http=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=1024*1024}){
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Headset-Wachhalter/"+Current);
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using(var response=await http.GetAsync("https://api.github.com/repos/"+Repo+"/releases/latest").ConfigureAwait(false)){
                if(response.StatusCode==HttpStatusCode.NotFound)return null;
                response.EnsureSuccessStatusCode();
                return Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            }
        }
    }
    internal static Version Parse(string json)
    {
        var release=new JavaScriptSerializer().Deserialize<Release>(json);
        Version version;
        if(release==null || release.draft || release.prerelease || release.tag_name==null ||
            !Regex.IsMatch(release.tag_name,@"\Av(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\z") ||
            !Version.TryParse(release.tag_name.Substring(1),out version) || release.assets==null)return null;
        foreach(var asset in release.assets)if(asset!=null && asset.name==Asset && asset.state=="uploaded")return version;
        return null;
    }
    internal static bool CheckParser()
    {
        const string pattern="{\"tag_name\":\"TAG\",\"assets\":[{\"name\":\"Headset-Wachhalter.exe\",\"state\":\"uploaded\"}]}";
        return Parse(pattern.Replace("TAG","v1.10.0"))>new Version(1,9,0) &&
            Parse(pattern.Replace("TAG","v2.0.0-beta.1"))==null &&
            Parse(pattern.Replace("TAG","v2.0.0").Replace("uploaded","new"))==null &&
            Parse(pattern.Replace("TAG","v2.0.0").Replace("Headset-Wachhalter.exe","other.exe"))==null &&
            Parse(pattern.Replace("TAG","v2.0.0").Replace("\"tag_name\"","\"draft\":true,\"tag_name\""))==null;
    }
}