using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using Kursovaya.Exceptions;
using Kursovaya.Interfaces;
using Kursovaya.Models;
using Kursovaya.Services;
using Microsoft.Extensions.Logging;
using ReactiveUI;

namespace Kursovaya.ViewModels;

public class MainViewModel : ViewModelBase
{
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<MainViewModel> _logger;
    private readonly CatalogDataService _dataService;
    private readonly CatalogProcessingService _processingService;

    private List<Product> _allProducts = new();
    private CancellationTokenSource? _cts;

    public ObservableCollection<Product> FilteredProducts { get; } = new();
    public ObservableCollection<Category> Categories { get; } = new();
    public ObservableCollection<Supplier> Suppliers { get; } = new();

    public List<string> ProductTypes { get; } = new() { "Електроніка", "Одяг", "Цифровий товар" };
    public List<string> SortOptions { get; } = new() { "Без сортування", "Ціна: за зростанням", "Ціна: за спаданням", "Залишок: за зростанням" };

    private string _searchQuery = string.Empty;
    public string SearchQuery
    {
        get => _searchQuery;
        set { this.RaiseAndSetIfChanged(ref _searchQuery, value); ApplyFilters(); }
    }

    private Category? _filterCategory;
    public Category? FilterCategory
    {
        get => _filterCategory;
        set { this.RaiseAndSetIfChanged(ref _filterCategory, value); ApplyFilters(); }
    }

    private string _minPriceText = string.Empty;
    public string MinPriceText
    {
        get => _minPriceText;
        set { this.RaiseAndSetIfChanged(ref _minPriceText, value); ApplyFilters(); }
    }

    private string _maxPriceText = string.Empty;
    public string MaxPriceText
    {
        get => _maxPriceText;
        set { this.RaiseAndSetIfChanged(ref _maxPriceText, value); ApplyFilters(); }
    }

    private string _selectedSort = "Без сортування";
    public string SelectedSort
    {
        get => _selectedSort;
        set { this.RaiseAndSetIfChanged(ref _selectedSort, value); ApplyFilters(); }
    }

    private Product? _selectedProduct;
    public Product? SelectedProduct
    {
        get => _selectedProduct;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedProduct, value);
            if (value != null) LoadProductToForm(value);
        }
    }

    private string _formType = "Електроніка";
    public string FormType { get => _formType; set => this.RaiseAndSetIfChanged(ref _formType, value); }

    private string _formSku = string.Empty;
    public string FormSku { get => _formSku; set => this.RaiseAndSetIfChanged(ref _formSku, value); }

    private string _formName = string.Empty;
    public string FormName { get => _formName; set => this.RaiseAndSetIfChanged(ref _formName, value); }

    private string _formPrice = "1000";
    public string FormPrice { get => _formPrice; set => this.RaiseAndSetIfChanged(ref _formPrice, value); }

    private string _formDiscount = "0";
    public string FormDiscount { get => _formDiscount; set => this.RaiseAndSetIfChanged(ref _formDiscount, value); }

    private string _formStock = "10";
    public string FormStock { get => _formStock; set => this.RaiseAndSetIfChanged(ref _formStock, value); }

    private Category? _formCategory;
    public Category? FormCategory { get => _formCategory; set => this.RaiseAndSetIfChanged(ref _formCategory, value); }

    private Supplier? _formSupplier;
    public Supplier? FormSupplier { get => _formSupplier; set => this.RaiseAndSetIfChanged(ref _formSupplier, value); }

    private string _newCategoryName = string.Empty;
    public string NewCategoryName { get => _newCategoryName; set => this.RaiseAndSetIfChanged(ref _newCategoryName, value); }

    private string _newCategoryDesc = string.Empty;
    public string NewCategoryDesc { get => _newCategoryDesc; set => this.RaiseAndSetIfChanged(ref _newCategoryDesc, value); }

    private Category? _selectedCategoryItem;
    public Category? SelectedCategoryItem
    {
        get => _selectedCategoryItem;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedCategoryItem, value);
            if (value != null)
            {
                NewCategoryName = value.Name;
                NewCategoryDesc = value.Description;
            }
        }
    }

    private string _newSupplierName = string.Empty;
    public string NewSupplierName { get => _newSupplierName; set => this.RaiseAndSetIfChanged(ref _newSupplierName, value); }

    private string _newSupplierEmail = string.Empty;
    public string NewSupplierEmail { get => _newSupplierEmail; set => this.RaiseAndSetIfChanged(ref _newSupplierEmail, value); }

    private string _newSupplierCountry = string.Empty;
    public string NewSupplierCountry { get => _newSupplierCountry; set => this.RaiseAndSetIfChanged(ref _newSupplierCountry, value); }

    private Supplier? _selectedSupplierItem;
    public Supplier? SelectedSupplierItem
    {
        get => _selectedSupplierItem;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedSupplierItem, value);
            if (value != null)
            {
                NewSupplierName = value.CompanyName;
                NewSupplierEmail = value.ContactEmail;
                NewSupplierCountry = value.Country;
            }
        }
    }

    private string _repricePercent = "10";
    public string RepricePercent { get => _repricePercent; set => this.RaiseAndSetIfChanged(ref _repricePercent, value); }

    private double _progressValue;
    public double ProgressValue { get => _progressValue; set => this.RaiseAndSetIfChanged(ref _progressValue, value); }

    private bool _isBusy;
    public bool IsBusy { get => _isBusy; set => this.RaiseAndSetIfChanged(ref _isBusy, value); }

    private string _statusMessage = "Готово до роботи.";
    public string StatusMessage { get => _statusMessage; set => this.RaiseAndSetIfChanged(ref _statusMessage, value); }

    public ReactiveCommand<Unit, Unit> AddProductCommand { get; }
    public ReactiveCommand<Unit, Unit> UpdateProductCommand { get; }
    public ReactiveCommand<Unit, Unit> DeleteProductCommand { get; }
    public ReactiveCommand<Unit, Unit> ResetFiltersCommand { get; }
    public ReactiveCommand<Unit, Unit> Generate60Command { get; }
    public ReactiveCommand<Unit, Unit> Generate10000Command { get; }
    public ReactiveCommand<Unit, Unit> ExportJsonCommand { get; }
    public ReactiveCommand<Unit, Unit> ImportJsonCommand { get; }
    public ReactiveCommand<Unit, Unit> ExportXmlCommand { get; }
    public ReactiveCommand<Unit, Unit> RunBenchmarkCommand { get; }
    public ReactiveCommand<Unit, Unit> FindLowStockCommand { get; }
    public ReactiveCommand<Unit, Unit> CancelOperationCommand { get; }
    public ReactiveCommand<Unit, Unit> AddCategoryCommand { get; }
    public ReactiveCommand<Unit, Unit> UpdateCategoryCommand { get; }
    public ReactiveCommand<Unit, Unit> DeleteCategoryCommand { get; }
    public ReactiveCommand<Unit, Unit> AddSupplierCommand { get; }
    public ReactiveCommand<Unit, Unit> UpdateSupplierCommand { get; }
    public ReactiveCommand<Unit, Unit> DeleteSupplierCommand { get; }

    public MainViewModel()
    {
        Directory.CreateDirectory("Data");
        Directory.CreateDirectory("logs");

        _loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.AddFile("logs/catalog-{Date}.log");
        });

        _logger = _loggerFactory.CreateLogger<MainViewModel>();
        _dataService = new CatalogDataService(_loggerFactory.CreateLogger<CatalogDataService>());
        _processingService = new CatalogProcessingService(_loggerFactory.CreateLogger<CatalogProcessingService>());

        AddProductCommand = ReactiveCommand.Create(AddProduct);
        UpdateProductCommand = ReactiveCommand.Create(UpdateProduct);
        DeleteProductCommand = ReactiveCommand.Create(DeleteProduct);
        ResetFiltersCommand = ReactiveCommand.Create(ResetFilters);

        Generate60Command = ReactiveCommand.CreateFromTask(() => GenerateDataAsync(60));
        Generate10000Command = ReactiveCommand.CreateFromTask(() => GenerateDataAsync(10000));
        ExportJsonCommand = ReactiveCommand.CreateFromTask(ExportJsonAsync);
        ImportJsonCommand = ReactiveCommand.CreateFromTask(ImportJsonAsync);
        ExportXmlCommand = ReactiveCommand.CreateFromTask(ExportXmlAsync);
        RunBenchmarkCommand = ReactiveCommand.CreateFromTask(RunBenchmarkAsync);
        FindLowStockCommand = ReactiveCommand.CreateFromTask(FindLowStockAsync);
        CancelOperationCommand = ReactiveCommand.Create(() => _cts?.Cancel());

        AddCategoryCommand = ReactiveCommand.Create(AddCategory);
        UpdateCategoryCommand = ReactiveCommand.Create(UpdateCategory);
        DeleteCategoryCommand = ReactiveCommand.Create(DeleteCategory);
        AddSupplierCommand = ReactiveCommand.Create(AddSupplier);
        UpdateSupplierCommand = ReactiveCommand.Create(UpdateSupplier);
        DeleteSupplierCommand = ReactiveCommand.Create(DeleteSupplier);

        LoadContainer(_dataService.GenerateSampleCatalog(60));
    }

    private void LoadContainer(CatalogContainer container)
    {
        Categories.Clear();
        foreach (var c in container.Categories) Categories.Add(c);

        Suppliers.Clear();
        foreach (var s in container.Suppliers) Suppliers.Add(s);

        FormCategory = Categories.FirstOrDefault();
        FormSupplier = Suppliers.FirstOrDefault();

        _allProducts = container.Products;
        ApplyFilters();
    }

    private void LoadProductToForm(Product p)
    {
        FormType = p.ProductType;
        FormSku = p.Sku;
        FormName = p.Name;
        FormPrice = p.Price.ToString();
        FormDiscount = p.DiscountPercent.ToString();
        FormStock = p is IStockTracked st ? st.StockQuantity.ToString() : "0";
        FormCategory = Categories.FirstOrDefault(c => c.Id == p.CategoryId) ?? Categories.FirstOrDefault();
        FormSupplier = Suppliers.FirstOrDefault(s => s.Id == p.SupplierId) ?? Suppliers.FirstOrDefault();
    }

    private Product BuildProductFromForm()
    {
        if (string.IsNullOrWhiteSpace(FormSku))
            throw new ArgumentException("Артикул (SKU) не може бути порожнім.");
        if (string.IsNullOrWhiteSpace(FormName))
            throw new ArgumentException("Назва товару не може бути порожньою.");
        if (!decimal.TryParse(FormPrice.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var price))
            throw new ArgumentException("Некоректний формат ціни.");
        if (!double.TryParse(FormDiscount.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var discount))
            throw new ArgumentException("Некоректний формат знижки.");
        if (!int.TryParse(FormStock, out var stock))
            stock = 0;

        int catId = FormCategory?.Id ?? 1;
        int supId = FormSupplier?.Id ?? 1;

        return FormType switch
        {
            "Одяг" => new Clothing
            {
                Sku = FormSku.Trim(),
                Name = FormName.Trim(),
                Price = price,
                DiscountPercent = discount,
                CategoryId = catId,
                SupplierId = supId,
                StockQuantity = stock
            },
            "Цифровий товар" => new DigitalGoods
            {
                Sku = FormSku.Trim(),
                Name = FormName.Trim(),
                Price = price,
                DiscountPercent = discount,
                CategoryId = catId,
                SupplierId = supId,
                DownloadUrl = "https://store.local/download",
                FileSizeMb = 120.5
            },
            _ => new Electronics
            {
                Sku = FormSku.Trim(),
                Name = FormName.Trim(),
                Price = price,
                DiscountPercent = discount,
                CategoryId = catId,
                SupplierId = supId,
                StockQuantity = stock
            }
        };
    }

    private void AddProduct()
    {
        try
        {
            var product = BuildProductFromForm();
            if (_allProducts.Any(p => p.Sku.Equals(product.Sku, StringComparison.OrdinalIgnoreCase)))
                throw new DuplicateSkuException(product.Sku);

            _allProducts.Insert(0, product);
            ApplyFilters();
            StatusMessage = $"Додано товар: {product.Sku} ({product.Name})";
            _logger.LogInformation("Додано товар {Sku}", product.Sku);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Помилка валідації: {ex.Message}";
            _logger.LogWarning(ex, "Помилка додавання товару");
        }
    }

    private void UpdateProduct()
    {
        if (SelectedProduct == null)
        {
            StatusMessage = "Оберіть товар у таблиці для редагування.";
            return;
        }

        try
        {
            var updated = BuildProductFromForm();
            if (!updated.Sku.Equals(SelectedProduct.Sku, StringComparison.OrdinalIgnoreCase) &&
                _allProducts.Any(p => p.Sku.Equals(updated.Sku, StringComparison.OrdinalIgnoreCase)))
            {
                throw new DuplicateSkuException(updated.Sku);
            }

            int idx = _allProducts.IndexOf(SelectedProduct);
            if (idx >= 0)
            {
                _allProducts[idx] = updated;
                ApplyFilters();
                StatusMessage = $"Оновлено товар: {updated.Sku}";
                _logger.LogInformation("Оновлено товар {Sku}", updated.Sku);
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Помилка оновлення: {ex.Message}";
            _logger.LogWarning(ex, "Помилка оновлення товару");
        }
    }

    private void DeleteProduct()
    {
        if (SelectedProduct == null)
        {
            StatusMessage = "Оберіть товар для видалення.";
            return;
        }

        string sku = SelectedProduct.Sku;
        _allProducts.Remove(SelectedProduct);
        SelectedProduct = null;
        ApplyFilters();
        StatusMessage = $"Видалено товар: {sku}";
        _logger.LogInformation("Видалено товар {Sku}", sku);
    }

    private void ResetFilters()
    {
        SearchQuery = string.Empty;
        FilterCategory = null;
        MinPriceText = string.Empty;
        MaxPriceText = string.Empty;
        SelectedSort = "Без сортування";
        ApplyFilters();
    }

    private void ApplyFilters()
    {
        IEnumerable<Product> query = _allProducts;

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            string s = SearchQuery.Trim();
            query = query.Where(p =>
                p.Name.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                p.Sku.Contains(s, StringComparison.OrdinalIgnoreCase));
        }

        if (FilterCategory != null)
            query = query.Where(p => p.CategoryId == FilterCategory.Id);

        if (decimal.TryParse(MinPriceText, out var minP))
            query = query.Where(p => p.FinalPrice >= minP);

        if (decimal.TryParse(MaxPriceText, out var maxP))
            query = query.Where(p => p.FinalPrice <= maxP);

        query = SelectedSort switch
        {
            "Ціна: за зростанням" => query.OrderBy(p => p.FinalPrice),
            "Ціна: за спаданням" => query.OrderByDescending(p => p.FinalPrice),
            "Залишок: за зростанням" => query.OrderBy(p => p is IStockTracked st ? st.StockQuantity : int.MaxValue),
            _ => query
        };

        var list = query.Take(1000).ToList();
        FilteredProducts.Clear();
        foreach (var item in list)
            FilteredProducts.Add(item);
    }

    private async Task GenerateDataAsync(int count)
    {
        IsBusy = true;
        ProgressValue = 30;
        StatusMessage = $"Генерація каталогу на {count} позицій у фоновому потоці...";

        try
        {
            var container = await Task.Run(() => _dataService.GenerateSampleCatalog(count));
            Dispatcher.UIThread.Post(() =>
            {
                LoadContainer(container);
                ProgressValue = 100;
                StatusMessage = $"Згенеровано каталог: {count} товарів (у таблиці показано перші {FilteredProducts.Count}).";
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Помилка під час генерації тестових даних ({Count})", count);
            Dispatcher.UIThread.Post(() =>
            {
                ProgressValue = 0;
                StatusMessage = $"Помилка генерації даних: {ex.Message}";
            });
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ExportJsonAsync()
    {
        string path = Path.Combine("Data", "catalog.json");
        try
        {
            IsBusy = true;
            var container = new CatalogContainer
            {
                Categories = Categories.ToList(),
                Suppliers = Suppliers.ToList(),
                Products = _allProducts
            };
            await _dataService.ExportToJsonAsync(path, container);
            StatusMessage = $"Каталог ({_allProducts.Count} шт.) збережено у {Path.GetFullPath(path)}";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Помилка експорту JSON");
            StatusMessage = $"Помилка експорту JSON: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ImportJsonAsync()
    {
        string path = Path.Combine("Data", "catalog.json");
        try
        {
            IsBusy = true;
            var container = await _dataService.ImportFromJsonAsync(path);
            Dispatcher.UIThread.Post(() =>
            {
                LoadContainer(container);
                StatusMessage = $"Імпортовано {container.Products.Count} товарів із {path}";
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Помилка імпорту JSON");
            StatusMessage = $"Помилка імпорту JSON: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ExportXmlAsync()
    {
        var category = FilterCategory ?? Categories.FirstOrDefault();
        if (category == null)
        {
            StatusMessage = "Немає категорії для експорту прайс-листа.";
            return;
        }

        string path = Path.Combine("Data", $"pricelist_cat_{category.Id}.xml");
        try
        {
            IsBusy = true;
            var catProducts = _allProducts.Where(p => p.CategoryId == category.Id).ToList();
            await _dataService.ExportCategoryPriceListToXmlAsync(path, category, catProducts);
            StatusMessage = $"XML прайс-лист категорії '{category.Name}' ({catProducts.Count} товарів) збережено у {path}";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Помилка експорту XML");
            StatusMessage = $"Помилка експорту XML: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RunBenchmarkAsync()
    {
        if (!decimal.TryParse(RepricePercent.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var pct))
            pct = 10m;

        _cts = new CancellationTokenSource();
        IsBusy = true;
        ProgressValue = 0;
        StatusMessage = $"Виконується серія з 5 прогонів порівняння T1 / Tn ({_allProducts.Count} товарів)...";

        var progress = new Progress<double>(val =>
        {
            Dispatcher.UIThread.Post(() => ProgressValue = val);
        });

        try
        {
            var result = await _processingService.RunRepriceBenchmarkAsync(_allProducts, pct, 5, progress, _cts.Token);
            Dispatcher.UIThread.Post(() =>
            {
                ApplyFilters();
                ProgressValue = 100;
                StatusMessage = $"Бенчмарк ({result.RunsCount} прогонів, {result.ProcessedCount} товарів): сер. T1 = {result.AvgSingleThreadMs} мс, сер. Tn ({Environment.ProcessorCount} потоків) = {result.AvgMultiThreadMs} мс, S = {result.Speedup} (ціни відновлено)";
            });
        }
        catch (OperationCanceledException)
        {
            Dispatcher.UIThread.Post(() =>
            {
                ProgressValue = 0;
                StatusMessage = "Операцію переоцінки скасовано користувачем (початкові ціни збережено).";
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Помилка під час виконання бенчмарку переоцінки");
            Dispatcher.UIThread.Post(() =>
            {
                ProgressValue = 0;
                StatusMessage = $"Помилка бенчмарку: {ex.Message}";
            });
        }
        finally
        {
            IsBusy = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private async Task FindLowStockAsync()
    {
        _cts = new CancellationTokenSource();
        IsBusy = true;
        StatusMessage = "Пошук товарів із низьким залишком (<= 5 шт.) у фонових потоках...";

        try
        {
            var lowStock = await _processingService.FindLowStockProductsAsync(_allProducts, 5, _cts.Token);
            Dispatcher.UIThread.Post(() =>
            {
                FilteredProducts.Clear();
                foreach (var item in lowStock.Take(1000))
                    FilteredProducts.Add(item);

                StatusMessage = $"Знайдено товарів із низьким залишком: {lowStock.Count} шт.";
            });
        }
        catch (OperationCanceledException)
        {
            Dispatcher.UIThread.Post(() =>
            {
                StatusMessage = "Пошук товарів із низьким залишком скасовано користувачем.";
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Помилка під час пошуку товарів із низьким залишком");
            Dispatcher.UIThread.Post(() =>
            {
                StatusMessage = $"Помилка пошуку низьких залишків: {ex.Message}";
            });
        }
        finally
        {
            IsBusy = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private void AddCategory()
    {
        if (string.IsNullOrWhiteSpace(NewCategoryName))
        {
            StatusMessage = "Помилка валідації: Назва категорії не може бути порожньою.";
            return;
        }

        int nextId = Categories.Any() ? Categories.Max(c => c.Id) + 1 : 1;
        var category = new Category
        {
            Id = nextId,
            Name = NewCategoryName.Trim(),
            Description = NewCategoryDesc.Trim()
        };
        Categories.Add(category);
        NewCategoryName = string.Empty;
        NewCategoryDesc = string.Empty;
        StatusMessage = $"Додано нову категорію: {category.Name}";
        _logger.LogInformation("Додано категорію {Id}: {Name}", category.Id, category.Name);
    }

    private void UpdateCategory()
    {
        if (SelectedCategoryItem == null)
        {
            StatusMessage = "Оберіть категорію зі списку для редагування.";
            return;
        }
        if (string.IsNullOrWhiteSpace(NewCategoryName))
        {
            StatusMessage = "Помилка валідації: Назва категорії не може бути порожньою.";
            return;
        }

        int idx = Categories.IndexOf(SelectedCategoryItem);
        if (idx >= 0)
        {
            var updated = new Category
            {
                Id = SelectedCategoryItem.Id,
                Name = NewCategoryName.Trim(),
                Description = NewCategoryDesc.Trim()
            };
            Categories[idx] = updated;
            SelectedCategoryItem = updated;
            StatusMessage = $"Оновлено категорію: {updated.Name}";
            _logger.LogInformation("Оновлено категорію {Id}: {Name}", updated.Id, updated.Name);
        }
    }

    private void DeleteCategory()
    {
        if (SelectedCategoryItem == null)
        {
            StatusMessage = "Оберіть категорію для видалення.";
            return;
        }

        int linkedCount = _allProducts.Count(p => p.CategoryId == SelectedCategoryItem.Id);
        if (linkedCount > 0)
        {
            StatusMessage = $"Неможливо видалити категорію «{SelectedCategoryItem.Name}»: до неї прив'язано {linkedCount} товарів.";
            _logger.LogWarning("Спроба видалення категорії {Id} із {Count} прив'язаними товарами заблокована", SelectedCategoryItem.Id, linkedCount);
            return;
        }

        string name = SelectedCategoryItem.Name;
        int id = SelectedCategoryItem.Id;
        Categories.Remove(SelectedCategoryItem);
        SelectedCategoryItem = null;
        NewCategoryName = string.Empty;
        NewCategoryDesc = string.Empty;
        StatusMessage = $"Категорію «{name}» видалено.";
        _logger.LogInformation("Видалено категорію {Id}: {Name}", id, name);
    }

    private void AddSupplier()
    {
        if (string.IsNullOrWhiteSpace(NewSupplierName))
        {
            StatusMessage = "Помилка валідації: Назва постачальника не може бути порожньою.";
            return;
        }

        int nextId = Suppliers.Any() ? Suppliers.Max(s => s.Id) + 1 : 1;
        var supplier = new Supplier
        {
            Id = nextId,
            CompanyName = NewSupplierName.Trim(),
            ContactEmail = NewSupplierEmail.Trim(),
            Country = NewSupplierCountry.Trim()
        };
        Suppliers.Add(supplier);
        NewSupplierName = string.Empty;
        NewSupplierEmail = string.Empty;
        NewSupplierCountry = string.Empty;
        StatusMessage = $"Додано нового постачальника: {supplier.CompanyName}";
        _logger.LogInformation("Додано постачальника {Id}: {Name}", supplier.Id, supplier.CompanyName);
    }

    private void UpdateSupplier()
    {
        if (SelectedSupplierItem == null)
        {
            StatusMessage = "Оберіть постачальника зі списку для редагування.";
            return;
        }
        if (string.IsNullOrWhiteSpace(NewSupplierName))
        {
            StatusMessage = "Помилка валідації: Назва постачальника не може бути порожньою.";
            return;
        }

        int idx = Suppliers.IndexOf(SelectedSupplierItem);
        if (idx >= 0)
        {
            var updated = new Supplier
            {
                Id = SelectedSupplierItem.Id,
                CompanyName = NewSupplierName.Trim(),
                ContactEmail = NewSupplierEmail.Trim(),
                Country = NewSupplierCountry.Trim()
            };
            Suppliers[idx] = updated;
            SelectedSupplierItem = updated;
            StatusMessage = $"Оновлено постачальника: {updated.CompanyName}";
            _logger.LogInformation("Оновлено постачальника {Id}: {Name}", updated.Id, updated.CompanyName);
        }
    }

    private void DeleteSupplier()
    {
        if (SelectedSupplierItem == null)
        {
            StatusMessage = "Оберіть постачальника для видалення.";
            return;
        }

        int linkedCount = _allProducts.Count(p => p.SupplierId == SelectedSupplierItem.Id);
        if (linkedCount > 0)
        {
            StatusMessage = $"Неможливо видалити постачальника «{SelectedSupplierItem.CompanyName}»: до нього прив'язано {linkedCount} товарів.";
            _logger.LogWarning("Спроба видалення постачальника {Id} із {Count} прив'язаними товарами заблокована", SelectedSupplierItem.Id, linkedCount);
            return;
        }

        string name = SelectedSupplierItem.CompanyName;
        int id = SelectedSupplierItem.Id;
        Suppliers.Remove(SelectedSupplierItem);
        SelectedSupplierItem = null;
        NewSupplierName = string.Empty;
        NewSupplierEmail = string.Empty;
        NewSupplierCountry = string.Empty;
        StatusMessage = $"Постачальника «{name}» видалено.";
        _logger.LogInformation("Видалено постачальника {Id}: {Name}", id, name);
    }
}
