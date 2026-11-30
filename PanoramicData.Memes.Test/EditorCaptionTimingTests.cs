using System.Text.Json;
using AwesomeAssertions;
using Bunit;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Theory]
	[InlineData("seconds")]
	[InlineData("frames")]
	[InlineData("keyboard")]
	[InlineData("mark")]
	[InlineData("end")]
	[InlineData("drag")]
	public async Task ChangingClipBoundsPreservesCaptionVideoTimesAndSourceFrameNumbers(string operation)
	{
		using var context = Context(false, savedSession: CaptionTimingSession());
		var editor = context.Render<Editor>();
		editor.WaitForElement(".caption-select");
		if (operation != "seconds") { await LoadTimingFramesAsync(editor); }
		await ChangeTimingRangeAsync(editor, operation);
		if (operation == "seconds") { await LoadTimingFramesAsync(editor); }
		editor.WaitForAssertion(() => {
			var project = SavedProject(context);
			(Math.Abs(project.Start - 10) + Math.Abs(project.End - 20)).Should().BeGreaterThan(0.01);
			(project.Start + project.Captions[0].Start).Should().BeApproximately(12, 1e-9);
			(project.Start + project.Captions[0].End).Should().BeApproximately(14, 1e-9);
		});
		editor.Find("input[aria-label='Caption In frame number']").GetAttribute("value").Should().Be("301");
		editor.Find("input[aria-label='Caption Out frame number inclusive']").GetAttribute("value").Should().Be("350");
		editor.Find(".time-cell").TextContent.Should().Contain("00:00:12.000").And.Contain("00:00:14.000");
	}

	[Fact]
	public void TrimmingAndRestoringTheRangeRetainsWholeCaptionsButExportsOnlyTheirIntersection()
	{
		using var context = Context(false, savedSession: CaptionTimingSession());
		var editor = context.Render<Editor>();
		editor.WaitForElement(".caption-select");
		editor.Find("input[aria-label='Clip start seconds']").Change("13");
		editor.Find("input[aria-label='Clip end seconds']").Change("16");
		editor.Find(".generate-button").Click();
		editor.WaitForAssertion(() => context.JSInterop.Invocations["exportMedia"].Should().ContainSingle());
		var request = (MemeRequest)context.JSInterop.Invocations["exportMedia"].Single().Arguments[0]!;
		request.Captions.Should().ContainSingle();
		request.Captions[0].Start.Should().Be(0);
		request.Captions[0].End.Should().Be(1);
		editor.WaitForElement(".generate-button:not([disabled])");
		editor.Find("input[aria-label='Clip start seconds']").Change("15");
		editor.WaitForAssertion(() => SavedProject(context).Captions[0].Start.Should().Be(-3));
		var saved = SavedProject(context);
		saved.Validate();
		using var restoredContext = Context(false, savedSession: new SavedMemeSession(Guid.NewGuid(), JsonSerializer.Serialize(saved, ProjectJsonOptions)));
		var restored = restoredContext.Render<Editor>();
		restored.WaitForElement(".caption-select");
		restored.Find("input[aria-label='Clip start seconds']").Change("10");
		restored.WaitForAssertion(() => SavedProject(restoredContext).Captions[0].Start.Should().Be(2));
		SavedProject(restoredContext).Captions[0].End.Should().Be(4);
	}

	private static SavedMemeSession CaptionTimingSession()
	{
		var caption = new Caption { Text = "Anchored", Start = 2, End = 4 };
		var project = new MemeProject { SourceUrl = "https://www.youtube.com/watch?v=WboggjN_G-4", Video = new VideoInfo("WboggjN_G-4", "Video", 101, 480, 272, []), Start = 10, End = 20, Captions = [caption] };
		return new SavedMemeSession(Guid.NewGuid(), JsonSerializer.Serialize(project, ProjectJsonOptions));
	}

	private static Task LoadTimingFramesAsync(IRenderedComponent<Editor> editor) => editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 25, 0.04) { Frames = Enumerable.Range(0, 2525).Select(index => new SourceFrame(index / 25.0, (index + 1) / 25.0)).ToArray() }));


	private static Task DragTimingRangeAsync(IRenderedComponent<Editor> editor)
	{
		var range = editor.FindComponents<PanoramicData.Blazor.PDRange>().Single(component => Math.Abs(component.Instance.Range.Start - 251) < 0.01);
		return editor.InvokeAsync(() => range.Instance.RangeChanged.InvokeAsync(new PanoramicData.Blazor.Models.NumericRange(326, 400)));
	}

	private static async Task ChangeTimingRangeAsync(IRenderedComponent<Editor> editor, string operation)
	{
		switch (operation)
		{
			case "seconds": editor.Find("input[aria-label='Clip start seconds']").Change("13"); break;
			case "frames": editor.Find("input[aria-label='In frame number']").Change("326"); break;
			case "keyboard": await editor.InvokeAsync(() => editor.Instance.NudgeClipHandle(10)); break;
			case "mark": await editor.InvokeAsync(() => editor.Instance.MarkClipIn()); break;
			case "end": editor.Find("input[aria-label='Out frame number inclusive']").Change("400"); break;
			case "drag": await DragTimingRangeAsync(editor); break;
			default: throw new ArgumentException("Unknown range operation.", nameof(operation));
		}
	}
}
