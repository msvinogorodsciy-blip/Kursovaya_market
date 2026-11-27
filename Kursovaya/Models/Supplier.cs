namespace Kursovaya.Models;

public class Supplier
{
    public int Id { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;

    public override string ToString() => CompanyName;
}