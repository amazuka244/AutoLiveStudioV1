namespace AutoLiveStudioV1.Models;

public sealed class Product
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public string Description { get; set; } = "";
    public string FrequentlyAskedQuestions { get; set; } = "";
    public override string ToString() => $"{Name} - {Price:N0} VND";
}
