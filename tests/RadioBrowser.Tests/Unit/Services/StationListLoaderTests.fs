namespace RadioBrowser.Tests.Unit.Services

open System
open System.Threading
open System.Threading.Tasks
open Microsoft.Extensions.DependencyInjection
open Xunit
open FsUnit.Xunit
open Fun.Blazor
open RadioBrowser
open RadioBrowser.Interfaces

module StationListLoaderTests =

    let private createStore () =
        let services = ServiceCollection().BuildServiceProvider()
        services, new StoreManager(services)

    let private createStation name : Station =
        { Id = Guid.NewGuid()
          Name = name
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

    let private createStationsService settings getByVotes =
        { new IStationsService with
            member _.GetStationsByClicks _ = async.Return(Error "unused")
            member _.GetStationsByVotes parameters = getByVotes parameters
            member _.GetFavoriteStations(_, _) = async.Return(Error "unused")
            member _.GetStations _ = async.Return(Error "unused")
            member _.ClickStation _ = async.Return(Ok ())
            member _.VoteStation _ = async.Return(Ok ())
            member _.SearchStations(_, _) = async.Return(Error "unused")
            member _.Settings = settings }

    [<Fact>]
    let ``LoadNextPageAsync appends the next page`` () =
        let services, manager = createStore ()

        use services = services
        use manager = manager

        let browseStore = StationBrowseStore(manager :> IShareStore)
        let existing = createStation "Existing"
        let added = createStation "Added"
        browseStore.Stations.Publish(Loaded([ existing ] :> seq<Station>))
        browseStore.SearchMode.Publish ByVotes

        let settings = AppSettings()
        settings.LimitCount <- 15
        let mutable requestedOffset = -1

        let stationsService =
            createStationsService settings (fun parameters ->
                requestedOffset <- parameters.Offset
                async.Return(Ok [| added |]))

        StationListLoader(stationsService, browseStore)
            .LoadNextPageAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult()

        requestedOffset |> should equal 1

        match browseStore.Stations.Value with
        | Loaded stations -> stations |> Seq.map (fun station -> station.Name) |> Seq.toArray |> should equal [| "Existing"; "Added" |]
        | _ -> failwith "Expected loaded state with the appended page"

        browseStore.IsLoadingNextPage.Value |> should be False

    [<Fact>]
    let ``LoadNextPageAsync keeps loaded stations and clears loading state when cancelled`` () =
        let services, manager = createStore ()

        use services = services
        use manager = manager

        let browseStore = StationBrowseStore(manager :> IShareStore)
        let existing = createStation "Existing"
        browseStore.Stations.Publish(Loaded([ existing ] :> seq<Station>))
        browseStore.SearchMode.Publish ByVotes

        let requestStarted = TaskCompletionSource<unit>(TaskCreationOptions.RunContinuationsAsynchronously)

        let stationsService =
            createStationsService
                (AppSettings())
                (fun _ ->
                    async {
                        requestStarted.TrySetResult() |> ignore
                        do! Async.Sleep Timeout.Infinite
                        return Ok [||]
                    })

        use cancellation = new CancellationTokenSource()
        let loadTask = StationListLoader(stationsService, browseStore).LoadNextPageAsync(cancellation.Token)
        requestStarted.Task.WaitAsync(TimeSpan.FromSeconds 5.0).GetAwaiter().GetResult()

        match browseStore.Stations.Value with
        | Loaded stations ->
            stations |> Seq.map (fun station -> station.Name) |> Seq.toArray |> should equal [| "Existing" |]
        | _ -> failwith "The existing page should remain visible while loading the next page"

        browseStore.IsLoadingNextPage.Value |> should be True

        cancellation.Cancel()

        try
            loadTask.GetAwaiter().GetResult()
        with :? OperationCanceledException ->
            ()

        match browseStore.Stations.Value with
        | Loaded stations -> stations |> Seq.map (fun station -> station.Name) |> Seq.toArray |> should equal [| "Existing" |]
        | _ -> failwith "Expected existing stations to remain loaded after cancellation"

        browseStore.IsLoadingNextPage.Value |> should be False
