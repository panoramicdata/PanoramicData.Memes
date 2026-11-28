namespace PanoramicData.Memes.Core;

/// <summary>An editable caption timed relative to the start of a clip.</summary>
public sealed class Caption
{
	/// <summary>Runs the media operation with cancellation support.</summary>
	public Guid Id { get; set; } = Guid.NewGuid();
	/// <summary>Gets or sets text.</summary>
	public string Text { get; set; } = string.Empty;
	/// <summary>Gets or sets start.</summary>
	public double Start { get; set; }
	/// <summary>Gets or sets end.</summary>
	public double End { get; set; } = 3;
	/// <summary>Gets or sets position.</summary>
	public CaptionPosition Position { get; set; } = CaptionPosition.Top;
	/// <summary>Gets or sets font size.</summary>
	public int FontSize { get; set; } = 48;
	/// <summary>Gets or sets outline.</summary>
	public bool Outline { get; set; } = true;
	/// <summary>Gets or sets drop shadow.</summary>
	public bool DropShadow { get; set; } = true;
}

/// <summary>Supported vertically anchored, horizontally centred caption positions.</summary>
public enum CaptionPosition
{
	/// <summary>Top edge, centred horizontally.</summary>
	Top,
	/// <summary>Centred vertically and horizontally.</summary>
	Center
}
