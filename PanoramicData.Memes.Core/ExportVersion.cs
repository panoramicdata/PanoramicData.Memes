namespace PanoramicData.Memes.Core;

/// <summary>Persisted encoded-file metadata, independent of a temporary browser URL.</summary>
public sealed record ExportFile(MemeOutputFormat Format, long Size, int Width, double FramesPerSecond);

/// <summary>A dated export and the exact project settings used to create it.</summary>
public sealed record ExportVersion(Guid Id, Guid SessionId, DateTimeOffset CreatedAt, string ProjectJson, string AppVersion, ExportFile File);

/// <summary>Session context captured before encoding a new version.</summary>
public sealed record ExportContext(Guid SessionId, string ProjectJson, string AppVersion);
