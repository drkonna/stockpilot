namespace StockPilot.Api.Models;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    // Navigation property: the "many" side of the relationship
    public List<Product> Products { get; set; } = new();
}