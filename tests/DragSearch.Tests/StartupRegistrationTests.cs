using DragSearch.Services;

namespace DragSearch.Tests;

public class StartupRegistrationTests
{
    private sealed class FakeRunKey : IRunKey
    {
        public string? Value { get; set; }
        public string? Read() => Value;
        public void Write(string value) => Value = value;
        public void Remove() => Value = null;
    }

    private const string Exe = @"C:\Apps\DragSearch\DragSearch.exe";

    [Fact]
    public void NotRegistered_IsDisabled()
    {
        var reg = new StartupRegistration(new FakeRunKey(), Exe);

        Assert.False(reg.IsEnabled);
    }

    [Fact]
    public void Enable_WritesQuotedExePath()
    {
        var key = new FakeRunKey();
        var reg = new StartupRegistration(key, Exe);

        reg.Enable();

        Assert.Equal("\"" + Exe + "\"", key.Value);
        Assert.True(reg.IsEnabled);
    }

    [Fact]
    public void Disable_RemovesValue()
    {
        var key = new FakeRunKey { Value = "\"" + Exe + "\"" };
        var reg = new StartupRegistration(key, Exe);

        reg.Disable();

        Assert.Null(key.Value);
        Assert.False(reg.IsEnabled);
    }

    [Fact]
    public void Enable_WithEmptyExePath_ThrowsAndWritesNothing()
    {
        var key = new FakeRunKey();
        var reg = new StartupRegistration(key, "");

        Assert.Throws<InvalidOperationException>(reg.Enable);
        Assert.Null(key.Value);
        Assert.False(reg.IsEnabled);
    }

    [Fact]
    public void RegisteredToOtherPath_StillCountsAsEnabled()
    {
        // 配布版を別フォルダへ移した後でも「有効」と表示し、切替で現在のパスに直せるようにする
        var key = new FakeRunKey { Value = "\"C:\\Old\\DragSearch.exe\"" };
        var reg = new StartupRegistration(key, Exe);

        Assert.True(reg.IsEnabled);
    }
}
