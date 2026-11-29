using AwesomeAssertions;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using PanoramicData.Blazor.Extensions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed class EditorComponentTests
{
	[Fact]
	public async Task SourceTransportRepeatSettingsAndNamedProjectSavesAreIndependent()
	{
		using var context = Context(false, fixture: new SourceFixture(Sessions: [new MemeSessionSummary(Guid.NewGuid(), "Previous edit", DateTimeOffset.UtcNow)]));
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find(".workspace-modes button").TextContent.Should().Be("Projects");
		editor.Find("input[aria-label='Clip start seconds']").Change("10");
		editor.Find(".source-video-start").Click();
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(0.0);
		editor.Find(".source-clip-start").Click();
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(10.0);
		editor.Find(".playback button").Click();
		context.JSInterop.Invocations["preview"].Last().Arguments[2].Should().Be(false);
		editor.Find("#preview-loop").Change(true);
		editor.Find(".playback button").Click();
		context.JSInterop.Invocations["preview"].Last().Arguments[2].Should().Be(true);
		editor.Find("#export-loop").HasAttribute("checked").Should().BeTrue();
		editor.Find("#export-loop").Change(false);
		editor.Find("#output-interpolation").Change("Motion");
		editor.Find(".workspace-modes .mode-projects").Click();
		editor.WaitForElement(".projects-workspace .session-history");
		editor.Find(".session-row").TextContent.Should().Contain("Previous edit");
		editor.Find("#session-name").Input("Mordor edit");
		editor.Find(".save-session").Click();
		editor.WaitForAssertion(() => {
			var save = context.JSInterop.Invocations["saveSession"].Last();
			save.Arguments[1].Should().Be("Mordor edit");
			var project = JsonSerializer.Deserialize<MemeProject>((string)save.Arguments[2]!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
			project.Name.Should().Be("Mordor edit");
			project.Interpolation.Should().Be(FrameInterpolation.Motion);
			project.Loop.Should().BeFalse();
			project.PreviewLoop.Should().BeTrue();
		});
		await editor.InvokeAsync(() => editor.Instance.PlaybackStateChanged(11, true));
		editor.Find(".source-play-toggle").TextContent.Should().Be("Pause");
	}

	[Fact]
	public async Task PresetComparisonUsesTheCurrentFrameAndCanApplyItsSettings()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 25, 0.04)));
		editor.Find(".mark-in").Click();
		editor.Find(".mark-out").Click();
		editor.Find(".caption-actions button").Click();
		await editor.InvokeAsync(() => editor.Instance.OutputPreviewReady());
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(12.04));
		editor.Find(".render-preset-frames").Click();
		editor.WaitForElement(".apply-preset");
		var requests = (PresetRender[])context.JSInterop.Invocations["renderPresetSamples"].Single().Arguments[0]!;
		requests.Should().HaveCount(4);
		requests.Should().AllSatisfy(preset => { preset.Request.Start.Should().BeApproximately(12.04, 1e-9); preset.Request.End.Should().BeApproximately(12.08, 1e-9); preset.Request.Loop.Should().BeFalse(); });
		requests[0].Subtitles.Should().Contain("YOUR CAPTION HERE");
		await WriteExportFixturesAsync(editor);
		editor.FindAll(".preset-card").Single(card => card.QuerySelector("h3")!.TextContent == "Balanced").QuerySelector(".apply-preset")!.Click();
		editor.Find("#output-interpolation").GetAttribute("value").Should().Be("Blend");
	}

	private static async Task WriteExportFixturesAsync(IRenderedComponent<Editor> editor)
	{
		var output = Environment.GetEnvironmentVariable("MEMES_RENDER_FIXTURES");
		if (string.IsNullOrEmpty(output)) { return; }
		editor.Find(".workspace-modes .mode-export").Click();
		editor.Find(".export-settings").Click();
		editor.Find(".generate-button").Click();
		editor.WaitForElement(".download-link");
		foreach (var size in new[] { (1920, 1080), (1366, 768), (390, 844), (320, 568), (740, 360) })
		{
			await editor.InvokeAsync(() => editor.Instance.WorkspaceSizeChanged(size.Item2, size.Item1));
			foreach (var view in new[] { "settings", "compare", "result" })
			{
				editor.Find(".workspace-modes .mode-export").Click();
				editor.Find(".export-" + view).Click();
				await File.WriteAllTextAsync(Path.Combine(output, size.Item1 + "-export-" + view + ".html"), editor.Markup);
			}
		}
		editor.Find(".export-compare").Click();
	}

	[Fact]
	public async Task TranscriptFollowsThePlayheadAndSupportsClipScopeWithoutRestrictingGlobalSearch()
	{
		var transcript = JsonSerializer.Serialize(new { events = Enumerable.Range(0, 50).Select(index => new { tStartMs = index * 2000, dDurationMs = 1500, segs = new[] { new { utf8 = "Cue number " + index } } }) });
		using var context = Context(true, fixture: new SourceFixture(transcript));
		var editor = Load(context);
		editor.WaitForElement(".source-cue");
		await editor.InvokeAsync(() => editor.Instance.WorkspaceSizeChanged(1080, 1920));
		editor.Find("input[aria-label='Clip start seconds']").Change("74");
		editor.Find("input[aria-label='Clip end seconds']").Change("76");
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(74.2));
		editor.Find(".source-current").TextContent.Should().Contain("Cue number 37");
		editor.FindAll(".source-cue").Should().NotContain(element => element.TextContent.EndsWith("Cue number 0", StringComparison.Ordinal));
		editor.Find("#source-caption-view").Change("clip");
		editor.FindAll(".source-caption-row").Should().ContainSingle();
		editor.Find(".source-caption-row").TextContent.Should().Contain("Cue number 37");
		editor.Find("#source-caption-search").Input("Cue number 1");
		editor.Find(".source-cue").TextContent.Should().Contain("Cue number 1");
		editor.Find("input[aria-label='Select source caption']").Change(true);
		editor.Find("#source-caption-search").Input("");
		editor.Find(".source-caption-row").TextContent.Should().Contain("Cue number 37");
		editor.Find(".transcript-actions").TextContent.Should().Contain("1 selected");
		editor.Find("#source-caption-view").Change("follow");
		editor.Find(".transcript-pages button:last-child").Click();
		editor.Find("#source-caption-view").GetAttribute("value").Should().Be("all");
		var browsed = editor.Find(".source-cue").TextContent;
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(4.2));
		editor.Find(".source-cue").TextContent.Should().Be(browsed);
		editor.Find("#source-caption-view").Change("follow");
		editor.Find(".source-current").TextContent.Should().Contain("Cue number 2");
	}

	[Fact]
	public void LongVideoTranscriptSearchCanMarkTwoCuesAndCopyEditableTimedCaptions()
	{
		const string json = """{"events":[{"tStartMs":1200000,"dDurationMs":1000,"segs":[{"utf8":"One does not"}]},{"tStartMs":1201000,"dDurationMs":2000,"segs":[{"utf8":"simply walk into Mordor"}]}]}""";
		using var context = Context(true, fixture: new SourceFixture(json, 3600));
		var editor = Load(context);
		editor.WaitForElement(".source-cue");
		editor.FindAll(".caption-table tbody tr").Should().BeEmpty();
		editor.Find("#source-caption-search").Input("one DOES not");
		editor.FindAll(".source-caption-row").Should().ContainSingle();
		editor.Find(".source-cue").Click();
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(1200.0);
		editor.Find("input[aria-label='Select source caption']").Change(true);
		editor.Find("#source-caption-search").Input("Mordor");
		editor.Find("input[aria-label='Select source caption']").Change(true);
		editor.Find(".source-set-in").Click();
		editor.Find(".source-set-out").Click();
		editor.Find("input[aria-label='Clip start seconds']").GetAttribute("value").Should().Be("1200");
		editor.Find("input[aria-label='Clip end seconds']").GetAttribute("value").Should().Be("1203");
		editor.Find(".source-copy-selected").Click();
		editor.WaitForAssertion(() => editor.FindAll(".caption-table tbody tr").Should().HaveCount(2));
		editor.Find("#caption-text").Input("simply walk into Ben and Jerrys");
		editor.Find(".source-cue").TextContent.Should().Contain("Mordor");
		editor.WaitForAssertion(() => {
			var project = JsonSerializer.Deserialize<MemeProject>((string)context.JSInterop.Invocations["saveSession"].Last().Arguments[2]!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
			project.Captions[0].Start.Should().Be(0);
			project.Captions[0].End.Should().Be(1);
			project.Captions[1].Start.Should().Be(1);
			project.Captions[1].End.Should().Be(3);
			project.Captions[1].Text.Should().Contain("Ben and Jerrys");
		});
	}

	[Fact]
	public async Task CaptionBoundariesAndOutputScrubbingUseClipRelativeVariableDurationFrames()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find("input[aria-label='Clip start seconds']").Change("1");
		editor.Find("input[aria-label='Clip end seconds']").Change("1.3");
		SourceFrame[] frames = [new(0, 0.4), new(0.4, 1), new(1, 1.04), new(1.04, 1.12), new(1.12, 1.3), new(1.3, 1.4)];
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 1.4, 25, 0.04) { Frames = frames }));
		editor.Find(".source-half #clip-range").Should().NotBeNull();
		editor.Find(".source-half .timeline-heading").TextContent.Should().Contain("VIDEO FRAMES");
		editor.Find("#output-scrubber").Input("3");
		editor.WaitForAssertion(() => {
			context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(1.12);
			editor.Find(".output-timeline").TextContent.Should().Contain("00:00:00.120").And.Contain("frame 3 / 3");
		});
		editor.Find(".caption-actions button").Click();
		editor.Find("input[aria-label='Caption In frame number']").Change("2");
		editor.Find("input[aria-label='Caption Out frame number inclusive']").Change("2");
		editor.Find("#caption-range").ClassList.Should().Contain("selected-out");
		editor.Find(".caption-timeline .frame-fields").TextContent.Should().Contain("00:00:00.040");
		await editor.InvokeAsync(() => editor.Instance.NudgeCaptionHandle(10));
		await editor.InvokeAsync(() => editor.Instance.SelectCaptionHandle("in"));
		await editor.InvokeAsync(() => editor.Instance.NudgeCaptionHandle(10));
		editor.Find("#caption-range").ClassList.Should().Contain("selected-in");
		editor.Find("input[aria-label='Caption In frame number']").GetAttribute("value").Should().Be("3");
		editor.Find("input[aria-label='Caption Out frame number inclusive']").GetAttribute("value").Should().Be("3");
		editor.WaitForAssertion(() => {
			var project = JsonSerializer.Deserialize<MemeProject>((string)context.JSInterop.Invocations["saveSession"].Last().Arguments[2]!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
			project.Start.Should().Be(1);
			project.End.Should().Be(1.3);
			project.Captions.Single().Start.Should().BeApproximately(0.12, 1e-9);
			project.Captions.Single().End.Should().BeApproximately(0.3, 1e-9);
		});
		await editor.InvokeAsync(() => editor.Instance.SelectCaptionHandle("out"));
		await editor.InvokeAsync(() => editor.Instance.NudgeCaptionHandle(-10));
		editor.Find("input[aria-label='Caption In frame number']").GetAttribute("value").Should().Be("1");
		editor.Find("input[aria-label='Caption Out frame number inclusive']").GetAttribute("value").Should().Be("1");
		await editor.InvokeAsync(() => editor.Instance.MarkCaptionOut());
		editor.Find("#caption-range").ClassList.Should().Contain("selected-out");
		editor.Find("input[aria-label='Caption Out frame number inclusive']").GetAttribute("value").Should().Be("3");
		await editor.InvokeAsync(() => editor.Instance.MarkCaptionIn());
		editor.Find("#caption-range").ClassList.Should().Contain("selected-in");
		editor.Find("input[aria-label='Caption In frame number']").GetAttribute("value").Should().Be("3");
	}

	[Fact]
	public async Task ViewportPaginationKeepsTheEditedCaptionVisible()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		for (var index = 0; index < 6; index++) { editor.Find(".caption-actions button").Click(); }
		await editor.InvokeAsync(() => editor.Instance.WorkspaceSizeChanged(568, 320));
		editor.FindAll(".caption-table tbody tr").Should().ContainSingle();
		editor.Find(".caption-table tbody tr").ClassList.Should().Contain("active");
	}

	[Fact]
	public async Task FrameRangeUsesInclusiveNumbersAndKeepsTheChangedHandleSelected()
	{
		using var context = Context(true, fixture: new SourceFixture(JsonSerializer.Serialize(new { events = Enumerable.Range(0, 50).Select(index => new { tStartMs = index * 2000, dDurationMs = 1500, segs = new[] { new { utf8 = "Find this source caption " + index } } }) })));
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		var frames = Enumerable.Range(0, 2525).Select(index => new SourceFrame(index / 25.0, (index + 1) / 25.0)).ToArray();
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 25, 0.04) { Frames = frames }));
		await editor.InvokeAsync(() => editor.Instance.SelectClipHandle("out"));
		await editor.InvokeAsync(() => editor.Instance.NudgeClipHandle(1));
		editor.Find("#clip-range").ClassList.Should().Contain("selected-out");
		editor.Find("input[aria-label='Out frame number inclusive']").GetAttribute("value").Should().Be("126");
		editor.Find(".frame-fields").TextContent.Should().Contain("00:00:05.000");
		editor.Find("#clip-range .handle.start").PointerDown(new Microsoft.AspNetCore.Components.Web.PointerEventArgs { PointerId = 1, OffsetX = 0 });
		editor.Find("#clip-range .handle.start").PointerMove(new Microsoft.AspNetCore.Components.Web.PointerEventArgs { PointerId = 1, OffsetX = 5 });
		editor.Find("#clip-range .handle.start").PointerUp();
		editor.Find("#clip-range").ClassList.Should().Contain("selected-in");
		editor.Find("#clip-range .handle.end").PointerDown(new Microsoft.AspNetCore.Components.Web.PointerEventArgs { PointerId = 2, OffsetX = 0 });
		editor.Find("#clip-range .handle.end").PointerMove(new Microsoft.AspNetCore.Components.Web.PointerEventArgs { PointerId = 2, OffsetX = -5 });
		editor.Find("#clip-range .handle.end").PointerUp();
		editor.Find("#clip-range").ClassList.Should().Contain("selected-out");
		editor.Find(".mark-in").Click();
		editor.Find("#clip-range").ClassList.Should().Contain("selected-in");
		editor.Find(".mark-out").Click();
		editor.Find("#clip-range").ClassList.Should().Contain("selected-out");
		editor.Find("input[aria-label='In frame number']").GetAttribute("value").Should().Be("302");
		editor.Find("input[aria-label='Out frame number inclusive']").GetAttribute("value").Should().Be("302");
		editor.Find(".frame-fields").TextContent.Should().Contain("00:00:12.040");
		await WriteWorkspaceFixturesAsync(editor);
	}

	private static async Task WriteWorkspaceFixturesAsync(IRenderedComponent<Editor> editor)
	{
		var output = Environment.GetEnvironmentVariable("MEMES_RENDER_FIXTURES");
		if (string.IsNullOrEmpty(output)) { return; }
		Directory.CreateDirectory(output);
		for (var index = 0; index < 6; index++) { editor.Find(".caption-actions button").Click(); }
		await editor.InvokeAsync(() => editor.Instance.OutputPreviewReady());
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(12.04));
		foreach (var size in new[] { (1920, 1080), (1366, 768), (390, 844), (320, 568), (740, 360) })
		{
			await editor.InvokeAsync(() => editor.Instance.WorkspaceSizeChanged(size.Item2, size.Item1));
			while (!editor.Find(".caption-pages button").HasAttribute("disabled")) { editor.Find(".caption-pages button").Click(); }
			foreach (var mode in new[] { "projects", "source", "transcript", "output", "clip", "captions", "style", "export", "help" })
			{
			editor.Find(".workspace-modes .mode-" + mode).Click();
			await File.WriteAllTextAsync(Path.Combine(output, size.Item1 + "-" + mode + ".html"), editor.Markup);
			}
		}
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task YouTubePlayerLoadsAfterTheSelectedOrRestoredEditorHasRendered(bool restore)
	{
		IRenderedComponent<Editor>? editor = null;
		string? headingAtLoad = null;
		var emptyAtLoad = true;
		using var context = Context(false, onPlayerLoad: () => {
			headingAtLoad = editor!.Find(".source-stage").Closest(".source-half")!.QuerySelector("h3")!.TextContent;
			emptyAtLoad = editor!.FindAll(".empty-preview").Count > 0;
		});
		editor = context.Render<Editor>();
		editor.WaitForElement(".source-input button:not([disabled])");
		if (restore)
		{
			var project = new MemeProject { SourceUrl = "https://www.youtube.com/watch?v=WboggjN_G-4", Video = new VideoInfo("WboggjN_G-4", "Saved session", 101, 480, 272, []) };
			await editor.InvokeAsync(() => editor.Instance.ImportProject(JsonSerializer.Serialize(project, new JsonSerializerOptions(JsonSerializerDefaults.Web))));
		}
		else
		{
			editor.Find("#video-url").Input("https://www.youtube.com/watch?v=WboggjN_G-4");
			editor.Find(".source-input button").Click();
		}
		editor.WaitForAssertion(() => headingAtLoad.Should().Be("YouTube source"));
		emptyAtLoad.Should().BeFalse();
		await editor.InvokeAsync(() => editor.Instance.SourcePlayerFailed("YouTube embedding was blocked."));
		editor.Find(".source-player-error").TextContent.Should().Contain("YouTube embedding was blocked.");
		editor.Find(".retry-source").Click();
		editor.WaitForAssertion(() => context.JSInterop.Invocations["load"].Should().HaveCount(2));
		await editor.InvokeAsync(() => editor.Instance.SourcePlayerReady());
		editor.FindAll(".source-player-error").Should().BeEmpty();
	}

	[Fact]
	public async Task FrameMarkButtonsIncludeOneWholeFrameWithoutSeekingOrPausing()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 25, 0.04)));
		editor.Find(".mark-in").Click();
		editor.Find(".mark-out").Click();
		editor.WaitForAssertion(() => {
			editor.Find("input[aria-label='Clip start seconds']").GetAttribute("value").Should().Be("12.04");
			editor.Find("input[aria-label='Clip end seconds']").GetAttribute("value").Should().Be("12.08");
		});
		context.JSInterop.Invocations["markRange"].Should().HaveCount(2);
		context.JSInterop.Invocations["range"].Should().BeEmpty();
		context.JSInterop.Invocations["pauseSource"].Should().BeEmpty();
	}

	[Fact]
	public void CaptionEditsAreAutosavedAsPortableJson()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".generate-button:not([disabled])");
		editor.Find(".caption-actions button").Click();
		editor.Find("#caption-text").Input("Autosaved words");
		editor.WaitForAssertion(() => {
			var json = (string)context.JSInterop.Invocations["saveSession"].Last().Arguments[2]!;
			var project = JsonSerializer.Deserialize<MemeProject>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
			project.Captions.Should().ContainSingle(caption => caption.Text == "Autosaved words");
		});
	}

	[Fact]
	public void ThePreviousSessionRestoresAutomaticallyAfterReload()
	{
		var project = new MemeProject { SourceUrl = "https://www.youtube.com/watch?v=WboggjN_G-4", Video = new VideoInfo("WboggjN_G-4", "Saved session", 101, 480, 272, []), Start = 2, End = 12, Format = MemeOutputFormat.WebP, Captions = [new Caption { Text = "Saved words", End = 3 }] };
		var saved = new SavedMemeSession(Guid.NewGuid(), JsonSerializer.Serialize(project, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
		using var context = Context(false, savedSession: saved);
		var editor = context.Render<Editor>();
		editor.WaitForElement(".change-video");
		editor.Find(".video-title").TextContent.Should().Be("Saved session");
		editor.Find(".caption-select span").TextContent.Should().Be("SAVED WORDS");
		editor.Find("input[aria-label='Clip start seconds']").GetAttribute("value").Should().Be("2");
		editor.Find(".generate-button").TextContent.Should().Contain("WebP");
	}

	[Fact]
	public void ExportReceivesTheSizeTargetAndDisplaysTheActualResultSettings()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".generate-button:not([disabled])");
		editor.Find(".output-options input[min='0']").Input("0.3");
		editor.Find(".generate-button").Click();
		editor.WaitForElement(".download-link");
		var request = (MemeRequest)context.JSInterop.Invocations["exportMedia"].Single().Arguments[0]!;
		request.MaxSizeMegabytes.Should().Be(0.3);
		editor.Find(".result .help").TextContent.Should().Contain("0.28 MB").And.Contain("196px").And.Contain("7fps").And.Contain("target ≤ 0.3 MB");
	}

	[Fact]
	public async Task ClipRangeCanBeDraggedWhileTheOutputPreviewIsStillPreparing()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement("#clip-range .pd-range:not(.disabled)");
		editor.Find(".preview-loading").TextContent.Should().Contain("Preparing output preview");
		editor.Find("#clip-range .handle.end").PointerDown(new Microsoft.AspNetCore.Components.Web.PointerEventArgs { PointerId = 1, OffsetX = 0 });
		editor.Find("#clip-range .handle.end").PointerMove(new Microsoft.AspNetCore.Components.Web.PointerEventArgs { PointerId = 1, OffsetX = 40 });
		editor.Find("#clip-range .handle.end").PointerUp();
		editor.WaitForAssertion(() => editor.Find("input[aria-label='Clip end seconds']").GetAttribute("value").Should().NotBe("5"));
		await editor.InvokeAsync(() => editor.Instance.OutputPreviewFailed("Preview download failed."));
		editor.Find("input[aria-label='Clip start seconds']").HasAttribute("disabled").Should().BeFalse();
		editor.Find("input[aria-label='Clip end seconds']").Change("25");
		editor.WaitForAssertion(() => editor.Find(".duration-badge").TextContent.Should().Contain("25.0s"));
	}

	[Fact]
	public void BulkAppearanceChangesOnlyCheckedCaptionsUntilApplyAllIsUsed()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".generate-button:not([disabled])");
		for (var index = 0; index < 3; index++)
		{
			editor.Find(".caption-actions button").Click();
		}
		editor.FindAll(".caption-actions button").Single(button => button.TextContent == "Clear selection").Click();
		editor.FindAll(".caption-checkbox")[0].Change(true);
		editor.FindAll(".caption-checkbox")[1].Change(true);
		editor.Find("#style-position").Change("Top");
		editor.Find("#style-font-size").Input("64");
		editor.Find("#style-all-caps").Change(false);
		editor.Find(".apply-selected").Click();
		var rows = editor.FindAll(".caption-table tbody tr");
		rows[0].TextContent.Should().Contain("64 px").And.Contain("Top").And.Contain("Your caption here");
		rows[1].TextContent.Should().Contain("64 px").And.Contain("Top");
		rows[2].TextContent.Should().Contain("48 px").And.Contain("Bottom").And.Contain("YOUR CAPTION HERE");
		editor.Find(".apply-all").Click();
		editor.FindAll(".position-badge").Should().OnlyContain(badge => badge.TextContent == "Top");
		editor.FindAll(".time-cell").Should().OnlyContain(cell => cell.TextContent.Contains("0.00") && cell.TextContent.Contains("5.00"));
	}

	[Fact]
	public void SavedDefaultsApplyToNewCaptionsAndAreReadInAnotherSession()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".generate-button:not([disabled])");
		editor.Find("#style-position").Change("Center");
		editor.Find("#style-font-size").Input("72");
		editor.Find(".save-defaults").Click();
		editor.WaitForAssertion(() => editor.Markup.Should().Contain("Defaults saved"));
		var saved = (string)context.JSInterop.Invocations["saveCaptionDefaults"].Single().Arguments[0]!;
		editor.Find(".caption-actions button").Click();
		editor.Find(".position-badge").TextContent.Should().Be("Center");
		editor.Find(".caption-select small").TextContent.Should().Contain("72 px");
		using var nextContext = Context(true, savedDefaults: saved);
		var nextEditor = Load(nextContext);
		nextEditor.WaitForElement(".source-copy").Click();
		nextEditor.WaitForAssertion(() => nextEditor.Find(".position-badge").TextContent.Should().Be("Center"));
		nextEditor.Find(".caption-select small").TextContent.Should().Contain("72 px");
	}

	[Fact]
	public async Task EditingHidesSetupAndOutputGoesBlackOutsideTheSelectedRange()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find(".source-setup").HasAttribute("hidden").Should().BeTrue();
		editor.FindAll(".preview-half").Should().HaveCount(2);
		editor.FindAll(".source-stage .caption-overlay").Should().BeEmpty();
		editor.Find(".caption-actions button").Click();
		await editor.InvokeAsync(() => editor.Instance.OutputPreviewReady());
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(2));
		editor.FindAll(".output-stage .preview-caption").Should().ContainSingle();
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(5));
		editor.FindAll(".output-stage.outside-clip").Should().ContainSingle();
		editor.FindAll(".output-stage .preview-caption").Should().BeEmpty();
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(1));
		editor.FindAll(".output-stage.outside-clip").Should().BeEmpty();
		editor.Find(".change-video").Click();
		editor.WaitForAssertion(() => editor.Find(".source-setup").HasAttribute("hidden").Should().BeFalse());
		editor.Find(".back-to-editor").Click();
		editor.Find(".source-setup").HasAttribute("hidden").Should().BeTrue();
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void InstallationCheckShowsWhetherOurCompanionResponded(bool installed)
	{
		using var context = Context(false, installed);
		var editor = context.Render<Editor>();
		editor.WaitForAssertion(() => editor.FindAll(".companion-ready").Should().HaveCount(installed ? 1 : 0));
		if (installed)
		{
			editor.FindAll(".companion-setup").Should().BeEmpty();
			editor.FindAll(".companion-check button").Should().BeEmpty();
			editor.Find(".companion-ready").GetAttribute("aria-label").Should().Be("YouTube Companion connected");
			return;
		}
		editor.WaitForAssertion(() => editor.Find(".companion-status").TextContent.Should().StartWith("Companion not detected."));
		editor.FindAll(".companion-setup ol li").Should().HaveCount(4);
		editor.Find(".companion-check button").Click();
		editor.WaitForAssertion(() => editor.Find(".companion-status").TextContent.Should().StartWith("Companion not detected."));
	}

	[Fact]
	public async Task BrowserErrorsShowTheMessageWithoutTheJavaScriptStack()
	{
		using var context = Context(false);
		var editor = context.Render<Editor>();
		await editor.InvokeAsync(() => editor.Instance.BrowserError("Companion not detected.\r\nError: Companion not detected.\n    at https://memes.panoramicdata.com/js/companion.js:56:5"));
		editor.Find(".notice.error").TextContent.Should().Be("Companion not detected.");
	}

	[Fact]
	public async Task LocalVideoEnablesEditingWithoutTheYouTubeCompanion()
	{
		using var context = Context(false);
		var editor = context.Render<Editor>();
		await editor.InvokeAsync(() => editor.Instance.LocalVideoLoaded(new VideoInfo("local-source", "Local video", 12, 1920, 1080, [])));
		editor.Find(".generate-button").HasAttribute("disabled").Should().BeFalse();
		editor.Find(".video-title").TextContent.Should().Be("Local video");
		editor.Find(".caption-actions button").Click();
		editor.FindAll(".caption-table tbody tr").Should().ContainSingle();
	}

	[Fact]
	public void EmptyEditorExplainsTheWorkflowAndDisablesExport()
	{
		using var context = Context(false);
		var editor = context.Render<Editor>();
		editor.Find("h1").TextContent.Should().Be("Video meme editor");
		editor.Find(".generate-button").HasAttribute("disabled").Should().BeTrue();
		editor.Find(".empty-captions").TextContent.Should().Contain("Add a caption");
	}

	[Fact]
	public void VideoWithoutCaptionsAllowsManualCaptionsAndTheirRemoval()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForAssertion(() => editor.Markup.Should().Contain("No source captions are available"));
		editor.Find(".caption-actions button").Click();
		editor.FindAll(".caption-table tbody tr").Should().ContainSingle();
		editor.Find("#caption-text").Input("A new caption");
		editor.Find(".caption-select span").TextContent.Should().Be("A NEW CAPTION");
		editor.Find(".icon-button").Click();
		editor.FindAll(".caption-table tbody tr").Should().BeEmpty();
	}

	[Fact]
	public void CaptionedVideoOffersCopyAndEditableClipRelativeTimes()
	{
		using var context = Context(true);
		var editor = Load(context);
		editor.WaitForElement(".source-copy").Click();
		editor.WaitForAssertion(() => editor.FindAll(".caption-table tbody tr").Should().ContainSingle());
		editor.Find(".caption-select span").TextContent.Should().Be("IMPORTED WORDS");
		editor.Find(".time-cell").TextContent.Should().Contain("0.00").And.Contain("2.00");
	}

	[Fact]
	public void ManualClipEndClampsTheRangeToThirtySeconds()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".generate-button:not([disabled])");
		editor.Find("input[aria-label='Clip end seconds']").Change("40");
		editor.WaitForAssertion(() => editor.Find(".duration-badge").TextContent.Should().Contain("30.0s"));
		editor.Find("input[aria-label='Clip start seconds']").GetAttribute("value").Should().Be("10");
	}

	[Fact]
	public void InvalidUrlShowsAnErrorWithoutLoadingAVideo()
	{
		using var context = Context(false);
		var editor = context.Render<Editor>();
		editor.WaitForElement(".source-input button:not([disabled])");
		editor.Find("#video-url").Input("https://localhost/private");
		editor.Find(".source-input button").Click();
		editor.WaitForAssertion(() => editor.Find(".notice.error").TextContent.Should().Contain("YouTube"));
		editor.Find(".generate-button").HasAttribute("disabled").Should().BeTrue();
	}

	private static IRenderedComponent<Editor> Load(BunitContext context)
	{
		var editor = context.Render<Editor>();
		editor.Find("#video-url").Input("https://www.youtube.com/watch?v=WboggjN_G-4");
		editor.Find(".source-input button").Click();
		return editor;
	}

	private sealed record SourceFixture(string? Transcript = null, double Duration = 101, MemeSessionSummary[]? Sessions = null);

	private static BunitContext Context(bool captioned, bool installed = false, string? savedDefaults = null, SavedMemeSession? savedSession = null, Action? onPlayerLoad = null, SourceFixture? fixture = null)
	{
		fixture ??= new SourceFixture();
		var context = new BunitContext();
		context.JSInterop.Mode = JSRuntimeMode.Loose;
		var module = context.JSInterop.SetupModule(_ => true);
		module.Mode = JSRuntimeMode.Loose;
		module.SetupVoid("load", _ => { onPlayerLoad?.Invoke(); return true; }).SetVoidResult();
		module.Setup<bool>("checkCompanion", _ => true).SetResult(installed);
		module.Setup<string?>("getCaptionDefaults", _ => true).SetResult(savedDefaults);
		module.Setup<SavedMemeSession?>("getActiveSession", _ => true).SetResult(savedSession);
		module.Setup<MemeSessionSummary[]>("listSessions", _ => true).SetResult(fixture.Sessions ?? []);
		module.Setup<SourceFrame>("currentFrame", _ => true).SetResult(new SourceFrame(12.04, 12.08));
		module.Setup<PresetSample[]>("renderPresetSamples", _ => true).SetResult([new PresetSample("Small", "blob:small", 240, 12, 55, FrameInterpolation.None, MemeOutputFormat.Gif, 1200), new PresetSample("Balanced", "blob:preset", 480, 24, 80, FrameInterpolation.Blend, MemeOutputFormat.Gif, 2500), new PresetSample("High", "blob:high", 720, 60, 95, FrameInterpolation.Motion, MemeOutputFormat.Gif, 5000), new PresetSample("Current settings", "blob:current", 480, 15, 85, FrameInterpolation.None, MemeOutputFormat.Gif, 3000)]);
		module.Setup<MediaDownload>("exportMedia", _ => true).SetResult(new MediaDownload("blob:test-download", 280000, 196, 7, 3));
		module.Setup<VideoInfo>("getVideoInfo", _ => true).SetResult(new VideoInfo("WboggjN_G-4", "Video fixture", fixture.Duration, 480, 272, captioned ? [new CaptionTrack("en", "English", true)] : []));
		module.Setup<string>("getCaptions", _ => true).SetResult(fixture.Transcript ?? "{\"events\":[{\"tStartMs\":0,\"dDurationMs\":2000,\"segs\":[{\"utf8\":\"Imported words\"}]}]}");
		context.Services.AddPanoramicDataBlazor();
		return context;
	}

}
