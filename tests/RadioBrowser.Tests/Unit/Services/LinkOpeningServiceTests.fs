namespace RadioBrowser.Tests.Unit.Services

open Xunit
open Moq
open System
open Microsoft.Extensions.Logging
open RadioBrowser
open RadioBrowser.LinkOpeningService
open RadioBrowser.Tests

module LinkOpeningServiceTests =

    let private assertWarningLogged (logger: Mock<ILogger<LinkOpeningService>>) =
        let warningLogged =
            logger.Invocations
            |> Seq.exists (fun invocation ->
                invocation.Method.Name = "Log"
                && unbox<LogLevel> invocation.Arguments.[0] = LogLevel.Warning)

        Assert.True warningLogged

    [<Fact>]
    let ``LinkOpeningService should implement ILinkOpeningService`` () =
        let mockLogger = TestFixtures.createMockLogger<LinkOpeningService> ()
        let mockProcessLauncher = MockServices.createMockProcessLauncher ()
        let service = new LinkOpeningService(mockLogger, mockProcessLauncher.Object)

        service
        |> Assert.IsAssignableFrom<RadioBrowser.Interfaces.ILinkOpeningService>
        |> ignore

    [<Theory>]
    [<InlineData("javascript:alert(1)")>]
    [<InlineData("file:///etc/passwd")>]
    [<InlineData("ftp://example.com/file")>]
    let ``LinkOpeningService should reject unsupported URL schemes`` (url: string) =
        let mockLogger = TestFixtures.createMockLoggerWithVerify<LinkOpeningService> ()
        let mockProcessLauncher = MockServices.createMockProcessLauncher ()

        let service: RadioBrowser.Interfaces.ILinkOpeningService =
            new LinkOpeningService(mockLogger.Object, mockProcessLauncher.Object)

        service.OpenUrl url
        assertWarningLogged mockLogger

    [<Theory>]
    [<InlineData("not a url")>]
    [<InlineData(" https://example.com")>]
    [<InlineData("https://user:password@example.com")>]
    let ``LinkOpeningService should reject malformed or deceptive URLs`` (url: string) =
        let mockLogger = TestFixtures.createMockLoggerWithVerify<LinkOpeningService> ()
        let mockProcessLauncher = MockServices.createMockProcessLauncher ()

        let service: RadioBrowser.Interfaces.ILinkOpeningService =
            new LinkOpeningService(mockLogger.Object, mockProcessLauncher.Object)

        service.OpenUrl url
        assertWarningLogged mockLogger

    [<Theory>]
    [<InlineData("https://www.youtube.com/results?search_query=%D0%92%D0%BB%D0%B0%D0%B4%D0%B8%D0%BC%D0%B8%D1%80")>]
    [<InlineData("https://www.youtube.com/results?search_query=test%20%26%20space")>]
    let ``LinkOpeningService should accept valid encoded URLs`` (url: string) =
        let mockLogger = TestFixtures.createMockLoggerWithVerify<LinkOpeningService> ()
        let mockProcessLauncher = MockServices.createMockProcessLauncher ()

        let service: RadioBrowser.Interfaces.ILinkOpeningService =
            new LinkOpeningService(mockLogger.Object, mockProcessLauncher.Object)

        service.OpenUrl url

        let warningLogged =
            mockLogger.Invocations
            |> Seq.exists (fun invocation ->
                invocation.Method.Name = "Log"
                && unbox<LogLevel> invocation.Arguments.[0] = LogLevel.Warning)

        Assert.False warningLogged

    [<Fact>]
    let ``LinkOpeningService launches a valid HTTPS URL with shell execution`` () =
        let url = "https://example.com/stations?q=rock%20pop"
        let logger = TestFixtures.createMockLoggerWithVerify<LinkOpeningService> ()
        let launcher = MockServices.createMockProcessLauncher ()
        let service = LinkOpeningService(logger.Object, launcher.Object) :> RadioBrowser.Interfaces.ILinkOpeningService

        service.OpenUrl url

        let starts = launcher.Invocations |> Seq.filter (fun invocation -> invocation.Method.Name = "Start") |> Seq.toArray
        let startInfo = starts.[0].Arguments.[0] :?> System.Diagnostics.ProcessStartInfo
        Assert.Single starts |> ignore
        Assert.Equal(url, startInfo.FileName)
        Assert.True startInfo.UseShellExecute

    [<Fact>]
    let ``LinkOpeningService does not launch rejected URLs`` () =
        let logger = TestFixtures.createMockLoggerWithVerify<LinkOpeningService> ()
        let launcher = MockServices.createMockProcessLauncher ()
        let service = LinkOpeningService(logger.Object, launcher.Object) :> RadioBrowser.Interfaces.ILinkOpeningService

        service.OpenUrl "javascript:alert(1)"

        launcher.Invocations
        |> Seq.exists (fun invocation -> invocation.Method.Name = "Start")
        |> Assert.False

    [<Fact>]
    let ``LinkOpeningService logs launch failures without propagating them`` () =
        let logger = TestFixtures.createMockLoggerWithVerify<LinkOpeningService> ()
        let launcher = Mock<RadioBrowser.Interfaces.IProcessLauncher>()
        launcher
            .Setup(fun p -> p.Start(It.IsAny<System.Diagnostics.ProcessStartInfo>()))
            .Throws(InvalidOperationException("launch failed"))
        |> ignore

        let service = LinkOpeningService(logger.Object, launcher.Object) :> RadioBrowser.Interfaces.ILinkOpeningService

        service.OpenUrl "https://example.com"

        let errorLogged =
            logger.Invocations
            |> Seq.exists (fun invocation ->
                invocation.Method.Name = "Log"
                && unbox<LogLevel> invocation.Arguments.[0] = LogLevel.Error)

        Assert.True errorLogged

    [<Fact>]
    let ``LinkOpeningService should accept valid local path`` () =
        let path =
            if OperatingSystem.IsWindows() then
                @"C:\Users\user\AppData\Local\RadioBrowser\history.htm"
            else
                "/home/user/.local/share/RadioBrowser/history.htm"

        let mockLogger = TestFixtures.createMockLoggerWithVerify<LinkOpeningService> ()
        let mockProcessLauncher = MockServices.createMockProcessLauncher ()

        let service: RadioBrowser.Interfaces.ILinkOpeningService =
            new LinkOpeningService(mockLogger.Object, mockProcessLauncher.Object)

        service.OpenUrl path

        let warningLogged =
            mockLogger.Invocations
            |> Seq.exists (fun invocation ->
                invocation.Method.Name = "Log"
                && unbox<LogLevel> invocation.Arguments.[0] = LogLevel.Warning)

        Assert.False warningLogged
