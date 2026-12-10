namespace SaveLink.Core.Services;

public enum SyncScopeMode
{
    FullFolder,
    SelectiveFiles
}

public sealed class SyncScope
{
    private readonly IIgnoreRuleEvaluator _ignoreRuleEvaluator;
    private readonly HashSet<string> _selectedFiles;
    private readonly IReadOnlyCollection<string> _selectedFilesView;

    public SyncScope(string rootDirectory, IIgnoreRuleEvaluator ignoreRuleEvaluator)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        ArgumentNullException.ThrowIfNull(ignoreRuleEvaluator);

        RootDirectory = Path.GetFullPath(rootDirectory);
        Mode = SyncScopeMode.FullFolder;
        _ignoreRuleEvaluator = ignoreRuleEvaluator;
        _selectedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _selectedFilesView = Array.AsReadOnly(Array.Empty<string>());
    }

    public SyncScope(
        string rootDirectory,
        IEnumerable<string> selectedFiles,
        IIgnoreRuleEvaluator ignoreRuleEvaluator)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        ArgumentNullException.ThrowIfNull(selectedFiles);
        ArgumentNullException.ThrowIfNull(ignoreRuleEvaluator);

        RootDirectory = Path.GetFullPath(rootDirectory);
        Mode = SyncScopeMode.SelectiveFiles;
        _ignoreRuleEvaluator = ignoreRuleEvaluator;
        _selectedFiles = selectedFiles
            .Select(SaveLinkIgnoreEvaluator.NormalizeRelativePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        _selectedFilesView = Array.AsReadOnly(_selectedFiles.Order(StringComparer.OrdinalIgnoreCase).ToArray());
    }

    public string RootDirectory { get; }

    public SyncScopeMode Mode { get; }

    public IReadOnlyCollection<string> SelectedFiles => _selectedFilesView;

    public bool ShouldIgnore(string relativePath)
    {
        var normalizedPath = SaveLinkIgnoreEvaluator.NormalizeRelativePath(relativePath);

        if (SaveLinkIgnoreEvaluator.IsSecurityExcluded(normalizedPath) || _ignoreRuleEvaluator.ShouldIgnore(normalizedPath))
        {
            return true;
        }

        return Mode == SyncScopeMode.SelectiveFiles && !_selectedFiles.Contains(normalizedPath);
    }

    public bool ShouldInclude(string relativePath) => !ShouldIgnore(relativePath);
}
