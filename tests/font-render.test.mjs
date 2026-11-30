import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { test } from "node:test";
import createCore from "@ffmpeg/core";

globalThis.self = {
	location: { href: "https://local.invalid/ffmpeg-core.js" },
};

// Chromium canvas with the bundled DejaVu Sans Bold at 48 CSS pixels:
// White-ink bounds at 240/480/960 output width: 77x18, 154x35, 307x70.
// The managed test checks this ASS fixture against the production generator.
test("encoded caption ink matches the browser preview at three output sizes", async () => {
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
		"caption.ass",
		await readFile("tests/fixtures/font-caption.ass"),
	);
	for (const [width, inkWidth, inkHeight] of [
		[240, 77, 18],
		[480, 154, 35],
		[960, 307, 70],
	]) {
		renderCaption(core, width);
		const ink = inkBounds(core.FS.readFile("caption.raw"), width);
		assert.ok(
			Math.abs(ink.width - inkWidth) <= 2,
			`width at ${width}: ${ink.width}`,
		);
		assert.ok(
			Math.abs(ink.height - inkHeight) <= 2,
			`height at ${width}: ${ink.height}`,
		);
	}
});
function inkBounds(pixels, width) {
	let left = width,
		right = -1,
		top = Infinity,
		bottom = -1;
	for (let offset = 0; offset < pixels.length; offset += 3) {
		if (pixels[offset] < 128) continue;
		const index = offset / 3,
			x = index % width,
			y = Math.floor(index / width);
		left = Math.min(left, x);
		right = Math.max(right, x);
		top = Math.min(top, y);
		bottom = Math.max(bottom, y);
	}
	return { width: right - left + 1, height: bottom - top + 1 };
}

function renderCaption(core, width) {
	const height = (width * 270) / 480;
	core.reset();
	assert.equal(
		core.exec(
			"-f",
			"lavfi",
			"-i",
			`color=black:size=${width}x${Math.round(height)}:rate=1`,
			"-vf",
			"ass=caption.ass:fontsdir=.",
			"-frames:v",
			"1",
			"-f",
			"rawvideo",
			"-pix_fmt",
			"rgb24",
			"-y",
			"caption.raw",
		),
		0,
	);
}
