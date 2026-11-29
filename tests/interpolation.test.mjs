import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { test } from "node:test";
import createCore from "@ffmpeg/core";
import { frameRateFilter } from "../PanoramicData.Memes/wwwroot/js/frame-rate.js";

test("real WASM interpolation synthesises intermediate frames instead of repeating input frames", async () => {
	globalThis.self = {
		location: { href: "https://local.invalid/ffmpeg-core.js" },
	};
	const core = await createCore({
		wasmBinary: await readFile(
			"PanoramicData.Memes/wwwroot/vendor/ffmpeg/core/ffmpeg-core.wasm",
		),
	});
	const distinct = [];
	for (const interpolation of [0, 1, 2]) {
		core.reset();
		const code = core.exec(
			"-f",
			"lavfi",
			"-i",
			"testsrc2=size=32x32:rate=4",
			"-vf",
			frameRateFilter({ start: 0, end: 1, interpolation }, 16),
			"-t",
			"1",
			"-pix_fmt",
			"rgba",
			"-f",
			"rawvideo",
			"-y",
			"frames.rgba",
		);
		assert.equal(code, 0);
		const bytes = core.FS.readFile("frames.rgba");
		assert.ok(bytes.length >= 14 * 32 * 32 * 4);
		distinct.push(distinctFrames(bytes));
	}
	assert.ok(
		distinct[1] > distinct[0],
		"blending creates additional distinct frames",
	);
	assert.ok(
		distinct[2] > distinct[0],
		"motion interpolation creates additional distinct frames",
	);
	assert.throws(
		() => frameRateFilter({ interpolation: 99 }, 15),
		/supported/,
	);
});

function distinctFrames(bytes) {
	const frames = new Set();
	for (let i = 0; i < bytes.length; i += 32 * 32 * 4)
		frames.add(
			Buffer.from(bytes.subarray(i, i + 32 * 32 * 4)).toString("base64"),
		);
	return frames.size;
}
