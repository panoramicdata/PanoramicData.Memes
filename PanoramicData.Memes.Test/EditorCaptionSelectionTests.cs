using System.Text.Json;
using AwesomeAssertions;
using Bunit;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Theory]
	[InlineData(3, false, false)]
	[InlineData(3, false, true)]
	[InlineData(20, true, false)]
	public async Task SelectingAnOutputCaptionDoesNotSeekOrChangeTheCurrentPreview(double playhead, bool outsideClip, bool playing)
	{
		var first = new Caption { Text = "First", Start = 0, End = 2 };
		var second = new Caption { Text = "Second", Start = 6, End = 8 };
		var project = new MemeProject { SourceUrl = "https://www.youtube.com/watch?v=WboggjN_G-4", Video = new VideoInfo("WboggjN_G-4", "Video", 101, 480, 272, []), End = 10, Captions = [first, second] };
		using var context = Context(false, savedSession: new SavedMemeSession(Guid.NewGuid(), JsonSerializer.Serialize(project, ProjectJsonOptions)));
		var editor = context.Render<Editor>();
		editor.WaitForElement(".caption-select");
		await editor.InvokeAsync(() => editor.Instance.PlaybackStateChanged(playhead, playing));
		var source = editor.Find(".source-half .range-playhead").GetAttribute("style");
		var calls = context.JSInterop.Invocations["seek"].Count;
		editor.FindAll(".caption-select")[1].Click();
		editor.WaitForAssertion(() => SavedProject(context).EditingCaptionId.Should().Be(second.Id));
		context.JSInterop.Invocations["seek"].Count.Should().Be(calls);
		context.JSInterop.Invocations["pauseSource"].Should().BeEmpty();
		editor.FindAll(".output-play .fa-pause").Should().HaveCount(playing ? 1 : 0);
		editor.Find(".source-half .range-playhead").GetAttribute("style").Should().Be(source);
		editor.Find(".output-stage").ClassList.Contains("outside-clip").Should().Be(outsideClip);
		editor.WaitForAssertion(() => SavedProject(context).EditingCaptionId.Should().Be(second.Id));
	}
}
