using ClosedXML.Excel;
using Purchasing.Api.Examples;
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
        app.MapPost("/api/export/onay-pdf", HandleOnayPdfAsync);
        app.MapPost("/api/export/onay-pdf-base64", HandleOnayPdfBase64Async);
        app.MapPost("/api/export/word", HandleWordAsync);
        app.MapPost("/api/export/siparis-pdf-base64", HandleSiparisPdfBase64Async);
        app.MapPost("/api/export/siparis-mail", HandleSiparisMailAsync);
        app.MapGet("/api/export/siparis-mail-preview", HandleSiparisMailPreviewAsync);
        app.MapPost("/api/export/fatura-pdf-base64", HandleFaturaPdfBase64Async);
        app.MapPost("/api/export/talep-pdf-base64", HandleTalepPdfBase64Async);
        app.MapPost("/api/export/teklif-verme-excel", HandleTeklifVermeExcelAsync);
        app.MapGet("/api/export/teklif-verme-excel/last-metadata", HandleTeklifVermeLastMetadataAsync);
        app.MapPost("/api/export/teklif-verme-excel/verify", HandleTeklifVermeVerifyAsync)
            .DisableAntiforgery();
    }

    static async Task HandleTalepPdfBase64Async(
        HttpContext context,
        TalepExportRequest? request,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("Export.TalepPdf");
        try
        {
            if (request == null || string.IsNullOrWhiteSpace(request.TalepNo))
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync("talepNo zorunludur.");
                return;
            }

            await using var stream = new MemoryStream();
            TalepPdfBuilder.Write(request, stream);
            stream.Position = 0;
            var bytes = stream.ToArray();
            var fileBase64 = Convert.ToBase64String(bytes);
            var fileName = ExportAttachmentNames.BuildTalep(request, "pdf");

            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
            await context.Response.WriteAsJsonAsync(new { fileBase64, fileName });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Talep PDF base64 export başarısız");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Sunucu hatası. Lütfen daha sonra tekrar deneyin.");
        }
    }

    static async Task HandleFaturaPdfBase64Async(
        HttpContext context,
        FaturaExportRequest? request,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("Export.FaturaPdf");
        try
        {
            if (request == null || string.IsNullOrWhiteSpace(request.FaturaBelgeNo))
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync("faturaBelgeNo zorunludur.");
                return;
            }

            await using var stream = new MemoryStream();
            FaturaPdfBuilder.Write(request, stream);
            stream.Position = 0;
            var bytes = stream.ToArray();
            var fileBase64 = Convert.ToBase64String(bytes);
            var safeNo = request.FaturaBelgeNo.Trim().Replace('/', '-').Replace('\\', '-');
            var fileName = $"{safeNo}.pdf";

            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
            await context.Response.WriteAsJsonAsync(new { fileBase64, fileName });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Fatura PDF base64 export başarısız");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Sunucu hatası. Lütfen daha sonra tekrar deneyin.");
        }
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

    static async Task HandleSiparisMailAsync(
        HttpContext context,
        SiparisExportRequest? request,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("Export.SiparisMail");
        try
        {
            if (request == null || string.IsNullOrWhiteSpace(request.SiparisNo))
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync("siparisNo zorunludur.");
                return;
            }

            var options = new SiparisMailTemplate.RenderOptions
            {
                SenderName = request.Firma?.YetkiliAdSoyad,
                SenderUnit = SiparisMailTemplate.DefaultSenderUnit,
            };
            var subject = SiparisMailTemplate.RenderSubject(request);
            var bodyHtml = SiparisMailTemplate.RenderBody(request, options);

            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
            await context.Response.WriteAsJsonAsync(new { subject, bodyHtml });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Sipariş mail şablonu oluşturulamadı");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Sunucu hatası. Lütfen daha sonra tekrar deneyin.");
        }
    }

    static async Task HandleSiparisMailPreviewAsync(HttpContext context)
    {
        var sample = SiparisPdfSample.CreateSimulatedCspRequest();
        sample.GenelAciklama = "Teslimat adresi: Merkez depo — Kapı 3. Fatura irsaliye ile birlikte iletilmelidir.";
        var bodyHtml = SiparisMailTemplate.RenderBody(sample, new SiparisMailTemplate.RenderOptions
        {
            SenderName = "Ayşe Yılmaz",
            SenderUnit = "Satın Alma Birimi",
        });
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(bodyHtml);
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
            var exportGuid = Guid.NewGuid().ToString("N");
            var xlsxName = ExportAttachmentNames.Build(request!, "xlsx", exportGuid);
            context.Response.Headers.Append("Content-Disposition",
                $"attachment; filename=\"{xlsxName}\"");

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
            // Eski PDF: MukayesePdfBuilderLegacy.Write(request!, stream);
            MukayesePdfBuilder.Write(request!, stream);
            stream.Position = 0;

            context.Response.ContentType = "application/pdf";
            context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
            var pdfName = ExportAttachmentNames.Build(request!, "pdf", Guid.NewGuid().ToString("N"));
            context.Response.Headers.Append("Content-Disposition",
                $"attachment; filename=\"{pdfName}\"");

            await stream.CopyToAsync(context.Response.Body);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "PDF export başarısız");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Sunucu hatası. Lütfen daha sonra tekrar deneyin.");
        }
    }

    static async Task HandleOnayPdfAsync(
        HttpContext context,
        ExportRequest? request,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("Export.OnayPdf");
        try
        {
            if (!ExportRequestValidator.TryValidate(request, out var errorMessage))
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync(errorMessage);
                return;
            }

            await using var stream = new MemoryStream();
            DegerlendirmeOnayPdfBuilder.Write(request!, stream);
            stream.Position = 0;

            context.Response.ContentType = "application/pdf";
            context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
            var pdfName = ExportAttachmentNames.BuildOnay(request!, "pdf", Guid.NewGuid().ToString("N"));
            context.Response.Headers.Append("Content-Disposition",
                $"attachment; filename=\"{pdfName}\"");

            await stream.CopyToAsync(context.Response.Body);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ONAY BELGESİ PDF export başarısız");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Sunucu hatası. Lütfen daha sonra tekrar deneyin.");
        }
    }

    static async Task HandleOnayPdfBase64Async(
        HttpContext context,
        ExportRequest? request,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("Export.OnayPdfBase64");
        try
        {
            if (!ExportRequestValidator.TryValidate(request, out var errorMessage))
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync(errorMessage);
                return;
            }

            await using var stream = new MemoryStream();
            DegerlendirmeOnayPdfBuilder.Write(request!, stream);
            stream.Position = 0;
            var bytes = stream.ToArray();
            var fileBase64 = Convert.ToBase64String(bytes);
            var fileName = ExportAttachmentNames.BuildOnay(request!, "pdf", Guid.NewGuid().ToString("N"));

            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
            await context.Response.WriteAsJsonAsync(new { fileBase64, fileName });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ONAY BELGESİ PDF base64 export başarısız");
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
            var docxName = ExportAttachmentNames.Build(request!, "docx", Guid.NewGuid().ToString("N"));
            context.Response.Headers.Append("Content-Disposition",
                $"attachment; filename=\"{docxName}\"");

            await stream.CopyToAsync(context.Response.Body);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Word export başarısız");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Sunucu hatası. Lütfen daha sonra tekrar deneyin.");
        }
    }

    static async Task HandleTeklifVermeExcelAsync(
        HttpContext context,
        TeklifVermeExportRequest? request,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("Export.TeklifVermeExcel");
        try
        {
            if (!TeklifVermeExportRequestValidator.TryValidate(request, out var errorMessage))
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync(errorMessage);
                return;
            }

            await using var stream = new MemoryStream();
            var metadata = TeklifVermeExcelBuilder.Write(stream, request!);
            var fileName = ExportAttachmentNames.BuildTeklifVerme(request!, metadata.ExportGuid, "xlsx");
            metadata.FileName = fileName;
            TeklifVermeExportRegistry.Register(metadata);

            stream.Position = 0;
            context.Response.ContentType =
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
            context.Response.Headers.Append("Content-Disposition", $"attachment; filename=\"{fileName}\"");
            await stream.CopyToAsync(context.Response.Body);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Teklif verme Excel export başarısız");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Sunucu hatası. Lütfen daha sonra tekrar deneyin.");
        }
    }

    static async Task HandleTeklifVermeLastMetadataAsync(HttpContext context)
    {
        var last = TeklifVermeExportRegistry.GetLast();
        if (last == null)
        {
            context.Response.StatusCode = 404;
            await context.Response.WriteAsJsonAsync(new { message = "Henüz export yapılmadı." });
            return;
        }

        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(last);
    }

    static async Task HandleTeklifVermeVerifyAsync(
        HttpContext context,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("Export.TeklifVermeVerify");
        try
        {
            if (!context.Request.HasFormContentType)
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync("multipart/form-data gerekli.");
                return;
            }

            var form = await context.Request.ReadFormAsync();
            var file = form.Files.GetFile("file");
            if (file == null || file.Length == 0)
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync("file alanı gerekli.");
                return;
            }

            await using var stream = file.OpenReadStream();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            ms.Position = 0;

            if (!TeklifVermeExcelMetadataReader.TryRead(ms, out var fileMeta, out var readError))
            {
                var noMetaResult = TeklifVermeMetadataVerifier.Compare(null, TeklifVermeExportRegistry.GetLast());
                noMetaResult.Checks.Insert(0, new TeklifVermeVerifyCheck
                {
                    Name = "DosyaOkuma",
                    Ok = false,
                    Message = readError ?? "Metadata okunamadı.",
                });
                noMetaResult.Match = false;
                noMetaResult.Summary = "UYUŞMUYOR";
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsJsonAsync(noMetaResult);
                return;
            }

            var result = TeklifVermeMetadataVerifier.Compare(fileMeta, TeklifVermeExportRegistry.GetLast());

            ms.Position = 0;
            using (var wb = new XLWorkbook(ms))
            {
                var content = TeklifVermeExcelContentValidator.Validate(wb, fileMeta!);
                content.UserMessage = TeklifVermeExcelContentValidator.BuildUserMessage(content.Issues);
                result.ContentValidation = content;
                result.Checks.Add(new TeklifVermeVerifyCheck
                {
                    Name = "IsKurallari",
                    Ok = content.Ok,
                    Message = content.Ok ? null : content.UserMessage,
                });
            }

            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Teklif verme Excel verify başarısız");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Sunucu hatası. Lütfen daha sonra tekrar deneyin.");
        }
    }
}
