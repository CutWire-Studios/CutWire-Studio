using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Shouldly;

namespace CutWire.Studio.IntegrationTests;

public sealed class RecipeTests : IDisposable
{
    private const string Sha = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private readonly string _dir = Directory.CreateTempSubdirectory("recipes-").FullName;
    private readonly StudioFactory _factory;
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    public RecipeTests()
    {
        _factory = new StudioFactory(configure: b => b.UseSetting("Recipes:Path", _dir));
        Directory.CreateDirectory(Path.Combine(_dir, "flash-sale"));
        File.WriteAllText(Path.Combine(_dir, "flash-sale", "demo-9x16.abc.mp4"), "MP4DATA-0123456789");
        File.WriteAllText(Path.Combine(_dir, "flash-sale", "poster-9x16.abc.webp"), "WEBP");
        File.WriteAllText(Path.Combine(_dir, "flash-sale", "drift-recipe-flash-sale-2.0.0.zip"), "ZIPDATA");
        File.WriteAllText(Path.Combine(_dir, "secret.txt"), "not listed");
        WriteManifest("Flash sale");
    }

    public void Dispose()
    {
        _factory.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    private void WriteManifest(string title, DateTime? stamp = null)
    {
        var path = Path.Combine(_dir, "recipes.json");
        File.WriteAllText(path, $$$"""
            {"schema": 1, "repo": "https://example.com/recipes", "recipes": [{
              "id": "flash-sale", "version": "2.0.0", "title": "{{{title}}}", "summary": "A sale clip.", "minDrift": "1.0.0",
              "features": ["text"], "duration": {"min": 8, "max": 11, "default": 9.4},
              "inputs": [{"key": "brand", "type": "text", "label": "Brand name", "required": true}],
              "requires": {"addons": ["fonts.essentials"], "optionalAddons": [], "procedurals": [], "billable": false},
              "demos": [
                {"aspect": "9:16", "width": 1080, "height": 1920, "durationSec": 9.4,
                 "video": {"path": "flash-sale/demo-9x16.abc.mp4", "bytes": 18}, "poster": {"path": "flash-sale/poster-9x16.abc.webp", "width": 720, "height": 1280}},
                {"aspect": "1:1", "width": 1080, "height": 1080, "durationSec": 9.4,
                 "video": {"path": "../secret.txt", "bytes": 1}, "poster": {"path": "flash-sale/poster-9x16.abc.webp", "width": 720, "height": 720}}
              ],
              "producedWith": {"drift": "1.0.0", "date": "2026-12-18"},
              "credits": [{"file": "recipes/flash-sale/assets/a.png", "title": "A", "author": "B", "source": "javascript:alert(1)", "license": "CC BY 4.0"}],
              "download": {"path": "flash-sale/drift-recipe-flash-sale-2.0.0.zip", "bytes": 7, "sha256": "{{{Sha}}}"}
            }]}
            """);
        if (stamp is { } s) File.SetLastWriteTimeUtc(path, s);
    }

    private async Task<JsonNode> Library(HttpClient client) =>
        JsonNode.Parse(await client.GetStringAsync("/api/v1/recipes", Ct))!;

    [Fact]
    public async Task ListsRecipesAndServesTheirFiles()
    {
        var client = _factory.Browser();

        var library = await Library(client);
        library["available"]!.GetValue<bool>().ShouldBeTrue();
        library["repo"]!.GetValue<string>().ShouldBe("https://example.com/recipes");
        var recipe = library["recipes"]!.AsArray().ShouldHaveSingleItem()!;
        recipe["title"]!.GetValue<string>().ShouldBe("Flash sale");
        recipe["credits"]![0]!["source"].ShouldBeNull();
        var demo = recipe["demos"]!.AsArray().ShouldHaveSingleItem()!;
        demo["videoUrl"]!.GetValue<string>().ShouldBe("/api/v1/recipes/files/flash-sale/demo-9x16.abc.mp4");

        var request = new HttpRequestMessage(HttpMethod.Get, demo["videoUrl"]!.GetValue<string>()) { Headers = { Range = new RangeHeaderValue(4, 8) } };
        var partial = await client.SendAsync(request, Ct);
        partial.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        (await partial.Content.ReadAsStringAsync(Ct)).ShouldBe("ATA-0");
        partial.Content.Headers.ContentType!.MediaType.ShouldBe("video/mp4");
        partial.Headers.CacheControl!.ToString().ShouldBe("public, max-age=31536000, immutable");
        partial.Content.Headers.ContentDisposition.ShouldBeNull();

        var poster = await client.GetAsync(demo["posterUrl"]!.GetValue<string>(), Ct);
        poster.Content.Headers.ContentType!.MediaType.ShouldBe("image/webp");

        var zip = await client.GetAsync(recipe["download"]!["url"]!.GetValue<string>(), Ct);
        zip.StatusCode.ShouldBe(HttpStatusCode.OK);
        zip.Content.Headers.ContentType!.MediaType.ShouldBe("application/zip");
        zip.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        zip.Content.Headers.ContentDisposition.FileName.ShouldBe("drift-recipe-flash-sale-2.0.0.zip");
        zip.Headers.ETag!.Tag.ShouldBe($"\"{Sha}\"");
        zip.Headers.CacheControl!.ToString().ShouldBe("public, max-age=3600");
    }

    [Fact]
    public async Task ReReadsTheManifestWhenItChanges()
    {
        var client = _factory.Browser();
        (await Library(client))["recipes"]![0]!["title"]!.GetValue<string>().ShouldBe("Flash sale");

        WriteManifest("Flash sale, renamed", DateTime.UtcNow.AddMinutes(1));

        (await Library(client))["recipes"]![0]!["title"]!.GetValue<string>().ShouldBe("Flash sale, renamed");
    }

    [Theory]
    [InlineData("/api/v1/recipes/files/secret.txt")]
    [InlineData("/api/v1/recipes/files/recipes.json")]
    [InlineData("/api/v1/recipes/files/flash-sale/..%2Fsecret.txt")]
    [InlineData("/api/v1/recipes/files/%2e%2e/%2e%2e/etc/passwd")]
    [InlineData("/api/v1/recipes/files/flash-sale/missing.mp4")]
    public async Task ServesOnlyFilesTheManifestNames(string path)
    {
        var response = await _factory.Browser().GetAsync(path, Ct);

        response.StatusCode.ShouldBeOneOf(HttpStatusCode.NotFound, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ListedFileMissingOnDiskIsNotFound()
    {
        File.Delete(Path.Combine(_dir, "flash-sale", "poster-9x16.abc.webp"));

        (await _factory.Browser().GetAsync("/api/v1/recipes/files/flash-sale/poster-9x16.abc.webp", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MissingManifestListsNothing()
    {
        File.Delete(Path.Combine(_dir, "recipes.json"));

        var response = await _factory.Browser().GetAsync("/api/v1/recipes", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var library = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!;
        library["available"]!.GetValue<bool>().ShouldBeFalse();
        library["recipes"]!.AsArray().ShouldBeEmpty();
        (await _factory.Browser().GetAsync("/api/v1/recipes/files/flash-sale/demo-9x16.abc.mp4", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UnconfiguredPathListsNothing()
    {
        using var factory = new StudioFactory();

        var library = JsonNode.Parse(await factory.Browser().GetStringAsync("/api/v1/recipes", Ct))!;

        library["available"]!.GetValue<bool>().ShouldBeFalse();
    }
}
