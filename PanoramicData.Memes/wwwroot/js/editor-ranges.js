import { seekTimelineTrack } from "./timeline-seek.js";
import { followCaptionLists } from "./caption-follow.js";
import { playbackShortcut } from "./playback-keys.js";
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
let playbackScope = "source";
export function initialiseRanges(dotnet, fail) {
	onError = fail;
	reference = dotnet;
	installMarkShortcuts();
	observeRanges();
	handleSelection = (event) => {
		const transport = event.target.closest?.("[data-playback]");
		if (transport) playbackScope = transport.dataset.playback;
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
		if (ignoreTimelineKey(event)) return;
		if (playbackShortcut(event, reference, playbackScope)) return;
		if (timelineKey(event, reference, timelineScope)) return;
		const operation = markShortcut(event.key, timelineScope);
		if (!operation) return;
		event.preventDefault();
		reference?.invokeMethodAsync(operation).catch(onError);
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
		],
	});
	observe();
}

export function disposeRanges() {
	document.removeEventListener("keydown", keyHandler);
	document.removeEventListener("pointerdown", handleSelection, true);
	document.removeEventListener("focusin", handleSelection);
	resizeObserver?.disconnect();
	mutationObserver?.disconnect();
	reference = undefined;
}
