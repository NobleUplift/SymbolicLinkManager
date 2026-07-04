using System.IO;
using SymbolicLinkManager.Json;

namespace SymbolicLinkManager.Services;

public static class SystemLinkScanner
{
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
