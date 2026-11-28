// Blazor runs this once Trove has started (a JS initializer, named for the app's assembly). Standalone apps call
// afterStarted; afterWebAssemblyStarted is the newer name, so both are here and the work runs once.
//
// The first visit to Trove isn't served by its service worker, which starts after the page does, so none of the files
// that visit loaded were kept for offline. Now that everything has loaded, hand the worker the list (the page itself,
// the app's base page and every file loaded from Trove's own address) and it keeps any it doesn't have yet. When it
// says it's done, window.troveOffline.saved turns true; the desktop window reads that to know a saved copy exists.
let started;

export function afterStarted() {
    started ??= keepThisVisit();
    return started;
}

export function afterWebAssemblyStarted() {
    return afterStarted();
}

// An older worker (still active right after an update) has no answer to give, so don't wait on it for ever.
const answerWithinMs = 60000;

async function keepThisVisit() {
    const offline = window.troveOffline;
    if (!offline || offline.saved || !("serviceWorker" in navigator)) {
        return;
    }

    try {
        const registration = await navigator.serviceWorker.ready;
        const urls = [location.href, document.baseURI, ...performance.getEntriesByType("resource").map((e) => e.name)]
            .filter((url) => new URL(url).origin === location.origin);
        const answer = await new Promise((resolve) => {
            const channel = new MessageChannel();
            channel.port1.onmessage = (event) => resolve(event.data);
            setTimeout(resolve, answerWithinMs, "no answer");
            registration.active.postMessage({ type: "keep", urls: [...new Set(urls)] }, [channel.port2]);
        });
        offline.saved = answer === "kept";
    } catch {
        // No saved copy this visit; the next one, served by the worker, saves as it loads.
    }
}
