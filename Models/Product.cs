namespace AutoLiveStudioV1.Models;

public sealed class Product
{
    public long Id { get; set; }
    /// <summary>Product code / SKU (G4). Unique when non-empty.</summary>
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    /// <summary>Promotional price; 0 means no promotion (G4).</summary>
    public decimal SalePrice { get; set; }
    public string Description { get; set; } = "";
    /// <summary>Key selling points / highlights (G4).</summary>
    public string Highlights { get; set; } = "";
    /// <summary>Colour / size variants, free text (G4).</summary>
    public string Variants { get; set; } = "";
    public string FrequentlyAskedQuestions { get; set; } = "";
    /// <summary>Local path of the product image (G4). The file itself is not stored in SQLite.</summary>
    public string ImagePath { get; set; } = "";
    /// <summary>Local path of the product video (G4).</summary>
    public string VideoPath { get; set; } = "";
    /// <summary>Shop / product URL, if any (G4).</summary>
    public string ProductUrl { get; set; } = "";
    /// <summary>ProductStatus value stored as text: "Active" or "Inactive" (G4-07).</summary>
    public string Status { get; set; } = ProductStatus.Active;

    /// <summary>Price actually shown/charged: sale price when set, otherwise list price.</summary>
    public decimal EffectivePrice => SalePrice > 0 && SalePrice < Price ? SalePrice : Price;

    public string StatusDisplay => Status == ProductStatus.Inactive ? "Ngừng bán" : "Đang bán";

    public override string ToString() => $"{Name} - {EffectivePrice:N0} VND";
}

/// <summary>Product status values stored in the Products.Status column.</summary>
public static class ProductStatus
{
    public const string Active = "Active";
    public const string Inactive = "Inactive";
}
