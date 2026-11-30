using AwesomeAssertions;
using Bunit;
using System.Text.Json;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Fact]
	public void CloneAppendsAfterTheLatestCaptionWithIdenticalStyleAndDuration()
	{
		var original = new Caption { Text = "Original words", Start = 1, End = 3, FontSize = 72, AllCaps = false, Position = CaptionPosition.Top, OutlineWidth = 5, ShadowDepth = 7, ShadowBlur = 8, ShadowOpacity = 40 };
		var project = CaptionProject(10, [original, new Caption { Text = "Last", Start = 6, End = 8 }]);
		using var context = Context(false, savedSession: new SavedMemeSession(Guid.NewGuid(), JsonSerializer.Serialize(project, ProjectJsonOptions)));
		var editor = context.Render<Editor>();
		editor.WaitForElement(".clone-caption").Click();
		editor.WaitForAssertion(() => SavedProject(context).Captions.Should().HaveCount(3));
		var clone = SavedProject(context).Captions.Last();
		clone.Id.Should().NotBe(original.Id);
		clone.Start.Should().Be(8);
		clone.End.Should().Be(10);
		clone.Text.Should().Be(original.Text);
		clone.FontSize.Should().Be(original.FontSize);
		clone.AllCaps.Should().BeFalse();
		clone.Position.Should().Be(original.Position);
		clone.OutlineWidth.Should().Be(original.OutlineWidth);
		clone.ShadowDepth.Should().Be(original.ShadowDepth);
		clone.ShadowBlur.Should().Be(original.ShadowBlur);
		clone.ShadowOpacity.Should().Be(original.ShadowOpacity);
	}
	[Fact]
	public void CloneCanExtendTheClipButNeverShortensTheCopiedDuration()
	{
		var project = CaptionProject(5, [new Caption { Text = "Four seconds", Start = 0, End = 4 }]);
		using var context = Context(false, savedSession: new SavedMemeSession(Guid.NewGuid(), JsonSerializer.Serialize(project, ProjectJsonOptions)));
		var editor = context.Render<Editor>();
		editor.WaitForElement(".clone-caption").Click();
		editor.WaitForAssertion(() => SavedProject(context).Captions.Should().HaveCount(2));
		SavedProject(context).End.Should().Be(8);
		SavedProject(context).Captions.Last().Start.Should().Be(4);
		SavedProject(context).Captions.Last().End.Should().Be(8);
	}
	[Fact]
	public void CloneCannotExceedTheThirtySecondClipLimit()
	{
		var project = CaptionProject(30, [new Caption { Text = "Original", End = 16 }, new Caption { Text = "Last", Start = 27, End = 29 }]);
		using var context = Context(false, savedSession: new SavedMemeSession(Guid.NewGuid(), JsonSerializer.Serialize(project, ProjectJsonOptions)));
		var editor = context.Render<Editor>();
		editor.WaitForElement(".clone-caption").Click();
		editor.WaitForElement(".notice.error").TextContent.Should().Contain("30-second");
		SavedProject(context).Captions.Should().HaveCount(2);
		SavedProject(context).End.Should().Be(30);
	}
	private static MemeProject CaptionProject(double end, List<Caption> captions) => new() { SourceUrl = "https://www.youtube.com/watch?v=WboggjN_G-4", Video = new VideoInfo("WboggjN_G-4", "Video", 101, 480, 272, []), End = end, Captions = captions };
}
