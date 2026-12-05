---
title: Kinds and the board
summary: The five columns, each kind's words on the wire, and what a move, a rating or a play does.
---

# Kinds and the board

Every kind of media sits on the same five columns. What a move does differs by kind, and the module decides it.

```mermaid
flowchart LR
    backlog["Backlog"] --> upnext["Up next"] --> progress["In progress"] --> done["Done"]
    backlog -.-> skipped["Skipped"]
    upnext -.-> skipped
    skipped -. "Restore" .-> backlog
    done -. "Undo or move back" .-> progress
```

- **Backlog** is everything new: a synced video, a feed post, a book you added, a board game you own but haven't played,
  or one on your wishlist.
- **Up next** is what you've picked for soon. Home shows it after what's in progress.
- **In progress** is what you're in the middle of. Pressing play on a video, or opening an article in the reader, moves
  it here with an undo, and so does logging a play of a board game.
- **Done** asks for a rating where the kind takes one, and records the day where the kind keeps one.
- **Skipped** is out of the way but kept. It shows with **Show skipped**.

## The words on the wire

The columns were renamed in the app after the module's first kinds shipped. The JSON kept the old names so nothing
stored had to change, so each kind has its own words on the wire. The app shows the same five everywhere.

| Shown as | Playthroughs | Articles and books | Board games, video games, movies and TV |
| --- | --- | --- | --- |
| Backlog | `New` | `New` | `Backlog` |
| Up next | `WatchNext` | `ReadNext` | `UpNext` |
| In progress | `InProgress` | `Reading` | `InProgress` |
| Done | `Done` | `Done` | `Done` |
| Skipped | `Ignored` | `Ignored` | `Skipped` |

A new kind uses the words themselves, as board games and movies and TV do.

## What each kind does

| Kind | Where it comes from | Rating | Day kept | Notes |
| --- | --- | --- | --- | --- |
| **Full playthroughs** | The YouTube channels listed in Admin | 0.25 to 5 stars, in progress or done | Day watched, set on Done, cleared on leaving Done | The game's name leads each title |
| **Reading list** | Links you add, and posts from CORA's feeds that send to Trove | none | Day read, the same way | Shows whether CORA has read the page, and offers to send it |
| **Books** | Open Library search, typed in, or a Goodreads or Audible import | 0.25 to 5 stars, any column | A read per finish | One book whatever the format; print, ebook and audiobook are ticks |
| **Board games** | Wikidata search, or typed in | 0.25 to 5 stars, any column | none; plays carry their own days | Owned or wishlist; plays are progress |
| **Movies and TV** | Wikidata search for a movie, TVmaze search for a show, or typed in | 0.25 to 5 stars, any column | A movie's day watched; a show keeps the last episode watched | One board for both, told apart by a kind tag; owned or wishlist |

### Full playthroughs

- A rating can only be given in progress or done, and it can come with the move to Done.
- Moving into Done records today as the day watched; staying in Done keeps it; leaving Done clears it.
- Moving to Done forgets where you stopped in the video.

### Reading list

- Articles you added can be removed; feed articles can only be skipped, because the feed would bring them back.
- Each row shows where the page stands in CORA: **Not in CORA**, **Needs your check**, **CORA is reading**, **Ready to
  review**, **In CORA**, or **CORA couldn't read it**, with the one action that fits (send it, retry, review or view).
  Sending an article asks CORA to import the page (`add-to-cora`), and CORA's changeset does the rest.

### Books

- Moving into Done adds today to the book's reads, once a day. Moving out of Done removes only a read dated today, so a
  reread adds another day and the earlier finish stays.
- A move with `KeepReads` changes no reads. Undo, and putting a removed book back (`BookRestore`), use it, so a book in
  Done with no finish day comes back without one.
- **Goals** holds one books goal a year, from 1 to 1,000. Any format counts, and a book finished twice in one year counts
  once. `GoalPace` works out the even pace for the day and how far ahead or behind you are. The page leads with what's
  left and the weekly pace that gets there ("12 books to go, about 1 a week"); ahead or behind is a quiet note under it.

### Board games

- Any move is allowed, and no day is recorded on the game itself.
- **Log play** records a day, who played and a note. Logging a play moves a game in Backlog, Up next or Skipped to In
  progress.
- A game you don't own, in Backlog or Up next, is on your **wishlist**. The shelf can show all, owned or wishlist, and
  the two are marked apart in Backlog.
- Adding a game that was skipped puts it back in Backlog.

### Movies and TV

- One board holds both, with a Movies / TV filter beside the All / Owned / Wishlist one. Each row has a small kind tag.
- A movie's **✓ Watched** moves it to Done with today's day and asks for a rating. Leaving Done clears the day.
- A show keeps your place: its **✓ Watched** marks the next aired episode, and its page lists every season with
  **Watched up to here**. Marking an episode moves a show in Backlog, Up next or Skipped to In progress. Watching the
  last episode of a show TVmaze calls ended moves it to Done and asks for a rating. Moving a show by hand leaves its
  place alone, and clearing the place doesn't move it.
- Adding a movie or show that's already there says so; one that was skipped comes back to Backlog.

## Ratings

Stars run from 0.25 to 5 in quarter steps (`StarRating` on both sides). Moving to Done opens the rating dialog; **No
rating** still finishes the item. Undo puts the old rating back too.

## Undo

Every move, rating, removal and play shows a note with **Undo** for 8 seconds. Undo sends the opposite move with
whatever the item had before, so the module ends up where it started.

## Kinds still to come

> **Under review, not on `main` yet:**
>
> - **Video games** (`feat/steam-resume`). Connect a Steam profile in Settings; the module reads your library and
>   playtime with the key set in Admin (CORA's ADR-149). Owned games wait on a Steam shelf you pull them in from, and a
>   game played lately moves itself to In progress. Done keeps the day finished. A game you typed in can't go back to
>   the Steam shelf. The module side is merged in CORA.
> - **Resume points on every device** (same branch). Where you stopped in a video, an article or a book is kept by the
>   module, newest wins, and Done forgets it (CORA's ADR-150). Today `main` keeps a video's spot only in the browser.
> - **A real Library and a goal for every kind** (`feat/library-goals`).

Next: [Where things come from](06-sources-and-imports.md).
