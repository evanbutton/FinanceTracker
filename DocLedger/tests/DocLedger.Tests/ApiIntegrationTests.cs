using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DocLedger.Api.Dtos;
using DocLedger.Core.Extraction;
using DocLedger.Core.Interfaces;
using DocLedger.Core.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace DocLedger.Tests;

/// <summary>Real app, real SQLite file and real PDF parsing. Only the model is faked.</summary>
public sealed class ApiIntegrationTests : IClassFixture<ApiIntegrationTests.TestFactory>
{
    private sealed class FakeExtractor : IFieldExtractor
    {
        public Task<ExtractionResult> ExtractAsync(
            IReadOnlyList<PdfPage> pages, IReadOnlyList<FieldSpec> fields, CancellationToken ct = default)
        {
            var field = fields.Single(f => f.Name == "Net Pay");
            var amount = pages[0].Text.Split(' ')[^1];
            var match = SourceVerifier.Verify(field, amount, null, pages)!;
            return Task.FromResult(new ExtractionResult(new DateOnly(2026, 3, 5), [match]));
        }
    }

    public sealed class TestFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"docledger-test-{Guid.NewGuid():N}.db");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={_dbPath}");
            builder.ConfigureTestServices(s => s.AddScoped<IFieldExtractor, FakeExtractor>());
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly TestFactory _factory;

    public ApiIntegrationTests(TestFactory factory) => _factory = factory;

    private async Task<HttpClient> SignedInClientAsync(string email)
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new { email, displayName = "Tester", password = "correct-horse-battery" });
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }

    private static MultipartFormDataContent Upload(string line)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(PageSize.A4).AddText(line, 12, new PdfPoint(50, 700), font);
        return new MultipartFormDataContent { { new ByteArrayContent(builder.Build()), "file", "stub.pdf" } };
    }

    [Fact]
    public async Task Documents_RequireAuthentication()
    {
        var response = await _factory.CreateClient().GetAsync("/api/documents");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Upload_StoresValues_ServesInsights_AndRejectsDuplicates()
    {
        var client = await SignedInClientAsync("upload@example.com");

        var created = await client.PostAsync("/api/documents", Upload("Net Pay $2,100.00"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var document = await created.Content.ReadFromJsonAsync<DocumentResponse>(Json);
        var value = Assert.Single(document!.Values);
        Assert.Equal(2100m, value.Number);

        var insights = await client.GetFromJsonAsync<FieldInsights>($"/api/fields/{value.FieldId}/insights", Json);
        Assert.Equal(2100m, insights!.Total);
        Assert.Equal("2026-03", Assert.Single(insights.Monthly).Month);

        var again = await client.PostAsync("/api/documents", Upload("Net Pay $2,100.00"));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Upload_SavesCategorizedTransactions()
    {
        var client = await SignedInClientAsync("rows@example.com");
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        string[] lines =
        [
            "Statement Period: 01/01/2025 - 01/31/2025", "Advantage Checking",
            "Beginning Balance $100.00", "01/09 Grocery Market $40.00 $60.00", "Net Pay $5.00"
        ];
        for (var i = 0; i < lines.Length; i++)
            page.AddText(lines[i], 12, new PdfPoint(50, 700 - i * 20), font);
        var form = new MultipartFormDataContent { { new ByteArrayContent(builder.Build()), "file", "rows.pdf" } };

        (await client.PostAsync("/api/documents", form)).EnsureSuccessStatusCode();
        var month = await client.GetFromJsonAsync<TransactionMonth>("/api/transactions", Json);

        var row = Assert.Single(month!.Transactions);
        Assert.Equal(("Groceries", 40m, false), (row.Category, row.Amount, row.IsCredit));
    }

    [Fact]
    public async Task TablesCsv_ReadsRows_AndReportsBadFiles()
    {
        var client = await SignedInClientAsync("csv@example.com");
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        void Text(string text, double x, double y) => page.AddText(text, 10, new PdfPoint(x, y), font);
        Text("Date", 50, 700); Text("Description", 110, 700); Text("Debit", 360, 700); Text("Balance", 500, 700);
        Text("Beginning Balance", 110, 680); Text("100.00", 505, 680);
        Text("01/09", 50, 660); Text("Grocery Market", 110, 660); Text("40.00", 360, 660); Text("60.00", 510, 660);
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(builder.Build()), "files", "good.pdf" },
            { new ByteArrayContent("not a pdf"u8.ToArray()), "files", "bad.pdf" }
        };

        var response = await client.PostAsync("/api/tables/csv", form);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Contains("Grocery Market,60.00,40.00,ok", json.RootElement.GetProperty("csv").GetString());
        Assert.NotNull(json.RootElement.GetProperty("files")[0].GetProperty("error").GetString());
    }

    [Fact]
    public async Task Users_CannotSeeEachOthersDocuments()
    {
        var alice = await SignedInClientAsync("alice@example.com");
        var bob = await SignedInClientAsync("bob@example.com");
        var created = await (await alice.PostAsync("/api/documents", Upload("Net Pay $10.00")))
            .Content.ReadFromJsonAsync<DocumentResponse>(Json);

        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/documents/{created!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync($"/api/documents/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await bob.GetAsync($"/api/fields/{created.Values[0].FieldId}/insights")).StatusCode);
    }
}
