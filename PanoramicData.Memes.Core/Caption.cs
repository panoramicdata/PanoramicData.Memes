namespace PanoramicData.Memes.Core;

/// <summary>An editable caption timed relative to the start of a clip.</summary>
public sealed class Caption : CaptionAppearance
{
	/// <summary>Runs the media operation with cancellation support.</summary>
	public Guid Id { get; set; } = Guid.NewGuid();
	/// <summary>Gets or sets text.</summary>
	public string Text { get; set; } = string.Empty;
	/// <summary>Gets or sets start.</summary>
	public double Start { get; set; }
	/// <summary>Gets or sets end.</summary>
	public double End { get; set; } = 3;
	/// <summary>Gets the rendered text without changing the editable source text.</summary>
	public string DisplayText => AllCaps ? Text.ToUpperInvariant() : Text;
}

/// <summary>Supported vertically anchored, horizontally centred caption positions.</summary>
public enum CaptionPosition
{
	/// <summary>Top edge, centred horizontally.</summary>
	Top,
	/// <summary>Centred vertically and horizontally.</summary>
	Center,
	/// <summary>Bottom edge, centred horizontally.</summary>
	Bottom,
	/// <summary>Top left.</summary>
	TopLeft,
	/// <summary>Top right.</summary>
	TopRight,
	/// <summary>Middle left.</summary>
	MiddleLeft,
	/// <summary>Middle right.</summary>
	MiddleRight,
	/// <summary>Bottom left.</summary>
	BottomLeft,
	/// <summary>Bottom right.</summary>
	BottomRight,
	/// <summary>Custom coordinates with an explicit anchor.</summary>
	Custom
}
