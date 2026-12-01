[<AutoOpen>]
module RadioBrowser.FavoritesPage

open System
open System.Threading
open Microsoft.Extensions.Localization
open Microsoft.FluentUI.AspNetCore.Components
open FSharp.Data.Adaptive
open Fun.Blazor

let loadFavoriteStations (store: StationBrowseStore, stationsService: IStationsService, name: string option) =
    async {
        store.Stations.Publish(Loading emptyStations)
        store.SearchMode.Publish(Favorites name)
        let parameters = getParameters (0, stationsService.Settings)
        let! stationsResult = stationsService.GetFavoriteStations(name, parameters)
        publishStationsResult (store, stationsResult, emptyStations)
    }

let favoriteStations =
    html.inject
        (fun
            (pageStore: BrowsePageStore,
             playerStore: PlayerStore,
             stationsService: IStationsService,
             localizer: IStringLocalizer<SharedResources>,
             hook: IComponentHook) ->
            let store = pageStore.Browse
            let shellStore = pageStore.Shell
            let lifetime = new CancellationTokenSource()
            hook.AddDispose lifetime

            hook.AddFirstAfterRenderTask(fun _ ->
                task {
                    shellStore.HeaderTitle.Publish localizer["Favorites"]
                    shellStore.HeaderIcon.Publish(Icons.Regular.Size24.Heart())
                    do!
                        Async.StartAsTask(
                            loadFavoriteStations(store, stationsService, None),
                            cancellationToken = lifetime.Token
                        )
                })

            adapt {
                let! searchString, setSearchString = cval("").WithSetter()

                div {
                    class' "stations-list"
                    style' "padding:10px;"

                    input {
                        type' "search"
                        class' "search-input"
                        title' (string (localizer["FilterStations"]))
                        placeholder (string (localizer["StationName"]))
                        value searchString

                        oninput (fun args ->
                            task {
                                let s = string args.Value
                                setSearchString s

                                let name =
                                    if String.IsNullOrWhiteSpace s then
                                        None
                                    else
                                        Some s

                                do!
                                    Async.StartAsTask(
                                        loadFavoriteStations(store, stationsService, name),
                                        cancellationToken = lifetime.Token
                                    )
                            })
                    }
                }

                stationsList (store, playerStore, localizer)
            })
