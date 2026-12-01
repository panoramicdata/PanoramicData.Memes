import { cp, mkdir, readFile, writeFile } from "node:fs/promises";
import { build } from "esbuild";
import { zipSync } from "fflate";

export async function buildExtensions() {
	const downloads = "PanoramicData.Memes/wwwroot/downloads";
	await mkdir(downloads, { recursive: true });
	for (const browser of ["chromium", "firefox"]) {
		const directory = "extension/dist/" + browser;
		await mkdir(directory + "/icons", { recursive: true });
		const manifest =
			browser === "firefox" ? "manifest.firefox.json" : "manifest.json";
		await cp("extension/" + manifest, directory + "/manifest.json");
		for (const name of ["content.js", "popup.html", "popup.js"])
			await cp("extension/" + name, directory + "/" + name);
		for (const size of [16, 32, 48, 128])
			await cp(
				"extension/icons/icon-" + size + ".png",
				directory + "/icons/icon-" + size + ".png",
			);
		await cp("licenses/youtubei-MIT.txt", directory + "/LICENSE.txt");
		await build({
			entryPoints: ["extension/background.js"],
			outfile: directory + "/background.js",
			bundle: true,
			format: "esm",
			platform: "browser",
			target: browser === "firefox" ? "firefox140" : "chrome120",
			legalComments: "inline",
		});
		const archive = await extensionArchive(directory);
		await writeFile(
			downloads + "/panoramic-memes-" + browser + ".zip",
			archive,
		);
		if (browser === "chromium")
			await writeFile(downloads + "/youtube-companion.zip", archive);
	}
}

async function extensionArchive(directory) {
	const files = [
		"manifest.json",
		"content.js",
		"popup.html",
		"popup.js",
		"background.js",
		"LICENSE.txt",
		...[16, 32, 48, 128].map((size) => "icons/icon-" + size + ".png"),
	];
	const entries = await Promise.all(
		files.map(async (name) => [
			name,
			new Uint8Array(await readFile(directory + "/" + name)),
		]),
	);
	return zipSync(Object.fromEntries(entries));
}
