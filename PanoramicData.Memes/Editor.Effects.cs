using Microsoft.JSInterop;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private readonly ClipEffects _effects = ClipEffects.CreateDefault();
	private int RenderFrameCount => Math.Max(1, (int)Math.Ceiling(Duration * FramesPerSecond - 1e-9));
	private int PaddedFrameCount => (ClipFrameCount > 0 ? ClipFrameCount : RenderFrameCount) + _effects.StartBlackFrames + _effects.EndBlackFrames;
	private double OutputPlaybackTime => Math.Clamp((_paddingPosition ?? _playhead) + _effects.StartBlackFrames / (double)FramesPerSecond, 0, PaddedDuration);
	private double PaddedDuration => Duration + (_effects.StartBlackFrames + _effects.EndBlackFrames) / (double)FramesPerSecond;
	private int ContentOutputFrame => _timeline is null ? Math.Clamp((int)Math.Floor(_playhead * FramesPerSecond + 1e-7) + 1, 1, RenderFrameCount) : OutputFrame;
	private int PaddedOutputFrame => _paddingPosition is { } position ? PaddingFrame(position) : Math.Clamp(ContentOutputFrame + _effects.StartBlackFrames, 1, PaddedFrameCount);
	private int PaddingFrame(double position) => position < 0 ? Math.Clamp(_effects.StartBlackFrames + (int)Math.Floor(position * FramesPerSecond + 1e-7) + 1, 1, Math.Max(1, _effects.StartBlackFrames)) : Math.Clamp(PaddedFrameCount - _effects.EndBlackFrames + (int)Math.Floor((position - Duration) * FramesPerSecond + 1e-7) + 1, 1, PaddedFrameCount);
	private double? _paddingPosition;
	/// <summary>Updates the output playhead while showing synthetic black padding frames.</summary>
	[JSInvokable]
	public Task ClipPaddingChanged(double position, bool playing)
	{
		_paddingPosition = position; _sourceIsPlaying = playing; _inClip = false;
		_sourceTime = ContentFrameTime(position < 0 ? 1 : _timeline is null ? RenderFrameCount : ClipFrameCount);
		return InvokeAsync(StateHasChanged);
	}
	private int VirtualInFrame => InFrame - _effects.StartBlackFrames;
	private int VirtualOutFrame => OutFrame + _effects.EndBlackFrames;
	private double PreviewOpacity
	{
		get
		{
			if (!_inClip) { return 0; }
			var frame = Math.Clamp((int)Math.Floor(_playhead * FramesPerSecond + 1e-7), 0, RenderFrameCount - 1);
			var fadeIn = _effects.FadeInFrames == 0 ? 1 : Math.Min(1, frame / (double)_effects.FadeInFrames);
			var fadeOut = _effects.FadeOutFrames == 0 ? 1 : Math.Min(1, (RenderFrameCount - 1 - frame) / (double)_effects.FadeOutFrames);
			return Math.Max(0, Math.Min(fadeIn, fadeOut));
		}
	}
	private async Task EffectsChangedAsync()
	{
		_effects.StartBlackFrames = Math.Clamp(_effects.StartBlackFrames, 0, 1800);
		_effects.EndBlackFrames = Math.Clamp(_effects.EndBlackFrames, 0, 1800);
		_effects.FadeInFrames = Math.Clamp(_effects.FadeInFrames, 0, 1800);
		_effects.FadeOutFrames = Math.Clamp(_effects.FadeOutFrames, 0, 1800);
		_effects.Validate();
		await InvokeBrowserAsync("setClipEffects", _effects, FramesPerSecond).ConfigureAwait(true);
	}
}
