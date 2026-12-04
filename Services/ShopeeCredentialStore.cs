using AutoLiveStudioV1.Data;

namespace AutoLiveStudioV1.Services;

/// <summary>
/// Stores the Shopee Open Platform credentials in AppSettings, each value
/// DPAPI-encrypted via <see cref="TikTokCredentialStore"/> helpers (same
/// protection as the TikTok Shop credentials). Nothing is kept in plain
/// text and nothing is written to logs.
/// </summary>
public static class ShopeeCredentialStore
{
    private const string Prefix = "Shopee.";
    private static readonly string[] Keys = { "PartnerId", "PartnerKey", "ShopId", "AccessToken", "RefreshToken" };

    public static void Save(AppDatabase database, ShopeeConfig config)
    {
        database.SetSetting(Prefix + "PartnerId", TikTokCredentialStore.ProtectValue(config.PartnerId.ToString()));
        database.SetSetting(Prefix + "PartnerKey", TikTokCredentialStore.ProtectValue(config.PartnerKey));
        database.SetSetting(Prefix + "ShopId", TikTokCredentialStore.ProtectValue(config.ShopId.ToString()));
        database.SetSetting(Prefix + "AccessToken", TikTokCredentialStore.ProtectValue(config.AccessToken));
        database.SetSetting(Prefix + "RefreshToken", TikTokCredentialStore.ProtectValue(config.RefreshToken));
    }

    public static ShopeeConfig Load(AppDatabase database) => new()
    {
        PartnerId = long.TryParse(TikTokCredentialStore.UnprotectValue(database.GetSetting(Prefix + "PartnerId")), out var p) ? p : 0,
        PartnerKey = TikTokCredentialStore.UnprotectValue(database.GetSetting(Prefix + "PartnerKey")),
        ShopId = long.TryParse(TikTokCredentialStore.UnprotectValue(database.GetSetting(Prefix + "ShopId")), out var s) ? s : 0,
        AccessToken = TikTokCredentialStore.UnprotectValue(database.GetSetting(Prefix + "AccessToken")),
        RefreshToken = TikTokCredentialStore.UnprotectValue(database.GetSetting(Prefix + "RefreshToken"))
    };

    public static void Clear(AppDatabase database)
    {
        foreach (string key in Keys) database.SetSetting(Prefix + key, "");
    }
}
