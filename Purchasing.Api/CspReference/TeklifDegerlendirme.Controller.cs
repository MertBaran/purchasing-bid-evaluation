using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PdfSharp.Pdf;
using Bimser.CSP.FormControls.Api;
using Bimser.Framework.Dependency;
using Bimser.Framework.AspNetCore.Mvc.Attributes;
using BC_SatinAlma_Teklif.Models;
using BC_SatinAlma_Teklif.Services;
using BC_SatinAlma_Teklif.Validation;

namespace BC_SatinAlma_Teklif.Forms
{

    [Route("apps/BC_SatinAlma_Teklif/latest/api/TeklifDegerlendirme/[action]")]
    [Route("apps/BC_SatinAlma_Teklif/{v:int:min(1)}/api/TeklifDegerlendirme/[action]")]
    [Route("api/TeklifDegerlendirme/[action]")]
    [Produces("application/json")]
    public class TeklifDegerlendirmeController : BaseFormController<TeklifDegerlendirme>
    {
        public TeklifDegerlendirmeController(IIocManager iocManager) : base(iocManager)
        {

        }

        /// <summary>
        /// PDB yoksa satır 0 görünebilir; mesaj ve tür her zaman döner.
        /// </summary>
        static string ExportFailureDetail(Exception ex)
        {
            const string controllerMarker = "TeklifDegerlendirme";
            var core = ex.Message;
            if (ex.InnerException != null)
                core += " | Inner: " + ex.InnerException.Message;

            var st = new StackTrace(ex, true);
            var frames = st.GetFrames();
            if (frames != null)
            {
                foreach (var f in frames)
                {
                    var path = f.GetFileName();
                    if (string.IsNullOrEmpty(path))
                        continue;
                    if (path.IndexOf(controllerMarker, StringComparison.OrdinalIgnoreCase) >= 0
                        && path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    {
                        return $"{ex.GetType().Name}: {core} | Controller: {Path.GetFileName(path)}:{f.GetFileLineNumber()}";
                    }
                }
            }

            return $"{ex.GetType().Name}: {core} | Controller satırı (PDB yok veya stack’te yok). İlk throw: {FirstStackLine(ex)}";
        }

        /// <summary>
        /// ExportDebug ile aynı tanı paketi — 500 yanıtında da döner; sunucu logu olmadan teşhis için.
        /// </summary>
        sealed class ExportDiagnosticsSnapshot
        {
            public string? PdfSharpAssemblyVersion { get; init; }
            public object PdfPipeline { get; init; } = null!;
            public object ExportPdfPathDryRun { get; init; } = null!;
            public object? ExcelDryRun { get; init; }
            public object? WordDryRun { get; init; }
            public object TimingsMs { get; init; } = null!;
            public object Host { get; init; } = null!;
            public object RequestShape { get; init; } = null!;
            public object ExportHints { get; init; } = null!;
        }

        static double RoundMs(double ms) => Math.Round(ms, 2);

        static object BuildHostDebugInfo()
        {
            long ws = 0;
            try
            {
                ws = Process.GetCurrentProcess().WorkingSet64;
            }
            catch
            {
                /* ignore */
            }

            return new
            {
                clrVersion = Environment.Version.ToString(),
                frameworkDescription = RuntimeInformation.FrameworkDescription,
                osDescription = RuntimeInformation.OSDescription,
                osArchitecture = RuntimeInformation.OSArchitecture.ToString(),
                processArchitecture = RuntimeInformation.ProcessArchitecture.ToString(),
                processId = Environment.ProcessId,
                threadCulture = Thread.CurrentThread.CurrentCulture.Name,
                threadUiCulture = Thread.CurrentThread.CurrentUICulture.Name,
                processWorkingSetMb = ws > 0 ? Math.Round(ws / 1024.0 / 1024.0, 2) : (double?)null,
            };
        }

        static object BuildExportHints()
        {
            return new
            {
                exportPdf =
                    "ExportPdf: Response.Body doğrudan yazılır (FileResult yok); ExportPdf’te NoResponseHeaders kullanılmıyor.",
                exportPdfBase64 =
                    "ExportPdfBase64: aynı PDF JSON+Base64; istemci axios responseType:blob veya bu uç ile indirir.",
                exportExcelWord =
                    "ExportExcel/ExportWord: PDF ile aynı (byte[] Response.Body). ExportExcelBase64/ExportWordBase64: fileBase64 yedek.",
                ifMemoryOkButExportPdfHttp500 =
                    "pdfWriteToMemoryOk true iken ExportPdf 500 + boş gövde: istemci binary’yi JSON sanıyor olabilir (axios); ExportPdfBase64 veya responseType:blob deneyin.",
                ifValidationFails = "validationOk false ise exportDiagnostics üretilmez; validationError ve requestShape’e bakın.",
                exportDebugDoubleWrap =
                    "Konsolda result.result görüyorsanız form.fetch/çerçeve bir kez daha sarıyor; içteki result kullanın.",
                exportPdfPathDryRun =
                    "exportPdfPathDryRun: ExportPdf/Base64 ile aynı sıra (PdfSharp → Write+ToArray → dosya adı → Base64); ok=false olan step alanına bakın.",
            };
        }

        static object BuildRequestShapeSummary(ExportRequest request)
        {
            var items = request.Items ?? new List<ExportItem>();
            int totalQuotes = 0;
            int maxQuotesPerItem = 0;
            var supplierIds = new HashSet<int>();
            foreach (var it in items)
            {
                var qs = it.Quotes;
                int c = qs?.Count ?? 0;
                totalQuotes += c;
                if (c > maxQuotesPerItem)
                    maxQuotesPerItem = c;
                if (qs != null)
                {
                    foreach (var q in qs)
                        supplierIds.Add(q.SupplierId);
                }
            }

            bool currencySymbolNonAscii = false;
            foreach (var ch in request.CurrencySymbol ?? "")
            {
                if (ch > 127)
                {
                    currencySymbolNonAscii = true;
                    break;
                }
            }

            return new
            {
                totalItems = items.Count,
                totalQuotesAcrossItems = totalQuotes,
                maxQuotesPerItem = maxQuotesPerItem,
                distinctSupplierIdCount = supplierIds.Count,
                totalsArrayLength = request.Totals?.Count ?? 0,
                kararSonucuLengthChars = (request.KararSonucu ?? "").Length,
                currencySymbolNonAscii,
                hasDocumentDate = !string.IsNullOrWhiteSpace(request.DocumentDate),
                hasTeklifGrupNo = !string.IsNullOrWhiteSpace(request.TeklifGrupNo),
            };
        }

        /// <summary>
        /// ExportPdf / ExportPdfBase64 ile aynı kritik sıra; her adım ayrı try — hangi adımda patladığı JSON’da görünür.
        /// (pdfPipeline.RunDiagnostics ile ikinci bellek yazımı; teşhis için kabul edilir.)
        /// </summary>
        static object BuildExportPdfPathDryRun(ExportRequest request)
        {
            object stepPdfSharpVersion;
            bool sharpOk = false;
            try
            {
                var v = typeof(PdfDocument).Assembly.GetName().Version?.ToString();
                sharpOk = true;
                stepPdfSharpVersion = new { step = "PdfSharpAssemblyVersion", ok = true, pdfSharpAssemblyVersion = v };
            }
            catch (Exception ex)
            {
                stepPdfSharpVersion = new
                {
                    step = "PdfSharpAssemblyVersion",
                    ok = false,
                    error = ex.Message,
                    type = ex.GetType().Name,
                };
            }

            byte[]? pdfBytes = null;
            object stepWriteAndToArray;
            bool writeOk = false;
            var swWrite = Stopwatch.StartNew();
            try
            {
                using var ms = new MemoryStream();
                MukayesePdfBuilder.Write(request, ms);
                pdfBytes = ms.ToArray();
                writeOk = true;
                swWrite.Stop();
                stepWriteAndToArray = new
                {
                    step = "MukayesePdfBuilder.Write + MemoryStream.ToArray (ExportPdf ile aynı)",
                    ok = true,
                    streamLengthBytes = pdfBytes.Length,
                    elapsedMs = RoundMs(swWrite.Elapsed.TotalMilliseconds),
                };
            }
            catch (Exception ex)
            {
                swWrite.Stop();
                stepWriteAndToArray = new
                {
                    step = "MukayesePdfBuilder.Write + MemoryStream.ToArray (ExportPdf ile aynı)",
                    ok = false,
                    error = ex.Message,
                    type = ex.GetType().Name,
                    elapsedMs = RoundMs(swWrite.Elapsed.TotalMilliseconds),
                };
            }

            object stepFileName;
            bool fileNameOk = false;
            try
            {
                var fn = ExportAttachmentNames.Build(request, "pdf");
                fileNameOk = true;
                stepFileName = new { step = "ExportAttachmentNames.Build(..., pdf)", ok = true, fileName = fn };
            }
            catch (Exception ex)
            {
                stepFileName = new
                {
                    step = "ExportAttachmentNames.Build(..., pdf)",
                    ok = false,
                    error = ex.Message,
                    type = ex.GetType().Name,
                };
            }

            object stepBase64;
            bool base64Skipped = false;
            bool base64Ok = false;
            if (pdfBytes == null || pdfBytes.Length == 0)
            {
                base64Skipped = true;
                stepBase64 = new
                {
                    step = "Convert.ToBase64String (ExportPdfBase64 ile aynı)",
                    skipped = true,
                    reason = "Önceki adımda PDF baytı yok veya boş",
                };
            }
            else
            {
                try
                {
                    var b64 = Convert.ToBase64String(pdfBytes);
                    base64Ok = true;
                    stepBase64 = new
                    {
                        step = "Convert.ToBase64String (ExportPdfBase64 ile aynı)",
                        ok = true,
                        base64CharsLength = b64.Length,
                    };
                }
                catch (Exception ex)
                {
                    stepBase64 = new
                    {
                        step = "Convert.ToBase64String (ExportPdfBase64 ile aynı)",
                        ok = false,
                        error = ex.Message,
                        type = ex.GetType().Name,
                    };
                }
            }

            string? firstFailureStep = null;
            if (!sharpOk)
                firstFailureStep = "PdfSharpAssemblyVersion";
            else if (!writeOk)
                firstFailureStep = "Write+ToArray";
            else if (!fileNameOk)
                firstFailureStep = "ExportAttachmentNames.Build";
            else if (!base64Skipped && !base64Ok)
                firstFailureStep = "Base64Encode";

            return new
            {
                firstFailureStep,
                stepPdfSharpVersion,
                stepWriteAndToArray,
                stepFileName,
                stepBase64,
                note =
                    "ExportPdf: sonrasında Response.Headers + Body.WriteAsync. ExportDebug HTTP yazmaz. pdfPipeline ile ikinci PDF üretimi (RunDiagnostics).",
            };
        }

        static ExportDiagnosticsSnapshot BuildExportDiagnostics(ExportRequest request)
        {
            var host = BuildHostDebugInfo();
            var shape = BuildRequestShapeSummary(request);
            var hints = BuildExportHints();
            var swTotal = Stopwatch.StartNew();

            string? pdfSharpAssemblyVersion = null;
            try
            {
                pdfSharpAssemblyVersion = typeof(PdfDocument).Assembly.GetName().Version?.ToString();
            }
            catch
            {
                /* ignore */
            }

            var exportPdfPathDryRun = BuildExportPdfPathDryRun(request);

            var swPdf = Stopwatch.StartNew();
            var (fontOk, fontDetail, pdfOk, pdfBytes, pdfErr) =
                MukayesePdfBuilder.RunDiagnostics(request);
            var pdfMs = swPdf.Elapsed.TotalMilliseconds;

            object pdfPipeline = new
            {
                fontResolverOk = fontOk,
                fontResolverDetail = fontDetail,
                pdfWriteToMemoryOk = pdfOk,
                pdfStreamLengthBytes = pdfBytes,
                pdfError = pdfErr,
                pdfSharpAssemblyVersion,
            };

            object? excelDryRun;
            var swExcel = Stopwatch.StartNew();
            try
            {
                using var xls = new MemoryStream();
                MukayeseExcelBuilder.Write(xls, request);
                excelDryRun = new { ok = true, streamLengthBytes = xls.Length };
            }
            catch (Exception ex)
            {
                excelDryRun = new { ok = false, error = ex.Message, type = ex.GetType().Name };
            }
            var excelMs = swExcel.Elapsed.TotalMilliseconds;

            object? wordDryRun;
            var swWord = Stopwatch.StartNew();
            try
            {
                using var docx = new MemoryStream();
                MukayeseWordBuilder.Write(docx, request);
                wordDryRun = new { ok = true, streamLengthBytes = docx.Length };
            }
            catch (Exception ex)
            {
                wordDryRun = new { ok = false, error = ex.Message, type = ex.GetType().Name };
            }
            var wordMs = swWord.Elapsed.TotalMilliseconds;

            swTotal.Stop();
            var timings = new
            {
                pdfPipelineMs = RoundMs(pdfMs),
                excelDryRunMs = RoundMs(excelMs),
                wordDryRunMs = RoundMs(wordMs),
                diagnosticsTotalMs = RoundMs(swTotal.Elapsed.TotalMilliseconds),
            };

            return new ExportDiagnosticsSnapshot
            {
                PdfSharpAssemblyVersion = pdfSharpAssemblyVersion,
                PdfPipeline = pdfPipeline,
                ExportPdfPathDryRun = exportPdfPathDryRun,
                ExcelDryRun = excelDryRun,
                WordDryRun = wordDryRun,
                TimingsMs = timings,
                Host = host,
                RequestShape = shape,
                ExportHints = hints,
            };
        }

        static readonly JsonSerializerOptions ExportErrorJsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false,
        };

        /// <summary>
        /// İstemci yalnızca HTTP yanıtına bakabiliyorsa: <c>result</c> kısa özet,
        /// <c>error</c> tür/mesaj, <c>exportDiagnostics</c> ExportDebug ile aynı üretim denemesi.
        /// Eski istemciler için <c>result</c> alanı korunur.
        /// </summary>
        static async Task WriteExportErrorResponseAsync(HttpResponse response, Exception ex, ExportRequest? request = null)
        {
            object? exportDiagnostics = null;
            string? diagnosticsNote = null;
            if (request != null && ExportRequestValidator.TryValidate(request, out _))
            {
                try
                {
                    exportDiagnostics = BuildExportDiagnostics(request);
                }
                catch (Exception diagEx)
                {
                    diagnosticsNote = $"{diagEx.GetType().Name}: {diagEx.Message}";
                }
            }

            var summary = ExportFailureDetail(ex);
            object? hostDebug = null;
            object? requestShape = null;
            try
            {
                hostDebug = BuildHostDebugInfo();
            }
            catch
            {
                /* ignore */
            }

            if (request != null)
            {
                try
                {
                    requestShape = BuildRequestShapeSummary(request);
                }
                catch
                {
                    /* ignore */
                }
            }

            var payload = new
            {
                success = false,
                result = summary,
                error = new
                {
                    type = ex.GetType().FullName ?? ex.GetType().Name,
                    message = ex.Message,
                    inner = ex.InnerException?.Message,
                    stackFirst = FirstStackLine(ex),
                },
                hostDebug,
                requestShape,
                exportHints = BuildExportHints(),
                exportDiagnostics,
                exportDiagnosticsError = diagnosticsNote,
            };

            var json = JsonSerializer.Serialize(payload, ExportErrorJsonOptions);
            var bytes = Encoding.UTF8.GetBytes(json);
            response.StatusCode = 500;
            response.ContentType = "application/json; charset=utf-8";
            response.ContentLength = bytes.Length;
            await response.Body.WriteAsync(bytes, 0, bytes.Length);
        }

        static string FirstStackLine(Exception ex)
        {
            var s = ex.StackTrace;
            if (string.IsNullOrEmpty(s))
                return "—";
            var n = s.IndexOf('\r');
            if (n < 0)
                n = s.IndexOf('\n');
            return n < 0 ? s.Trim() : s.Substring(0, n).Trim();
        }

        static Task WriteBinaryExportAsync(HttpResponse response, byte[] bytes, string contentType, string fileName)
        {
            response.StatusCode = StatusCodes.Status200OK;
            response.ContentType = contentType;
            response.Headers["X-Content-Type-Options"] = "nosniff";
            response.Headers["Content-Disposition"] = $"attachment; filename=\"{fileName}\"";
            response.ContentLength = bytes.Length;
            return response.Body.WriteAsync(bytes, 0, bytes.Length);
        }

        static IActionResult JsonExportBase64Ok(string fileName, byte[] bytes) =>
            new JsonResult(new
            {
                result = new
                {
                    fileName,
                    fileBase64 = Convert.ToBase64String(bytes),
                    sizeBytes = bytes.Length,
                },
                success = true,
            })
            {
                ContentType = "application/json; charset=utf-8",
            };

        static IActionResult JsonExportBase64Error(Exception ex) =>
            new JsonResult(new { result = ExportFailureDetail(ex), success = false })
            {
                StatusCode = 500,
                ContentType = "application/json; charset=utf-8",
            };

        static bool TryBuildExcelBytes(ExportRequest request, out byte[] bytes, out string? badRequestMessage)
        {
            bytes = Array.Empty<byte>();
            badRequestMessage = null;
            try
            {
                using var stream = new MemoryStream();
                MukayeseExcelBuilder.Write(stream, request);
                bytes = stream.ToArray();
                return true;
            }
            catch (InvalidOperationException ex)
            {
                badRequestMessage = ex.Message;
                return false;
            }
        }

        static bool TryBuildWordBytes(ExportRequest request, out byte[] bytes, out string? badRequestMessage)
        {
            bytes = Array.Empty<byte>();
            badRequestMessage = null;
            try
            {
                using var stream = new MemoryStream();
                MukayeseWordBuilder.Write(stream, request);
                bytes = stream.ToArray();
                return true;
            }
            catch (InvalidOperationException ex)
            {
                badRequestMessage = ex.Message;
                return false;
            }
        }

        static byte[] BuildPdfBytes(ExportRequest request)
        {
            using var stream = new MemoryStream();
            // Eski PDF (Satın Alma Teklif Değerlendirme ve Karar Formu):
            // MukayesePdfBuilderLegacy.Write(request, stream);
            MukayesePdfBuilder.Write(request, stream);
            return stream.ToArray();
        }

        [HttpGet]
        [ActionName("Ping")]
        [NoRequestHeaders]
        [NoResponseHeaders]
        public string Ping()
        {
            return "TeklifDegerlendirme API Controller is ok";
        }

        /// <summary>
        /// Export ile aynı JSON gövdesini alır; dosya üretmez. Payload / model binding / doğrulama debug.
        /// Yanıt: <c>{ result: { ... }, success: true }</c>
        /// </summary>
        [HttpPost]
        [ActionName("ExportDebug")]
        [NoRequestHeaders]
        [NoResponseHeaders]
        public IActionResult ExportDebug([FromBody] ExportRequest? request)
        {
            try
            {
                var validationOk = ExportRequestValidator.TryValidate(request, out var validationError);
                string? firstMaterial = null;
                int? firstQuotes = null;
                if (request?.Items != null && request.Items.Count > 0)
                {
                    firstMaterial = request.Items[0].Material;
                    firstQuotes = request.Items[0].Quotes?.Count;
                }

                ExportDiagnosticsSnapshot? diag = null;
                if (validationOk && request != null)
                    diag = BuildExportDiagnostics(request);

                object? shape = null;
                if (request != null)
                {
                    try
                    {
                        shape = BuildRequestShapeSummary(request);
                    }
                    catch
                    {
                        shape = new { error = "requestShape özetlenemedi" };
                    }
                }

                return new JsonResult(new
                {
                    result = new
                    {
                        requestNull = request == null,
                        itemCount = request?.Items?.Count ?? 0,
                        validationOk,
                        validationError = validationOk ? null : validationError,
                        currency = request?.Currency,
                        currencySymbol = request?.CurrencySymbol,
                        teklifGrupNo = request?.TeklifGrupNo,
                        documentDate = request?.DocumentDate,
                        firstItemMaterial = firstMaterial,
                        firstItemQuoteCount = firstQuotes,
                        serverTimeUtc = DateTime.UtcNow.ToString("o"),
                        pdfSharpAssemblyVersion = diag?.PdfSharpAssemblyVersion,
                        pdfPipeline = diag?.PdfPipeline,
                        exportPdfPathDryRun = diag?.ExportPdfPathDryRun,
                        excelDryRun = diag?.ExcelDryRun,
                        wordDryRun = diag?.WordDryRun,
                        timingsMs = diag?.TimingsMs,
                        hostDebug = diag?.Host ?? BuildHostDebugInfo(),
                        requestShape = diag?.RequestShape ?? shape,
                        exportHints = diag?.ExportHints ?? BuildExportHints(),
                    },
                    success = true,
                })
                {
                    ContentType = "application/json; charset=utf-8",
                };
            }
            catch (Exception ex)
            {
                object? hostOnFail = null;
                try
                {
                    hostOnFail = BuildHostDebugInfo();
                }
                catch
                {
                    /* ignore */
                }

                return new JsonResult(new
                {
                    result = ExportFailureDetail(ex),
                    success = false,
                    hostDebug = hostOnFail,
                    exportHints = BuildExportHints(),
                })
                {
                    StatusCode = 500,
                    ContentType = "application/json; charset=utf-8",
                };
            }
        }

        /// <summary>PDF ile aynı: doğrudan gövde yazımı; <see cref="NoResponseHeadersAttribute"/> yok.</summary>
        [HttpPost]
        [ActionName("ExportExcel")]
        [NoRequestHeaders]
        public async Task<IActionResult> ExportExcel([FromBody] ExportRequest? request)
        {
            try
            {
                if (!ExportRequestValidator.TryValidate(request, out var errorMessage))
                    return BadRequest(errorMessage);

                if (!TryBuildExcelBytes(request!, out var bytes, out var badMsg))
                    return BadRequest(badMsg);

                var fileName = ExportAttachmentNames.Build(request!, "xlsx");
                await WriteBinaryExportAsync(Response, bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    fileName);
                return new EmptyResult();
            }
            catch (Exception ex)
            {
                if (!Response.HasStarted)
                    await WriteExportErrorResponseAsync(Response, ex, request);
                return new EmptyResult();
            }
        }

        [HttpPost]
        [ActionName("ExportExcelBase64")]
        [NoRequestHeaders]
        [NoResponseHeaders]
        public IActionResult ExportExcelBase64([FromBody] ExportRequest? request)
        {
            try
            {
                if (!ExportRequestValidator.TryValidate(request, out var errorMessage))
                    return BadRequest(errorMessage);

                if (!TryBuildExcelBytes(request!, out var bytes, out var badMsg))
                    return BadRequest(badMsg);

                var fileName = ExportAttachmentNames.Build(request!, "xlsx");
                return JsonExportBase64Ok(fileName, bytes);
            }
            catch (Exception ex)
            {
                return JsonExportBase64Error(ex);
            }
        }

        /// <summary>
        /// PDF: FileResult bazı CSP/proxy zincirlerinde 500 + boş gövde üretebiliyor; yanıtı doğrudan yazıyoruz.
        /// <see cref="NoResponseHeadersAttribute"/> bu aksiyonda kullanılmıyor — Content-Type/Disposition engellenmesin.
        /// </summary>
        [HttpPost]
        [ActionName("ExportPdf")]
        [NoRequestHeaders]
        public async Task<IActionResult> ExportPdf([FromBody] ExportRequest? request)
        {
            try
            {
                if (!ExportRequestValidator.TryValidate(request, out var errorMessage))
                    return BadRequest(errorMessage);

                var pdfBytes = BuildPdfBytes(request!);
                var fileName = ExportAttachmentNames.Build(request!, "pdf");
                await WriteBinaryExportAsync(Response, pdfBytes, "application/pdf", fileName);
                return new EmptyResult();
            }
            catch (Exception ex)
            {
                if (!Response.HasStarted)
                    await WriteExportErrorResponseAsync(Response, ex, request);
                return new EmptyResult();
            }
        }

        /// <summary>
        /// PDF’i JSON içinde Base64 döner — ExportDebug ile aynı yanıt tipi.
        /// İstemci (axios) binary yanıtı bozduğunda veya proxy PDF’i kestiğinde yedek indirme yolu.
        /// </summary>
        [HttpPost]
        [ActionName("ExportPdfBase64")]
        [NoRequestHeaders]
        [NoResponseHeaders]
        public IActionResult ExportPdfBase64([FromBody] ExportRequest? request)
        {
            try
            {
                if (!ExportRequestValidator.TryValidate(request, out var errorMessage))
                    return BadRequest(errorMessage);

                var pdfBytes = BuildPdfBytes(request!);
                var fileName = ExportAttachmentNames.Build(request!, "pdf");
                return new JsonResult(new
                {
                    result = new
                    {
                        fileName,
                        pdfBase64 = Convert.ToBase64String(pdfBytes),
                        sizeBytes = pdfBytes.Length,
                    },
                    success = true,
                })
                {
                    ContentType = "application/json; charset=utf-8",
                };
            }
            catch (Exception ex)
            {
                return JsonExportBase64Error(ex);
            }
        }

        static byte[] BuildOnayPdfBytes(ExportRequest request)
        {
            using var stream = new MemoryStream();
            DegerlendirmeOnayPdfBuilder.Write(request, stream);
            return stream.ToArray();
        }

        /// <summary>ONAY BELGESİ PDF — seçili firma başına form kopyası.</summary>
        [HttpPost]
        [ActionName("ExportOnayPdf")]
        [NoRequestHeaders]
        public async Task<IActionResult> ExportOnayPdf([FromBody] ExportRequest? request)
        {
            try
            {
                if (!ExportRequestValidator.TryValidate(request, out var errorMessage))
                    return BadRequest(errorMessage);

                var pdfBytes = BuildOnayPdfBytes(request!);
                var fileName = ExportAttachmentNames.BuildOnay(request!, "pdf");
                await WriteBinaryExportAsync(Response, pdfBytes, "application/pdf", fileName);
                return new EmptyResult();
            }
            catch (Exception ex)
            {
                if (!Response.HasStarted)
                    await WriteExportErrorResponseAsync(Response, ex, request);
                return new EmptyResult();
            }
        }

        /// <summary>ONAY BELGESİ PDF — JSON+Base64.</summary>
        [HttpPost]
        [ActionName("ExportOnayPdfBase64")]
        [NoRequestHeaders]
        [NoResponseHeaders]
        public IActionResult ExportOnayPdfBase64([FromBody] ExportRequest? request)
        {
            try
            {
                if (!ExportRequestValidator.TryValidate(request, out var errorMessage))
                    return BadRequest(errorMessage);

                var pdfBytes = BuildOnayPdfBytes(request!);
                var fileName = ExportAttachmentNames.BuildOnay(request!, "pdf");
                return new JsonResult(new
                {
                    result = new
                    {
                        fileName,
                        pdfBase64 = Convert.ToBase64String(pdfBytes),
                        sizeBytes = pdfBytes.Length,
                    },
                    success = true,
                })
                {
                    ContentType = "application/json; charset=utf-8",
                };
            }
            catch (Exception ex)
            {
                return JsonExportBase64Error(ex);
            }
        }

        [HttpPost]
        [ActionName("ExportWord")]
        [NoRequestHeaders]
        public async Task<IActionResult> ExportWord([FromBody] ExportRequest? request)
        {
            try
            {
                if (!ExportRequestValidator.TryValidate(request, out var errorMessage))
                    return BadRequest(errorMessage);

                if (!TryBuildWordBytes(request!, out var bytes, out var badMsg))
                    return BadRequest(badMsg);

                var fileName = ExportAttachmentNames.Build(request!, "docx");
                await WriteBinaryExportAsync(Response, bytes,
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    fileName);
                return new EmptyResult();
            }
            catch (Exception ex)
            {
                if (!Response.HasStarted)
                    await WriteExportErrorResponseAsync(Response, ex, request);
                return new EmptyResult();
            }
        }

        [HttpPost]
        [ActionName("ExportWordBase64")]
        [NoRequestHeaders]
        [NoResponseHeaders]
        public IActionResult ExportWordBase64([FromBody] ExportRequest? request)
        {
            try
            {
                if (!ExportRequestValidator.TryValidate(request, out var errorMessage))
                    return BadRequest(errorMessage);

                if (!TryBuildWordBytes(request!, out var bytes, out var badMsg))
                    return BadRequest(badMsg);

                var fileName = ExportAttachmentNames.Build(request!, "docx");
                return JsonExportBase64Ok(fileName, bytes);
            }
            catch (Exception ex)
            {
                return JsonExportBase64Error(ex);
            }
        }
    }
}
