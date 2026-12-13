// Mukayese export (Excel / PDF / Word) — CSP workflow byte[] üretimi
//
// CANONICAL KAYNAK: CspReference/TeklifDegerlendirmeFlow.snippet.cs
// DTO/Request: CspReference/MukayeseExportDataSources.snippet.cs → BC_SatinAlma_Teklif/DTO/MukayeseExportDataSources.cs
//
// Kopyalanacak builder/validator sınıfları (BC_SatinAlma_Teklif projesine):
//   Models/ExportModels.cs
//   Services/MukayeseExcelBuilder.cs, MukayesePdfBuilder.cs, MukayeseWordBuilder.cs
//   Services/MukayeseExportCommon.cs, Services/ExportAttachmentNames.cs
//   Services/PdfFontResolver.cs (+ uygulama başında GlobalFontSettings.FontResolver)
//   Validation/ExportRequestValidator.cs
//
// Execute özeti:
//   var request = BuildExportRequestFromForm(Document1.Controls, _workflowData.Context, ServiceAPI, _workflowData.General.ProjectName);
//   var pdfBytes = BuildMukayesePdfBytes(request);
//   UploadToDm(..., bytes, "application/pdf");
