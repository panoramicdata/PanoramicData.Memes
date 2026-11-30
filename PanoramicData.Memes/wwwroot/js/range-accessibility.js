export function decorateHandles(element) {
	for (const handle of element.querySelectorAll(".handle")) {
		const start = handle.classList.contains("start");
		handle.setAttribute("tabindex", "0");
		handle.setAttribute("role", "slider");
		handle.setAttribute(
			"aria-label",
			start ? "In frame" : "Out frame inclusive",
		);
		handle.setAttribute("aria-valuemin", element.dataset.min ?? "0");
		handle.setAttribute("aria-valuemax", element.dataset.max ?? "30");
		handle.setAttribute(
			"aria-valuenow",
			(start ? element.dataset.in : element.dataset.out) ?? "1",
		);
	}
}
