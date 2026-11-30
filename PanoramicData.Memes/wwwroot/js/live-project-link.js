import { createProjectLink, clearProjectLink } from "./project-links.js";
import { getSession } from "./storage.js";
let generation = 0;
let timer;
let lastApplied = 0;
const ownerKey = "panoramic-memes-tab-link";
function rememberOwner(id, url) {
	try {
		sessionStorage.setItem(ownerKey, JSON.stringify({ id, url }));
		return true;
	} catch (error) {
		return false;
	}
}
export function scheduleProjectLink(json, id, reference) {
	const current = ++generation;
	clearTimeout(timer);
	timer = setTimeout(
		() => updateProjectLink(json, id, reference, current),
		Math.max(200, 500 - (Date.now() - lastApplied)),
	);
}
async function updateProjectLink(json, id, reference, current) {
	if (current !== generation) return;
	try {
		if (json === null) {
			clearProjectLink();
			rememberOwner(null, location.href);
			return;
		}
		const url = await createProjectLink(json);
		if (current !== generation) return;
		history.replaceState(history.state, "", url);
		lastApplied = Date.now();
		rememberOwner(id, url);
		await reference.invokeMethodAsync("ProjectLinkUpdated", url);
	} catch (error) {
		if (current !== generation) return;
		clearProjectLink();
		await reference
			.invokeMethodAsync("ProjectLinkFailed", error.message)
			.catch(() => {});
	}
}
export function readLinkedSession() {
	const navigation = performance.getEntriesByType("navigation")[0]?.type;
	if (navigation !== "reload" && navigation !== "back_forward") return null;
	let owner;
	try {
		owner = JSON.parse(sessionStorage.getItem(ownerKey));
	} catch (error) {
		return null;
	}
	if (!owner?.id || owner.url !== location.href) return null;
	return getSession(owner.id);
}
export function disposeProjectLinkSync() {
	generation++;
	lastApplied = 0;
	clearTimeout(timer);
}
