// The guide's reader (Pages/Docs.razor): draws Mermaid diagrams in the theme on screen, and keeps #heading links on
// the page. Mermaid is loaded from jsDelivr only when a page has a diagram, pinned to one version, rather than shipped
// with Trove (its build is several megabytes). Offline, or if it won't load, a diagram shows as its text.
//
// A diagram has no colours of its own: boxes are raised surfaces, lines are the secondary text colour, and the accent
// outlines them. It's drawn again when the theme changes, the way Tableside's guide does it.

const mermaidUrl = "https://cdn.jsdelivr.net/npm/mermaid@12.4.1/dist/mermaid.esm.min.mjs";

let loading = null;
let drawn = 0;
let generation = 0;
const sources = new WeakMap();

function loadMermaid() {
    loading ??= import(mermaidUrl).then(m => m.default).catch(error => { loading = null; throw error; });
    return loading;
}

/** A theme token as the browser resolves it, read off a hidden element, since tokens may be written any way CSS allows. */
function tokenRgba(probe, token, fallback) {
    probe.style.color = fallback;
    probe.style.color = `var(${token}, ${fallback})`;
    const m = /rgba?\(\s*([\d.]+)[,\s]+([\d.]+)[,\s]+([\d.]+)(?:[,\s/]+([\d.]+%?))?/.exec(getComputedStyle(probe).color);
    if (!m) return null;
    const alpha = m[4] === undefined ? 1 : m[4].endsWith("%") ? parseFloat(m[4]) / 100 : parseFloat(m[4]);
    return { r: Number(m[1]), g: Number(m[2]), b: Number(m[3]), a: alpha };
}

const hex = c => "#" + [c.r, c.g, c.b].map(n => Math.round(n).toString(16).padStart(2, "0")).join("");

/** A token as an opaque #rrggbb for Mermaid's colour maths; a see-through token is laid over `under` first. */
function tokenColour(probe, token, fallback, under) {
    const c = tokenRgba(probe, token, fallback);
    if (!c) return fallback;
    if (c.a >= 1 || !under) return hex(c);
    const base = /^#([0-9a-f]{2})([0-9a-f]{2})([0-9a-f]{2})$/i.exec(under);
    if (!base) return hex(c);
    const [r, g, b] = base.slice(1).map(h => parseInt(h, 16));
    return hex({ r: c.r * c.a + r * (1 - c.a), g: c.g * c.a + g * (1 - c.a), b: c.b * c.a + b * (1 - c.a), a: 1 });
}

function themeVariables() {
    const probe = document.createElement("span");
    probe.style.display = "none";
    document.body.appendChild(probe);
    try {
        const page = tokenColour(probe, "--surface-void", "#111118");
        const panel = tokenColour(probe, "--surface-panel", "#1e1e2a", page);
        const surface = tokenColour(probe, "--surface-elevated", "#2a2a3a", panel);
        const text = tokenColour(probe, "--text-primary-dark", "#f0f0f0", panel);
        const muted = tokenColour(probe, "--text-secondary-dark", "#b0b0c0", panel);
        const accent = tokenColour(probe, "--accent-purple", "#9a6cff", panel);
        const second = tokenColour(probe, "--accent-blue", "#4fa3ff", panel);
        const border = tokenColour(probe, "--border-subtle", "#444455", panel);
        const font = getComputedStyle(document.documentElement).getPropertyValue("--font-persona").trim() || "sans-serif";
        return {
            fontFamily: font, fontSize: "14px", background: panel,
            primaryColor: surface, primaryTextColor: text, primaryBorderColor: accent,
            secondaryColor: panel, secondaryTextColor: text, secondaryBorderColor: second,
            tertiaryColor: panel, tertiaryTextColor: text, tertiaryBorderColor: border,
            lineColor: muted, textColor: text, mainBkg: surface, nodeBorder: accent, nodeTextColor: text,
            clusterBkg: panel, clusterBorder: border, titleColor: text, edgeLabelBackground: panel,
            actorBkg: surface, actorBorder: accent, actorTextColor: text, actorLineColor: muted,
            signalColor: muted, signalTextColor: text, labelBoxBkgColor: surface, labelBoxBorderColor: border,
            labelTextColor: text, loopTextColor: text, noteBkgColor: panel, noteBorderColor: second, noteTextColor: text,
            activationBkgColor: panel, activationBorderColor: accent, sequenceNumberColor: panel,
            attributeBackgroundColorOdd: surface, attributeBackgroundColorEven: panel
        };
    } finally {
        probe.remove();
    }
}

/** Draws each diagram in `root` in the theme on screen. A newer call stops an older one. */
async function drawDiagrams(root) {
    const run = ++generation;
    const holders = Array.from(root.querySelectorAll("pre.mermaid"));
    if (holders.length === 0) return;
    for (const holder of holders) {
        if (!sources.has(holder)) sources.set(holder, holder.textContent);
    }

    let mermaid;
    try {
        mermaid = await loadMermaid();
    } catch {
        holders.forEach(h => h.classList.add("is-text"));
        return;
    }
    if (run !== generation) return;

    mermaid.initialize({
        startOnLoad: false,
        theme: "base",
        securityLevel: "strict",
        themeVariables: themeVariables(),
        flowchart: { curve: "basis" }
    });

    for (const holder of holders) {
        const source = sources.get(holder);
        const id = `trove-diagram-${++drawn}`;
        let svg = null;
        try {
            svg = (await mermaid.render(id, source)).svg;
        } catch {
            document.getElementById(`d${id}`)?.remove();
        }
        if (run !== generation || !holder.isConnected) return;
        if (svg) {
            holder.innerHTML = svg;
            holder.classList.add("is-drawn");
            holder.classList.remove("is-text");
            holder.querySelector("svg")?.setAttribute("role", "img");
        } else {
            holder.textContent = source;
            holder.classList.remove("is-drawn");
            holder.classList.add("is-text");
        }
    }
}

function scrollToHash(root, hash, smooth) {
    if (!hash) return false;
    const target = root.querySelector(`[id="${CSS.escape(hash)}"]`);
    if (!target) return false;
    target.scrollIntoView({ behavior: smooth ? "smooth" : "auto", block: "start" });
    return true;
}

/** A #hash as the heading's id has it; a malformed escape is left as it is. */
function decode(hash) {
    try {
        return decodeURIComponent(hash ?? "");
    } catch {
        return hash ?? "";
    }
}

let observer = null;
let current = null;

/** Called after the Docs screen shows a page: draws its diagrams and goes to the address's #heading, if any. */
export function showPage(root) {
    current = root;
    if (!root.dataset.troveDocs) {
        root.dataset.troveDocs = "wired";
        // A link to a heading on this page scrolls to it, rather than letting the router reload the page.
        root.addEventListener("click", event => {
            const link = event.target instanceof Element ? event.target.closest("a[data-hash]") : null;
            if (!link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            if (scrollToHash(root, decode(link.dataset.hash), true)) {
                event.preventDefault();
                // Through Blazor, so its address keeps up; the page is the same, so nothing renders again.
                if (window.Blazor?.navigateTo) {
                    window.Blazor.navigateTo(link.href, { replaceHistoryEntry: true });
                } else {
                    history.replaceState(history.state, "", link.href);
                }
            }
        });
    }

    observer ??= new MutationObserver(() => { if (current?.isConnected) drawDiagrams(current); });
    observer.disconnect();
    observer.observe(document.documentElement, { attributes: true, attributeFilter: ["data-theme"] });

    const hash = decode(location.hash.slice(1));
    if (!scrollToHash(root, hash, false)) window.scrollTo({ top: 0 });
    drawDiagrams(root);
}

/** The Docs screen is closing. */
export function leave() {
    current = null;
    observer?.disconnect();
    generation++;
}
