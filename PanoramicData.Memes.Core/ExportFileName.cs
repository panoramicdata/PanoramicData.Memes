using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PanoramicData.Memes.Core;

/// <summary>Builds portable project-named export filenames without implicit version suffixes.</summary>
public static class ExportFileName
{
	private static readonly HashSet<int> InvalidCharacters = [34, 60, 62, 58, 47, 92, 124, 63, 42];
	/// <summary>Creates a safe filename, optionally identifying the saved export's timestamp.</summary>
	public static string Create(string name, MemeOutputFormat format) => Create(name, format, null);
	/// <summary>Creates a safe filename with an optional saved-export timestamp.</summary>
	public static string Create(string name, MemeOutputFormat format, DateTimeOffset? version)
	{
		if (!Enum.IsDefined(format)) { throw new ArgumentException("Unsupported export format.", nameof(format)); }
		var stem = Clean(name);
		var suffix = version is { } date ? "-v" + date.UtcDateTime.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) : string.Empty;
		return $"{stem}{suffix}.{format.ToString().ToLowerInvariant()}";
	}
	/// <summary>Names a portable project JSON document after its project.</summary>
	public static string CreateJson(string name) => Clean(name) + ".json";
	/// <summary>Names a whole-source audio download, without its extension, after its project.</summary>
	public static string CreateAudioStem(string name) => Clean(name) + " audio";
	/// <summary>Names an audio download of one source range, in seconds, without its extension.</summary>
	public static string CreateAudioStem(string name, double start, double end) => string.Create(CultureInfo.InvariantCulture, $"{CreateAudioStem(name)} {start:0.###}-{end:0.###}s");
	private static string Clean(string name)
	{
		var builder = new StringBuilder();
		var bytes = 0;
		foreach (var rune in name.EnumerateRunes())
		{
			var text = rune.Value < 32 || InvalidCharacters.Contains(rune.Value) ? "_" : rune.ToString();
			bytes += Encoding.UTF8.GetByteCount(text);
			if (bytes > 180) { break; }
			builder.Append(text);
		}
		var stem = builder.ToString().Trim().TrimEnd('.', ' ');
		if (stem.Length == 0) { return "Untitled session"; }
		return Regex.IsMatch(stem, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)) ? "_" + stem : stem;
	}
}
