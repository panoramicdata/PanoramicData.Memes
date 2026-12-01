import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import vm from "node:vm";
import { test } from "node:test";
import { unzipSync } from "fflate";
import { build } from "esbuild";
import { buildExtensions } from "../scripts/build-extension.mjs";

test("developer archives use the right browser background and contain every declared asset", async () => {
	await buildExtensions();
	const names = [];
	for (const browser of ["chromium", "firefox"]) {
		const bytes = await readFile(
			"PanoramicData.Memes/wwwroot/downloads/panoramic-memes-" +
				browser +
				".zip",
		);
		const archive = unzipSync(bytes);
		const manifest = JSON.parse(
			new TextDecoder().decode(archive["manifest.json"]),
		);
		assert.equal(manifest.name, "Panoramic Memes");
		assert.equal(manifest.version, "0.2.0");
		assert.equal(manifest.manifest_version, 3);
		for (const icon of Object.values(manifest.icons))
			assert.ok(archive[icon]);
		assert.deepEqual(manifest.permissions, [
			"declarativeNetRequestWithHostAccess",
		]);
		assert.equal(manifest.content_scripts[0].matches.length, 2);
		names.push(manifest.background);
		if (browser === "firefox") assertFirefoxManifest(manifest);
	}
	assert.deepEqual(names, [
		{ service_worker: "background.js", type: "module" },
		{ scripts: ["background.js"], type: "module" },
	]);
	assert.deepEqual(
		await readFile(
			"PanoramicData.Memes/wwwroot/downloads/youtube-companion.zip",
		),
		await readFile(
			"PanoramicData.Memes/wwwroot/downloads/panoramic-memes-chromium.zip",
		),
	);
});

test("Firefox bridge clones page responses and retains origin and cancellation guards", async () => {
	const replies = [];
	let listener;
	let cloned = 0;
	let disconnected = 0;
	const window = {
		addEventListener: (_, handler) => (listener = handler),
		postMessage: (value) => replies.push(value),
	};
	const port = {
		onMessage: { addListener() {} },
		onDisconnect: { addListener() {} },
		postMessage() {},
		disconnect() {
			disconnected++;
		},
	};
	const context = {
		window,
		location: { origin: "https://memes.panoramicdata.com" },
		browser: { runtime: { connect: () => port } },
		cloneInto: (value) => {
			cloned++;
			return structuredClone(value);
		},
	};
	vm.runInNewContext(await readFile("extension/content.js", "utf8"), context);
	const send = (operation, origin = context.location.origin) =>
		listener({
			origin,
			source: window,
			data: {
				protocol: "panoramic-memes-v1",
				direction: "request",
				id: "request",
				operation,
				videoId: "3TNpOD6bov8",
			},
		});
	send("hello", "https://untrusted.example");
	assert.equal(replies.length, 0);
	send("hello");
	assert.equal(replies[0].result.version, "0.2.0");
	assert.equal(cloned, 1);
	send("info");
	send("cancel");
	assert.equal(disconnected, 1);
});

test("both background APIs scope metadata rules to their real origin and reject foreign callers", async () => {
	const bundle = await build({
		entryPoints: ["extension/background.js"],
		bundle: true,
		write: false,
		format: "iife",
		plugins: [mockYouTube()],
	});
	for (const [namespace, origin] of [
		["browser", "moz-extension://550e8400-e29b-41d4-a716-446655440000/"],
		["chrome", "chrome-extension://abcdefghijklmnop/"],
	]) {
		const fixture = backgroundFixture(namespace, origin);
		vm.runInNewContext(bundle.outputFiles[0].text, fixture.context);
		await fixture.request("https://foreign.example/");
		assert.equal(fixture.rules.length, 0);
		assert.match(fixture.replies[0].error, /only serves/);
		await fixture.request("https://memes.panoramicdata.com/");
		assert.equal(fixture.replies[1].result.title, "Fixture");
		assert.equal(
			fixture.rules[0].addRules[0].condition.initiatorDomains[0],
			new URL(origin).hostname,
		);
	}
});

function mockYouTube() {
	return {
		name: "offline-youtube",
		setup(builder) {
			builder.onResolve({ filter: /^youtubei\.js\/web$/ }, () => ({
				path: "fixture",
				namespace: "mock",
			}));
			builder.onLoad({ filter: /.*/, namespace: "mock" }, () => ({
				contents:
					'export const Innertube={create:async()=>({getBasicInfo:async()=>({basic_info:{title:"Fixture",duration:10},streaming_data:{formats:[{has_video:true,width:640,height:360,mime_type:"video/mp4",url:"https://r1.googlevideo.com/video"}]}})})};',
			}));
		},
	};
}

function backgroundFixture(namespace, origin) {
	let connect;
	const rules = [],
		replies = [];
	const api = {
		runtime: {
			getURL: () => origin,
			onConnect: { addListener: (handler) => (connect = handler) },
		},
		declarativeNetRequest: {
			updateDynamicRules: async (value) => rules.push(value),
		},
	};
	const fixture = {
		rules,
		replies,
		context: { [namespace]: api, URL, AbortController },
		async request(sender) {
			let receive;
			connect({
				name: "panoramic-memes-v1",
				sender: { url: sender },
				onDisconnect: { addListener() {} },
				onMessage: { addListener: (handler) => (receive = handler) },
				postMessage: (value) => replies.push(value),
			});
			await receive({ operation: "info", videoId: "3TNpOD6bov8" });
		},
	};
	return fixture;
}

test("popup requests only declared hosts and reports granted, refused and failed access", async () => {
	const script = await readFile("extension/popup.js", "utf8");
	for (const outcome of [true, false, new Error("Access denied")]) {
		let click;
		const button = { addEventListener: (_, handler) => (click = handler) };
		const status = {};
		const origins = ["https://www.youtube.com/*"];
		const api = {
			runtime: { getManifest: () => ({ host_permissions: origins }) },
			permissions: {
				contains: async () => false,
				request: async (details) => {
					assert.deepEqual(details.origins, origins);
					if (outcome instanceof Error) throw outcome;
					return outcome;
				},
			},
		};
		vm.runInNewContext(script, {
			browser: api,
			document: {
				querySelector: (selector) =>
					selector === "#enable-access" ? button : status,
			},
		});
		await new Promise((resolve) => setImmediate(resolve));
		assert.equal(button.hidden, false);
		await click();
		assert.equal(button.hidden, outcome === true);
		assert.match(
			status.textContent,
			outcome === true
				? /enabled/
				: outcome === false
					? /not enabled/
					: /Access denied/,
		);
	}
});

function assertFirefoxManifest(manifest) {
	assert.deepEqual(manifest.content_scripts[0].include_globs, [
		"https://memes.panoramicdata.com/*",
		"http://localhost:5187/*",
	]);
	assert.ok(
		manifest.content_scripts[0].matches.includes("http://localhost/*"),
	);
	assert.equal(
		manifest.browser_specific_settings.gecko.id,
		"panoramic-memes@panoramicdata.com",
	);
}
