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
open RadioBrowser.ByClicksPage

module ByClicksPageTests =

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

    let private createStation () : Station =
        { Id = Guid.NewGuid()
          Name = "Most clicked"
          Url = ""
          UrlResolved = ""
          Homepage = ""
          Favicon = ""
          Tags = ""
          Country = ""
          CountryCode = ""
          Language = ""
          Codec = ""
          Bitrate = 0
          Votes = 0
          IsFavorite = false }

    let private createService settings getClicks =
        { new IStationsService with
            member _.GetStationsByClicks parameters = getClicks parameters
            member _.GetStationsByVotes _ = async.Return(Error "unused")
            member _.GetFavoriteStations(_, _) = async.Return(Error "unused")
            member _.GetStations _ = async.Return(Error "unused")
            member _.ClickStation _ = async.Return(Ok ())
            member _.VoteStation _ = async.Return(Ok ())
            member _.SearchStations(_, _) = async.Return(Error "unused")
            member _.Settings = settings }

    [<Fact>]
    let ``loadByClicks sets page state and publishes returned stations`` () =
        let services, manager = createStore ()

        use services = services
        use manager = manager
        let store = manager :> IShareStore
        let browseStore = StationBrowseStore(store)
        let shellStore = ShellStore(store)
        let settings = AppSettings()
        settings.LimitCount <- 15
        settings.HideBroken <- false
        let station = createStation ()
        let mutable requestedParameters = None

        let service =
            createService settings (fun parameters ->
                requestedParameters <- Some(parameters.Offset, parameters.Limit, parameters.Hidebroken)
                async.Return(Ok [| station |]))

        let localizer =
            MockServices.createMockStringLocalizer (
                Map.empty.Add("StationsByClicks", "Most clicked")
            )

        loadByClicks(browseStore, shellStore, service, localizer.Object) |> Async.RunSynchronously

        store.HeaderTitle.Value |> should equal "Most clicked"
        store.SearchMode.Value |> should equal ByClicks
        requestedParameters |> should equal (Some(0, 15, false))

        match store.Stations.Value with
        | Loaded stations -> stations |> Seq.map (fun item -> item.Id) |> Seq.toArray |> should equal [| station.Id |]
        | _ -> failwith "Expected loaded stations"

    [<Fact>]
    let ``loadByClicks retains API errors in the failed station state`` () =
        let services, manager = createStore ()

        use services = services
        use manager = manager
        let store = manager :> IShareStore
        let browseStore = StationBrowseStore(store)
        let shellStore = ShellStore(store)
        let service = createService (AppSettings()) (fun _ -> async.Return(Error "API unavailable"))
        let localizer = MockServices.createMockStringLocalizer Map.empty

        loadByClicks(browseStore, shellStore, service, localizer.Object) |> Async.RunSynchronously

        match store.Stations.Value with
        | Failed(stations, message) ->
            stations |> Seq.isEmpty |> should be True
            message |> should equal "API unavailable"
        | _ -> failwith "Expected failed station state"
