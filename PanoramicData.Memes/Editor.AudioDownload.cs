using Microsoft.JSInterop;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private bool CanDownloadAudio => _video is not null && !_busy && !_awaitingLocalFile;

	private Task DownloadFullAudioAsync() => DownloadAudioAsync(null, ExportFileName.CreateAudioStem(SessionDisplayName));

	private Task DownloadRangeAudioAsync() => DownloadAudioAsync(new AudioRange(_range.Start, _range.End), ExportFileName.CreateAudioStem(SessionDisplayName, _range.Start, _range.End));

	private async Task DownloadAudioAsync(AudioRange? range, string stem)
	{
		if (_video is null || _module is null)
		{
			return;
		}
		await WorkAsync(range is null ? "Preparing the full original audio…" : "Preparing audio for the selected range…", async token =>
		{
			range?.Validate();
			if (!string.IsNullOrEmpty(_loadedUrl))
			{
				_ = YouTubeUrl.GetVideoId(_loadedUrl);
			}
			try
			{
				await _module.InvokeVoidAsync("downloadSourceAudio", token, _video, range, stem).ConfigureAwait(true);
				_message = "Your audio download has started.";
			}
			catch (JSException exception)
			{
				throw new InvalidOperationException(exception.Message, exception);
			}
		}).ConfigureAwait(true);
	}
}
