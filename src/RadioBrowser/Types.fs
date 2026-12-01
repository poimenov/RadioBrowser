[<AutoOpen>]
module RadioBrowser.Types

open System
open System.Linq
open Microsoft.Extensions.Localization
open Microsoft.FluentUI.AspNetCore.Components
open Fun.Blazor
open RadioBrowser.PluginContract

type SelectedStation =
    | NotSelected
    | Selected of Station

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

type AppTheme =
    | Light
    | Dark

[<Struct>]
type Country =
    { Name: string
      Code: string }

type StationBrowseStore(store: IShareStore) =
    member _.Stations = store.CreateCVal("Stations", Loaded(Enumerable.Empty<Station>()))
    member _.IsLoadingNextPage = store.CreateCVal("IsLoadingNextPage", false)
    member _.Countries = store.CreateCVal("Countries", Loaded(Array.Empty<CountriesProvider.Country>()))
    member _.Tags = store.CreateCVal("Tags", Loaded(Array.Empty<NameAndCountProvider.NameAndCount>()))
    member _.SearchMode = store.CreateCVal("SearchMode", ByVotes)

type PlayerStore(store: IShareStore) =
    member _.SelectedStation = store.CreateCVal("SelectedStation", NotSelected)
    member _.SelectedStationIsFavorite = store.CreateCVal("SelectedStationIsFavorite", false)
    member _.Volume = store.CreateCVal("Volume", 0.5)
    member _.IsPlaying = store.CreateCVal("IsPlaying", false)
    member _.Title = store.CreateCVal<string option>("Title", None)
    member _.GetTitleDelay = store.CreateCVal("GetTitleDelay", 5000)

type ShellStore(store: IShareStore) =
    member _.IsMenuOpen = store.CreateCVal("IsMenuOpen", true)
    member _.Theme = store.CreateCVal("Theme", Light)
    member _.AccentColor = store.CreateCVal("AccentColor", "#036ac4")
    member _.CultureName = store.CreateCVal("CultureName", "en-US")
    member _.HeaderTitle = store.CreateCVal("HeaderTitle", "")
    member _.HeaderIcon = store.CreateCVal<Icon>("HeaderIcon", Icons.Regular.Size24.Home())

type HistoryStore(store: IShareStore) =
    member _.History = store.CreateCVal("History", ([]: HistoryRecord list))
    member _.HistoryTruncateCount = store.CreateCVal("HistoryTruncateCount", 100)

type BrowsePageStore(browse: StationBrowseStore, shell: ShellStore) =
    member _.Browse = browse
    member _.Shell = shell

type AppComponentStore(shell: ShellStore, player: PlayerStore) =
    member _.Shell = shell
    member _.Player = player

type GitHub() =
    inherit
        Icon(
            "GitHub",
            IconVariant.Regular,
            IconSize.Size20,
            @"<path fill-rule=""evenodd"" clip-rule=""evenodd"" d=""M10.178 0C4.55 0 0 4.583 0 10.254c0 4.533 2.915 8.369 6.959 9.727 0.506 0.102 0.691 -0.221 0.691 -0.492 0 -0.238 -0.017 -1.053 -0.017 -1.901 -2.831 0.611 -3.421 -1.222 -3.421 -1.222 -0.455 -1.188 -1.129 -1.494 -1.129 -1.494 -0.927 -0.628 0.068 -0.628 0.068 -0.628 1.028 0.068 1.567 1.053 1.567 1.053 0.91 1.562 2.376 1.12 2.966 0.849 0.084 -0.662 0.354 -1.12 0.64 -1.375 -2.258 -0.238 -4.634 -1.12 -4.634 -5.059 0 -1.12 0.404 -2.037 1.045 -2.75 -0.101 -0.255 -0.455 -1.307 0.101 -2.716 0 0 0.859 -0.272 2.797 1.053a9.786 9.786 0 0 1 2.545 -0.34c0.859 0 1.735 0.119 2.544 0.34 1.938 -1.324 2.797 -1.053 2.797 -1.053 0.556 1.409 0.202 2.462 0.101 2.716 0.657 0.713 1.045 1.63 1.045 2.75 0 3.939 -2.376 4.804 -4.651 5.059 0.371 0.323 0.691 0.934 0.691 1.901 0 1.375 -0.017 2.479 -0.017 2.818 0 0.272 0.185 0.594 0.691 0.493 4.044 -1.358 6.959 -5.195 6.959 -9.727C20.356 4.583 15.789 0 10.178 0z""/>"
        )

let emptyStations = Enumerable.Empty<Station>()

type DialogData<'T>(data: 'T) =
    member val Data = data with get, set

type DownloadPanelData(downloader: ISongDownloaderPlugin, search: string) =
    member val Downloader = downloader with get, set
    member val Search = search with get, set
