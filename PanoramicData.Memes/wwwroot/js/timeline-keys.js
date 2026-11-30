const timelines = {
	video: {
		select: "SelectClipHandle",
		nudge: "NudgeClipHandle",
		id: "clip-range",
		marks: { i: "MarkClipIn", o: "MarkClipOut" },
	},
	caption: {
		select: "SelectCaptionHandle",
		nudge: "NudgeCaptionHandle",
		id: "caption-range",
		marks: { i: "MarkCaptionIn", o: "MarkCaptionOut" },
	},
};

export function timelineKey(event, reference, scope = "video") {
	const target = timelines[scope] ?? timelines.video;
	const selection = { "[": "in", "]": "out", "{": "in", "}": "out" }[
		event.key
	];
	if (selection) {
		reference.invokeMethodAsync(target.select, selection);
		focusHandle(target.id, selection);
	} else if (event.key === "ArrowLeft" || event.key === "ArrowRight") {
		reference.invokeMethodAsync(target.nudge, frameStep(event));
	} else return false;
	event.preventDefault();
	return true;
}

function focusHandle(id, selection) {
	const handle = selection === "in" ? "start" : "end";
	globalThis.document
		?.querySelector("#" + id + " .handle." + handle)
		?.focus({ preventScroll: true });
}

function frameStep(event) {
	return (event.key === "ArrowLeft" ? -1 : 1) * (event.altKey ? 10 : 1);
}

export function markShortcut(key, scope) {
	return (timelines[scope] ?? timelines.video).marks[key.toLowerCase()];
}

export function ignoreTimelineKey(event) {
	if (event.ctrlKey || event.metaKey || event.repeat) return true;
	return editingText(event.target);
}

function editingText(target) {
	return (
		!!target.closest?.("input,textarea,select,[contenteditable]") &&
		!target.closest?.(".frame-fields input")
	);
}
