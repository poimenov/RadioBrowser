namespace RadioBrowser.Tests.Unit

open System
open Microsoft.Extensions.DependencyInjection
open Xunit
open FsUnit.Xunit
open Fun.Blazor
open RadioBrowser
open RadioBrowser.Interfaces
open RadioBrowser.AppLifecycle
open RadioBrowser.Tests

module AppTitleTests =

    let private createStore () =
        let services = ServiceCollection().BuildServiceProvider()
        services, new StoreManager(services)

    let private createStation () : Station =
        { Id = Guid.NewGuid()
          Name = "Test Radio"
          Url = "https://radio.example/listen"
          UrlResolved = "https://radio.example/live"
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

    let private metadataService getTitle =
        { new IMetadataService with
            member _.GetTitleAsync url = getTitle url }

    let private historyDataAccess addRecord =
        { new IHistoryDataAccess with
            member _.GetHistory() = Ok []
            member _.Add record = addRecord record }

    let private updateTitle store metadata history =
        PlaybackMetadataTracker(
            PlayerStore(store),
            HistoryStore(store),
            metadata,
            history,
            TestFixtures.createMockLogger<PlaybackMetadataTracker> ()
        )
            .UpdateOnceAsync(Threading.CancellationToken.None)
        |> Async.RunSynchronously

    [<Fact>]
    let ``UpdateOnceAsync clears title when there is no selected station`` () =
        let services, manager = createStore ()

        use services = services
        use manager = manager
        let store = manager :> IShareStore
        store.Title.Publish(Some "stale title")
        let mutable metadataCalls = 0

        let metadata =
            metadataService (fun _ ->
                metadataCalls <- metadataCalls + 1
                async.Return(Ok(Some "unused")))

        updateTitle store metadata (historyDataAccess ignore)

        store.Title.Value |> should equal None
        metadataCalls |> should equal 0

    [<Fact>]
    let ``UpdateOnceAsync publishes title and adds a new history record while playing`` () =
        let services, manager = createStore ()

        use services = services
        use manager = manager
        let store = manager :> IShareStore
        let station = createStation ()
        store.SelectedStation.Publish(Selected station)
        store.IsPlaying.Publish true
        let mutable requestedUrl = None
        let mutable addedRecord = None

        let metadata =
            metadataService (fun url ->
                requestedUrl <- Some url
                async.Return(Ok(Some "Artist - Track")))

        let history = historyDataAccess (fun record -> addedRecord <- Some record)

        updateTitle store metadata history

        requestedUrl |> should equal (Some station.UrlResolved)
        store.Title.Value |> should equal (Some "Artist - Track")
        store.History.Value.Length |> should equal 1

        match addedRecord, store.History.Value with
        | Some added, [ stored ] ->
            added.Title |> should equal "Artist - Track"
            added.StationName |> should equal station.Name
            added |> should equal stored
        | _ -> failwith "Expected the new title to be saved once"

    [<Fact>]
    let ``UpdateOnceAsync does not duplicate the current history record`` () =
        let services, manager = createStore ()

        use services = services
        use manager = manager
        let store = manager :> IShareStore
        let station = createStation ()
        store.SelectedStation.Publish(Selected station)
        store.IsPlaying.Publish true

        let existing =
            { StartTime = DateTime(2025, 1, 1)
              Title = "Same Track"
              StationName = station.Name }

        store.History.Publish [ existing ]
        let mutable addCount = 0
        let metadata = metadataService (fun _ -> async.Return(Ok(Some "Same Track")))

        updateTitle store metadata (historyDataAccess (fun _ -> addCount <- addCount + 1))

        addCount |> should equal 0
        store.History.Value |> should equal [ existing ]
        store.Title.Value |> should equal (Some "Same Track")

    [<Fact>]
    let ``UpdateOnceAsync clears title when metadata retrieval fails`` () =
        let services, manager = createStore ()

        use services = services
        use manager = manager
        let store = manager :> IShareStore
        store.SelectedStation.Publish(Selected(createStation ()))
        store.IsPlaying.Publish true
        store.Title.Publish(Some "stale title")

        let metadata = metadataService (fun _ -> async.Return(Error(Exception "metadata failed")))

        updateTitle store metadata (historyDataAccess ignore)

        store.Title.Value |> should equal None
