namespace RadioBrowser

open System
open System.Linq
open Fun.Blazor

[<AutoOpen>]
module TestShareStoreExtensions =
    type IShareStore with
        member store.IsMenuOpen = store.CreateCVal("IsMenuOpen", true)
        member store.Theme = store.CreateCVal("Theme", Light)
        member store.AccentColor = store.CreateCVal("AccentColor", "#036ac4")
        member store.CultureName = store.CreateCVal("CultureName", "en-US")
        member store.Stations =
            store.CreateCVal("Stations", Loaded(Enumerable.Empty<Station>()))
        member store.SelectedStation = store.CreateCVal("SelectedStation", NotSelected)
        member store.SelectedStationIsFavorite = store.CreateCVal("SelectedStationIsFavorite", false)
        member store.Countries =
            store.CreateCVal("Countries", Loaded(Array.Empty<CountriesProvider.Country>()))
        member store.Tags =
            store.CreateCVal("Tags", Loaded(Array.Empty<NameAndCountProvider.NameAndCount>()))
        member store.Volume = store.CreateCVal("Volume", 0.5)
        member store.SearchMode = store.CreateCVal("SearchMode", ByVotes)
        member store.HeaderTitle = store.CreateCVal("HeaderTitle", "")
        member store.HeaderIcon =
            store.CreateCVal<Microsoft.FluentUI.AspNetCore.Components.Icon>(
                "HeaderIcon",
                Microsoft.FluentUI.AspNetCore.Components.Icons.Regular.Size24.Home()
            )
        member store.IsPlaying = store.CreateCVal("IsPlaying", false)
        member store.Title = store.CreateCVal<string option>("Title", None)
        member store.GetTitleDelay = store.CreateCVal("GetTitleDelay", 5000)
        member store.History = store.CreateCVal("History", ([]: HistoryRecord list))
        member store.HistoryTruncateCount = store.CreateCVal("HistoryTruncateCount", 100)
