import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { test } from "node:test";
import createCore from "@ffmpeg/core";
import { mp4AudioOptions } from "../PanoramicData.Memes/wwwroot/js/mp4-audio.js";
import { frameRateFilter } from "../PanoramicData.Memes/wwwroot/js/frame-rate.js";
globalThis.self = {
	location: { href: "https://local.invalid/ffmpeg-core.js" },
};
test("MP4s are silent by default, can retain audio, and preserve fractional frame rates", async () => {
	const core = await createCore({
		wasmBinary: await readFile(
			"PanoramicData.Memes/wwwroot/vendor/ffmpeg/core/ffmpeg-core.wasm",
		),
	});
	for (const includeAudio of [undefined, false, true]) {
		const request = { start: 0, end: 1, includeAudio };
		renderMp4(core, request);
		core.reset();
		core.ffprobe(
			"-v",
			"error",
			"-show_entries",
			"stream=codec_type,avg_frame_rate",
			"-of",
			"json",
			"-o",
			"streams.json",
			"audio-test.mp4",
		);
		const streams = JSON.parse(
			new TextDecoder().decode(core.FS.readFile("streams.json")),
		).streams;
		assert.equal(
			streams.some((stream) => stream.codec_type === "audio"),
			includeAudio === true,
		);
		assert.equal(
			streams.find((stream) => stream.codec_type === "video")
				.avg_frame_rate,
			"30000/1001",
		);
	}
});

function renderMp4(core, request) {
	core.reset();
	assert.equal(
		core.exec(
			"-f",
			"lavfi",
			"-i",
			"color=black:size=160x90:rate=5",
			"-f",
			"lavfi",
			"-i",
			"sine=frequency=440:sample_rate=44100",
			"-t",
			"1",
			"-vf",
			frameRateFilter(request, 30000 / 1001),
			"-c:v",
			"libx264",
			"-pix_fmt",
			"yuv420p",
			...mp4AudioOptions(request, 30000 / 1001),
			"-y",
			"audio-test.mp4",
		),
		0,
	);
}
