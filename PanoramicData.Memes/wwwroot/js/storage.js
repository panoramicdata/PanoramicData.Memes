let database;

function openDatabase() {
	if (!database)
		database = new Promise((resolve, reject) => {
			const request = indexedDB.open("panoramic-memes", 1);
			request.onupgradeneeded = () =>
				request.result.createObjectStore("sessions", { keyPath: "id" });
			request.onsuccess = () => resolve(request.result);
			request.onerror = () => {
				database = undefined;
				reject(request.error);
			};
		});
	return database;
}

async function transact(mode, operation) {
	const db = await openDatabase();
	return new Promise((resolve, reject) => {
		const transaction = db.transaction("sessions", mode);
		const request = operation(transaction.objectStore("sessions"));
		transaction.oncomplete = () => resolve(request.result);
		transaction.onerror = () => reject(transaction.error);
		transaction.onabort = () =>
			reject(
				transaction.error ??
					new Error("Browser storage write was interrupted."),
			);
	});
}

export async function saveSession(id, name, json) {
	await transact("readwrite", (store) =>
		store.put({ id, name, json, updatedAt: new Date().toISOString() }),
	);
	localStorage.setItem("panoramic-memes-active-session", id);
}

export async function getSession(id) {
	return (await transact("readonly", (store) => store.get(id))) ?? null;
}

export async function getActiveSession() {
	const id = localStorage.getItem("panoramic-memes-active-session");
	return id ? getSession(id) : null;
}

export async function listSessions() {
	const sessions = await transact("readonly", (store) => store.getAll());
	return sessions
		.map(({ id, name, updatedAt }) => ({ id, name, updatedAt }))
		.sort((first, second) =>
			second.updatedAt.localeCompare(first.updatedAt),
		);
}

export function downloadProject(json) {
	const url = URL.createObjectURL(
		new Blob([json], { type: "application/json" }),
	);
	const anchor = document.createElement("a");
	anchor.href = url;
	anchor.download = "panoramic-meme-project.json";
	anchor.click();
	setTimeout(() => URL.revokeObjectURL(url), 1000);
}
