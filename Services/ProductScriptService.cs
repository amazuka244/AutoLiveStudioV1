using AutoLiveStudioV1.Models;

namespace AutoLiveStudioV1.Services;

/// <summary>One generated script segment (title + spoken body).</summary>
public sealed record GeneratedSegment(string Title, string Body);

/// <summary>A full generated script: title, segments and the joined spoken text.</summary>
public sealed record GeneratedScript(string Title, List<GeneratedSegment> Segments)
{
    public string FullText => string.Join(Environment.NewLine, Segments.Select(s => s.Body));
}

/// <summary>
/// Builds a spoken sales script for a product from the product's own data
/// (name, description, highlights, variants, price) — the same "only claim
/// what the seller data says" rule the comment assistant uses. No external
/// AI service: deterministic Vietnamese templates, no absolute claims
/// (no "tốt nhất / số 1 / cam kết 100%"), and the price line always carries
/// the "giá tại thời điểm giới thiệu, kiểm tra lại ở link sản phẩm" note.
/// The result is meant to be read aloud by TTS and then lip-synced.
/// </summary>
public static class ProductScriptService
{
    public static GeneratedScript Generate(Product product)
    {
        var segments = new List<GeneratedSegment>();
        string name = string.IsNullOrWhiteSpace(product.Name) ? "sản phẩm này" : product.Name.Trim();

        segments.Add(new GeneratedSegment("Mở đầu",
            $"Xin chào mọi người! Hôm nay shop giới thiệu tới mọi người {name}. Mọi người xem kỹ cùng shop nhé!"));

        var points = SplitPoints(product.Highlights);
        if (points.Count == 0) points = SplitPoints(product.Description);
        if (points.Count > 0)
        {
            string body = "Điểm nổi bật của sản phẩm, theo thông tin người bán: " +
                          string.Join(". ", points.Select(p => p.Trim().TrimEnd('.'))) + ".";
            segments.Add(new GeneratedSegment("Điểm nổi bật", body));
        }
        else if (!string.IsNullOrWhiteSpace(product.Description))
        {
            segments.Add(new GeneratedSegment("Giới thiệu", product.Description.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(product.Variants))
            segments.Add(new GeneratedSegment("Phân loại",
                $"Sản phẩm có các phân loại: {product.Variants.Trim()}. Mọi người chọn đúng phân loại mình cần trước khi đặt hàng nhé."));

        string priceBody;
        if (product.SalePrice > 0 && product.SalePrice < product.Price)
            priceBody = $"Giá niêm yết là {product.Price:N0} đồng, giá khuyến mãi hiện tại chỉ {product.SalePrice:N0} đồng. " +
                        "Giá tại thời điểm giới thiệu, có thể thay đổi, mọi người kiểm tra lại ở link sản phẩm giúp shop nhé.";
        else
            priceBody = $"Giá bán hiện tại là {product.EffectivePrice:N0} đồng. " +
                        "Giá tại thời điểm giới thiệu, có thể thay đổi, mọi người kiểm tra lại ở link sản phẩm giúp shop nhé.";
        segments.Add(new GeneratedSegment("Giá bán", priceBody));

        segments.Add(new GeneratedSegment("Kết thúc",
            $"Mọi người quan tâm tới {name} thì bấm vào giỏ hàng hoặc link sản phẩm để xem chi tiết và đặt hàng. " +
            "Có câu hỏi gì cứ để lại bình luận, shop trả lời ngay. Cảm ơn mọi người đã theo dõi!"));

        return new GeneratedScript($"Giới thiệu sản phẩm — {name}", segments);
    }

    private static List<string> SplitPoints(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new List<string>();
        return text.Split(new[] { '\n', '\r', ';', '•', '-' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                   .Where(p => p.Length > 1)
                   .Take(6)
                   .ToList();
    }
}
