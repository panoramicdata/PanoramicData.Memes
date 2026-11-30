import { renderMedia } from "./encoder.js";
import { saveExport, getExport } from "./storage.js";
let downloadUrl;
export function releaseExportDownload() {
	if (downloadUrl) URL.revokeObjectURL(downloadUrl);
	downloadUrl = undefined;
}
function download(blob) {
	releaseExportDownload();
	downloadUrl = URL.createObjectURL(blob);
	return downloadUrl;
}
export async function openExportVersion(id) {
	const saved = await getExport(id);
	if (!saved)
		throw new Error("This export version is no longer in browser storage.");
	return download(saved.blob);
}
export async function persistExport(
	request,
	video,
	subtitles,
	context,
	progress,
) {
	let lastKey;
	const report = (percent, stage) => {
		const key =
			stage + ":" + (percent === null ? "pending" : Math.floor(percent));
		if (key === lastKey) return;
		lastKey = key;
		progress(percent, stage);
	};
	const result = await renderMedia(request, video, subtitles, report);
	report(100, "Saving export version");
	const file = {
		format: request.format,
		size: result.blob.size,
		width: result.width,
		framesPerSecond: result.framesPerSecond,
	};
	const version = await saveExport(context, file, result.blob);
	return {
		url: download(result.blob),
		size: file.size,
		width: file.width,
		framesPerSecond: file.framesPerSecond,
		attempts: result.attempts,
		versionId: version.id,
	};
}
