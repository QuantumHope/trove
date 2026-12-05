using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Trove.App;
using Trove.Core.Articles;
using Trove.Core.BoardGames;
using Trove.Core.Books;
using Trove.Core.MoviesTv;
using Trove.Core.Games;
using Trove.Core.Playthroughs;
using Trove.Core.Resume;
using Trove.Core.Viewing;
using Trove.UI;
using Trove.UI.Articles;
using Trove.UI.BoardGames;
using Trove.UI.Books;
using Trove.UI.Connection;
using Trove.UI.Desktop;
using Trove.UI.MoviesTv;
using Trove.UI.Games;
using Trove.UI.Playthroughs;
using Trove.UI.Resume;
using Trove.UI.Setup;
using Trove.UI.Viewing;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<Routes>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddSingleton(TimeProvider.System);
// The base address is /trove/, so "api/playthroughs" lands on CORA's /trove/api/playthroughs.
// One status for the whole app: the banner reads it, the handler under the CORA handler keeps it current.
builder.Services.AddSingleton<ConnectionStatus>();
builder.Services.AddScoped(sp => new HttpClient(new CoraApiHandler(sp.GetRequiredService<NavigationManager>())
{
    InnerHandler = new ConnectionHandler(sp.GetRequiredService<ConnectionStatus>()) { InnerHandler = new HttpClientHandler() },
})
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress),
});
builder.Services.AddScoped<DesktopShell>();
builder.Services.AddScoped<IPlaythroughLibrary, HttpPlaythroughLibrary>();
builder.Services.AddScoped<IArticleLibrary, HttpArticleLibrary>();
builder.Services.AddScoped<IBoardGameShelf, HttpBoardGameShelf>();
builder.Services.AddScoped<IBookLibrary, HttpBookLibrary>();
builder.Services.AddScoped<IMoviesTvBoard, HttpMoviesTvBoard>();
builder.Services.AddScoped<IGameLibrary, HttpGameLibrary>();
builder.Services.AddScoped<IResumeStore, HttpResumeStore>();
builder.Services.AddScoped<ResumeSpots>();
builder.Services.AddScoped<ITroveSetup, HttpTroveSetup>();
// CORA's own /web/frame-check (not the module's), root-relative on the same address.
builder.Services.AddScoped<IFrameChecker, HttpFrameChecker>();

await builder.Build().RunAsync();
