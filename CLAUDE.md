# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Trove is a private, single-person media queue: what to read, watch, play and listen to (books in any format, YouTube
from chosen creators, movies and TV, games, board games, and articles from CORA's reading list), with status, ownership
and yearly goals. No social features. It is part of the HopeLab bench (`QuantumHope/HopeLab`), which launches it from
`hopelab-app.json`.

Trove is a client only. Its data model, the YouTube sync and the API are CORA's Trove module (`backend/CORA.Trove` in
`QuantumHope/CORA`, ADR-126), and CORA serves this app at `/trove/`. Trove has no database and no sign-in: CORA's
cookie covers it. Its settings (CORA's address, the YouTube and Steam keys, the channel list) belong to the module and are changed
in CORA's Admin → Modules (ADR-131). The one Trove itself can set is CORA's address: `SetupPrompt` asks for it at start
when `api/setup` says it's missing and the caller can set it (`CanSetCoraAddress`, CORA's admin), and Settings shows
what is set and reads it again after a save (`ITroveSetup.Changed`). Each account's Steam profile is the other thing set
in Trove: Settings → Steam connects it (`IGameLibrary.ConnectSteamAsync`), and only when the module has a Steam key
(`SteamStatus.KeySet`; `CanSetKey` adds a link to CORA's Admin → Modules).

## Commands

```bash
dotnet build Trove.slnx
dotnet test Trove.slnx
dotnet publish src/Trove.App -c Release -o artifacts/trove   # set Trove:StaticFilesPath on cora-api to artifacts/trove/wwwroot
dotnet run --project src/Trove.Desktop                       # the desktop window
TROVE_SCREENSHOTS=docs/screenshots/desktop dotnet test tests/Trove.Desktop.Tests --filter RenderTests
```

## Layout

- `src/Trove.App` is the standalone WebAssembly app. `wwwroot/index.html` has `<base href="/trove/">`, and the PWA
  pieces (`manifest.webmanifest`, `service-worker.js`, `icon.svg`) sit beside it. `CoraApiHandler` puts
  `Accept: application/json` and `X-Requested-With: XMLHttpRequest` on every call (CORA refuses writes without the
  second, and only answers 401 instead of redirecting when the first is there), and sends a lapsed sign-in to CORA's
  `/signin?returnUrl=...`. It turns CORA's 409 (module off) and 502 (module unreachable) into readable messages.
- `src/Trove.UI` is a Razor class library with every screen, the layout and the theming, so a MAUI Blazor Hybrid shell
  can reuse it later. Put new screens and components here. `HttpPlaythroughLibrary` calls `api/playthroughs`, which is
  CORA's `/trove/api/playthroughs`; `HttpBookLibrary` calls `api/books` and `api/goals/books/{year}` the same way, `HttpGameLibrary` calls `api/games` and
  `api/steam`, and `HttpResumeStore` calls `api/resume/{kind}/{itemId}` (kind is the enum name: `Playthrough`,
  `Article`, `Book`). `MoviesTv/HttpMoviesTvBoard` calls
  `api/movies-tv`, `api/movies/...` and `api/shows/...` (404 becomes `KeyNotFoundException`, 400 an `ArgumentException`
  for adds, edits and lookups and an `InvalidOperationException` otherwise). `MoviesTv/` also holds the rows, the add
  panel and `MoviesTvRestore` (Undo after Remove, and putting back a show's place); the pages are `Pages/MoviesAndTv`,
  `MoviePage` and `ShowPage` (named so to stay clear of the `ShowDetail` record and the `MoviesTv` namespace). Links into CORA (such as `CoraLinks.Modules`) are root-relative, since CORA and
  Trove share an address.
- `src/Trove.Desktop` is the desktop window (Avalonia 12 and `Avalonia.Controls.WebView`, the HopeLab Bench's
  stack). It opens `{CORA}/trove/` in the system's web view and has only two screens of its own, connect and offline;
  `ShellViewModel` holds the whole flow and `MainWindow.axaml.cs` only wires the web view to it. It adds
  `TroveDesktop/<version>` to the user agent, which `Trove.UI`'s `DesktopShell` reads (`desktop.js`) to show the
  "This window" card on Settings. That card links to `desktop/change-cora-address`; the window catches the link
  (`ShellRoutes.ChangeAddress`) and shows its connect screen. Keep the two paths in step. The connect, starting and
  offline screens are `ConnectFlow<TroveSession>` and `ConnectView` from Shared's `MattEland.HopeLab.Avalonia.Connect`;
  Trove supplies only `TroveOpener` (what CORA's answer means for Trove, and when a saved copy may open offline),
  `TroveSettings` (the `IServerAddressStore`) and the two tailnet CORAs in `KnownCoraServers`. Fix a connect-flow bug in
  Shared, not here. Settings live in `~/.trove/desktop.json` (`TROVE_HOME` moves the folder; keys `coraAddress`, `theme`,
  `openedTrove`); the web view's storage, with the saved board, in `~/.trove/webview`. Links that open a new tab go to
  the system browser.
- Offline: `service-worker.js` answers a failed `/api/` read from its last copy and marks it with `X-Trove-Saved-At`.
  `ConnectionHandler` (under `CoraApiHandler`) feeds `ConnectionStatus`, which `OfflineBanner` shows under the header,
  and turns "Failed to fetch" into a sentence. This works for the phone PWA too.
- `src/Trove.Core` holds the model and the rules that need no UI (watch states, star ratings, the full-game title
  filter, what a move does to the rating and watched date). `Books/` holds the book wire types, the CSV reader and
  `BookExports` (which turns a Goodreads or Audible Library Extractor file into import rows in the browser, by header
  name), and `GoalPace`. CORA's module owns what a move does to a book's reads: moving into Done records the `Today`
  sent with it, and moving out of Done removes only a read on that day. A move with `KeepReads` changes neither, which
  Undo and `BookRestore` (Undo after Remove) use so a book in Done with no finish day comes back without one.
  `Games/` holds the video game and Steam wire types, `IGameLibrary` and `VideoGameStates` (labels, next step, playtime
  wording). A video game with `State` null is on the Steam shelf only; the board shows the rest
  (`Games.razor`, `/library/games`), and `SteamGames.razor` (`/library/games/steam`) is the shelf. A Steam game is never
  removed, only sent back to the shelf (Move with no state); a typed game is removed.
  `Resume/` holds resume points: one spot per playthrough (seconds), article (percent) or book (page, percent or
  audiobook seconds), kept in CORA. `ResumeRules` decides: the newest `At` wins and on a tie CORA's stands; a local
  spot newer than CORA's is pushed; the device label is "desktop window" (the TroveDesktop user agent), "phone" (a mobile
  user agent or a narrow touch screen) or "browser". `ResumeFormat` says them ("Page 112 of 380", "45% read",
  "4:12 in", "from your phone"). In `Trove.UI`, `ResumeSpots` adds this device's label and the clock and turns a failed
  read into nothing. `player.js` still keeps a local copy per video in `localStorage` as `{s, at, saved}` (an old plain number
  reads as `at` 0), reports the position to `Watch.razor` every 15 s while playing and on pause or page hide, and
  `Watch.razor` saves it to CORA. CORA's module deletes a spot when its item moves into Done or is removed; the pages
  drop it from view the same way and put it back on Undo with its own `At` and device.
  `MoviesTv/` holds the movie and show wire types, `ScreenStates` (columns, forward steps, wishlist) and `ShowProgress`
  (episode codes, the next aired episode, the "Next: S2 E4" line, seasons). Its `RateRequest` has the same name as
  `Playthroughs.RateRequest`, which `_Imports.razor` brings in everywhere, so `Trove.Core.MoviesTv` is imported per file
  and Razor uses a target-typed `new(...)` for it. CORA's module owns what a progress change does to a show's column.
  CORA's module keeps a copy of the wire types and rules; keep the two in step.
- `tests/Trove.Tests` covers the theme catalog against Shared's CSS, the layout and the board with bUnit, and the
  rules. `tests/Trove.Desktop.Tests` covers the window's flow, address parsing and settings, and renders its screens
  headlessly to PNGs (`RenderTests`).

## Docs

`docs/guide` is how Trove works inside, page by page, in the shape of Tableside's guide: numbered `NN-slug.md` files,
each with `title` and `summary` front matter, Mermaid diagrams with no colours set (the reader themes them), and a
`Next:` link at the end. The same files show in the app under Settings → Docs (`Trove.Core/Docs/GuidePages`,
`Trove.UI/Pages/Docs.razor`), where the README isn't a tab and a page's slug is its file name without the number.

- Keep the guide in step with the code. A change that alters what a page says changes the page in the same branch.
- A new page gets the next number, a row in `docs/guide/README.md`, and the `Next:` link on the page before it.
- Work that isn't on `main` yet goes in an "Under review, not on main yet" or "Not built yet" quote callout, and moves
  into the page once it merges.
- Decisions are CORA's ADRs; add a row to `docs/adr/README.md` when CORA gains one about Trove.

## Decisions already made

These were settled with the user on Nov 25-26, 2026 (design page in the HopeLab channel, scope on HopeLab issue 16):

- Its own repo for the app. On Nov 26 the server moved into a CORA module (their words: "moving the server into a CORA
  module so you administer it from CORA and CORA can search its data but all front ends are in the client app").
- Blazor PWA now, MAUI Blazor Hybrid later.
- Trove is the source of truth; services are imports (Goodreads CSV, Audible CSV, Kindle page, ePub folder, Steam,
  YouTube creators plus rules, CORA's reading list). Metadata from Open Library, IGDB, the YouTube Data API and, for board
  games, Wikidata (Dec 3: the user turned BoardGameGeek down, "I'd love a different data source than bgg"; typing a game
  in is the fallback). Movies come from Wikidata and TV shows from TVmaze (Dec 4); TMDB is ruled out, since its API
  terms forbid use with an AI-based application. Don't use TMDB anywhere.
- Sign-in is CORA's; the module sees CORA's forwarded subject, so each account has its own board.
- Status (Backlog, Up next, In progress, Done, Skipped; the wire names stay New, WatchNext/ReadNext, Reading and Ignored;
  board games and video games use the words themselves) is separate from ownership (copies). A book counts once in any
  format.

## Themes

Trove takes everything shared from `MattEland.HopeLab.Shared`, a git submodule in `external/shared` (picked by the
user on Nov 29, 2026 over NuGet packages). A fresh clone needs `git submodule update --init`; a CI job needs
`submodules: recursive`. The desktop window references Shared's `MattEland.HopeLab.Avalonia` (themes, styles, theme
service) and `MattEland.HopeLab.Avalonia.Connect` as projects, and `build/HopeLabThemes.targets` copies Shared's
`tokens/css` into `src/Trove.UI/wwwroot/themes/` on every build (git-ignored).

- Change a theme or the connect flow in `MattEland.HopeLab.Shared`, never in the copied CSS or here. Then move the
  submodule to the new Shared commit (`git -C external/shared checkout <commit>` and commit `external/shared`).
- `src/Trove.UI/Theming/ThemeCatalog.cs` mirrors Shared's catalog (which a web app can't load).
  `ThemeCatalogTests` fails when Shared gains, renames or drops a theme; update the list to match.
- Style with the tokens (`--surface-*`, `--text-*`, `--accent-*`, `--border-*`, `--font-*`, `--type-*`, `--space-*`) in
  `src/Trove.UI/wwwroot/trove.css`. Don't hard-code colours, or one of the 24 themes will break.
- The shell and picker follow CORA's: the main areas as a tab strip in the header (a bottom bar below 768px), and a
  theme button that opens the theme list (System, then light themes, then dark, each with a thumbnail drawn in its own
  `data-theme`). `ThemePreference.cs` holds the rules; `ThemeToggle`, `ThemeList` and `ThemeThumbnail` draw them.
- The choice is kept in `localStorage` (`trove.theme`; nothing stored means System, which follows the device between
  Light and Dark) and applied by `theme.js` in `<head>` before first paint.
- The themes name faces (Inter, JetBrains Mono, VT323 and others) that Shared carries only inside its Avalonia
  library, so the browser falls back to whatever the device has.

## Screenshots

Bring screenshots of every screen a change touches. `docs/screenshots/` holds the current set (desktop, a light theme,
a styled dark theme, and phone width).
