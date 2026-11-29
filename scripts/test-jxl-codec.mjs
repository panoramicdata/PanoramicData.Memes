import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { pathToFileURL } from "node:url";
import { resolve } from "node:path";

const directory = process.argv[2] ?? "temp/jxl-codec";
const { default: createEncoder } = await import(
	pathToFileURL(resolve(directory, "encoder.js"))
);
const encoder = await createEncoder({
	wasmBinary: await readFile(`${directory}/encoder.wasm`),
});
const loops = process.argv[3] === "once" ? 1 : 0;
const options = [4, 2, 1000, 100];
if (process.argv[3] !== "legacy") options.push(loops);
const animation = encoder._jxl_create(...options);
assert.ok(animation, "Encoder initialised");
const colors = [
	[255, 0, 0],
	[0, 255, 0],
	[0, 0, 255],
];
for (let frame = 0; frame < colors.length; frame++) {
	const pixels = new Uint8Array(4 * 2 * 4);
	for (let pixel = 0; pixel < 8; pixel++)
		pixels.set([...colors[frame], 255], pixel * 4);
	const pointer = encoder._malloc(pixels.length);
	encoder.HEAPU8.set(pixels, pointer);
	assert.equal(
		encoder._jxl_add(
			animation,
			pointer,
			pixels.length,
			(frame + 1) * 100,
			frame === 2 ? 1 : 0,
		),
		1,
	);
	encoder._free(pointer);
}
assert.equal(encoder._jxl_finish(animation), 1);
const bytes = encoder.HEAPU8.slice(
	encoder._jxl_data(animation),
	encoder._jxl_data(animation) + encoder._jxl_size(animation),
);
encoder._jxl_destroy(animation);
const { default: createDecoder } = await import(
	pathToFileURL(resolve(directory, "inspect.js"))
);
const output = [];
const decoder = await createDecoder({
	wasmBinary: await readFile(`${directory}/inspect.wasm`),
	noInitialRun: true,
	noExitRuntime: true,
	print: (text) => output.push(text),
});
decoder.FS.writeFile("animation.jxl", bytes);
assert.equal(decoder.callMain(["animation.jxl"]) ?? 0, 0);
const info = JSON.parse(output.find((line) => line.startsWith("{")));
assert.equal(info.width, 4);
assert.equal(info.height, 2);
assert.equal(info.frames, 3);
assert.equal(info.durationTicks, 600);
assert.equal(info.ticksPerSecond, 1000);
assert.equal(info.loopCount, loops);
assert.deepEqual(info.colors, colors.flat());
console.log(
	`Animated JPEG XL verified: ${info.frames} frames, 0.6 seconds, exact RGB pixels, ${bytes.length} bytes.`,
);
