[<AutoOpen>]
module RadioBrowser.App

open System
open System.Globalization
open System.Threading
open Microsoft.AspNetCore.Components.Web
open Microsoft.FluentUI.AspNetCore.Components
open Microsoft.JSInterop
open Fun.Blazor
open Fun.Blazor.Router

let private routeTable =
    [| routeCi "/stationsByVotes" byVotesPage
       routeCi "/stationsByClicks" byClicksPage
       routeCi "/favorites" favoriteStations
       routeCi "/countries" countriesPage
       routeCif "/stationsByCountry/%s" (fun x -> stationsByCountry (x))
       routeCi "/tags" tagsPage
       routeCif "/stationsByTag/%s" (fun x -> stationsByTag (x))
       routeCi "/history" historyPage
       routeAny homePage |]

let private routes cultureName =
    html.route (routeTable, Some(box cultureName))

let app =
    html.inject
        (fun
            (hook: IComponentHook,
             componentStore: AppComponentStore,
             services: IServices,
             initializer: ApplicationInitializer,
             metadataTracker: PlaybackMetadataTracker) ->
            let shellStore = componentStore.Shell
            let playerStore = componentStore.Player

            let lifetime = new CancellationTokenSource()
            hook.AddDispose lifetime

            hook.AddInitializedTask(fun _ ->
                task {
                    do! initializer.InitializeAsync lifetime.Token
                    metadataTracker.Start lifetime.Token
                })

            ErrorBoundary'' {
                ErrorContent(fun e ->
                    span {
                        style' "color:#d13438;"
                        string e
                    })

                adapt {
                    let! theme = shellStore.Theme
                    let! cultureName = shellStore.CultureName
                    let culture = CultureInfo.GetCultureInfo cultureName
                    CultureInfo.CurrentCulture <- culture
                    CultureInfo.CurrentUICulture <- culture

                    FluentProviders''

                    div {
                        class' (if theme = Dark then "app-shell dark" else "app-shell")
                        appHeader

                        FluentStack'' {
                            Width "100%"
                            class' "main"
                            Orientation Orientation.Horizontal
                            navmenus

                            main {
                                class' "body-content"
                                style { overflowHidden }

                                FluentStack'' {
                                    style' "width:100%;height:100%;"
                                    Orientation Orientation.Vertical
                                    VerticalGap "2"

                                    adapt {
                                        let! selectedStation = playerStore.SelectedStation
                                        let! isPlaying = playerStore.IsPlaying
                                        let! headerTitle = shellStore.HeaderTitle
                                        let! headerIcon = shellStore.HeaderIcon

                                        let audioUrl =
                                            match selectedStation with
                                            | NotSelected -> None
                                            | Selected station ->
                                                if String.IsNullOrWhiteSpace station.UrlResolved then
                                                    None
                                                else
                                                    Some station.UrlResolved

                                        task {
                                            try
                                                do!
                                                    services.JsRuntime.InvokeVoidAsync(
                                                        "playAudio",
                                                        isPlaying,
                                                        audioUrl,
                                                        playerStore.Volume.Value
                                                    )
                                            with ex ->
                                                services.NotificationService.ShowErrorToastAsync(
                                                    string (services.Localizer["ErrorInvokePlayAudio"])
                                                )
                                                |> ignore
                                        }
                                        |> ignore


                                        let showErrorMessage (errorStation: Station) =
                                            task {
                                                let options =
                                                    let retVal = new ToastOptions()
                                                    retVal.Intent <- ToastIntent.Error
                                                    retVal.Width <- "450px"

                                                    retVal.Title <- string (services.Localizer["ErrorLoadingStation"])

                                                    retVal.Message <-
                                                        $"{errorStation.Name} ({errorStation.UrlResolved})"

                                                    retVal.QuickAction1.Label <-
                                                        string (services.Localizer["ClickToCopyUrl"])

                                                    retVal.QuickAction1.OnClickAsync <-
                                                        fun _ ->
                                                            task {
                                                                do!
                                                                    services.JsRuntime.InvokeVoidAsync(
                                                                        "navigator.clipboard.writeText",
                                                                        errorStation.UrlResolved
                                                                    )
                                                            }

                                                    retVal

                                                services.NotificationService.ShowToastAsync options |> ignore
                                            }

                                        FluentStack'' {
                                            Orientation Orientation.Horizontal
                                            VerticalAlignment VerticalAlignment.Center
                                            HorizontalAlignment HorizontalAlignment.Center
                                            HorizontalGap "4"
                                            style' "height: 30px;"

                                            FluentIcon'' { Value headerIcon }

                                            span {
                                                style' "font-size: 24px; font-weight: bold;"
                                                headerTitle
                                            }
                                        }

                                        let styleHeight =
                                            match selectedStation with
                                            | NotSelected -> "height: calc(100% - 30px);"
                                            | Selected _ -> "height: calc(100% - 104px);"

                                        div {
                                            class' "content"
                                            style' styleHeight

                                            routes cultureName
                                        }

                                        if selectedStation <> NotSelected then
                                            div {
                                                class' "player-container"
                                                player

                                                audio {
                                                    id "player"
                                                    style' "display:none;"
                                                    controls

                                                    onplay (fun _ ->
                                                        task {
                                                            do!
                                                                services.JsRuntime.InvokeVoidAsync(
                                                                    "setVolume",
                                                                    playerStore.Volume.Value
                                                                )
                                                        })

                                                    onstalled (fun _ ->
                                                        match selectedStation with
                                                        | NotSelected -> ()
                                                        | Selected station ->
                                                            if isPlaying then
                                                                showErrorMessage station |> ignore
                                                                playerStore.IsPlaying.Publish false)

                                                    onerror (fun _ ->
                                                        match selectedStation with
                                                        | NotSelected -> ()
                                                        | Selected station ->
                                                            if isPlaying then
                                                                showErrorMessage station |> ignore
                                                                playerStore.IsPlaying.Publish false)

                                                    onended (fun _ -> playerStore.IsPlaying.Publish false)
                                                    onpause (fun _ -> playerStore.IsPlaying.Publish false)
                                                }
                                            }
                                    }
                                }
                            }
                        }

                        appFooter
                    }
                }
            })

type AppComponent() =
    inherit FunBlazorComponent()
    override this.Render() = app
