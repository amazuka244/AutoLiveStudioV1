using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AutoLiveStudioV1.Services;

/// <summary>Credentials of one TikTok Shop Partner app + one authorized shop.</summary>
public sealed class TikTokShopConfig
{
    public string AppKey { get; set; } = "";
    public string AppSecret { get; set; } = "";
    public string AccessToken { get; set; } = "";
    public string RefreshToken { get; set; } = "";
    public string ShopCipher { get; set; } = "";
    public bool IsComplete => !string.IsNullOrWhiteSpace(AppKey) && !string.IsNullOrWhiteSpace(AppSecret)
        && !string.IsNullOrWhiteSpace(AccessToken) && !string.IsNullOrWhiteSpace(ShopCipher);
}

/// <summary>One shop returned by Get Authorized Shops.</summary>
public sealed record TikTokShopInfo(string Id, string Name, string Region, string Cipher);

/// <summary>One order row as parsed from Order Search (only fields the app uses).</summary>
public sealed record TikTokOrderInfo(string Id, string Status, string CustomerName, string ProductName, int Quantity, decimal TotalAmount);

/// <summary>
/// Minimal TikTok Shop Open API client (202309), implemented from TikTok's
/// public developer documentation:
/// - Base host https://open-api.tiktokglobalshop.com, auth host https://auth.tiktok-shops.com
/// - Every request is signed: sort query params (except sign/access_token),
///   prepend the path, append the raw body, wrap with the app secret on both
///   ends, HMAC-SHA256 keyed by the app secret.
/// - Access token travels in the x-tts-access-token header; shop-scoped calls
///   carry shop_cipher as a query param.
/// Signing happens locally inside the app — credentials never leave the
/// user's machine except to TikTok's own hosts.
/// </summary>
public sealed class TikTokShopClient
{
    private const string ApiHost = "https://open-api.tiktokglobalshop.com";
    private const string AuthHost = "https://auth.tiktok-shops.com";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };
    private readonly TikTokShopConfig _config;

    public TikTokShopClient(TikTokShopConfig config) => _config = config;

    /// <summary>The documented HMAC-SHA256 request signature.</summary>
    public static string ComputeSign(string appSecret, string path, IEnumerable<KeyValuePair<string, string>> queryParams, string? body)
    {
        var sorted = queryParams
            .Where(p => p.Key != "sign" && p.Key != "access_token")
            .OrderBy(p => p.Key, StringComparer.Ordinal);
        var builder = new StringBuilder();
        builder.Append(path);
        foreach (var pair in sorted) builder.Append(pair.Key).Append(pair.Value);
        if (!string.IsNullOrEmpty(body)) builder.Append(body);
        string wrapped = appSecret + builder.ToString() + appSecret;
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(appSecret));
        byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(wrapped));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private async Task<JsonElement> SendSignedAsync(HttpMethod method, string path, string? jsonBody, bool shopScoped, CancellationToken cancellationToken = default)
    {
        var query = new List<KeyValuePair<string, string>>
        {
            new("app_key", _config.AppKey),
            new("timestamp", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString())
        };
        if (shopScoped) query.Add(new("shop_cipher", _config.ShopCipher));
        string sign = ComputeSign(_config.AppSecret, path, query, jsonBody);
        query.Add(new("sign", sign));

        string url = ApiHost + path + "?" + string.Join("&", query.Select(p => Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value)));
        using var request = new HttpRequestMessage(method, url);
        request.Headers.TryAddWithoutValidation("x-tts-access-token", _config.AccessToken);
        if (jsonBody != null) request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

        using var response = await Http.SendAsync(request, cancellationToken);
        string text = await response.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(text);
        JsonElement root = doc.RootElement.Clone();
        int code = root.TryGetProperty("code", out var c) ? c.GetInt32() : -1;
        if (code != 0)
        {
            string message = root.TryGetProperty("message", out var m) ? m.GetString() ?? "" : text;
            throw new InvalidOperationException($"TikTok Shop API lỗi {code}: {message}");
        }
        return root.TryGetProperty("data", out var data) ? data.Clone() : root;
    }

    /// <summary>GET /authorization/202309/shops — also the connection test.</summary>
    public async Task<List<TikTokShopInfo>> GetAuthorizedShopsAsync(CancellationToken cancellationToken = default)
    {
        JsonElement data = await SendSignedAsync(HttpMethod.Get, "/authorization/202309/shops", null, shopScoped: false, cancellationToken);
        var result = new List<TikTokShopInfo>();
        if (data.TryGetProperty("shops", out var shops) && shops.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement shop in shops.EnumerateArray())
            {
                result.Add(new TikTokShopInfo(
                    shop.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "",
                    shop.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
                    shop.TryGetProperty("region", out var r) ? r.GetString() ?? "" : "",
                    shop.TryGetProperty("cipher", out var cp) ? cp.GetString() ?? "" : ""));
            }
        }
        return result;
    }

    /// <summary>Exchange the refresh token for a new access token (valid ~7 days).</summary>
    public async Task<(string AccessToken, string RefreshToken)> RefreshAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        var query = new List<KeyValuePair<string, string>>
        {
            new("app_key", _config.AppKey),
            new("app_secret", _config.AppSecret),
            new("refresh_token", _config.RefreshToken),
            new("grant_type", "refresh_token")
        };
        string url = AuthHost + "/api/v2/token/refresh?" + string.Join("&", query.Select(p => Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value)));
        string text = await Http.GetStringAsync(url, cancellationToken);
        using var doc = JsonDocument.Parse(text);
        JsonElement root = doc.RootElement;
        if (!root.TryGetProperty("data", out var data))
            throw new InvalidOperationException("TikTok không trả về token mới: " + text);
        string access = data.TryGetProperty("access_token", out var a) ? a.GetString() ?? "" : "";
        string refresh = data.TryGetProperty("refresh_token", out var r) ? r.GetString() ?? _config.RefreshToken : _config.RefreshToken;
        if (string.IsNullOrEmpty(access)) throw new InvalidOperationException("TikTok không trả về access_token mới: " + text);
        return (access, refresh);
    }

    /// <summary>POST /order/202309/orders/search — newest orders first, parsed to app fields.</summary>
    public async Task<List<TikTokOrderInfo>> SearchOrdersAsync(int pageSize = 20, CancellationToken cancellationToken = default)
    {
        string body = JsonSerializer.Serialize(new { page_size = pageSize, sort_order = "DESC", sort_field = "create_time" });
        JsonElement data = await SendSignedAsync(HttpMethod.Post, "/order/202309/orders/search", body, shopScoped: true, cancellationToken);
        var result = new List<TikTokOrderInfo>();
        if (!data.TryGetProperty("orders", out var orders) || orders.ValueKind != JsonValueKind.Array) return result;
        foreach (JsonElement order in orders.EnumerateArray())
        {
            string id = order.TryGetProperty("id", out var oid) ? oid.GetString() ?? "" : "";
            string status = order.TryGetProperty("status", out var st) ? st.GetString() ?? "" : "";
            string customer = "";
            if (order.TryGetProperty("recipient_address", out var ra) && ra.TryGetProperty("name", out var nm))
                customer = nm.GetString() ?? "";
            string productName = "";
            int quantity = 0;
            if (order.TryGetProperty("line_items", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in items.EnumerateArray())
                {
                    if (string.IsNullOrEmpty(productName) && item.TryGetProperty("product_name", out var pn))
                        productName = pn.GetString() ?? "";
                    quantity += item.TryGetProperty("quantity", out var q) && q.ValueKind == JsonValueKind.Number ? q.GetInt32() : 1;
                }
            }
            decimal total = 0;
            if (order.TryGetProperty("payment", out var pay) && pay.TryGetProperty("total_amount", out var ta))
            {
                string raw = ta.ValueKind == JsonValueKind.String ? ta.GetString() ?? "0" : ta.GetRawText();
                decimal.TryParse(raw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out total);
            }
            result.Add(new TikTokOrderInfo(id, status, customer, productName, Math.Max(quantity, 1), total));
        }
        return result;
    }

    /// <summary>POST /product/202309/images/upload (multipart) — returns the image URI TikTok assigns.</summary>
    public async Task<string> UploadImageAsync(string imagePath, CancellationToken cancellationToken = default)
    {
        const string path = "/product/202309/images/upload";
        var query = new List<KeyValuePair<string, string>>
        {
            new("app_key", _config.AppKey),
            new("timestamp", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString()),
            new("shop_cipher", _config.ShopCipher)
        };
        // Multipart bodies are excluded from the signed body per TikTok's rule.
        string sign = ComputeSign(_config.AppSecret, path, query, body: null);
        query.Add(new("sign", sign));
        string url = ApiHost + path + "?" + string.Join("&", query.Select(p => Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value)));

        using var form = new MultipartFormDataContent();
        byte[] bytes = await File.ReadAllBytesAsync(imagePath, cancellationToken);
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        form.Add(fileContent, "data", Path.GetFileName(imagePath));
        form.Add(new StringContent("MAIN_IMAGE"), "use_case");

        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
        request.Headers.TryAddWithoutValidation("x-tts-access-token", _config.AccessToken);
        using var response = await Http.SendAsync(request, cancellationToken);
        string text = await response.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(text);
        JsonElement root = doc.RootElement;
        int code = root.TryGetProperty("code", out var c) ? c.GetInt32() : -1;
        if (code != 0 || !root.TryGetProperty("data", out var data) || !data.TryGetProperty("uri", out var uri))
            throw new InvalidOperationException("Tải ảnh lên TikTok Shop thất bại: " + text);
        return uri.GetString() ?? "";
    }

    /// <summary>
    /// POST /product/202309/products — creates a product. TikTok requires a
    /// leaf category id and at least one uploaded main image; the caller
    /// supplies both (category from the Settings/TikTok tab, image from the
    /// product's ImagePath, uploaded first). Returns the TikTok product id.
    /// </summary>
    public async Task<string> CreateProductAsync(string title, string description, string categoryId, List<string> imageUris, decimal price, int stock, string warehouseId, CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            title,
            description,
            category_id = categoryId,
            main_images = imageUris.Select(u => new { uri = u }).ToList(),
            skus = new[]
            {
                new
                {
                    price = new { amount = price.ToString("0", System.Globalization.CultureInfo.InvariantCulture), currency = "VND" },
                    inventory = new[] { new { warehouse_id = warehouseId, quantity = stock } }
                }
            },
            package_dimensions = new { length = "10", width = "10", height = "10", unit = "CENTIMETER" },
            package_weight = new { value = "100", unit = "GRAM" }
        };
        string body = JsonSerializer.Serialize(payload);
        JsonElement data = await SendSignedAsync(HttpMethod.Post, "/product/202309/products", body, shopScoped: true, cancellationToken);
        return data.TryGetProperty("product_id", out var pid) ? pid.GetString() ?? "" : "";
    }
}
