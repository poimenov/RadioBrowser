namespace RadioBrowser.Tests.Unit.Services

open System
open System.IO
open System.Net.Http
open Microsoft.Extensions.DependencyInjection
open Xunit
open FsUnit.Xunit
open RadioBrowser.Interfaces
open RadioBrowser.PluginContract
open RadioBrowser.PluginService
open RadioBrowser.Z3FmPlugin

module PluginServiceTests =

    let private withTemporaryDirectory action =
        let directory = Path.Combine(Path.GetTempPath(), "RadioBrowser.Tests", Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory directory |> ignore

        try
            action directory
        finally
            Directory.Delete(directory, true)

    let private createHttpClientFactory () =
        { new IHttpClientFactory with
            member _.CreateClient(_) = new HttpClient() }

    [<Fact>]
    let ``PluginService discovers plugins from the configured directory and injects HttpClientFactory`` () =
        withTemporaryDirectory (fun directory ->
            let pluginAssembly = typeof<SongDownloaderPlugin>.Assembly.Location
            File.Copy(pluginAssembly, Path.Combine(directory, Path.GetFileName pluginAssembly))
            let httpClientFactory = createHttpClientFactory ()

            let service =
                PluginService(httpClientFactory, directory)
                :> IPluginService

            let plugins = service.GetPlugins()
            Assert.Single(plugins) |> ignore
            Assert.Equal("Z3.FM", plugins.[0].PluginName)

            match plugins.[0] with
            | :? SongDownloaderPlugin as plugin ->
                Assert.Same(httpClientFactory, plugin.HttpClientFactory)
            | plugin -> failwithf "Unexpected plugin type: %s" (plugin.GetType().FullName))

    [<Fact>]
    let ``PluginService returns no plugin for an unknown name`` () =
        withTemporaryDirectory (fun directory ->
            let pluginAssembly = typeof<SongDownloaderPlugin>.Assembly.Location
            File.Copy(pluginAssembly, Path.Combine(directory, Path.GetFileName pluginAssembly))

            let service =
                PluginService(createHttpClientFactory (), directory)
                :> IPluginService

            service.GetPluginByName("missing") |> should equal None

            match service.GetPluginByName("Z3.FM") with
            | Some plugin -> plugin.PluginName |> should equal "Z3.FM"
            | None -> failwith "Expected the discovered plugin")

    [<Fact>]
    let ``PluginService creates a missing plugin directory and exposes an empty list`` () =
        let directory = Path.Combine(Path.GetTempPath(), "RadioBrowser.Tests", Guid.NewGuid().ToString("N"))

        try
            let service =
                PluginService(createHttpClientFactory (), directory)
                :> IPluginService

            Directory.Exists directory |> should be True
            service.GetPlugins().Count |> should equal 0
        finally
            if Directory.Exists directory then
                Directory.Delete(directory, true)

    [<Fact>]
    let ``PluginService resolves through dependency injection`` () =
        let services = ServiceCollection()
        services.AddSingleton<IHttpClientFactory>(createHttpClientFactory ()) |> ignore
        services.AddSingleton<IPluginService, PluginService>() |> ignore

        let pluginDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Plugins")
        let directoryExisted = Directory.Exists pluginDirectory

        try
            use provider = services.BuildServiceProvider()
            let pluginService = provider.GetRequiredService<IPluginService>()
            pluginService.GetPlugins().Count |> should be (equal 0)
            Directory.Exists pluginDirectory |> should be True
        finally
            if not directoryExisted && Directory.Exists pluginDirectory then
                Directory.Delete(pluginDirectory)
