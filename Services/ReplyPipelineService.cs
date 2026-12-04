using AutoLiveStudioV1.Models;

namespace AutoLiveStudioV1.Services;

/// <summary>What the viewer is asking about.</summary>
public enum QuestionType { Price, Stock, Variant, Shipping, OrderHowTo, ProductInfo, Greeting, Other }

/// <summary>Confidence band after the reliability check (step 5).</summary>
public enum ConfidenceLevel { High, Medium, Low }

/// <summary>Full result of the 6-step reply pipeline for one comment.</summary>
public sealed record ReplyPipelineResult(
    CommentCategory Category,
    QuestionType QuestionType,
    Product? MatchedProduct,
    bool MatchedViaPin,
    string Answer,
    int Confidence,
    ConfidenceLevel Level,
    List<string> Reasons,
    List<string> FactsUsed);

/// <summary>
/// The reply pipeline the owner specified, step by step:
///   1. Receive the comment.
///   2. Classify the question (price / stock / variant / shipping / how to
///      order / product info / greeting / other; spam and block-listed
///      comments stop here and are hidden).
///   3. Look up product data (product named by name/SKU in the comment,
///      otherwise the product pinned on the live).
///   4. Generate the answer from that product data only
///      (<see cref="CommentAssistantService"/> — nothing is invented).
///   5. Reliability check: score the answer 0-100 from what actually backs
///      it (explicit product match, data present for the asked topic,
///      FAQ/highlights coverage). Generic fallbacks are capped.
///   6. Deliver by band: High (>=70) may be spoken automatically on the
///      live; Medium (45-69) is shown for one-click operator approval;
///      Low (&lt;45) goes to the manual queue with the reasons attached.
/// </summary>
public sealed class ReplyPipelineService
{
    private readonly CommentFilterService _filter = new();
    private readonly CommentAssistantService _assistant = new();

    public ReplyPipelineResult Process(string author, string content, IReadOnlyList<Product> products, Product? pinnedProduct, IReadOnlyList<string> blockWords)
    {
        var reasons = new List<string>();
        var facts = new List<string>();

        // Step 1+2a: gate — spam / block list stops the pipeline.
        var gate = _filter.CheckGate(content, blockWords);
        if (gate != null)
            return new ReplyPipelineResult(gate.Value.Category, QuestionType.Other, null, false, "", 0, ConfidenceLevel.Low,
                new List<string> { gate.Value.Reason }, facts);

        string text = content.ToLowerInvariant();

        // Step 2b: classify the question.
        QuestionType type = Classify(text);
        bool isQuestion = type is QuestionType.Price or QuestionType.Stock or QuestionType.Variant
            or QuestionType.Shipping or QuestionType.OrderHowTo or QuestionType.ProductInfo
            || text.Contains('?');

        // Step 3: product lookup — explicit mention first, then the pin.
        Product? matched = products.FirstOrDefault(p =>
            (!string.IsNullOrWhiteSpace(p.Name) && text.Contains(p.Name.ToLowerInvariant())) ||
            (!string.IsNullOrWhiteSpace(p.Sku) && text.Contains(p.Sku.ToLowerInvariant())));
        bool viaPin = false;
        if (matched == null && pinnedProduct != null && type is QuestionType.Price or QuestionType.Stock or QuestionType.Variant or QuestionType.ProductInfo)
        {
            matched = pinnedProduct;
            viaPin = true;
        }

        // Step 4: generate the answer from product data only.
        string answer = _assistant.SuggestReply(content, products, pinnedProduct);

        // Step 5: reliability check.
        int score = 20;
        if (matched != null && !viaPin) { score += 35; reasons.Add("Khớp đúng sản phẩm được nhắc tên/mã trong bình luận."); facts.Add($"Sản phẩm: {matched.Name} (SKU {matched.Sku})"); }
        else if (matched != null && viaPin) { score += 20; reasons.Add("Không nhắc tên sản phẩm — tra theo sản phẩm đang ghim trên live."); facts.Add($"Sản phẩm ghim: {matched.Name}"); }
        else if (isQuestion) { reasons.Add("Chưa xác định được sản phẩm được hỏi và live chưa ghim sản phẩm nào."); }

        switch (type)
        {
            case QuestionType.Price:
                if (matched != null && matched.EffectivePrice > 0) { score += 25; facts.Add($"Giá hiệu lực: {matched.EffectivePrice:N0}đ{(matched.SalePrice > 0 && matched.SalePrice < matched.Price ? $" (gốc {matched.Price:N0}đ)" : "")}"); }
                else reasons.Add("Chưa có giá của sản phẩm được hỏi.");
                break;
            case QuestionType.Stock:
                if (matched != null) { score += 20; facts.Add(matched.Status == ProductStatus.Inactive ? "Trạng thái: Ngừng bán/tạm hết" : "Trạng thái: Đang bán"); reasons.Add("App chỉ biết trạng thái bán, không có số tồn kho chi tiết."); }
                break;
            case QuestionType.Variant:
                if (matched != null && !string.IsNullOrWhiteSpace(matched.Variants)) { score += 25; facts.Add("Phân loại: " + matched.Variants); }
                else reasons.Add("Sản phẩm chưa có dữ liệu phân loại (màu/size) trong app.");
                break;
            case QuestionType.Shipping:
                score += 5;
                reasons.Add("Chưa có dữ liệu phí ship theo khu vực — chỉ trả lời chung được.");
                break;
            case QuestionType.OrderHowTo:
                score += 15;
                reasons.Add("Hướng dẫn đặt hàng là thông tin chung của shop.");
                break;
            case QuestionType.ProductInfo:
                if (matched != null && !string.IsNullOrWhiteSpace(matched.FrequentlyAskedQuestions)) { score += 20; facts.Add("Có mục FAQ của sản phẩm."); }
                else if (matched != null && !string.IsNullOrWhiteSpace(matched.Highlights)) { score += 15; facts.Add("Có điểm nổi bật của sản phẩm."); }
                else reasons.Add("Thiếu FAQ/điểm nổi bật của sản phẩm để trả lời chi tiết.");
                break;
            case QuestionType.Greeting:
                reasons.Add("Chào hỏi xã giao — không cần dữ kiện sản phẩm.");
                break;
            default:
                reasons.Add("Chưa rõ ý định câu hỏi.");
                break;
        }

        // Generic fallbacks can never be High: the answer asks the viewer
        // for more info instead of answering.
        if (matched == null && isQuestion && type != QuestionType.Shipping && type != QuestionType.OrderHowTo)
        {
            score = Math.Min(score, 40);
            reasons.Add("Câu trả lời dạng hỏi lại thông tin — không tự phát được.");
        }
        if (!isQuestion && type == QuestionType.Other) score = Math.Min(score, 35);

        score = Math.Clamp(score, 0, 100);
        var level = score >= 70 ? ConfidenceLevel.High : score >= 45 ? ConfidenceLevel.Medium : ConfidenceLevel.Low;
        reasons.Add(level switch
        {
            ConfidenceLevel.High => "Đủ tin cậy: được tự trả lời (đọc lên live).",
            ConfidenceLevel.Medium => "Tin cậy trung bình: hiện lên màn hình chờ người vận hành duyệt.",
            _ => "Tin cậy thấp: chuyển hàng đợi trả lời tay."
        });

        return new ReplyPipelineResult(
            isQuestion ? CommentCategory.Question : CommentCategory.Normal,
            type, matched, viaPin, answer, score, level, reasons, facts);
    }

    private static QuestionType Classify(string text)
    {
        if (text.Contains("giá") || text.Contains("bao nhiêu") || text.Contains("nhiêu tiền") || text.Contains("nhieu tien")) return QuestionType.Price;
        if (text.Contains("còn hàng") || text.Contains("con hang") || text.Contains("hết hàng") || text.Contains("còn không") || text.Contains("tồn kho")) return QuestionType.Stock;
        if (text.Contains("size") || text.Contains("màu") || text.Contains("phân loại") || text.Contains("kích cỡ") || text.Contains("số đo")) return QuestionType.Variant;
        if (text.Contains("ship") || text.Contains("giao hàng") || text.Contains("vận chuyển") || text.Contains("bao lâu") && text.Contains("nhận")) return QuestionType.Shipping;
        if (text.Contains("đặt hàng") || text.Contains("mua như") || text.Contains("mua thế nào") || text.Contains("order") || text.Contains("chốt đơn")) return QuestionType.OrderHowTo;
        if (text.Contains("chào") || text.Contains("hello") || text.Contains("hi shop") || text.Contains("xin chào")) return QuestionType.Greeting;
        if (text.Contains('?') || text.Contains("không ạ") || text.Contains("được không") || text.Contains("có không")) return QuestionType.ProductInfo;
        return QuestionType.Other;
    }
}
