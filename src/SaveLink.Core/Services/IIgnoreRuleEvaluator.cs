namespace SaveLink.Core.Services;

public interface IIgnoreRuleEvaluator
{
    bool ShouldIgnore(string relativePath);
}
