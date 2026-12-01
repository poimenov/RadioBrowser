[<AutoOpen>]
module RadioBrowser.StationListLoader

open System
open System.Collections.Generic
open System.Threading
open Fun.Blazor

let publishStationsResult
    (store: StationBrowseStore, stationsResult: Result<Station array, string>, stations: IEnumerable<Station>)
    =
    match stationsResult with
    | Error message -> store.Stations.Publish(Failed(stations, message))
    | Ok newStations when newStations.Length > 0 ->
        store.Stations.Publish(Loaded(Seq.append stations newStations))
    | Ok _ -> store.Stations.Publish(EndOfList stations)

let getParameters (offset: int, settings: AppSettings) =
    GetStationParameters(offset, settings.LimitCount, settings.HideBroken)

let isStationNameSearchEnabled (value: string) =
    let trimmed = value.Trim()
    trimmed.Length > 2 && trimmed.Length < 36

type StationListLoader(stationsService: IStationsService, store: StationBrowseStore) =
    let mutable loadInProgress = 0

    member _.LoadNextPageAsync(cancellationToken: CancellationToken) =
        async {
            if Interlocked.CompareExchange(&loadInProgress, 1, 0) = 0 then
                try
                    match store.Stations.Value with
                    | Loading _
                    | EndOfList _ -> ()
                    | Loaded stations
                    | Failed(stations, _) ->
                        cancellationToken.ThrowIfCancellationRequested()
                        store.IsLoadingNextPage.Publish true

                        try
                            let parameters =
                                GetStationParameters(
                                    stations |> Seq.length,
                                    stationsService.Settings.LimitCount,
                                    stationsService.Settings.HideBroken
                                )

                            let! result =
                                match store.SearchMode.Value with
                                | ByVotes -> stationsService.GetStationsByVotes parameters
                                | ByClicks -> stationsService.GetStationsByClicks parameters
                                | Favorites name -> stationsService.GetFavoriteStations(name, parameters)
                                | Search searchParameters ->
                                    stationsService.SearchStations(searchParameters, parameters)
                                | History -> async { return Ok Array.empty }

                            cancellationToken.ThrowIfCancellationRequested()

                            match result with
                            | Error error -> store.Stations.Publish(Failed(stations, error))
                            | Ok newStations when newStations.Length = 0 ->
                                store.Stations.Publish(EndOfList stations)
                            | Ok newStations ->
                                store.Stations.Publish(Loaded(Seq.append stations newStations))
                        with :? OperationCanceledException ->
                            return ()
                finally
                    store.IsLoadingNextPage.Publish false
                    Volatile.Write(&loadInProgress, 0)
        }
        |> fun work -> Async.StartAsTask(work, cancellationToken = cancellationToken)

type StationListComponentStore(browse: StationBrowseStore, shell: ShellStore, loader: StationListLoader) =
    member _.Browse = browse
    member _.Shell = shell
    member _.Loader = loader
