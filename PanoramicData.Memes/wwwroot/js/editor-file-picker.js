export function installFilePicker(reference, openLocalFile) {
	const fileChangeHandler = (event) => {
		if (event.target.id === "project-import" && event.target.files?.[0]) {
			event.target.files[0]
				.text()
				.then((json) => {
					event.target.value = "";
					return reference.invokeMethodAsync("ImportProject", json);
				})
				.catch((error) =>
					reference.invokeMethodAsync("BrowserError", error.message),
				);
			return;
		}
		openLocalFile(event).catch((error) =>
			reference.invokeMethodAsync("BrowserError", error.message),
		);
	};
	document.addEventListener("change", fileChangeHandler);
	return fileChangeHandler;
}

export function validLocalVideo(video) {
	return (
		Number.isFinite(video.duration) &&
		video.duration > 0 &&
		video.videoWidth > 0
	);
}
