let drag, dotnet, down, move, up, resize;
let observed = new WeakSet();
const clamp = (value, min, max) => Math.max(min, Math.min(max, value));
export function captionDragValue(start, kind, dx, dy) {
	const padding = start.padding / 100;
	const span = 1 - 2 * padding;
	if (kind === "anchor") return anchorValue(start, dx, dy);
	const direction = kind === "left" ? -1 : 1;
	const width = clamp(start.width + (direction * dx) / span, 1, 100);
	const left = start.x - start.horizontal * start.width;
	const nextLeft = kind === "left" ? left + start.width - width : left;
	const result = {
		x: clamp(nextLeft + start.horizontal * width, 0, 100),
		y: start.y,
		width,
	};
	return result;
}
function values(handles) {
	const data = handles.dataset;
	const result = {
		x: Number(data.x),
		y: Number(data.y),
		width: Number(data.width),
		padding: Number(data.padding),
		horizontal: Number(data.horizontal),
	};
	return result;
}
function notify(handles, value, reference) {
	return reference
		.invokeMethodAsync(
			"UpdateCaptionPlacement",
			handles.dataset.captionId,
			value.x,
			value.y,
			value.width,
		)
		.catch(() => {});
}
export function initialiseCaptionDragging(reference) {
	dotnet = reference;
	observed = new WeakSet();
	resize = new ResizeObserver(positionCaptionHandles);
	resize.observe(document.querySelector(".output-stage"));
	down = (event) => {
		const button = event.target.closest?.(".caption-drag-handle");
		if (!button || event.button !== 0) return;
		const handles = button.closest(".caption-drag-handles");
		drag = {
			handles,
			start: values(handles),
			bounds: button.closest(".preview-stage").getBoundingClientRect(),
			kind: button.dataset.drag,
			x: event.clientX,
			y: event.clientY,
		};
		button.setPointerCapture(event.pointerId);
		event.preventDefault();
	};
	move = (event) => {
		if (!drag) return;
		const value = captionDragValue(
			drag.start,
			drag.kind,
			((event.clientX - drag.x) / drag.bounds.width) * 100,
			((event.clientY - drag.y) / drag.bounds.height) * 100,
		);
		notify(drag.handles, value, dotnet);
	};
	up = (event) => {
		if (drag) move(event);
		drag = undefined;
	};
	document.addEventListener("pointerdown", down);
	document.addEventListener("pointermove", move);
	document.addEventListener("pointerup", up);
	document.addEventListener("pointercancel", up);
}
export function captionHandleKey(event, reference) {
	const button = event.target.closest?.(".caption-drag-handle");
	if (
		!button ||
		event.ctrlKey ||
		event.metaKey ||
		!event.key.startsWith("Arrow")
	)
		return false;
	const handles = button.closest(".caption-drag-handles");
	const amount = event.altKey ? 10 : 1;
	const dx = { ArrowLeft: -amount, ArrowRight: amount }[event.key] ?? 0;
	const dy = { ArrowUp: -amount, ArrowDown: amount }[event.key] ?? 0;
	event.preventDefault();
	notify(
		handles,
		captionDragValue(values(handles), button.dataset.drag, dx, dy),
		reference,
	);
	return true;
}
export function disposeCaptionDragging() {
	resize?.disconnect();
	document.removeEventListener("pointerdown", down);
	document.removeEventListener("pointermove", move);
	document.removeEventListener("pointerup", up);
	document.removeEventListener("pointercancel", up);
	drag = undefined;
	dotnet = undefined;
}

export function positionCaptionHandles() {
	for (const handles of document.querySelectorAll(".caption-drag-handles")) {
		if (!observed.has(handles.parentElement)) {
			observed.add(handles.parentElement);
			resize?.observe(handles.parentElement);
		}
		const box = handles.parentElement.getBoundingClientRect();
		const stage = handles.closest(".preview-stage").getBoundingClientRect();
		for (const handle of handles.children) {
			const anchor = handle.dataset.drag === "anchor";
			const x = anchor
				? Number(handles.dataset.horizontal)
				: Number(handle.dataset.drag === "right");
			const y = anchor ? Number(handles.dataset.vertical) : 0.5;
			handle.style.left =
				clamp(
					box.left + box.width * x,
					stage.left + 9,
					stage.right - 9,
				) -
				box.left +
				"px";
			handle.style.top =
				clamp(
					box.top + box.height * y,
					stage.top + 9,
					stage.bottom - 9,
				) -
				box.top +
				"px";
		}
	}
}

function anchorValue(start, dx, dy) {
	const span = 1 - (2 * start.padding) / 100;
	const value = {
		x: clamp(start.x + dx / span, 0, 100),
		y: clamp(start.y + dy / span, 0, 100),
		width: start.width,
	};
	return value;
}
