export function playbackShortcut(event, reference, scope) {
	if (
		event.key !== " " ||
		event.ctrlKey ||
		event.metaKey ||
		event.altKey ||
		event.repeat
	)
		return false;
	if (event.target.closest?.("input,textarea,select,[contenteditable]"))
		return false;
	event.preventDefault();
	reference.invokeMethodAsync("TogglePlayback", scope);
	return true;
}
