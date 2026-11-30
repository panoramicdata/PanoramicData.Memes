namespace PanoramicData.Memes.Core;

/// <summary>One codec-rendered comparison sample and the settings it represents.</summary>
public sealed record PresetSample(string Name, string Url, int Width, double FramesPerSecond, int Quality, FrameInterpolation Interpolation, MemeOutputFormat Format, long Size);

/// <summary>A comparison encoding request with its caption document.</summary>
public sealed record PresetRender(string Name, MemeRequest Request, string Subtitles, FrameInterpolation PresetInterpolation);
