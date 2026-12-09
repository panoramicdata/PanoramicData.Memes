export function timelinePoint(clientX, bounds, min, max) {
	const width = Math.max(1, bounds.width - 12);
	const fraction = Math.max(
		0,
		Math.min(1, (clientX - bounds.left - 6) / width),
	);
	const value = min + fraction * (max - min);
	return min === 1 ? Math.round(value) : value;
}
export function selectionMethod(scope, eventType) {
	if (scope === "caption") return "SelectCaptionHandle";
	return eventType === "pointerdown" ? "PickClipHandle" : "SelectClipHandle";
}
export function seekTimelineTrack(event, reference) {
	if (event.button !== 0 || event.target.closest?.(".handle")) return false;
	const range = event.target.closest?.("#clip-range, #caption-range");
	if (!range) return false;
	const svg = range.querySelector("svg");
	if (!svg) return false;
	const min = Number(range.dataset.min ?? 0);
	const max = Number(range.dataset.max);
	if (!Number.isFinite(max)) return false;
	const value = timelinePoint(
		event.clientX,
		svg.getBoundingClientRect(),
		min,
		max,
	);
	event.preventDefault();
	event.stopPropagation();
	range.tabIndex = 0;
	range.focus({ preventScroll: true });
	const scope = range.id === "clip-range" ? "video" : "caption";
	reference.invokeMethodAsync("SeekTimeline", scope, value).catch(() => {});
	return true;
}
