namespace RadioBrowser.Tests.Unit.Services

open System
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open Xunit
open RadioBrowser.PluginContract
open RadioBrowser.Z3FmPlugin

module SongDownloaderPluginTests =

    type private StubHttpMessageHandler(send: HttpRequestMessage -> Task<HttpResponseMessage>) =
        inherit HttpMessageHandler()

        override _.SendAsync(request, _) = send request

    let private createFactory makeClient =
        { new IHttpClientFactory with
            member _.CreateClient(name) = makeClient name }

    let private createPlugin factory =
        let plugin = SongDownloaderPlugin()
        plugin.HttpClientFactory <- factory
        plugin

    [<Fact>]
    let ``Search rejects blank keywords without creating an HTTP client`` () =
        let mutable createClientCalls = 0
        let factory =
            createFactory (fun _ ->
                createClientCalls <- createClientCalls + 1
                new HttpClient())

        let plugin = createPlugin factory
        let result = plugin.Search("  ").GetAwaiter().GetResult()

        Assert.False result.Success
        Assert.Equal("Keyword is empty.", result.Message)
        Assert.Equal(0, createClientCalls)

    [<Fact>]
    let ``Search escapes the keyword and maps returned tracks`` () =
        let mutable requestUri = None

        let body =
            """[{"id":123,"title":"Track","artist":"Artist","artist_id":7,"href":"https://cdn.example/track.mp3","storage_group":1,"date_create":"2025-01-01","icon":"https://cdn.example/icon.png","duration":125}]"""

        let handler =
            new StubHttpMessageHandler(fun request ->
                requestUri <- Some request.RequestUri
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(body))))

        let factory = createFactory (fun _ -> new HttpClient(handler))
        let plugin = createPlugin factory
        let result = plugin.Search("rock & roll", CancellationToken.None, 5).GetAwaiter().GetResult()

        Assert.True result.Success
        Assert.Equal("https://m.z3.fm/mp3/search?keywords=rock%20%26%20roll", requestUri.Value.AbsoluteUri)

        let track = Assert.Single(result.Result)
        Assert.Equal("123", track.Id)
        Assert.Equal("Track", track.Title)
        Assert.Equal("Artist", track.Artist)
        Assert.Equal("track.mp3", track.FileName)
        Assert.Equal("02:05", track.DisplayDuration)

    [<Fact>]
    let ``Download validates destination before requesting the track`` () =
        let mutable createClientCalls = 0
        let factory =
            createFactory (fun _ ->
                createClientCalls <- createClientCalls + 1
                new HttpClient())

        let track = Track("123", "Track", "Artist", "track.mp3", TimeSpan.FromMinutes 2.0)
        let plugin = createPlugin factory
        let result = plugin.Download(track, " ").GetAwaiter().GetResult()

        Assert.False result.Success
        Assert.Equal("Destination path is empty.", result.Message)
        Assert.Equal(0, createClientCalls)

    [<Fact>]
    let ``Download writes response content to the destination folder`` () =
        let directory = Path.Combine(Path.GetTempPath(), "RadioBrowser.Tests", Guid.NewGuid().ToString("N"))
        let expectedBytes = Encoding.UTF8.GetBytes "audio-content"

        try
            let handler =
                new StubHttpMessageHandler(fun _ ->
                    Task.FromResult(
                        new HttpResponseMessage(
                            HttpStatusCode.OK,
                            Content = new ByteArrayContent(expectedBytes)
                        )
                    ))

            let factory = createFactory (fun _ -> new HttpClient(handler))
            let plugin = createPlugin factory
            let track = Track("123", "Track", "Artist", "track.mp3", TimeSpan.FromMinutes 2.0)
            let result = plugin.Download(track, directory).GetAwaiter().GetResult()

            Assert.True result.Success
            Assert.Equal<byte>(expectedBytes, File.ReadAllBytes(Path.Combine(directory, "track.mp3")))
        finally
            if Directory.Exists directory then
                Directory.Delete(directory, true)

    [<Fact>]
    let ``Download reports HTTP failures`` () =
        let handler =
            new StubHttpMessageHandler(fun _ ->
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)))

        let plugin = createPlugin (createFactory (fun _ -> new HttpClient(handler)))
        let directory = Path.Combine(Path.GetTempPath(), "RadioBrowser.Tests", Guid.NewGuid().ToString("N"))
        let track = Track("missing", "Track", "Artist", "track.mp3", TimeSpan.Zero)

        try
            let result = plugin.Download(track, directory).GetAwaiter().GetResult()
            Assert.False result.Success
            Assert.Contains("404", result.Message)
            Assert.NotNull result.Exception
            Assert.False(Directory.Exists directory)
        finally
            if Directory.Exists directory then
                Directory.Delete(directory, true)
