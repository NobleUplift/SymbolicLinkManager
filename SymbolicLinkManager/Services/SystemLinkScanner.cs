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

    public static List<LinkPair> ScanDirectory(string dirPath, IProgress<string>? progress = null)
    {
        var results = new List<LinkPair>();
        ScanDirectoryRecursive(dirPath, results, depth: 0, progress);
        return results;
    }

    private const int MaxDepth = 10;

    private static void ScanDirectoryRecursive(string dirPath, List<LinkPair> results, int depth, IProgress<string>? progress)
    {
        if (depth > MaxDepth) return;

        progress?.Report(dirPath);

        IEnumerable<FileSystemInfo> entries;
        try
        {
            entries = new DirectoryInfo(dirPath)
                .EnumerateFileSystemInfos("*", SearchOption.TopDirectoryOnly);
        }
        catch { return; }

        foreach (var entry in entries)
        {
            bool isReparsePoint = (entry.Attributes & FileAttributes.ReparsePoint) != 0;
            bool isDirectory    = (entry.Attributes & FileAttributes.Directory)    != 0;

            if (isReparsePoint)
            {
                try
                {
                    string? linkTarget = isDirectory
                        ? new DirectoryInfo(entry.FullName).ResolveLinkTarget(false)?.FullName
                        : new FileInfo(entry.FullName).ResolveLinkTarget(false)?.FullName;

                    if (linkTarget == null) continue;

                    var pair = new LinkPair
                    {
                        Link          = entry.FullName,
                        Target        = linkTarget,
                        LinkType      = isDirectory ? (int)LinkTypeEnum.Junction : (int)LinkTypeEnum.File,
                        LinkAttribute = (int)LinkAttributeEnum.None
                    };
                    pair.Validate();
                    results.Add(pair);
                }
                catch { }
            }
            else if (isDirectory)
            {
                ScanDirectoryRecursive(entry.FullName, results, depth + 1, progress);
            }
        }
    }
}
