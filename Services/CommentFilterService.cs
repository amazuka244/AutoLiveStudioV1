using System.Text.RegularExpressions;
using AutoLiveStudioV1.Models;

namespace AutoLiveStudioV1.Services;

/// <summary>Filter outcome for one comment.</summary>
public enum CommentCategory
{
    /// <summary>Spam: link, phone number, repeated characters or spam keywords — hide, never reply.</summary>
    Spam,
    /// <summary>Contains a word from the operator's block list — hide, never reply.</summary>
    Blocked,
    /// <summary>Asks about price / stock / size / shipping / ordering — reply first.</summary>
    Question,
    /// <summary>Ordinary comment.</summary>
    Normal
}

/// <summary>One comment after filtering, with its suggested reply when it deserves one.</summary>
public sealed record FilteredComment(string Author, string Content, CommentCategory Category, string Reason, string SuggestedReply)
{
    public string CategoryDisplay => Category switch
    {
        CommentCategory.Spam => "Spam — ẩn",
        CommentCategory.Blocked => "Từ cấm — ẩn",
        CommentCategory.Question => "Câu hỏi — ưu tiên trả lời",
        _ => "Thường"
    };
    public override string ToString() => $"[{CategoryDisplay}] {Author}: {Content}";
}

/// <summary>
/// Comment moderation filter (V2): classifies comments the operator pastes
/// or imports from a text file, hides spam and block-listed content, flags
/// buying questions as reply-priority and drafts their replies from product
/// data via <see cref="CommentAssistantService"/>.
///
/// Honest scope: TikTok offers no official API for reading LIVE comments of
/// a normal account, so this filter works on comments brought into the app
/// (paste / file import). It never scrapes TikTok and never posts replies
/// by itself — the operator reviews and sends replies on the live.
/// </summary>
public sealed class CommentFilterService
{
    private static readonly string[] SpamKeywords = { "kiếm tiền online", "vay tiền", "cá cược", "cờ bạc", "lô đề", "xổ số nhanh", "tặng quà miễn phí", "nhận thưởng", "click vào link", "inbox zalo", "kết bạn zalo", "tuyển ctv" };
    private static readonly string[] QuestionKeywords = { "giá", "bao nhiêu", "còn hàng", "còn không", "hết hàng", "size", "màu", "ship", "vận chuyển", "giao hàng", "đặt hàng", "mua", "order", "freeship", "phí ship", "ở đâu", "số điện thoại shop", "tư vấn", "?" };
    private static readonly Regex LinkRegex = new(@"(https?://|www\.|\.com|\.vn|\.net|\.io)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex PhoneRegex = new(@"(\+?84|0)(\s|\.)?\d{3}(\s|\.)?\d{3}(\s|\.)?\d{3,4}", RegexOptions.Compiled);
    private readonly CommentAssistantService _assistant = new();

    /// <param name="blockWords">Operator's block list (one entry per word/phrase).</param>
    public List<FilteredComment> Filter(IEnumerable<(string Author, string Content)> comments, IReadOnlyList<string> blockWords, IReadOnlyList<Product> products)
    {
        var result = new List<FilteredComment>();
        foreach (var (author, content) in comments)
        {
            if (string.IsNullOrWhiteSpace(content)) continue;
            string lower = content.ToLowerInvariant();

            string? blocked = blockWords.FirstOrDefault(w => !string.IsNullOrWhiteSpace(w) && lower.Contains(w.Trim().ToLowerInvariant()));
            if (blocked != null)
            {
                result.Add(new FilteredComment(author, content, CommentCategory.Blocked, $"Chứa từ cấm: {blocked}", ""));
                continue;
            }
            if (LinkRegex.IsMatch(content)) { result.Add(new( author, content, CommentCategory.Spam, "Chứa link", "")); continue; }
            if (PhoneRegex.IsMatch(content)) { result.Add(new(author, content, CommentCategory.Spam, "Chứa số điện thoại", "")); continue; }
            string? spam = SpamKeywords.FirstOrDefault(k => lower.Contains(k));
            if (spam != null) { result.Add(new(author, content, CommentCategory.Spam, $"Từ khóa spam: {spam}", "")); continue; }
            if (content.Length >= 12 && content.Distinct().Count() <= 3) { result.Add(new(author, content, CommentCategory.Spam, "Lặp ký tự", "")); continue; }

            bool isQuestion = QuestionKeywords.Any(k => lower.Contains(k));
            string reply = _assistant.SuggestReply(content, products);
            result.Add(new FilteredComment(author, content,
                isQuestion ? CommentCategory.Question : CommentCategory.Normal,
                isQuestion ? "Hỏi mua hàng" : "",
                reply));
        }
        // Reply-priority first, ordinary next, hidden ones last.
        return result.OrderBy(c => c.Category switch
        {
            CommentCategory.Question => 0,
            CommentCategory.Normal => 1,
            _ => 2
        }).ToList();
    }

    /// <summary>
    /// Parse imported lines: "Tên: nội dung" or just "nội dung" per line.
    /// Lines starting with # are treated as notes and skipped.
    /// </summary>
    public static List<(string Author, string Content)> ParseLines(string text)
    {
        var result = new List<(string, string)>();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim().TrimStart('﻿');
            if (line.Length == 0 || line.StartsWith('#')) continue;
            int colon = line.IndexOf(':');
            if (colon > 0 && colon < 40) result.Add((line[..colon].Trim(), line[(colon + 1)..].Trim()));
            else result.Add(("", line));
        }
        return result;
    }
}
