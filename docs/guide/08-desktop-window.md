---
title: The desktop window
summary: How the Avalonia window finds a CORA, opens Trove in a web view, falls back to the saved board, and how it's tested.
---

# The desktop window

`Trove.Desktop` is a thin native window onto a CORA's `/trove/`, the way Tableside's desktop app opens its own pages.
It has only two screens of its own, connect and offline. Everything else is Trove's web app in the system's web view,
so the window never needs its own copy of a screen.

```mermaid
flowchart TB
    start["Window starts"] --> saved{"A CORA address saved?"}
    saved -- no --> connect["Connect screen: Production, Development or another address"]
    saved -- yes --> probe["CoraProbe asks for /trove/manifest.webmanifest"]
    connect --> probe
    probe -- "Trove answers" --> open["Load {CORA}/trove/ in the web view"]
    probe -- "something else answers" --> notrove["Say that address doesn't serve Trove"]
    probe -- "no answer" --> before{"Opened Trove from this CORA before?"}
    before -- yes --> open
    before -- no --> offline["Offline screen with Try again"]
```

## Pieces

| File | Does |
| --- | --- |
| `ViewModels/ShellViewModel.cs` | The whole flow. Wraps Shared's `ConnectFlow<TroveSession>` and adds what only a web view window has: which pages load in it, a failed load meaning offline, the saved copy, and the page's theme |
| `Services/KnownCoraServers.cs` | The two CORAs offered on the connect screen, Production and Development, beside typing an address |
| `Services/CoraProbe.cs` | Asks for Trove's web app manifest, which CORA serves without sign-in, waits 8 seconds, and checks its name is "Trove", so a web server at a wrong address isn't taken for CORA. Answers `Ready`, `NoTrove` or `Unreachable` |
| `Services/TroveOpener.cs` | The window's half of the connect flow: opens Trove when the probe says `Ready`, and also when it says `Unreachable` but this window has opened Trove from that same CORA before |
| `Services/ShellRoutes.cs` | Which addresses stay in the window, and Trove's page on a CORA |
| `Services/TroveHome.cs`, `TroveSettings.cs` | Where the window keeps its files, and `desktop.json` |
| `Views/MainWindow.axaml.cs` | Only wires the web view to the view model |

The shell, the themes and the connect screen come from
[MattEland.HopeLab.Shared](https://github.com/QuantumHope/MattEland.HopeLab.Shared), in `external/shared` as a git
submodule, so the window looks and behaves like HopeLab's other apps.

## What stays in the window

The view model looks at every page the web view is about to load (`ShellViewModel`):

- **Trove's own pages** on the chosen CORA load in the window.
- **CORA's sign-in pages** load in the window too, so signing in brings you back to Trove.
- **Other CORA pages**, such as Admin → Modules, open in the computer's browser, so the window stays on Trove.
- **Change CORA address…** in Trove's Settings goes to `/trove/desktop/change-cora-address`
  (`ShellRoutes.ChangeAddress`). The window stops that load and shows its connect screen instead.

Trove's page knows it's in the window from the `TroveDesktop/<version>` marker the window adds to its user agent, and
shows **This window** in Settings only there.

## Files it keeps

The folder is `~/.trove`, or the one in `TROVE_HOME`, as HopeLab's other apps allow.

| File | Holds |
| --- | --- |
| `desktop.json` | `coraAddress`, `theme` (so the window's own screens match the page next time), and `openedTrove` |
| `webview/` | The web view's own storage, where Trove's service worker keeps the saved board |

## The saved board

After a load the window asks the page whether `window.troveOffline.saved` is set, every 2 seconds and up to 30 times,
since on a first visit Trove saves its files a moment after it starts (see
[What the browser keeps](07-saving-and-loading-state.md#what-the-browser-keeps)). Once it is, `openedTrove` is set, and
from then on a CORA that doesn't answer still opens Trove with the last board and a strip that says how old it is.
Changes don't save until CORA answers again.

## Running it

```bash
git submodule update --init
dotnet run --project src/Trove.Desktop
```

It uses each system's own web view: WebView2 on Windows, WebKit on macOS, and WebKitGTK or WPE WebKit on Linux, which
may need installing.

## Tests

`tests/Trove.Desktop.Tests` runs the window headless with Avalonia's test platform.

| Tests | Cover |
| --- | --- |
| `ShellTests` | The flow: starting, connecting, offline, which pages load where |
| `ServerChoiceTests` | The connect screen's Production, Development and typed choices |
| `AddressTests` | Reading and tidying a typed CORA address |
| `ProbeTests` | What counts as Trove, something else, or no answer |
| `TroveSettingsTests` | Reading and writing `desktop.json` |
| `RenderTests` | Draws the connect and offline screens to PNGs, in `TROVE_SCREENSHOTS` when set |

The app's own tests are in `tests/Trove.Tests`, with bUnit for screens.

```bash
dotnet test Trove.slnx
TROVE_SCREENSHOTS=docs/screenshots/desktop dotnet test tests/Trove.Desktop.Tests --filter RenderTests
```

Back to the [guide's contents](README.md).
