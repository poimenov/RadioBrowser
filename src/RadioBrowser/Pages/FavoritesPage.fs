[<AutoOpen>]
module RadioBrowser.FavoritesPage

open System
open Microsoft.Extensions.Localization
open Microsoft.FluentUI.AspNetCore.Components
open FSharp.Data.Adaptive
open Fun.Blazor

let loadFavoriteStations (store: IShareStore, stationsService: IStationsService, name: string option) =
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
            (store: IShareStore,
             stationsService: IStationsService,
             localizer: IStringLocalizer<SharedResources>,
             hook: IComponentHook) ->
            hook.AddFirstAfterRenderTask(fun _ ->
                task {
                    store.HeaderTitle.Publish localizer["Favorites"]
                    store.HeaderIcon.Publish(Icons.Regular.Size24.Heart())
                    do! loadFavoriteStations(store, stationsService, None) |> Async.StartAsTask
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

                                do! loadFavoriteStations(store, stationsService, name) |> Async.StartAsTask
                            })
                    }
                }

                stationsList (store, localizer)
            })
