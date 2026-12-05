---
title: Saving and loading state
summary: What the module stores and how, what the browser keeps, and how a saved board opens when CORA is away.
---

# Saving and loading state

Everything that matters is kept by the module, in its own SQLite file. The app keeps only a theme, where you stopped in a
video, and a copy of what it last saw so it can open without a connection.

```mermaid
flowchart LR
    app["Trove app"] -->|"every read and change"| api["/trove/api on cora-api"] --> module["Trove module"] --> db[("trove.db")]
    app --> local["localStorage: theme, video spot"]
    app --> sw["Service worker"] --> cache[("Cache: trove-shell-v2")]
```

## The module's store

- **One file, one owner.** The module keeps `trove.db` (connection string `TroveDb`, `Data Source=trove.db` by
  default) and no other process opens it (CORA's ADR-126).
- **Migrations run at start.** `MigrateTroveStoreAsync` applies any new EF Core migration before the module answers,
  then turns on SQLite's write-ahead log so reads don't wait on a write.
- **Per account.** Every row of yours carries your `Subject`, the account CORA forwards, so the same file holds everyone's
  shelves apart. The YouTube catalogue is shared, since a video is the same for everyone; whether you've watched it is
  yours.
- **Keys stay secret.** The YouTube and Steam keys are kept in `module_settings`, encrypted with ASP.NET Core Data
  Protection. If the key ring changes, the settings panel says the saved key can't be read and asks for it again.

### Tables

| Table | Keyed by | Holds |
| --- | --- | --- |
| `youtube_channels` | channel id | The channel list and each channel's rule |
| `youtube_videos` | video id | Every video a sync kept, shared |
| `video_states` | subject, video id | Your column, rating and day watched for a video |
| `articles` | subject, id | Your reading list; the id is a hash of the address, so a link saved twice is one row |
| `feed_cursors` | subject | How far your copy of CORA's feed posts has got |
| `books` | subject, id | Your books, formats, rating, and Open Library match |
| `book_reads` | subject, book id, day | Each day you finished a book |
| `book_goals` | subject, year | Your books goal for a year |
| `board_games` | subject, id | Your board games, owned or wishlist |
| `board_game_plays` | subject, id | Each play logged |
| `movies` | subject, id | Your movies, owned or wishlist, with the day watched |
| `shows` | subject, id | Your TV shows, with the last episode you watched |
| `show_episodes` | subject, show id, season, number | Each show's episode list as TVmaze last gave it |
| `steam_profiles` | subject | Your connected Steam profile |
| `video_games` | subject, id | Your video games, from Steam or typed in |
| `resume_points` | subject, kind, item id | Where you stopped in a video, an article or a book |
| `module_settings` | key | The module's settings from Admin |

```mermaid
erDiagram
    youtube_channels ||--o{ youtube_videos : uploads
    youtube_videos ||--o{ video_states : "watched by"
    books ||--o{ book_reads : "finished on"
    board_games ||--o{ board_game_plays : "played on"
    shows ||--o{ show_episodes : "episodes"
```

`steam_profiles`, `video_games` and `resume_points` arrived with CORA's `AddGamesAndResumePoints` migration, which is on CORA's `main`.
Trove's screens for them are still under review (see [Kinds and the board](05-kinds-and-the-board.md#kinds-still-to-come)).

### Migrations so far

`InitialCatalogue`, `AddReadingList`, `AddFeedCursors`, `AddArticleChangeset`, `AddChannelList`, `AddBooks`,
`AddBoardGames`, `AddGamesAndResumePoints`, `AddMoviesTv`. They live in `backend/CORA.Trove/Storage/Migrations` in CORA's repo. A new
one runs on the next deploy of the module.

## What the browser keeps

| Where | Key | What |
| --- | --- | --- |
| localStorage | `trove.theme` | The theme you picked; nothing means System, which follows the device |
| localStorage | `trove.resume.<videoId>` | Seconds into a video, saved once past 5 seconds and removed when it ends |
| Cache Storage | `trove-shell-v2` | The app's files and the last answer to each API read |

The video spot stays in that browser. Moving it into the module, so every device picks up where you stopped, is on
`feat/steam-resume`.

## Opening without CORA

The service worker (`Trove.App/wwwroot/service-worker.js`) goes to the network first and falls back to its saved copy,
so the installed app and the desktop window open with the last board they saw.

```mermaid
sequenceDiagram
    participant App as Trove app
    participant SW as Service worker
    participant CORA as cora-api
    App->>SW: GET /trove/api/...
    SW->>CORA: same request
    alt CORA answers in time
        CORA-->>SW: answer
        SW->>SW: keep a copy, stamped X-Trove-Saved-At
        SW-->>App: answer
    else no answer in 20 seconds, or the proxy says CORA is down
        SW-->>App: the saved copy
        App->>App: say it's offline, and how old the board is
    end
```

- **Only same-origin GETs** are kept. Every change goes straight to CORA, so nothing is queued while you're away.
- **Waiting.** A request to a CORA that's off the tailnet hangs rather than failing, so the saved copy answers after
  4 seconds for Trove's own files and 20 seconds for API reads, which can be slow while CORA builds a board.
- **Proxy errors.** A 502, 503 or 504 that isn't CORA's own JSON problem came from the proxy in front of CORA, so it
  counts as offline. CORA's own 502, when the module is down, passes through.
- **Saved time.** API copies carry `X-Trove-Saved-At`, which `ConnectionStatus` reads to say how old the board is.
- **Size.** The cache keeps the 300 newest entries, so old fingerprinted files from past deploys don't pile up.
- **First visit.** The worker starts after the page, so on the first visit the page sends it the files it loaded and
  the worker keeps the ones it lacks (`Trove.App.lib.module.js`). Then it sets `window.troveOffline.saved`, which the
  desktop window reads to know a saved copy exists.

Next: [The desktop window](08-desktop-window.md).
