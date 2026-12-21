using System.Text.Json;
using System.Text.RegularExpressions;
using CutWire.Studio.Application.Stock;

namespace CutWire.Studio.Application.Recipes;

public sealed class RecipesOptions
{
    public const string Section = "Recipes";

    /// <summary>Directory holding recipes.json and the files it names (zips, demo videos, posters). Empty disables the section.</summary>
    public string Path { get; set; } = "";
}

/// <summary><paramref name="Repo"/> is the source repository of the recipes, when the index names an http(s) URL.</summary>
public sealed record RecipeLibraryDto(bool Available, string? Repo, IReadOnlyList<RecipeDto> Recipes);

public sealed record RecipeDto(
    string Id,
    string Version,
    string Title,
    string Summary,
    string Description,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> Features,
    IReadOnlyList<string> Limitations,
    string MinDrift,
    RecipeDurationDto Duration,
    IReadOnlyList<RecipeInputDto> Inputs,
    RecipeRequiresDto Requires,
    IReadOnlyList<RecipeDemoDto> Demos,
    RecipeProducedWithDto? ProducedWith,
    IReadOnlyList<RecipeCreditDto> Credits,
    RecipeDownloadDto Download);

public sealed record RecipeDurationDto(double Min, double Max, double Default);

public sealed record RecipeInputDto(string Key, string Type, string Label, bool Required);

public sealed record RecipeRequiresDto(IReadOnlyList<string> Addons, IReadOnlyList<string> OptionalAddons, IReadOnlyList<string> Procedurals, bool Billable);

public sealed record RecipeDemoDto(string Aspect, int Width, int Height, double DurationSec, string VideoUrl, long VideoBytes, string PosterUrl, int PosterWidth, int PosterHeight);

public sealed record RecipeProducedWithDto(string Drift, string Date);

/// <summary><paramref name="Source"/> is null unless the manifest gives an http(s) URL.</summary>
public sealed record RecipeCreditDto(string File, string Title, string Author, string? Source, string License);

public sealed record RecipeDownloadDto(string Url, string FileName, long Bytes, string Sha256);

/// <summary>A file the manifest names. Downloads keep their name across rebuilds of the same version; media names carry a content key.</summary>
public sealed record RecipeFile(bool Download, string? Sha256);

/// <summary>The parsed recipes.json: what the API lists, and the only files the byte route will serve.</summary>
public sealed record RecipeLibrary(string? Repo, IReadOnlyList<RecipeDto> Recipes, IReadOnlyDictionary<string, RecipeFile> Files)
{
    public static readonly RecipeLibrary Empty = new(null, [], new Dictionary<string, RecipeFile>());
}

public static partial class RecipeIndex
{
    public const string FilesBase = "/api/v1/recipes/files";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record Raw(string? Repo, List<RawRecipe>? Recipes);
    private sealed record RawRecipe(
        string? Id, string? Version, string? Title, string? Summary, string? Description, List<string>? Tags, List<string>? Features,
        List<string>? Limitations, string? MinDrift, RecipeDurationDto? Duration, List<RawInput>? Inputs, RawRequires? Requires,
        List<RawDemo>? Demos, RawProduced? ProducedWith, List<RawCredit>? Credits, RawDownload? Download);
    private sealed record RawInput(string? Key, string? Type, string? Label, bool Required);
    private sealed record RawRequires(List<string>? Addons, List<string>? OptionalAddons, List<string>? Procedurals, bool Billable);
    private sealed record RawDemo(string? Aspect, int Width, int Height, double DurationSec, RawVideo? Video, RawPoster? Poster);
    private sealed record RawVideo(string? Path, long Bytes);
    private sealed record RawPoster(string? Path, int Width, int Height);
    private sealed record RawProduced(string? Drift, string? Date);
    private sealed record RawCredit(string? File, string? Title, string? Author, string? Source, string? License);
    private sealed record RawDownload(string? Path, long Bytes, string? Sha256);

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex IdPattern();

    [GeneratedRegex(@"^\d+:\d+$")]
    private static partial Regex AspectPattern();

    /// <summary>Parses recipes.json as written by CutWire-Ansible's build-recipes.py. Recipes with a bad id or an unsafe download path are dropped, and so are demos with unsafe paths.</summary>
    public static RecipeLibrary Parse(string json)
    {
        var raw = JsonSerializer.Deserialize<Raw>(json, Json) ?? throw new FormatException("recipes.json is empty");
        var recipes = new List<RecipeDto>();
        var files = new Dictionary<string, RecipeFile>(StringComparer.Ordinal);
        foreach (var r in raw.Recipes ?? [])
        {
            if (r.Id is null || !IdPattern().IsMatch(r.Id) || recipes.Any(x => x.Id == r.Id)) continue;
            if (string.IsNullOrWhiteSpace(r.Title) || r.Download is not { Bytes: > 0 } download || !SfxIndex.SafeRel(download.Path)) continue;
            var sha = download.Sha256 is { Length: 64 } s && s.All(char.IsAsciiHexDigit) ? s.ToLowerInvariant() : null;

            var demos = new List<RecipeDemoDto>();
            foreach (var d in r.Demos ?? [])
            {
                if (d.Aspect is null || !AspectPattern().IsMatch(d.Aspect) || d.Video is null || d.Poster is null
                    || !SfxIndex.SafeRel(d.Video.Path) || !SfxIndex.SafeRel(d.Poster.Path)) continue;
                files[d.Video.Path!] = new RecipeFile(false, null);
                files[d.Poster.Path!] = new RecipeFile(false, null);
                demos.Add(new RecipeDemoDto(d.Aspect, d.Width, d.Height, d.DurationSec, Url(d.Video.Path!), d.Video.Bytes,
                    Url(d.Poster.Path!), d.Poster.Width, d.Poster.Height));
            }

            files[download.Path!] = new RecipeFile(true, sha);
            var requires = r.Requires;
            recipes.Add(new RecipeDto(
                r.Id, r.Version ?? "", r.Title, r.Summary ?? "", r.Description ?? "", Strings(r.Tags), Strings(r.Features), Strings(r.Limitations),
                r.MinDrift ?? "", r.Duration ?? new RecipeDurationDto(0, 0, 0),
                (r.Inputs ?? []).Where(i => !string.IsNullOrEmpty(i.Key)).Select(i => new RecipeInputDto(i.Key!, i.Type ?? "", i.Label ?? i.Key!, i.Required)).ToList(),
                new RecipeRequiresDto(Strings(requires?.Addons), Strings(requires?.OptionalAddons), Strings(requires?.Procedurals), requires?.Billable ?? false),
                demos,
                r.ProducedWith is { Drift: { Length: > 0 } drift } p ? new RecipeProducedWithDto(drift, p.Date ?? "") : null,
                (r.Credits ?? []).Where(c => !string.IsNullOrEmpty(c.File)).Select(c => new RecipeCreditDto(
                    c.File!, c.Title ?? "", c.Author ?? "", HttpUrl(c.Source), c.License ?? "")).ToList(),
                new RecipeDownloadDto(Url(download.Path!), download.Path!.Split('/')[^1], download.Bytes, sha ?? "")));
        }

        return new RecipeLibrary(HttpUrl(raw.Repo), recipes, files);
    }

    private static IReadOnlyList<string> Strings(List<string>? values) => values?.Where(v => !string.IsNullOrWhiteSpace(v)).ToList() ?? [];

    private static string Url(string path) => $"{FilesBase}/{string.Join('/', path.Split('/').Select(Uri.EscapeDataString))}";

    private static string? HttpUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? uri.AbsoluteUri : null;
}
