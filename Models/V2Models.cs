namespace AutoLiveStudioV1.Models;

/// <summary>A customer order tracked manually by the operator (V2, G3-12).</summary>
public sealed class Order
{
    public long Id { get; set; }
    public string CustomerName { get; set; } = "";
    public long? ProductId { get; set; }
    /// <summary>Product name snapshot, kept even if the product is later deleted.</summary>
    public string ProductName { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public decimal TotalAmount { get; set; }
    /// <summary>OrderStatus value: New / Confirmed / Shipped / Done / Cancelled.</summary>
    public string Status { get; set; } = OrderStatus.New;
    public string Note { get; set; } = "";
    /// <summary>External reference for imported orders, e.g. "TT-&lt;id&gt;" for TikTok Shop. Empty for manual orders.</summary>
    public string ExternalRef { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    public string StatusDisplay => Status switch
    {
        OrderStatus.Confirmed => "Đã xác nhận",
        OrderStatus.Shipped => "Đang giao",
        OrderStatus.Done => "Hoàn thành",
        OrderStatus.Cancelled => "Đã hủy",
        _ => "Mới"
    };

    public override string ToString() => $"#{Id} {CustomerName} — {ProductName} x{Quantity}";
}

public static class OrderStatus
{
    public const string New = "New";
    public const string Confirmed = "Confirmed";
    public const string Shipped = "Shipped";
    public const string Done = "Done";
    public const string Cancelled = "Cancelled";
}

/// <summary>
/// A viewer comment entered manually by the operator (V2). TikTok comments
/// are NEVER scraped — G11 stays blocked until TikTok grants official API
/// access; this model only stores what the operator pastes in (G3-10).
/// </summary>
public sealed class ChatMessage
{
    public long Id { get; set; }
    public string Author { get; set; } = "";
    public string Content { get; set; } = "";
    /// <summary>Reply suggested by the assistant service, if one was generated.</summary>
    public string SuggestedReply { get; set; } = "";
    public bool IsReplied { get; set; }
    public DateTime CreatedAt { get; set; }

    public override string ToString() => $"{Author}: {Content}";
}

/// <summary>One background AI job: TTS synthesis or avatar video compose (V2, G3-13).</summary>
public sealed class AiJob
{
    public long Id { get; set; }
    /// <summary>"TTS" or "Compose".</summary>
    public string JobType { get; set; } = "";
    public string Title { get; set; } = "";
    public string OutputPath { get; set; } = "";
    /// <summary>Pending / Running / Done / Failed.</summary>
    public string Status { get; set; } = "Pending";
    public string Error { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? FinishedAt { get; set; }

    public override string ToString() => $"[{JobType}] {Title} — {Status}";
}

/// <summary>Detailed OBS stream statistics (V2 stream quality monitoring).</summary>
public sealed class StreamStats
{
    public bool Active { get; set; }
    public long DurationMs { get; set; }
    public long TotalFrames { get; set; }
    public long SkippedFrames { get; set; }
    public double Congestion { get; set; }
    public long Bytes { get; set; }

    public double SkippedPercent => TotalFrames > 0 ? SkippedFrames * 100d / TotalFrames : 0;
}
