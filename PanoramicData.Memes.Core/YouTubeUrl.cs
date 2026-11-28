using System.Text.RegularExpressions;

namespace PanoramicData.Memes.Core;

/// <summary>Validates and normalises public YouTube video URLs.</summary>
public static partial class YouTubeUrl
{
	/// <summary>Extracts a video identifier from a supported HTTPS YouTube URL.</summary>
	public static string GetVideoId(string value)
	{
		var uri = ParseUri(value);
		var host = uri.IdnHost.ToLowerInvariant();
		var parts = uri.AbsolutePath.Trim('/').Split('/');
		string? id = null;
		if (host == "youtu.be" && parts.Length == 1)
		{
			id = parts[0];
		}
		else if (IsYouTubeHost(host))
		{
			id = FromYouTubePath(uri, parts);
		}
		if (id is null || !VideoIdPattern().IsMatch(id))
		{
			throw new ArgumentException("Use a YouTube watch, share, shorts or embed URL.");
		}
		return id;
	}

	private static bool IsYouTubeHost(string host)
	{
		return host is "youtube.com" or "www.youtube.com" or "m.youtube.com";
	}

	private static Uri ParseUri(string value)
	{
		if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length > 0)
		{
			throw new ArgumentException("Enter an HTTPS YouTube video URL.");
		}
		return uri;
	}

	/// <summary>Returns a canonical YouTube watch URL after validation.</summary>
	public static string Canonical(string value)
	{
		return $"https://www.youtube.com/watch?v={GetVideoId(value)}";
	}

	private static string? FromYouTubePath(Uri uri, string[] parts)
	{
		if (parts.Length == 2 && parts[0] is "shorts" or "embed" or "live")
		{
			return parts[1];
		}
		if (uri.AbsolutePath != "/watch")
		{
			return null;
		}
		return uri.Query.TrimStart('?').Split('&')
			.Select(x => x.Split('=', 2))
			.Where(x => x.Length == 2 && x[0] == "v")
			.Select(x => Uri.UnescapeDataString(x[1])).FirstOrDefault();
	}

	[GeneratedRegex("^[A-Za-z0-9_-]{11}$", RegexOptions.CultureInvariant)]
	private static partial Regex VideoIdPattern();
}
