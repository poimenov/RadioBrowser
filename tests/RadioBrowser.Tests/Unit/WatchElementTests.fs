namespace RadioBrowser.Tests.Unit

open System
open System.Linq
open Microsoft.Extensions.DependencyInjection
open Xunit
open FsUnit.Xunit
open Fun.Blazor
open RadioBrowser
open RadioBrowser.Interfaces
open RadioBrowser.WatchElement
open RadioBrowser.StationListLoader

module WatchElementTests =

    let private createStore () =
        let services = ServiceCollection().BuildServiceProvider()
        services, new StoreManager(services)

    let private createStation name : Station =
        { Id = Guid.NewGuid()
          Name = name
          Url = ""
          UrlResolved = ""
          Homepage = ""
          Favicon = ""
          Tags = ""
          Country = ""
          CountryCode = ""
          Language = ""
          Codec = ""
          Bitrate = 0
          Votes = 0
          IsFavorite = false }

    [<Fact>]
    let ``publishStationsResult appends successful page to existing stations`` () =
        let services, manager = createStore ()
        use services = services
        use manager = manager
        let store = manager :> IShareStore

        let existing = [| createStation "Existing" |]
        let added = [| createStation "Added" |]

        publishStationsResult(StationBrowseStore(store), Ok added, existing :> seq<Station>)

        match store.Stations.Value with
        | Loaded stations -> stations |> Seq.map (fun station -> station.Name) |> Seq.toArray |> should equal [| "Existing"; "Added" |]
        | _ -> failwith "Expected loaded stations"

    [<Fact>]
    let ``publishStationsResult reports end of list for an empty response`` () =
        let services, manager = createStore ()
        use services = services
        use manager = manager
        let store = manager :> IShareStore

        let existing = [| createStation "Existing" |]
        publishStationsResult(StationBrowseStore(store), Ok [||], existing :> seq<Station>)

        match store.Stations.Value with
        | EndOfList stations ->
            stations |> Seq.map (fun station -> station.Name) |> Seq.toArray
            |> should equal [| "Existing" |]
        | _ -> failwith "Expected end-of-list state"

    [<Fact>]
    let ``publishStationsResult keeps existing stations when request fails`` () =
        let services, manager = createStore ()
        use services = services
        use manager = manager
        let store = manager :> IShareStore

        let existing = [| createStation "Existing" |]
        publishStationsResult(StationBrowseStore(store), Error "network error", existing :> seq<Station>)

        match store.Stations.Value with
        | Failed(stations, message) ->
            stations |> Seq.map (fun station -> station.Name) |> Seq.toArray
            |> should equal [| "Existing" |]
            message |> should equal "network error"
        | _ -> failwith "Expected failed state"
