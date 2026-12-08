const containers = new Map([
	["aac", { extension: "m4a", type: "audio/mp4" }],
	["mp3", { extension: "mp3", type: "audio/mpeg" }],
	["opus", { extension: "opus", type: "audio/ogg" }],
	["vorbis", { extension: "ogg", type: "audio/ogg" }],
	["flac", { extension: "flac", type: "audio/flac" }],
]);
const matroska = { extension: "mka", type: "audio/x-matroska" };

export class NoAudioTrackError extends Error {
	constructor() {
		super("This video has no audio track.");
		this.name = "NoAudioTrackError";
	}
}

async function audioCodec(ffmpeg) {
	await ffmpeg.ffprobe([
		"-v",
		"error",
		"-select_streams",
		"a:0",
		"-show_entries",
		"stream=codec_name",
		"-of",
		"json",
		"-o",
		"audio-probe.json",
		"audio-source",
	]);
	// This core returns -1 after ffprobe writes its complete JSON; validate the output itself.
	const json = new TextDecoder().decode(
		await ffmpeg.readFile("audio-probe.json"),
	);
	const codec = JSON.parse(json).streams?.[0]?.codec_name;
	if (!codec) throw new NoAudioTrackError();
	return codec;
}

function copyArguments(range, output) {
	const interval = range
		? ["-ss", String(range.start), "-t", String(range.end - range.start)]
		: [];
	return [
		...interval,
		"-i",
		"audio-source",
		"-vn",
		"-map",
		"0:a:0",
		"-c:a",
		"copy",
		"-y",
		output,
	];
}

/** Copies the first audio track, or one range of it, into its own file without re-encoding. */
export async function extractAudio(ffmpeg, bytes, range) {
	const working = ["audio-source", "audio-probe.json"];
	await ffmpeg.writeFile("audio-source", bytes);
	try {
		const container = containers.get(await audioCodec(ffmpeg)) ?? matroska;
		const output = "audio-output." + container.extension;
		working.push(output);
		const code = await ffmpeg.exec(copyArguments(range, output));
		const data = code === 0 ? await ffmpeg.readFile(output) : undefined;
		if (!data?.byteLength)
			throw new Error("The browser could not extract this audio.");
		return {
			blob: new Blob([data], { type: container.type }),
			extension: container.extension,
		};
	} finally {
		for (const name of working)
			await ffmpeg.deleteFile(name).catch(() => {});
	}
}
