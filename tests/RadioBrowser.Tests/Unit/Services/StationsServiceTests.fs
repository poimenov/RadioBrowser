namespace RadioBrowser.Tests.Unit.Services

open System
open System.Threading.Tasks
open Microsoft.Extensions.Options
open Xunit
open FsUnit.Xunit
open RadioBrowser
open RadioBrowser.Interfaces
open RadioBrowser.StationsService

module StationsServiceTests =

    let private createFavoritesDataAccess isFavorite getFavorites =
        { new IFavoritesDataAccess with
            member _.GetFavorites(name, parameters) = getFavorites name parameters
            member _.Exists _ = false
            member _.Add _ = ()
            member _.Update _ = Task.FromResult()
            member _.Remove _ = ()
            member _.IsFavorites ids =
                ids |> Array.map (fun id -> id, isFavorite id) |> Map.ofArray
            member _.FavoritesCount() = 0 }

    let private createService handler dataAccess =
        StationsService(handler, dataAccess, Options.Create(AppSettings())) :> IStationsService

    [<Fact>]
    let ``GetStationsByClicks requests the top-click endpoint with paging parameters`` () =
        let mutable capturedRequest = None

        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(url, parameters) =
                    capturedRequest <- Some(url, parameters)
                    async.Return(Error "stop after capturing request") }

        let service = createService handler (createFavoritesDataAccess (fun _ -> false) (fun _ _ -> Ok [||]))
        let parameters = GetStationParameters(15, 25, true)

        match service.GetStationsByClicks parameters |> Async.RunSynchronously with
        | Error message -> message |> should equal "stop after capturing request"
        | Ok _ -> failwith "Expected the fake handler error"

        capturedRequest
        |> should equal (Some("stations/topclick/25", [ "offset", "15"; "hidebroken", "True" ]))

    [<Fact>]
    let ``GetStationsByVotes requests the top-vote endpoint`` () =
        let mutable capturedRequest = None

        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(url, parameters) =
                    capturedRequest <- Some(url, parameters)
                    async.Return(Error "captured") }

        let service = createService handler (createFavoritesDataAccess (fun _ -> false) (fun _ _ -> Ok [||]))

        match service.GetStationsByVotes(GetStationParameters(0, 20, false)) |> Async.RunSynchronously with
        | Error message -> message |> should equal "captured"
        | Ok _ -> failwith "Expected the fake handler error"

        capturedRequest
        |> should equal (Some("stations/topvote/20", [ "offset", "0"; "hidebroken", "False" ]))

    [<Fact>]
    let ``VoteStation returns the API rejection message`` () =
        let stationId = Guid.NewGuid()
        let mutable capturedRequest = None

        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(url, parameters) =
                    capturedRequest <- Some(url, parameters)
                    async.Return(Ok """{"ok":false,"message":"you are voting for the same station too often"}""") }

        let service = createService handler (createFavoritesDataAccess (fun _ -> false) (fun _ _ -> Ok [||]))

        match service.VoteStation stationId |> Async.RunSynchronously with
        | Error message -> message |> should equal "you are voting for the same station too often"
        | Ok () -> failwith "Expected the API to reject the vote"

        let url, parameters = capturedRequest.Value
        url |> should equal $"vote/{stationId}"
        parameters |> List.isEmpty |> should be True

    [<Fact>]
    let ``VoteStation succeeds only when the API confirms the vote`` () =
        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(_, _) =
                    async.Return(Ok """{"ok":true,"message":"voted for station successfully"}""") }

        let service = createService handler (createFavoritesDataAccess (fun _ -> false) (fun _ _ -> Ok [||]))

        match service.VoteStation(Guid.NewGuid()) |> Async.RunSynchronously with
        | Ok () -> ()
        | Error message -> failwithf "Expected the vote to succeed, got: %s" message

    [<Fact>]
    let ``SearchStations includes supplied filters and configured codec and language`` () =
        let mutable capturedRequest = None
        let settings = AppSettings()
        settings.Codec <- "MP3"
        settings.Language <- "english"

        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(url, parameters) =
                    capturedRequest <- Some(url, parameters)
                    async.Return(Error "captured") }

        let service =
            StationsService(
                handler,
                createFavoritesDataAccess (fun _ -> false) (fun _ _ -> Ok [||]),
                Options.Create settings
            )
            :> IStationsService

        let search = SearchStationParameters(Some "news", Some true, Some "US", Some "jazz", Some false)
        match service.SearchStations(search, GetStationParameters(3, 12, false)) |> Async.RunSynchronously with
        | Error message -> message |> should equal "captured"
        | Ok _ -> failwith "Expected the fake handler error"

        let url, query = capturedRequest.Value
        url |> should equal "stations/search"
        query
        |> should equal
            [ "name", "news"
              "nameExact", "True"
              "countrycode", "US"
              "tag", "jazz"
              "tagExact", "False"
              "codec", "MP3"
              "language", "english"
              "offset", "3"
              "limit", "12"
              "order", "votes"
              "reverse", "true"
              "hidebroken", "False" ]

    [<Fact>]
    let ``SearchStations omits absent filters and blank codec and language`` () =
        let mutable capturedParameters = []

        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(_, parameters) =
                    capturedParameters <- parameters
                    async.Return(Error "captured") }

        let settings = AppSettings()
        settings.Codec <- " "
        settings.Language <- null

        let service =
            StationsService(
                handler,
                createFavoritesDataAccess (fun _ -> false) (fun _ _ -> Ok [||]),
                Options.Create settings
            )
            :> IStationsService

        service.SearchStations(SearchStationParameters(None, None, None, None, None), GetStationParameters(0, 7, true))
        |> Async.RunSynchronously
        |> ignore

        capturedParameters
        |> should equal
            [ "offset", "0"
              "limit", "7"
              "order", "votes"
              "reverse", "true"
              "hidebroken", "True" ]

    [<Fact>]
    let ``GetStations maps JSON and marks favorite stations`` () =
        let stationId = Guid.Parse "01234567-89ab-cdef-0123-456789abcdef"
        let json =
            """[{"stationuuid":"01234567-89ab-cdef-0123-456789abcdef","name":"Best Radio","url":"http://example.com/listen","url_resolved":"http://stream.example.com/live","homepage":"https://example.com","favicon":"https://example.com/icon.png","tags":"jazz,pop","country":"Switzerland","countrycode":"CH","language":"german","codec":"MP3","bitrate":128,"votes":42}]"""

        let mutable capturedRequest = None

        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(url, parameters) =
                    capturedRequest <- Some(url, parameters)
                    async.Return(Ok json) }

        let service =
            createService handler (createFavoritesDataAccess (fun id -> id = stationId) (fun _ _ -> Ok [||]))

        let result = service.GetStations [| stationId |] |> Async.RunSynchronously
        capturedRequest
        |> should equal (Some("stations/byuuid", List.singleton ("uuids", string stationId)))

        match result with
        | Error message -> failwith message
        | Ok [| station |] ->
            station.Id |> should equal stationId
            station.Name |> should equal "Best Radio"
            station.UrlResolved |> should equal "http://stream.example.com/live"
            station.CountryCode |> should equal "CH"
            station.Bitrate |> should equal 128
            station.Votes |> should equal 42
            station.IsFavorite |> should be True
        | Ok stations -> failwithf "Expected one station, got %d" stations.Length

    [<Fact>]
    let ``GetStations propagates handler errors`` () =
        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(_, _) = async.Return(Error "API unavailable") }

        let service = createService handler (createFavoritesDataAccess (fun _ -> false) (fun _ _ -> Ok [||]))

        match service.GetStations [||] |> Async.RunSynchronously with
        | Error message -> message |> should equal "API unavailable"
        | Ok _ -> failwith "Expected the fake handler error"

    [<Fact>]
    let ``GetFavoriteStations delegates name and paging parameters`` () =
        let expected = [| { Id = Guid.NewGuid(); Name = "Favorite"; Url = ""; UrlResolved = ""; Homepage = ""; Favicon = ""; Tags = ""; Country = ""; CountryCode = ""; Language = ""; Codec = ""; Bitrate = 0; Votes = 1; IsFavorite = true } |]
        let mutable captured = None

        let favorites =
            createFavoritesDataAccess
                (fun _ -> false)
                (fun name parameters ->
                    captured <- Some(name, parameters.Offset, parameters.Limit, parameters.Hidebroken)
                    Ok expected)

        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(_, _) = failwith "No HTTP request should be made" }

        let service = createService handler favorites
        let actual = service.GetFavoriteStations(Some "jazz", GetStationParameters(2, 8, true)) |> Async.RunSynchronously

        match actual with
        | Error message -> failwith message
        | Ok [| station |] -> station.Id |> should equal expected.[0].Id
        | Ok stations -> failwithf "Expected one favorite, got %d" stations.Length
        captured |> should equal (Some(Some "jazz", 2, 8, true))

    [<Fact>]
    let ``Settings are exposed`` () =
        let settings = AppSettings()
        let favorites = createFavoritesDataAccess (fun _ -> false) (fun _ _ -> Ok [||])
        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(_, _) = async.Return(Error "unused") }

        let service =
            StationsService(handler, favorites, Options.Create settings)
            :> IStationsService

        service.Settings |> should equal settings
