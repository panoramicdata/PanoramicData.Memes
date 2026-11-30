import { paddedRgba } from "./jxl-padding.js";
import { outputFrameCount } from "./clip-effects.js";
import { frameRateFilter } from "./frame-rate.js";
let worker;
let sequence = 0;
const pending = new Map();

function send(message, transfer = []) {
	return new Promise((resolve, reject) => {
		const id = ++sequence;
		pending.set(id, { resolve, reject });
		worker.postMessage({ id, ...message }, transfer);
	});
}

function startWorker() {
	worker = new Worker(new URL("./jxl-worker.js?v=loops1", import.meta.url), {
		type: "module",
	});
	worker.onmessage = ({ data }) => {
		const request = pending.get(data.id);
		if (!request) return;
		pending.delete(data.id);
		if (data.error) request.reject(new Error(data.error));
		else request.resolve(data.result);
	};
	worker.onerror = () =>
		cancelJxl(new Error("The JPEG XL worker could not load."));
}

export function cancelJxl(error = new DOMException("Cancelled", "AbortError")) {
	worker?.terminate();
	worker = undefined;
	for (const request of pending.values()) request.reject(error);
	pending.clear();
}

export async function encodeJxl(ffmpeg, request, width, height, fps, report) {
	startWorker();
	try {
		await send({
			operation: "init",
			width,
			height,
			fps,
			quality: request.quality ?? 85,
			loop: request.loop !== false,
		});
		await encodeFrames(ffmpeg, request, width, height, fps, report);
		const bytes = await send({ operation: "finish" });
		return bytes;
	} finally {
		cancelJxl();
	}
}

async function encodeFrames(ffmpeg, request, width, height, fps, report) {
	const total = outputFrameCount(request, fps);
	const frameBytes = width * height * 4;
	const batchSize = Math.max(
		1,
		Math.min(fps, Math.floor((16 * 1024 * 1024) / frameBytes)),
	);
	for (let first = 0; first < total; first += batchSize) {
		const count = Math.min(batchSize, total - first);
		const bytes = await paddedRgba(
			request,
			width,
			height,
			fps,
			first,
			count,
			(sourceFirst, sourceCount) =>
				extractFrames(
					ffmpeg,
					request,
					width,
					height,
					fps,
					sourceFirst,
					sourceCount,
				),
		);
		if (bytes.byteLength !== count * frameBytes)
			throw new Error(
				"The source ended before the selected JPEG XL clip.",
			);
		await appendFrames(
			bytes,
			{
				first,
				count,
				total,
				frameBytes,
				duration: total,
			},
			report,
		);
	}
}

async function appendFrames(bytes, batch, report) {
	for (let index = 0; index < batch.count; index++) {
		const frame = batch.first + index;
		const pixels = bytes.slice(
			index * batch.frameBytes,
			(index + 1) * batch.frameBytes,
		);
		const duration = Math.max(
			1,
			Math.round(Math.min(1, batch.duration - frame) * 1000),
		);
		await send(
			{
				operation: "frame",
				pixels,
				duration,
				last: frame === batch.total - 1,
			},
			[pixels.buffer],
		);
		report(
			Math.min(99, ((frame + 1) * 100) / batch.total),
			`Encoding JPEG XL frame ${frame + 1} of ${batch.total}`,
		);
	}
}

async function extractFrames(
	ffmpeg,
	request,
	width,
	height,
	fps,
	first,
	count,
) {
	const offset = first / fps;
	const filter = `scale=${width}:${height}:flags=lanczos,${frameRateFilter(request, fps, request.end - request.start - offset)},setpts=PTS+${offset}/TB,setsar=1,ass=captions.ass:fontsdir=.`;
	const status = await ffmpeg.exec([
		"-ss",
		String(request.start + offset),
		"-i",
		"source.mp4",
		"-frames:v",
		String(count),
		"-vf",
		filter,
		"-an",
		"-f",
		"rawvideo",
		"-pix_fmt",
		"rgba",
		"-y",
		"jxl-frames.rgba",
	]);
	if (status !== 0)
		throw new Error(
			"The browser could not extract JPEG XL animation frames.",
		);
	const bytes = await ffmpeg.readFile("jxl-frames.rgba");
	await ffmpeg.deleteFile("jxl-frames.rgba");
	return bytes;
}
