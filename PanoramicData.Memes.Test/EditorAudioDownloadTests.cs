using AwesomeAssertions;
using Bunit;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Fact]
	public void FullAudioDownloadSendsTheLoadedVideoWithNoRange()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find("#session-name").Input("Mordor edit");
		editor.Find(".source-column .download-audio-full").Click();
		editor.WaitForAssertion(() => context.JSInterop.Invocations["downloadSourceAudio"].Should().ContainSingle());
		var arguments = context.JSInterop.Invocations["downloadSourceAudio"].Single().Arguments;
		((VideoInfo)arguments[0]!).Id.Should().Be("WboggjN_G-4");
		arguments[1].Should().BeNull();
		arguments[2].Should().Be("Mordor edit audio");
	}

	[Fact]
	public void SelectedRangeAudioDownloadSendsTheSourceInAndOutPoints()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find("#session-name").Input("Mordor edit");
		editor.Find("input[aria-label='Clip start seconds']").Change("10");
		editor.Find("input[aria-label='Clip end seconds']").Change("15.5");
		editor.Find(".source-column .download-audio-range").Click();
		editor.WaitForAssertion(() => context.JSInterop.Invocations["downloadSourceAudio"].Should().ContainSingle());
		var arguments = context.JSInterop.Invocations["downloadSourceAudio"].Single().Arguments;
		arguments[1].Should().Be(new AudioRange(10, 15.5));
		arguments[2].Should().Be("Mordor edit audio 10-15.5s");
	}

	[Theory]
	[InlineData(-1, 2)]
	[InlineData(3, 3)]
	[InlineData(double.NaN, 2)]
	public void AudioRangesMustBeLongerThanZeroAndStartAtOrAfterZero(double start, double end) => new AudioRange(start, end).Invoking(range => range.Validate()).Should().Throw<ArgumentException>().WithMessage("Choose a clip longer than zero.");

	[Fact]
	public void AudioDownloadsAreUnavailableUntilAVideoIsLoaded()
	{
		using var context = Context(false);
		var editor = context.Render<Editor>();
		editor.WaitForElement(".source-input button:not([disabled])");
		editor.Find(".download-audio-full").HasAttribute("disabled").Should().BeTrue();
		editor.Find(".download-audio-range").HasAttribute("disabled").Should().BeTrue();
	}
}
