using AwesomeAssertions;
using Bunit;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Fact]
	public async Task VideoStartGoesToTheClipStartFirstAndToTheVideoStartWhenAlreadyThere()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		await editor.InvokeAsync(() => editor.Instance.SourcePlayerReady());
		editor.Find("input[aria-label='Clip start seconds']").Change("10");
		await editor.InvokeAsync(() => editor.Instance.SeekTimeline("video", 20));
		editor.Find(".source-start").Click();
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(10.0);
		editor.Find(".source-start").Click();
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(0.0);
	}

	[Fact]
	public async Task PickingEitherClipBoundaryMovesThePlayheadToTheClipStart()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		var frames = Enumerable.Range(0, 2525).Select(index => new SourceFrame(index / 25.0, (index + 1) / 25.0)).ToArray();
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 25, 0.04) { Frames = frames }));
		editor.Find("input[aria-label='In frame number']").Change("26");
		await editor.InvokeAsync(() => editor.Instance.SeekTimeline("video", 100));
		editor.Find(".frame-fields label:not(.selected) button").Click();
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(1.0);
		await editor.InvokeAsync(() => editor.Instance.SeekTimeline("video", 100));
		await editor.InvokeAsync(() => editor.Instance.PickClipHandle("in"));
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(1.0);
		editor.Find("#clip-range").ClassList.Should().Contain("selected-in");
		await editor.InvokeAsync(() => editor.Instance.SeekTimeline("video", 100));
		var seeks = context.JSInterop.Invocations["seek"].Count;
		await editor.InvokeAsync(() => editor.Instance.SelectClipHandle("out"));
		context.JSInterop.Invocations["seek"].Count.Should().Be(seeks);
		await editor.InvokeAsync(() => editor.Instance.SourcePlayerReady());
		editor.Find(".source-start").Click();
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(1.0);
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(1.0004));
		editor.Find(".source-start").Click();
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(0.0);
	}
}
