[<AutoOpen>]
module RadioBrowser.BrowseState

open System
open System.Linq
open Fun.Blazor

type CurrentSearchMode =
    | Search of SearchStationParameters
    | Favorites of string option
    | ByVotes
    | ByClicks
    | History

type LoadingState<'T> =
    | Loaded of 'T
    | Loading of 'T
    | Failed of ('T * string)
    | EndOfList of 'T

type StationBrowseStore(store: IShareStore) =
    member _.Stations = store.CreateCVal("Stations", Loaded(Enumerable.Empty<Station>()))
    member _.IsLoadingNextPage = store.CreateCVal("IsLoadingNextPage", false)
    member _.Countries = store.CreateCVal("Countries", Loaded(Array.Empty<CountriesProvider.Country>()))
    member _.Tags = store.CreateCVal("Tags", Loaded(Array.Empty<NameAndCountProvider.NameAndCount>()))
    member _.SearchMode = store.CreateCVal("SearchMode", ByVotes)
