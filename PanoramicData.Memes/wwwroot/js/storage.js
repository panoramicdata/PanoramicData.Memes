let database;

function openDatabase() {
	if (!database)
		database = new Promise((resolve, reject) => {
			let blocked = false;
			const request = indexedDB.open("panoramic-memes", 2);
			request.onblocked = () => {
				blocked = true;
				database = undefined;
				reject(
					new Error(
						"Close other Panoramic Memes tabs and reload to upgrade browser storage.",
					),
				);
			};
			request.onupgradeneeded = () => {
				const db = request.result;
				if (!db.objectStoreNames.contains("sessions"))
					db.createObjectStore("sessions", { keyPath: "id" });
				if (!db.objectStoreNames.contains("exports"))
					db.createObjectStore("exports", {
						keyPath: "id",
					}).createIndex("sessionId", "sessionId");
			};
			request.onsuccess = () => {
				if (blocked) request.result.close();
				else resolve(request.result);
			};
			request.onerror = () => {
				database = undefined;
				reject(request.error);
			};
		});
	return database;
}

async function transact(mode, operation, storeName = "sessions") {
	const db = await openDatabase();
	return new Promise((resolve, reject) => {
		const transaction = db.transaction(storeName, mode);
		const request = operation(transaction.objectStore(storeName));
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

export function saveBlob(blob, fileName) {
	const url = URL.createObjectURL(blob);
	const anchor = document.createElement("a");
	anchor.href = url;
	anchor.download = fileName;
	anchor.click();
	setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export function downloadProject(json, fileName) {
	saveBlob(
		new Blob([json], { type: "application/json" }),
		fileName ?? "panoramic-meme-project.json",
	);
}

export async function deleteSession(id) {
	await removeSessionAndExports(id);
	if (localStorage.getItem("panoramic-memes-active-session") === id)
		localStorage.removeItem("panoramic-memes-active-session");
}

async function removeSessionAndExports(id) {
	const db = await openDatabase();
	return new Promise((resolve, reject) => {
		const tx = db.transaction(["sessions", "exports"], "readwrite");
		tx.objectStore("sessions").delete(id);
		const request = tx
			.objectStore("exports")
			.index("sessionId")
			.openCursor(id);
		request.onsuccess = () => {
			const cursor = request.result;
			if (cursor) {
				cursor.delete();
				cursor.continue();
			}
		};
		tx.oncomplete = () => resolve();
		tx.onerror = () => reject(tx.error);
		tx.onabort = () =>
			reject(tx.error ?? new Error("Session deletion was interrupted."));
	});
}

export async function saveExport(context, file, blob) {
	const version = {
		id: crypto.randomUUID(),
		sessionId: context.sessionId,
		createdAt: new Date().toISOString(),
		projectJson: context.projectJson,
		appVersion: context.appVersion,
		file,
	};
	await transact(
		"readwrite",
		(store) => store.put({ ...version, blob }),
		"exports",
	);
	return version;
}
export async function listExports(sessionId) {
	const records = await transact(
		"readonly",
		(store) => store.index("sessionId").getAll(sessionId),
		"exports",
	);
	return records
		.map(({ id, sessionId, createdAt, projectJson, appVersion, file }) => ({
			id,
			sessionId,
			createdAt,
			projectJson,
			appVersion,
			file,
		}))
		.sort((a, b) => b.createdAt.localeCompare(a.createdAt));
}
export async function getExport(id) {
	return (
		(await transact("readonly", (store) => store.get(id), "exports")) ??
		null
	);
}

export function getCaptionDefaults() {
	return localStorage.getItem("panoramic-memes-caption-defaults");
}

export function saveCaptionDefaults(json) {
	localStorage.setItem("panoramic-memes-caption-defaults", json);
}

export function getProjectDefaults() {
	return localStorage.getItem("panoramic-memes-project-defaults");
}
export function saveProjectDefaults(json) {
	localStorage.setItem("panoramic-memes-project-defaults", json);
}
