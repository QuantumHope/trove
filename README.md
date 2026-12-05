# Trove

An ingestion hub for media I want to consume or track: what to read, watch, play and listen to, what I own, what I'm in
the middle of, what I've finished, and how the year's goals are going. Private, on my tailnet, with no social layer.

Part of the [HopeLab](https://github.com/QuantumHope/HopeLab) bench.

## How it fits with CORA

Trove is only the app. Its data, the YouTube sync and the API live in CORA's Trove module (CORA ADR-126), and CORA
serves this app at `/trove/`. So Trove works on any device that can reach CORA, signs in with CORA's sign-in, and
needs no database of its own. Its settings (CORA's address, the YouTube and Steam keys and the channel list) are kept by the module
and changed in CORA under **Admin → Modules → Trove**. If the module doesn't know CORA's address yet, Trove asks CORA's
admin for it when it starts, filled in with the site's own address. CORA's assistant can search the board too.

## What is in here

| Folder | What it is |
| --- | --- |
| `src/Trove.App` | The WebAssembly app CORA serves at `/trove/`, with its service worker and web app manifest. |
| `src/Trove.UI` | Every screen, the layout and the themes, as a Razor class library. |
| `src/Trove.Core` | The shapes and rules the screens share with CORA's API: columns, ratings, imports, the guide's pages. |
| `src/Trove.Desktop` | A thin Avalonia window that opens `<your CORA>/trove/`. |
| `tests/Trove.Tests` | The app's xUnit and bUnit tests. |
| `tests/Trove.Desktop.Tests` | The window's tests, run headless. |
| `external/shared` | MattEland.HopeLab.Shared as a git submodule: themes, the window shell and the connect screen. |
| `docs/guide` | [How Trove works inside](docs/guide/README.md), with diagrams. The same pages show in Trove under **Settings → Docs** and on HopeLab's Docs tab. |
| `docs/adr` | [Decisions](docs/adr/README.md). They're CORA's ADRs, since the module lives there; this folder lists them. |
| `docs/screenshots` | The current screenshot of every screen. |

The module itself, `backend/CORA.Trove`, is in [CORA's repository](https://github.com/QuantumHope/CORA).

## Status

The layout, navigation and the 24 shared HopeLab themes, plus the first feature: **full playthroughs**
(Library → Full playthroughs, `/trove/library/youtube`). CORA reads the YouTube channels on its Trove module's list,
keeps the videos each channel's rule allows (full games only, not "Part 3" uploads, or any video of 20 minutes or more), and Trove shows them on a board: Backlog, Up next, In progress, Done and
Skipped. Videos in progress or done take a 0.25 to 5 star rating; moving one to Done asks for the rating and records
the date. Each CORA account has its own board.

**Books** (Library → Books, `/trove/library/books`) sit on the same five columns. **+ Add** searches Open Library, or
takes a title and author by hand when Open Library doesn't have it. One book is one card whatever the format: the print
copy, ebook and audiobook you own are ticks in its menu. Finishing a book asks for a rating and records the day, and a
reread adds another day. Covers load from `covers.openlibrary.org`; books added without one get it from a slow
background lookup in CORA, about one a second (three a second once a contact is set under **Admin → Modules → Trove →
Open Library**).

**Imports** (Books → Import, `/trove/library/books/import`) read a Goodreads library export or an
[Audible Library Extractor](https://github.com/joonaspaakko/audible-library-extractor) CSV in the browser, show what
would change, then send it. Goodreads shelves map to-read → Backlog, currently-reading → In progress and read → Done with
its date and rating. Running an import again only fills gaps; it never undoes a change made in Trove.

**Goals** (`/trove/goals`) holds one books goal a year that counts any format. A book finished twice in one year counts
once. The page shows how far along the year is against the target and lists the books finished.

**Board games** (Library → Board games, `/trove/library/board-games`): search Wikidata by name and pick the game, or
type it in, with a picture link if you like, saying whether you own it or want it. Each game has the same five columns,
a rating, and the plays you log (day, who played, a note); logging a play starts a game that hadn't been. The Backlog
holds games you own but haven't played and your wishlist, marked apart, and the shelf can show all, owned or wishlist.
Each game has its own page listing its plays. CORA's Trove module keeps the shelf and asks Wikidata; nothing needs a key.

![Board games](docs/screenshots/board-games.png)
![Adding a board game](docs/screenshots/board-games-add.png)
![A board game's page](docs/screenshots/board-game.png)

**Movies and TV** (Library → Movies and TV, `/trove/library/movies-tv`): one board for both, told apart by a kind tag
and a Movies / TV filter beside the All / Owned / Wishlist one. Search Wikidata for a movie or TVmaze for a show and
pick it, or type either in. A movie's ✓ Watched moves it to Done with the day and asks for a rating. A show keeps your
place: its ✓ Watched button marks the next aired episode, the show's page lists every season with "Watched up to here",
and watching the last episode of an ended show moves it to Done and asks for a rating. A running show's page fetches new
episodes from TVmaze when its list is over three days old, or at once with "Check for new episodes". Every change can be
undone from the notice it leaves. Neither Wikidata nor TVmaze needs a key; show details come from
[TVmaze](https://www.tvmaze.com) (CC BY-SA), and each show's page links back to it.

![Movies and TV](docs/screenshots/movies-tv.png)
![Adding a movie or show](docs/screenshots/movies-tv-add.png)
![A show's page](docs/screenshots/show.png)
![A movie's page](docs/screenshots/movie.png)

**Video games** (Library → Games, `/trove/library/games`) sit on the same five columns, with a rating and a finish day
like the other kinds. Connect your Steam profile under **Settings → Steam** (paste your profile link or Steam ID) and
CORA brings in every game you own with its playtime. They wait on the **Steam shelf**
(`/trove/library/games/steam`), sorted by most played, recently played or name, until you add one to the board. With
**Bring games I play onto the board** on, a shelf game you start playing moves to In progress by itself, and the card
says so. Games not on Steam are typed in with **+ Add**, owned or wished for. Steam's own header art shows on each card,
with the game's initials when there's none. Disconnecting keeps the games already on your board.

![Games board](docs/screenshots/games.png)
![Games board in the Light theme](docs/screenshots/games-light.png)
![Games board in the WOPR theme](docs/screenshots/games-wopr.png)
![The Steam shelf](docs/screenshots/steam-shelf.png)
![Steam in Settings](docs/screenshots/settings-steam.png)
![Games on a phone](docs/screenshots/games-phone.png)
![The Steam shelf on a phone](docs/screenshots/steam-shelf-phone.png)

**Picking up where you left off.** Trove keeps one spot per video, article and book in CORA, so any device carries on
from the newest one. The player saves your place every 15 seconds while a video plays, and when you pause or leave,
then offers **Pick up at 1:02:10 · from your phone** next time. Under an article, **Stopped at** and **Save spot**
keep how far you got (cards show "45% read"). A book in progress has **Where you are…** in its menu, for a page, a
percent or audiobook time (cards show "Page 112 of 380", "38%" or "4:12 in"). Home's shelf shows the same spots. Each
spot says which kind of device saved it: the desktop window, a phone, or a browser. Finishing something forgets its spot.

## Desktop window

`src/Trove.Desktop` is a desktop window for Trove, like the other HopeLab apps: it opens your CORA's `/trove/` in a
native window, so Trove gets its own icon and taskbar entry. The first start asks which CORA to use: Production
(`cora-cortex.tail8adeb6.ts.net`), Development (`deep-thought.tail8adeb6.ts.net`) or a custom address, such as a local
`http://localhost:5173`. It starts on Production and checks that CORA serves Trove there. Change it later under
**Settings → This window → Change CORA address…** in Trove, which opens the window's **Change server** screen. Links to CORA's own pages, such as Admin → Modules, open
in your usual browser, so the window stays on Trove.

When CORA can't be reached, the window still opens Trove and shows the last board it saw, with a strip under the header
that says how old it is. Changes don't save until CORA answers again. Before Trove has opened once, there's no saved
copy, so the window says CORA can't be reached and offers **Try again**.

![The window's connect screen](docs/screenshots/desktop/connect-dark.png)

The window's shell, themes and connect screen come from
[MattEland.HopeLab.Shared](https://github.com/QuantumHope/MattEland.HopeLab.Shared), which sits in `external/shared`
as a git submodule. Clone with `--recurse-submodules`, or fetch it once in an existing clone:

```bash
git submodule update --init
dotnet run --project src/Trove.Desktop
```

It keeps its files in `~/.trove` (or the folder in `TROVE_HOME`): `desktop.json` for the address and theme, and
`webview/` for the web view's storage, where the saved board lives. It uses each system's own web view: WebView2 on
Windows (part of Windows 10 and 11), WebKit on macOS, and WebKitGTK or WPE WebKit on Linux, which may need installing
(`libwebkitgtk-6.0-4` on Debian and Ubuntu).

## YouTube API key

CORA's Trove module reads channels with the YouTube Data API v3, which needs a free API key. It stays on the CORA
server and is never committed.

1. In the [Google Cloud console](https://console.cloud.google.com/), create a project (or pick one).
2. Under **APIs & Services → Library**, enable **YouTube Data API v3**.
3. Under **APIs & Services → Credentials**, choose **Create credentials → API key**. Restrict it to the YouTube Data
   API v3.
4. In CORA, open **Admin → Modules**, enable Trove and paste the key into its YouTube card. CORA tries it against
   YouTube before saving it and starts loading the channels. Or set `YouTube:ApiKey` in the `CORA.Trove` project's user
   secrets; a key saved in Admin takes its place.
5. Add channels in the same card by @handle, channel link or a link to one of their videos.

## Steam key

CORA's Trove module reads Steam profiles with the Steam Web API, which needs a free key. Like the YouTube key, it stays
on the CORA server.

1. Sign in on [Steam's developer key page](https://steamcommunity.com/dev/apikey) and register a key (any domain name
   will do).
2. In CORA, open **Admin → Modules → Trove** and paste it into the Steam card.
3. In Trove, open **Settings → Steam** and connect your profile. Steam shares your games only when the profile's
   **Game details** are public.

## Build it

```bash
dotnet build Trove.slnx
dotnet test Trove.slnx
dotnet publish src/Trove.App -c Release -o artifacts/trove
dotnet run --project src/Trove.Desktop
```

Point CORA at the published app by setting `Trove:StaticFilesPath` on `cora-api` to `artifacts/trove/wwwroot` (the
full path), then open `/trove/` on CORA. Needs the .NET 10 SDK. See `CLAUDE.md` for the layout and the decisions
behind it.

![Home](docs/screenshots/home.png)
