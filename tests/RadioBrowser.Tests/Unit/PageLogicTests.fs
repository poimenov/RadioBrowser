namespace RadioBrowser.Tests.Unit

open System
open System.Threading.Tasks
open Microsoft.Extensions.DependencyInjection
open Xunit
open FsUnit.Xunit
open Fun.Blazor
open RadioBrowser
open RadioBrowser.Interfaces
open RadioBrowser.Tests
open RadioBrowser.ByVotesPage
open RadioBrowser.FavoritesPage

module PageLogicTests =

    let private createStore () =
        let services = ServiceCollection().BuildServiceProvider()
        services, new StoreManager(services)

    let private createFavoritesDataAccess () =
        { new IFavoritesDataAccess with
            member _.GetFavorites(_, _) = Ok [||]
            member _.Exists _ = false
            member _.Add _ = ()
            member _.Update _ = Task.FromResult()
            member _.Remove _ = ()
            member _.IsFavorites _ = Map.empty
            member _.FavoritesCount() = 0 }

    let private createStationsService settings search favorites votes =
        { new IStationsService with
            member _.GetStationsByClicks _ = async.Return(Error "unused")
            member _.GetStationsByVotes parameters = votes parameters
            member _.GetFavoriteStations(name, parameters) = favorites name parameters
            member _.GetStations _ = async.Return(Error "unused")
            member _.ClickStation _ = ()
            member _.VoteStation _ = ()
            member _.SearchStations(searchParameters, parameters) = search searchParameters parameters
            member _.Settings = settings
            member _.FavoritesDataAccess = createFavoritesDataAccess () }

    [<Fact>]
    let ``filterCountries searches case-insensitively, removes duplicate names, and sorts by count`` () =
        let countries =
            CountriesProvider.ParseList
                """[{"name":"Canada","iso_3166_1":"CA","stationcount":"5"},{"name":"Albania","iso_3166_1":"AL","stationcount":"20"},{"name":"Canada","iso_3166_1":"CA","stationcount":"100"},{"name":"Cameroon","iso_3166_1":"CM","stationcount":"20"}]"""

        let filtered = RadioBrowser.CountriesPage.filterCountries "cA" countries

        filtered |> Array.map (fun country -> country.Name) |> should equal [| "Cameroon"; "Canada" |]
        filtered.[1].Stationcount |> should equal 5

    [<Fact>]
    let ``tag helpers arrange, filter, and scale tags deterministically`` () =
        let tags =
            NameAndCountProvider.ParseList
                """[{"name":"alpha","stationcount":"10"},{"name":"beta","stationcount":"20"},{"name":"gamma","stationcount":"30"},{"name":"delta","stationcount":"40"},{"name":"epsilon","stationcount":"50"}]"""

        RadioBrowser.TagsPage.arrangeTags tags
        |> Array.map (fun tag -> tag.Name)
        |> should equal [| "delta"; "beta"; "alpha"; "gamma"; "epsilon" |]

        RadioBrowser.TagsPage.filterTags "GAM" tags
        |> Array.map (fun tag -> tag.Name)
        |> should equal [| "gamma" |]

        RadioBrowser.TagsPage.calculateFontSize 10 50 10 |> should equal 10.0
        RadioBrowser.TagsPage.calculateFontSize 10 50 50 |> should equal 64.0
        RadioBrowser.TagsPage.calculateFontSize 10 10 10 |> should equal 10.0
        RadioBrowser.TagsPage.invertColor(10, 20, 30) |> should equal (245, 235, 225)
        RadioBrowser.TagsPage.colorToRGBString(10, 20, 30) |> should equal "rgb(10,20,30)"

    [<Theory>]
    [<InlineData("  abc  ", true)>]
    [<InlineData("ab", false)>]
    [<InlineData(" a ", false)>]
    [<InlineData("abcdefghijklmnopqrstuvwxyz1234567890", false)>]
    let ``station-name search only enables for trimmed lengths from three to thirty-five``
        (value: string)
        (expected: bool)
        =
        RadioBrowser.WatchElement.isStationNameSearchEnabled value |> should equal expected

    [<Fact>]
    let ``searchStationsByCountry sets search mode and passes country and tag filters`` () =
        let services, manager = createStore ()

        use services = services
        use manager = manager
        let store = manager :> IShareStore
        let settings = AppSettings()
        settings.LimitCount <- 17
        let mutable captured = None

        let service =
            createStationsService
                settings
                (fun searchParameters parameters ->
                    captured <- Some(searchParameters, parameters.Offset, parameters.Limit)
                    async.Return(Error "country search failed"))
                (fun _ _ -> async.Return(Error "unused"))
                (fun _ -> async.Return(Error "unused"))

        match
            RadioBrowser.StationsByCountry.searchStationsByCountry(store, service, Some "Jazz", "US", Some "rock")
            |> Async.RunSynchronously
        with
        | Error message -> message |> should equal "country search failed"
        | Ok _ -> failwith "Expected the fake service error"

        match captured with
        | Some(search, offset, limit) ->
            search.Name |> should equal (Some "Jazz")
            search.CountryCode |> should equal (Some "US")
            search.Tag |> should equal (Some "rock")
            offset |> should equal 0
            limit |> should equal 17
        | None -> failwith "Expected the search request to be captured"

        match store.SearchMode.Value with
        | Search search ->
            search.Name |> should equal (Some "Jazz")
            search.CountryCode |> should equal (Some "US")
            search.Tag |> should equal (Some "rock")
        | _ -> failwith "Expected country search mode"

        match store.Stations.Value with
        | Loading stations -> stations |> Seq.isEmpty |> should be True
        | _ -> failwith "Expected loading state before the search completes"

    [<Fact>]
    let ``searchStationsByTag carries tag and optional country filters`` () =
        let services, manager = createStore ()

        use services = services
        use manager = manager
        let store = manager :> IShareStore
        let settings = AppSettings()
        let mutable captured = None

        let service =
            createStationsService
                settings
                (fun searchParameters _ ->
                    captured <- Some searchParameters
                    async.Return(Ok [||]))
                (fun _ _ -> async.Return(Error "unused"))
                (fun _ -> async.Return(Error "unused"))

        RadioBrowser.StationsByTag.searchStationsByTag(store, service, None, "jazz", Some "CA")
        |> Async.RunSynchronously
        |> ignore

        match captured with
        | Some search ->
            search.Name |> should equal None
            search.CountryCode |> should equal (Some "CA")
            search.Tag |> should equal (Some "jazz")
        | None -> failwith "Expected the search request to be captured"

    [<Fact>]
    let ``loadByVotes publishes mode, title, and the empty-response state`` () =
        let services, manager = createStore ()

        use services = services
        use manager = manager
        let store = manager :> IShareStore
        let settings = AppSettings()
        let mutable requested = false

        let service =
            createStationsService
                settings
                (fun _ _ -> async.Return(Error "unused"))
                (fun _ _ -> async.Return(Error "unused"))
                (fun _ ->
                    requested <- true
                    async.Return(Ok [||]))

        let localizer = MockServices.createMockStringLocalizer (Map.ofList [ "StationsByVotes", "Top votes" ])

        loadByVotes(store, service, localizer.Object) |> Async.RunSynchronously

        requested |> should be True
        store.HeaderTitle.Value |> should equal "Top votes"
        store.SearchMode.Value |> should equal ByVotes

        match store.Stations.Value with
        | EndOfList stations -> stations |> Seq.isEmpty |> should be True
        | _ -> failwith "Expected end-of-list state"

    [<Fact>]
    let ``loadFavoriteStations forwards filter and paging and stores results`` () =
        let services, manager = createStore ()

        use services = services
        use manager = manager
        let store = manager :> IShareStore
        let settings = AppSettings()
        settings.LimitCount <- 30
        let mutable captured = None

        let service =
            createStationsService
                settings
                (fun _ _ -> async.Return(Error "unused"))
                (fun name parameters ->
                    captured <- Some(name, parameters.Offset, parameters.Limit)
                    async.Return(Error "favorites failed"))
                (fun _ -> async.Return(Error "unused"))

        loadFavoriteStations(store, service, Some "jazz") |> Async.RunSynchronously

        captured |> should equal (Some(Some "jazz", 0, 30))
        store.SearchMode.Value |> should equal (Favorites(Some "jazz"))

        match store.Stations.Value with
        | Failed(stations, message) ->
            stations |> Seq.isEmpty |> should be True
            message |> should equal "favorites failed"
        | _ -> failwith "Expected failed favorites state"
