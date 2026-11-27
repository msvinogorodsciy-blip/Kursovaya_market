using System;

namespace Kursovaya.Models;

public class DigitalGoods : Product
{
    public string DownloadUrl { get; set; } = string.Empty;
    public double FileSizeMb { get; set; }

    public override string ProductType => "Цифровий товар";

    public override decimal CalculateFinalPrice()
    {
        var discounted = Price * (decimal)(1 - DiscountPercent / 100.0);
        return Math.Round(discounted, 2);
    }
}