# Decisions

Trove's decisions are written in CORA's repository, because nearly all of them are about CORA's Trove module and the
module's code lives there. This list links to them rather than copying them, so there's one copy to keep up to date.

| ADR | Decision |
| --- | --- |
| [ADR-126](https://github.com/QuantumHope/CORA/blob/main/docs/adr/ADR-126-trove-is-a-cora-module-and-cora-serves-its-app.md) | Trove is a CORA module, and CORA serves its app at /trove. |
| [ADR-130](https://github.com/QuantumHope/CORA/blob/main/docs/adr/ADR-130-feeds-stay-in-cora-and-send-posts-to-trove.md) | Feeds stay in CORA, each one can send its posts to Trove, and the reading list shows what CORA has read. |
| [ADR-131](https://github.com/QuantumHope/CORA/blob/main/docs/adr/ADR-131-trove-settings-are-set-in-cora-admin-and-the-app-asks-for-cora.md) | Trove's channels and CORA address are kept by the module and set in CORA Admin, and the app asks for a missing address. |
| [ADR-132](https://github.com/QuantumHope/CORA/blob/main/docs/adr/ADR-132-apps-show-pages-and-videos-in-frames-and-cora-checks-pages-first.md) | Apps show pages and videos in frames, and CORA checks first whether a page allows it. |
| [ADR-142](https://github.com/QuantumHope/CORA/blob/main/docs/adr/ADR-142-trove-books-come-from-open-library-and-imports-only-fill-gaps.md) | Books are matched on Open Library, imports from Goodreads and Audible only fill gaps, and one goal counts every format. |
| [ADR-145](https://github.com/QuantumHope/CORA/blob/main/docs/adr/ADR-145-trove-board-games-are-typed-in-or-looked-up-on-wikidata.md) | Board games are looked up on Wikidata or typed in, and a play is progress. |
| [ADR-149](https://github.com/QuantumHope/CORA/blob/main/docs/adr/ADR-149-trove-reads-steam-libraries-and-playtime-with-the-owners-steam-web-api-key.md) | Trove reads Steam libraries and playtime with the owner's Steam Web API key. |
| [ADR-150](https://github.com/QuantumHope/CORA/blob/main/docs/adr/ADR-150-trove-keeps-resume-points-in-the-module-newest-wins.md) | Trove keeps resume points in the module; newest wins. |

ADR-149 and ADR-150 are merged in CORA, but Trove's screens for them are still under review.

A decision that is only about this app, with nothing for the module, goes in this folder in a series of its own,
TR-001, TR-002 and on, as Tableside does with TS-001, so it never shares a number with CORA's. There are none yet.
