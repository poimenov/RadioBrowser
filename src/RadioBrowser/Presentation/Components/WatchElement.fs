[<AutoOpen>]
module RadioBrowser.WatchElement

open System.Collections.Generic
open System.Linq
open System
open System.Threading
open System.Threading.Tasks
open Microsoft.Extensions.Localization
open Microsoft.FluentUI.AspNetCore.Components
open Microsoft.JSInterop
open Fun.Blazor

let loadingState (localizer: IStringLocalizer<SharedResources>) =
    div {
        style' "margin:auto;width:100px;"

        div { localizer["IsLoading"] }

        FluentSpinner''
    }

type AppCallbacks(store: ShellStore, loader: StationListLoader, window: Photino.NET.PhotinoWindow, lifetime: CancellationToken) =

    [<JSInvokable>]
    member _.OnWindowResize(width: int, height: int) =
        task {
            store.IsMenuOpen.Publish(width > 800)

            let w = if width < 600 then 600 else width
            let h = if height < 400 then 400 else height

            if width < 700 || height < 500 then
                window.SetSize(w, h) |> ignore
        }

    [<JSInvokable>]
    member _.OnElementVisible() =
        task {
            try
                do! loader.LoadNextPageAsync lifetime
            with :? OperationCanceledException ->
                ()
        }

type CallbackResources
    (
        jsRuntime: IJSRuntime,
        elementId: string,
        callback: DotNetObjectReference<AppCallbacks>,
        lifetime: CancellationTokenSource
    ) =
    interface IDisposable with
        member _.Dispose() =
            lifetime.Cancel()
            jsRuntime.InvokeVoidAsync("clearCallbacks", elementId) |> ignore
            callback.Dispose()
            lifetime.Dispose()

let watchElementVisibleComponent =
    html.inject
        (fun
            (store: StationListComponentStore,
             jsRuntime: IJSRuntime,
             hook: IComponentHook,
             window: Photino.NET.PhotinoWindow) ->
            let elementId = $"watched-div-{Guid.NewGuid():N}"
            let lifetime = new CancellationTokenSource()
            let shellStore = store.Shell
            let browseStore = store.Browse

            hook.AddFirstAfterRenderTask(fun _ ->
                task {
                    let callback = AppCallbacks(shellStore, store.Loader, window, lifetime.Token)
                    let dotNetRef = DotNetObjectReference.Create callback
                    hook.AddDispose(new CallbackResources(jsRuntime, elementId, dotNetRef, lifetime))
                    do! jsRuntime.InvokeVoidAsync("setCallbacks", elementId, dotNetRef)
                })

            div {
                style' "margin:auto;width:50px;"

                adapt {
                    let! isLoading = browseStore.IsLoadingNextPage

                    if isLoading then
                        FluentSpinner'' { style' "margin-top:5px;margin-bottom:5px;" }
                }

                div { id elementId }
            })