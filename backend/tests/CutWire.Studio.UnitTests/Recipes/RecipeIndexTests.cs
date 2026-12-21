using CutWire.Studio.Application.Recipes;
using Shouldly;

namespace CutWire.Studio.UnitTests.Recipes;

public class RecipeIndexTests
{
    private static string Recipe(string id, string download, string video = "a/demo.mp4", string poster = "a/poster.webp") => $$$"""
        {"id": "{{{id}}}", "version": "1.0.0", "title": "Title", "summary": "S", "minDrift": "1.0.0",
         "inputs": [{"key": "brand", "type": "text", "required": true}, {"type": "text"}],
         "demos": [{"aspect": "9:16", "width": 1080, "height": 1920, "durationSec": 9.4,
                    "video": {"path": "{{{video}}}", "bytes": 10}, "poster": {"path": "{{{poster}}}", "width": 720, "height": 1280}}],
         "credits": [{"file": "recipes/a/x.png", "title": "X", "author": "Y", "source": "https://example.com/x", "license": "CC BY 4.0"}],
         "download": {"path": "{{{download}}}", "bytes": 5, "sha256": "{{{new string('A', 64)}}}"}}
        """;

    [Fact]
    public void MapsRecipesToUrlsAndListsTheirFiles()
    {
        var data = RecipeIndex.Parse($$"""{"schema": 1, "repo": "https://example.com/recipes", "recipes": [{{Recipe("flash-sale", "a/drift recipe.zip")}}]}""");

        data.Repo.ShouldBe("https://example.com/recipes");

        var recipe = data.Recipes.ShouldHaveSingleItem();
        recipe.Id.ShouldBe("flash-sale");
        recipe.Inputs.ShouldHaveSingleItem().Label.ShouldBe("brand");
        recipe.Download.Url.ShouldBe("/api/v1/recipes/files/a/drift%20recipe.zip");
        recipe.Download.FileName.ShouldBe("drift recipe.zip");
        recipe.Download.Sha256.ShouldBe(new string('a', 64));
        recipe.Demos.ShouldHaveSingleItem().PosterUrl.ShouldBe("/api/v1/recipes/files/a/poster.webp");
        recipe.Credits.ShouldHaveSingleItem().Source.ShouldBe("https://example.com/x");
        recipe.ProducedWith.ShouldBeNull();
        data.Files.Keys.ShouldBe(["a/demo.mp4", "a/poster.webp", "a/drift recipe.zip"], ignoreOrder: true);
        data.Files["a/drift recipe.zip"].Download.ShouldBeTrue();
        data.Files["a/demo.mp4"].Download.ShouldBeFalse();
    }

    [Theory]
    [InlineData("Bad_Id", "a/x.zip")]
    [InlineData("ok", "../x.zip")]
    [InlineData("ok", "/etc/passwd")]
    [InlineData("ok", "a\\\\x.zip")]
    public void DropsRecipesWithABadIdOrDownloadPath(string id, string download)
    {
        var data = RecipeIndex.Parse($$"""{"recipes": [{{Recipe(id, download)}}]}""");

        data.Recipes.ShouldBeEmpty();
        data.Files.ShouldBeEmpty();
    }

    [Fact]
    public void DropsDemosWithUnsafePaths()
    {
        var data = RecipeIndex.Parse($$"""{"recipes": [{{Recipe("ok", "a/x.zip", video: "a/../../secret")}}]}""");

        data.Recipes.ShouldHaveSingleItem().Demos.ShouldBeEmpty();
        data.Files.Keys.ShouldBe(["a/x.zip"]);
    }

    [Fact]
    public void KeepsTheFirstOfDuplicateIds()
    {
        var data = RecipeIndex.Parse($$"""{"recipes": [{{Recipe("ok", "a/1.zip")}}, {{Recipe("ok", "a/2.zip")}}]}""");

        data.Recipes.ShouldHaveSingleItem().Download.FileName.ShouldBe("1.zip");
    }
}
