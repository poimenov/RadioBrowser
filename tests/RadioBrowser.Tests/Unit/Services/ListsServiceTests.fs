namespace RadioBrowser.Tests.Unit.Services

open Microsoft.Extensions.Options
open Xunit
open FsUnit.Xunit
open RadioBrowser
open RadioBrowser.Interfaces
open RadioBrowser.ListsService

module ListsServiceTests =

    [<Fact>]
    let ``GetTags requests sorted tags with configured limit and parses response`` () =
        let mutable capturedRequest = None

        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(url, parameters) =
                    capturedRequest <- Some(url, parameters)
                    async.Return(Ok """[{"name":"jazz","stationcount":"42"}]""") }

        let settings = AppSettings()
        settings.LimitTagsCount <- 75
        let service = ListsService(handler, Options.Create settings) :> IListsService

        let result = service.GetTags() |> Async.RunSynchronously

        capturedRequest
        |> should equal
            (Some(
                "tags",
                [ "limit", "75"
                  "offset", "0"
                  "order", "stationcount"
                  "reverse", "true"
                  "hidebroken", "true" ]
            ))

        match result with
        | Error message -> failwith message
        | Ok [| tag |] ->
            tag.Name |> should equal "jazz"
            tag.Stationcount |> should equal 42
        | Ok tags -> failwithf "Expected one tag, got %d" tags.Length

    [<Theory>]
    [<InlineData(0)>]
    [<InlineData(-5)>]
    let ``GetTags uses fallback limit for non-positive settings`` limit =
        let mutable capturedParameters = []

        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(_, parameters) =
                    capturedParameters <- parameters
                    async.Return(Ok "[]") }

        let settings = AppSettings()
        settings.LimitTagsCount <- limit
        let service = ListsService(handler, Options.Create settings) :> IListsService

        match service.GetTags() |> Async.RunSynchronously with
        | Ok tags -> tags.Length |> should equal 0
        | Error message -> failwith message
        capturedParameters |> List.head |> should equal ("limit", "300")

    [<Fact>]
    let ``List endpoints use expected paths and preserve handler errors`` () =
        let mutable requestedUrls = []

        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(url, _) =
                    requestedUrls <- url :: requestedUrls
                    async.Return(Error $"unavailable: {url}") }

        let service = ListsService(handler, Options.Create(AppSettings())) :> IListsService

        let assertError expected result =
            match result with
            | Error message -> message |> should equal expected
            | Ok _ -> failwith "Expected the fake handler error"

        service.GetCountries() |> Async.RunSynchronously |> assertError "unavailable: countries"
        service.GetLanguages() |> Async.RunSynchronously |> assertError "unavailable: languages"
        service.GetCountryCodes() |> Async.RunSynchronously |> assertError "unavailable: countrycodes"
        service.GetCodecs() |> Async.RunSynchronously |> assertError "unavailable: codecs"
        requestedUrls |> List.rev |> should equal [ "countries"; "languages"; "countrycodes"; "codecs" ]

    [<Fact>]
    let ``GetCountries and GetLanguages parse their respective JSON shapes`` () =
        let handler =
            { new IHttpHandler with
                member _.GetJsonStringAsync(url, _) =
                    match url with
                    | "countries" -> async.Return(Ok """[{"name":"Canada","iso_3166_1":"CA","stationcount":"123"}]""")
                    | "languages" -> async.Return(Ok """[{"name":"english","iso_639":"en","stationcount":"456"}]""")
                    | "countrycodes" -> async.Return(Ok """[{"name":"CA","stationcount":"123"}]""")
                    | "codecs" -> async.Return(Ok """[{"name":"MP3","stationcount":"456"}]""")
                    | _ -> async.Return(Error "unexpected endpoint") }

        let service = ListsService(handler, Options.Create(AppSettings())) :> IListsService

        match service.GetCountries() |> Async.RunSynchronously with
        | Ok [| country |] ->
            country.Name |> should equal "Canada"
            country.Iso31661 |> should equal "CA"
            country.Stationcount |> should equal 123
        | Error message -> failwith message
        | Ok countries -> failwithf "Expected one country, got %d" countries.Length

        match service.GetLanguages() |> Async.RunSynchronously with
        | Ok [| language |] ->
            language.Name |> should equal "english"
            language.Iso639 |> should equal "en"
            language.Stationcount |> should equal 456
        | Error message -> failwith message
        | Ok languages -> failwithf "Expected one language, got %d" languages.Length

        match service.GetCountryCodes() |> Async.RunSynchronously with
        | Ok [| countryCode |] ->
            countryCode.Name |> should equal "CA"
            countryCode.Stationcount |> should equal 123
        | Error message -> failwith message
        | Ok codes -> failwithf "Expected one country code, got %d" codes.Length

        match service.GetCodecs() |> Async.RunSynchronously with
        | Ok [| codec |] ->
            codec.Name |> should equal "MP3"
            codec.Stationcount |> should equal 456
        | Error message -> failwith message
        | Ok codecs -> failwithf "Expected one codec, got %d" codecs.Length
