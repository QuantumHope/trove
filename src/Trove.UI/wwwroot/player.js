// YouTube's player, loaded only when someone presses Play (ADR-132 in CORA). It runs on youtube-nocookie.com, so
// YouTube sets no tracking cookie until the video plays. Trove tells .NET when the video starts, ends or can't play,
// and keeps a resume point in this browser and, through .NET, in CORA, so a long playthrough picks up where it
// stopped on any device.

let apiReady;

function loadApi() {
    if (window.YT && window.YT.Player) {
        return Promise.resolve();
    }

    if (!apiReady) {
        apiReady = new Promise((resolve, reject) => {
            const previous = window.onYouTubeIframeAPIReady;
            window.onYouTubeIframeAPIReady = () => {
                if (typeof previous === "function") {
                    previous();
                }
                resolve();
            };
            const script = document.createElement("script");
            script.src = "https://www.youtube.com/iframe_api";
            script.async = true;
            script.onerror = () => {
                apiReady = undefined;
                reject(new Error("YouTube's player didn't load."));
            };
            document.head.appendChild(script);
        });
    }

    return apiReady;
}

const key = id => `trove.resume.${id}`;

/**
 * The spot this browser kept for a video, as { seconds, at, saved } with `at` in milliseconds since 1970, or null. A
 * spot saved before spots had a time (a plain number) comes back with at = 0, so any spot CORA has wins over it.
 * `saved` says CORA took this very spot, so when CORA has none now it was cleared on purpose (finished elsewhere) and
 * must not be sent back.
 */
export function localPoint(videoId) {
    try {
        const raw = localStorage.getItem(key(videoId));
        if (raw === null) {
            return null;
        }
        let seconds;
        let at = 0;
        let saved = false;
        const parsed = JSON.parse(raw);
        if (typeof parsed === "number") {
            seconds = parsed;
        } else if (parsed && typeof parsed === "object") {
            seconds = Number(parsed.s);
            at = Number(parsed.at) || 0;
            saved = parsed.saved === true;
        }
        return Number.isFinite(seconds) && seconds > 0 ? { seconds: Math.floor(seconds), at, saved } : null;
    } catch {
        return null;
    }
}

function save(videoId, seconds) {
    try {
        if (seconds > 5) {
            localStorage.setItem(key(videoId), JSON.stringify({ s: Math.floor(seconds), at: Date.now() }));
        }
    } catch {
        // Private windows can refuse storage; CORA keeps the spot too.
    }
}

/** Marks this browser's spot as taken by CORA, if it's still the spot that was sent (a newer one stays unsent). */
export function markSaved(videoId, seconds) {
    try {
        const raw = localStorage.getItem(key(videoId));
        const parsed = raw === null ? null : JSON.parse(raw);
        if (parsed && typeof parsed === "object" && Math.floor(Number(parsed.s)) === Math.floor(seconds)) {
            parsed.saved = true;
            localStorage.setItem(key(videoId), JSON.stringify(parsed));
        }
    } catch {
    }
}

export function forget(videoId) {
    try {
        localStorage.removeItem(key(videoId));
    } catch {
    }
}

// How often a playing video tells .NET where it is, which saves the spot to CORA.
const reportEvery = 15000;

/**
 * Builds the player inside `host` and starts it at `startAt` seconds, the spot the page offered. `dotnet` gets
 * OnPlaying(), OnEnded(), OnPlayerError(code) and OnPosition(seconds): every 15 seconds while playing, and on pause
 * and when the page is hidden, so CORA has the spot for the other devices. Returns a handle whose finish() forgets the
 * saved spot for good and stops the reports until carryOn(), however the player is paused or played meanwhile, and
 * whose dispose() saves the position, unless the video was marked done or ended, tears the player down and answers the
 * last position in seconds (-1 when it was marked done or ended), for the page to send once more.
 */
export async function mount(host, videoId, startAt, dotnet) {
    await loadApi();

    const target = document.createElement("div");
    host.replaceChildren(target);
    let timer;
    let gone = false;
    // Two different stops: `markedDone` is finish(), the person marking the video done, which only carryOn() lifts;
    // `ended` is the video playing to its end, which playing it again lifts.
    let markedDone = false;
    let ended = false;
    let started = false;
    const quiet = () => markedDone || ended;

    const position = () => {
        try {
            return player && player.getCurrentTime ? player.getCurrentTime() : 0;
        } catch {
            return 0;
        }
    };

    const keep = () => {
        if (gone || quiet() || !started) {
            return;
        }
        const seconds = position();
        save(videoId, seconds);
        if (seconds > 5) {
            dotnet.invokeMethodAsync("OnPosition", Math.floor(seconds)).catch(() => { });
        }
    };

    // A phone puts the tab away without closing it: keep the spot when the page is hidden.
    const onHide = () => {
        if (document.visibilityState === "hidden") {
            keep();
        }
    };
    document.addEventListener("visibilitychange", onHide);
    window.addEventListener("pagehide", keep);

    const player = new window.YT.Player(target, {
        host: "https://www.youtube-nocookie.com",
        videoId,
        width: "100%",
        height: "100%",
        playerVars: {
            autoplay: 1,
            start: startAt,
            rel: 0,
            playsinline: 1,
            origin: window.location.origin,
        },
        events: {
            onStateChange: e => {
                if (gone) {
                    return;
                }
                const s = window.YT.PlayerState;
                if (e.data === s.PLAYING) {
                    ended = false;
                    started = true;
                    dotnet.invokeMethodAsync("OnPlaying").catch(() => { });
                    clearInterval(timer);
                    if (!markedDone) {
                        timer = setInterval(keep, reportEvery);
                    }
                } else if (e.data === s.PAUSED) {
                    clearInterval(timer);
                    keep();
                } else if (e.data === s.ENDED) {
                    clearInterval(timer);
                    ended = true;
                    forget(videoId);
                    dotnet.invokeMethodAsync("OnEnded").catch(() => { });
                }
            },
            onError: e => {
                if (!gone) {
                    dotnet.invokeMethodAsync("OnPlayerError", e.data).catch(() => { });
                }
            },
        },
    });

    const stopListening = () => {
        document.removeEventListener("visibilitychange", onHide);
        window.removeEventListener("pagehide", keep);
    };

    return {
        finish() {
            markedDone = true;
            clearInterval(timer);
            forget(videoId);
        },
        // Undoes finish() when marking the video done didn't save: keeps the spot again and, if it's playing,
        // reports it again.
        carryOn() {
            if (gone || !markedDone) {
                return;
            }
            markedDone = false;
            keep();
            let playing = false;
            try {
                playing = player.getPlayerState() === window.YT.PlayerState.PLAYING;
            } catch {
            }
            if (playing) {
                clearInterval(timer);
                timer = setInterval(keep, reportEvery);
            }
        },
        dispose() {
            clearInterval(timer);
            stopListening();
            let last = -1;
            try {
                if (!quiet() && started) {
                    last = Math.floor(position());
                    save(videoId, last);
                }
            } catch {
            }
            gone = true;
            try {
                player.destroy();
            } catch {
            }
            return last;
        },
    };
}
