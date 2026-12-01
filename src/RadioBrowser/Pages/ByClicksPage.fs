[<AutoOpen>]
module RadioBrowser.ByClicksPage

open Microsoft.Extensions.Localization
open Microsoft.FluentUI.AspNetCore.Components
open System.Threading.Tasks
open Fun.Blazor

let loadByClicks (store: IShareStore, stationsService: IStationsService, localizer: IStringLocalizer<SharedResources>) =
    async {
        store.HeaderTitle.Publish localizer["StationsByClicks"]
        store.HeaderIcon.Publish(Icons.Regular.Size24.CursorClick())
        store.SearchMode.Publish ByClicks
        store.Stations.Publish(Loading emptyStations)
        let parameters = getParameters (0, stationsService.Settings)
        let! stationsResult = stationsService.GetStationsByClicks parameters
        publishStationsResult (store, stationsResult, emptyStations)
    }

let byClicksPage =
    html.inject
        (fun
            (store: IShareStore,
             stationsService: IStationsService,
             localizer: IStringLocalizer<SharedResources>,
             hook: IComponentHook) ->
            hook.AddFirstAfterRenderTask(fun _ ->
                loadByClicks(store, stationsService, localizer)
                |> Async.StartAsTask
                :> Task)

            stationsList (store, localizer))
