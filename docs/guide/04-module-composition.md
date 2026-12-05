---
title: How the module is composed
summary: CORA.Trove's wiring, one library per kind, the background work and its settings.
---

# How the module is composed

The Trove module is an ASP.NET Core service in CORA's repo, `backend/CORA.Trove`. CORA's AppHost runs it as the
`cora-trove` resource. It keeps its own SQLite store, and talks to CORA only over HTTP.

## Folders

| Folder | What it holds |
| --- | --- |
| `Program.cs` | The wiring, below |
| `Api/` | `Endpoints.cs` (every route), the manifest, the five chat searches, the settings services and the **All settings** report |
| `Auth/` | `CoraForwardedSubject`: the service key and subject CORA forwards |
| `Playthroughs/` | `PlaythroughLibrary`, `PlaythroughRules`, `StarRating`, `FullGameFilter`, `VideoTitle` |
| `YouTube/` | `YouTubeSync` and its worker, the Data API client, the key store, the channel list and each channel's rule |
| `Articles/` | `ArticleLibrary` and `ArticleRules` for the reading list |
| `Feeds/` | `CoraFeeds` and `FeedSync`, which copy CORA's feed posts that are sent to Trove; `CoraAddress` |
| `Knowledge/` | `ArticleKnowledge`: whether CORA has read an article, and asking it to |
| `Books/` | `BookLibrary`, `BookRules`, the Open Library client and its rate gate, and `BookLookup` with its worker |
| `BoardGames/` | `BoardGameLibrary`, `BoardGameRules` and `WikidataGames` |
| `Games/` | `VideoGameLibrary` and `VideoGameRules` |
| `Steam/` | `SteamAccounts` and its worker, the Steam Web API client, the key store and the shelf rules |
| `Resume/` | `ResumeLibrary` and `ResumeRules`: where you stopped |
| `Storage/` | `TroveDbContext`, its row classes and the migrations |

The module keeps its own copy of the wire types and rules that `Trove.Core` has. When one side changes a status word, a
rating rule or a move, change the other side to match.

## Wiring

```mermaid
flowchart TB
    subgraph host["CORA.Trove"]
        defaults["Service defaults<br/>health, telemetry"]
        store["AddTroveStore<br/>SQLite, migrate at start"]
        dp["Data Protection<br/>for the two API keys"]
        auth["CoraForwardedSubject"]
        subgraph libs["One library per kind"]
            pl["PlaythroughLibrary"]
            al["ArticleLibrary"]
            bl["BookLibrary"]
            bg["BoardGameLibrary"]
            vg["VideoGameLibrary"]
            rl["ResumeLibrary"]
        end
        subgraph workers["Background work"]
            yt["YouTubeSyncWorker"]
            st["SteamSyncWorker"]
            lk["BookLookupWorker"]
        end
        routes["/manifest · /v1 · /admin"]
    end

    routes --> auth --> libs
    libs --> store
    workers --> store
    dp --> store
```

At start, `Program.cs`:

1. adds the service defaults and roots the content folder at the service, so the store sits beside it whoever starts
   it;
2. opens the store and runs any pending migrations;
3. sets up Data Protection under the name `CORA.Trove`, so the YouTube and Steam keys are encrypted with this machine's
   key ring;
4. registers each kind's library, the outside clients and the three workers;
5. maps `/manifest` (anonymous), the `/v1` group (signed in through CORA) and the `/admin` groups (which cora-api
   forwards only for its admin).

## Background work

| Worker | When it runs | What it does |
| --- | --- | --- |
| `YouTubeSyncWorker` | At start, then every `YouTube:SyncInterval` (6 hours) | Reads each listed channel's uploads and keeps the videos its rule allows. Does nothing until a key is set. **Sync now** runs the same sync. |
| `SteamSyncWorker` | Wakes at most hourly | Reads each connected Steam profile not read within `Steam:SyncInterval` (24 hours; never less than an hour) |
| `BookLookupWorker` | Whenever books wait for a match | Finds a cover and Open Library match for books added without one, one at a time through the rate gate. Idle, it waits up to 10 minutes or until a new book wakes it. After a failure it waits 1, then 5, then 30 minutes |
| `FeedSync` | No timer: when the reading list opens or CORA's chat searches it | Copies new posts from CORA's feeds that send to Trove. A catch-up counts as fresh for 5 minutes; it reads up to 10 pages of 200 posts a look |

## Settings it reads

Anything set in **Admin → Modules → Trove** is kept in the store and wins over configuration.

| Key | Default | What it is |
| --- | --- | --- |
| `ConnectionStrings:TroveDb` | `Data Source=trove.db` | The store. The AppHost points it at `backend/CORA.Trove/trove.db` |
| `Modules:ServiceKey` | none | The secret CORA forwards. With none, every call is refused |
| `Auth:Development:Subject` | none | Who a header-less request is, in Development only |
| `YouTube:ApiKey` | none | A fallback for the key set in Admin |
| `YouTube:Channels` | `@MKIceAndFire` in `appsettings.json` | Channels to start with, before any are added in Admin |
| `YouTube:SyncInterval` | `06:00:00` | How often channels are read |
| `Steam:ApiKey`, `Steam:SyncInterval` | none, 24 hours | The same for Steam |
| `Cora:BaseUrl` | none (the AppHost sets cora-api's address) | CORA's address, for its feeds and knowledge. With none, the reading list gets no feed posts |
| `OpenLibrary:BaseUrl`, `OpenLibrary:Contact` | `https://openlibrary.org`, none | Where books are looked up, and a contact that lets Trove ask three times a second instead of once |

**Admin → Modules → Trove → All settings** lists each of these as the module sees it, and where its value came from,
beside cora-api's own three (`Modules:Trove:BaseUrl`, `Trove:StaticFilesPath` and the service key).

## Running it

The module runs as part of CORA:

```bash
# in CORA
dotnet run --project CORA.AppHost/CORA.AppHost.csproj
```

The AppHost starts `cora-trove` on a port Aspire picks, gives it the store path, the service key and cora-api's
address, and gives cora-api `Modules:Trove:BaseUrl`. Then publish this repo's app and set `Trove:StaticFilesPath` on
cora-api, as [Working with CORA](02-cora-integration.md#where-the-app-is-served) says. Turn the module on under
**Admin → Modules** the first time.

The module's tests are in CORA's `CORA.Tests`.

Next: [Kinds and the board](05-kinds-and-the-board.md).
