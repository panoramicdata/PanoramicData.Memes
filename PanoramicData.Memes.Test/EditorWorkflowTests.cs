using System.Text.Json;
using AwesomeAssertions;
using Bunit;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Fact]
	public async Task TimelineSeekingUsesActualFramesWithoutChangingClipOrCaptionBoundaries()
	{
		using var context = Context(false, fixture: new SourceFixture(CurrentFrame: new SourceFrame(74, 74.04)));
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find("input[aria-label='Clip start seconds']").Change("70");
		editor.Find("input[aria-label='Clip end seconds']").Change("80");
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 25, 0.04) { Frames = Enumerable.Range(0, 2525).Select(index => new SourceFrame(index / 25.0, (index + 1) / 25.0)).ToArray() }));
		editor.Find(".caption-actions button").Click();
		await editor.InvokeAsync(() => editor.Instance.SeekTimeline("video", 1000));
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(39.96);
		editor.Find(".output-stage").ClassList.Should().Contain("outside-clip");
		await editor.InvokeAsync(() => editor.Instance.SeekTimeline("caption", 1765));
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(70.56);
		var project = SavedProject(context);
		project.Start.Should().Be(70);
		project.End.Should().Be(80);
		project.Captions.Single().Start.Should().Be(4);
		project.Captions.Single().End.Should().Be(8);
	}
	[Fact]
	public void CaptionFormPrecedesTheListAndItsTimelineAndMarksMatchTheOutputTransport()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find(".caption-actions button").Click();
		editor.FindAll(".captions-panel .caption-timeline").Should().BeEmpty();
		editor.FindAll(".output-half .caption-timeline").Should().ContainSingle();
		editor.FindAll(".video-transport select").Should().BeEmpty();
		editor.FindAll(".source-half .boundary-controls .mark-in").Should().ContainSingle();
		editor.FindAll(".source-half .boundary-controls .mark-out").Should().ContainSingle();
		editor.FindAll(".output-half .boundary-controls .caption-mark-in").Should().ContainSingle();
		editor.FindAll(".output-half .boundary-controls .caption-mark-out").Should().ContainSingle();
		var panel = editor.Find(".captions-panel").InnerHtml;
		panel.IndexOf("id=\"caption-text\"", StringComparison.Ordinal).Should().BeLessThan(panel.IndexOf("caption-table-wrap", StringComparison.Ordinal));
	}
	[Fact]
	public async Task CaptionEditsQueueTheCurrentLinkAndLinkCallbacksDoNotCauseAnUpdateLoop()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find(".caption-actions button").Click();
		editor.Find("#caption-text").Input("Updated for the URL");
		editor.WaitForAssertion(() => {
			var call = context.JSInterop.Invocations["scheduleProjectLink"].Last();
			var project = JsonSerializer.Deserialize<MemeProject>((string)call.Arguments[0]!, ProjectJsonOptions)!;
			project.Captions.Single().Text.Should().Be("Updated for the URL");
		});
		var count = context.JSInterop.Invocations["scheduleProjectLink"].Count;
		await editor.InvokeAsync(() => editor.Instance.ProjectLinkUpdated("https://memes.panoramicdata.com/?project=latest"));
		context.JSInterop.Invocations["scheduleProjectLink"].Count.Should().Be(count);
	}
	[Fact]
	public void ReloadingAnOwnedLiveLinkRestoresItsSessionWithoutCreatingAnotherCopy()
	{
		var id = Guid.NewGuid();
		var project = new MemeProject { Name = "Owned tab", SourceUrl = "https://www.youtube.com/watch?v=WboggjN_G-4", Video = new VideoInfo("WboggjN_G-4", "Owned video", 101, 480, 272, []) };
		using var context = Context(false, savedSession: new SavedMemeSession(Guid.NewGuid(), JsonSerializer.Serialize(new MemeProject { Name = "Another tab" }, ProjectJsonOptions)), fixture: new SourceFixture(LinkedSession: new SavedMemeSession(id, JsonSerializer.Serialize(project, ProjectJsonOptions))));
		var editor = context.Render<Editor>();
		editor.WaitForAssertion(() => editor.Find(".video-title").TextContent.Should().Be("Owned video"));
		editor.WaitForAssertion(() => context.JSInterop.Invocations["scheduleProjectLink"].Last().Arguments[1].Should().Be(id));
		context.JSInterop.Invocations["readSharedProject"].Should().BeEmpty();
	}
}
