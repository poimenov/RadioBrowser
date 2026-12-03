namespace RadioBrowser.Tests.Unit

open System.Collections.Generic
open Microsoft.Extensions.DependencyInjection
open Xunit
open Fun.Blazor
open RadioBrowser
open RadioBrowser.Interfaces
open RadioBrowser.Tests

module StationsListTests =

    let private renderState (state: LoadingState<IEnumerable<Station>>) (resources: Map<string, string>) =
        let context = TestFixtures.createBunitContext ()
        let provider = ServiceCollection().BuildServiceProvider()
        let storeManager = new StoreManager(provider)
        let store = storeManager :> IShareStore
        store.Stations.Publish state
        let localizer = MockServices.createMockStringLocalizer resources
        let result =
            context.RenderNode(
                RadioBrowser.StationsList.stationsList(
                    StationBrowseStore(store),
                    PlayerStore(store),
                    localizer.Object
                )
            )
        context, provider, storeManager, result

    [<Fact>]
    let ``stationsList renders localized empty state`` () =
        let context, provider, storeManager, result =
            renderState
                (Loaded emptyStations)
                (Map.empty.Add("StationsNotFound", "No stations found"))

        use context = context
        use provider = provider
        use storeManager = storeManager
        use result = result

        Assert.Contains("No stations found", result.Markup)

    [<Fact>]
    let ``stationsList displays the error when loading failed without existing stations`` () =
        let context, provider, storeManager, result =
            renderState
                (Failed(emptyStations, "API unavailable"))
                (Map.empty.Add("Fail", "Request failed"))

        use context = context
        use provider = provider
        use storeManager = storeManager
        use result = result

        Assert.Contains("Request failed: API unavailable", result.Markup)
