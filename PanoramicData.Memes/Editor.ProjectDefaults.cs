using System.Text.Json;
using Microsoft.JSInterop;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private double _captionDurationSeconds = 4;
	private double CaptionDurationSeconds { get => _captionDurationSeconds; set { if (double.IsFinite(value) && value > 0) { _captionDurationSeconds = value; } } }
	private MemeProject _globalDefaults = new() { Effects = ClipEffects.CreateDefault() };
	private bool _showProjectDefaults;
	private void ToggleProjectDefaults() { _showShare = false; _showProjectDefaults = !_showProjectDefaults; }
	private MemeProject CaptureProjectDefaults() => new()
	{
		ShowSourceCaptions = ShowSourceCaptions, IncludeAudio = IncludeAudio, IncludeVersionInFileName = IncludeVersionInFileName, Effects = _effects.Clone(), WorkspaceMode = "source", CaptionDurationSeconds = CaptionDurationSeconds,
		Defaults = _defaults, Appearance = _defaults, ShowGuides = ShowGuides,
		Width = OutputWidth, FramesPerSecond = FramesPerSecond, Interpolation = Interpolation,
		Format = OutputFormat, Quality = OutputQuality, MaxSizeMegabytes = MaxSizeMegabytes,
		Loop = LoopExport, PreviewLoop = LoopPreview
	};
	private static MemeProject CloneDefaults(MemeProject project) => JsonSerializer.Deserialize<MemeProject>(JsonSerializer.Serialize(project, ProjectJson), ProjectJson)!;
	private MemeProject NewProjectWithDefaults() => CloneDefaults(_globalDefaults);
	private void ApplyNewProjectDefaults()
	{
		var project = NewProjectWithDefaults();
		CaptionDurationSeconds = project.CaptionDurationSeconds;
		project.Defaults.CopyTo(_defaults);
		project.Defaults.CopyTo(_appearance);
		ApplyOutputState(project);
	}
	private async Task LoadProjectDefaultsAsync()
	{
		_globalDefaults = CloneDefaults(CaptureProjectDefaults());
		try
		{
			var json = await _module!.InvokeAsync<string?>("getProjectDefaults").ConfigureAwait(true);
			if (!string.IsNullOrEmpty(json))
			{
				var project = JsonSerializer.Deserialize<MemeProject>(json, ProjectJson) ?? throw new ArgumentException("Empty global defaults.");
				ValidateProjectDefaults(project);
				_globalDefaults = project;
			}
		}
		catch (Exception exception) when (exception is JSException or JsonException or ArgumentException)
		{
			_message = "Global project defaults could not be loaded. Factory settings and saved caption style are in use.";
		}
		ApplyNewProjectDefaults();
	}
	private void ValidateCaptionDuration() => new MemeProject { CaptionDurationSeconds = CaptionDurationSeconds }.Validate();
	private static void ValidateProjectDefaults(MemeProject project)
	{
		project.Validate();
		if (project.Video is not null || project.Captions.Count > 0 || !string.IsNullOrEmpty(project.SourceUrl)) { throw new ArgumentException("Global defaults cannot include video or captions."); }
		new MemeRequest { Width = project.Width, FramesPerSecond = project.FramesPerSecond, Format = project.Format, Quality = project.Quality, MaxSizeMegabytes = project.MaxSizeMegabytes, Interpolation = project.Interpolation }.Validate();
	}
	private Task SaveProjectDefaultsAsync() => WorkAsync("Saving global defaults…", async _ =>
	{
		var project = CloneDefaults(CaptureProjectDefaults());
		ValidateProjectDefaults(project);
		await StoreProjectDefaultsAsync(project).ConfigureAwait(true);
		_globalDefaults = project;
		_message = "Global defaults saved in this browser. New projects will inherit these settings; existing projects are unchanged.";
	});
	private Task ResetProjectDefaultsAsync() => WorkAsync("Resetting global defaults…", async _ =>
	{
		var project = new MemeProject { Effects = ClipEffects.CreateDefault() };
		await StoreProjectDefaultsAsync(project).ConfigureAwait(true);
		_globalDefaults = project;
		_message = "Global defaults reset for future projects. This project is unchanged.";
	});
	private async Task StoreProjectDefaultsAsync(MemeProject project)
	{
		try { await _module!.InvokeVoidAsync("saveProjectDefaults", JsonSerializer.Serialize(project, ProjectJson)).ConfigureAwait(true); }
		catch (JSException exception) { throw new InvalidOperationException("Global defaults could not be saved. Check browser storage permissions.", exception); }
	}
	private async Task SaveGlobalCaptionStyleAsync()
	{
		var project = NewProjectWithDefaults();
		_appearance.CopyTo(project.Defaults);
		_appearance.CopyTo(project.Appearance);
		await StoreProjectDefaultsAsync(project).ConfigureAwait(true);
		_globalDefaults = project;
	}
}
