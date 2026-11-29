using AwesomeAssertions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed class ClipMarksTests
{
	[Fact]
	public void InAndOutOnTheSameFrameIncludeThatWholeFrame()
	{
		var frame = new SourceFrame(12.04, 12.08);
		var interval = ClipMarks.SetIn(new ClipInterval(0, 5), frame, 101);
		interval = ClipMarks.SetOut(interval, frame, 101);
		interval.Start.Should().Be(12.04);
		interval.End.Should().Be(12.08);
		new MemeRequest { Start = interval.Start, End = interval.End }.Invoking(request => request.Validate()).Should().NotThrow();
	}

	[Fact]
	public void MovingOutBeyondThirtySecondsMovesInAndStillIncludesTheOutFrame()
	{
		var frame = new SourceFrame(120, 120.04);
		var interval = ClipMarks.SetOut(new ClipInterval(0, 5), frame, 200);
		interval.End.Should().Be(120.04);
		(interval.End - interval.Start).Should().BeApproximately(30, 1e-9);
		interval.Start.Should().BeLessThanOrEqualTo(frame.Start);
	}

	[Fact]
	public void TheFinalFrameCannotMoveTheEndBeyondTheVideo()
	{
		var interval = ClipMarks.SetIn(new ClipInterval(0, 5), new SourceFrame(99.96, 100), 100);
		interval.Start.Should().Be(99.96);
		interval.End.Should().Be(100);
	}

	[Fact]
	public void FloatingPointRoundingAtThirtySecondsDoesNotRejectAValidMark()
	{
		var interval = ClipMarks.SetIn(new ClipInterval(50, 80), new SourceFrame(2.2, 2.24), 101);
		new MemeRequest { Start = interval.Start, End = interval.End }.Invoking(request => request.Validate()).Should().NotThrow();
	}
}
