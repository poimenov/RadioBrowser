namespace RadioBrowser.Tests.Unit

open System
open System.IO
open System.Xml.Linq
open Xunit
open FsUnit.Xunit
open RadioBrowser
open RadioBrowser.HistoryPage
open RadioBrowser.Interfaces

module HistoryPageTests =

    [<Fact>]
    let ``convertToXElement preserves history fields and escapes search title in URL`` () =
        let settings = AppSettings()
        settings.TrackSearchUrl <- "https://example.test/search?q={0}"
        let record =
            { StartTime = DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc)
              Title = "Artist & Track"
              StationName = "Radio <One>" }

        let element = convertToXElement(record, settings)

        element.Name.LocalName |> should equal "Record"
        element.Attribute(XName.Get "StartTime").Value |> should equal (record.StartTime.ToString("o"))
        element.Attribute(XName.Get "Title").Value |> should equal "Artist & Track"
        element.Attribute(XName.Get "StationName").Value |> should equal "Radio <One>"
        element.Attribute(XName.Get "Url").Value
        |> should equal "https://example.test/search?q=Artist%20%26%20Track"

        let roundTripped = XElement.Parse(element.ToString())
        roundTripped.Attribute(XName.Get "StationName").Value |> should equal "Radio <One>"

    [<Fact>]
    let ``transformXmlAsync applies stylesheet and parameters`` () =
        let xsltPath = Path.GetTempFileName()

        try
            File.WriteAllText(
                xsltPath,
                """<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:param name="heading"/>
  <xsl:template match="/"><result><xsl:value-of select="$heading"/>:<xsl:value-of select="root/value"/></result></xsl:template>
</xsl:stylesheet>"""
            )

            let result =
                transformXmlAsync
                    "<root><value>content</value></root>"
                    xsltPath
                    (Map.empty.Add("heading", "History"))
                |> Async.RunSynchronously

            match result with
            | Error message -> failwith message
            | Ok output -> Assert.Contains("<result>History:content</result>", output)
        finally
            File.Delete xsltPath

    [<Fact>]
    let ``transformXmlAsync reports an invalid stylesheet path`` () =
        let result =
            transformXmlAsync "<root />" (Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xslt")) Map.empty
            |> Async.RunSynchronously

        match result with
        | Ok _ -> failwith "Expected stylesheet loading to fail"
        | Error message -> message |> should not' (be EmptyString)

    [<Fact>]
    let ``openHistoryToAsync writes the transformed file and opens it`` () =
        let directory = Path.Combine(Path.GetTempPath(), "RadioBrowser.Tests", Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory directory |> ignore
        let stylesheetPath = Path.Combine(directory, "history.xslt")
        let outputPath = Path.Combine(directory, "history.html")

        try
            File.WriteAllText(
                stylesheetPath,
                """<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:param name="titleText"/>
  <xsl:template match="/"><html><body><h1><xsl:value-of select="$titleText"/></h1><xsl:for-each select="History/Record"><p><xsl:value-of select="@Title"/></p></xsl:for-each></body></html></xsl:template>
</xsl:stylesheet>"""
            )

            let mutable openedPath = None
            let linkService =
                { new ILinkOpeningService with
                    member _.OpenUrl path = openedPath <- Some path }

            let record =
                { StartTime = DateTime(2025, 5, 6, 7, 8, 9)
                  Title = "Artist & Track"
                  StationName = "Radio" }

            let result =
                openHistoryToAsync(
                    [ record ],
                    List.singleton ("titleText", "Listening history"),
                    linkService,
                    AppSettings(),
                    stylesheetPath,
                    outputPath
                )
                |> Async.RunSynchronously

            match result with
            | Error message -> failwith message
            | Ok() -> ()

            Assert.True(File.Exists outputPath)
            let output = File.ReadAllText outputPath
            Assert.Contains("Listening history", output)
            Assert.Contains("Artist &amp; Track", output)
            openedPath |> should equal (Some outputPath)
        finally
            Directory.Delete(directory, true)

    [<Fact>]
    let ``openHistoryToAsync does not open a file when transformation fails`` () =
        let directory = Path.Combine(Path.GetTempPath(), "RadioBrowser.Tests", Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory directory |> ignore
        let outputPath = Path.Combine(directory, "history.html")
        let mutable opened = false
        let linkService =
            { new ILinkOpeningService with
                member _.OpenUrl _ = opened <- true }

        try
            let result =
                openHistoryToAsync([], [], linkService, AppSettings(), Path.Combine(directory, "missing.xslt"), outputPath)
                |> Async.RunSynchronously

            match result with
            | Ok() -> failwith "Expected stylesheet loading to fail"
            | Error message -> message |> should not' (be EmptyString)

            Assert.False opened
            Assert.False(File.Exists outputPath)
        finally
            Directory.Delete(directory, true)
