---
title: How Trove works
summary: The pieces, where each runs, and one item from Backlog to Done.
---

# How Trove works

Trove is a private media queue: what to read, watch and play, what you own, what you're in the middle of, what you've
finished, and how the year's goals are going. It has no social layer and runs on your tailnet. It is three pieces in
this repo and one in CORA's.

| Piece | Where it lives | What it does |
| --- | --- | --- |
| **The web app** | `src/Trove.App` (Blazor WebAssembly) | The app CORA serves at `/trove/`: the start-up wiring, the HTTP clients and the offline service worker |
| **The screens** | `src/Trove.UI` (Razor class library) | Every page, the layout, the board pieces, the theming and these docs |
| **The rules** | `src/Trove.Core` | The model and the rules that need no screen: status words, star ratings, the full-game filter, CSV imports, goal pace |
| **The desktop window** | `src/Trove.Desktop` (Avalonia 12) | A thin window that opens `/trove/` from your CORA server and keeps the last board for when it can't |
| **The Trove module** | `backend/CORA.Trove` in the CORA repo | Keeps everyone's shelves, syncs YouTube and Steam, looks things up, and answers CORA's searches |

Trove has no database and no sign-in of its own. The module keeps the data, and CORA's sign-in covers the app.

## The big picture

```mermaid
flowchart LR
    you(["You"])
    subgraph shell["Desktop window, browser tab or phone"]
        app["Trove app<br/>/trove/"]
    end
    subgraph cora["CORA server"]
        api["cora-api"]
        admin["Admin → Modules → Trove"]
        agent["CORA's chat agent"]
    end
    subgraph module["Trove module (cora-trove)"]
        v1["Trove API /v1"]
        tools["CORA's tools /v1/agent"]
        work["Background work<br/>YouTube, Steam, Open Library"]
        db[("trove.db<br/>SQLite")]
    end
    outside["YouTube · Open Library<br/>Wikidata · Steam"]

    you --> app
    you --> admin
    app -- "/trove/api/..." --> api
    admin --> api
    api -- "forwards with service key + subject" --> v1
    agent -- "searches" --> tools
    v1 --> db
    tools --> db
    work --> db
    work --> outside
    v1 -- "lookups" --> outside
```

Everything the app loads comes from CORA's address, so the app shares CORA's sign-in cookie and works on any device
that can reach CORA.

## Rules of the house

These hold everywhere in the code, and the rest of this guide leans on them.

- **Trove is the source of truth.** Outside services only add and update what they find. An import fills gaps; it never
  undoes a change you made in Trove.
- **The app is a client only.** All data, syncing and lookups are the module's. The app never keeps a shelf of its own
  apart from the offline copy the service worker saves.
- **Status is separate from ownership.** Where a thing sits on the board (Backlog, Up next, In progress, Done, Skipped)
  says nothing about whether you own it. A book counts once whatever formats you own.
- **Settings live in CORA.** The YouTube key, the channels, the Steam key, CORA's address and the Open Library contact
  are kept by the module and changed in CORA under **Admin → Modules → Trove**, so every device shares them.
- **Each CORA account has its own shelves.** Every row in the module's store carries the signed-in subject, and every
  query filters on it.

## One item, start to finish

A book, from the moment you add it to the moment you finish it:

```mermaid
sequenceDiagram
    actor You
    participant App as Trove app
    participant CORA as cora-api
    participant Mod as Trove module
    participant OL as Open Library

    You->>App: Books → + Add, search a title
    App->>CORA: GET /trove/api/books/search?q=...
    CORA->>Mod: GET /v1/books/search?q=...
    Mod->>OL: search (through the rate gate)
    OL-->>App: matches
    You->>App: Pick one
    App->>CORA: POST /trove/api/books
    CORA->>Mod: POST /v1/books
    Mod-->>App: the book, in Backlog
    You->>App: Start
    App->>CORA: POST /trove/api/books/{id}/move (Reading)
    You->>App: Mark done
    App->>App: Ask for a rating
    App->>CORA: POST /trove/api/books/{id}/move (Done, today)
    Mod->>Mod: Add today to the book's reads, forget its resume point
    Mod-->>App: the book, in Done
    App->>App: Show Undo for 8 seconds
```

1. **Add** searches Open Library through the module, or takes a title and author typed in. The book lands in Backlog.
2. **A move** goes to the module, which applies the kind's rules (for a book, moving into Done records the day) and
   saves.
3. **Done** asks for a 0.25 to 5 star rating first. "No rating" still finishes it.
4. **Undo** sits under the board for 8 seconds after a move, and puts things back exactly as they were.
5. **Goals** counts the book once in this year's books goal, whatever format you read it in.

## Screens and addresses

Every address is under `/trove/`.

| Address | Screen |
| --- | --- |
| `/trove/` | Home: a shelf each for playthroughs, articles and books, in progress first, then up next |
| `/trove/library` | Library: chips for each kind |
| `/trove/library/youtube` | Full playthroughs, with Sync now and Show skipped |
| `/trove/library/youtube/watch/{videoId}` | A playthrough in the in-app player |
| `/trove/library/articles` | Reading list |
| `/trove/library/articles/read/{id}` | An article in the in-app reader |
| `/trove/library/books`, `/trove/library/books/import` | Books, and the Goodreads and Audible import |
| `/trove/library/board-games`, `/trove/library/board-games/{id}` | Board games, and one game's page with its plays |
| `/trove/library/movies-tv` | Movies and TV on one board, with a Movies / TV filter |
| `/trove/library/movies/{id}`, `/trove/library/shows/{id}` | A movie's page, and a show's page with its episodes by season |
| `/trove/goals` | The yearly books goal |
| `/trove/sources` | Where things come from |
| `/trove/settings` | This window, CORA, Docs and Theme |
| `/trove/docs`, `/trove/docs/{page}` | This guide |
| `/trove/desktop/change-cora-address` | Caught by the desktop window; a plain browser shows a note |

> **Under review, not on `main` yet:** a real Library front door and a goal for every kind (branch
> `feat/library-goals`), video games from Steam with resume points on every device (`feat/steam-resume`; the module
> side is merged in CORA), and a polish pass across the screens (`feat/polish`). Until they merge, the Library page's
> columns are placeholders and Games is a chip with no screen.

Next: [Working with CORA](02-cora-integration.md).
