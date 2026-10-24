using System.Text.RegularExpressions;

namespace DragSearch.Services;

/// <summary>選択文字から開く URL を決める。http(s) の URL ならそのまま、それ以外は Google 検索。</summary>
internal static partial class SearchTargetResolver
{
    /// <summary>検索語の上限文字数。Google 側の公式な上限は見つからなかったため実装者の裁量</summary>
    public const int MaxQueryLength = 500;

    private const string SearchPrefix = "https://www.google.com/search?q=";
    private const string YouTubeSearchPrefix = "https://www.youtube.com/results?search_query=";

    /// <summary>空白だけなら null。</summary>
    public static Uri? Resolve(string? selectedText)
    {
        if (string.IsNullOrWhiteSpace(selectedText))
        {
            return null;
        }

        string trimmed = selectedText.Trim();
        if (!WhitespaceRun().IsMatch(trimmed)
            && Uri.TryCreate(trimmed, UriKind.Absolute, out var direct)
            && (direct.Scheme == Uri.UriSchemeHttp || direct.Scheme == Uri.UriSchemeHttps))
        {
            return direct;
        }

        return BuildSearchUri(SearchPrefix, trimmed);
    }

    /// <summary>選択文字を YouTube で検索する URL にする。URL でも開かずに検索語として扱う。空白だけなら null。</summary>
    public static Uri? ResolveYouTube(string? selectedText)
    {
        if (string.IsNullOrWhiteSpace(selectedText))
        {
            return null;
        }
        return BuildSearchUri(YouTubeSearchPrefix, selectedText.Trim());
    }

    private static Uri BuildSearchUri(string prefix, string trimmed)
    {
        string query = WhitespaceRun().Replace(trimmed, " ");
        if (query.Length > MaxQueryLength)
        {
            // サロゲートペアの途中で切らない
            int cut = char.IsHighSurrogate(query[MaxQueryLength - 1]) ? MaxQueryLength - 1 : MaxQueryLength;
            query = query[..cut];
        }
        return new Uri(prefix + Uri.EscapeDataString(query));
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRun();
}
