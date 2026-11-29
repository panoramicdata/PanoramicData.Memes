import assert from "node:assert/strict";
import { test } from "node:test";
import { timelineKey } from "../PanoramicData.Memes/wwwroot/js/timeline-keys.js";

test("timeline shortcuts select boundaries and nudge exact frame counts", () => {
	const calls = [];
	const reference = {
		invokeMethodAsync: (...args) => {
			calls.push(args);
			return Promise.resolve();
		},
	};
	for (const [key, shiftKey] of [
		["[", false],
		["]", false],
		["ArrowLeft", false],
		["ArrowRight", true],
	]) {
		let prevented = false;
		assert.equal(
			timelineKey(
				{ key, shiftKey, preventDefault: () => (prevented = true) },
				reference,
			),
			true,
		);
		assert.equal(prevented, true);
	}
	assert.deepEqual(calls, [
		["SelectClipHandle", "in"],
		["SelectClipHandle", "out"],
		["NudgeClipHandle", -1],
		["NudgeClipHandle", 10],
	]);
	assert.equal(timelineKey({ key: "a" }, reference), false);
});

test("caption shortcuts target caption handles and never change the video range", () => {
	const calls = [];
	const reference = { invokeMethodAsync: (...args) => calls.push(args) };
	for (const [key, shiftKey] of [
		["[", false],
		["]", false],
		["ArrowLeft", true],
		["ArrowRight", false],
	]) {
		assert.equal(
			timelineKey(
				{ key, shiftKey, preventDefault() {} },
				reference,
				"caption",
			),
			true,
		);
	}
	assert.deepEqual(calls, [
		["SelectCaptionHandle", "in"],
		["SelectCaptionHandle", "out"],
		["NudgeCaptionHandle", -10],
		["NudgeCaptionHandle", 1],
	]);
});
