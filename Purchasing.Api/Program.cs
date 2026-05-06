using PdfSharp.Fonts;
using Purchasing.Api.Endpoints;
using Purchasing.Api.Services;

GlobalFontSettings.FontResolver = new PdfFontResolver();

var builder = WebApplication.CreateBuilder(args);

// İstek gövdesi üst sınırı (Excel JSON — aşırı büyük gövde DoS riskini azaltır)
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 5 * 1024 * 1024;
});

// JSON serialization ayarları (camelCase desteği)
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
});

// CORS: her origin’e açık (yerel deneme / dahili ağ). Üretimde güvenlik için kısıtlayın.
builder.Services.AddCors(options =>
{
    options.AddPolicy("ExportOpen", policy =>
    {
        policy.AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader()
            .WithExposedHeaders("Content-Disposition", "Content-Type", "X-Content-Type-Options");
    });
});

var app = builder.Build();

app.UseCors("ExportOpen");

// Excel / PDF export (üretimde yetkilendirme / hız sınırı eklenmeli)
app.MapExportEndpoints();

app.Run();
