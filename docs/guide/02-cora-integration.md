---
title: Working with CORA
summary: Serving, forwarding, sign-in, approval, settings in Admin, CORA's tools and the frame check.
---

# Working with CORA

Trove's server is a CORA module, `cora-trove`, in CORA's repo at `backend/CORA.Trove` (CORA's ADR-126). CORA serves
the app, signs you in, forwards the app's calls to the module, keeps the module's settings screen, and searches the
module from its chat. The module never references CORA's code: everything between them goes over HTTP, and each piece
is a contract both sides keep.

```mermaid
flowchart TB
    subgraph browser["Your browser, phone or the desktop window"]
        app["Trove app"]
    end
    subgraph cora["cora-api"]
        static["Serves the built app<br/>at /trove"]
        fwd["TroveEndpoints<br/>one forward per route"]
        reg["Module registry<br/>Admin → Modules"]
        frame["GET /web/frame-check"]
        agent["Chat agent<br/>module tools"]
    end
    subgraph module["Trove module"]
        manifest["GET /manifest"]
        v1["/v1 API"]
        adminApi["/admin settings"]
        agentApi["/v1/agent searches"]
    end

    static --> app
    app -- "/trove/api/..." --> fwd
    app -- "before opening an article" --> frame
    fwd -- "X-Cora-Service-Key + X-Cora-Subject" --> v1
    reg -- "Trove's settings panel" --> adminApi
    reg -- "reads at startup" --> manifest
    agent -- "POST, same headers" --> agentApi
```

## Where the app is served

- cora-api serves the published app at `/trove` from the folder in `Trove:StaticFilesPath`
  (`backend/CORA.Api/Hosting/MountedApp.cs`). Publish with
  `dotnet publish src/Trove.App -c Release -o artifacts/trove` and point it at `artifacts/trove/wwwroot`. Without an
  `index.html` there, Trove isn't served at all.
- `/trove` redirects to `/trove/`. A deep link such as `/trove/library/books` gets the app's `index.html`, so the app's
  router takes over. `/trove/api/*` and anything that looks like a file answer 404 instead.
- Files go out with `Cache-Control: no-cache`, so a new publish shows on the next load.
- In development, CORA's client dev server on port 5173 sends `/trove` on to cora-api, which serves the published app.
  Trove has no dev server of its own, so publish again to see a change through CORA.
- The app's `index.html` carries `<base href="/trove/">`, so every API call is relative: `api/books` is CORA's
  `/trove/api/books`.

## How the app's calls reach the module

CORA's `TroveEndpoints` (`backend/CORA.Core/Features/Modules/Endpoints/TroveEndpoints.cs`) forwards each app route to
the module's `/v1` route of the same shape. Each route is named one by one; there is no catch-all, so nothing the
browser sends can point a forward at a route the list doesn't name, and a new module route needs a new forward in CORA.

| App calls `/trove/api/...` | Module answers `/v1/...` |
| --- | --- |
| `GET playthroughs`, `POST playthroughs/sync` | the same |
| `POST playthroughs/{videoId}/move`, `PUT playthroughs/{videoId}/rating` | the same |
| `GET`, `POST articles`; `POST articles/{id}/move`, `articles/{id}/add-to-cora`; `DELETE articles/{id}` | the same |
| `GET`, `POST books`; `GET books/search?q=`; `POST books/import` | the same |
| `POST books/{id}/move`; `PUT books/{id}/rating`, `books/{id}/owned`; `DELETE books/{id}` | the same |
| `GET`, `PUT goals/books/{year}` | the same |
| `GET`, `POST board-games`; `GET board-games/lookup?q=`; `GET`, `PUT`, `DELETE board-games/{id}` | the same |
| `POST board-games/{id}/move`, `board-games/{id}/plays`; `PUT board-games/{id}/rating`; `DELETE board-games/{id}/plays/{playId}` | the same |
| `GET games`, `games/steam`; `POST games`, `games/{id}/move`; `PUT games/{id}/rating`; `DELETE games/{id}` | the same |
| `GET`, `PUT`, `DELETE steam`; `PUT steam/preferences`; `POST steam/sync` | the same (`GET` adds `?admin=true` for CORA's admin) |
| `GET resume`; `GET`, `PUT`, `DELETE resume/{kind}/{itemId}` | the same |
| `GET setup` | the same (`?admin=true` for CORA's admin) |
| `PUT setup/cora-address` | `PUT /admin/cora`, admin only |

The `games`, `steam` and `resume` routes are on CORA's `main`, but the screens that use them are still on Trove's
`feat/steam-resume` branch.

### Sign-in

CORA signs you in; the module trusts CORA to say who you are.

1. CORA's `ModuleForwarder` adds two headers: `X-Cora-Service-Key`, a secret both sides share (`Modules:ServiceKey`),
   and `X-Cora-Subject`, the signed-in person. Bodies go only as JSON.
2. The module's `CoraForwardedSubject` handler (`backend/CORA.Trove/Auth`) checks the key with a constant-time
   compare. With no key set, every forwarded call fails.
3. The subject becomes the request's user. Every query is scoped to it, so one account never sees another's shelves.

> **Development only:** a request with neither header is signed in as `Auth:Development:Subject` when the module runs
> in the Development environment.

### What the app sees when something is wrong

| CORA answers | When | The app says |
| --- | --- | --- |
| 401 | Your CORA sign-in has lapsed | Loads `/signin?returnUrl=...` and says "Signing you in to CORA…" |
| 409 | The module is turned off | "The Trove module is turned off in CORA (Admin → Modules)." |
| 502 | The module can't be reached, timed out, or refused CORA's key | CORA's reason, or "CORA couldn't reach the Trove module." |
| no answer | CORA itself can't be reached | The offline strip, with the last saved copy (see [Saving and loading state](07-saving-and-loading-state.md#what-the-browser-keeps)) |

CORA refuses writes without `X-Requested-With: XMLHttpRequest`, and answers 401 rather than a redirect only when
`Accept: application/json` is there, so the app's `CoraApiHandler` puts both on every call.

## The module registry and approval

At startup cora-api registers Trove from `Modules:Trove:BaseUrl` and reads the module's `GET /manifest` (anonymous). A
newly registered module starts turned off.

- **Admin → Modules** is where you approve the manifest and turn Trove on. CORA keeps a hash of the whole manifest, so a
  change to it, such as a new search tool, asks for approval again after a deployment.
- **While the module is off**, the forwards answer 409 and the settings panel is hidden.

## Settings live in CORA Admin

Trove's settings belong to the module (CORA's ADR-131), so every device shares them. The **Trove** panel under
**Admin → Modules** shows, in order:

| Card | Kept as | Module route |
| --- | --- | --- |
| CORA's address | `cora.base_url` | `/admin/cora` |
| YouTube API key | `youtube.api_key`, encrypted | `/admin/youtube/key` |
| YouTube channels, each with a rule | `youtube_channels` rows | `/admin/youtube/channels` |
| Steam Web API key | `steam.api_key`, encrypted | `/admin/steam/key` |
| Open Library contact | `openlibrary.contact` | `/admin/openlibrary` |
| All settings | read only: every setting, where it comes from, for the module and for cora-api | `/admin/configuration` |

cora-api forwards these from `/modules/trove/...` and only for CORA's admin. The two keys are encrypted with ASP.NET
Core Data Protection on the CORA server's own key ring, so a copied database can't read them.

The one setting Trove itself can change is CORA's address, and only for CORA's admin. At start the app reads
`api/setup`; if the address is missing and you're the admin, **SetupPrompt** offers to set it, filled in with the
site's own address. **Settings → CORA** shows what's set and links to the panel.

## CORA's tools

The manifest lists five searches CORA's chat agent can call. CORA calls them at the module's `/v1/agent/{tool}` with
the service key and your subject. Each takes an optional `query` and an optional `state` (a column), and answers as a
`metrics` widget. None of them changes anything.

| Tool | Finds |
| --- | --- |
| `search_playthroughs` | Playthroughs, with column, rating, day watched, length and where you stopped |
| `search_articles` | The reading list, with column, site, day read and how far read |
| `search_books` | Books, with column, authors, formats owned, rating, finish days, page reached, and this year's goal |
| `search_board_games` | The shelf, with column, owned or wishlist, players, rating, plays logged and last played |
| `search_games` | Video games, with column or Steam shelf, owned, hours, last played and rating |

The manifest's trust profile names YouTube, Open Library, Wikidata and Steam as the outside services the module talks
to, and says the module neither sees sensitive queries nor serves sensitive data.

## The frame check

The in-app reader shows an article in a sandboxed frame, but many sites refuse to be framed. Before it opens one, the
app asks CORA's own `GET /web/frame-check?url=...` (CORA's ADR-132), which reads the page's framing headers through
CORA's import fetcher. If the page won't frame, or the link is to CORA itself, uses plain `http` inside the `https` app,
or carries a sign-in in its address, the reader offers the original page in a new tab instead. Videos play in YouTube's
privacy-enhanced player from `youtube-nocookie.com`.

Next: [How the app is composed](03-app-composition.md).
