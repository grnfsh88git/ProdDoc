using Microsoft.EntityFrameworkCore;
using ProdDoc.Web.Data;
using ProdDoc.Web.Models;

namespace ProdDoc.Web.Services;

/// <summary>
/// Czyta słowniki z bazy "raporty" (wtryskarki, formy, chwytaki) i "ProdDoc" (peryferia).
/// Każda metoda otwiera krótki kontekst z fabryki i go zamyka.
/// Czyszczenie danych (przycinanie nchar, "-" jako brak robota) robimy w C#, nie w SQL:
/// listy są małe, a kod jest prostszy do przetestowania.
/// </summary>
public sealed class DictionaryService : IDictionaryService
{
    private readonly IDbContextFactory<RaportyDbContext> _raportyFactory;
    private readonly IDbContextFactory<ProdDocDbContext> _prodDocFactory;
    private readonly ILogger<DictionaryService> _logger;

    public DictionaryService(
        IDbContextFactory<RaportyDbContext> raportyFactory,
        IDbContextFactory<ProdDocDbContext> prodDocFactory,
        ILogger<DictionaryService> logger)
    {
        _raportyFactory = raportyFactory;
        _prodDocFactory = prodDocFactory;
        _logger = logger;
    }

    public Task<ServiceResult<IReadOnlyList<InjectorOption>>> GetInjectorsAsync(CancellationToken ct = default)
        => LoadAsync<InjectorOption>("wtryskarki", async () =>
        {
            await using var db = await _raportyFactory.CreateDbContextAsync(ct);
            var rows = await db.Injectors.AsNoTracking().ToListAsync(ct);

            return rows
                .Where(r => !string.IsNullOrWhiteSpace(r.Name))
                .Select(r =>
                {
                    var robot = r.Robot?.Trim();
                    // "-" lub pusty tekst w źródle = wtryskarka bez robota.
                    if (string.IsNullOrEmpty(robot) || robot == "-") robot = null;
                    return new InjectorOption(r.Id, r.Nr, r.Name!.Trim(), robot);
                })
                .OrderBy(o => o.Nr ?? int.MaxValue)
                .ThenBy(o => o.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        });

    public Task<ServiceResult<IReadOnlyList<MoldOption>>> GetMoldsAsync(CancellationToken ct = default)
        => LoadAsync<MoldOption>("formy", async () =>
        {
            await using var db = await _raportyFactory.CreateDbContextAsync(ct);
            var rows = await db.Molds.AsNoTracking().ToListAsync(ct);

            return rows
                .Where(r => !string.IsNullOrWhiteSpace(r.Number))
                .Select(r =>
                {
                    var number = r.Number.Trim();
                    var desc = r.Description?.Trim();
                    // W Waszych danych opis często już zawiera numer w nawiasie, np. "... [100403]".
                    // Wtedy nie powtarzamy numeru w etykiecie.
                    var label = string.IsNullOrEmpty(desc) ? number
                              : desc.Contains(number, StringComparison.OrdinalIgnoreCase) ? desc
                              : $"{number} · {desc}";
                    return new MoldOption(number, label);
                })
                .OrderBy(o => o.Number, StringComparer.OrdinalIgnoreCase)
                .ToList();
        });

    public Task<ServiceResult<IReadOnlyList<GripperOption>>> GetGrippersAsync(CancellationToken ct = default)
        => LoadAsync<GripperOption>("chwytaki", async () =>
        {
            await using var db = await _raportyFactory.CreateDbContextAsync(ct);
            var rows = await db.Grippers.AsNoTracking().ToListAsync(ct);

            return rows
                .Where(r => !string.IsNullOrWhiteSpace(r.Name))
                .Select(r => new GripperOption(r.Id, r.Name!.Trim()))
                .OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        });

    public Task<ServiceResult<IReadOnlyList<PeripheralOption>>> GetPeripheralsAsync(CancellationToken ct = default)
        => LoadAsync<PeripheralOption>("peryferia", async () =>
        {
            await using var db = await _prodDocFactory.CreateDbContextAsync(ct);
            // IsActive = false ukrywa pozycję na liście, a stare wpisy zachowują jej nazwę.
            var rows = await db.Peripherals.AsNoTracking()
                .Where(p => p.IsActive)
                .OrderBy(p => p.Name)
                .ToListAsync(ct);

            return rows.Select(p => new PeripheralOption(p.Id, p.Name.Trim())).ToList();
        });

    /// <summary>
    /// Wspólna obsługa błędów dla wszystkich list: wyjątek (brak bazy, timeout, brak uprawnień)
    /// ląduje w logu, a użytkownik dostaje zrozumiały komunikat zamiast białego ekranu.
    /// Anulowanie (telefon się rozłączył) przepuszczamy dalej. To nie jest błąd bazy.
    /// </summary>
    private async Task<ServiceResult<IReadOnlyList<T>>> LoadAsync<T>(string what, Func<Task<IReadOnlyList<T>>> query)
    {
        try
        {
            return ServiceResult<IReadOnlyList<T>>.Ok(await query());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Nie udało się pobrać listy: {What}", what);
            return ServiceResult<IReadOnlyList<T>>.Fail(
                $"Nie udało się pobrać listy ({what}). Spróbuj ponownie za chwilę. Jeśli błąd się powtarza, daj znać działowi automatyki.");
        }
    }
}
