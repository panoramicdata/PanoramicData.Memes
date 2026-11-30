using Microsoft.JSInterop;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private sealed record ExportPreset(string Name, int Width, double Fps, int Quality, FrameInterpolation Interpolation);
	private FrameInterpolation Interpolation { get; set; }
	private int _presetIndex;
	private string _exportView = "settings";
	private PresetSample[] _presetSamples = [];
	private readonly HashSet<string> _presetFailures = [];
	private string _presetDescription = string.Empty;
	private void ResetPresetSamples()
	{
		_presetSamples = [];
		_presetFailures.Clear();
		_presetDescription = string.Empty;
		_presetIndex = 0;
		_exportView = "settings";
	}

	private Task RenderPresetFramesAsync() => RenderPresetsAsync(false);
	private Task RenderPresetMotionAsync() => RenderPresetsAsync(true);
	private async Task RenderPresetsAsync(bool motion)
	{
		if (_video is null || _module is null || !_inClip || !_frameMarkersReady) { return; }
		await WorkAsync("Rendering preset comparisons…", async token =>
		{
			await InvokeBrowserAsync("pauseSource").ConfigureAwait(true);
			var frame = await InvokePresetAsync<SourceFrame>("currentFrame", token).ConfigureAwait(true);
			var start = Math.Clamp(frame.Start, _range.Start, Math.BitDecrement(_range.End));
			var end = Math.Min(_range.End, motion ? start + 1 : frame.End);
			var requests = new[] {
				BuildPreset(new ExportPreset("Small", 240, 12, 55, FrameInterpolation.None), start, end, motion),
				BuildPreset(new ExportPreset("Balanced", 480, 24, 80, FrameInterpolation.Blend), start, end, motion),
				BuildPreset(new ExportPreset("High", 720, 60, 95, FrameInterpolation.Motion), start, end, motion),
				BuildPreset(new ExportPreset("Current settings", OutputWidth, FramesPerSecond, OutputQuality, Interpolation), start, end, motion)
			};
			_presetSamples = await InvokePresetAsync<PresetSample[]>("renderPresetSamples", token, requests, _video).ConfigureAwait(true);
			_presetFailures.Clear();
			_presetIndex = 0;
			_presetDescription = $"{(motion ? "Motion samples" : "Current frame")} at {SourceClock(start)} · {FormatName(OutputFormat)}";
			_exportView = "compare";
		}).ConfigureAwait(true);
	}

	private async ValueTask<T> InvokePresetAsync<T>(string method, CancellationToken token, params object?[] arguments)
	{
		try
		{
			return await _module!.InvokeAsync<T>(method, token, arguments).ConfigureAwait(true);
		}
		catch (JSException exception)
		{
			throw new InvalidOperationException(exception.Message, exception);
		}
	}

	private PresetRender BuildPreset(ExportPreset preset, double start, double end, bool motion)
	{
		var duration = end - start;
		var offset = start - _range.Start;
		var captions = CaptionsForInterval(offset, duration);
		var request = new MemeRequest { IncludeAudio = motion && IncludeAudio, VideoUrl = _loadedUrl, Start = start, End = end, Width = preset.Width, FramesPerSecond = preset.Fps, Quality = preset.Quality, Format = OutputFormat, Interpolation = motion ? preset.Interpolation : FrameInterpolation.None, Loop = false, Captions = captions };
		request.Validate();
		var subtitles = AssSubtitles.Create(captions, preset.Width, Math.Max(1, (int)Math.Round((double)preset.Width * _video!.Height / _video.Width)));
		return new PresetRender(preset.Name, request, subtitles, preset.Interpolation);
	}

	private List<Caption> CaptionsForInterval(double offset, double duration) => _captions.Where(caption => caption.End > offset && caption.Start < offset + duration).Select(caption => SampleCaption(caption, offset, duration)).ToList();

	private static Caption SampleCaption(Caption original, double offset, double duration)
	{
		var caption = new Caption { Text = original.Text, Start = Math.Max(0, original.Start - offset), End = Math.Min(duration, original.End - offset) };
		original.CopyTo(caption);
		return caption;
	}

	private void ApplyPreset(PresetSample sample)
	{
		OutputWidth = sample.Width;
		FramesPerSecond = sample.FramesPerSecond;
		OutputQuality = sample.Quality;
		Interpolation = sample.Interpolation;
		_exportView = "settings";
	}
}
