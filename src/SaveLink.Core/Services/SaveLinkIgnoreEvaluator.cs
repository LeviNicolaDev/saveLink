using System.Text;
using System.Text.RegularExpressions;

namespace SaveLink.Core.Services;

public sealed class SaveLinkIgnoreEvaluator : IIgnoreRuleEvaluator
{
    private static readonly string[] SecurityExcludedNames = [".savelink_trash"];
    private static readonly string[] SecurityExcludedSuffixes = [".part", "-wal", "-shm"];
    private readonly IReadOnlyList<IgnoreRule> _rules;

    private SaveLinkIgnoreEvaluator(IReadOnlyList<IgnoreRule> rules)
    {
        _rules = rules;
    }

    public static async Task<SaveLinkIgnoreEvaluator> LoadAsync(
        string rootDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        cancellationToken.ThrowIfCancellationRequested();

        var fullRootDirectory = Path.GetFullPath(rootDirectory);

        if (!Directory.Exists(fullRootDirectory))
        {
            throw new DirectoryNotFoundException($"The ignore-rule root directory does not exist: {fullRootDirectory}");
        }

        var rules = new List<IgnoreRule>();
        await LoadDirectoryRulesAsync(fullRootDirectory, fullRootDirectory, rules, cancellationToken);
        return new SaveLinkIgnoreEvaluator(rules.AsReadOnly());
    }

    public bool ShouldIgnore(string relativePath)
    {
        var normalizedPath = NormalizeRelativePath(relativePath);

        if (IsSecurityExcluded(normalizedPath))
        {
            return true;
        }

        var ignored = false;

        foreach (var rule in _rules)
        {
            if (rule.Matches(normalizedPath))
            {
                ignored = !rule.IsNegated;
            }
        }

        return ignored;
    }

    internal static string NormalizeRelativePath(string relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        var normalizedPath = relativePath.Replace('\\', '/');

        if (Path.IsPathRooted(relativePath) || normalizedPath.StartsWith('/') ||
            (normalizedPath.Length >= 2 && char.IsLetter(normalizedPath[0]) && normalizedPath[1] == ':'))
        {
            throw new ArgumentException("The path must be relative.", nameof(relativePath));
        }

        var segments = normalizedPath.Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length == 0 || segments.Any(segment => segment is "." or ".."))
        {
            throw new ArgumentException("The path must identify a location inside the sync root.", nameof(relativePath));
        }

        return string.Join('/', segments);
    }

    internal static bool IsSecurityExcluded(string normalizedPath)
    {
        return normalizedPath
            .Split('/')
            .Any(segment =>
                SecurityExcludedNames.Contains(segment, StringComparer.OrdinalIgnoreCase) ||
                SecurityExcludedSuffixes.Any(suffix => segment.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)));
    }

    private static async Task LoadDirectoryRulesAsync(
        string rootDirectory,
        string currentDirectory,
        List<IgnoreRule> rules,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ignoreFilePath = Path.Combine(currentDirectory, ".savelinkignore");

        if (File.Exists(ignoreFilePath))
        {
            var lines = await File.ReadAllLinesAsync(ignoreFilePath, cancellationToken);
            var basePath = Path.GetRelativePath(rootDirectory, currentDirectory);

            if (basePath == ".")
            {
                basePath = string.Empty;
            }
            else
            {
                basePath = basePath.Replace('\\', '/');
            }

            foreach (var line in lines)
            {
                var rule = IgnoreRule.Parse(line, basePath);

                if (rule is not null)
                {
                    rules.Add(rule);
                }
            }
        }

        var childDirectories = Directory
            .EnumerateDirectories(currentDirectory)
            .Where(directory => (File.GetAttributes(directory) & FileAttributes.ReparsePoint) == 0)
            .OrderBy(Path.GetFileName, StringComparer.Ordinal);

        foreach (var childDirectory in childDirectories)
        {
            await LoadDirectoryRulesAsync(rootDirectory, childDirectory, rules, cancellationToken);
        }
    }

    private sealed class IgnoreRule
    {
        private readonly Regex _pattern;
        private readonly string _basePath;

        private IgnoreRule(string basePath, Regex pattern, bool isNegated)
        {
            _basePath = basePath;
            _pattern = pattern;
            IsNegated = isNegated;
        }

        public bool IsNegated { get; }

        public static IgnoreRule? Parse(string line, string basePath)
        {
            var pattern = line.Trim();

            if (pattern.Length == 0 || pattern.StartsWith('#'))
            {
                return null;
            }

            var isNegated = pattern.StartsWith('!');

            if (isNegated)
            {
                pattern = pattern[1..].TrimStart();
            }

            pattern = pattern.Replace('\\', '/').TrimStart('/');

            if (pattern.Length == 0)
            {
                return null;
            }

            if (pattern.EndsWith('/'))
            {
                pattern = pattern.TrimEnd('/');
            }

            var hasDirectorySeparator = pattern.Contains('/');
            var regexPattern = new StringBuilder("^");

            if (!hasDirectorySeparator)
            {
                regexPattern.Append("(?:^|.*/)");
            }

            for (var index = 0; index < pattern.Length; index++)
            {
                var character = pattern[index];

                if (character == '*')
                {
                    if (index + 1 < pattern.Length && pattern[index + 1] == '*')
                    {
                        if (index + 2 < pattern.Length && pattern[index + 2] == '/')
                        {
                            regexPattern.Append("(?:.*/)?");
                            index += 2;
                        }
                        else
                        {
                            regexPattern.Append(".*");
                            index++;
                        }
                    }
                    else
                    {
                        regexPattern.Append("[^/]*");
                    }
                }
                else if (character == '?')
                {
                    regexPattern.Append("[^/]");
                }
                else
                {
                    regexPattern.Append(Regex.Escape(character.ToString()));
                }
            }

            regexPattern.Append("(?:/.*)?$");
            var regex = new Regex(
                regexPattern.ToString(),
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
            return new IgnoreRule(basePath, regex, isNegated);
        }

        public bool Matches(string relativePath)
        {
            var pathFromBase = relativePath;

            if (_basePath.Length > 0)
            {
                if (!relativePath.StartsWith(_basePath + "/", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                pathFromBase = relativePath[(_basePath.Length + 1)..];
            }

            return _pattern.IsMatch(pathFromBase);
        }
    }
}
