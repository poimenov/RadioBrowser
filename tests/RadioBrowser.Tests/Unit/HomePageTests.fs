namespace RadioBrowser.Tests.Unit

open Microsoft.Extensions.DependencyInjection
open Xunit
open FsUnit.Xunit
open Fun.Blazor
open RadioBrowser
open RadioBrowser.Interfaces
open RadioBrowser.HomePage

module HomePageTests =

    let private createStore () =
        let services = ServiceCollection().BuildServiceProvider()
        services, new StoreManager(services)

    let private createListsService getCountries getTags =
        { new IListsService with
            member _.GetCountries() = getCountries ()
            member _.GetLanguages() = async.Return(Error "unused")
            member _.GetCountryCodes() = async.Return(Error "unused")
            member _.GetCodecs() = async.Return(Error "unused")
            member _.GetTags() = getTags () }

    [<Fact>]
    let ``loadCountries loads and publishes countries when store is empty`` () =
        let services, manager = createStore ()
        use services = services
        use manager = manager
        let store = manager :> IShareStore

        let expected = CountriesProvider.ParseList """[{"name":"Canada","iso_3166_1":"CA","stationcount":"12"}]"""
        let mutable calls = 0

        let lists =
            createListsService
                (fun () ->
                    calls <- calls + 1
                    async.Return(Ok expected))
                (fun () -> async.Return(Error "unused"))

        loadCountries(StationBrowseStore(store), lists) |> Async.RunSynchronously

        calls |> should equal 1

        match store.Countries.Value with
        | Loaded [| country |] -> country.Name |> should equal "Canada"
        | Loaded countries -> failwithf "Expected one country, got %d" countries.Length
        | _ -> failwith "Expected loaded countries"

    [<Fact>]
    let ``loadCountries retains an empty list and publishes the API error`` () =
        let services, manager = createStore ()
        use services = services
        use manager = manager
        let store = manager :> IShareStore

        let lists =
            createListsService
                (fun () -> async.Return(Error "countries unavailable"))
                (fun () -> async.Return(Error "unused"))

        loadCountries(StationBrowseStore(store), lists) |> Async.RunSynchronously

        match store.Countries.Value with
        | Failed(countries, message) ->
            countries.Length |> should equal 0
            message |> should equal "countries unavailable"
        | _ -> failwith "Expected a failed country state"

    [<Fact>]
    let ``loadCountries does not refetch an already populated store`` () =
        let services, manager = createStore ()
        use services = services
        use manager = manager
        let store = manager :> IShareStore

        let country = CountriesProvider.ParseList """[{"name":"Canada","iso_3166_1":"CA","stationcount":"12"}]"""
        store.Countries.Publish(Loaded country)
        let mutable calls = 0

        let lists =
            createListsService
                (fun () ->
                    calls <- calls + 1
                    async.Return(Error "unexpected request"))
                (fun () -> async.Return(Error "unused"))

        loadCountries(StationBrowseStore(store), lists) |> Async.RunSynchronously

        calls |> should equal 0
        store.Countries.Value |> should equal (Loaded country)

    [<Fact>]
    let ``loadTasks loads tags and publishes errors`` () =
        let services, manager = createStore ()
        use services = services
        use manager = manager
        let store = manager :> IShareStore

        let expected = NameAndCountProvider.ParseList """[{"name":"jazz","stationcount":"42"}]"""
        let mutable calls = 0

        let lists =
            createListsService
                (fun () -> async.Return(Error "unused"))
                (fun () ->
                    calls <- calls + 1
                    async.Return(Ok expected))

        loadTasks(StationBrowseStore(store), lists) |> Async.RunSynchronously

        calls |> should equal 1

        match store.Tags.Value with
        | Loaded [| tag |] -> tag.Name |> should equal "jazz"
        | Loaded tags -> failwithf "Expected one tag, got %d" tags.Length
        | _ -> failwith "Expected loaded tags"
