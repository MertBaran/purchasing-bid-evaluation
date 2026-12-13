// CSP’ye kopyalayın. Namespace / route / form adını kendi uygulama kodunuza göre düzenleyin.
// Bu dosya Purchasing.Api.csproj içinde derlenmez (Compile Remove).
//
// Aynı CSP solution’a kopyalanacaklar:
//   Models/TalepExportModels.cs
//   Services/TalepExportCommon.cs, TalepPdfBuilder.cs, PdfFontResolver.cs (CspReference/PdfFontResolver.cs şablonu)

using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PdfSharp.Fonts;
using Bimser.CSP.FormControls.Api;
using Bimser.Framework.Dependency;
using Bimser.Framework.AspNetCore.Mvc.Attributes;
using BC_SatinAlma_Talep.Models;
using BC_SatinAlma_Talep.Services;

namespace BC_SatinAlma_Talep.Forms
{
    [Route("apps/BC_SatinAlma_Talep/latest/api/Talep/[action]")]
    [Route("apps/BC_SatinAlma_Talep/{v:int:min(1)}/api/Talep/[action]")]
    [Route("api/Talep/[action]")]
    [Produces("application/json")]
    public class TalepController : BaseFormController<Talep>
    {
        static readonly object FontInitLock = new();

        static TalepController()
        {
            EnsurePdfFonts();
        }

        public TalepController(IIocManager iocManager) : base(iocManager)
        {
            EnsurePdfFonts();
        }

        static void EnsurePdfFonts()
        {
            if (GlobalFontSettings.FontResolver != null)
                return;
            lock (FontInitLock)
            {
                if (GlobalFontSettings.FontResolver != null)
                    return;
                GlobalFontSettings.FontResolver = new PdfFontResolver();
            }
        }

        static bool TryValidate(TalepExportRequest? request, out string errorMessage)
        {
            errorMessage = "";
            if (request == null || string.IsNullOrWhiteSpace(request.TalepNo))
            {
                errorMessage = "talepNo zorunludur.";
                return false;
            }

            return true;
        }

        static string PdfFileName(TalepExportRequest request)
        {
            var no = (request.TalepNo ?? "Talep").Trim();
            return $"SatinalmaTalebi_{no}.pdf";
        }

        static byte[] BuildPdfBytes(TalepExportRequest request)
        {
            using var stream = new MemoryStream();
            TalepPdfBuilder.Write(request, stream);
            return stream.ToArray();
        }

        static Task WriteBinaryExportAsync(HttpResponse response, byte[] bytes, string fileName)
        {
            response.StatusCode = StatusCodes.Status200OK;
            response.ContentType = "application/pdf";
            response.Headers["X-Content-Type-Options"] = "nosniff";
            response.Headers["Content-Disposition"] = $"attachment; filename=\"{fileName}\"";
            response.ContentLength = bytes.Length;
            return response.Body.WriteAsync(bytes, 0, bytes.Length);
        }

        static IActionResult JsonPdfBase64Ok(string fileName, byte[] bytes) =>
            new JsonResult(new
            {
                result = new
                {
                    fileName,
                    fileBase64 = Convert.ToBase64String(bytes),
                    pdfBase64 = Convert.ToBase64String(bytes),
                    sizeBytes = bytes.Length,
                },
                success = true,
            })
            {
                ContentType = "application/json; charset=utf-8",
            };

        static IActionResult JsonError(Exception ex) =>
            new JsonResult(new
            {
                success = false,
                result = $"{ex.GetType().Name}: {ex.Message}",
                error = new
                {
                    type = ex.GetType().FullName ?? ex.GetType().Name,
                    message = ex.Message,
                    inner = ex.InnerException?.Message,
                },
            })
            {
                StatusCode = 500,
                ContentType = "application/json; charset=utf-8",
            };

        [HttpGet]
        [ActionName("Ping")]
        [NoRequestHeaders]
        [NoResponseHeaders]
        public string Ping() => "Talep API Controller is ok";

        [HttpPost]
        [ActionName("ExportPdf")]
        [NoRequestHeaders]
        public async Task<IActionResult> ExportPdf([FromBody] TalepExportRequest? request)
        {
            try
            {
                if (!TryValidate(request, out var errorMessage))
                    return BadRequest(errorMessage);

                var pdfBytes = BuildPdfBytes(request!);
                var fileName = PdfFileName(request!);
                await WriteBinaryExportAsync(Response, pdfBytes, fileName);
                return new EmptyResult();
            }
            catch (Exception ex)
            {
                if (!Response.HasStarted)
                {
                    var json = JsonSerializer.Serialize(new
                    {
                        success = false,
                        result = ex.Message,
                        error = new { type = ex.GetType().Name, message = ex.Message },
                    });
                    var bytes = Encoding.UTF8.GetBytes(json);
                    Response.StatusCode = 500;
                    Response.ContentType = "application/json; charset=utf-8";
                    Response.ContentLength = bytes.Length;
                    await Response.Body.WriteAsync(bytes, 0, bytes.Length);
                }

                return new EmptyResult();
            }
        }

        /// <summary>
        /// PDF Base64 — form.fetch / axios (fileBase64 + fileName).
        /// </summary>
        [HttpPost]
        [ActionName("ExportPdfBase64")]
        [NoRequestHeaders]
        [NoResponseHeaders]
        public IActionResult ExportPdfBase64([FromBody] TalepExportRequest? request)
        {
            try
            {
                if (!TryValidate(request, out var errorMessage))
                    return BadRequest(errorMessage);

                var pdfBytes = BuildPdfBytes(request!);
                var fileName = PdfFileName(request!);
                return JsonPdfBase64Ok(fileName, pdfBytes);
            }
            catch (Exception ex)
            {
                return JsonError(ex);
            }
        }
    }
}
