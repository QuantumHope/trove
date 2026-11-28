// Trove's service worker: network first, falling back to the last copy, so the installed app (and the desktop window)
// opens without a connection and shows the last board it saw. Only same-origin GETs are cached; anything else (and every
// non-GET) goes straight to the network.
const cacheName = "trove-shell-v2";
// The saved copy of an API answer carries the time it was saved, so the app can say it's showing a saved board and how
// old it is (Trove.UI's ConnectionStatus reads it). Only API answers get it: they're small, and rebuilding a response
// means reading its body.
const savedAtHeader = "X-Trove-Saved-At";
// Old fingerprinted assets pile up across deploys, so keep only the most recently stored entries.
const maxEntries = 300;
// When CORA's machine is off the tailnet, a request isn't refused, it just hangs until the connection times out. After
// this long, a saved copy answers instead (the network answer still updates the copy if it comes). Trove's own files
// are quick for a CORA that's there; API reads get longer, since CORA can be busy building a board, and a saved board
// shown while CORA is merely slow would say it can't be reached.
const slowFileMs = 4000;
const slowApiMs = 20000;

self.addEventListener("install", () => self.skipWaiting());
self.addEventListener("activate", (event) => {
    event.waitUntil((async () => {
        for (const key of await caches.keys()) {
            if (key !== cacheName) {
                await caches.delete(key);
            }
        }
        await self.clients.claim();
    })());
});

// Stores a copy without holding up the response. A failed write (a full quota, say) only means no offline copy.
async function remember(request, response) {
    try {
        if (new URL(request.url).pathname.includes("/api/")) {
            const headers = new Headers(response.headers);
            headers.set(savedAtHeader, new Date().toISOString());
            response = new Response(await response.blob(), { status: response.status, statusText: response.statusText, headers });
        }
        const cache = await caches.open(cacheName);
        await cache.delete(request);
        await cache.put(request, response);
        const keys = await cache.keys();
        for (const old of keys.slice(0, Math.max(0, keys.length - maxEntries))) {
            await cache.delete(old);
        }
    } catch {
        // Nothing to do: the network answer already went back.
    }
}

// A 502, 503 or 504 that isn't CORA's own JSON problem comes from the proxy in front of CORA (tailscale serve): it
// answered, CORA behind it didn't, so that counts as offline. CORA's own 502 (the module is down) passes through.
function proxyFailure(response) {
    return [502, 503, 504].includes(response.status)
        && !(response.headers.get("content-type") || "").includes("json");
}

async function saved(request) {
    const cached = await caches.match(request, { cacheName });
    if (cached || request.mode !== "navigate") {
        return cached;
    }
    // Any page of Trove opens from the saved app page; Blazor's router shows the right one.
    return caches.match(new URL("./", self.registration.scope).href, { cacheName });
}

self.addEventListener("fetch", (event) => {
    const request = event.request;
    if (request.method !== "GET" || new URL(request.url).origin !== self.location.origin) {
        return;
    }

    const network = fetch(request);
    // Registered first, so the copy is taken before the page starts reading the body.
    event.waitUntil(network.then(
        (response) => (response.ok && response.type === "basic" ? remember(request, response.clone()) : undefined),
        () => undefined));

    event.respondWith((async () => {
        let response;
        let failure;
        try {
            const slowAfter = new URL(request.url).pathname.includes("/api/") ? slowApiMs : slowFileMs;
            response = await Promise.race([network, new Promise((resolve) => setTimeout(resolve, slowAfter, null))]);
        } catch (error) {
            failure = error;
        }
        if (response && !proxyFailure(response)) {
            return response;
        }
        const cached = await saved(request);
        if (cached) {
            return cached;
        }
        if (response === null) {
            return network; // Slow, with nothing saved: keep waiting for the network.
        }
        if (response) {
            return response;
        }
        throw failure;
    })());
});

// The first visit isn't served by this worker, which starts after the page does, so nothing it loaded was kept. Once
// Trove has started, the page sends the files it loaded (Trove.App.lib.module.js) and the worker keeps any it lacks,
// so the next visit opens offline too.
self.addEventListener("message", (event) => {
    if (event.data?.type !== "keep" || !Array.isArray(event.data.urls)) {
        return;
    }
    event.waitUntil((async () => {
        try {
            const cache = await caches.open(cacheName);
            for (const raw of event.data.urls) {
                try {
                    const url = new URL(raw, self.registration.scope);
                    if (url.origin !== self.location.origin || await cache.match(url.href)) {
                        continue;
                    }
                    const response = await fetch(url.href);
                    if (response.ok && response.type === "basic") {
                        await remember(new Request(url.href), response);
                    }
                } catch {
                    // One file not kept; the rest still are.
                }
            }
            event.ports[0]?.postMessage("kept");
        } catch {
            event.ports[0]?.postMessage("failed");
        }
    })());
});
