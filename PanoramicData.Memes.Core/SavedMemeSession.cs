namespace PanoramicData.Memes.Core;

/// <summary>A browser session containing portable project JSON.</summary>
public sealed record SavedMemeSession(Guid Id, string Json);

/// <summary>A previous editing session shown in the browser session list.</summary>
public sealed record MemeSessionSummary(Guid Id, string Name, DateTimeOffset UpdatedAt);
