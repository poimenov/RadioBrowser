namespace RadioBrowser.Tests.Unit.Services

open System.Net
open Microsoft.Extensions.Logging
open Xunit
open FsUnit.Xunit
open RadioBrowser
open RadioBrowser.ApiUrlProvider
open RadioBrowser.Interfaces
open RadioBrowser.Tests

module ApiUrlProviderTests =

    let private createResolver addresses ping hostName =
        { new IApiHostResolver with
            member _.GetHostAddresses _ = addresses
            member _.Ping address = ping address
            member _.GetHostName host = hostName host }

    [<Fact>]
    let ``ApiUrlProvider selects the address with the shortest successful ping`` () =
        let slow = IPAddress.Parse "192.0.2.10"
        let fast = IPAddress.Parse "192.0.2.20"
        let mutable resolvedHost = None

        let resolver =
            createResolver
                [| slow; fast |]
                (fun address ->
                    if address = fast then Some 8L else Some 35L)
                (fun host ->
                    resolvedHost <- Some host
                    "de1.api.radio-browser.info")

        let provider =
            ApiUrlProvider(TestFixtures.createMockLogger<ApiUrlProvider> (), resolver)
            :> IApiUrlProvider

        provider.GetUrl() |> should equal "de1.api.radio-browser.info"
        resolvedHost |> should equal (Some(fast.ToString()))

    [<Fact>]
    let ``ApiUrlProvider uses its fallback when no address responds`` () =
        let mutable resolvedHost = None
        let resolver =
            createResolver
                [| IPAddress.Parse "192.0.2.1"; IPAddress.Parse "192.0.2.2" |]
                (fun _ -> None)
                (fun host ->
                    resolvedHost <- Some host
                    "fallback.api.example")

        let provider =
            ApiUrlProvider(TestFixtures.createMockLogger<ApiUrlProvider> (), resolver)
            :> IApiUrlProvider

        provider.GetUrl() |> should equal "fallback.api.example"
        resolvedHost |> should equal (Some "de2.api.radio-browser.info")

    [<Fact>]
    let ``ApiUrlProvider returns fallback domain and logs when resolution throws`` () =
        let resolver =
            { new IApiHostResolver with
                member _.GetHostAddresses _ = raise (System.Net.Sockets.SocketException())
                member _.Ping _ = None
                member _.GetHostName host = host }

        let logger = TestFixtures.createMockLoggerWithVerify<ApiUrlProvider> ()
        let provider = ApiUrlProvider(logger.Object, resolver) :> IApiUrlProvider

        provider.GetUrl() |> should equal "de2.api.radio-browser.info"

        let errorLogged =
            logger.Invocations
            |> Seq.exists (fun invocation ->
                invocation.Method.Name = "Log"
                && unbox<LogLevel> invocation.Arguments.[0] = LogLevel.Error)

        Assert.True errorLogged

    [<Fact>]
    let ``SystemApiHostResolver exposes DNS resolution and ping operations`` () =
        let resolver = SystemApiHostResolver() :> IApiHostResolver

        Assert.NotEmpty(resolver.GetHostAddresses "localhost")
        resolver.GetHostName "localhost" |> should not' (be EmptyString)

    [<Fact>]
    let ``Mock ApiUrlProvider returns its configured URL`` () =
        let testUrl = TestData.testApiUrl
        let mockProvider = MockServices.createMockApiUrlProvider testUrl

        mockProvider.Object.GetUrl() |> should equal testUrl
