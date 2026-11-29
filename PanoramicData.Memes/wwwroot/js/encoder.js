import { companion, cancelCompanion } from "./companion.js";

let engine;
let sourceId;
let source;
let localFile;

export function localSource(file, id) {
	localFile = file;
	sourceId = id;
	source = undefined;
}

async function encoder() {
	if (!engine) {
		const { FFmpeg } = await import("../vendor/ffmpeg/wrapper/index.js");
		engine = new FFmpeg();
		await engine.load({
			coreURL: new URL(
				"../vendor/ffmpeg/core/ffmpeg-core.js",
				import.meta.url,
			).href,
			wasmURL: new URL(
				"../vendor/ffmpeg/core/ffmpeg-core.wasm",
				import.meta.url,
			).href,
		});
		const font = await fetch(
			new URL("../vendor/DejaVuSans-Bold.ttf", import.meta.url),
		);
		if (!font.ok) throw new Error("The caption font could not load.");
		await engine.writeFile(
			"DejaVuSans-Bold.ttf",
			new Uint8Array(await font.arrayBuffer()),
		);
	}
	return engine;
}

async function sourceBytes(video) {
	if (sourceId !== video.id || !source) {
		source =
			localFile && sourceId === video.id
				? new Uint8Array(await localFile.arrayBuffer())
				: await companion("source", { videoId: video.id });
		sourceId = video.id;
	}
	return source;
}

export async function previewSource(video) {
	return URL.createObjectURL(
		new Blob([await sourceBytes(video)], { type: "video/mp4" }),
	);
}

export async function renderMedia(request, video, subtitles) {
	const ffmpeg = await encoder();
	try {
		await ffmpeg.writeFile("source.mp4", await sourceBytes(video));
		await ffmpeg.writeFile("captions.ass", subtitles);
		return await fitMedia(ffmpeg, request);
	} finally {
		ffmpeg.terminate();
		engine = undefined;
	}
}

async function fitMedia(ffmpeg, request) {
	const output =
		request.format === 1
			? { path: "meme.mp4", type: "video/mp4" }
			: { path: "meme.gif", type: "image/gif" };
	let width = request.width;
	let fps = request.framesPerSecond;
	while (width >= 64 && fps >= 1) {
		await encode(ffmpeg, request, width, fps);
		const data = await ffmpeg.readFile(output.path);
		if (
			request.maxSizeMegabytes <= 0 ||
			data.byteLength <= request.maxSizeMegabytes * 1000000
		)
			return new Blob([data], { type: output.type });
		if (width <= 64 && fps <= 1)
			throw new Error(
				"This size target is too small. Increase it or shorten the clip.",
			);
		width = Math.max(64, Math.floor(width * 0.8));
		fps = Math.max(1, Math.floor(fps * 0.8));
	}
}

async function encode(ffmpeg, request, width, fps) {
	if (request.format === 1) return encodeMp4(ffmpeg, request, width, fps);
	const filter = `fps=${fps},scale=${width}:-1:flags=lanczos,setsar=1,ass=captions.ass:fontsdir=.,split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=sierra2_4a`;
	const code = await ffmpeg.exec([
		"-ss",
		String(request.start),
		"-i",
		"source.mp4",
		"-t",
		String(request.end - request.start),
		"-filter_complex",
		filter,
		"-an",
		"-loop",
		"0",
		"-y",
		"meme.gif",
	]);
	if (code !== 0)
		throw new Error(
			"The browser could not encode this clip. Try a smaller width or shorter clip.",
		);
}

async function encodeMp4(ffmpeg, request, width, fps) {
	const filter = `fps=${fps},scale=${Math.floor(width / 2) * 2}:-2:flags=lanczos,setsar=1,ass=captions.ass:fontsdir=.`;
	const code = await ffmpeg.exec([
		"-ss",
		String(request.start),
		"-i",
		"source.mp4",
		"-t",
		String(request.end - request.start),
		"-vf",
		filter,
		"-c:v",
		"libx264",
		"-preset",
		"ultrafast",
		"-pix_fmt",
		"yuv420p",
		"-c:a",
		"aac",
		"-b:a",
		"128k",
		"-movflags",
		"+faststart",
		"-y",
		"meme.mp4",
	]);
	if (code !== 0)
		throw new Error(
			"The browser could not encode this MP4. Try a smaller width or shorter clip.",
		);
}

export function cancelEncoding() {
	cancelCompanion();
	engine?.terminate();
	engine = undefined;
}

export function disposeEncoding() {
	cancelEncoding();
	source = undefined;
	sourceId = undefined;
	localFile = undefined;
}
