import assert from "node:assert/strict";
import { test } from "node:test";
import {
	timelinePoint,
	seekTimelineTrack,
	selectionMethod,
} from "../PanoramicData.Memes/wwwroot/js/timeline-seek.js";
test("clicking a video boundary picks it, focusing it only selects it", () => {
	assert.equal(selectionMethod("video", "pointerdown"), "PickClipHandle");
	assert.equal(selectionMethod("video", "focusin"), "SelectClipHandle");
	assert.equal(selectionMethod("caption", "pointerdown"), "SelectCaptionHandle");
});
test("track points account for handle padding and choose the nearest actual frame", () => {
	const bounds = { left: 100, width: 112 };
	assert.equal(timelinePoint(106, bounds, 1, 101), 1);
	assert.equal(timelinePoint(156, bounds, 1, 101), 51);
	assert.equal(timelinePoint(206, bounds, 1, 101), 101);
	assert.equal(timelinePoint(96, bounds, 1, 101), 1);
	assert.equal(timelinePoint(216, bounds, 1, 101), 101);
	assert.equal(timelinePoint(156, bounds, 0, 12), 6);
});
test("clicking a video or caption track seeks without invoking boundary changes", () => {
	for (const id of ["clip-range", "caption-range"]) {
		const calls = [];
		const reference = {
			invokeMethodAsync: (...args) => {
				calls.push(args);
				return Promise.resolve();
			},
		};
		const range = {
			id,
			dataset: { min: "1", max: "101" },
			querySelector: () => ({
				getBoundingClientRect: () => ({ left: 100, width: 112 }),
			}),
			focus() {},
		};
		let stopped = false;
		const event = {
			button: 0,
			clientX: 156,
			target: {
				closest: (selector) => (selector === ".handle" ? null : range),
			},
			preventDefault() {},
			stopPropagation() {
				stopped = true;
			},
		};
		assert.equal(seekTimelineTrack(event, reference), true);
		assert.equal(stopped, true);
		assert.deepEqual(calls, [
			["SeekTimeline", id === "clip-range" ? "video" : "caption", 51],
		]);
	}
});
test("handle dragging and right clicks keep their existing behavior", () => {
	const reference = {
		invokeMethodAsync: () => {
			throw new Error("Unexpected seek");
		},
	};
	assert.equal(
		seekTimelineTrack(
			{ button: 0, target: { closest: () => ({}) } },
			reference,
		),
		false,
	);
	assert.equal(seekTimelineTrack({ button: 2 }, reference), false);
});
