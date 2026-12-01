namespace RadioBrowser.Tests.Unit.Services

open System.Net
open System.Net.Http
open System.Text
open System.Threading.Tasks
open Microsoft.Extensions.Options
open Xunit
open FsUnit.Xunit
open RadioBrowser
open RadioBrowser.MetadataService
open RadioBrowser.Tests

module MetadataServiceHttpTests =

    type private StubHttpMessageHandler(send: HttpRequestMessage -> Task<HttpResponseMessage>) =
        inherit HttpMessageHandler()

        override _.SendAsync(request, _) = send request

    let private createClientFactory client =
        { new IHttpClientFactory with
            member _.CreateClient(_) = client }

    [<Fact>]
    let ``GetTitleAsync sends ICY metadata request and extracts stream title`` () =
        let metadata = Encoding.UTF8.GetBytes "StreamTitle='Artist - Track';"
        let paddedMetadata = Array.zeroCreate<byte> 32
        System.Array.Copy(metadata, paddedMetadata, metadata.Length)
        let body = Array.concat [ Encoding.UTF8.GetBytes "data"; [| 2uy |]; paddedMetadata ]
        let response = new HttpResponseMessage(HttpStatusCode.OK)
        response.Content <- new ByteArrayContent(body)
        response.Headers.TryAddWithoutValidation("icy-metaint", "4") |> ignore

        let mutable requestedMetadata = false

        let handler =
            new StubHttpMessageHandler(fun request ->
                requestedMetadata <- request.Headers.Contains("Icy-MetaData")
                Task.FromResult response)

        use client = new HttpClient(handler)
        let factory = createClientFactory client
        let service =
            MetadataService(factory, Options.Create(AppSettings()), TestFixtures.createMockLogger<MetadataService>())
            :> IMetadataService

        let result = service.GetTitleAsync("https://radio.example/stream") |> Async.RunSynchronously

        requestedMetadata |> should be True

        match result with
        | Ok(Some title) -> title |> should equal "Artist - Track"
        | Ok None -> failwith "Expected a stream title"
        | Error error -> failwith error.Message

    [<Fact>]
    let ``GetTitleAsync returns no title when the response has no metadata interval`` () =
        let response = new HttpResponseMessage(HttpStatusCode.OK)
        response.Content <- new StringContent "audio"
        let handler = new StubHttpMessageHandler(fun _ -> Task.FromResult response)
        use client = new HttpClient(handler)

        let service =
            MetadataService(
                createClientFactory client,
                Options.Create(AppSettings()),
                TestFixtures.createMockLogger<MetadataService>()
            )
            :> IMetadataService

        match service.GetTitleAsync("https://radio.example/stream") |> Async.RunSynchronously with
        | Ok None -> ()
        | Ok(Some title) -> failwithf "Unexpected title: %s" title
        | Error error -> failwith error.Message

    [<Fact>]
    let ``GetTitleAsync returns an error for unsuccessful HTTP responses`` () =
        let response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        let handler = new StubHttpMessageHandler(fun _ -> Task.FromResult response)
        use client = new HttpClient(handler)

        let service =
            MetadataService(
                createClientFactory client,
                Options.Create(AppSettings()),
                TestFixtures.createMockLogger<MetadataService>()
            )
            :> IMetadataService

        match service.GetTitleAsync("https://radio.example/stream") |> Async.RunSynchronously with
        | Ok _ -> failwith "Expected an HTTP error"
        | Error error -> error |> should be instanceOfType<System.Net.Http.HttpRequestException>
