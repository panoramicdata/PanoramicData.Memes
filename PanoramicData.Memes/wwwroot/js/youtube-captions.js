const preferences = new WeakMap();
export function setYouTubeCaptions(player, enabled) {
	if (!player) return false;
	const previous = preferences.get(player);
	preferences.set(player, enabled);
	const applied = syncYouTubeCaptions(player, enabled);
	if (!applied) preferences.set(player, previous);
	return applied;
}
export function syncYouTubeCaptions(player, fallback) {
	const enabled = preferences.get(player) ?? fallback;
	const operation = enabled ? "loadModule" : "unloadModule";
	if (
		typeof player?.[operation] !== "function" ||
		typeof player?.getOptions !== "function"
	)
		return false;
	try {
		const loaded = player.getOptions().includes("captions");
		if (loaded !== enabled) player[operation]("captions");
		return true;
	} catch (error) {
		return false;
	}
}
