using SaveLink.Core.Services;

namespace SaveLink.Tests;

public sealed class SaveLinkIgnoreEvaluatorTests : IAsyncLifetime
{
    private readonly string _temporaryDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public Task InitializeAsync()
    {
        Directory.CreateDirectory(_temporaryDirectory);
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_temporaryDirectory, recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task ShouldIgnore_GlobalRules_SupportWildcardsAndNestedPaths()
    {
        await File.WriteAllTextAsync(
            Path.Combine(_temporaryDirectory, ".savelinkignore"),
            "# generated files\n*.tmp\ncache/**\nreport-?.txt\n**/secrets.txt\n");
        var evaluator = await SaveLinkIgnoreEvaluator.LoadAsync(_temporaryDirectory);

        Assert.True(evaluator.ShouldIgnore("draft.tmp"));
        Assert.True(evaluator.ShouldIgnore("folder/draft.tmp"));
        Assert.True(evaluator.ShouldIgnore("cache/nested/item.bin"));
        Assert.True(evaluator.ShouldIgnore("report-1.txt"));
        Assert.True(evaluator.ShouldIgnore("folder/deep/secrets.txt"));
        Assert.False(evaluator.ShouldIgnore("report-10.txt"));
        Assert.False(evaluator.ShouldIgnore("notes.txt"));
    }

    [Fact]
    public async Task ShouldIgnore_LocalRules_ApplyOnlyWithinTheirDirectory()
    {
        var localDirectory = Path.Combine(_temporaryDirectory, "private");
        Directory.CreateDirectory(localDirectory);
        await File.WriteAllTextAsync(Path.Combine(localDirectory, ".savelinkignore"), "*.secret\n");
        var evaluator = await SaveLinkIgnoreEvaluator.LoadAsync(_temporaryDirectory);

        Assert.True(evaluator.ShouldIgnore("private/key.secret"));
        Assert.False(evaluator.ShouldIgnore("public/key.secret"));
        Assert.False(evaluator.ShouldIgnore("key.secret"));
    }

    [Fact]
    public async Task ShouldIgnore_LocalNegation_OverridesEarlierGlobalRule()
    {
        var localDirectory = Path.Combine(_temporaryDirectory, "documents");
        Directory.CreateDirectory(localDirectory);
        await File.WriteAllTextAsync(Path.Combine(_temporaryDirectory, ".savelinkignore"), "*.log\n");
        await File.WriteAllTextAsync(Path.Combine(localDirectory, ".savelinkignore"), "!keep.log\n");
        var evaluator = await SaveLinkIgnoreEvaluator.LoadAsync(_temporaryDirectory);

        Assert.False(evaluator.ShouldIgnore("documents/keep.log"));
        Assert.True(evaluator.ShouldIgnore("documents/other.log"));
        Assert.True(evaluator.ShouldIgnore("other/keep.log"));
    }

    [Theory]
    [InlineData(".savelink_trash")]
    [InlineData(".savelink_trash/deleted.txt")]
    [InlineData("nested/.savelink_trash/deleted.txt")]
    [InlineData("upload.part")]
    [InlineData("nested/upload.part")]
    [InlineData("database-wal")]
    [InlineData("nested/database-shm")]
    public async Task ShouldIgnore_SecurityRulesCannotBeOverridden(string relativePath)
    {
        await File.WriteAllTextAsync(
            Path.Combine(_temporaryDirectory, ".savelinkignore"),
            "!**\n");
        var evaluator = await SaveLinkIgnoreEvaluator.LoadAsync(_temporaryDirectory);

        Assert.True(evaluator.ShouldIgnore(relativePath));
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("C:\\outside.txt")]
    [InlineData("/outside.txt")]
    [InlineData("folder/../outside.txt")]
    public async Task ShouldIgnore_InvalidRelativePath_Throws(string relativePath)
    {
        var evaluator = await SaveLinkIgnoreEvaluator.LoadAsync(_temporaryDirectory);

        Assert.Throws<ArgumentException>(() => evaluator.ShouldIgnore(relativePath));
    }

    [Fact]
    public async Task LoadAsync_MissingRootDirectory_Throws()
    {
        var missingDirectory = Path.Combine(_temporaryDirectory, "missing");

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => SaveLinkIgnoreEvaluator.LoadAsync(missingDirectory));
    }

    [Fact]
    public async Task SyncScope_FullFolder_UsesIgnoreAndSecurityRules()
    {
        await File.WriteAllTextAsync(Path.Combine(_temporaryDirectory, ".savelinkignore"), "*.tmp\n");
        var evaluator = await SaveLinkIgnoreEvaluator.LoadAsync(_temporaryDirectory);
        var scope = new SyncScope(_temporaryDirectory, evaluator);

        Assert.Equal(SyncScopeMode.FullFolder, scope.Mode);
        Assert.True(scope.ShouldInclude("notes.txt"));
        Assert.True(scope.ShouldIgnore("draft.tmp"));
        Assert.True(scope.ShouldIgnore(".savelink_trash/file.txt"));
    }

    [Fact]
    public async Task SyncScope_SelectiveFiles_IncludesOnlyExplicitNonIgnoredFiles()
    {
        await File.WriteAllTextAsync(Path.Combine(_temporaryDirectory, ".savelinkignore"), "*.tmp\n");
        var evaluator = await SaveLinkIgnoreEvaluator.LoadAsync(_temporaryDirectory);
        var scope = new SyncScope(
            _temporaryDirectory,
            ["notes.txt", "draft.tmp", ".savelink_trash/deleted.txt"],
            evaluator);

        Assert.Equal(SyncScopeMode.SelectiveFiles, scope.Mode);
        Assert.True(scope.ShouldInclude("notes.txt"));
        Assert.False(scope.ShouldInclude("other.txt"));
        Assert.True(scope.ShouldIgnore("draft.tmp"));
        Assert.True(scope.ShouldIgnore(".savelink_trash/deleted.txt"));
        Assert.Equal(3, scope.SelectedFiles.Count);
    }

    [Fact]
    public async Task SyncScope_SelectiveFiles_RejectsPathsOutsideTheRoot()
    {
        var evaluator = await SaveLinkIgnoreEvaluator.LoadAsync(_temporaryDirectory);

        Assert.Throws<ArgumentException>(() => new SyncScope(_temporaryDirectory, ["../outside.txt"], evaluator));
    }
}
