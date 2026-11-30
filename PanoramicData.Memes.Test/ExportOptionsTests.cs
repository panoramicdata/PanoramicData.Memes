using AwesomeAssertions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed class ExportOptionsTests
{
	[Fact]
	public void FrameInterpolationAndRepeatDefaultsAreValidated()
	{
		var request = new MemeRequest { FramesPerSecond = 60, Interpolation = FrameInterpolation.Motion, Loop = false };
		request.Invoking(value => value.Validate()).Should().NotThrow();
		request.Interpolation = (FrameInterpolation)99;
		request.Invoking(value => value.Validate()).Should().Throw<ArgumentException>();
		request.Interpolation = FrameInterpolation.Blend;
		request.FramesPerSecond = double.NaN;
		request.Invoking(value => value.Validate()).Should().Throw<ArgumentException>();
		var project = new MemeProject();
		project.Loop.Should().BeTrue();
		project.PreviewLoop.Should().BeFalse();
		project.Interpolation.Should().Be(FrameInterpolation.None);
	}
}
