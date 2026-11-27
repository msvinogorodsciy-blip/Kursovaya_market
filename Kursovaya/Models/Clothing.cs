using System;
using Kursovaya.Interfaces;

namespace Kursovaya.Models;

public class Clothing : Product, IStockTracked
{
    private int _stockQuantity;

    public string Size { get; set; } = "M";
    public string Material { get; set; } = string.Empty;

    public int StockQuantity
    {
        get => _stockQuantity;
        set => _stockQuantity = value < 0
            ? throw new ArgumentOutOfRangeException(nameof(StockQuantity), "Залишок не може бути від'ємним.")
            : value;
    }

    public override string ProductType => "Одяг";

    public bool IsLowStock(int threshold = 5) => StockQuantity <= threshold;

    public override decimal CalculateFinalPrice()
    {
        var discounted = Price * (decimal)(1 - DiscountPercent / 100.0);
        return Math.Round(discounted, 2);
    }
}