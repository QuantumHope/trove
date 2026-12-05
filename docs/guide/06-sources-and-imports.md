---
title: Where things come from
summary: The YouTube sync, CORA's feeds, the book imports and lookups, the board game search, the movie and show searches, and what each may change.
---

# Where things come from

Trove is the source of truth. A source only adds rows and fills in details; it never moves something you moved, and
running it again is safe. Every source runs in the module, except the book file imports, which the app reads first.

```mermaid
flowchart LR
    subgraph outside["Outside"]
        yt["YouTube Data API"]
        ol["Open Library"]
        wd["Wikidata"]
    end
    subgraph cora["CORA"]
        feeds["CORA's feeds"]
        module["Trove module"]
    end
    files["Goodreads or Audible CSV"]
    app["Trove app"]

    yt -->|"every 6 hours"| module
    feeds -->|"when you look"| module
    ol -->|"one book at a time"| module
    wd -->|"while you search"| module
    files --> app -->|"rows only"| module
```

The **Sources** screen lists these, with a link to each one's shelf or import.

## Full playthroughs from YouTube

- The channels and each channel's rule are set in CORA under **Admin → Modules → Trove**, with the YouTube key
  (CORA's ADR-131).
- `YouTubeSyncWorker` syncs at start and then every 6 hours, and saving a key or adding a channel syncs straight away.
  The first sync of a channel reads all its uploads; later ones stop at the newest already seen. New videos land in
  Backlog, and a video already on the board keeps its column, rating and day (`YouTubeSync`).
- A channel's rule picks what counts (`ChannelRule`):
  - **Full games** (`FullGames`): the title must say "full game", and a numbered part ("walkthrough part 3", "let's
    play part 12") is left out (`FullGameFilter`).
  - **Long videos** (`LongVideos`): anything 20 minutes or longer.
- Without a key nothing syncs, and the settings panel says no key is set yet.

## The reading list and CORA's feeds

- A link you add is saved with the title you give it, or its address when you give none. Adding it can also ask CORA
  to read the page.
- A feed in CORA set to send to Trove adds its posts to everyone's reading list in Backlog (CORA's ADR-130). Feeds stay
  CORA's: it fetches them on its own schedule, and the module only copies what CORA already has.
- That copy runs when you look, not on a timer, because the posts are per person: opening the reading list, or asking
  CORA's chat about it, catches it up at most once every 5 minutes (`FeedSync`). A catch-up reads up to 10 pages of 200
  posts, so a big first sync spreads over a few looks.
- A post whose link is already on your list leaves that row as it is.
- Without `cora.base_url` set, the list has no feed posts and says nothing about it.
- Sending an article to CORA's knowledge goes the other way: the module asks CORA to import the page, then reads the
  changeset back for the status on each row.

## Books

### Adding one

**Add book** searches Open Library by title, author or ISBN through the module. If it isn't there, type it in. One book
holds every format you own, so adding an audiobook of a book you have in print ticks a box instead of adding a row.

### Imports

The app reads the file in the browser and sends CORA only the rows (`BookExports`), so the module never sees the file.
Columns are found by name, so a column added or moved in a later export doesn't break it.

| From | File | Where books land | Owned |
| --- | --- | --- | --- |
| **Goodreads** | **My Books → Import and export → Export library** | Want to read → Backlog, Currently reading → In progress, Read → Done with the finish day and rating | Only where Goodreads says you own a copy |
| **Audible** | The Audible Library Extractor browser extension, as CSV (its Goodreads-style CSV works too) | Finished → Done, started → In progress, the rest → Backlog | Every book, as an audiobook |

- Each import runs twice: first as a dry run, so the screen can say how many it would add or update, then for real.
- An import only fills gaps (CORA's ADR-142). A book already in Trove is matched by its Goodreads id, ASIN, ISBN, or
  title and first author. The import adds formats, identifiers, a finish day, and a rating where none was set or
  cleared in Trove, and moves a book only out of Backlog.
- Kindle and an ePub folder are listed on Sources as planned. Amazon has no real export to build on yet.

### Covers and details

`BookLookupWorker` matches books to Open Library works one at a time, through a shared gate that allows 1 request a
second, or 3 with `openlibrary.contact` set. A thousand-book import fills in over about seventeen minutes, or six with a
contact.

- New books are looked at first, oldest added first, then the one tried longest ago.
- A failure waits and tries again (1, then 5, then 30 minutes) rather than marking the book not found, because Open
  Library being down says nothing about the book.
- With nothing to do the worker sleeps for 10 minutes, and adding books wakes it early.

## Board games

**Add game** searches Wikidata by name (CORA's ADR-145): free, no key, and anyone may reuse it. A lookup is two or three
reads of the public API, and an answer is kept for 10 minutes. Wikidata knows fewer games than a hobby site, so the panel always
offers typing the game in, and a failed lookup shows a message rather than an error.

## Movies and TV

**Add** searches Wikidata for a movie or TVmaze for a show (CORA's ADR-151). Neither needs a key. TMDB is ruled out,
because its terms forbid use with an AI-based application. Like board games, an answer is kept for 10 minutes, a failed
lookup shows a message, and typing one in is always offered.

- A show picked from TVmaze brings its episode list. A running show's page reads TVmaze again when the list is over three
  days old, waiting at most 4 seconds before showing what it has, or at once with **Check for new episodes**. A refresh
  keeps your place, or the nearest earlier episode if TVmaze dropped it.
- A show typed in has no episode list, so it has no place to keep.
- Show details are TVmaze's (CC BY-SA), and each show's page links back to it.

## Steam

Steam's Web API needs a free key, pasted in CORA's **Admin → Modules → Trove** (CORA's ADR-149). Each account connects
its own profile under **Settings → Steam**; without a key, that section says so and, for CORA's admin, links to the
key's page. `SteamSyncWorker` wakes at most hourly and reads each connected profile not read within
`Steam:SyncInterval` (24 hours), and **Sync now** (on the Steam shelf or in Settings) reads it straight away. A read brings the owned
games, their playtime and when each was last played, and Steam's own header art shows on each card (the game's
initials when it won't load). If Steam refuses the key, can't be reached, or keeps the profile's games private, the
shelf says so in a sentence. Sources shows whether Steam is connected and links to the shelf.

Next: [Saving and loading state](07-saving-and-loading-state.md).
