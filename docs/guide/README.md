---
title: Trove guide
summary: How Trove is put together, for people building on it.
---

# Trove guide

This guide explains how Trove works inside: what runs where, how it leans on CORA, how the app and the module are put
together, how each kind of media moves across the board, where things come from, how state is saved, and how the
desktop window works. It describes what the code on `main` does, in this repo and in CORA's Trove module. Where
something is planned, or built on a branch that isn't merged yet, the page says so.

The same pages show in two places:

- **In Trove**, under **Settings → Docs**, one tab per page.
- **In HopeLab**, on Trove's **Docs** tab, which reads every Markdown file in the repo.

| Page | What it covers |
| --- | --- |
| [How Trove works](01-how-trove-works.md) | The pieces, where each runs, and one item from Backlog to Done |
| [Working with CORA](02-cora-integration.md) | Serving, forwarding, sign-in, approval, settings in Admin, CORA's tools and the frame check |
| [How the app is composed](03-app-composition.md) | Trove.App, Trove.UI and Trove.Core, the layout, the HTTP clients and how errors read |
| [How the module is composed](04-module-composition.md) | CORA.Trove's wiring, one library per kind, the background work and its settings |
| [Kinds and the board](05-kinds-and-the-board.md) | The five columns, each kind's words on the wire, and what a move, a rating or a play does |
| [Where things come from](06-sources-and-imports.md) | YouTube, CORA's feeds, Open Library, Goodreads and Audible, Wikidata and Steam |
| [Saving and loading state](07-saving-and-loading-state.md) | The module's SQLite store, resume points, and what the browser and the window keep |
| [The desktop window](08-desktop-window.md) | Connecting to a CORA, the offline board, and changing address |

Trove's decisions are CORA's ADRs, because the module lives in CORA. [`docs/adr`](../adr/README.md) lists them.

> **Writing a page:** put it in this folder with a number in front of its name, so it lands in order in both readers,
> and give it a `title` and a `summary` in its front matter. Diagrams are Mermaid `flowchart`, `sequenceDiagram` and
> `erDiagram` blocks with no colours of their own, so each reader draws them in its theme. Link to another page by its
> file name, such as `[Saving](07-saving-and-loading-state.md)`, and Trove opens it as that page's tab.
