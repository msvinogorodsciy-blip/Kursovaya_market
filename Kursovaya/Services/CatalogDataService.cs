using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Kursovaya.Exceptions;
using Kursovaya.Interfaces;
using Kursovaya.Models;
using Microsoft.Extensions.Logging;

namespace Kursovaya.Services;

public class CatalogContainer
{
    public List<Category> Categories { get; set; } = new();
    public List<Supplier> Suppliers { get; set; } = new();
    public List<Product> Products { get; set; } = new();
}

public class CatalogDataService
{
    private readonly ILogger<CatalogDataService> _logger;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public CatalogDataService(ILogger<CatalogDataService> logger)
    {
        _logger = logger;
    }

    public async Task ExportToJsonAsync(string filePath, CatalogContainer data, CancellationToken token = default)
    {
        try
        {
            await using var stream = File.Create(filePath);
            await JsonSerializer.SerializeAsync(stream, data, _jsonOptions, token);
            _logger.LogInformation("Каталог експортовано у JSON: {Path} ({Count} товарів)", filePath, data.Products.Count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Помилка експорту JSON у файл {Path}", filePath);
            throw new InvalidCatalogDataException("Не вдалося зберегти каталог у JSON.", ex);
        }
    }

    public async Task<CatalogContainer> ImportFromJsonAsync(string filePath, CancellationToken token = default)
    {
        try
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException("Файл каталогу не знайдено.", filePath);

            await using var stream = File.OpenRead(filePath);
            var container = await JsonSerializer.DeserializeAsync<CatalogContainer>(stream, _jsonOptions, token);

            if (container == null || container.Products == null)
                throw new InvalidCatalogDataException("Файл має некоректну структуру або порожній.");

            var skuSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var product in container.Products)
            {
                if (string.IsNullOrWhiteSpace(product.Sku) || !skuSet.Add(product.Sku))
                    throw new DuplicateSkuException(product.Sku);
            }

            _logger.LogInformation("Успішно імпортовано {Count} товарів з {Path}", container.Products.Count, filePath);
            return container;
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Пошкоджений JSON-файл: {Path}", filePath);
            throw new InvalidCatalogDataException("Помилка формату JSON: файл пошкоджено.", ex);
        }
    }

    public async Task ExportCategoryPriceListToXmlAsync(
        string filePath,
        Category category,
        IEnumerable<Product> products,
        CancellationToken token = default)
    {
        await Task.Run(() =>
        {
            token.ThrowIfCancellationRequested();

            var doc = new XDocument(
                new XDeclaration("1.0", "utf-8", "yes"),
                new XElement("PriceList",
                    new XAttribute("Category", category.Name),
                    new XAttribute("GeneratedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),
                    products.Select(p =>
                    {
                        var el = new XElement("Product",
                            new XAttribute("Sku", p.Sku),
                            new XAttribute("Type", p.ProductType),
                            new XElement("Name", p.Name),
                            new XElement("BasePrice", p.Price),
                            new XElement("DiscountPercent", p.DiscountPercent),
                            new XElement("FinalPrice", p.CalculateFinalPrice())
                        );

                        if (p is IStockTracked tracked)
                            el.Add(new XElement("StockQuantity", tracked.StockQuantity));

                        return el;
                    })
                )
            );

            doc.Save(filePath);
            _logger.LogInformation("XML прайс-лист категорії '{Category}' збережено у {Path}", category.Name, filePath);
        }, token);
    }

    public CatalogContainer GenerateSampleCatalog(int productCount)
    {
        var categories = new List<Category>
        {
            new() { Id = 1, Name = "Смартфони та гаджети", Description = "Мобільні пристрої" },
            new() { Id = 2, Name = "Ноутбуки та ПК", Description = "Комп'ютерна техніка" },
            new() { Id = 3, Name = "Чоловічий та жіночий одяг", Description = "Повсякденний одяг" },
            new() { Id = 4, Name = "Програмне забезпечення", Description = "Ліцензії та підписки" }
        };

        var suppliers = new List<Supplier>
        {
            new() { Id = 1, CompanyName = "TechDistribute UA", ContactEmail = "sales@techdist.ua", Country = "Україна" },
            new() { Id = 2, CompanyName = "EuroFashion Group", ContactEmail = "b2b@eurofashion.eu", Country = "Польща" },
            new() { Id = 3, CompanyName = "CloudSoft Global", ContactEmail = "partners@cloudsoft.io", Country = "США" }
        };

        var random = new Random(42);
        var products = new List<Product>(productCount);

        for (int i = 1; i <= productCount; i++)
        {
            int mod = i % 3;
            if (mod == 0)
            {
                products.Add(new Electronics
                {
                    Sku = $"EL-{i:D6}",
                    Name = $"Смартфон Модель X{i}",
                    CategoryId = (i % 2) + 1,
                    SupplierId = 1,
                    Price = random.Next(3500, 45000),
                    DiscountPercent = random.Next(0, 25),
                    WarrantyMonths = 12,
                    EcoTax = 50m,
                    StockQuantity = random.Next(0, 50)
                });
            }
            else if (mod == 1)
            {
                products.Add(new Clothing
                {
                    Sku = $"CL-{i:D6}",
                    Name = $"Куртка демісезонна арт. {i}",
                    CategoryId = 3,
                    SupplierId = 2,
                    Price = random.Next(800, 7500),
                    DiscountPercent = random.Next(0, 40),
                    Size = i % 2 == 0 ? "L" : "M",
                    Material = "Бавовна / Поліестер",
                    StockQuantity = random.Next(0, 30)
                });
            }
            else
            {
                products.Add(new DigitalGoods
                {
                    Sku = $"DG-{i:D6}",
                    Name = $"Ліцензія ПЗ Pro Pack v{i}",
                    CategoryId = 4,
                    SupplierId = 3,
                    Price = random.Next(400, 12000),
                    DiscountPercent = random.Next(0, 50),
                    DownloadUrl = $"https://cdn.store.local/pkg/{i}",
                    FileSizeMb = Math.Round(random.NextDouble() * 500 + 10, 1)
                });
            }
        }

        return new CatalogContainer
        {
            Categories = categories,
            Suppliers = suppliers,
            Products = products
        };
    }
}