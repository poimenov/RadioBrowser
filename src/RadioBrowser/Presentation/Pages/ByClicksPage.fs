[<AutoOpen>]
module RadioBrowser.ByClicksPage

open Microsoft.Extensions.Localization
open Microsoft.FluentUI.AspNetCore.Components
open System.Threading
open System.Threading.Tasks
open Fun.Blazor

let loadByClicks
    (browseStore: StationBrowseStore, shellStore: ShellStore, stationsService: IStationsService, localizer: IStringLocalizer<SharedResources>)
    =
    async {
        shellStore.HeaderTitle.Publish localizer["StationsByClicks"]
        shellStore.HeaderIcon.Publish(Icons.Regular.Size24.CursorClick())
        browseStore.SearchMode.Publish ByClicks
        browseStore.Stations.Publish(Loading emptyStations)
        let parameters = getParameters (0, stationsService.Settings)
        let! stationsResult = stationsService.GetStationsByClicks parameters
        publishStationsResult (browseStore, stationsResult, emptyStations)
    }

let byClicksPage =
    html.inject
        (fun
            (pageStore: BrowsePageStore,
             playerStore: PlayerStore,
             stationsService: IStationsService,
             localizer: IStringLocalizer<SharedResources>,
             hook: IComponentHook) ->
            let browseStore = pageStore.Browse
            let shellStore = pageStore.Shell
            let lifetime = new CancellationTokenSource()
            hook.AddDispose lifetime

            hook.AddFirstAfterRenderTask(fun _ ->
                loadByClicks(browseStore, shellStore, stationsService, localizer)
                |> fun work -> Async.StartAsTask(work, cancellationToken = lifetime.Token)
                :> Task)

            stationsList (browseStore, playerStore, localizer))
