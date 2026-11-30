let controls = [],
	layer,
	sequence,
	visible = false,
	observer,
	hover,
	leave,
	focus,
	blur,
	refresh;
const targets = "button,input,select,textarea,a[href],summary";
function fields() {
	return [
		...document.querySelectorAll(
			".workspace " + targets.split(",").join(",.workspace "),
		),
	].filter((element) => !element.disabled && element.getClientRects().length);
}
function showHints(show) {
	visible = show;
	document.documentElement.dataset.shortcutHints = String(show);
	layer?.remove();
	if (!show) return;
	controls = fields();
	layer = document.createElement("div");
	layer.className = "shortcut-labels";
	controls.forEach(addLabel);
	document.body.append(layer);
}
function addLabel(element, index) {
	const bounds = element.getBoundingClientRect();
	if (
		bounds.bottom < 0 ||
		bounds.top > innerHeight ||
		bounds.right < 0 ||
		bounds.left > innerWidth
	)
		return;
	const badge = document.createElement("span");
	badge.className = "shortcut-label";
	badge.textContent = knownLabel(element) ?? "G" + (index + 1);
	badge.style.left =
		Math.max(0, Math.min(innerWidth - 34, bounds.left)) + "px";
	badge.style.top = Math.max(0, bounds.top - 8) + "px";
	layer.append(badge);
}
export function initialiseShortcutHints() {
	hover = (event) => {
		if (event.target.closest?.(".shortcut-help")) showHints(true);
	};
	leave = (event) => {
		if (
			event.target.closest?.(".shortcut-help") &&
			!event.relatedTarget?.closest?.(".shortcut-help")
		)
			showHints(false);
	};
	focus = hover;
	blur = leave;
	refresh = () => {
		if (visible) showHints(true);
	};
	document.addEventListener("pointerover", hover);
	document.addEventListener("pointerout", leave);
	document.addEventListener("focusin", focus);
	document.addEventListener("focusout", blur);
	window.addEventListener("resize", refresh);
	document.addEventListener("scroll", refresh, true);
	observer = new MutationObserver(refresh);
	observer.observe(document.getElementById("app"), {
		childList: true,
		subtree: true,
	});
}
function activate() {
	const target = controls[Number(sequence) - 1];
	sequence = undefined;
	showHints(false);
	if (!target || target.disabled) return;
	if (target.matches("input,textarea,select")) {
		target.focus();
		target.select?.();
	} else target.click();
}
export function shortcutHintKey(event) {
	if (event.key === "Escape") {
		sequence = undefined;
		showHints(false);
		return false;
	}
	if (ignoreHintKey(event)) return false;
	if (event.key === "?") {
		showHints(!visible);
		event.preventDefault();
		return true;
	}
	if (event.key.toLowerCase() === "g") {
		sequence = "";
		showHints(true);
		event.preventDefault();
		return true;
	}
	if (sequence === undefined) return false;
	if (/^\d$/.test(event.key)) sequence += event.key;
	else if (event.key === "Enter") activate();
	else {
		sequence = undefined;
		showHints(false);
		return false;
	}
	event.preventDefault();
	return true;
}
export function disposeShortcutHints() {
	observer?.disconnect();
	document.removeEventListener("pointerover", hover);
	document.removeEventListener("pointerout", leave);
	document.removeEventListener("focusin", focus);
	document.removeEventListener("focusout", blur);
	window.removeEventListener("resize", refresh);
	document.removeEventListener("scroll", refresh, true);
	sequence = undefined;
	showHints(false);
}

function ignoreHintKey(event) {
	return (
		event.ctrlKey ||
		event.metaKey ||
		event.altKey ||
		!!event.target.closest?.("input,textarea,select,[contenteditable]")
	);
}

function knownLabel(element) {
	const action = [...element.classList].find((name) =>
		/^(?:source|output)-(?:start|end|back-ten|forward-ten|back|forward|play)$/.test(
			name,
		),
	);
	if (action) {
		const prefix = action.startsWith("source-") ? "Shift+" : "";
		const key = action.replace(/^(?:source|output)-/, "");
		return (
			prefix +
			{
				start: "Home",
				end: "End",
				"back-ten": "J",
				"forward-ten": "L",
				back: ",",
				forward: ".",
				play: "Space",
			}[key]
		);
	}
	if (element.classList.contains("mark-in")) return "Shift+I";
	if (element.classList.contains("mark-out")) return "Shift+O";
	if (element.classList.contains("caption-mark-in")) return "I";
	if (element.classList.contains("caption-mark-out")) return "O";
	if (element.id === "preview-loop") return "R";
	return undefined;
}
