let current;
export function clearPadding() {
	current = undefined;
}
export function paddingActive() {
	return current !== undefined;
}
export function setPadding(position, playing, limit, now = performance.now()) {
	current = { position, playing, limit, since: now };
}
export function paddingState(now = performance.now()) {
	if (!current) return null;
	const position = Math.min(
		current.limit,
		current.position + (current.playing ? (now - current.since) / 1000 : 0),
	);
	return {
		position,
		playing: current.playing,
		done: position >= current.limit,
	};
}
export function pausePadding(now = performance.now()) {
	if (!current) return;
	current.position = paddingState(now).position;
	current.playing = false;
}
export function resumePadding(now = performance.now()) {
	if (!current) return;
	current.position = paddingState(now).position;
	current.since = now;
	current.playing = true;
}
