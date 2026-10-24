using DragSearch.Services;

namespace DragSearch.Tests;

public class SearchTargetResolverTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \r\n\t ")]
    public void BlankInput_ReturnsNull(string? input)
    {
        Assert.Null(SearchTargetResolver.Resolve(input));
    }

    [Fact]
    public void PlainText_BecomesGoogleSearchUrl()
    {
        var uri = SearchTargetResolver.Resolve("hello world");

        Assert.Equal("https://www.google.com/search?q=hello%20world", uri!.AbsoluteUri);
    }

    [Fact]
    public void Japanese_IsPercentEncodedAsUtf8()
    {
        var uri = SearchTargetResolver.Resolve("虫眼鏡");

        Assert.Equal("https://www.google.com/search?q=%E8%99%AB%E7%9C%BC%E9%8F%A1", uri!.AbsoluteUri);
    }

    [Fact]
    public void SurroundingWhitespace_IsTrimmed_AndInnerNewlinesCollapse()
    {
        var uri = SearchTargetResolver.Resolve("  foo\r\n  bar\tbaz  ");

        Assert.Equal("https://www.google.com/search?q=foo%20bar%20baz", uri!.AbsoluteUri);
    }

    [Fact]
    public void ReservedCharacters_AreEscaped_SoTheyCannotLeakOutOfTheQuery()
    {
        var uri = SearchTargetResolver.Resolve("--incognito &x=1 #frag");

        Assert.Equal("https://www.google.com/search?q=--incognito%20%26x%3D1%20%23frag", uri!.AbsoluteUri);
        Assert.Equal("", uri.Fragment);
    }

    [Fact]
    public void LongText_IsTruncatedToMaxQueryLength()
    {
        var input = new string('a', SearchTargetResolver.MaxQueryLength + 100);

        var uri = SearchTargetResolver.Resolve(input);

        Assert.Equal(
            "https://www.google.com/search?q=" + new string('a', SearchTargetResolver.MaxQueryLength),
            uri!.AbsoluteUri);
    }

    [Theory]
    [InlineData("https://example.com/path?a=1", "https://example.com/path?a=1")]
    [InlineData("  http://example.com  ", "http://example.com/")]
    public void AbsoluteHttpUrl_IsOpenedDirectly(string input, string expected)
    {
        var uri = SearchTargetResolver.Resolve(input);

        Assert.Equal(expected, uri!.AbsoluteUri);
    }

    [Theory]
    [InlineData("example.com")]
    [InlineData("https://example.com and more")]
    [InlineData("ftp://example.com/file")]
    [InlineData("file:///C:/secret.txt")]
    [InlineData("javascript:alert(1)")]
    public void NonHttpOrMultiWord_IsSearchedNotOpened(string input)
    {
        var uri = SearchTargetResolver.Resolve(input);

        Assert.StartsWith("https://www.google.com/search?q=", uri!.AbsoluteUri);
    }
}

public class SearchTargetResolverYouTubeTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("   \r\n\t ")]
    public void BlankInput_ReturnsNull(string? input)
    {
        Assert.Null(SearchTargetResolver.ResolveYouTube(input));
    }

    [Fact]
    public void PlainText_BecomesYouTubeSearchUrl()
    {
        var uri = SearchTargetResolver.ResolveYouTube("  foo\r\n bar  ");

        Assert.Equal("https://www.youtube.com/results?search_query=foo%20bar", uri!.AbsoluteUri);
    }

    [Fact]
    public void Japanese_IsPercentEncodedAsUtf8()
    {
        var uri = SearchTargetResolver.ResolveYouTube("虫眼鏡");

        Assert.Equal("https://www.youtube.com/results?search_query=%E8%99%AB%E7%9C%BC%E9%8F%A1", uri!.AbsoluteUri);
    }

    [Fact]
    public void UrlText_IsSearchedNotOpened()
    {
        var uri = SearchTargetResolver.ResolveYouTube("https://example.com/a");

        Assert.StartsWith("https://www.youtube.com/results?search_query=", uri!.AbsoluteUri);
    }

    [Fact]
    public void LongText_IsTruncatedToMaxQueryLength()
    {
        var uri = SearchTargetResolver.ResolveYouTube(new string('a', SearchTargetResolver.MaxQueryLength + 50));

        Assert.Equal(
            "https://www.youtube.com/results?search_query=" + new string('a', SearchTargetResolver.MaxQueryLength),
            uri!.AbsoluteUri);
    }
}
