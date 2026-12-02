module Program

open System
open System.Globalization
open System.IO
open System.Net.Http
open Microsoft.Extensions.Configuration
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Localization
open Microsoft.Extensions.Logging
open Microsoft.Extensions.Options
open Microsoft.FluentUI.AspNetCore.Components
open Microsoft.JSInterop
open Fun.Blazor
open log4net.Config
open Photino.Blazor
open RadioBrowser
open RadioBrowser.Host

[<STAThread>]
[<EntryPoint>]
let main args =
    let DATA_DIRECTORY = "DATA_DIRECTORY"
    let builder = PhotinoBlazorAppBuilder.CreateDefault args
    builder.RootComponents.Add<AppComponent> "#app"

    let configuration =
        ConfigurationBuilder()
            .SetBasePath(AppDomain.CurrentDomain.BaseDirectory)
            .AddJsonFile(
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, AppSettings.AppConfigFileName),
                true,
                false
            )
            .Build()

    builder.Services.AddFunBlazorWasm() |> ignore

    builder.Services.AddFluentUIComponents(fun options -> options.Toast.Position <- ToastPosition.TopStart)
    |> ignore

    builder.Services.AddLogging(fun logging ->
        logging.ClearProviders().AddLog4Net().AddFilter("System.Net.Http.HttpClient", LogLevel.Warning)
        |> ignore)
    |> ignore

    builder.Services.AddLocalization(fun options -> options.ResourcesPath <- "Resources")
    |> ignore

    builder.Services.AddTransient<IStringLocalizer<SharedResources>>(fun serviceProvider ->
        let factory = serviceProvider.GetRequiredService<IStringLocalizerFactory>()
        let localizer = factory.Create(typeof<SharedResources>)

        CultureAwareStringLocalizer<SharedResources>(localizer, fun () -> AppSettings.ActiveCulture)
        :> IStringLocalizer<SharedResources>)
    |> ignore

    builder.Services.AddSingleton<IConfiguration> configuration |> ignore
    builder.Services.Configure<AppSettings> configuration |> ignore

    builder.Services.AddSingleton<IProcessLauncher, ProcessLauncherService>()
    |> ignore

    builder.Services.AddSingleton<ILinkOpeningService, LinkOpeningService>()
    |> ignore

    builder.Services.AddSingleton<IApiHostResolver, SystemApiHostResolver>()
    |> ignore
    builder.Services.AddScoped<IApiUrlProvider, ApiUrlProvider>() |> ignore
    builder.Services.AddScoped<IHttpHandler, HttpHandler>() |> ignore
    builder.Services.AddScoped<IStationsService, StationsService>() |> ignore
    builder.Services.AddScoped<IListsService, ListsService>() |> ignore
    builder.Services.AddScoped<IServices>(fun serviceProvider ->
        Services(
            serviceProvider.GetRequiredService<INotificationService>(),
            serviceProvider.GetRequiredService<IStationsService>(),
            serviceProvider.GetRequiredService<IFavoritesDataAccess>(),
            serviceProvider.GetRequiredService<ILinkOpeningService>(),
            serviceProvider.GetRequiredService<IStringLocalizer<SharedResources>>(),
            serviceProvider.GetRequiredService<IMetadataService>(),
            serviceProvider.GetRequiredService<IJSRuntime>(),
            serviceProvider.GetRequiredService<IHistoryDataAccess>(),
            serviceProvider.GetRequiredService<IDialogService>()
        ) :> IServices)
    |> ignore

    builder.Services.AddScoped<StationBrowseStore>(fun serviceProvider ->
        StationBrowseStore(serviceProvider.GetRequiredService<IShareStore>())) |> ignore

    builder.Services.AddScoped<PlayerStore>(fun serviceProvider ->
        PlayerStore(serviceProvider.GetRequiredService<IShareStore>())) |> ignore

    builder.Services.AddScoped<ShellStore>(fun serviceProvider ->
        ShellStore(serviceProvider.GetRequiredService<IShareStore>())) |> ignore

    builder.Services.AddScoped<HistoryStore>(fun serviceProvider ->
        HistoryStore(serviceProvider.GetRequiredService<IShareStore>())) |> ignore

    builder.Services.AddScoped<StationListLoader>() |> ignore
    builder.Services.AddScoped<BrowsePageStore>() |> ignore
    builder.Services.AddScoped<AppComponentStore>() |> ignore
    builder.Services.AddScoped<StationListComponentStore>() |> ignore
    builder.Services.AddScoped<ApplicationInitializer>() |> ignore
    builder.Services.AddScoped<PlaybackMetadataTracker>() |> ignore

    builder.Services.AddHttpClient(
        radioBrowserHttpClientName,
        fun client -> client.DefaultRequestHeaders.UserAgent.ParseAdd radioBrowserHttpClientName
    )
    |> ignore

    builder.Services.AddScoped<IMetadataService, MetadataService>() |> ignore

    builder.Services.AddScoped<IFavoritesDataAccess, FavoritesDataAccess>()
    |> ignore

    builder.Services.AddScoped<IHistoryDataAccess, HistoryDataAccess>() |> ignore
    builder.Services.AddSingleton<IPluginService, PluginService>() |> ignore

    // builder.Services.AddSingleton<IPluginService, PluginService>(fun sp ->
    //     let factory = sp.GetRequiredService<IHttpClientFactory>()
    //     PluginService(factory) :> IPluginService
    // ) |> ignore

    // builder.Services.AddSingleton<ISongDownloaderPlugin>(fun sp ->
    //     let pluginService = sp.GetRequiredService<IPluginService>()
    //     pluginService.GetPluginByName("YouTube Music")) |> ignore

    let application = builder.Build()
    AppDomain.CurrentDomain.SetData("DataDirectory", AppSettings.AppDataPath)
    Environment.SetEnvironmentVariable(DATA_DIRECTORY, AppSettings.AppDataPath)
    let logger = application.Services.GetRequiredService<ILogger<_>>()
    logger.LogInformation "Starting application"

    match FileInfo AppSettings.LogConfigPath with
    | file when file.Exists -> XmlConfigurator.Configure file |> ignore
    | _ -> logger.LogWarning "Config file not found"

    let settings = application.Services.GetRequiredService<IOptions<AppSettings>>()
    settings.Value.ApplyCulture()
    let windowSettingsPersistence =
        WindowSettingsPersistence(
            settings.Value,
            application.Services.GetRequiredService<ILogger<WindowSettingsPersistence>>()
        )

    // customize window
    application.MainWindow
        .RegisterSizeChangedHandler(
            EventHandler<Drawing.Size>(fun _ args ->
                windowSettingsPersistence.OnSizeChanged(args.Width, args.Height))
        )
        .SetSize(settings.Value.WindowWidth, settings.Value.WindowHeight)
        .SetIconFile(Path.Combine(AppSettings.WwwRootFolderName, AppSettings.FavIconFileName))
        .SetTitle
        AppSettings.ApplicationName
    |> ignore

    AppDomain.CurrentDomain.UnhandledException.Add(fun e ->
        match e.ExceptionObject with
        | :? Exception as ex ->
            application.Services.GetRequiredService<ILogger<_>>().LogError(ex, ex.Message)
            application.MainWindow.ShowMessage(ex.Message, "Error") |> ignore
        | _ ->
            application.Services
                .GetRequiredService<ILogger<_>>()
                .LogError("Non-exception thrown: {0}", e.ExceptionObject))

    application.Run()
    windowSettingsPersistence.Flush()
    0
