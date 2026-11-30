import assert from "node:assert/strict";
import { test } from "node:test";
import { followCaptionLists } from "../PanoramicData.Memes/wwwroot/js/caption-follow.js";
test("caption following scrolls only its list to the first current row and leaves manual scrolling alone within that cue", () => {
	let current = { getBoundingClientRect: () => ({ top: 300, bottom: 340 }) };
	const list = {
		clientHeight: 100,
		clientWidth: 200,
		scrollTop: 0,
		getBoundingClientRect: () => ({ top: 100, bottom: 200 }),
		querySelector: () => current,
	};
	globalThis.document = { querySelectorAll: () => [list] };
	followCaptionLists();
	assert.equal(list.scrollTop, 200);
	list.scrollTop = 20;
	followCaptionLists();
	assert.equal(list.scrollTop, 20);
	current = { getBoundingClientRect: () => ({ top: 50, bottom: 90 }) };
	followCaptionLists();
	assert.equal(list.scrollTop, -30);
});
