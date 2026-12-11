using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using DocLedger.Core.Interfaces;
using DocLedger.Infrastructure.Data;
using DocLedger.Infrastructure.Extraction;
using DocLedger.Infrastructure.Services;

namespace DocLedger.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var provider = config["Database:Provider"] ?? "Sqlite";
        var connectionString = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

        services.AddDbContext<AppDbContext>(options =>
        {
            switch (provider.ToLowerInvariant())
            {
                case "sqlite":
                    options.UseSqlite(connectionString);
                    break;
                case "sqlserver":
                    options.UseSqlServer(connectionString);
                    break;
                default:
                    throw new InvalidOperationException(
                        $"Unknown Database:Provider '{provider}'. Use 'Sqlite' or 'SqlServer'.");
            }
        });

        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IFieldService, FieldService>();
        services.AddScoped<IDocumentService, DocumentService>();
        services.AddSingleton<IPdfTextReader, PdfPigTextReader>();
        services.AddSingleton<IPdfWordReader, PdfPigWordReader>();

        var ollama = config.GetSection(OllamaOptions.Section).Get<OllamaOptions>() ?? new OllamaOptions();
        ollama.EnsureLocal();
        services.Configure<OllamaOptions>(config.GetSection(OllamaOptions.Section));
        services.AddHttpClient<ITransactionCategorizer, OllamaTransactionCategorizer>(http =>
            http.BaseAddress = new Uri(ollama.BaseUrl.TrimEnd('/') + "/"))
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false });
        services.AddHttpClient<IFieldExtractor, OllamaFieldExtractor>(http =>
        {
            http.BaseAddress = new Uri(ollama.BaseUrl.TrimEnd('/') + "/");
            http.Timeout = TimeSpan.FromSeconds(ollama.TimeoutSeconds);
        })
        // No proxy and no redirects: document text must not leave this machine.
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false });
        services.AddScoped<IUserService, UserService>();

        return services;
    }
}
