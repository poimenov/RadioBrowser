namespace RadioBrowser.Tests.Unit.DataAccess

open System
open System.IO
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Logging
open Xunit
open FsUnit.Xunit
open RadioBrowser
open RadioBrowser.Interfaces
open RadioBrowser.FavoritesDataAccess
open RadioBrowser.Tests

module FavoritesDataAccessTests =

    let private withDatabase action =
        let directory = Path.Combine(Path.GetTempPath(), "RadioBrowser.Tests", Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory directory |> ignore

        try
            let databasePath = Path.Combine(directory, "favorites.db")
            action $"Filename={databasePath};Connection=shared"
        finally
            Directory.Delete(directory, true)

    let private createDataAccess connectionString =
        let logger: ILogger<FavoritesDataAccess> = TestFixtures.createMockLogger<FavoritesDataAccess> ()
        FavoritesDataAccess(logger, connectionString) :> IFavoritesDataAccess

    [<Fact>]
    let ``favorites data access resolves through dependency injection`` () =
        let services = ServiceCollection()
        services.AddLogging() |> ignore
        services.AddTransient<IFavoritesDataAccess, FavoritesDataAccess>() |> ignore

        use provider = services.BuildServiceProvider()
        provider.GetRequiredService<IFavoritesDataAccess>() |> ignore

    let private createStation id name votes : Station =
        { Id = id
          Name = name
          Url = $"https://example.test/{id}"
          UrlResolved = $"https://stream.example.test/{id}"
          Homepage = ""
          Favicon = ""
          Tags = ""
          Country = ""
          CountryCode = ""
          Language = ""
          Codec = "MP3"
          Bitrate = 128
          Votes = votes
          IsFavorite = false }

    [<Fact>]
    let ``favorites support add, duplicate prevention, lookup, and removal`` () =
        withDatabase (fun connectionString ->
            let access = createDataAccess connectionString
            let firstId = Guid.NewGuid()
            let secondId = Guid.NewGuid()
            let station = createStation firstId "Jazz Radio" 12

            access.Add station
            match access.GetFavorites(None, GetStationParameters(0, 10, true)) with
            | Ok favorites -> favorites |> Array.exists (fun item -> item.Id = firstId && item.IsFavorite) |> should be True
            | Error message -> failwith message
            access.Add(createStation firstId "Duplicate" 100)
            access.Add(createStation secondId "Rock Radio" 24)

            access.Exists firstId |> should be True
            access.FavoritesCount() |> should equal 2
            let missingId = Guid.NewGuid()
            access.IsFavorites [| firstId; missingId; secondId |]
            |> should equal (Map.ofList [ firstId, true; missingId, false; secondId, true ])

            access.Remove firstId
            access.Exists firstId |> should be False
            access.FavoritesCount() |> should equal 1)

    [<Fact>]
    let ``favorites are sorted by votes and support case-insensitive name filtering and paging`` () =
        withDatabase (fun connectionString ->
            let access = createDataAccess connectionString
            access.Add(createStation (Guid.NewGuid()) "Jazz One" 10)
            access.Add(createStation (Guid.NewGuid()) "Jazz Two" 30)
            access.Add(createStation (Guid.NewGuid()) "Rock Three" 20)

            match access.GetFavorites(None, GetStationParameters(0, 2, true)) with
            | Error message -> failwith message
            | Ok stations ->
                stations |> Array.map (fun station -> station.Name)
                |> should equal [| "Jazz Two"; "Rock Three" |]

            match access.GetFavorites(Some "jAzZ", GetStationParameters(1, 1, false)) with
            | Error message -> failwith message
            | Ok [| station |] -> station.Name |> should equal "Jazz One"
            | Ok stations -> failwithf "Expected one filtered station, got %d" stations.Length)

    [<Fact>]
    let ``favorites update existing stations and ignore unknown ids`` () =
        withDatabase (fun connectionString ->
            let access = createDataAccess connectionString
            let existingId = Guid.NewGuid()
            access.Add(createStation existingId "Before" 1)

            let updated = createStation existingId "After" 50
            let unknown = createStation (Guid.NewGuid()) "Not saved" 99
            (access.Update [| updated; unknown |]).GetAwaiter().GetResult()

            match access.GetFavorites(None, GetStationParameters(0, 10, true)) with
            | Error message -> failwith message
            | Ok [| station |] ->
                station.Name |> should equal "After"
                station.Votes |> should equal 50
            | Ok stations -> failwithf "Expected one favorite, got %d" stations.Length)
