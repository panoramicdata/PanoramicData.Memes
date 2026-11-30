using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private bool IncludeAudio { get; set; }
	private double? _sourceDefaultFps;
	private void UseSourceOutputDefaults(VideoInfo video)
	{
		OutputWidth = video.Width;
		FramesPerSecond = double.IsFinite(video.FrameRate) && video.FrameRate > 0 ? video.FrameRate : 30;
		_sourceDefaultFps = FramesPerSecond;
	}
	private void RefineSourceFrameRate(double frameRate)
	{
		if (!_sourceDefaultFps.HasValue || !double.IsFinite(frameRate) || frameRate <= 0) { return; }
		if (Math.Abs(FramesPerSecond - _sourceDefaultFps.Value) < 1e-9) { FramesPerSecond = frameRate; }
		_sourceDefaultFps = frameRate;
	}
}
