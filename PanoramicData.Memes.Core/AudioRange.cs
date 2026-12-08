namespace PanoramicData.Memes.Core;

/// <summary>A source interval, in seconds, whose audio is downloaded.</summary>
public sealed record AudioRange(double Start, double End)
{
	/// <summary>Rejects an interval that is empty, reversed, negative or not a number.</summary>
	public void Validate()
	{
		if (!double.IsFinite(Start) || !double.IsFinite(End) || Start < 0 || End <= Start)
		{
			throw new ArgumentException("Choose a clip longer than zero.");
		}
	}
}
