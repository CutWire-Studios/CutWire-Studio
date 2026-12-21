using CutWire.Studio.Api.Http;
using CutWire.Studio.Application.Recipes;
using CutWire.Studio.Infrastructure.Recipes;
using Microsoft.Net.Http.Headers;

namespace CutWire.Studio.Api.Endpoints;

public static class RecipeEndpoints
{
    /// <summary>Drift AI Recipes: the listing from recipes.json and the files it names, from the read-only <c>Recipes:Path</c> directory.</summary>
    public static void MapRecipes(this RouteGroupBuilder api)
    {
        var recipes = api.MapGroup("/recipes").WithTags("Recipes");

        recipes.MapGet("", (HttpContext http, FileRecipeSource source) =>
            {
                var data = source.Load();
                return http.JsonWithEtag(new RecipeLibraryDto(data.Recipes.Count > 0, data.Repo, data.Recipes));
            })
            .WithName("GetRecipes")
            .Produces<RecipeLibraryDto>();

        recipes.MapMethods("/files/{**path}", ["GET", "HEAD"], (string path, FileRecipeSource source, HttpContext http) =>
            {
                if (source.Resolve(path) is not var (full, file)) return Results.NotFound();
                http.Response.Headers.XContentTypeOptions = "nosniff";
                // Media names carry a content key, so they never change; a zip keeps its name when the shared skill is rebuilt.
                http.Response.Headers.CacheControl = file.Download ? "public, max-age=3600" : "public, max-age=31536000, immutable";
                return Results.File(new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete), ContentType(full),
                    fileDownloadName: file.Download ? Path.GetFileName(full) : null, lastModified: File.GetLastWriteTimeUtc(full),
                    entityTag: file.Sha256 is { } sha ? new EntityTagHeaderValue($"\"{sha}\"") : null, enableRangeProcessing: true);
            })
            .WithName("GetRecipeFile")
            .Produces(StatusCodes.Status200OK, contentType: "video/mp4", additionalContentTypes: ["image/webp", "application/zip"])
            .Produces(StatusCodes.Status206PartialContent)
            .Produces(StatusCodes.Status404NotFound)
            .DisableRateLimiting();
    }

    private static string ContentType(string file) => Path.GetExtension(file).ToLowerInvariant() switch
    {
        ".mp4" => "video/mp4",
        ".webp" => "image/webp",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".zip" => "application/zip",
        _ => "application/octet-stream",
    };
}
