namespace Kursovaya.Interfaces;

public interface IStockTracked
{
    int StockQuantity { get; set; }
    bool IsLowStock(int threshold = 5);
}