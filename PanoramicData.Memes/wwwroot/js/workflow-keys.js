const actions = {
	" ": "play",
	Home: "start",
	End: "end",
	",": "back",
	".": "forward",
	j: "back-ten",
	l: "forward-ten",
};
export function workflowShortcut(event, reference) {
	if (ignoreWorkflowKey(event)) return false;
	const scope = event.shiftKey ? "source" : "output";
	const key = event.key.length === 1 ? event.key.toLowerCase() : event.key;
	const action = actions[key] ?? { "<": "back", ">": "forward" }[key];
	if (!action || event.altKey) return false;
	event.preventDefault();
	reference
		.invokeMethodAsync("TransportShortcut", scope, action)
		.catch(() => {});
	return true;
}
export function captionActionShortcut(event) {
	if (event.altKey) return false;
	const selectors = {
		"Shift+c": "#source-captions-toggle",
		r: "#preview-loop",
		n: ".caption-actions button",
		d: ".caption-table tr.active .clone-caption",
		Delete: ".caption-table tr.active [aria-label='Remove caption']",
		f: "#source-caption-search",
	};
	const key =
		(event.shiftKey ? "Shift+" : "") +
		(event.key.length === 1 ? event.key.toLowerCase() : event.key);
	const target = document.querySelector(selectors[key] ?? ":not(*)");
	if (!target || target.disabled) return false;
	event.preventDefault();
	if (key === "f") target.focus();
	else target.click();
	return true;
}

function ignoreWorkflowKey(event) {
	return (
		event.ctrlKey ||
		event.metaKey ||
		event.repeat ||
		!!event.target.closest?.("input,textarea,select,[contenteditable]")
	);
}
