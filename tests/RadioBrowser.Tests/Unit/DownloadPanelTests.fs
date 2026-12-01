namespace RadioBrowser.Tests.Unit

open System
open System.Collections.Generic
open System.Threading
open System.Threading.Tasks
open Bunit
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Localization
open Microsoft.Extensions.Logging
open Microsoft.Extensions.Options
open Microsoft.FluentUI.AspNetCore.Components
open Xunit
open Bunit.JSInterop
open Fun.Blazor
open RadioBrowser
open RadioBrowser.Interfaces
open RadioBrowser.PluginContract
open RadioBrowser.Tests

module DownloadPanelTests =

    let private waitForAssertion
        (panel: IRenderedComponent<FluentDialogProvider>)
        (assertion: unit -> unit)
        =
        Bunit.RenderedComponentWaitForHelperExtensions.WaitForAssertion<FluentDialogProvider>(
            panel,
            Action(assertion),
            Nullable(TimeSpan.FromSeconds 5.0)
        )

    [<Fact>]
    let ``download panel searches and downloads a selected track through its plugin`` () =
        use context = TestFixtures.createBunitContext ()
        let store = TestFixtures.addShareStore context
        let settings = AppSettings()
        settings.DownloadsFolderPath <- "/downloads"
        let localizer =
            MockServices.createMockStringLocalizer
                (Map.ofList
                    [ "SearchPlaceholder", "Search tracks"
                      "Search", "Search"
                      "NoResultsFound", "No tracks found"
                      "Artist", "Artist"
                      "Title", "Title"
                      "Duration", "Duration"
                      "Download", "Download"
                      "Cancel", "Cancel"
                      "DownloadSuccessMessage", "Downloaded {0} to {1}" ])

        context.Services.AddSingleton<IStringLocalizer<SharedResources>>(localizer.Object) |> ignore
        context.Services.AddSingleton<IOptions<AppSettings>>(Options.Create settings) |> ignore
        context.Services.AddSingleton<ILogger<RadioBrowser.DownloadPanel.DownloadPanel>>(
            TestFixtures.createMockLogger<RadioBrowser.DownloadPanel.DownloadPanel> ()
        )
        |> ignore
        context.JSInterop.Mode <- JSRuntimeMode.Loose

        let track = Track("track-1", "Test Song", "Test Artist", "test-song.mp3", TimeSpan.FromMinutes 2.0)
        let mutable searchCall: (string * int) option = None
        let mutable downloadCall: (Track * string) option = None
        let searchResult = OperationResult<IEnumerable<Track>>()
        searchResult.Success <- true
        searchResult.Result <- [| track |] :> IEnumerable<Track>
        let downloadResult = OperationResult()
        downloadResult.Success <- true

        let downloader =
            { new ISongDownloaderPlugin with
                member _.PluginName = "Test plugin"
                member _.Search(keyword, _, limit) =
                    searchCall <- Some(keyword, limit)
                    Task.FromResult searchResult
                member _.Download(selectedTrack, destinationPath, _) =
                    downloadCall <- Some(selectedTrack, destinationPath)
                    Task.FromResult downloadResult }

        use dialogProvider = context.Render<FluentDialogProvider>()
        let dialogOptions = DialogOptions()
        dialogOptions.Data <- DialogData<DownloadPanelData>(DownloadPanelData(downloader, "artist query"))
        let dialogService = context.Services.GetRequiredService<IDialogService>()
        let dialogTask = dialogService.ShowDialogAsync<RadioBrowser.DownloadPanel.DownloadPanel>(dialogOptions)

        waitForAssertion dialogProvider (fun () ->
            Assert.Contains("Test Song", dialogProvider.Markup)
            Assert.Equal(Some("artist query", 50), searchCall))

        let resultRows =
            Bunit.RenderedComponentExtensions.FindAll<FluentDialogProvider>(
                dialogProvider,
                "tbody tr.fluent-data-grid-row"
            )

        let findDownloadButton () =
            Bunit.RenderedComponentExtensions.FindAll<FluentDialogProvider>(dialogProvider, "fluent-button")
            |> Seq.find (fun button -> button.TextContent.Contains("Download", StringComparison.Ordinal))

        Assert.True(findDownloadButton().HasAttribute("disabled"))
        Assert.Single resultRows |> ignore
        resultRows.[0].Click()
        Assert.False(findDownloadButton().HasAttribute("disabled"))
        let downloadButton = findDownloadButton ()
        downloadButton.Click()

        waitForAssertion dialogProvider (fun () ->
            match downloadCall with
            | Some(selectedTrack, destinationPath) ->
                Assert.Same(track, selectedTrack)
                Assert.Equal("/downloads", destinationPath)
            | None -> Assert.Fail("Expected the downloader plugin to receive the selected track"))

        let cancelButton =
            Bunit.RenderedComponentExtensions.FindAll<FluentDialogProvider>(dialogProvider, "fluent-button")
            |> Seq.find (fun button -> button.TextContent.Contains("Cancel", StringComparison.Ordinal))

        cancelButton.Click()
        dialogTask.GetAwaiter().GetResult() |> ignore
