[<AutoOpen>]
module RadioBrowser.AppLifecycle

open System
open System.Collections.Generic
open System.Threading
open System.Threading.Tasks
open Microsoft.Extensions.Logging
open Microsoft.FluentUI.AspNetCore.Components
open Microsoft.JSInterop
open Fun.Blazor

type ApplicationInitializer
    (
        store: ShellStore,
        historyStore: HistoryStore,
        services: IServices,
        themeService: IThemeService,
        window: Photino.NET.PhotinoWindow,
        logger: ILogger<ApplicationInitializer>
    ) =

    member _.InitializeAsync(cancellationToken: CancellationToken) =
        task {
            let! theme =
                services.JsRuntime.InvokeAsync<string>("getRadioBrowserTheme", cancellationToken).AsTask()

            let! accentColor =
                services.JsRuntime.InvokeAsync<string>("getRadioBrowserAccentColor", cancellationToken).AsTask()

            do! themeService.SetThemeAsync(accentColor, true)
            do! themeService.SetThemeAsync(if theme = "dark" then ThemeMode.Dark else ThemeMode.Light)

            store.Theme.Publish(if theme = "dark" then Dark else Light)
            store.AccentColor.Publish accentColor
            store.CultureName.Publish services.StationsService.Settings.CultureName
            store.IsMenuOpen.Publish(window.Width > 800)

            match services.HistoryDataAccess.GetHistory() with
            | Ok records -> historyStore.History.Publish records
            | Error error -> logger.LogError("Unable to load history: {Error}", error)

            let favoritesCount = services.FavoritesDataAccess.FavoritesCount()
            let mutable offset = 0
            let batchSize = services.StationsService.Settings.LimitCount

            while offset < favoritesCount do
                cancellationToken.ThrowIfCancellationRequested()

                match
                    services.FavoritesDataAccess.GetFavorites(
                        None,
                        GetStationParameters(offset, batchSize, services.StationsService.Settings.HideBroken)
                    )
                with
                | Error error ->
                    logger.LogError("Unable to load favorites for station refresh: {Error}", error)
                    offset <- favoritesCount
                | Ok favorites when favorites.Length = 0 -> offset <- favoritesCount
                | Ok favorites ->
                    let refresh =
                        services.StationsService.GetStations(favorites |> Array.map (fun station -> station.Id))

                    let! result = Async.StartAsTask(refresh, cancellationToken = cancellationToken)

                    match result with
                    | Ok stations ->
                        do!
                            services.FavoritesDataAccess.Update stations
                            |> fun work -> work.WaitAsync(cancellationToken)
                    | Error error -> logger.LogError("Unable to refresh favorite stations: {Error}", error)

                    offset <- offset + favorites.Length
        }

type PlaybackMetadataTracker
    (
        store: PlayerStore,
        historyStore: HistoryStore,
        metadataService: IMetadataService,
        historyDataAccess: IHistoryDataAccess,
        logger: ILogger<PlaybackMetadataTracker>
    ) =

    member _.UpdateOnceAsync(cancellationToken: CancellationToken) =
        async {
            cancellationToken.ThrowIfCancellationRequested()

            match store.SelectedStation.Value with
            | NotSelected -> store.Title.Publish None
            | Selected station when store.IsPlaying.Value ->
                let! result = metadataService.GetTitleAsync station.UrlResolved

                match result with
                | Ok titleOpt ->
                    store.Title.Publish titleOpt

                    match titleOpt with
                    | Some title when not (String.IsNullOrWhiteSpace title) ->
                        let history = historyStore.History.Value

                        let alreadyRecorded =
                            history
                            |> List.tryHead
                            |> function
                                | Some record -> record.Title = title && record.StationName = station.Name
                                | None -> false

                        if not alreadyRecorded then
                            let record =
                                { StartTime = DateTime.Now
                                  Title = title
                                  StationName = station.Name }

                            historyDataAccess.Add record

                            historyStore.History.Publish(
                                record :: history |> List.truncate historyStore.HistoryTruncateCount.Value
                            )
                    | _ -> ()
                | Error error ->
                    logger.LogWarning(error, "Unable to read stream metadata for {Station}", station.Name)
                    store.Title.Publish None
            | Selected _ -> store.Title.Publish None
        }

    member private this.RunAsync(cancellationToken: CancellationToken) =
        let rec loop () =
            async {
                do! this.UpdateOnceAsync cancellationToken
                do! store.GetTitleDelay.Value |> Async.Sleep
                return! loop ()
            }

        Async.StartAsTask(loop (), cancellationToken = cancellationToken)

    member this.Start(cancellationToken: CancellationToken) =
        let task = this.RunAsync cancellationToken

        task.ContinueWith(
            Action<Task<unit>>(fun completed ->
                if completed.IsFaulted then
                    logger.LogError(completed.Exception, "Playback metadata tracking stopped unexpectedly")),
            TaskContinuationOptions.OnlyOnFaulted
        )
        |> ignore
