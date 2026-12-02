namespace RadioBrowser.Host

open System
open System.Threading
open System.Threading.Tasks
open Microsoft.Extensions.Logging
open RadioBrowser

type WindowSettingsPersistence(settings: AppSettings, logger: ILogger<WindowSettingsPersistence>) =
    let saveGate = obj ()
    let mutable saveCancellation: CancellationTokenSource option = None

    member _.OnSizeChanged(width: int, height: int) =
        settings.WindowWidth <- width
        settings.WindowHeight <- height

        let cancellationSource = new CancellationTokenSource()

        lock saveGate (fun () ->
            saveCancellation |> Option.iter (fun previous -> previous.Cancel())
            saveCancellation <- Some cancellationSource)

        task {
            try
                try
                    do! Task.Delay(300, cancellationSource.Token)
                    do! settings.SaveAsync()
                with
                | :? OperationCanceledException when cancellationSource.IsCancellationRequested -> ()
                | error -> logger.LogError(error, "Unable to save window size")
            finally
                lock saveGate (fun () ->
                    match saveCancellation with
                    | Some current when Object.ReferenceEquals(current, cancellationSource) ->
                        saveCancellation <- None
                    | _ -> ())

                cancellationSource.Dispose()
        }
        |> ignore

    member _.Flush() =
        let hasPendingSave =
            lock saveGate (fun () ->
                match saveCancellation with
                | Some cancellationSource ->
                    cancellationSource.Cancel()
                    saveCancellation <- None
                    true
                | None -> false)

        if hasPendingSave then
            settings.SaveAsync().GetAwaiter().GetResult()
