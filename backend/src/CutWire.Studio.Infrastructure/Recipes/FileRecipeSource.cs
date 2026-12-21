using CutWire.Studio.Application.Recipes;
using CutWire.Studio.Application.Stock;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CutWire.Studio.Infrastructure.Recipes;

/// <summary>recipes.json read from <c>Recipes:Path</c>; re-read when the file changes, so a re-sync needs no restart. A missing index lists nothing; a broken one keeps the last good listing.</summary>
public sealed class FileRecipeSource(IOptions<RecipesOptions> options, ILogger<FileRecipeSource> logger)
{
    public const string IndexFile = "recipes.json";
    private readonly object _gate = new();
    private (DateTime, long) _stamp;
    private RecipeLibrary _data = RecipeLibrary.Empty;

    private string Root => options.Value.Path;

    public RecipeLibrary Load()
    {
        if (string.IsNullOrWhiteSpace(Root)) return RecipeLibrary.Empty;
        lock (_gate)
        {
            var path = Path.Combine(Root, IndexFile);
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                _stamp = default;
                return _data = RecipeLibrary.Empty;
            }

            if ((info.LastWriteTimeUtc, info.Length) == _stamp) return _data;
            try
            {
                _data = RecipeIndex.Parse(File.ReadAllText(path));
                _stamp = (info.LastWriteTimeUtc, info.Length);
                logger.LogInformation("Recipes index loaded: {Recipes} recipes", _data.Recipes.Count);
            }
            catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or FormatException)
            {
                logger.LogError(ex, "Recipes index {Path} is unreadable", path);
            }

            return _data;
        }
    }

    /// <summary>Resolves a path the current index names to a regular file inside the root, or null.</summary>
    public (string FullPath, RecipeFile File)? Resolve(string relative)
    {
        if (!SfxIndex.SafeRel(relative) || !Load().Files.TryGetValue(relative, out var file)) return null;
        var root = Path.GetFullPath(Root) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(root, relative));
        if (!full.StartsWith(root, StringComparison.Ordinal)) return null;
        var info = new FileInfo(full);
        return info.Exists && info.LinkTarget is null ? (full, file) : null;
    }
}
