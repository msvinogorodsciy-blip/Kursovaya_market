using System;

namespace Kursovaya.Exceptions;

public class DuplicateSkuException : Exception
{
    public string Sku { get; }

    public DuplicateSkuException(string sku)
        : base($"Товар з артикулом '{sku}' вже існує в каталозі.")
    {
        Sku = sku;
    }
}

public class InvalidCatalogDataException : Exception
{
    public InvalidCatalogDataException(string message, Exception? inner = null)
        : base(message, inner) { }
}