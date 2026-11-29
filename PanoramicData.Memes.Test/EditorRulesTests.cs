using AwesomeAssertions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed class EditorRulesTests
{
	[Fact]
	public void LocalSourceDoesNotRequireAYouTubeUrl()
	{
		new MemeRequest { End = 5 }.Validate();
	}

	[Theory]
	[InlineData("https://www.youtube.com/watch?v=WboggjN_G-4", "WboggjN_G-4")]
	[InlineData("https://www.youtube.com/watch?v=3TNpOD6bov8", "3TNpOD6bov8")]
	[InlineData("https://youtu.be/WboggjN_G-4?t=30", "WboggjN_G-4")]
	[InlineData("https://www.youtube.com/shorts/3TNpOD6bov8", "3TNpOD6bov8")]
	public void AcceptsSupportedYouTubeUrls(string url, string expected)
	{
		YouTubeUrl.GetVideoId(url).Should().Be(expected);
	}

	[Theory]
	[InlineData("https://youtube.com.evil.example/watch?v=WboggjN_G-4")]
	[InlineData("https://127.0.0.1/watch?v=WboggjN_G-4")]
	[InlineData("https://youtube.com:8443/watch?v=WboggjN_G-4")]
	[InlineData("https://user@youtube.com/watch?v=WboggjN_G-4")]
	[InlineData("file:///etc/passwd")]
	[InlineData("https://www.youtube.com/playlist?list=anything")]
	public void RejectsNonVideoAndUnsafeUrls(string url)
	{
		var action = () => YouTubeUrl.GetVideoId(url);
		action.Should().Throw<ArgumentException>();
	}

	[Fact]
	public void AllowsExactlyThirtySecondsAndUnlimitedOutputSize()
	{
		var request = Request();
		request.End = 30;
		request.Validate();
		request.MaxSizeMegabytes.Should().Be(0);
	}

	[Theory]
	[InlineData(0, 30.01)]
	[InlineData(-1, 4)]
	[InlineData(4, 4)]
	[InlineData(double.NaN, 4)]
	[InlineData(0, double.PositiveInfinity)]
	public void RejectsInvalidClipRanges(double start, double end)
	{
		var request = Request();
		request.Start = start;
		request.End = end;
		request.Invoking(x => x.Validate()).Should().Throw<ArgumentException>();
	}

	[Fact]
	public void DoesNotImposeACaptionCountLimit()
	{
		var request = Request();
		request.Captions = Enumerable.Range(0, 1000).Select(x => new Caption { Text = $"Caption {x}", Start = 0, End = 1 }).ToList();
		request.Validate();
		request.Captions.Should().HaveCount(1000);
	}

	[Fact]
	public void RejectsCaptionsOutsideClip()
	{
		var request = Request();
		request.Captions.Add(new Caption { Text = "Too late", Start = 4, End = 6 });
		request.Invoking(x => x.Validate()).Should().Throw<ArgumentException>();
	}

	[Fact]
	public void NoCaptionEventsProducesAnEmptyEditableList()
	{
		CaptionParser.Parse("{\"events\":[]}", 0, 5).Should().BeEmpty();
	}

	[Fact]
	public void ImportsClippedCaptionsRelativeToClipStart()
	{
		const string json = """
			{"events":[
			{"tStartMs":500,"dDurationMs":2000,"segs":[{"utf8":"Hello &amp; "},{"utf8":"world"}]},
			{"tStartMs":3000,"dDurationMs":3000,"segs":[{"utf8":"Second line"}]},
			{"tStartMs":9000,"dDurationMs":1000,"segs":[{"utf8":"Outside"}]}]}
			""";
		var captions = CaptionParser.Parse(json, 1, 5);
		captions.Should().HaveCount(2);
		captions[0].Text.Should().Be("Hello & world");
		captions[0].Start.Should().Be(0);
		captions[0].End.Should().Be(1.5);
		captions[1].Start.Should().Be(2);
		captions[1].End.Should().Be(4);
	}

	[Fact]
	public void EscapesSubtitleCommandsAndKeepsMultilineCaptions()
	{
		var subtitle = AssSubtitles.Create([new Caption { Text = "{\\an1}hello\nworld", Start = 1.25, End = 2.5, Position = CaptionPosition.Center, AllCaps = false }], 480, 270);
		subtitle.Should().Contain("PlayResX: 480\nPlayResY: 270");
		subtitle.Should().Contain("0:00:01.25,0:00:02.50");
		subtitle.Should().Contain("\\an5").And.Contain("\\bord3\\shad0").And.Contain("\\blur3");
		subtitle.Should().Contain("｛＼an1｝hello\\Nworld");
	}

	[Fact]
	public void CaptionEffectsCanBeDisabled()
	{
		var subtitle = AssSubtitles.Create([new Caption { Text = "Plain", End = 1, Outline = false, DropShadow = false }], 240, 135);
		subtitle.Should().Contain("\\an2\\pos(120,130.5)\\fs24\\bord0\\shad0");
		subtitle.Should().NotContain("Dialogue: 0,");
	}

	private static MemeRequest Request()
	{
		return new MemeRequest { VideoUrl = "https://www.youtube.com/watch?v=WboggjN_G-4", End = 5 };
	}
}
