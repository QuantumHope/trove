// Blazor runs this once Trove has started (a JS initializer, named for the app's assembly).
//
// The first visit to Trove isn't served by its service worker, which starts after the page does, so none of the files
// that visit loaded were kept for offline. Now that everything has loaded, hand the worker the list (the page itself,
// the app's base page and every file loaded from Trove's own address) and it keeps any it doesn't have yet. When it's
// done, window.troveOffline.saved turns true; the desktop window reads that to know a saved copy exists.
export async function afterWebAssemblyStarted() {
    const offline = window.troveOffline;
    if (!offline || offline.saved || !("serviceWorker" in navigator)) {
        return;
    }

    try {
        const registration = await navigator.serviceWorker.ready;
        const urls = [location.href, document.baseURI, ...performance.getEntriesByType("resource").map((e) => e.name)]
            .filter((url) => new URL(url).origin === location.origin);
        const done = new Promise((resolve) => {
            const channel = new MessageChannel();
            channel.port1.onmessage = () => resolve();
            registration.active.postMessage({ type: "keep", urls: [...new Set(urls)] }, [channel.port2]);
        });
        await done;
        offline.saved = true;
    } catch {
        // No saved copy this visit; the next one, served by the worker, saves as it loads.
    }
}
