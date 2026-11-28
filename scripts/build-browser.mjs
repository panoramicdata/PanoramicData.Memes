import { cp, mkdir, readFile, writeFile } from "node:fs/promises";
import { build } from "esbuild";

const vendor = "PanoramicData.Memes/wwwroot/vendor/ffmpeg";
await mkdir(vendor, { recursive: true });
await cp("node_modules/@ffmpeg/ffmpeg/dist/esm", `${vendor}/wrapper`, {
	recursive: true,
});
await cp("node_modules/@ffmpeg/core/dist/esm", `${vendor}/core`, {
	recursive: true,
});
await mkdir("extension/dist", { recursive: true });
await cp("licenses", `${vendor}/licenses`, { recursive: true });
await cp("licenses/youtubei-MIT.txt", "extension/dist/LICENSE.txt");
for (const name of ["manifest.json", "content.js", "popup.html"])
	await cp(`extension/${name}`, `extension/dist/${name}`);
await build({
	entryPoints: ["extension/background.js"],
	outfile: "extension/dist/background.js",
	bundle: true,
	format: "esm",
	platform: "browser",
	target: "chrome120",
	legalComments: "external",
});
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
