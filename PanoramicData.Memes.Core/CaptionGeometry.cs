namespace PanoramicData.Memes.Core;

/// <summary>Shared caption-box coordinates and alignment for browser and encoded output.</summary>
public sealed record CaptionBox(double X, double Y, double Width, int Alignment, double Scale, double HorizontalAnchor, double VerticalAnchor);

/// <summary>Maps caption positioning onto a video without changing its aspect ratio.</summary>
public static class CaptionGeometry
{
	private static readonly Dictionary<CaptionPosition, int> Alignments = new() { [CaptionPosition.TopLeft] = 7, [CaptionPosition.Top] = 8, [CaptionPosition.TopRight] = 9, [CaptionPosition.MiddleLeft] = 4, [CaptionPosition.Center] = 5, [CaptionPosition.MiddleRight] = 6, [CaptionPosition.BottomLeft] = 1, [CaptionPosition.Bottom] = 2, [CaptionPosition.BottomRight] = 3 };
	/// <summary>Gets the nine available anchor placements in visual order.</summary>
	public static IReadOnlyList<CaptionPosition> Anchors { get; } = [CaptionPosition.TopLeft, CaptionPosition.Top, CaptionPosition.TopRight, CaptionPosition.MiddleLeft, CaptionPosition.Center, CaptionPosition.MiddleRight, CaptionPosition.BottomLeft, CaptionPosition.Bottom, CaptionPosition.BottomRight];
	/// <summary>Gets a human-readable position label.</summary>
	public static string Name(CaptionPosition position) => position switch { CaptionPosition.Top => "Top center", CaptionPosition.Center => "Middle center", CaptionPosition.Bottom => "Bottom center", _ => System.Text.RegularExpressions.Regex.Replace(position.ToString(), "([a-z])([A-Z])", "$1 $2", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1)) };
	/// <summary>Calculates a caption box in the target video's pixel coordinates.</summary>
	public static CaptionBox Measure(CaptionAppearance caption, double width, double height)
	{
		caption.Validate();
		var anchor = caption.Position == CaptionPosition.Custom ? caption.CustomAnchor : caption.Position;
		var alignment = Alignments[anchor];
		var horizontal = (alignment - 1) % 3 / 2.0;
		var vertical = 1 - (alignment - 1) / 3 / 2.0;
		var x = caption.Position == CaptionPosition.Custom ? caption.XPercent / 100 : horizontal;
		var y = caption.Position == CaptionPosition.Custom ? caption.YPercent / 100 : vertical;
		var paddingX = width * caption.PaddingPercent / 100;
		var paddingY = height * caption.PaddingPercent / 100;
		return new CaptionBox(paddingX + (width - 2 * paddingX) * x, paddingY + (height - 2 * paddingY) * y, (width - 2 * paddingX) * caption.MaxWidthPercent / 100, alignment, width / 480, horizontal, vertical);
	}
	/// <summary>Changes to custom positioning while preserving the current simple placement.</summary>
	public static void UseCustomPosition(CaptionAppearance caption)
	{
		if (caption.Position == CaptionPosition.Custom) { return; }
		var box = Measure(caption, 480, 270);
		caption.CustomAnchor = caption.Position;
		caption.XPercent = box.HorizontalAnchor * 100;
		caption.YPercent = box.VerticalAnchor * 100;
		caption.Position = CaptionPosition.Custom;
	}
}
