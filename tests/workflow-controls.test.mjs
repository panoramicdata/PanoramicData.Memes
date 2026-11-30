import assert from "node:assert/strict";
import { test } from "node:test";
import { workflowShortcut } from "../PanoramicData.Memes/wwwroot/js/workflow-keys.js";
import { captionDragValue } from "../PanoramicData.Memes/wwwroot/js/caption-drag.js";
test("transport shortcuts default right and Shift mirrors them on the source", () => {
	const calls = [];
	const reference = {
		invokeMethodAsync: (...args) => {
			calls.push(args);
			return Promise.resolve();
		},
	};
	for (const shiftKey of [false, true]) {
		for (const key of [" ", "Home", "End", ",", ".", "j", "l"]) {
			assert.equal(
				workflowShortcut(
					{
						key,
						shiftKey,
						target: { closest: () => null },
						preventDefault() {},
					},
					reference,
				),
				true,
			);
		}
	}
	assert.deepEqual(
		calls.slice(0, 7).map((c) => c[1]),
		Array(7).fill("output"),
	);
	assert.deepEqual(
		calls.slice(7).map((c) => c[1]),
		Array(7).fill("source"),
	);
	assert.equal(
		workflowShortcut(
			{ key: " ", target: { closest: () => ({}) } },
			reference,
		),
		false,
	);
	assert.equal(
		workflowShortcut({ key: "Home", ctrlKey: true, target: {} }, reference),
		false,
	);
});
test("custom caption width handles keep the opposite edge fixed for each alignment", () => {
	for (const horizontal of [0, 0.5, 1]) {
		const start = { x: 50, y: 50, width: 60, padding: 0, horizontal };
		const left = 50 - horizontal * 60;
		const right = left + 60;
		const value = captionDragValue(start, "left", 10, 0);
		assert.equal(value.width, 50);
		assert.equal(value.x + (1 - horizontal) * value.width, right);
		const other = captionDragValue(start, "right", -10, 0);
		assert.equal(other.x - horizontal * other.width, left);
	}
	const start = { x: 50, y: 50, width: 60, padding: 5, horizontal: 0.5 };
	const moved = captionDragValue(start, "anchor", 9, -9);
	assert.equal(moved.x, 60);
	assert.equal(moved.y, 40);
	assert.equal(moved.width, 60);
});
