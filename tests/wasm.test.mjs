import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { test } from "node:test";
import createCore from "@ffmpeg/core";

test("single-thread WebAssembly encodes captioned GIF and H.264 MP4 output", async () => {
	globalThis.self = {
		location: { href: "https://local.invalid/ffmpeg-core.js" },
	};
	const core = await createCore({
		wasmBinary: await readFile(
			"PanoramicData.Memes/wwwroot/vendor/ffmpeg/core/ffmpeg-core.wasm",
		),
	});
	core.FS.writeFile(
		"DejaVuSans-Bold.ttf",
		await readFile(
			"PanoramicData.Memes/wwwroot/vendor/DejaVuSans-Bold.ttf",
		),
	);
	core.FS.writeFile(
		"caption.srt",
		"1\n00:00:00,000 --> 00:00:01,000\nWebAssembly GIF test\n",
	);
	const exit = core.exec(
		"-f",
		"lavfi",
		"-i",
		"testsrc=size=160x90:rate=5",
		"-t",
		"1",
		"-vf",
		"subtitles=caption.srt:fontsdir=.,scale=160:90",
		"-y",
		"test.gif",
	);
	assert.equal(exit, 0);
	const gif = core.FS.readFile("test.gif");
	assert.equal(new TextDecoder().decode(gif.subarray(0, 6)), "GIF89a");
	assert.equal(gif[6] + gif[7] * 256, 160);
	assert.equal(gif[8] + gif[9] * 256, 90);
	assert.ok(gif.length > 100);
	verifyMp4(core);
});

function verifyMp4(core) {
	core.reset();
	const mp4Exit = core.exec(
		"-f",
		"lavfi",
		"-i",
		"testsrc=size=160x90:rate=5",
		"-t",
		"1",
		"-vf",
		"subtitles=caption.srt:fontsdir=.,scale=160:90",
		"-c:v",
		"libx264",
		"-preset",
		"ultrafast",
		"-pix_fmt",
		"yuv420p",
		"-movflags",
		"+faststart",
		"-y",
		"test.mp4",
	);
	assert.equal(mp4Exit, 0);
	const mp4 = core.FS.readFile("test.mp4");
	assert.equal(new TextDecoder().decode(mp4.subarray(4, 8)), "ftyp");
	assert.ok(mp4.length > 100);
}
