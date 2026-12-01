namespace RadioBrowser.Tests.Unit.DataAccess

open System
open System.IO
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Logging
open Microsoft.Extensions.Options
open Xunit
open FsUnit.Xunit
open RadioBrowser
open RadioBrowser.Interfaces
open RadioBrowser.HistoryDataAccess
open RadioBrowser.Tests

module HistoryDataAccessTests =

    let private withDatabase action =
        let directory = Path.Combine(Path.GetTempPath(), "RadioBrowser.Tests", Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory directory |> ignore

        try
            let databasePath = Path.Combine(directory, "history.db")
            action $"Filename={databasePath};Connection=shared"
        finally
            Directory.Delete(directory, true)

    let private createDataAccess connectionString historyTruncateCount =
        let settings = AppSettings()
        settings.HistoryTruncateCount <- historyTruncateCount
        let logger: ILogger<HistoryDataAccess> = TestFixtures.createMockLogger<HistoryDataAccess> ()

        HistoryDataAccess(
            Options.Create settings,
            logger,
            connectionString
        )
        :> IHistoryDataAccess

    [<Fact>]
    let ``history data access resolves through dependency injection`` () =
        let services = ServiceCollection()
        services.AddLogging() |> ignore
        services.AddSingleton<IOptions<AppSettings>>(Options.Create(AppSettings())) |> ignore
        services.AddTransient<IHistoryDataAccess, HistoryDataAccess>() |> ignore

        use provider = services.BuildServiceProvider()
        provider.GetRequiredService<IHistoryDataAccess>() |> ignore

    let private record startTime title stationName : HistoryRecord =
        { StartTime = startTime
          Title = title
          StationName = stationName }

    [<Fact>]
    let ``history records are unique by timestamp and returned chronologically`` () =
        withDatabase (fun connectionString ->
            let access = createDataAccess connectionString 100
            let firstTime = DateTime(2025, 1, 1, 10, 0, 0, DateTimeKind.Utc)
            let secondTime = firstTime.AddMinutes 1.0
            access.Add(record secondTime "Second" "Radio")
            access.Add(record firstTime "First" "Radio")
            access.Add(record secondTime "Duplicate timestamp" "Other")

            match access.GetHistory() with
            | Error message -> failwith message
            | Ok [ first; second ] ->
                first.StartTime.ToUniversalTime() |> should equal firstTime
                first.Title |> should equal "First"
                second.StartTime.ToUniversalTime() |> should equal secondTime
                second.Title |> should equal "Second"
            | Ok records -> failwithf "Expected two unique records, got %d" records.Length)

    [<Fact>]
    let ``history removes records older than the configured maximum`` () =
        withDatabase (fun connectionString ->
            let access = createDataAccess connectionString 2
            let startTime = DateTime(2025, 2, 1, 0, 0, 0, DateTimeKind.Utc)

            [ 0 .. 2 ]
            |> List.iter (fun minute ->
                access.Add(record (startTime.AddMinutes(float minute)) $"Track {minute}" "Radio"))

            match access.GetHistory() with
            | Error message -> failwith message
            | Ok [ oldest; newest ] ->
                oldest.Title |> should equal "Track 1"
                newest.Title |> should equal "Track 2"
            | Ok records -> failwithf "Expected history capped at two records, got %d" records.Length)
