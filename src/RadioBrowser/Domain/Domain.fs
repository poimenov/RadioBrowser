[<AutoOpen>]
module RadioBrowser.Domain

open System
open FSharp.Data

type StationsProvider =
    JsonProvider<
        Sample="../../src/RadioBrowser/Domain/Samples/Stations.json",
        SampleIsList=true,
        RootName="Stations",
        Encoding="utf-8"
     >

type CountriesProvider =
    JsonProvider<
        Sample="../../src/RadioBrowser/Domain/Samples/Countries.json",
        SampleIsList=true,
        RootName="Countries",
        Encoding="utf-8"
     >

type LanguagesProvider =
    JsonProvider<
        Sample="../../src/RadioBrowser/Domain/Samples/Languages.json",
        SampleIsList=true,
        RootName="Languages",
        Encoding="utf-8"
     >

type NameAndCountProvider =
    JsonProvider<
        Sample="../../src/RadioBrowser/Domain/Samples/NameAndCount.json",
        SampleIsList=true,
        RootName="NameAndCount",
        Encoding="utf-8"
     >

type GetStationParameters(offset: int, limit: int, hidebroken: bool) =
    member _.Offset = offset
    member _.Limit = limit
    member _.Hidebroken = hidebroken

type SearchStationParameters
    (name: string option, nameExact: bool option, countryCode: string option, tag: string option, tagExact: bool option)
    =
    member _.Name = name
    member _.NameExact = nameExact
    member _.CountryCode = countryCode
    member _.Tag = tag
    member _.TagExact = tagExact

[<CLIMutable>]
type Station =
    { Id: Guid
      Name: string
      Url: string
      UrlResolved: string
      Homepage: string
      Favicon: string
      Tags: string
      Country: string
      CountryCode: string
      Language: string
      Codec: string
      Bitrate: int
      Votes: int
      IsFavorite: bool }

type StationMapper =
    static member toStation(station: StationsProvider.Station, isFavorite: bool) : Station =
        { Id = station.Stationuuid
          Name = station.Name
          Url = station.Url
          UrlResolved = station.UrlResolved
          Homepage = station.Homepage
          Favicon = station.Favicon
          Tags = station.Tags
          Country = station.Country
          CountryCode = station.Countrycode
          Language = station.Language
          Codec = station.Codec
          Bitrate = station.Bitrate
          Votes = station.Votes
          IsFavorite = isFavorite }

type HistoryRecord =
    { StartTime: DateTime
      Title: string
      StationName: string }
