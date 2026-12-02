using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Tests;

/// <summary>Reads the client's real shipped assets from wwwroot on disk, standing in for the browser's HTTP provider.</summary>
internal sealed class DiskAssetFileProvider : IAssetFileProvider
{
    public static readonly string WwwRoot = FindWwwRoot();
    private static readonly HashSet<string> AssetPaths = Directory.EnumerateFiles(Path.Combine(WwwRoot, "Assets"), "*", SearchOption.AllDirectories)
        .Select(path => Path.GetRelativePath(WwwRoot, path).Replace(Path.DirectorySeparatorChar, '/'))
        .ToHashSet(StringComparer.Ordinal);

    public Task<string?> TryReadTextAsync(string relativePath)
    {
        if (!AssetPaths.Contains(relativePath))
        {
            return Task.FromResult<string?>(null);
        }

        var path = Path.Combine(WwwRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        return Task.FromResult<string?>(File.ReadAllText(path));
    }

    private static string FindWwwRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "ASCII Hero.Client", "wwwroot");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("Could not find ASCII Hero.Client/wwwroot above the test output folder.");
    }
}
