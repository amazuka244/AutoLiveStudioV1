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
public sealed record FilteredComment(string Author, string Content, CommentCategory Category, string Reason, string SuggestedReply,
    int Confidence = 0, ConfidenceLevel Level = ConfidenceLevel.Low, QuestionType QuestionType = QuestionType.Other)
{
    public string CategoryDisplay => Category switch
    {
        CommentCategory.Spam => "Spam — ẩn",
        CommentCategory.Blocked => "Từ cấm — ẩn",
        CommentCategory.Question => "Câu hỏi — ưu tiên trả lời",
        _ => "Thường"
    };
    public string ConfidenceDisplay => Category is CommentCategory.Question or CommentCategory.Normal
        ? $"Tin cậy {Confidence}% ({(Level == ConfidenceLevel.High ? "Cao — tự trả lời được" : Level == ConfidenceLevel.Medium ? "Trung bình — nên duyệt" : "Thấp — trả lời tay")})"
        : "";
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

    /// <summary>
    /// Gate check shared by the batch filter and the reply pipeline:
    /// returns the hide-category (Spam/Blocked) + reason, or null when the
    /// comment passes the gate.
    /// </summary>
    public (CommentCategory Category, string Reason)? CheckGate(string content, IReadOnlyList<string> blockWords)
    {
        string lower = content.ToLowerInvariant();
        string? blocked = blockWords.FirstOrDefault(w => !string.IsNullOrWhiteSpace(w) && lower.Contains(w.Trim().ToLowerInvariant()));
        if (blocked != null) return (CommentCategory.Blocked, $"Chứa từ cấm: {blocked}");
        if (LinkRegex.IsMatch(content)) return (CommentCategory.Spam, "Chứa link");
        if (PhoneRegex.IsMatch(content)) return (CommentCategory.Spam, "Chứa số điện thoại");
        string? spam = SpamKeywords.FirstOrDefault(k => lower.Contains(k));
        if (spam != null) return (CommentCategory.Spam, $"Từ khóa spam: {spam}");
        if (content.Length >= 12 && content.Distinct().Count() <= 3) return (CommentCategory.Spam, "Lặp ký tự");
        return null;
    }

    /// <param name="blockWords">Operator's block list (one entry per word/phrase).</param>
    public List<FilteredComment> Filter(IEnumerable<(string Author, string Content)> comments, IReadOnlyList<string> blockWords, IReadOnlyList<Product> products, Product? pinnedProduct = null)
    {
        var pipeline = new ReplyPipelineService();
        var result = new List<FilteredComment>();
        foreach (var (author, content) in comments)
        {
            if (string.IsNullOrWhiteSpace(content)) continue;
            var gate = CheckGate(content, blockWords);
            if (gate != null)
            {
                result.Add(new FilteredComment(author, content, gate.Value.Category, gate.Value.Reason, ""));
                continue;
            }

            bool isQuestion = QuestionKeywords.Any(k => content.ToLowerInvariant().Contains(k));
            var reply = pipeline.Process(author, content, products, pinnedProduct, blockWords);
            result.Add(new FilteredComment(author, content,
                isQuestion ? CommentCategory.Question : CommentCategory.Normal,
                isQuestion ? "Hỏi mua hàng" : "",
                reply.Answer, reply.Confidence, reply.Level, reply.QuestionType));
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
