const currentRows = new WeakMap();
export function followCaptionLists() {
	for (const list of document.querySelectorAll('[data-follow="true"]')) {
		if (!list.clientHeight || !list.clientWidth) continue;
		const current = list.querySelector('[data-current="true"]');
		if (!current || currentRows.get(list) === current) continue;
		currentRows.set(list, current);
		const bounds = list.getBoundingClientRect();
		const row = current.getBoundingClientRect();
		if (row.top < bounds.top || row.bottom > bounds.bottom)
			list.scrollTop += row.top - bounds.top;
	}
}
