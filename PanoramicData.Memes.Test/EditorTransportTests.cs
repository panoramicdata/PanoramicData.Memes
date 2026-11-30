using Bunit;
using AwesomeAssertions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Fact]
	public async Task FrameTransportMovesOnlyThePlayheadAndHonoursVideoOrClipBounds()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		await editor.InvokeAsync(() => editor.Instance.SourcePlayerReady());
		editor.Find("input[aria-label='Clip start seconds']").Change("70");
		editor.Find("input[aria-label='Clip end seconds']").Change("80");
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 25, 0.04) { Frames = Enumerable.Range(0, 2525).Select(i => new SourceFrame(i / 25.0, (i + 1) / 25.0)).ToArray() }));
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(74));
		editor.Find(".source-forward").Click();
		((double)context.JSInterop.Invocations["seek"].Last().Arguments[0]!).Should().BeApproximately(74.04, 1e-8);
		editor.Find(".source-back-ten").Click();
		((double)context.JSInterop.Invocations["seek"].Last().Arguments[0]!).Should().BeApproximately(73.64, 1e-8);
		editor.Find(".output-end").Click();
		editor.Find(".output-forward").Click();
		((double)context.JSInterop.Invocations["seek"].Last().Arguments[0]!).Should().BeApproximately(79.96, 1e-8);
		editor.Find(".source-forward").Click();
		((double)context.JSInterop.Invocations["seek"].Last().Arguments[0]!).Should().BeApproximately(80, 1e-8);
		editor.Find("input[aria-label='In frame number']").GetAttribute("value").Should().Be("1751");
		editor.Find("input[aria-label='Out frame number inclusive']").GetAttribute("value").Should().Be("2000");
		editor.Find("select[aria-label='source playback mode']").Change("clip");
		editor.Find(".source-start").Click();
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(70.0);
		await editor.InvokeAsync(() => editor.Instance.TogglePlayback("output"));
		context.JSInterop.Invocations["playPreview"].Should().ContainSingle();
	}

	[Fact]
	public async Task CaptionListsAreCompleteAndIndicateEveryOverlappingCaptionAtThePlayhead()
	{
		const string transcript = """{"events":[{"tStartMs":0,"dDurationMs":4000,"segs":[{"utf8":"First"}]},{"tStartMs":2000,"dDurationMs":4000,"segs":[{"utf8":"Second"}]}]}""";
		using var context = Context(true, fixture: new SourceFixture(transcript));
		var editor = Load(context);
		editor.WaitForElement(".source-cue");
		editor.Find("input[aria-label='Clip end seconds']").Change("6");
		editor.FindAll("input[aria-label='Select source caption']")[0].Change(true);
		editor.FindAll("input[aria-label='Select source caption']")[1].Change(true);
		editor.Find(".source-copy-selected").Click();
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(3));
		editor.FindAll(".source-current").Should().HaveCount(2);
		editor.FindAll(".caption-playing").Should().HaveCount(2);
		editor.FindAll(".source-caption-list [data-current='true']").Should().ContainSingle();
		editor.FindAll(".caption-table [data-current='true']").Should().ContainSingle();
		editor.FindAll(".source-caption-row").Should().HaveCount(2);
		editor.FindAll(".caption-table tbody tr").Should().HaveCount(2);
		editor.FindAll(".transcript-pages,.captions-panel > .caption-pages").Should().BeEmpty();
	}
}
