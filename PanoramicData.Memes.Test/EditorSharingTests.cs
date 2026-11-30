using Bunit;
using System.Text.Json;
using AwesomeAssertions;
using Xunit;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Fact]
	public void SharedProjectOpensAsANewSessionAndPreservesExistingSessionAndGlobalDefaults()
	{
		var previous = new MemeProject { Name = "Existing work" };
		var shared = new MemeProject { Name = "Shared meme", SourceUrl = "https://www.youtube.com/watch?v=3TNpOD6bov8", Video = new VideoInfo("3TNpOD6bov8", "Shared video", 200, 640, 360, []), Start = 70, End = 80, CaptionDurationSeconds = 6, Effects = new ClipEffects { StartBlackFrames = 4 }, Captions = [new Caption { Text = "Ben and Jerrys", Start = 1, End = 3, Position = CaptionPosition.Custom, XPercent = 20 }] };
		var oldId = Guid.NewGuid();
		using var context = Context(false, savedSession: new SavedMemeSession(oldId, JsonSerializer.Serialize(previous, ProjectJsonOptions)), fixture: new SourceFixture(SharedProject: JsonSerializer.Serialize(shared, ProjectJsonOptions)));
		var editor = context.Render<Editor>();
		editor.WaitForAssertion(() => editor.Find(".video-title").TextContent.Should().Be("Shared video"));
		editor.WaitForAssertion(() => {
			var writes = context.JSInterop.Invocations["saveSession"];
			writes.Should().Contain(write => (Guid)write.Arguments[0]! == oldId);
			writes.Last().Arguments[0].Should().NotBe(oldId);
			SavedProject(context).Captions.Single().XPercent.Should().Be(20);
			SavedProject(context).Effects.StartBlackFrames.Should().Be(4);
		});
		context.JSInterop.Invocations["saveProjectDefaults"].Should().BeEmpty();
		context.JSInterop.Invocations["clearProjectLink"].Should().BeEmpty();
		context.JSInterop.Invocations["scheduleProjectLink"].Should().NotBeEmpty();
	}
	[Fact]
	public void SharingIncludesTheCurrentProjectWithoutMediaAndCopiesTheResultingLink()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".share-project:not([disabled])").Click();
		editor.WaitForAssertion(() => editor.Find("#project-share-link").TextContent.Should().Contain("project=gz1."));
		var json = (string)context.JSInterop.Invocations["createProjectLink"].Single().Arguments[0]!;
		var project = JsonSerializer.Deserialize<MemeProject>(json, ProjectJsonOptions)!;
		project.SourceUrl.Should().Contain("WboggjN_G-4");
		project.Effects.StartBlackFrames.Should().Be(2);
		context.JSInterop.Invocations["copyProjectLink"].Should().ContainSingle();
	}
	[Fact]
	public async Task PerCaptionCustomLayoutDoesNotChangeOtherCaptionsAndSurvivesCloning()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(1));
		editor.Find(".caption-actions button").Click();
		editor.Find(".caption-actions button").Click();
		editor.Find(".caption-table tr:last-child .caption-position-select").Change("Custom");
		editor.Find(".caption-edit:not(.appearance-edit) input[aria-label='Caption X percent']").Change("25");
		editor.Find(".caption-edit:not(.appearance-edit) input[aria-label='Caption maximum width percent']").Change("60");
		editor.Find(".caption-edit:not(.appearance-edit) select[aria-label='Caption custom anchor']").Change("MiddleRight");
		editor.WaitForAssertion(() => {
			var captions = SavedProject(context).Captions;
			captions[0].Position.Should().Be(CaptionPosition.Bottom);
			captions[1].Position.Should().Be(CaptionPosition.Custom);
			captions[1].XPercent.Should().Be(25);
			captions[1].MaxWidthPercent.Should().Be(60);
		});
		editor.FindAll(".clone-caption")[1].Click();
		editor.WaitForAssertion(() => SavedProject(context).Captions.Should().HaveCount(3));
		var clone = SavedProject(context).Captions.Last();
		clone.CustomAnchor.Should().Be(CaptionPosition.MiddleRight);
		clone.XPercent.Should().Be(25);
		clone.MaxWidthPercent.Should().Be(60);
	}
	[Fact]
	public async Task PaddingFramesHaveVirtualNumbersAndStepWithoutChangingTheSourceClip()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 25, 0.04) { Frames = Enumerable.Range(0, 2525).Select(index => new SourceFrame(index / 25.0, (index + 1) / 25.0)).ToArray() }));
		editor.FindAll(".virtual-frames").Should().BeEmpty();
		editor.Find("#output-scrubber").Input("1");
		editor.Find(".output-stage").ClassList.Should().Contain("outside-clip");
		editor.Find(".output-timeline").TextContent.Should().Contain("frame 1 /");
		editor.Find(".output-forward").Click();
		editor.WaitForAssertion(() => editor.Find(".output-timeline").TextContent.Should().Contain("frame 2 /"));
		var project = SavedProject(context);
		project.Start.Should().Be(0);
		project.End.Should().Be(5);
		project.Effects.FadeInFrames.Should().Be(2);
		project.Effects.FadeOutFrames.Should().Be(2);
		project.Effects.StartBlackFrames.Should().Be(2);
		project.Effects.EndBlackFrames.Should().Be(2);
	}
	[Fact]
	public void InvalidSharedProjectLeavesTheExistingProjectIntact()
	{
		var previous = new MemeProject { Name = "Keep my work" };
		using var context = Context(false, savedSession: new SavedMemeSession(Guid.NewGuid(), JsonSerializer.Serialize(previous, ProjectJsonOptions)), fixture: new SourceFixture(SharedProject: """{"schemaVersion":999}"""));
		var editor = context.Render<Editor>();
		editor.WaitForAssertion(() => editor.Find(".notice.error").TextContent.Should().Contain("Could not open shared project"));
		editor.Find("#session-name").GetAttribute("value").Should().Be("Keep my work");
		context.JSInterop.Invocations["clearProjectLink"].Should().BeEmpty();
	}
}
