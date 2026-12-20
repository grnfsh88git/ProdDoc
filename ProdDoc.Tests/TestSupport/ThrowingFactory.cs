using Microsoft.EntityFrameworkCore;

namespace ProdDoc.Tests.TestSupport;

/// <summary>Udaje niedostępną bazę: każda próba otwarcia kontekstu rzuca wyjątek.</summary>
public sealed class ThrowingFactory<T> : IDbContextFactory<T> where T : DbContext
{
    public T CreateDbContext() => throw new InvalidOperationException("Baza niedostępna (test).");
    public Task<T> CreateDbContextAsync(CancellationToken ct = default)
        => throw new InvalidOperationException("Baza niedostępna (test).");
}
