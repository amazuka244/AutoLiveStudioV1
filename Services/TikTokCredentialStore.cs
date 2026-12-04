using System.Security.Cryptography;
using System.Text;
using AutoLiveStudioV1.Data;

namespace AutoLiveStudioV1.Services;

/// <summary>
/// Stores the TikTok Shop credentials inside AppSettings, each value
/// encrypted with Windows DPAPI (ProtectedData, CurrentUser scope): the
/// values on disk are base64 ciphertext that only the same Windows user on
/// the same machine can decrypt. The app secret and tokens are NEVER kept
/// in plain text and NEVER written to logs.
/// </summary>
public static class TikTokCredentialStore
{
    private const string Prefix = "TikTok.";
    private static readonly string[] Keys = { "AppKey", "AppSecret", "AccessToken", "RefreshToken", "ShopCipher" };

    public static void Save(AppDatabase database, TikTokShopConfig config)
    {
        database.SetSetting(Prefix + "AppKey", Protect(config.AppKey));
        database.SetSetting(Prefix + "AppSecret", Protect(config.AppSecret));
        database.SetSetting(Prefix + "AccessToken", Protect(config.AccessToken));
        database.SetSetting(Prefix + "RefreshToken", Protect(config.RefreshToken));
        database.SetSetting(Prefix + "ShopCipher", Protect(config.ShopCipher));
    }

    public static TikTokShopConfig Load(AppDatabase database) => new()
    {
        AppKey = Unprotect(database.GetSetting(Prefix + "AppKey")),
        AppSecret = Unprotect(database.GetSetting(Prefix + "AppSecret")),
        AccessToken = Unprotect(database.GetSetting(Prefix + "AccessToken")),
        RefreshToken = Unprotect(database.GetSetting(Prefix + "RefreshToken")),
        ShopCipher = Unprotect(database.GetSetting(Prefix + "ShopCipher"))
    };

    public static void Clear(AppDatabase database)
    {
        foreach (string key in Keys) database.SetSetting(Prefix + key, "");
    }

    /// <summary>DPAPI-protect any single secret value (e.g. the Euler Stream sign key).</summary>
    public static string ProtectValue(string value) => Protect(value);

    /// <summary>Unprotect a value stored with <see cref="ProtectValue"/>.</summary>
    public static string UnprotectValue(string? stored) => Unprotect(stored);

    private static string Protect(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        byte[] encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(encrypted);
    }

    private static string Unprotect(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return "";
        try
        {
            byte[] plain = ProtectedData.Unprotect(Convert.FromBase64String(stored), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception)
        {
            // Stored by another user/machine or corrupted: treat as not set.
            return "";
        }
    }
}
