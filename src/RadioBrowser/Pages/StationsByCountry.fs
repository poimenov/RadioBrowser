[<AutoOpen>]
module RadioBrowser.StationsByCountry

open System
open System.Globalization
open System.Threading
open Microsoft.Extensions.Localization
open Microsoft.FluentUI.AspNetCore.Components
open FSharp.Data.Adaptive
open Fun.Blazor

let searchStationsByCountry
    (store: StationBrowseStore, stationsService: IStationsService, name: string option, countryCode: string, tag: string option)
    =
    async {
        store.Stations.Publish(Loading emptyStations)
        let searchParameters = SearchStationParameters(name, None, Some countryCode, tag, None)
        store.SearchMode.Publish(Search searchParameters)
        let parameters = getParameters (0, stationsService.Settings)
        return! stationsService.SearchStations(searchParameters, parameters)
    }

let stationsByCountry (countryCode: string) =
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
                    let regionInfo = RegionInfo countryCode

                    if countryCode = stationsService.Settings.CurrentRegion.TwoLetterISORegionName then
                        shellStore.HeaderIcon.Publish(Icons.Regular.Size24.Home())
                    else
                        shellStore.HeaderIcon.Publish(Icons.Regular.Size24.Flag())

                    shellStore.HeaderTitle.Publish $"""{localizer["StationsByCountry"]}: {regionInfo.EnglishName}"""
                    let! stationsResult =
                        searchStationsByCountry(store, stationsService, None, countryCode, None)
                        |> fun work -> Async.StartAsTask(work, cancellationToken = lifetime.Token)
                        |> Async.AwaitTask

                    publishStationsResult (store, stationsResult, emptyStations)
                })

            let sString = cval ""
            let sTag = cval null

            adapt {
                let! searchString, setSearchString = sString.WithSetter()
                let! selectedTag, setSelectedTag = sTag.WithSetter()

                div {
                    class' "stations-list"
                    style' "padding:10px;"

                    input {
                        type' "search"
                        class' "search-input"
                        title' (string (localizer["StationNamePlaceholder"]))
                        placeholder (string (localizer["StationNamePlaceholder"]))
                        value searchString

                        oninput (fun args ->
                            task {
                                let s = string args.Value
                                setSearchString s

                                let! stationsResult =
                                    if isStationNameSearchEnabled s then
                                        searchStationsByCountry(store, stationsService, Some s, countryCode, Option.ofObj selectedTag)
                                    else
                                        searchStationsByCountry(store, stationsService, None, countryCode, Option.ofObj selectedTag)
                                    |> fun work -> Async.StartAsTask(work, cancellationToken = lifetime.Token)
                                    |> Async.AwaitTask

                                publishStationsResult (store, stationsResult, emptyStations)
                            })
                    }

                    input {
                        type' "search"
                        class' "search-input"
                        list "tag-options"
                        placeholder (string (localizer["Tags"]))
                        value (if isNull selectedTag then "" else selectedTag)

                        oninput (fun args ->
                            task {
                                let item = string args.Value
                                setSelectedTag (if String.IsNullOrWhiteSpace item then null else item)

                                let! stationsResult =
                                    if isStationNameSearchEnabled searchString then
                                        searchStationsByCountry(store, stationsService, Some searchString, countryCode, Option.ofObj item)
                                    else
                                        searchStationsByCountry(store, stationsService, None, countryCode, Option.ofObj item)
                                    |> fun work -> Async.StartAsTask(work, cancellationToken = lifetime.Token)
                                    |> Async.AwaitTask

                                publishStationsResult (store, stationsResult, emptyStations)
                            })
                    }

                    datalist {
                        id "tag-options"

                        match store.Tags.Value with
                        | Loaded tags ->
                            for tag in tags do
                                option {
                                    value tag.Name
                                }
                        | _ -> ()
                    }
                }

                stationsList (store, playerStore, localizer)
            })
