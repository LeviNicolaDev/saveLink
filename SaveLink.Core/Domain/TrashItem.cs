namespace SaveLink.Core.Domain;

public sealed record TrashItem(string Id, string RelativePath, DateTimeOffset DeletedAtUtc);
