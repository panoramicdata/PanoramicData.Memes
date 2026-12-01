const extensionApi = globalThis.browser ?? globalThis.chrome;
const enableAccess = document.querySelector("#enable-access");
const status = document.querySelector("#access-status");
const origins = extensionApi.runtime.getManifest().host_permissions;
enableAccess.addEventListener("click", enableSiteAccess);

function enableSiteAccess() {
	return extensionApi.permissions
		.request({ origins })
		.then(showAccessResult, showAccessError);
}

function showAccessResult(granted) {
	status.textContent = granted
		? "Site access enabled. Reload the meme editor."
		: "Site access was not enabled.";
	enableAccess.hidden = granted;
}

function showAccessError(error) {
	status.textContent = "Could not enable site access: " + error.message;
}

extensionApi.permissions
	.contains({ origins })
	.then((granted) => {
		enableAccess.hidden = granted;
		status.textContent = granted
			? "Site access is enabled."
			: "Enable access to the editor and YouTube provider hosts to connect.";
	})
	.catch((error) => {
		status.textContent = error.message;
		enableAccess.hidden = false;
	});
