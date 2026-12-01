[<AutoOpen>]
module RadioBrowser.ByVotesPage

open Microsoft.Extensions.Localization
open Microsoft.FluentUI.AspNetCore.Components
open Fun.Blazor

let loadByVotes (store: IShareStore, stationsService: IStationsService, localizer: IStringLocalizer<SharedResources>) =
    async {
        store.HeaderTitle.Publish localizer["StationsByVotes"]
        store.HeaderIcon.Publish(Icons.Regular.Size24.Vote())
        store.Stations.Publish(Loading emptyStations)
        store.SearchMode.Publish ByVotes
        let parameters = getParameters (0, stationsService.Settings)
        let! stationsResult = stationsService.GetStationsByVotes parameters
        publishStationsResult (store, stationsResult, emptyStations)
    }

let byVotesPage =
    html.inject
        (fun
            (store: IShareStore,
             stationsService: IStationsService,
             localizer: IStringLocalizer<SharedResources>,
             hook: IComponentHook) ->
            hook.AddFirstAfterRenderTask(fun _ ->
                loadByVotes(store, stationsService, localizer)
                |> Async.StartAsTask
                :> System.Threading.Tasks.Task)

            stationsList (store, localizer))
