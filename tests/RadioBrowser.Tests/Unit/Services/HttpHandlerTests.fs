namespace RadioBrowser.Tests.Unit.Services

open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Microsoft.Extensions.Logging
open Xunit
open FsUnit.Xunit
open RadioBrowser
open RadioBrowser.HttpHandler
open RadioBrowser.Tests

module HttpHandlerTests =

    type private StubHttpMessageHandler(send: HttpRequestMessage -> Task<HttpResponseMessage>) =
        inherit HttpMessageHandler()

        override _.SendAsync(request, _) = send request

    let private createClientFactory client =
        { new IHttpClientFactory with
            member _.CreateClient(_) = client }

    [<Fact>]
    let ``GetJsonStringAsync builds an encoded API request and returns its body`` () =
        let mutable capturedUri = None

        let response = new HttpResponseMessage(HttpStatusCode.OK)
        response.Content <- new StringContent """{"ok":true}"""

        let handler =
            new StubHttpMessageHandler(fun request ->
                capturedUri <- Some request.RequestUri
                Task.FromResult response)

        use client = new HttpClient(handler)
        let factory = createClientFactory client
        let apiUrl = MockServices.createMockApiUrlProvider "test.api.example"
        let logger = TestFixtures.createMockLogger<HttpHandler>()
        let service = HttpHandler(factory, apiUrl.Object, logger) :> IHttpHandler

        let result =
            service.GetJsonStringAsync(
                "stations/search",
                [ "name", "a b&c"; "tag", "rock/pop" ]
            )
            |> Async.RunSynchronously

        match result with
        | Error message -> failwith message
        | Ok body -> body |> should equal """{"ok":true}"""

        let uri = capturedUri.Value
        uri.Scheme |> should equal "https"
        uri.Host |> should equal "test.api.example"
        uri.AbsolutePath |> should equal "/json/stations/search"
        uri.Query |> should equal "?name=a+b%26c&tag=rock%2Fpop"

    [<Fact>]
    let ``GetJsonStringAsync returns an error when the HTTP transport fails`` () =
        let handler =
            new StubHttpMessageHandler(fun _ -> Task.FromException<HttpResponseMessage>(System.InvalidOperationException("transport failed")))

        use client = new HttpClient(handler)
        let apiUrl = MockServices.createMockApiUrlProvider "test.api.example"
        let logger = TestFixtures.createMockLogger<HttpHandler>()
        let service = HttpHandler(createClientFactory client, apiUrl.Object, logger) :> IHttpHandler

        let result =
            service.GetJsonStringAsync("stations", [])
            |> Async.RunSynchronously

        match result with
        | Ok _ -> failwith "Expected the fake transport to fail"
        | Error message -> Assert.Contains("transport failed", message)
