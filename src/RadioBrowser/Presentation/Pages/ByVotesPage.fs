[<AutoOpen>]
module RadioBrowser.ByVotesPage

open Microsoft.Extensions.Localization
open Microsoft.FluentUI.AspNetCore.Components
open System.Threading
open Fun.Blazor

let loadByVotes
    (
        browseStore: StationBrowseStore,
        shellStore: ShellStore,
        stationsService: IStationsService,
        localizer: IStringLocalizer<SharedResources>
    ) =
    async {
        shellStore.HeaderTitle.Publish localizer["StationsByVotes"]
        shellStore.HeaderIcon.Publish(Icons.Regular.Size24.ThumbLike())
        browseStore.Stations.Publish(Loading emptyStations)
        browseStore.SearchMode.Publish ByVotes
        let parameters = getParameters (0, stationsService.Settings)
        let! stationsResult = stationsService.GetStationsByVotes parameters
        publishStationsResult (browseStore, stationsResult, emptyStations)
    }

let byVotesPage =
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
                loadByVotes (browseStore, shellStore, stationsService, localizer)
                |> fun work -> Async.StartAsTask(work, cancellationToken = lifetime.Token)
                :> System.Threading.Tasks.Task)

            stationsList (browseStore, playerStore, localizer))
