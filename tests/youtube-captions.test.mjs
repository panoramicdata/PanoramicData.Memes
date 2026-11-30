import assert from "node:assert/strict";
import { test } from "node:test";
import {
	setYouTubeCaptions,
	syncYouTubeCaptions,
} from "../PanoramicData.Memes/wwwroot/js/youtube-captions.js";
import { captionActionShortcut } from "../PanoramicData.Memes/wwwroot/js/workflow-keys.js";
test("source captions toggle native modules without seeking and API changes preserve the preference", () => {
	const calls = [];
	let loaded = true;
	const player = {
		getOptions: () => (loaded ? ["captions"] : []),
		loadModule: (module) => {
			calls.push(["load", module]);
			loaded = true;
		},
		unloadModule: (module) => {
			calls.push(["unload", module]);
			loaded = false;
		},
		seekTo: () => assert.fail("Caption toggles must not seek"),
	};
	assert.equal(setYouTubeCaptions(player, false), true);
	assert.equal(syncYouTubeCaptions(player, true), true);
	assert.deepEqual(calls, [["unload", "captions"]]);
	assert.equal(setYouTubeCaptions(player, true), true);
	syncYouTubeCaptions(player, false);
	assert.deepEqual(calls, [
		["unload", "captions"],
		["load", "captions"],
	]);
	loaded = false;
	syncYouTubeCaptions(player, false);
	assert.deepEqual(calls.at(-1), ["load", "captions"]);
});
test("unavailable or failing caption APIs return an honest failure", () => {
	assert.equal(setYouTubeCaptions(undefined, true), false);
	assert.equal(setYouTubeCaptions({}, true), false);
	assert.equal(
		setYouTubeCaptions(
			{
				loadModule() {
					throw new Error("Unavailable");
				},
				getOptions: () => [],
			},
			true,
		),
		false,
	);
});
test("Shift+C toggles source CC while browser and typing shortcuts stay separate", () => {
	let clicks = 0;
	const button = { click: () => clicks++, disabled: false };
	globalThis.document = {
		querySelector: (selector) =>
			selector === "#source-captions-toggle" ? button : null,
	};
	assert.equal(
		captionActionShortcut({
			key: "C",
			shiftKey: true,
			preventDefault() {},
		}),
		true,
	);
	assert.equal(clicks, 1);
	assert.equal(
		captionActionShortcut({
			key: "c",
			shiftKey: false,
			preventDefault() {},
		}),
		false,
	);
	button.disabled = true;
	assert.equal(
		captionActionShortcut({
			key: "C",
			shiftKey: true,
			preventDefault() {},
		}),
		false,
	);
});
