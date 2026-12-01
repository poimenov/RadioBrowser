[<AutoOpen>]
module RadioBrowser.CountriesPage

open System
open System.Threading
open Microsoft.AspNetCore.Components
open Microsoft.Extensions.Localization
open Microsoft.FluentUI.AspNetCore.Components
open FSharp.Data.Adaptive
open Fun.Blazor

let filterCountries (searchString: string) (countries: CountriesProvider.Country array) =
    let candidates =
        if String.IsNullOrWhiteSpace searchString then
            countries
        else
            countries
            |> Array.filter (fun country -> country.Name.ToLower().Contains(searchString.ToLower()))

    candidates
    |> Array.distinctBy (fun country -> country.Name)
    |> Array.sortBy (fun country -> -country.Stationcount, country.Name)

let countriesPage =
    html.inject
        (fun
            (pageStore: BrowsePageStore,
             listsService: IListsService,
             navigation: NavigationManager,
             localizer: IStringLocalizer<SharedResources>,
             hook: IComponentHook) ->
            let store = pageStore.Browse
            let shellStore = pageStore.Shell
            let lifetime = new CancellationTokenSource()
            hook.AddDispose lifetime

            hook.AddFirstAfterRenderTask(fun _ ->
                task {
                    shellStore.HeaderTitle.Publish localizer["Countries"]
                    shellStore.HeaderIcon.Publish(Icons.Regular.Size24.Flag())

                    do!
                        Async.Parallel [ loadCountries (store, listsService); loadTasks (store, listsService) ]
                        |> Async.Ignore
                        |> fun work -> Async.StartAsTask(work, cancellationToken = lifetime.Token)
                })

            fragment {
                adapt {
                    let! countriesState, setCountries = store.Countries.WithSetter()
                    let! searchString, setSearchString = cval("").WithSetter()

                    match countriesState with
                    | Loading _ -> loadingState localizer
                    | Failed(countries, m) ->
                        div {
                            style' "text-align:center;color:red;"
                            string (localizer["Fail"]) + ": " + m
                        }
                    | EndOfList countries
                    | Loaded countries ->
                        let filteredCountries = filterCountries searchString countries

                        div {
                            style' "margin-bottom:10px;"

                            input {
                                type' "search"
                                class' "search-input"
                                style' "width:330px;"
                                placeholder (string (localizer["CountryName"]))
                                value searchString
                                oninput (fun args -> setSearchString (string args.Value))
                            }
                        }

                        if filteredCountries.Length = 0 then
                            div {
                                style' "text-align:center;"
                                localizer["NoCountriesFound"]
                            }
                        else
                            div {
                                class' "countries-list"

                                for country in filteredCountries do
                                    div {
                                        class' "country"

                                        title'
                                            $"""{country.Name.ToUpper()} ({localizer["StationsCount"]}: {country.Stationcount})"""

                                        onclick (fun _ ->
                                            navigation.NavigateTo $"/stationsByCountry/{country.Iso31661}")

                                        div {
                                            class' "country-name"
                                            country.Name
                                        }

                                        img {
                                            class' "country-image"
                                            src $"./images/flags/{country.Iso31661.ToLower()}.svg"
                                            loadingExperimental true
                                        }
                                    }
                            }
                }
            })
