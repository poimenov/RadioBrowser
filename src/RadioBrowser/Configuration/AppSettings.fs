[<AutoOpen>]
module RadioBrowser.AppSettings

open System
open System.Globalization
open System.IO
open System.Text.Json
open System.Text.Json.Serialization
open System.Threading
open Microsoft.FluentUI.AspNetCore.Components

type public AppSettings() =
    static let mutable activeCulture = CultureInfo.GetCultureInfo("en-US")
    let mutable getTitleTimeout = 5000
    let saveSemaphore = new SemaphoreSlim(1, 1)

    static member ApplicationName = "RadioBrowser"
    static member FavIconFileName = "favicon.ico"
    static member LogoImageUrl = "images/logo.png"
    static member DataBaseFileName = $"{AppSettings.ApplicationName}.db"
    static member LogConfigFileName = "log4net.config"
    static member AppConfigFileName = "appsettings.json"
    static member WwwRootFolderName = "wwwroot"

    static member AppDataPath =
        Path.Combine(
            Environment.GetFolderPath Environment.SpecialFolder.LocalApplicationData,
            AppSettings.ApplicationName
        )

    static member DataBasePath =
        Path.Combine(AppSettings.AppDataPath, AppSettings.DataBaseFileName)

    static member ConnectionString = $"Filename={AppSettings.DataBasePath};Connection=shared"

    static member LogConfigPath =
        Path.Combine(AppContext.BaseDirectory, AppSettings.LogConfigFileName)

    static member WwwRootFolderPath =
        Path.Combine(AppContext.BaseDirectory, AppSettings.WwwRootFolderName)

    static member ActiveCulture = activeCulture

    static member SetActiveCulture(cultureName: string) =
        activeCulture <- CultureInfo.GetCultureInfo(cultureName)

    member val WindowWidth: int = 1024 with get, set
    member val WindowHeight: int = 768 with get, set
    member val CultureName: string = "en-US" with get, set
    member val LimitCount = 20 with get, set
    member val LimitTagsCount = 500 with get, set
    member val HideBroken = true with get, set
    //Possible values of the DefaultOrder: name, url, homepage, favicon, tags, country, state, language, votes, codec,
    //bitrate, lastcheckok, lastchecktime, clicktimestamp, clickcount, clicktrend, changetimestamp, random
    member val DefaultOrder = "votes" with get, set
    member val ReverseOrder = true with get, set
    member val SelectedDownloadPlugin = "Z3.FM" with get, set

    member this.GetTitleDelay
        with get () = getTitleTimeout
        and set value =
            if value > 5000 then
                getTitleTimeout <- value

    member val HistoryTruncateCount = 100 with get, set
    member val TrackSearchUrl = "https://www.youtube.com/results?search_query={0}" with get, set

    [<JsonIgnore>]
    member val CurrentRegion = RegionInfo.CurrentRegion with get

    // The prefer codec used for the audio stream, e.g., "mp3", "aac", etc. (https://fi1.api.radio-browser.info/json/codecs)
    member val Codec: string = null with get, set
    // The prefer language of the audio stream, e.g., "german,english", etc. (https://fi1.api.radio-browser.info/json/languages)
    member val Language: string = null with get, set

    member val DownloadsFolderPath: string =
        Path.Combine(Environment.GetFolderPath Environment.SpecialFolder.MyMusic, AppSettings.ApplicationName) with get, set

    member val SearchDownloadTimeout = 10.0 with get, set

    member this.ApplyCulture() =
        let culture = CultureInfo.GetCultureInfo(this.CultureName)
        AppSettings.SetActiveCulture this.CultureName
        CultureInfo.DefaultThreadCurrentCulture <- culture
        CultureInfo.DefaultThreadCurrentUICulture <- culture
        CultureInfo.CurrentCulture <- culture
        CultureInfo.CurrentUICulture <- culture

    member this.SaveAsync() =
        task {
            do! saveSemaphore.WaitAsync()

            try
                let filePath =
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, AppSettings.AppConfigFileName)

                let options = JsonSerializerOptions(WriteIndented = true)
                let jsonString = JsonSerializer.Serialize(this, options)
                do! File.WriteAllTextAsync(filePath, jsonString)
            finally
                saveSemaphore.Release() |> ignore
        }
