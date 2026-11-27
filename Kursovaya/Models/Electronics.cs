using System;
using Kursovaya.Interfaces;

namespace Kursovaya.Models;

public class Electronics : Product, IStockTracked
{
    private int _stockQuantity;

    public int WarrantyMonths { get; set; } = 12;
    public decimal EcoTax { get; set; } = 50m;

    public int StockQuantity
    {
        get => _stockQuantity;
        set => _stockQuantity = value < 0
            ? throw new ArgumentOutOfRangeException(nameof(StockQuantity), "Залишок не може бути від'ємним.")
            : value;
    }

    public override string ProductType => "Електроніка";

    public bool IsLowStock(int threshold = 5) => StockQuantity <= threshold;

    public override decimal CalculateFinalPrice()
    {
        var discounted = Price * (decimal)(1 - DiscountPercent / 100.0);
        return Math.Round(discounted + EcoTax, 2);
    }
}