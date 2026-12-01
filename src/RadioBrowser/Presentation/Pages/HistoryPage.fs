[<AutoOpen>]
module RadioBrowser.HistoryPage

open System
open System.Threading
open System.Globalization
open System.IO
open System.Linq
open System.Xml
open System.Xml.Linq
open System.Xml.Xsl
open Microsoft.FluentUI.AspNetCore.Components
open Fun.Blazor

let private gridHeader (icon: Icon) (title: string) =
    div {
        class' "data-grid-header-content"

        FluentIcon'' {
            Value icon
            class' "data-grid-header-icon"
        }

        span { title }
    }

let convertToXElement (record: HistoryRecord, settings: AppSettings) =
    XElement(
        "Record",
        [ XAttribute("StartTime", record.StartTime.ToString "o")
          XAttribute("Title", record.Title)
          XAttribute("Url", String.Format(settings.TrackSearchUrl, Uri.EscapeDataString record.Title))
          XAttribute("StationName", record.StationName) ]
    )

let transformXmlAsync (xmlContent: string) (xsltPath: string) (parameters: Map<string, string>) =
    async {
        try
            let xslt = new XslCompiledTransform()
            xslt.Load(xsltPath)

            let args = new XsltArgumentList()
            parameters |> Map.iter (fun k v -> args.AddParam(k, "", v))

            use xmlReader = XmlReader.Create(new StringReader(xmlContent))
            use outputWriter = new StringWriter()

            xslt.Transform(xmlReader, args, outputWriter)
            return Ok(outputWriter.ToString())
        with ex ->
            return Error ex.Message
    }

let openHistoryToAsync
    (
        history: HistoryRecord list,
        parameters: list<string * string>,
        los: ILinkOpeningService,
        settings: AppSettings,
        xsltPath: string,
        filePath: string
    )
    =
    async {
        try
            let historyXml =
                XElement(
                    "History",
                    [ XAttribute("Date", DateTime.Today.ToLongDateString()) ],
                    history
                    |> List.sortByDescending (fun r -> r.StartTime)
                    |> List.map (fun r -> convertToXElement (r, settings))
                )
                    .ToString()

            let! htmlOutputResult =
                transformXmlAsync historyXml xsltPath (Map.ofList parameters)

            match htmlOutputResult with
            | Error msg -> return Error msg
            | Ok htmlOutput ->
                use streamWriter = new StreamWriter(filePath)
                do! streamWriter.WriteAsync htmlOutput |> Async.AwaitTask
                los.OpenUrl filePath
                return Ok()
        with ex ->
            return Error ex.Message
    }

let openHistoryAsync
    (history: HistoryRecord list, parameters: list<string * string>, los: ILinkOpeningService, settings: AppSettings)
    =
    openHistoryToAsync (
        history,
        parameters,
        los,
        settings,
        Path.Combine(AppSettings.WwwRootFolderPath, "history.xslt"),
        Path.Combine(AppSettings.AppDataPath, "history.htm")
    )

let historyPage =
    html.inject
        (fun
            (browseStore: StationBrowseStore,
             shellStore: ShellStore,
             historyStore: HistoryStore,
             services: IServices,
             hook: IComponentHook) ->
        let lifetime = new CancellationTokenSource()
        hook.AddDispose lifetime

        adapt {
            shellStore.HeaderTitle.Publish services.Localizer["History"]
            shellStore.HeaderIcon.Publish(Icons.Regular.Size24.History())
            browseStore.SearchMode.Publish History
            let! history, setHistory = historyStore.History.WithSetter()
            let! _cultureName = shellStore.CultureName

            if history.Length = 0 then
                div {
                    style' "text-align:center;"
                    services.Localizer["NoHistory"]
                }
            else
                let items =
                    history.OrderByDescending(fun r -> r.StartTime).AsQueryable<HistoryRecord>()


                div {
                    class' "table-container"

                    table {
                        class' "data-table"

                        thead {
                            tr {
                                th {
                                    style' "width: 166px;"
                                    gridHeader (Icons.Regular.Size20.Clock()) (string (services.Localizer["Time"]))
                                }

                                th {
                                    style' "width: 200px;"

                                    gridHeader
                                        (Icons.Regular.Size20.Location())
                                        (string (services.Localizer["Station"]))
                                }

                                th {
                                    gridHeader
                                        (Icons.Regular.Size20.MusicNote1())
                                        (string (services.Localizer["Title"]))
                                }
                            }
                        }

                        tbody {
                            for item in items do
                                tr {
                                    td { item.StartTime.ToString("g", CultureInfo.GetCultureInfo _cultureName) }

                                    td {
                                        div {
                                            class' "data-table-cell-station-name"
                                            title' item.StationName

                                            item.StationName
                                        }
                                    }

                                    td {
                                        let searchtext = string (services.Localizer["SearchOnYouTube"])

                                        div {
                                            class' "link data-table-cell-track-title"

                                            title' $"{searchtext}: {item.Title}"

                                            onclick (fun _ ->
                                                services.LinkOpeningService.OpenUrl(
                                                    String.Format(
                                                        services.StationsService.Settings.TrackSearchUrl,
                                                        Uri.EscapeDataString item.Title
                                                    )
                                                ))

                                            item.Title
                                        }
                                    }
                                }
                        }
                    }
                }

                FluentButton'' {
                    Appearance ButtonAppearance.Transparent
                    style' "margin:10px;"
                    Title(string (services.Localizer["OpenHistoryInBrowser"]))

                    OnClick(fun _ ->
                        task {
                            let parameters =
                                [ "titleText", string (services.Localizer["History"])
                                  "startTimeText", string (services.Localizer["Time"])
                                  "trackNameText", string (services.Localizer["Title"])
                                  "stationText", string (services.Localizer["Station"]) ]

                            let! result =
                                openHistoryAsync (
                                    history,
                                    parameters,
                                    services.LinkOpeningService,
                                    services.StationsService.Settings
                                )
                                |> fun work ->
                                    Async.StartAsTask(work, cancellationToken = lifetime.Token)

                            match result with
                            | Error msg -> services.NotificationService.ShowErrorToastAsync msg |> ignore
                            | Ok() -> ()
                        })

                    services.Localizer["OpenHistoryInBrowser"]
                }
        })
