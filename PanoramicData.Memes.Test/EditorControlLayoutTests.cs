using System.Text.Json;
using AwesomeAssertions;
using Bunit;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Fact]
	public void SelectAllSourceCaptionsUsesTheWholeClipDespiteASearchFilter()
	{
		const string transcript = """{"events":[{"tStartMs":0,"dDurationMs":2000,"segs":[{"utf8":"Before"}]},{"tStartMs":9000,"dDurationMs":3000,"segs":[{"utf8":"Overlap In"}]},{"tStartMs":15000,"dDurationMs":1000,"segs":[{"utf8":"Middle"}]},{"tStartMs":19000,"dDurationMs":3000,"segs":[{"utf8":"Overlap Out"}]},{"tStartMs":20000,"dDurationMs":3000,"segs":[{"utf8":"After"}]}]}""";
		using var context = Context(true, fixture: new SourceFixture(Transcript: transcript));
		var editor = Load(context);
		editor.WaitForElement(".source-copy");
		editor.Find("input[aria-label='Clip start seconds']").Change("10");
		editor.Find("input[aria-label='Clip end seconds']").Change("20");
		editor.Find("#source-caption-search").Input("Middle");
		editor.Find(".source-select-all").Click();
		editor.Find(".source-copy-selected").Click();
		editor.WaitForAssertion(() => SavedProject(context).Captions.Should().HaveCount(3));
		var captions = SavedProject(context).Captions;
		captions.Select(caption => caption.Text).Should().BeEquivalentTo("Overlap In", "Middle", "Overlap Out");
		captions[0].Start.Should().Be(0);
		captions[2].End.Should().Be(13);
		SavedProject(context).Start.Should().Be(9);
		SavedProject(context).End.Should().Be(22);
	}
	[Fact]
	public async Task CustomCaptionHasExactlyThreeHandlesAndPositionEditingIsInItsRow()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find(".caption-actions button").Click();
		await editor.InvokeAsync(() => editor.Instance.OutputPreviewReady());
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(1));
		editor.FindAll(".caption-drag-handle").Should().BeEmpty();
		editor.FindAll(".caption-edit:not(.appearance-edit) .caption-placement").Should().BeEmpty();
		editor.Find(".caption-position-select").Change("Custom");
		editor.FindAll(".caption-drag-handle").Should().HaveCount(3);
		var id = SavedProject(context).Captions.Single().Id;
		await editor.InvokeAsync(() => editor.Instance.UpdateCaptionPlacement(id, 25, 40, 60));
		editor.WaitForAssertion(() => SavedProject(context).Captions.Single().MaxWidthPercent.Should().Be(60));
		SavedProject(context).Captions.Single().XPercent.Should().Be(25);
		editor.Find(".caption-position-select").Change("Top");
		editor.FindAll(".caption-drag-handle").Should().BeEmpty();
		editor.FindAll(".caption-edit:not(.appearance-edit) .caption-placement").Should().BeEmpty();
		editor.FindAll(".source-tools,.output-tools,.playback-mode-status").Should().BeEmpty();
		editor.Find(".output-half .black-in #start-black-frames").Should().NotBeNull();
		editor.Find(".output-half .black-out #end-black-frames").Should().NotBeNull();
	}
	[Fact]
	public void LongProjectSurvivesJsonRoundTripAndRequestValidation()
	{
		var project = new MemeProject { Video = new VideoInfo("local", "Long video", 7200, 640, 360, []), Start = 100, End = 3700, CaptionDurationSeconds = 60 };
		project.Validate();
		var restored = JsonSerializer.Deserialize<MemeProject>(JsonSerializer.Serialize(project))!;
		restored.Validate();
		new MemeRequest { Start = restored.Start, End = restored.End }.Validate();
		restored.End.Should().Be(3700);
	}
}
