using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.LibraryPin;

internal static class ClientPresentation
{
    internal static bool IsAndroidTv(HttpContext context)
    {
        static bool Match(string? name) => string.Equals(name, "Jellyfin for Android TV", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "Jellyfin for Android TV (debug)", StringComparison.OrdinalIgnoreCase);
        if (context.User.Claims.Any(c => c.Type.EndsWith("Client", StringComparison.OrdinalIgnoreCase) && Match(c.Value))) return true;
        foreach (var header in new[] { "Authorization", "X-Emby-Authorization" }) {
            var match = Regex.Match(context.Request.Headers[header].ToString(), @"(?:^|[,\s])Client\s*=\s*""([^""]+)""", RegexOptions.IgnoreCase);
            if (match.Success && Match(match.Groups[1].Value)) return true;
        }
        return false;
    }
}
