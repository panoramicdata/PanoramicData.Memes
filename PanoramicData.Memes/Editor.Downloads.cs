using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private bool IncludeVersionInFileName { get; set; }
	private void ApplyDownloadNaming(bool includeVersion) => IncludeVersionInFileName = includeVersion;
	private DateTimeOffset? SelectedDownloadDate => _exportVersions.FirstOrDefault(version => version.Id == _selectedExportVersion)?.CreatedAt ?? _downloadCreatedAt;
	private string DownloadFileName => ExportFileName.Create(SessionDisplayName, _downloadFormat, IncludeVersionInFileName ? SelectedDownloadDate : null);
}
