[<AutoOpen>]
module RadioBrowser.PresentationStores

open System
open Microsoft.FluentUI.AspNetCore.Components
open Fun.Blazor

type SelectedStation =
    | NotSelected
    | Selected of Station

type AppTheme =
    | Light
    | Dark

type PlayerStore(store: IShareStore) =
    member _.SelectedStation = store.CreateCVal("SelectedStation", NotSelected)
    member _.SelectedStationIsFavorite = store.CreateCVal("SelectedStationIsFavorite", false)
    member _.VotedStations = store.CreateCVal("VotedStations", Set.empty<Guid>)
    member _.VotingStations = store.CreateCVal("VotingStations", Set.empty<Guid>)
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

type StationListComponentStore(browse: StationBrowseStore, shell: ShellStore, loader: StationListLoader) =
    member _.Browse = browse
    member _.Shell = shell
    member _.Loader = loader
