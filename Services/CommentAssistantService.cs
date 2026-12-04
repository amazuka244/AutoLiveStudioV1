using AutoLiveStudioV1.Models;

namespace AutoLiveStudioV1.Services;

/// <summary>
/// Suggests a reply to a viewer comment using ONLY the shop's own product
/// data (name, code, price, highlights, FAQ). Deterministic keyword rules —
/// no external AI call, no TikTok access (G11 stays blocked). The operator
/// always reviews and sends the reply manually.
/// </summary>
public sealed class CommentAssistantService
{
    public string SuggestReply(string comment, IReadOnlyList<Product> products)
    {
        string text = (comment ?? "").ToLowerInvariant();

        Product? matched = products.FirstOrDefault(p =>
            (!string.IsNullOrWhiteSpace(p.Name) && text.Contains(p.Name.ToLowerInvariant())) ||
            (!string.IsNullOrWhiteSpace(p.Sku) && text.Contains(p.Sku.ToLowerInvariant())));

        bool asksPrice = text.Contains("giá") || text.Contains("bao nhiêu") || text.Contains("nhieu tien") || text.Contains("nhiêu tiền");
        bool asksShip = text.Contains("ship") || text.Contains("giao hàng") || text.Contains("giao hang") || text.Contains("vận chuyển");
        bool asksStock = text.Contains("còn hàng") || text.Contains("con hang") || text.Contains("hết hàng");

        if (matched != null)
        {
            if (asksPrice)
            {
                string promo = matched.SalePrice > 0 && matched.SalePrice < matched.Price
                    ? $" (đang khuyến mãi, giá gốc {matched.Price:N0}đ)" : "";
                return $"Dạ {matched.Name} giá {matched.EffectivePrice:N0}đ bạn nhé{promo}. Bạn cần mình tư vấn thêm cứ nhắn ạ!";
            }
            if (asksStock)
                return matched.Status == ProductStatus.Inactive
                    ? $"Dạ {matched.Name} hiện đang tạm hết hàng bạn nhé, mình sẽ báo ngay khi có lại ạ!"
                    : $"Dạ {matched.Name} vẫn còn hàng bạn nhé. Bạn đặt sớm để mình giữ hàng cho bạn ạ!";
            if (!string.IsNullOrWhiteSpace(matched.FrequentlyAskedQuestions))
                return $"Dạ, về {matched.Name}: {FirstLine(matched.FrequentlyAskedQuestions)} Bạn cần thêm thông tin cứ hỏi mình nhé!";
            if (!string.IsNullOrWhiteSpace(matched.Highlights))
                return $"Dạ {matched.Name} nổi bật ở: {FirstLine(matched.Highlights)}. Giá {matched.EffectivePrice:N0}đ bạn nhé!";
            return $"Dạ cảm ơn bạn đã quan tâm {matched.Name} (giá {matched.EffectivePrice:N0}đ). Bạn cần tư vấn chi tiết cứ nhắn mình nhé!";
        }

        if (asksPrice)
            return "Dạ bạn cho mình biết tên hoặc mã sản phẩm bạn đang xem, mình báo giá chính xác ngay ạ!";
        if (asksShip)
            return "Dạ shop có giao hàng toàn quốc bạn nhé. Bạn cho mình xin khu vực để mình kiểm tra phí và thời gian giao ạ!";
        if (asksStock)
            return "Dạ bạn cho mình biết sản phẩm bạn quan tâm, mình kiểm tra tồn kho ngay ạ!";
        return "Dạ cảm ơn bạn đã xem live ạ! Bạn quan tâm sản phẩm nào cứ để lại tên/mã sản phẩm, mình tư vấn ngay nhé!";
    }

    private static string FirstLine(string text)
    {
        string line = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? text.Trim();
        return line.Length > 220 ? line[..220] + "…" : line;
    }
}
