import { renderMedia } from "./encoder.js";

let presetUrls = [];
export function releasePresetSamples() {
	for (const url of presetUrls) URL.revokeObjectURL(url);
	presetUrls = [];
}

export async function renderPresetSamples(presets, video, report) {
	const urls = [];
	const results = [];
	try {
		for (const preset of presets) {
			const result = await renderMedia(
				preset.request,
				video,
				preset.subtitles,
				(percent, stage) => report(percent, preset.name + ": " + stage),
			);
			const url = URL.createObjectURL(result.blob);
			urls.push(url);
			results.push({
				name: preset.name,
				url,
				width: result.width,
				framesPerSecond: result.framesPerSecond,
				quality: preset.request.quality,
				interpolation: preset.presetInterpolation,
				format: preset.request.format,
				size: result.blob.size,
			});
		}
	} catch (error) {
		for (const url of urls) URL.revokeObjectURL(url);
		throw error;
	}
	releasePresetSamples();
	presetUrls = urls;
	return results;
}
