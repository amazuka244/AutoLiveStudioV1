using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AutoLiveStudioV1.Services;

/// <summary>Credentials of one Shopee Open Platform app + one authorized shop.</summary>
public sealed class ShopeeConfig
{
    public long PartnerId { get; set; }
    public string PartnerKey { get; set; } = "";
    public long ShopId { get; set; }
    public string AccessToken { get; set; } = "";
    public string RefreshToken { get; set; } = "";
    public bool IsComplete => PartnerId > 0 && !string.IsNullOrWhiteSpace(PartnerKey) && ShopId > 0 && !string.IsNullOrWhiteSpace(AccessToken);
}

/// <summary>One order row as parsed from Shopee order detail.</summary>
public sealed record ShopeeOrderInfo(string OrderSn, string Status, string CustomerName, string ProductName, int Quantity, decimal TotalAmount);

/// <summary>
/// Minimal Shopee Open Platform API v2 client, implemented from Shopee's
/// public developer documentation:
/// - Host https://partner.shopeemobile.com
/// - Every request is signed: HMAC-SHA256 (key = partner_key) over the base
///   string partner_id + path + timestamp (+ access_token + shop_id for
///   shop-level APIs), lowercase hex. Common params travel in the query.
/// - Access token lives ~4 hours; refresh token exchanges for a new pair.
/// Signing happens locally inside the app — credentials never leave the
/// user's machine except to Shopee's own host.
/// </summary>
public sealed class ShopeeClient
{
    private const string Host = "https://partner.shopeemobile.com";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };
    private readonly ShopeeConfig _config;

    public ShopeeClient(ShopeeConfig config) => _config = config;

    /// <summary>The documented Shopee v2 signature.</summary>
    public static string ComputeSign(string partnerKey, long partnerId, string path, long timestamp, string? accessToken, long? shopId)
    {
        string baseString = accessToken != null && shopId != null
            ? $"{partnerId}{path}{timestamp}{accessToken}{shopId}"
            : $"{partnerId}{path}{timestamp}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(partnerKey));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(baseString))).ToLowerInvariant();
    }

    private string BuildUrl(string path, bool shopLevel, IEnumerable<KeyValuePair<string, string>>? extra = null)
    {
        long timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string sign = ComputeSign(_config.PartnerKey, _config.PartnerId, path, timestamp,
            shopLevel ? _config.AccessToken : null, shopLevel ? _config.ShopId : null);
        var query = new List<KeyValuePair<string, string>>
        {
            new("partner_id", _config.PartnerId.ToString()),
            new("timestamp", timestamp.ToString()),
            new("sign", sign)
        };
        if (shopLevel)
        {
            query.Add(new("access_token", _config.AccessToken));
            query.Add(new("shop_id", _config.ShopId.ToString()));
        }
        if (extra != null) query.AddRange(extra);
        return Host + path + "?" + string.Join("&", query.Select(p => Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value)));
    }

    private static JsonElement ParseEnvelope(string text, string action)
    {
        using var doc = JsonDocument.Parse(text);
        JsonElement root = doc.RootElement.Clone();
        string error = root.TryGetProperty("error", out var e) ? e.GetString() ?? "" : "";
        if (!string.IsNullOrEmpty(error))
        {
            string message = root.TryGetProperty("message", out var m) ? m.GetString() ?? "" : "";
            throw new InvalidOperationException($"Shopee API lỗi khi {action}: {error} — {message}");
        }
        return root.TryGetProperty("response", out var response) ? response.Clone() : root;
    }

    private async Task<JsonElement> SendAsync(HttpMethod method, string path, bool shopLevel, string? jsonBody, string action, IEnumerable<KeyValuePair<string, string>>? extra = null, CancellationToken cancellationToken = default)
    {
        string url = BuildUrl(path, shopLevel, extra);
        using var request = new HttpRequestMessage(method, url);
        if (jsonBody != null) request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        using var response = await Http.SendAsync(request, cancellationToken);
        string text = await response.Content.ReadAsStringAsync(cancellationToken);
        return ParseEnvelope(text, action);
    }

    /// <summary>GET /api/v2/shop/get_shop_info — also the connection test. Returns "name (region)".</summary>
    public async Task<string> GetShopInfoAsync(CancellationToken cancellationToken = default)
    {
        JsonElement data = await SendAsync(HttpMethod.Get, "/api/v2/shop/get_shop_info", shopLevel: true, null, "lấy thông tin shop", cancellationToken: cancellationToken);
        string name = data.TryGetProperty("shop_name", out var n) ? n.GetString() ?? "" : "";
        string region = data.TryGetProperty("region", out var r) ? r.GetString() ?? "" : "";
        return $"{name} ({region})";
    }

    /// <summary>POST /api/v2/auth/token/get — exchange the authorization code for tokens.</summary>
    public async Task<(string AccessToken, string RefreshToken)> ExchangeCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        string body = JsonSerializer.Serialize(new { code, shop_id = _config.ShopId, partner_id = _config.PartnerId });
        JsonElement root = await SendAsync(HttpMethod.Post, "/api/v2/auth/token/get", shopLevel: false, body, "đổi code lấy token", cancellationToken: cancellationToken);
        // Token endpoints return tokens at the top level, not under "response".
        string access = root.TryGetProperty("access_token", out var a) ? a.GetString() ?? "" : "";
        string refresh = root.TryGetProperty("refresh_token", out var r) ? r.GetString() ?? "" : "";
        if (string.IsNullOrEmpty(access)) throw new InvalidOperationException("Shopee không trả về access_token. Kiểm tra code ủy quyền (code chỉ dùng 1 lần và hết hạn nhanh).");
        return (access, refresh);
    }

    /// <summary>POST /api/v2/auth/access_token/get — refresh the 4-hour access token.</summary>
    public async Task<(string AccessToken, string RefreshToken)> RefreshAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        string body = JsonSerializer.Serialize(new { refresh_token = _config.RefreshToken, partner_id = _config.PartnerId, shop_id = _config.ShopId });
        JsonElement root = await SendAsync(HttpMethod.Post, "/api/v2/auth/access_token/get", shopLevel: false, body, "làm mới token", cancellationToken: cancellationToken);
        string access = root.TryGetProperty("access_token", out var a) ? a.GetString() ?? "" : "";
        string refresh = root.TryGetProperty("refresh_token", out var r) ? r.GetString() ?? _config.RefreshToken : _config.RefreshToken;
        if (string.IsNullOrEmpty(access)) throw new InvalidOperationException("Shopee không trả về access_token mới.");
        return (access, refresh);
    }

    /// <summary>Orders created in the last 7 days, with buyer/item/total detail.</summary>
    public async Task<List<ShopeeOrderInfo>> GetRecentOrdersAsync(int pageSize = 20, CancellationToken cancellationToken = default)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var extra = new List<KeyValuePair<string, string>>
        {
            new("time_range_field", "create_time"),
            new("time_from", (now - 7 * 24 * 3600).ToString()),
            new("time_to", now.ToString()),
            new("page_size", pageSize.ToString()),
            new("response_optional_fields", "order_status")
        };
        JsonElement list = await SendAsync(HttpMethod.Get, "/api/v2/order/get_order_list", shopLevel: true, null, "lấy danh sách đơn", extra, cancellationToken);
        var sns = new List<string>();
        var statusBySn = new Dictionary<string, string>();
        if (list.TryGetProperty("order_list", out var orders) && orders.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement order in orders.EnumerateArray())
            {
                string sn = order.TryGetProperty("order_sn", out var s) ? s.GetString() ?? "" : "";
                if (sn.Length == 0) continue;
                sns.Add(sn);
                statusBySn[sn] = order.TryGetProperty("order_status", out var st) ? st.GetString() ?? "" : "";
            }
        }
        var result = new List<ShopeeOrderInfo>();
        if (sns.Count == 0) return result;

        string detailBody = JsonSerializer.Serialize(new { order_sn_list = sns, response_optional_fields = "buyer_username,total_amount,item_list" });
        JsonElement detail = await SendAsync(HttpMethod.Post, "/api/v2/order/get_order_detail", shopLevel: true, detailBody, "lấy chi tiết đơn", cancellationToken: cancellationToken);
        if (detail.TryGetProperty("order_list", out var detailed) && detailed.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement order in detailed.EnumerateArray())
            {
                string sn = order.TryGetProperty("order_sn", out var s) ? s.GetString() ?? "" : "";
                string buyer = order.TryGetProperty("buyer_username", out var b) ? b.GetString() ?? "" : "";
                decimal total = order.TryGetProperty("total_amount", out var t) && t.ValueKind == JsonValueKind.Number ? t.GetDecimal() : 0;
                string productName = "";
                int quantity = 0;
                if (order.TryGetProperty("item_list", out var items) && items.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement item in items.EnumerateArray())
                    {
                        if (string.IsNullOrEmpty(productName) && item.TryGetProperty("item_name", out var inm))
                            productName = inm.GetString() ?? "";
                        quantity += item.TryGetProperty("model_quantity_purchased", out var q) && q.ValueKind == JsonValueKind.Number ? q.GetInt32() : 1;
                    }
                }
                result.Add(new ShopeeOrderInfo(sn, statusBySn.GetValueOrDefault(sn, ""), buyer, productName, Math.Max(quantity, 1), total));
            }
        }
        return result;
    }

    /// <summary>POST /api/v2/media_space/upload_image (multipart) — returns the image_id.</summary>
    public async Task<string> UploadImageAsync(string imagePath, CancellationToken cancellationToken = default)
    {
        const string path = "/api/v2/media_space/upload_image";
        string url = BuildUrl(path, shopLevel: true);
        using var form = new MultipartFormDataContent();
        byte[] bytes = await File.ReadAllBytesAsync(imagePath, cancellationToken);
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        form.Add(fileContent, "image", Path.GetFileName(imagePath));
        using var response = await Http.PostAsync(url, form, cancellationToken);
        string text = await response.Content.ReadAsStringAsync(cancellationToken);
        JsonElement data = ParseEnvelope(text, "tải ảnh lên Shopee");
        if (data.TryGetProperty("image_info", out var info) && info.TryGetProperty("image_id", out var id))
            return id.GetString() ?? "";
        throw new InvalidOperationException("Shopee không trả về image_id: " + text);
    }

    /// <summary>
    /// POST /api/v2/product/add_item — creates an item. Requires the shop's
    /// leaf category id and an enabled logistic channel id (both supplied by
    /// the operator). Returns the Shopee item_id.
    /// </summary>
    public async Task<long> AddItemAsync(string name, string description, long categoryId, string imageId, decimal price, int stock, long logisticId, CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            item_name = name,
            description,
            category_id = categoryId,
            original_price = price,
            normal_stock = stock,
            image = new { image_id_list = new[] { imageId } },
            logistic_info = new[] { new { logistic_id = logisticId, enabled = true } },
            weight = 0.1,
            dimension = new { package_length = 10, package_width = 10, package_height = 10 },
            condition = "NEW",
            brand = new { brand_id = 0 }
        };
        JsonElement data = await SendAsync(HttpMethod.Post, "/api/v2/product/add_item", shopLevel: true, JsonSerializer.Serialize(payload), "đăng sản phẩm", cancellationToken: cancellationToken);
        return data.TryGetProperty("item_id", out var id) && id.ValueKind == JsonValueKind.Number ? id.GetInt64() : 0;
    }
}
