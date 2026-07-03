using System.IO;
using SymbolicLinkManager.Json;

namespace SymbolicLinkManager.Services;

public static class SystemLinkScanner
{
    public static readonly IReadOnlyList<SystemLinkTarget> DefaultTargets = new[]
    {
        new SystemLinkTarget
        {
            Name = "OneDrive Redirects",
            PathsToCheck = new List<string>
            {
                @"%USERPROFILE%\Desktop",
                @"%USERPROFILE%\Documents",
                @"%USERPROFILE%\Pictures",
                @"%USERPROFILE%\Music",
                @"%USERPROFILE%\Videos",
                @"%USERPROFILE%\Favorites",
            }
        },
        new SystemLinkTarget
        {
            Name = "Shell Folder Junctions",
            PathsToCheck = new List<string>
            {
                @"%USERPROFILE%\Application Data",
                @"%USERPROFILE%\Local Settings",
                @"%USERPROFILE%\My Documents",
                @"%USERPROFILE%\My Music",
                @"%USERPROFILE%\My Pictures",
                @"%USERPROFILE%\My Videos",
                @"%USERPROFILE%\NetHood",
                @"%USERPROFILE%\PrintHood",
                @"%USERPROFILE%\Recent",
                @"%USERPROFILE%\SendTo",
                @"%USERPROFILE%\Start Menu",
                @"%USERPROFILE%\Templates",
                @"%USERPROFILE%\Cookies",
            }
        }
    };

    public static List<LinkPair> Scan(SystemLinkTarget target)
    {
        var results = new List<LinkPair>();
        foreach (var rawPath in target.PathsToCheck)
        {
            var path = Environment.ExpandEnvironmentVariables(rawPath);
            try
            {
                var attrs = File.GetAttributes(path);
                if (!attrs.HasFlag(FileAttributes.ReparsePoint)) continue;

                bool isDir = attrs.HasFlag(FileAttributes.Directory);
                string? linkTarget = isDir
                    ? new DirectoryInfo(path).ResolveLinkTarget(false)?.FullName
                    : new FileInfo(path).ResolveLinkTarget(false)?.FullName;

                if (linkTarget == null) continue;

                var pair = new LinkPair
                {
                    Link = path,
                    Target = linkTarget,
                    LinkType = isDir ? (int)LinkTypeEnum.Junction : (int)LinkTypeEnum.File,
                    LinkAttribute = (int)LinkAttributeEnum.None
                };
                pair.Validate();
                results.Add(pair);
            }
            catch { /* skip inaccessible paths */ }
        }
        return results;
    }
}
