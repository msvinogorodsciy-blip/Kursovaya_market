using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kursovaya.Interfaces;
using Kursovaya.Models;
using Microsoft.Extensions.Logging;

namespace Kursovaya.Services;

public record RepriceBatchResult(
    double ElapsedMs,
    decimal TotalCatalogValue,
    decimal TotalDiscountSavings,
    int ProcessedCount);

public record BenchmarkResult(
    double AvgSingleThreadMs,
    double AvgMultiThreadMs,
    double Speedup,
    int RunsCount,
    int ProcessedCount,
    decimal FinalCatalogValue);

public class CatalogProcessingService
{
    private readonly ILogger<CatalogProcessingService> _logger;

    public CatalogProcessingService(ILogger<CatalogProcessingService> logger)
    {
        _logger = logger;
    }

    // ШІ: Google Gemini – шаблон синхронізації через SemaphoreSlim та CancellationToken. Змінено: реалізовано поділ на чанки, реальний підрахунок вартості каталогу та усереднений бенчмарк
    public async Task<RepriceBatchResult> BatchRepriceAsync(
        IList<Product> products,
        decimal percentageChange,
        int degreeOfParallelism,
        IProgress<double>? progress = null,
        CancellationToken token = default)
    {
        var sw = Stopwatch.StartNew();
        int total = products.Count;
        if (total == 0)
            return new RepriceBatchResult(0, 0m, 0m, 0);

        int processed = 0;
        int threads = Math.Max(1, degreeOfParallelism);
        int chunkSize = Math.Max(1, (int)Math.Ceiling((double)total / threads));
        var chunks = products.Chunk(chunkSize).ToList();

        using var semaphore = new SemaphoreSlim(1, 1);
        decimal totalCatalogValue = 0m;
        decimal totalDiscountSavings = 0m;

        var tasks = chunks.Select(chunk => Task.Run(async () =>
        {
            decimal localValue = 0m;
            decimal localSavings = 0m;

            foreach (var product in chunk)
            {
                token.ThrowIfCancellationRequested();

                decimal newPrice = Math.Round(product.Price * (1m + percentageChange / 100m), 2);
                if (newPrice < 1m) newPrice = 1m;
                product.Price = newPrice;
                
                decimal finalPrice = product.CalculateFinalPrice();
                localValue += finalPrice;
                if (product.Price > finalPrice)
                    localSavings += product.Price - finalPrice;
            }

            await semaphore.WaitAsync(token);
            try
            {
                totalCatalogValue += localValue;
                totalDiscountSavings += localSavings;
                processed += chunk.Length;
                progress?.Report((double)processed / total * 100.0);
            }
            finally
            {
                semaphore.Release();
            }
        }, token));

        await Task.WhenAll(tasks);
        sw.Stop();

        double elapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 3);
        _logger.LogInformation(
            "Пакетна переоцінка ({Change}%) завершена для {Count} товарів у {Threads} потоків за {Ms} мс. Вартість каталогу: {Value:F2} грн, знижки: {Savings:F2} грн.",
            percentageChange, total, threads, elapsedMs, totalCatalogValue, totalDiscountSavings);

        return new RepriceBatchResult(elapsedMs, totalCatalogValue, totalDiscountSavings, total);
    }

    public async Task<BenchmarkResult> RunRepriceBenchmarkAsync(
        IList<Product> products,
        decimal percentageChange,
        int runsCount = 5,
        IProgress<double>? progress = null,
        CancellationToken token = default)
    {
        if (products.Count == 0)
            return new BenchmarkResult(0, 0, 1.0, runsCount, 0, 0m);

        int safeRuns = Math.Max(1, runsCount);
        int threads = Environment.ProcessorCount;
        
        decimal[] originalPrices = products.Select(p => p.Price).ToArray();

        double totalT1 = 0;
        double totalTn = 0;
        decimal lastCatalogValue = 0m;

        try
        {
            await BatchRepriceAsync(products, percentageChange, 1, null, token);
            RestorePrices(products, originalPrices);

            for (int run = 0; run < safeRuns; run++)
            {
                token.ThrowIfCancellationRequested();
                
                RestorePrices(products, originalPrices);
                var singleRes = await BatchRepriceAsync(products, percentageChange, 1, null, token);
                totalT1 += singleRes.ElapsedMs;
                
                RestorePrices(products, originalPrices);
                var multiRes = await BatchRepriceAsync(products, percentageChange, threads, null, token);
                totalTn += multiRes.ElapsedMs;
                lastCatalogValue = multiRes.TotalCatalogValue;

                progress?.Report((double)(run + 1) / safeRuns * 100.0);
            }
        }
        finally
        {
            RestorePrices(products, originalPrices);
        }

        double avgT1 = Math.Round(totalT1 / safeRuns, 2);
        double avgTn = Math.Round(totalTn / safeRuns, 2);
        double speedup = avgTn > 0 ? Math.Round(avgT1 / avgTn, 2) : 1.0;

        _logger.LogInformation(
            "Бенчмарк переоцінки ({Runs} прогонів, {Count} товарів): середній T1={T1} мс, середній Tn ({Threads} потоків)={Tn} мс, прискорення S={S}, контрольна сума={Sum:F2} грн.",
            safeRuns, products.Count, avgT1, threads, avgTn, speedup, lastCatalogValue);

        return new BenchmarkResult(avgT1, avgTn, speedup, safeRuns, products.Count, lastCatalogValue);
    }

    private static void RestorePrices(IList<Product> products, decimal[] originalPrices)
    {
        for (int i = 0; i < products.Count; i++)
            products[i].Price = originalPrices[i];
    }

    public async Task<List<Product>> FindLowStockProductsAsync(
        IEnumerable<Product> products,
        int threshold = 5,
        CancellationToken token = default)
    {
        var results = new List<Product>();
        using var semaphore = new SemaphoreSlim(1, 1);
        var chunks = products.Chunk(500);

        var tasks = chunks.Select(chunk => Task.Run(async () =>
        {
            var localMatches = new List<Product>();
            foreach (var p in chunk)
            {
                token.ThrowIfCancellationRequested();
                if (p is IStockTracked tracked && tracked.IsLowStock(threshold))
                {
                    localMatches.Add(p);
                }
            }

            if (localMatches.Count > 0)
            {
                await semaphore.WaitAsync(token);
                try
                {
                    results.AddRange(localMatches);
                }
                finally
                {
                    semaphore.Release();
                }
            }
        }, token));

        await Task.WhenAll(tasks);
        return results;
    }
}
