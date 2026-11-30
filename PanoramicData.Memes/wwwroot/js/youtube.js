import { setYouTubeCaptions, syncYouTubeCaptions } from "./youtube-captions.js";
let apiReady;

function youtubeApi() {
	if (window.YT?.Player) return Promise.resolve();
	if (!apiReady)
		apiReady = loadApi().catch((error) => {
			apiReady = undefined;
			throw error;
		});
	return apiReady;
}

function loadApi() {
	return new Promise((resolve, reject) => {
		const script = document.createElement("script");
		const timeout = setTimeout(() => fail(), 15000);
		function fail() {
			clearTimeout(timeout);
			script.remove();
			reject(
				new Error(
					"The YouTube player API could not load. Check blocked YouTube requests, then retry.",
				),
			);
		}
		window.onYouTubeIframeAPIReady = () => {
			clearTimeout(timeout);
			resolve();
		};
		script.src = "https://www.youtube.com/iframe_api";
		script.onerror = fail;
		document.head.append(script);
	});
}

export async function createYouTubePlayer(
	host,
	video,
	start,
	callbacks,
	captions = false,
) {
	const iframe = createFrame(video.id, start);
	host.replaceChildren(iframe);
	await youtubeApi();
	if (!iframe.isConnected) return undefined;
	const player = new window.YT.Player(iframe, {
		events: {
			onReady: (event) => {
				setYouTubeCaptions(event.target, captions);
				event.target.cueVideoById({
					videoId: video.id,
					startSeconds: start,
				});
				callbacks.ready();
			},
			onApiChange: (event) => syncYouTubeCaptions(event.target, captions),
			onStateChange: (event) => callbacks.state(event.data),
			onError: (event) => callbacks.error(playerError(event.data)),
		},
	});
	return player;
}

function createFrame(id, start) {
	if (!validVideoId(id)) throw new Error("Choose a valid YouTube video.");
	const url = new URL(`https://www.youtube.com/embed/${id}`);
	url.search = new URLSearchParams({
		enablejsapi: "1",
		controls: "0",
		disablekb: "1",
		fs: "0",
		iv_load_policy: "3",
		origin: location.origin,
		playsinline: "1",
		rel: "0",
		start: String(Math.floor(start)),
	});
	const iframe = document.createElement("iframe");
	iframe.src = url.href;
	iframe.title = "YouTube video player";
	iframe.allow = "autoplay; encrypted-media; picture-in-picture; fullscreen";
	iframe.allowFullscreen = true;
	iframe.referrerPolicy = "strict-origin-when-cross-origin";
	return iframe;
}

function playerError(code) {
	if (code === 101 || code === 150)
		return "This video does not allow YouTube embedding. Choose another video or use a local file.";
	if (code === 100) return "This YouTube video is unavailable or private.";
	if (code === 153)
		return "YouTube could not verify this page's origin. Allow its referrer information, then retry.";
	return `The YouTube player could not load this video (code ${code}). Retry the player or choose another video.`;
}

export function youtubePosition(player, cuedStart) {
	const state = player?.getPlayerState?.();
	return state === -1 || state === 5 ? cuedStart : player?.getCurrentTime?.();
}

function validVideoId(id) {
	const characters =
		"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-";
	return (
		typeof id === "string" &&
		id.length === 11 &&
		[...id].every((character) => characters.includes(character))
	);
}
