[<AutoOpen>]
module RadioBrowser.ApiUrlProvider

open System
open System.Net
open System.Net.NetworkInformation
open System.Diagnostics
open Microsoft.Extensions.Logging

type SystemApiHostResolver() =
    interface IApiHostResolver with
        member _.GetHostAddresses(host) = Dns.GetHostAddresses host

        member _.Ping(address) =
            use ping = new Ping()
            let reply = ping.Send address
            if isNull reply then None else Some reply.RoundtripTime

        member _.GetHostName(host) = (Dns.GetHostEntry host).HostName

type ApiUrlProvider(logger: ILogger<ApiUrlProvider>, hostResolver: IApiHostResolver) =
    let baseUrl = "all.api.radio-browser.info"
    let fallbackUrl = "de2.api.radio-browser.info"

    interface IApiUrlProvider with
        member _.GetUrl() =
            // Get fastest ip of dns
            try
                let ips = hostResolver.GetHostAddresses baseUrl
                let mutable lastRoundTripTime = Int64.MaxValue
                let mutable searchUrl = fallbackUrl // Fallback

                for ipAddress in ips do
                    match hostResolver.Ping ipAddress with
                    | Some roundTripTime when roundTripTime < lastRoundTripTime ->
                        lastRoundTripTime <- roundTripTime
                        searchUrl <- ipAddress.ToString()
                    | _ -> ()

                // Get clean name
                let hostName = hostResolver.GetHostName searchUrl

                if not (String.IsNullOrEmpty hostName) then
                    searchUrl <- hostName

                searchUrl
            with ex ->
                Debug.WriteLine ex
                logger.LogError(ex, "Error while getting api url")
                fallbackUrl // Return fallback URL on error
