[<AutoOpen>]
module RadioBrowser.StationsByTag

open System
open System.Threading
open Microsoft.Extensions.Localization
open Microsoft.FluentUI.AspNetCore.Components
open FSharp.Data.Adaptive
open Fun.Blazor

let searchStationsByTag
    (store: StationBrowseStore, stationsService: IStationsService, name: string option, tag: string, countryCode: string option)
    =
    async {
        store.Stations.Publish(Loading emptyStations)
        let searchParameters = SearchStationParameters(name, None, countryCode, Some tag, None)
        store.SearchMode.Publish(Search searchParameters)
        let parameters = getParameters (0, stationsService.Settings)
        return! stationsService.SearchStations(searchParameters, parameters)
    }

let stationsByTag (tag: string) =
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
                    store.Stations.Publish(Loading emptyStations)
                    shellStore.HeaderIcon.Publish(Icons.Regular.Size24.Tag())
                    shellStore.HeaderTitle.Publish $"""{localizer["StationsByTag"]}: {tag}"""
                    let! stationsResult =
                        searchStationsByTag(store, stationsService, None, tag, None)
                        |> fun work -> Async.StartAsTask(work, cancellationToken = lifetime.Token)
                        |> Async.AwaitTask

                    publishStationsResult (store, stationsResult, emptyStations)
                })

            let sString = cval ""
            let sCountryCode: cval<Nullable<Country>> = cval (Nullable<Country>())
            let countryPickerOpenState = cval false
            let countrySearchTextState = cval ""

            adapt {
                let! searchString, setSearchString = sString.WithSetter()
                let! selectedCountryCode, setSelectedCountryCode = sCountryCode.WithSetter()
                let! countryPickerOpen, setCountryPickerOpen = countryPickerOpenState.WithSetter()
                let! countrySearchText, setCountrySearchText = countrySearchTextState.WithSetter()
                let! countriesState = store.Countries

                let getCountryCode (code: Nullable<Country>) =
                    if code.HasValue then Some code.Value.Code else None

                let getCountry (item: CountriesProvider.Country) =
                    Nullable<Country> { Name = item.Name; Code = item.Iso31661 }

                let filteredCountries =
                    match countriesState with
                    | Loaded countries ->
                        countries
                        |> Array.filter (fun country ->
                            String.IsNullOrWhiteSpace countrySearchText
                            || country.Name.Contains(countrySearchText, StringComparison.OrdinalIgnoreCase))
                        |> Array.sortBy (fun country -> -country.Stationcount, country.Name)
                    | _ -> [||]

                let selectCountry (country: Nullable<Country>) =
                    task {
                        setSelectedCountryCode country
                        setCountryPickerOpen false
                        setCountrySearchText ""

                        let! stationsResult =
                            if isStationNameSearchEnabled searchString then
                                searchStationsByTag(store, stationsService, Some searchString, tag, getCountryCode country)
                            else
                                searchStationsByTag(store, stationsService, None, tag, getCountryCode country)
                            |> fun work -> Async.StartAsTask(work, cancellationToken = lifetime.Token)
                            |> Async.AwaitTask

                        publishStationsResult (store, stationsResult, emptyStations)
                    }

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
                                        searchStationsByTag(store, stationsService, Some s, tag, getCountryCode selectedCountryCode)
                                    else
                                        searchStationsByTag(store, stationsService, None, tag, getCountryCode selectedCountryCode)
                                    |> fun work -> Async.StartAsTask(work, cancellationToken = lifetime.Token)
                                    |> Async.AwaitTask

                                publishStationsResult (store, stationsResult, emptyStations)
                            })
                    }

                    button {
                        type' "button"
                        id "countryPickerButton"
                        class' "search-input country-picker-button"
                        onclick (fun _ ->
                            setCountrySearchText ""
                            setCountryPickerOpen (not countryPickerOpen))

                        if selectedCountryCode.HasValue then
                            img {
                                class' "flag-icon"
                                src $"./images/flags/{selectedCountryCode.Value.Code.ToLowerInvariant()}.svg"
                                alt selectedCountryCode.Value.Code
                            }

                            span { selectedCountryCode.Value.Name }
                        else
                            span { localizer["Countries"] }

                        FluentIcon'' { Value(Icons.Regular.Size20.ChevronDown()) }
                    }

                    FluentPopover'' {
                        AnchorId "countryPickerButton"
                        Opened countryPickerOpen
                        OpenedChanged(fun opened ->
                            setCountryPickerOpen opened

                            if not opened then
                                setCountrySearchText "")
                        style' "width:330px;"

                        input {
                            type' "search"
                            class' "search-input"
                            style' "width:100%;"
                            placeholder (string (localizer["Countries"]))
                            value countrySearchText
                            oninput (fun args ->
                                setCountrySearchText (string args.Value)
                                setCountryPickerOpen true)
                        }

                        div {
                            class' "country-picker-options"

                            button {
                                type' "button"
                                class' "country-picker-option"
                                onclick (fun _ -> selectCountry (Nullable<Country>()))
                                localizer["Countries"]
                            }

                            for country in filteredCountries do
                                button {
                                    type' "button"
                                    class' "country-picker-option"
                                    onclick (fun _ -> selectCountry (getCountry country))

                                    img {
                                        class' "flag-icon"
                                        src $"images/flags/{country.Iso31661.ToLowerInvariant()}.svg"
                                        alt country.Iso31661
                                    }

                                    span { country.Name }
                                }
                        }
                    }
                }

                stationsList (store, playerStore, localizer)
            })
