---
title: How the app is composed
summary: Trove.App, Trove.UI and Trove.Core, the layout, the HTTP clients and how errors read.
---

# How the app is composed

The app is three projects, split so the screens can move into a MAUI Blazor Hybrid shell later without bringing the
browser's start-up code with them.

```mermaid
flowchart TB
    subgraph appProj["Trove.App · Blazor WebAssembly"]
        program["Program.cs<br/>wiring"]
        handlers["CoraApiHandler → ConnectionHandler"]
        sw["service-worker.js<br/>offline copies"]
    end
    subgraph ui["Trove.UI · Razor class library"]
        pages["Pages/"]
        layout["Layout/"]
        board["Board/<br/>row menu, Undo"]
        clients["Http*Library clients"]
        theming["Theming/"]
        docs["Docs/<br/>this guide"]
    end
    subgraph core["Trove.Core · no UI"]
        model["Wire types and status words"]
        rules["Rules: ratings, moves, filters,<br/>CSV imports, goal pace, guide pages"]
    end
    desktop["Trove.Desktop<br/>see the desktop window page"]

    program --> handlers
    program --> clients
    pages --> clients
    pages --> board
    pages --> layout
    clients --> model
    pages --> rules
    desktop -. "opens /trove/ in a web view" .-> appProj
```

| Project | Put here |
| --- | --- |
| `src/Trove.App` | Only what the browser start needs: `Program.cs`, `CoraApiHandler`, `index.html`, the PWA pieces (`manifest.webmanifest`, `service-worker.js`, `icon.svg`) |
| `src/Trove.UI` | Every screen and component, the layout, theming and the guide's reader. New screens go here |
| `src/Trove.Core` | The model and any rule that needs no screen, so it can be tested on its own and kept in step with the module |

## Start-up wiring

`Trove.App/Program.cs` adds the two root components (`Routes` and `HeadOutlet`) and registers:

| Service | Lifetime | What it is |
| --- | --- | --- |
| `TimeProvider.System` | singleton | Today's date for moves and goals, swappable in tests |
| `ConnectionStatus` | singleton | Whether CORA answered last time, and how old the saved copy on screen is |
| `HttpClient` | scoped | `CoraApiHandler` over `ConnectionHandler` over the browser's handler, based at `/trove/` |
| `DesktopShell` | scoped | Whether the page is inside the desktop window |
| `IPlaythroughLibrary`, `IArticleLibrary`, `IBookLibrary`, `IBoardGameShelf`, `IGameLibrary` | scoped | One HTTP client per kind; `IGameLibrary` also covers Steam |
| `IResumeStore`, `ResumeSpots` | scoped | Resume points in CORA, and the helper that adds this device's label |
| `ITroveSetup` | scoped | `api/setup` and setting CORA's address |
| `IFrameChecker` | scoped | CORA's own `/web/frame-check` |

Each interface lives in `Trove.Core`, and each HTTP class in `Trove.UI`, so a test hands a page a fake library.

## The two handlers

```mermaid
sequenceDiagram
    participant Page
    participant Cora as CoraApiHandler
    participant Conn as ConnectionHandler
    participant Net as Browser / service worker

    Page->>Cora: GET api/books
    Cora->>Conn: + Accept: application/json<br/>+ X-Requested-With
    Conn->>Net: send
    alt no answer, timed out, or a proxy's non-JSON 502/503/504
        Net-->>Conn: failure
        Conn->>Conn: mark CORA unreachable
        Conn-->>Page: "Nothing saved" (read) or "Change not saved" (write)
    else an answer
        Net-->>Conn: response (maybe X-Trove-Saved-At)
        Conn->>Conn: ConnectionStatus.Observe
        Conn-->>Cora: response
        alt 401
            Cora->>Cora: load /signin?returnUrl=...
        else 409 or 502
            Cora-->>Page: a sentence saying what's wrong
        else
            Cora-->>Page: the response
        end
    end
```

- **`CoraApiHandler`** (`Trove.App`) adds the two headers CORA needs, sends a lapsed sign-in to CORA's sign-in page,
  and turns 409 (module off) and 502 (module unreachable) into sentences. `CoraProblems` reads CORA's reason out of a
  502's body, and its `Plain()` turns .NET's "Response status code does not indicate success" into a sentence that keeps
  the code, so a page never shows the raw message.
- **`ConnectionHandler`** (`Trove.UI/Connection`) tells "CORA answered" from "nothing answered". It keeps
  `ConnectionStatus` current, which `OfflineBanner` shows under the header with a **Try again** button.

## The layout

`MainLayout.razor` holds the header, the theme button, the offline strip, the setup prompt, and the page. The five areas
in `NavArea.All` show twice: as tabs in the header and as a bar along the bottom on a phone.

| Area | Address | |
| --- | --- | --- |
| Home | `/trove/` | ◆ |
| Library | `library` | ▤ |
| Goals | `goals` | ◎ |
| Sources | `sources` | ⇣ |
| Settings | `settings` | ⚙ (the guide opens from here) |

## The board pieces

Each kind's page builds its own board, from a few shared parts in `Trove.UI/Board` and each kind's row component.

- **Columns.** Backlog, Up next, In progress and Done side by side on a wide screen; Skipped joins them with **Show
  skipped**. On a phone the columns become tabs.
- **Rows.** `PlaythroughRow`, `ArticleRow`, `BookRow`, `BoardGameRow` and `VideoGameRow` each show the item, its one
  next step (Up next, Start, Mark done, Log play), a ✕ to skip while it sits in Backlog or Up next, and a ⋯ menu for the
  rest. On a wide screen the actions sit on the right of the row; on a phone they shrink to a compact strip under it.
- **`RowMenu`** is a real menu: arrow keys, Home and End move through it, Escape or a pick closes it and puts focus back
  on the ⋯ button (`menu.js`).
- **`UndoToast`** shows a `Notice` for 8 seconds with **Undo**. A newer note isn't wiped by an older undo finishing.
- **Ratings.** `RatingDialog` asks for stars when a playthrough, book or video game moves to Done; `GameRatingDialog`
  does the same for board games. Articles aren't rated. See [Kinds and the board](05-kinds-and-the-board.md).

## Theming

The 24 shared HopeLab themes (6 light, 18 dark) come from the `external/shared` submodule
([MattEland.HopeLab.Shared](https://github.com/QuantumHope/MattEland.HopeLab.Shared)). Every build copies their CSS
into `Trove.UI/wwwroot/themes`, which git ignores, so change a theme in Shared, never here. `theme.js` sets
`data-theme` on the page before it first paints and keeps the choice in `localStorage['trove.theme']`; with none,
**System** follows the device between Light and Dark. `ThemeCatalogTests` checks the catalog against the CSS.

## The guide's reader

**Settings → Docs** opens `Pages/Docs.razor` at `/trove/docs/{page}`: a tab per page down the side, or a row of tabs on
a phone. The pages in `docs/guide` are built into `Trove.Core` as embedded files, so the guide works offline and is
always the version the app was built from. `Trove.Core/Docs/GuidePages` reads each page's number, front matter and
links, and `Trove.UI/Docs/GuideMarkdown` turns it into HTML with Markdig:

- raw HTML in a page shows as text, and headings get GitHub's ids, so `page.md#heading` lands in the same place here
  and on GitHub;
- a link to another page opens that page's tab, a `#heading` link stays on the page, a link to any other file in the
  repo opens it on GitHub, and a web link opens in a new tab;
- a `mermaid` block is drawn by `docs.js`, which loads Mermaid from jsDelivr only on a page that has one, draws it in
  the theme on screen, and draws it again when the theme changes. Offline, or if Mermaid can't load, the diagram's text
  shows instead.

A test (`GuidePageTests`) follows every link in the guide and fails if a page, heading or repository file it points to
is missing.

## Tests

`tests/Trove.Tests` uses xUnit and bUnit. Pages are rendered with fake libraries and driven like a person would, and
the rules in `Trove.Core` are tested on their own. `tests/Trove.Desktop.Tests` covers the desktop window (see
[The desktop window](08-desktop-window.md#tests)).

```bash
dotnet build Trove.slnx
dotnet test Trove.slnx
```

Next: [How the module is composed](04-module-composition.md).
