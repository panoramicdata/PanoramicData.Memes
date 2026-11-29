export function timelineKey(event, reference, scope = "video") {
	const caption = scope === "caption";
	const id = caption ? "caption-range" : "clip-range";
	const selection = { "[": "in", "]": "out" }[event.key];
	if (selection) {
		reference.invokeMethodAsync(
			caption ? "SelectCaptionHandle" : "SelectClipHandle",
			selection,
		);
		globalThis.document
			?.querySelector(
				selection === "in"
					? "#" + id + " .handle.start"
					: "#" + id + " .handle.end",
			)
			?.focus({ preventScroll: true });
	} else if (event.key === "ArrowLeft" || event.key === "ArrowRight")
		reference.invokeMethodAsync(
			caption ? "NudgeCaptionHandle" : "NudgeClipHandle",
			(event.key === "ArrowLeft" ? -1 : 1) * (event.shiftKey ? 10 : 1),
		);
	else return false;
	event.preventDefault();
	return true;
}
