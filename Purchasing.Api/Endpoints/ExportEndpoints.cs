using Purchasing.Api.Models;
using Purchasing.Api.Services;
using Purchasing.Api.Validation;

namespace Purchasing.Api.Endpoints;

/// <summary>Excel, PDF ve Word (DOCX) export minimal API uçları.</summary>
public static class ExportEndpoints
{
    public static void MapExportEndpoints(this WebApplication app)
    {
        app.MapPost("/api/export/excel", HandleExcelAsync);
        app.MapPost("/api/export/pdf", HandlePdfAsync);
        app.MapPost("/api/export/word", HandleWordAsync);
        app.MapPost("/api/export/siparis-pdf-base64", HandleSiparisPdfBase64Async);
    }

    static async Task HandleSiparisPdfBase64Async(
        HttpContext context,
        SiparisExportRequest? request,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("Export.SiparisPdf");
        try
        {
            if (request == null || string.IsNullOrWhiteSpace(request.SiparisNo))
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync("siparisNo zorunludur.");
                return;
            }

            await using var stream = new MemoryStream();
            SiparisPdfBuilder.Write(request, stream);
            stream.Position = 0;
            var bytes = stream.ToArray();
            var fileBase64 = Convert.ToBase64String(bytes);
            var fileName = ExportAttachmentNames.BuildSiparis(request, "pdf");

            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
            await context.Response.WriteAsJsonAsync(new { fileBase64, fileName });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Sipariş PDF base64 export başarısız");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Sunucu hatası. Lütfen daha sonra tekrar deneyin.");
        }
    }

    static async Task HandleExcelAsync(
        HttpContext context,
        ExportRequest? request,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("Export.Excel");
        try
        {
            if (!ExportRequestValidator.TryValidate(request, out var errorMessage))
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync(errorMessage);
                return;
            }

            await using var stream = new MemoryStream();
            try
            {
                MukayeseExcelBuilder.Write(stream, request!);
            }
            catch (InvalidOperationException ex)
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync(ex.Message);
                return;
            }

            stream.Position = 0;

            context.Response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
            context.Response.Headers.Append("Content-Disposition",
                $"attachment; filename=\"{ExportAttachmentNames.Build(request!, "xlsx")}\"");

            await stream.CopyToAsync(context.Response.Body);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Excel export başarısız");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Sunucu hatası. Lütfen daha sonra tekrar deneyin.");
        }
    }

    static async Task HandlePdfAsync(
        HttpContext context,
        ExportRequest? request,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("Export.Pdf");
        try
        {
            if (!ExportRequestValidator.TryValidate(request, out var errorMessage))
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync(errorMessage);
                return;
            }

            await using var stream = new MemoryStream();
            MukayesePdfBuilder.Write(request!, stream);
            stream.Position = 0;

            context.Response.ContentType = "application/pdf";
            context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
            context.Response.Headers.Append("Content-Disposition",
                $"attachment; filename=\"{ExportAttachmentNames.Build(request!, "pdf")}\"");

            await stream.CopyToAsync(context.Response.Body);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "PDF export başarısız");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Sunucu hatası. Lütfen daha sonra tekrar deneyin.");
        }
    }

    static async Task HandleWordAsync(
        HttpContext context,
        ExportRequest? request,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("Export.Word");
        try
        {
            if (!ExportRequestValidator.TryValidate(request, out var errorMessage))
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync(errorMessage);
                return;
            }

            await using var stream = new MemoryStream();
            try
            {
                MukayeseWordBuilder.Write(stream, request!);
            }
            catch (InvalidOperationException ex)
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync(ex.Message);
                return;
            }

            stream.Position = 0;

            context.Response.ContentType =
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
            context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
            context.Response.Headers.Append("Content-Disposition",
                $"attachment; filename=\"{ExportAttachmentNames.Build(request!, "docx")}\"");

            await stream.CopyToAsync(context.Response.Body);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Word export başarısız");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Sunucu hatası. Lütfen daha sonra tekrar deneyin.");
        }
    }
}
