[<AutoOpen>]
module RadioBrowser.Interfaces

open System
open System.Collections.Generic
open System.Threading.Tasks
open System.Diagnostics
open System.Net
open Microsoft.FluentUI.AspNetCore.Components
open Microsoft.Extensions.Localization
open Microsoft.JSInterop
open RadioBrowser.PluginContract

type ILinkOpeningService =
    abstract member OpenUrl: url: string -> unit

type IProcessLauncher =
    abstract member Start : ProcessStartInfo -> unit

type IApiUrlProvider =
    abstract member GetUrl: unit -> string

type IApiHostResolver =
    abstract member GetHostAddresses: host: string -> IPAddress array
    abstract member Ping: address: IPAddress -> int64 option
    abstract member GetHostName: host: string -> string

type IFavoritesDataAccess =
    abstract member GetFavorites:
        name: string option * parameters: GetStationParameters -> Result<Station array, string>

    abstract member Exists: Guid -> bool
    abstract member Add: station: Station -> unit
    abstract member Update: stations: Station array -> Task<unit>
    abstract member Remove: Guid -> unit
    abstract member IsFavorites: Guid array -> Map<Guid, bool>
    abstract member FavoritesCount: unit -> int

type IHttpHandler =
    abstract member GetJsonStringAsync: url: string * parameters: list<string * string> -> Async<Result<string, string>>

type IStationsService =
    abstract member GetStationsByClicks: parameters: GetStationParameters -> Async<Result<Station array, string>>
    abstract member GetStationsByVotes: parameters: GetStationParameters -> Async<Result<Station array, string>>

    abstract member GetFavoriteStations:
        name: string option * parameters: GetStationParameters -> Async<Result<Station array, string>>

    abstract member GetStations: Guid array -> Async<Result<Station array, string>>
    abstract member ClickStation: Guid -> Async<Result<unit, string>>
    abstract member VoteStation: Guid -> Async<Result<unit, string>>

    abstract member SearchStations:
        searchParameters: SearchStationParameters * parameters: GetStationParameters ->
            Async<Result<Station array, string>>

    abstract member Settings: AppSettings

type IListsService =
    abstract member GetCountries: unit -> Async<Result<CountriesProvider.Country array, string>>
    abstract member GetLanguages: unit -> Async<Result<LanguagesProvider.Language array, string>>
    abstract member GetCountryCodes: unit -> Async<Result<NameAndCountProvider.NameAndCount array, string>>
    abstract member GetCodecs: unit -> Async<Result<NameAndCountProvider.NameAndCount array, string>>
    abstract member GetTags: unit -> Async<Result<NameAndCountProvider.NameAndCount array, string>>

type IMetadataService =
    abstract member GetTitleAsync: string -> Async<Result<string option, exn>>

type IHistoryDataAccess =
    abstract member GetHistory: unit -> Result<HistoryRecord list, string>
    abstract member Add: record: HistoryRecord -> unit

type SharedResources() = class end

type IServices =
    abstract member NotificationService: INotificationService
    abstract member StationsService: IStationsService
    abstract member FavoritesDataAccess: IFavoritesDataAccess
    abstract member HistoryDataAccess: IHistoryDataAccess
    abstract member LinkOpeningService: ILinkOpeningService
    abstract member Localizer: IStringLocalizer<SharedResources>
    abstract member MetadataService: IMetadataService
    abstract member JsRuntime: IJSRuntime
    abstract member DialogService: IDialogService

type IPluginService =
    abstract member GetPlugins: unit -> IReadOnlyList<ISongDownloaderPlugin>
    abstract member GetPluginByName: string -> ISongDownloaderPlugin option
