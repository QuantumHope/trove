// The Trove desktop window adds "TroveDesktop/<version>" to its user agent, so the page can tell it's inside the
// window from its first moment (a script the window injects later would race Blazor's start).
export function shell() {
    const match = /\bTroveDesktop\/([\w.+-]+)/.exec(navigator.userAgent);
    return match ? { version: match[1], origin: location.origin } : null;
}

// What kind of device this is, for the label a resume point carries ("from your phone"). .NET decides the words
// (ResumeRules.DeviceLabel); this only reads the traits.
export function device() {
    const agent = navigator.userAgent;
    const mobileAgent = (navigator.userAgentData && navigator.userAgentData.mobile === true)
        || /\b(Android|iPhone|iPod|Mobile)\b/i.test(agent);
    let narrowTouch = false;
    try {
        narrowTouch = window.matchMedia("(pointer: coarse)").matches && Math.min(screen.width, screen.height) < 768;
    } catch {
    }
    return { desktopWindow: /\bTroveDesktop\//.test(agent), mobileAgent, narrowTouch };
}
