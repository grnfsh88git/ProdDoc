using MudBlazor.Services;
using ProdDoc.Web.Components;
using ProdDoc.Web.Extensions;
using Serilog;

// Logger startowy: łapie błędy z samego startu, zanim wczyta się konfiguracja z pliku.
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Logi: ustawienia (folder, poziomy, rotacja) są w appsettings.json, sekcja "Serilog".
    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console());

    builder.Services.AddMudServices();

    builder.Services.AddRazorComponents()
        .AddInteractiveServerComponents()
        .AddCircuitOptions(options =>
        {
            // Telefon zostawia kartę w tle na czas robienia zdjęcia. Trzymamy rozłączone połączenie
            // dłużej niż domyślne 3 minuty, żeby po powrocie formularz był nietknięty.
            options.DisconnectedCircuitRetentionPeriod = TimeSpan.FromMinutes(15);
        });

    builder.Services.AddProdDocData(builder.Configuration);     // bazy, słowniki, zapis wpisów
    builder.Services.AddProdDocPhotos(builder.Configuration);   // zdjęcia

    var app = builder.Build();

    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Error", createScopeForErrors: true);
    }

    // Celowo BEZ UseHttpsRedirection / UseHsts: aplikacja działa po HTTP w sieci zakładowej.
    // Gdy na serwerze pojawi się certyfikat HTTPS, dodaj te dwie linie z powrotem.

    app.UsePhotoFiles();      // podgląd zdjęć pod /photos
    app.UseAntiforgery();
    app.MapStaticAssets();
    app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Aplikacja nie wystartowała albo zakończyła działanie z błędem");
    throw;
}
finally
{
    Log.CloseAndFlush();
}
