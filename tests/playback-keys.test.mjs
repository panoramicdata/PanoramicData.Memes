import assert from "node:assert/strict";
import { test } from "node:test";
import { playbackShortcut } from "../PanoramicData.Memes/wwwroot/js/playback-keys.js";
test("Space toggles the focused transport without consuming text entry or browser shortcuts", () => {
	const calls = [];
	const reference = { invokeMethodAsync: (...args) => calls.push(args) };
	const event = {
		key: " ",
		target: { closest: () => null },
		preventDefault() {
			this.prevented = true;
		},
	};
	assert.equal(playbackShortcut(event, reference, "output"), true);
	assert.deepEqual(calls, [["TogglePlayback", "output"]]);
	assert.equal(event.prevented, true);
	assert.equal(
		playbackShortcut(
			{ ...event, target: { closest: () => ({}) } },
			reference,
			"source",
		),
		false,
	);
	assert.equal(
		playbackShortcut({ ...event, ctrlKey: true }, reference, "source"),
		false,
	);
	assert.equal(
		playbackShortcut({ ...event, repeat: true }, reference, "source"),
		false,
	);
	assert.equal(calls.length, 1);
});
