import { cp, mkdir, readFile, writeFile } from "node:fs/promises";
import { buildExtensions } from "./build-extension.mjs";

await cp(
	"node_modules/bootstrap/dist/css/bootstrap.min.css",
	"PanoramicData.Memes/wwwroot/vendor/bootstrap.min.css",
);
await cp("node_modules/bootstrap/LICENSE", "licenses/bootstrap-MIT.txt");

const jxl = "PanoramicData.Memes/wwwroot/vendor/jxl";
await mkdir(jxl, { recursive: true });
for (const name of [
	"encoder.js",
	"encoder.wasm",
	"libjxl-commit.txt",
	"licenses",
])
	await cp(`temp/jxl-codec/${name}`, `${jxl}/${name}`, { recursive: true });

await cp("temp/jxl-codec/encoder.js", `${jxl}/encoder-loops1.js`);
await cp("temp/jxl-codec/encoder.wasm", `${jxl}/encoder-loops1.wasm`);

const vendor = "PanoramicData.Memes/wwwroot/vendor/ffmpeg";
await mkdir(vendor, { recursive: true });
await cp("node_modules/@ffmpeg/ffmpeg/dist/esm", `${vendor}/wrapper`, {
	recursive: true,
});
await cp("node_modules/@ffmpeg/core/dist/esm", `${vendor}/core`, {
	recursive: true,
});
await cp("licenses", `${vendor}/licenses`, { recursive: true });
await buildExtensions();
for (const [name, directory] of [
	["ffmpeg", "@ffmpeg/ffmpeg"],
	["ffmpeg-core", "@ffmpeg/core"],
	["youtubei", "youtubei.js"],
]) {
	const text = await readFile(
		`node_modules/${directory}/package.json`,
		"utf8",
	);
	await writeFile(`${vendor}/${name}-package.json`, text);
}
