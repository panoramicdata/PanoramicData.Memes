using AwesomeAssertions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed class FrameTimelineTests
{
	[Fact]
	public void InvalidSourceTimelinesAreRejected()
	{
		var create = () => new FrameTimeline([new(0, 31)]);
		create.Should().Throw<ArgumentException>();
		var empty = () => new FrameTimeline([]);
		empty.Should().Throw<ArgumentException>();
		var overlap = () => new FrameTimeline([new(0, 0.04), new(0.02, 0.06)]);
		overlap.Should().Throw<ArgumentException>();
	}

	[Fact]
	public void FrameNumbersUseVariableSourceTimestampsAndAnInclusiveOut()
	{
		var timeline = new FrameTimeline([new(0, 0.04), new(0.04, 0.12), new(0.12, 0.16)]);
		timeline.Find(0.075).Should().Be(2);
		timeline.Find(0.12).Should().Be(3);
		var bounds = timeline.Constrain(2, 2, true);
		timeline[bounds.In].Start.Should().Be(0.04);
		timeline[bounds.Out].End.Should().Be(0.12);
	}
	[Fact]
	public void TheThirtySecondCapKeepsBothBoundsOnActualFrames()
	{
		var frames = Enumerable.Range(0, 2000).Select(index => new SourceFrame(index / 25.0, (index + 1) / 25.0)).ToArray();
		var timeline = new FrameTimeline(frames);
		var bounds = timeline.Constrain(1, 2000, false);
		(timeline[bounds.Out].End - timeline[bounds.In].Start).Should().BeApproximately(30, 1e-9);
		bounds.Out.Should().Be(2000);
		timeline.Constrain(1, 2000, true).Should().Be((1, 750));
		timeline.Constrain(2000, 1, false).Should().Be((1, 1));
		timeline.Constrain(2000, 1, true).Should().Be((2000, 2000));
	}
}
