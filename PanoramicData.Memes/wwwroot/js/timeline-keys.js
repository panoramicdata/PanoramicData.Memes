export function timelineKey(event, reference) {
	const selection = { "[": "in", "]": "out" }[event.key];
	if (selection) {
		reference.invokeMethodAsync("SelectClipHandle", selection);
		globalThis.document
			?.querySelector(
				selection === "in"
					? "#clip-range .handle.start"
					: "#clip-range .handle.end",
			)
			?.focus({ preventScroll: true });
	} else if (event.key === "ArrowLeft" || event.key === "ArrowRight")
		reference.invokeMethodAsync(
			"NudgeClipHandle",
			(event.key === "ArrowLeft" ? -1 : 1) * (event.shiftKey ? 10 : 1),
		);
	else return false;
	event.preventDefault();
	return true;
}
