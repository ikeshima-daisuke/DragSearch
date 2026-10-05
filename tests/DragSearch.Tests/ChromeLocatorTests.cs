using DragSearch.Services;

namespace DragSearch.Tests;

public class ChromeLocatorTests
{
    private sealed class FakeAppPaths : IAppPathsReader
    {
        public string? Machine { get; init; }
        public string? User { get; init; }

        public string? ReadChromeDefault(AppPathsHive hive) =>
            hive == AppPathsHive.LocalMachine ? Machine : User;
    }

    [Fact]
    public void MachineWide_IsPreferred()
    {
        var locator = new ChromeLocator(
            new FakeAppPaths { Machine = @"C:\Program Files\Google\Chrome\Application\chrome.exe", User = @"C:\Users\x\chrome.exe" },
            fileExists: _ => true);

        Assert.Equal(@"C:\Program Files\Google\Chrome\Application\chrome.exe", locator.Find());
    }

    [Fact]
    public void FallsBackToUserInstall_WhenMachineEntryMissing()
    {
        var locator = new ChromeLocator(
            new FakeAppPaths { Machine = null, User = @"C:\Users\x\AppData\Local\Google\Chrome\Application\chrome.exe" },
            fileExists: _ => true);

        Assert.Equal(@"C:\Users\x\AppData\Local\Google\Chrome\Application\chrome.exe", locator.Find());
    }

    [Fact]
    public void QuotedValue_IsUnquoted()
    {
        var locator = new ChromeLocator(
            new FakeAppPaths { Machine = "\"C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe\"" },
            fileExists: _ => true);

        Assert.Equal(@"C:\Program Files\Google\Chrome\Application\chrome.exe", locator.Find());
    }

    [Fact]
    public void StaleEntry_WhoseFileIsGone_IsSkipped()
    {
        var locator = new ChromeLocator(
            new FakeAppPaths { Machine = @"C:\gone\chrome.exe", User = @"C:\here\chrome.exe" },
            fileExists: p => p == @"C:\here\chrome.exe");

        Assert.Equal(@"C:\here\chrome.exe", locator.Find());
    }

    [Fact]
    public void NothingRegistered_ReturnsNull()
    {
        var locator = new ChromeLocator(new FakeAppPaths(), fileExists: _ => true);

        Assert.Null(locator.Find());
    }
}
