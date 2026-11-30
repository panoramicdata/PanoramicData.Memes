using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private async Task LoadCaptionDefaultsAsync()
	{
		try
		{
			var json = await _module!.InvokeAsync<string?>("getCaptionDefaults").ConfigureAwait(true);
			if (!string.IsNullOrEmpty(json))
			{
				var saved = JsonSerializer.Deserialize<CaptionAppearance>(json);
				saved?.Validate();
				saved?.CopyTo(_defaults);
			}
		}
		catch (Exception exception) when (exception is JSException or JsonException or ArgumentException)
		{
			_message = "Saved caption defaults could not be loaded. Factory defaults are in use.";
		}
		_defaults.CopyTo(_appearance);
	}

	private Task SaveCaptionDefaultsAsync() => WorkAsync("Saving caption defaults…", async _ =>
	{
		_appearance.Validate();
		try
		{
			await _module!.InvokeVoidAsync("saveCaptionDefaults", JsonSerializer.Serialize(_appearance)).ConfigureAwait(true);
		}
		catch (JSException exception)
		{
			throw new InvalidOperationException("Caption defaults could not be saved. Check that browser storage is enabled.", exception);
		}
		_appearance.CopyTo(_defaults);
		await SaveGlobalCaptionStyleAsync().ConfigureAwait(true);
		_message = "Defaults saved in this browser for new and imported captions.";
	});

	private void SelectedPlacementChanged() { _selected?.CopyTo(_appearance); }

	private void ToggleCaption(Caption caption, ChangeEventArgs args)
	{
		if (args.Value is true)
		{
			_selectedIds.Add(caption.Id);
			_selected = caption;
			caption.CopyTo(_appearance);
		}
		else
		{
			_selectedIds.Remove(caption.Id);
		}
	}

	private void ApplySelectedAppearance() => ApplyAppearance(_captions.Where(caption => _selectedIds.Contains(caption.Id)));
	private void ApplyAllAppearance() => ApplyAppearance(_captions);
	private void SelectAllCaptions() => _selectedIds.UnionWith(_captions.Select(caption => caption.Id));
	private void ClearCaptionSelection() => _selectedIds.Clear();
	private void UseCaptionDefaults() => _defaults.CopyTo(_appearance);

	private void ApplyAppearance(IEnumerable<Caption> captions)
	{
		try
		{
			_appearance.Validate();
			var count = 0;
			foreach (var caption in captions)
			{
				_appearance.CopyTo(caption);
				count++;
			}
			_error = false;
			_message = $"Appearance applied to {count} captions. Text and timing are unchanged.";
		}
		catch (ArgumentException exception)
		{
			_error = true;
			_message = exception.Message;
		}
	}

}
