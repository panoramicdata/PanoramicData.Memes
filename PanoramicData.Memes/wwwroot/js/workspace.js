let viewportHandler;
let previews;

export function fitPreviews() {
	for (const half of document.querySelectorAll(".preview-half")) {
		const media = half.querySelector(".preview-media");
		if (!media?.clientHeight || !media.clientWidth) continue;
		const stage = half.querySelector(".preview-stage");
		const ratio = stage.style.aspectRatio.split("/").map(Number);
		const available = Math.max(
			1,
			media.clientHeight -
				(media.querySelector(".video-transport")?.offsetHeight ?? 0) -
				4,
		);
		const width = Math.min(
			media.clientWidth,
			(available * ratio[0]) / ratio[1],
		);
		const source = stage.classList.contains("source-stage");
		stage.style.width =
			(source
				? Math.min(media.clientWidth, Math.max(200, width))
				: width) + "px";
		stage.style.height =
			(source
				? Math.max(
						Math.min(200, available),
						(width * ratio[1]) / ratio[0],
					)
				: (width * ratio[1]) / ratio[0]) + "px";
	}
}

export function initialiseWorkspace(reference) {
	viewportHandler = () => {
		const height = window.visualViewport?.height ?? window.innerHeight;
		document.documentElement.style.setProperty(
			"--workspace-height",
			height + "px",
		);
		document.documentElement.dataset.editingKeyboard = String(
			height < window.innerHeight - 120,
		);
		fitPreviews();
		reference.invokeMethodAsync(
			"WorkspaceSizeChanged",
			window.visualViewport?.height ?? window.innerHeight,
			window.visualViewport?.width ?? window.innerWidth,
		);
	};
	previews = new ResizeObserver(fitPreviews);
	for (const media of document.querySelectorAll(".preview-media"))
		previews.observe(media);
	window.addEventListener("resize", viewportHandler);
	window.visualViewport?.addEventListener("resize", viewportHandler);
	viewportHandler();
}

export function disposeWorkspace() {
	window.removeEventListener("resize", viewportHandler);
	window.visualViewport?.removeEventListener("resize", viewportHandler);
	previews?.disconnect();
}
