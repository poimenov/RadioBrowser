[<AutoOpen>]
module RadioBrowser.LinkOpeningService

open System
open System.IO
open System.Diagnostics
open Microsoft.Extensions.Logging

type LinkOpeningService(logger: ILogger<LinkOpeningService>, processLauncher: IProcessLauncher) =

    let tryResolveTarget (input: string) =
        if Path.IsPathFullyQualified(input) then
            Some(Path.GetFullPath(input))
        else
            match Uri.TryCreate(input, UriKind.Absolute) with
            | true, uri when
                (uri.Scheme = Uri.UriSchemeHttp || uri.Scheme = Uri.UriSchemeHttps)
                && String.IsNullOrEmpty uri.UserInfo
                ->
                Some(uri.AbsoluteUri)
            | _ -> None

    interface ILinkOpeningService with
        member _.OpenUrl url =
            if String.IsNullOrWhiteSpace url || url <> url.Trim() then
                logger.LogWarning("Refusing to open an invalid or unsupported URL")
            else
                match tryResolveTarget url with
                | Some target ->
                    try
                        let startInfo = ProcessStartInfo(FileName = target, UseShellExecute = true)
                        processLauncher.Start startInfo
                    with ex ->
                        Debug.WriteLine ex
                        logger.LogError(ex, "Error while opening url = {url}", url)
                | None -> logger.LogWarning("Refusing to open an invalid or unsupported URL")
