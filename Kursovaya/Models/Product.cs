using System;
using System.Text.Json.Serialization;

namespace Kursovaya.Models;
// ШІ: Google Gemini – синтаксис атрибутів поліморфної серіалізації. Змінено: додано власну валідацію ціни та знижки
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(Electronics), "electronics")]
[JsonDerivedType(typeof(Clothing), "clothing")]
[JsonDerivedType(typeof(DigitalGoods), "digital")]
public abstract class Product
{
    private decimal _price;
    private double _discountPercent;

    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public int SupplierId { get; set; }

    public decimal Price
    {
        get => _price;
        set
        {
            if (value <= 0)
                throw new ArgumentOutOfRangeException(nameof(Price), "Ціна товару має бути більшою за 0.");
            _price = value;
        }
    }

    public double DiscountPercent
    {
        get => _discountPercent;
        set
        {
            if (value < 0 || value > 90)
                throw new ArgumentOutOfRangeException(nameof(DiscountPercent), "Знижка має бути в межах від 0 до 90%.");
            _discountPercent = value;
        }
    }

    [JsonIgnore]
    public abstract string ProductType { get; }

    [JsonIgnore]
    public decimal FinalPrice => CalculateFinalPrice();

    [JsonIgnore]
    public string StockInfo => this is Interfaces.IStockTracked tracked 
        ? $"{tracked.StockQuantity} шт." 
        : "Необмежено";

    public abstract decimal CalculateFinalPrice();
}