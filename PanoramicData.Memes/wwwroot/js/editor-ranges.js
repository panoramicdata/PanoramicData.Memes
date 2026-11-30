import { seekTimelineTrack } from "./timeline-seek.js";
import { followCaptionLists } from "./caption-follow.js";
import { workflowShortcut, captionActionShortcut } from "./workflow-keys.js";
import {
	initialiseShortcutHints,
	disposeShortcutHints,
	shortcutHintKey,
} from "./shortcut-hints.js";
import {
	initialiseCaptionDragging,
	disposeCaptionDragging,
	captionHandleKey,
	positionCaptionHandles,
} from "./caption-drag.js";
import {
	timelineKey,
	markShortcut,
	ignoreTimelineKey,
} from "./timeline-keys.js";
import { decorateHandles } from "./range-accessibility.js";
let reference,
	resizeObserver,
	mutationObserver,
	keyHandler,
	handleSelection,
	onError;
let timelineScope = "video";

export function initialiseRanges(dotnet, fail) {
	onError = fail;
	reference = dotnet;
	initialiseShortcutHints();
	initialiseCaptionDragging(dotnet);
	installMarkShortcuts();
	observeRanges();
	handleSelection = (event) => {
		const scope = event.target.closest?.("[data-timeline]");
		if (scope) timelineScope = scope.dataset.timeline;
		const handle = event.target.closest?.(
			"#clip-range .handle, #caption-range .handle",
		);
		if (event.type === "pointerdown" && seekTimelineTrack(event, reference))
			return;
		if (handle) {
			handle.focus({ preventScroll: true });
			reference.invokeMethodAsync(
				timelineScope === "caption"
					? "SelectCaptionHandle"
					: "SelectClipHandle",
				handle.classList.contains("start") ? "in" : "out",
			);
		}
	};
	document.addEventListener("pointerdown", handleSelection, true);
	document.addEventListener("focusin", handleSelection);
}

function installMarkShortcuts() {
	keyHandler = (event) => {
		if (captionHandleKey(event, reference) || shortcutHintKey(event))
			return;
		if (ignoreTimelineKey(event)) return;
		if (workflowShortcut(event, reference) || captionActionShortcut(event))
			return;
		const scope = event.shiftKey ? "video" : "caption";
		if (timelineKey(event, reference, scope)) return;
		invokeMark(event, scope);
	};
	document.addEventListener("keydown", keyHandler);
}

function observeRanges() {
	resizeObserver = new ResizeObserver((entries) => {
		for (const entry of entries) {
			const kind = entry.target.id === "clip-range" ? "clip" : "caption";
			reference?.invokeMethodAsync(
				"RangeWidthChanged",
				kind,
				Math.max(100, entry.contentRect.width),
			);
		}
	});
	const observe = () => {
		followCaptionLists();
		positionCaptionHandles();
		for (const id of ["clip-range", "caption-range"]) {
			const element = document.getElementById(id);
			if (element && !element.dataset.observed) {
				element.dataset.observed = "true";
				resizeObserver.observe(element);
			}
			if (element) decorateHandles(element);
		}
	};
	mutationObserver = new MutationObserver(observe);
	mutationObserver.observe(document.getElementById("app"), {
		childList: true,
		subtree: true,
		attributes: true,
		attributeFilter: [
			"data-in",
			"data-out",
			"data-max",
			"data-current",
			"data-follow",
			"data-x",
			"data-y",
			"data-width",
			"data-padding",
			"data-horizontal",
			"data-vertical",
		],
	});
	observe();
}

export function disposeRanges() {
	disposeShortcutHints();
	disposeCaptionDragging();
	document.removeEventListener("keydown", keyHandler);
	document.removeEventListener("pointerdown", handleSelection, true);
	document.removeEventListener("focusin", handleSelection);
	resizeObserver?.disconnect();
	mutationObserver?.disconnect();
	reference = undefined;
}

function handledKey(event) {
	return (
		captionHandleKey(event, reference) ||
		shortcutHintKey(event) ||
		ignoreTimelineKey(event)
	);
}
function invokeMark(event, scope) {
	const operation = markShortcut(event.key, scope);
	if (event.altKey || !operation) return;
	event.preventDefault();
	reference?.invokeMethodAsync(operation).catch(onError);
}
