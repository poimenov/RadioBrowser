namespace RadioBrowser.Tests.Unit

open System
open System.Threading.Tasks
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Localization
open Microsoft.Extensions.Options
open Microsoft.FluentUI.AspNetCore.Components
open Bunit
open Moq
open Xunit
open Bunit.JSInterop
open RadioBrowser
open RadioBrowser.Interfaces
open RadioBrowser.Tests
open RadioBrowser.Tests.Extensions
open Fun.Blazor
open RadioBrowser.ByClicksPage
open RadioBrowser.ByVotesPage
open RadioBrowser.FavoritesPage
open RadioBrowser.CountriesPage
open RadioBrowser.TagsPage
open RadioBrowser.HistoryPage

module ComponentRenderingTests =

    let private createLocalizer () =
        MockServices.createMockStringLocalizer
            (Map.ofList
                [ "Home", "Home"
                  "Favorites", "Favorites"
                  "ByCountry", "Countries"
                  "ByTags", "Tags"
                  "ByVotes", "Top votes"
                  "ByClicks", "Top clicks"
                  "History", "History"
                  "NoStationSelected", "No station selected"
                  "StationsNotFound", "No stations found"
                  "StationsByClicks", "Most clicked"
                  "StationsByVotes", "Most voted"
                  "Countries", "Countries"
                  "Tags", "Tags"
                  "NoCountriesFound", "No countries found"
                  "NoTagsFound", "No tags found"
                  "NoHistory", "No listening history"
                  "Fail", "Failed"
                  "NowPlaying", "Now playing"
                  "SearchForDownloading", "Search for downloads"
                  "SearchOnYouTube", "Search on YouTube"
                  "GitHub", "GitHub"
                  "Language", "Language"
                  "AccentColor", "Accent color"
                  "SwitchTheme", "Switch theme"
                  "AddToFavorites", "Add to favorites"
                  "VoteForStation", "Vote for station"
                  "StationAlreadyVoted", "Already voted"
                  "VoteFailed", "Vote failed"
                  "PlayPause", "Play/Pause" ])

    let private configureInjectedServices (context: BunitContext) =
        let store = TestFixtures.addShareStore context
        let localizer = createLocalizer ()
        let settings = AppSettings()

        context.Services.AddSingleton<IStringLocalizer<SharedResources>>(localizer.Object) |> ignore
        context.Services.AddSingleton<IOptions<AppSettings>>(Options.Create settings) |> ignore

        let favorites =
            { new IFavoritesDataAccess with
                member _.GetFavorites(_, _) = Error "unused"
                member _.Exists _ = false
                member _.Add _ = ()
                member _.Update _ = Task.FromResult()
                member _.Remove _ = ()
                member _.IsFavorites _ = Map.empty
                member _.FavoritesCount() = 0 }

        let stationsService =
            { new IStationsService with
                member _.GetStationsByClicks _ = async.Return(Error "test API error")
                member _.GetStationsByVotes _ = async.Return(Error "test API error")
                member _.GetFavoriteStations(_, _) = async.Return(Error "test API error")
                member _.GetStations _ = async.Return(Error "test API error")
                member _.ClickStation _ = async.Return(Ok ())
                member _.VoteStation _ = async.Return(Ok ())
                member _.SearchStations(_, _) = async.Return(Error "test API error")
                member _.Settings = settings }

        context.Services.AddSingleton<IStationsService>(stationsService) |> ignore

        let listsService =
            { new IListsService with
                member _.GetCountries() = async.Return(Error "test list error")
                member _.GetLanguages() = async.Return(Error "test list error")
                member _.GetCountryCodes() = async.Return(Error "test list error")
                member _.GetCodecs() = async.Return(Error "test list error")
                member _.GetTags() = async.Return(Error "test list error") }

        context.Services.AddSingleton<IListsService>(listsService) |> ignore
        context.Services.AddSingleton<IPluginService>(Mock.Of<IPluginService>()) |> ignore
        context.Services.AddSingleton<IThemeService>(Mock.Of<IThemeService>()) |> ignore

        let appServices = Mock<IServices>()
        appServices.SetupGet(fun services -> services.Localizer).Returns(localizer.Object) |> ignore
        context.Services.AddSingleton<IServices>(appServices.Object) |> ignore

        context.JSInterop.Mode <- JSRuntimeMode.Loose
        store

    let private waitForAssertion
        (result: IRenderedComponent<FunFragmentComponent>)
        (assertion: unit -> unit)
        =
        Bunit.RenderedComponentWaitForHelperExtensions.WaitForAssertion<FunFragmentComponent>(
            result,
            Action(assertion),
            Nullable(TimeSpan.FromSeconds 5.0)
        )

    [<Fact>]
    let ``navigation component renders its route links`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(RadioBrowser.Navigation.navmenus)

        Assert.Contains("/stationsByVotes", result.Markup)
        Assert.Contains("/stationsByClicks", result.Markup)
        Assert.Contains("Top clicks", result.Markup)

    [<Fact>]
    let ``navigation collapse button toggles the navigation pane`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(RadioBrowser.Navigation.navmenus)
        let toggle =
            Bunit.RenderedComponentExtensions.Find<FunFragmentComponent>(
                result,
                "button.nav-collapse-toggle"
            )

        Assert.Contains("navigation-pane expanded", result.Markup)
        toggle.Click()
        Assert.Contains("navigation-pane collapsed", result.Markup)

    [<Fact>]
    let ``player voting is separate from favorite and disables after success`` () =
        use context = TestFixtures.createBunitContext ()
        let store = TestFixtures.addShareStore context
        let localizer = createLocalizer ()
        let settings = AppSettings()
        let stationId = Guid.NewGuid()

        let station: Station =
            { Id = stationId
              Name = "Test Station"
              Url = "https://example.test/stream"
              UrlResolved = "https://example.test/live"
              Homepage = ""
              Favicon = ""
              Tags = ""
              Country = "United States"
              CountryCode = "US"
              Language = "English"
              Codec = "MP3"
              Bitrate = 128
              Votes = 0
              IsFavorite = false }

        store.SelectedStation.Publish(Selected station)
        let settings = AppSettings()
        let mutable clickedStation = None
        let mutable favoriteAdded = false
        let mutable votedStation = None

        let favorites =
            { new IFavoritesDataAccess with
                member _.GetFavorites(_, _) = Ok [||]
                member _.Exists _ = false
                member _.Add addedStation =
                    favoriteAdded <- addedStation.Id = stationId
                member _.Update _ = Task.FromResult()
                member _.Remove _ = ()
                member _.IsFavorites _ = Map.empty
                member _.FavoritesCount() = 0 }

        let stationsService =
            { new IStationsService with
                member _.GetStationsByClicks _ = async.Return(Error "unused")
                member _.GetStationsByVotes _ = async.Return(Error "unused")
                member _.GetFavoriteStations(_, _) = async.Return(Error "unused")
                member _.GetStations _ = async.Return(Error "unused")
                member _.ClickStation id =
                    clickedStation <- Some id
                    async.Return(Ok ())
                member _.VoteStation id =
                    votedStation <- Some id
                    async.Return(Ok ())
                member _.SearchStations(_, _) = async.Return(Error "unused")
                member _.Settings = settings }

        let linkOpeningService =
            { new ILinkOpeningService with
                member _.OpenUrl _ = () }

        let services = Mock<IServices>()
        services.SetupGet(fun value -> value.Localizer).Returns(localizer.Object) |> ignore
        services.SetupGet(fun value -> value.StationsService).Returns(stationsService) |> ignore
        services.SetupGet(fun value -> value.FavoritesDataAccess).Returns(favorites) |> ignore
        services.SetupGet(fun value -> value.LinkOpeningService).Returns(linkOpeningService) |> ignore
        context.Services.AddSingleton<IServices>(services.Object) |> ignore
        context.JSInterop.Mode <- JSRuntimeMode.Loose

        use result = context.RenderNode(RadioBrowser.Player.player)
        let playerButtons =
            Bunit.RenderedComponentExtensions.FindAll<FunFragmentComponent>(
                result,
                "fluent-button.player-button"
            )

        let playButton =
            playerButtons
            |> Seq.find (fun button -> button.GetAttribute("title") = "Play/Pause")

        playButton.ClickAsync().GetAwaiter().GetResult()
        Assert.Equal(Some stationId, clickedStation)
        Assert.True store.IsPlaying.Value

        let favoriteButton =
            Bunit.RenderedComponentExtensions.FindAll<FunFragmentComponent>(
                result,
                "fluent-button.player-button"
            )
            |> Seq.find (fun button -> button.GetAttribute("title") = "Add to favorites")

        favoriteButton.ClickAsync().GetAwaiter().GetResult()
        Assert.True favoriteAdded
        Assert.True store.SelectedStationIsFavorite.Value
        Assert.Equal(None, votedStation)

        let voteButton =
            Bunit.RenderedComponentExtensions.Find<FunFragmentComponent>(
                result,
                "fluent-button.player-vote-button"
            )

        voteButton.ClickAsync().GetAwaiter().GetResult()
        Assert.Equal(Some stationId, votedStation)
        Assert.Equal("Already voted", voteButton.GetAttribute("title"))
        Assert.True((PlayerStore(store).VotedStations.Value).Contains stationId)

    [<Fact>]
    let ``player renders the empty-selection state`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(RadioBrowser.Player.player)

        Assert.Contains("No station selected", result.Markup)

    [<Fact>]
    let ``header renders application title`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(RadioBrowser.AppHeader.appHeader)

        Assert.Contains(AppSettings.ApplicationName, result.Markup)

    [<Fact>]
    let ``footer renders application links and empty status`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(RadioBrowser.AppFooter.appFooter)

        Assert.Contains("Fun.Blazor", result.Markup)
        Assert.Contains("Photino", result.Markup)

    [<Fact>]
    let ``home page renders the current-country station search`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(RadioBrowser.HomePage.homePage)

        Assert.Contains("search-input", result.Markup)
        waitForAssertion result (fun () -> Assert.Contains("Failed: test API error", result.Markup))

    [<Fact>]
    let ``country stations page renders search controls and service errors`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(RadioBrowser.StationsByCountry.stationsByCountry "US")

        Assert.Contains("search-input", result.Markup)
        waitForAssertion result (fun () -> Assert.Contains("Failed: test API error", result.Markup))

    [<Fact>]
    let ``tag stations page renders country picker and service errors`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(RadioBrowser.StationsByTag.stationsByTag "jazz")

        Assert.Contains("countryPickerButton", result.Markup)
        waitForAssertion result (fun () -> Assert.Contains("Failed: test API error", result.Markup))

    [<Fact>]
    let ``clicks page renders its station list`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(byClicksPage)

        waitForAssertion result (fun () -> Assert.Contains("Failed: test API error", result.Markup))

    [<Fact>]
    let ``votes page renders its station list`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(byVotesPage)

        waitForAssertion result (fun () -> Assert.Contains("Failed: test API error", result.Markup))

    [<Fact>]
    let ``favorites page renders filter and station list`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(favoriteStations)

        Assert.Contains("search-input", result.Markup)
        waitForAssertion result (fun () -> Assert.Contains("Failed: test API error", result.Markup))

    [<Fact>]
    let ``countries page renders its empty state`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(countriesPage)

        waitForAssertion result (fun () -> Assert.Contains("Failed: test list error", result.Markup))

    [<Fact>]
    let ``tags page renders its empty state`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(tagsPage)

        waitForAssertion result (fun () -> Assert.Contains("Failed: test list error", result.Markup))

    [<Fact>]
    let ``history page renders its empty state`` () =
        use context = TestFixtures.createBunitContext ()
        use store = configureInjectedServices context

        use result = context.RenderNode(historyPage)

        Assert.Contains("No listening history", result.Markup)

