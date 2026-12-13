using System;
using System.Collections.Generic;
using System.Linq;
using BC_SatinAlma_Teklif.DTO;
using Bimser.Synergy.Entities.Workflow.Enums;
using Bimser.Synergy.Entities.Workflow.EventArguments;
using Bimser.Synergy.Entities.Workflow.Models.Properties;
using Bimser.Synergy.Entities.Workflow.EventArguments;
using Bimser.CSP.Runtime.Common.Extensions;
using Bimser.CSP.Workflow.Api.Steps;
using Bimser.Synergy.Entities.Workflow.Interface.Properties;
using BC_SatinAlma_Teklif.DataSources;
using Bimser.CSP.DataSource.Api;
using BC_SatinAlma_Teklif.DTO;
using Bimser.Synergy.Entities.Workflow.Models.Properties;
using Bimser.Synergy.Entities.Workflow.Runtime.Models.Controller;
using BC_SatinAlma_Teklif.Helpers;
using Bimser.Synergy.Entities.Shared.Business.Objects;
using Bimser.Synergy.ServiceAPI.Models.Form;
using Bimser.Synergy.ServiceAPI.Models.Workflow;
using BC_SatinAlma_Teklif.Models;
using BC_SatinAlma_Teklif.Services;
using System.IO;
using System.Text;
using BC_SatinAlma_Teklif.Validation;
using System.Globalization;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;
using System.Net;
using System.Net.Mail;
using Bimser.CSP.FormControls.Controls;
using Bimser.Framework.Entities;


namespace BC_SatinAlma_Teklif.Flows
{
    public partial class TeklifMainFlow
    {

        public void FuncTeklifCancelled_Execute(object sender, OnExecuteEventArguments args)
        {
            DocTeklif.Controls["nboxTeklifVermeDocumentId"].Value = null;
            DocTeklif.Controls["chcIptalEdildi"].Value = true;
            DocTeklif.SaveDocument();
        }

        public void FncLinkDocTeklifVermeToDocTeklif_Execute(object sender, OnExecuteEventArguments args)
        {
            DocTeklif.Controls["nboxTeklifVermeDocumentId"].Value = DocTeklifVerme.DocumentId;
            DocTeklif.SaveDocument();
        }
        public class TimeoutDTO
        {
            public int nboxTeklifHatirlatmaSuresi { get; set; }
        }
        public void FuncSetReminderTimeout_Execute(object sender, OnExecuteEventArguments args)
        {
            var timeoutQuery = DataSourceApi.GetData<TimeoutDTO, getTeklifReminderTimeoutRequest>("getTeklifReminderTimeout", new getTeklifReminderTimeoutRequest(), Context);
            var timeoutItem = timeoutQuery.FirstOrDefault();
            LogExtension.Log(timeoutItem, args.Context);
            if (timeoutItem != null)
            {
                int reminderTimeoutHour = timeoutItem.nboxTeklifHatirlatmaSuresi;

                object dateValue = DocTeklif.Controls["dtTeklifGecerlilikTarihi"].Value;

                DateTimeOffset teklifGecerlilikOffset;

                if (dateValue is DateTimeOffset dto)
                {
                    teklifGecerlilikOffset = dto;
                }
                else if (dateValue is DateTime dt)
                {
                    teklifGecerlilikOffset = new DateTimeOffset(dt);
                }
                else
                {
                    teklifGecerlilikOffset = DateTimeOffset.Parse(dateValue.ToString());
                }

                DateTimeOffset reminderDate =
                    teklifGecerlilikOffset.AddHours(-reminderTimeoutHour);

                LogExtension.Log(teklifGecerlilikOffset, args.Context);
                LogExtension.Log(reminderDate, args.Context);

                double timeoutHour =
                    (reminderDate.UtcDateTime - DateTimeOffset.UtcNow.UtcDateTime).TotalHours;

                LogExtension.Log(timeoutHour, args.Context);

                FlowPauserForTeklifVerme.TimeoutHour =
                    timeoutHour > 0
                        ? (int)Math.Ceiling(timeoutHour)
                        : 24;
            }
        }

        public void FuncTransferMailMessage_Execute(object sender, OnExecuteEventArguments args)
        {
            SendReminderMail.Message = SendTeklifMail.Message;
        }


        public void FncPrepareTeklifVermeExcel_Execute(object sender, OnExecuteEventArguments args)
        {
            var controls = DocTeklif.Controls;
            string teklifYontemi = controls["lsbTeklifYontemi"].Text.ToString();

            if (teklifYontemi.Contains("Excel"))
            {
                const bool allowEditOfferedQty = true; // süreç parametresine bağlayabilirsiniz

                var req = BuildTeklifVermeExportRequest(controls, allowEditOfferedQty, Context);

                if (string.IsNullOrWhiteSpace(req.BelgeNo))
                    throw new Exception("Belge no (docTeklifNo) boş; Excel üretilemez.");

                var gridData = GridData.FromControl(controls["dgTeklifDetaylari"]);
                var rows = gridData?.Rows;
                if (rows == null || rows.Count == 0)
                    throw new Exception("Kalem grid'i (dgTeklifDetaylari) boş; Excel üretilemez.");

                req.Lines = MapTeklifVermeGridLines(rows);

                if (!TeklifVermeExportRequestValidator.TryValidate(req, out var err))
                    throw new Exception(err);

                using var ms = new MemoryStream();
                var metadata = CreateMetadataFromBuilder(ms, req);
                var bytes = ms.ToArray();

                var fileName = ExportAttachmentNames.BuildTeklifVerme(req, metadata.ExportGuid, "xlsx");
                VarTeklifExcelFileName.Value = fileName;
                string dmPath = $"Dokümanlar/Satın Alma/Teklif/Teklif Verme/Teklif Excelleri/{fileName}";
                dmPath = dmPath.Normalize(NormalizationForm.FormC);

                string excelMimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                var uploadResponse = DMHelper.UploadDocumentWithByteArray(ServiceAPI, dmPath, bytes, excelMimeType);
                if (!uploadResponse.Success)
                    throw new Exception(uploadResponse.Result);

                DocTeklif.Controls["tboxTeklifExportGuid"].Value = metadata.ExportGuid;
                //SaveExportMetadataToForm(controls, metadata);

                DMHelper.AddFiletoRelatedDocument(
                    ServiceAPI,
                    DocTeklif,
                    dmPath,
                    "rdTeklifExcel",
                    _workflowData.Context,
                    "xlsx");
            }

        }

        /// <summary>
        /// ExcelBuilder.Write sarmalayıcı — ayrı CreateFromBuilder sınıfı yok; metadata buradan gelir.
        /// </summary>
        static TeklifVermeExportMetadata CreateMetadataFromBuilder(MemoryStream ms, TeklifVermeExportRequest req) =>
            TeklifVermeExcelBuilder.Write(ms, req);

        static TeklifVermeExportRequest BuildTeklifVermeExportRequest(
            dynamic controls,
            bool allowEditOfferedQty,
            IContext context)
        {
            return new TeklifVermeExportRequest
            {
                BelgeNo = ControlText(controls, "docTeklifNo"),
                BelgeTarihi = ControlText(controls, "docCreateDate"),
                TeklifNo = ControlText(controls, "docTeklifNo"),
                TeklifGecerlilikTarihi = ControlText(controls, "dtTeklifGecerlilikTarihi"),
                SatinAlmaYontemi = ControlText(controls, "rdlSatinAlmaYontemi"),
                FirmaKodu = ControlText(controls, "tboxFirmaKodu"),
                FirmaAdi = ControlText(controls, "tboxFirma"),
                FirmaYetkilisi = ControlText(controls, "tboxFirmaYetkiliAdSoyad"),
                YetkiliEmail = ControlText(controls, "tboxFirmaYetkilieMail"),
                DipToplamParaBirimi = ResolveDipToplamParaBirimi(controls),
                KurTarihi = ResolveKurTarihi(controls),
                ExchangeRates = FetchExchangeRates(controls, context),
                AllowEditOfferedQty = allowEditOfferedQty,
                GenelAciklama = null,
                TeklifiSunanAdSoyad = null,
                Lines = new List<TeklifVermeLineItem>(),
            };
        }

        /// <summary>
        /// Grid'den yalnızca kilit (talep) alanları okunur.
        /// TeklifVerilenMiktar başlangıçta TalepMiktari ile doldurulur; birim fiyat / teslim / teklif açıklama Excel'de doldurulur.
        /// </summary>
        static List<TeklifVermeLineItem> MapTeklifVermeGridLines(IEnumerable<dynamic> rows)
        {
            var lines = new List<TeklifVermeLineItem>();

            foreach (var row in rows)
            {
                if (row?.Cells == null)
                    continue;

                var cells = row.Cells;
                var talepMiktari = TeklifVermeExportCommon.GridCellDouble(cells, "TalepMiktari");

                lines.Add(new TeklifVermeLineItem
                {
                    Tipi = TeklifVermeExportCommon.GridCellText(cells, "TipText"),
                    Kodu = TeklifVermeExportCommon.GridCellText(cells, "KoduTEXT"),
                    Tanim = TeklifVermeExportCommon.GridCellText(cells, "MalzemeTanim"),
                    TeknikTanim = TeklifVermeExportCommon.GridCellText(cells, "MalzemeTeknikTanim"),
                    AnaGrubu = TeklifVermeExportCommon.GridCellText(cells, "AnaGrupText"),
                    AltGrubu = TeklifVermeExportCommon.GridCellText(cells, "AltGrupText"),
                    Marka = TeklifVermeExportCommon.GridCellText(cells, "Marka"),
                    Model = TeklifVermeExportCommon.GridCellText(cells, "Model"),
                    TalepMiktari = talepMiktari,
                    TeklifVerilenMiktar = talepMiktari,
                    Birim = TeklifVermeExportCommon.GridCellText(cells, "BirimText"),
                    ParaBirimi = TeklifVermeExportCommon.GridCellText(cells, "ParaBirimiTEXT"),
                    KdvOrani = TeklifVermeExportCommon.GridCellDouble(cells, "KDVOrani"),
                    IskontoYuzde = TeklifVermeExportCommon.GridCellDouble(cells, "Iskonto"),
                    IstenenTeslimTarihi = TeklifVermeExportCommon.GridCellDateTimeText(cells, "dtIstenenTeslimTarihi"),
                    Aciklama = TeklifVermeExportCommon.GridCellText(cells, "TeklifAciklama"), //özellikle TeklifAciklama Aciklama alanı Talep açıklaması çünkü
                    TeklifVerilenBirimFiyat = null,
                    TeslimTarihi = null,
                    TeklifAciklama = null, //burası TeklifVermeAciklama teklif vermede
                });
            }

            return lines;
        }

        static void SaveExportMetadataToForm(dynamic controls, TeklifVermeExportMetadata metadata)
        {
            // SetControlText(controls, "tboxTeklifExportGuid", metadata.ExportGuid);
            // SetControlText(controls, "tboxCspTeklifExportUtc", metadata.ExportUtc);
            // SetControlText(controls, "tboxCspTeklifLineCount",
            //     metadata.LineCount.ToString(CultureInfo.InvariantCulture));
            // SetControlText(controls, "tboxCspTeklifFirstDataRow",
            //     metadata.FirstDataRow.ToString(CultureInfo.InvariantCulture));
            // SetControlText(controls, "tboxCspTeklifLastDataRow",
            //     metadata.LastDataRow.ToString(CultureInfo.InvariantCulture));
            // SetControlText(controls, "tboxCspTeklifAllowEditQty",
            //     metadata.AllowEditOfferedQty ? "true" : "false");
        }

        static void SetControlText(dynamic controls, string name, string? value)
        {
            try
            {
                var c = controls[name];
                if (c == null)
                    return;
                c.Text = value ?? "";
                c.Value = value ?? "";
            }
            catch
            {
                // Gizli alan yoksa atla
            }
        }

        static string ControlText(dynamic controls, string name)
        {
            try
            {
                var text = controls[name]?.Text;
                if (text == null)
                    return "";
                if (text is string s)
                    return s.Trim();
                return Convert.ToString(text, CultureInfo.InvariantCulture)?.Trim() ?? "";
            }
            catch
            {
                return "";
            }
        }

        static string ResolveDipToplamParaBirimi(dynamic controls)
        {
            var pb = ControlText(controls, "tboxDipToplamParaBirimi");
            if (!string.IsNullOrWhiteSpace(pb))
                return pb.Trim();
            return "TRY";
        }

        static string? ResolveKurTarihi(dynamic controls)
        {
            var d = ControlText(controls, "dtKurTarihi");
            if (!string.IsNullOrWhiteSpace(d))
                return d;
            return ControlText(controls, "docDate");
        }

        static List<TeklifVermeExchangeRate> FetchExchangeRates(dynamic controls, IContext context)
        {
            var list = new List<TeklifVermeExchangeRate>();

            try
            {
                var teklifGrupNo = ControlText(controls, "tboxteklifGrupNo");
                var exchangeRatesQueryResult = DataSourceApi.GetData<ExchangeRatesTodayDTO, getExchangeRatesTodayRequest>("getExchangeRatesToday", new getExchangeRatesTodayRequest { }, context);

                if (exchangeRatesQueryResult == null)
                    return list;

                foreach (var row in exchangeRatesQueryResult)
                {
                    if (row == null)
                        continue;

                    var pb = Convert.ToString(row.CurrencyCode, CultureInfo.InvariantCulture)?.Trim();
                    if (string.IsNullOrEmpty(pb))
                        continue;

                    if (row.ForexSelling <= 0)
                        continue;

                    list.Add(new TeklifVermeExchangeRate
                    {
                        ParaBirimi = pb.ToUpperInvariant(),
                        TryKuru = row.ForexSelling,
                    });
                }
            }
            catch
            {
                // Kur servisi yoksa tek PB (TRY) senaryosunda boş liste yeterli
            }

            if (list.Count == 0)
                list.Add(new TeklifVermeExchangeRate { ParaBirimi = "TRY", TryKuru = 1d });

            return list;
        }

        //TODO
        /// <summary>Form metadata alanlarından son export kaydını okur (verify / import).</summary>
        // static TeklifVermeExportMetadata? LoadExportMetadataFromForm(dynamic controls)
        // {
        //     if (!int.TryParse(ControlText(controls, "tboxCspTeklifLineCount"), NumberStyles.Integer,
        //             CultureInfo.InvariantCulture, out var lineCount))
        //         lineCount = 0;
        //     if (!int.TryParse(ControlText(controls, "tboxCspTeklifFirstDataRow"), NumberStyles.Integer,
        //             CultureInfo.InvariantCulture, out var firstRow))
        //         firstRow = 0;
        //     if (!int.TryParse(ControlText(controls, "tboxCspTeklifLastDataRow"), NumberStyles.Integer,
        //             CultureInfo.InvariantCulture, out var lastRow))
        //         lastRow = 0;
        //     bool.TryParse(ControlText(controls, "tboxCspTeklifAllowEditQty"), out var allowEditQty);

        //     var guid = ControlText(controls, "tboxCspTeklifExportGuid");
        //     if (string.IsNullOrWhiteSpace(guid))
        //         return null;

        //     return new TeklifVermeExportMetadata
        //     {
        //         ExportGuid = guid,
        //         BelgeNo = ControlText(controls, "docTeklifNo"),
        //         ExportUtc = ControlText(controls, "tboxCspTeklifExportUtc"),
        //         LineCount = lineCount,
        //         AllowEditOfferedQty = allowEditQty,
        //         FirstDataRow = firstRow,
        //         LastDataRow = lastRow,
        //     };
        // }


        public void SendReminderMail_OnAfterExecution(object sender, OnAfterExecutionArguments args)
        {
            VarHatirlatmaGonderildi.Value = true;
        }

        public class ReminderDTO
        {
            public int nboxTeklifHatirlatmaSuresi { get; set; }
        }

        public void FuncControlValidDate_Execute(object sender, OnExecuteEventArguments args)
        {
            // bool hatirlatmaGonderildi = Convert.ToBoolean(VarHatirlatmaGonderildi.Value);
            // if(hatirlatmaGonderildi == true) return;

            // var reminderQuery = DataSourceApi.GetData<ReminderDTO,getTeklifReminderRequest>("getTeklifReminder",new getTeklifReminderRequest(),Context); 
            // var timeoutItem = reminderQuery.FirstOrDefault();
            // LogExtension.Log(timeoutItem,args.Context);
            // if (timeoutItem == null)
            // {
            //     return;
            // }

            // int reminderDuration = timeoutItem.nboxTeklifHatirlatmaSuresi;

            // DateTime gecerlilikTarihi = Convert.ToDateTime(DocTeklif.Controls["dtTeklifGecerlilikTarihi"].Value);

            // if (!hatirlatmaGonderildi && DateTime.Now.AddHours(reminderDuration) >= gecerlilikTarihi)
            // {
            //     VarHatirlatmaGerekli.Value = true;
            // }
        }

        public void FncFillSatGroups_Execute(object sender, OnExecuteEventArguments args)
        {
            var teklifSatGrup = new List<SATGrupDTO>();

            teklifSatGrup = DataSourceApi.GetData<SATGrupDTO, getTeklifSATGrubuRequest>("getTeklifSATGrubu", new getTeklifSATGrubuRequest(), Context);
            foreach (var row in teklifSatGrup)
            {
                PositionGroupSatGrubu.AddConstantPosition(row.POSITIONID);
                PositionGroupSatGrubu2.AddConstantPosition(row.POSITIONID);
                PositionGroupSatGrubu3.AddConstantPosition(row.POSITIONID);
            }
        }

        public void FlowState10_OnAfterExecution(object sender, OnAfterExecutionArguments args)
        {
            //2.dokümana geçmeden yüklenme animasyonu durmuyor Toolbar buton daha iyi olabilir zaten
            // if(PositionGroupSatGrubu2.Documents.Count > 0)
            //     PositionGroupSatGrubu2.Documents.Clear();

            // PositionGroupSatGrubu2.AddDocument(DocTeklif,viewName:"default",allowEdit: false);
        }

        public void FuncAddTeklifVermeDocument_Execute(object sender, OnExecuteEventArguments args)
        {
            var subFlowProcessId = Convert.ToInt64(VarStartedTeklifVermeSubFlowProcessId.Value);
            DocTeklif.Controls["nboxTeklifVermeProcessId"].Value = subFlowProcessId;
            var teklifVermeProcessDetail = DataSourceApi.GetData<TeklifVermeDTO, getTeklifVermeProcessByIdRequest>("getTeklifVermeProcessById", new getTeklifVermeProcessByIdRequest
            {
                prmProcessId = subFlowProcessId
            }, Context);
            var subFlowrequestId = teklifVermeProcessDetail.FirstOrDefault().RequestId;
            DocTeklif.Controls["nboxTeklifVermeRequestId"].Value = subFlowrequestId;
            DocTeklif.Controls["nboxTeklifVermeDocumentId"].Value = DocTeklifVerme.DocumentId;
            DocTeklif.SaveDocument();
        }

        public void FuncPrepareMail_Execute(object sender, OnExecuteEventArguments args)
        {
            // VarHatirlatmaGerekli.Value = false;
            // VarHatirlatmaGonderildi.Value = false;

            string teklifYontemi = DocTeklif.Controls["lsbTeklifYontemi"].Text.ToString();

            var hasLink = teklifYontemi.Contains("Link");
            var hasExcel = teklifYontemi.Contains("Excel");

            string teklifLinki = varTeklifLinki.Value?.ToString() ?? "";

            if (hasLink && hasExcel)
            {
                string template = varHTMLTeklifMailTemplateLinkVeExcel.Value?.ToString() ?? "";
                SendTeklifMail.Message = template.Replace("%%FORM_URL%%", teklifLinki);

                string excelFileName = VarTeklifExcelFileName.Value.ToString();
                string dmPath = $"Dokümanlar/Satın Alma/Teklif/Teklif Verme/Teklif Excelleri/{excelFileName}";
                var excelFile = DMHelper.GetFileByPath(ServiceAPI, dmPath, args.Context).Result;
                var excelFileDownloadUrl = DMHelper.GetDownloadUrlBySecretKey(ServiceAPI, excelFile).Result;
                byte[] excelData = ServiceAPI.DocumentManagement.DownloadAsync(excelFileDownloadUrl).Result;
                SendTeklifMailWithSmtp(
                    DocTeklif.Controls["tboxFirmaYetkilieMail"].Value.ToString(),
                    template.Replace("%%FORM_URL%%", teklifLinki),
                    excelData,
                    excelFileName,
                    args
                );
            }
            else if (hasLink)
            {
                string template = varHTMLTeklifMailTemplateLink.Value?.ToString() ?? "";
                SendTeklifMail.Message = template.Replace("%%FORM_URL%%", teklifLinki);
            }
            else if (hasExcel)
            {
                SendTeklifMail.Message = varHTMLTeklifMailTemplateExcel.Value?.ToString() ?? "";
                LogExtension.Log("sadece excel", args.Context);
            }
            else
            {
                string template = varHTMLTeklifMailTemplateLink.Value?.ToString() ?? "";
                SendTeklifMail.Message = template.Replace("%%FORM_URL%%", teklifLinki);
            }

            foreach (var position in PositionGroupSatGrubu.Positions)
            {
                var userid = GetUserByPosition(position.Id, args.Context);
                var user = ServiceAPI.HumanResources.GetUserByUserId(userid.Value).Result.Result;
                SendTeklifMail.AddCC(user.EMail.Value);
                SendReminderMail.AddCC(user.EMail.Value);
            }

            GridData gdMailList = GridData.FromControl(DocTeklif.Controls["dgMailList"]);
            if (gdMailList.Rows.Count > 0)
            {
                foreach (var row in gdMailList.Rows)
                {
                    string mailType = row.Cells.FirstOrDefault(c => c.Name == "MailType")?.Value?.ToString();
                    string mailAddress = row.Cells.FirstOrDefault(c => c.Name == "MailAdress")?.Value?.ToString();

                    if (string.IsNullOrWhiteSpace(mailAddress))
                        continue;

                    switch (mailType?.ToUpperInvariant())
                    {
                        case "TO":
                            SendTeklifMail.AddTO(mailAddress);
                            break;

                        case "CC":
                            SendTeklifMail.AddCC(mailAddress);
                            break;

                        case "BCC":
                            SendTeklifMail.AddBCC(mailAddress);
                            break;
                    }
                }
            }

        }

        public void FuncLinkCreate_Execute(object sender, OnExecuteEventArguments args)
        {
            string teklifYontemi = DocTeklif.Controls["lsbTeklifYontemi"].Text.ToString();
            var hasLink = teklifYontemi.Contains("Link");
            if (hasLink)
            {
                var subFlowProcessId = Convert.ToInt64(VarStartedTeklifVermeSubFlowProcessId.Value);

                var subflowRequest = ServiceAPI.WorkflowManager.GetWaitingProcessRequests(subFlowProcessId).Result;
                var subflowPositionStepRequest = subflowRequest.Result.First(x => x.StepName == "PosTeklifVerecek");
                var waitingSubFlowRequestId = subflowPositionStepRequest.RequestId;

                var teklifUser = ServiceAPI.HumanResources.GetUserByUserName("TeklifUser").Result.Result;
                long teklifUserId = teklifUser.Id.Value;
                string processLink = CreateLinkHelper.CreateProcessRequestLink(args.Context, subFlowProcessId, waitingSubFlowRequestId, teklifUserId);
                LogExtension.Log(processLink, args.Context);
                varTeklifLinki.Value = processLink;
                DocTeklif.Controls["tboxFormLinki"].Value = processLink;
                DocTeklif.SaveDocument();
            }

        }

        public void FuncStartTeklifVermeFlow_Execute(object sender, OnExecuteEventArguments args)
        {
            var teklifVermeFlow = ServiceAPI.WorkflowManager.Create(_workflowData.General.ProjectName, "TeklifVermeFlow").Result;
            var formTeklifVerme = teklifVermeFlow.Documents["DocTeklifVerme"].FormInstance;
            formTeklifVerme.Controls["tboxTeklifGrupNo"].Value = DocTeklif.Controls["tboxTeklifGrupNo"].Value;
            formTeklifVerme.Controls["tboxTeklifNo"].Value = DocTeklif.Controls["docTeklifNo"].Value;
            formTeklifVerme.Controls["rdlSatinAlmaYontemi"].Value = DocTeklif.Controls["rdlSatinAlmaYontemi"].Value;
            formTeklifVerme.Controls["tboxSurecDurumu"].Value = "Teklif Bekleniyor";
            formTeklifVerme.Controls["tboxFirmaKodu"].Value = DocTeklif.Controls["tboxFirmaKodu"].Value;
            formTeklifVerme.Controls["tboxParaBirimi"].Value = DocTeklif.Controls["tboxParaBirimi"].Value;
            formTeklifVerme.Controls["tboxFirma"].Value = DocTeklif.Controls["tboxFirma"].Value;
            formTeklifVerme.Controls["dtTeklifGecerlilikTarihi"].Value = DocTeklif.Controls["dtTeklifGecerlilikTarihi"].Value;
            formTeklifVerme.Controls["tboxFirmaYetkiliAdSoyad"].Value = DocTeklif.Controls["tboxFirmaYetkiliAdSoyad"].Value;
            formTeklifVerme.Controls["tboxFirmaYetkilieMail"].Value = DocTeklif.Controls["tboxFirmaYetkilieMail"].Value;

            //grid sync
            GridData gdTeklifDetaylari = GridData.FromControl(DocTeklif.Controls["dgTeklifDetaylari"]);
            GridData gdTeklifDetaylariTeklifVerme = GridData.FromControl(formTeklifVerme.Controls["dgTeklifDetaylari"]);

            var targetCols = gdTeklifDetaylariTeklifVerme.Columns;

            foreach (var srcRow in gdTeklifDetaylari.Rows)
            {
                var srcMap = srcRow.Cells.ToDictionary(x => x.Name, x => x);

                var talepMiktariCell = srcRow.Cells.FirstOrDefault(c => c.Name == "TalepMiktari");

                var dstRow = new GridDataRow
                {
                    Cells = new List<GridDataRowCell>()
                };

                foreach (var targetCol in targetCols)
                {
                    var colName = targetCol.Name;

                    switch (colName)
                    {
                        case "chcTeklifeDahil":
                            dstRow.Cells.Add(new GridDataRowCell(
                                true,
                                colName,
                                "true",
                                targetCol
                            ));
                            break;

                        case "TeklifMiktari":
                            dstRow.Cells.Add(new GridDataRowCell(
                                talepMiktariCell?.Value,
                                colName,
                                talepMiktariCell?.Text,
                                targetCol
                            ));
                            break;

                        default:
                            srcMap.TryGetValue(colName, out var srcCell);

                            dstRow.Cells.Add(new GridDataRowCell(
                                srcCell?.Value,
                                colName,
                                srcCell?.Text,
                                targetCol
                            ));
                            break;
                    }
                }

                gdTeklifDetaylariTeklifVerme.Rows.Add(dstRow);
            }

            FormData data = new FormData();
            data.ControlValues.Add("dgTeklifDetaylari", JsonConvert.SerializeObject(gdTeklifDetaylariTeklifVerme));

            //rd sync
            //Bu kod eğer categoryid'ler uyuşuyor ise çalışmaktadır problemli olduğu için vazgeçildi
            // RelatedDocumentsData teklifDocuments = RelatedDocumentsData.FromControl(DocTeklif.Controls["rdEkDokumanlar"]);
            // RelatedDocumentsData teklifVermeDocuments = RelatedDocumentsData.FromControl(formTeklifVerme.Controls["rdTeklifIsteyen"]);
            // teklifDocuments.Files.ForEach(file=> {
            //     teklifVermeDocuments.Files.Add(file);
            // });

            // data.ControlValues.Add("rdTeklifIsteyen",JsonConvert.SerializeObject(teklifVermeDocuments));

            // RelatedDocumentsData teklifExcelDocuments = RelatedDocumentsData.FromControl(DocTeklif.Controls["rdTeklifExcel"]);
            // RelatedDocumentsData teklifVermeExcelDocuments = RelatedDocumentsData.FromControl(formTeklifVerme.Controls["rdTeklifExcel"]);
            // teklifExcelDocuments.Files.ForEach(file=> {
            //     teklifVermeExcelDocuments.Files.Add(file);
            // });

            // data.ControlValues.Add("rdTeklifExcel",JsonConvert.SerializeObject(teklifVermeExcelDocuments));
            SyncRelatedDocuments(DocTeklif.FormInstance, formTeklifVerme, "rdTeklifExcel", "rdTeklifExcel");
            SyncRelatedDocuments(DocTeklif.FormInstance, formTeklifVerme, "rdEkDokumanlar", "rdTeklifIsteyen");

            formTeklifVerme.MergeData(data.ControlValues);

            teklifVermeFlow.ParentProcessId = args.ProcessId;
            teklifVermeFlow.Variables["varParentProcessId"] = args.ProcessId;
            teklifVermeFlow.Variables["varParentDocumentId"] = DocTeklif.DocumentId;
            teklifVermeFlow.Events[4].Validate = false;
            teklifVermeFlow.StartingEvent = teklifVermeFlow.Events[4];


            teklifVermeFlow.SetStarterUserByUserId(args.Context.UserId);

            var saveResponse = teklifVermeFlow.SaveAndContinue().Result;
            VarStartedTeklifVermeSubFlowDocumentId.Value = saveResponse.Forms.First(f => f.DocumentName == "DocTeklifVerme").FormSaveResponse.Result.DocumentId;
            VarStartedTeklifVermeSubFlowProcessId.Value = saveResponse.ProcessId;

        }


        public void PrmPosition_OnAfterEvent(object sender, OnAfterEventArguments args)
        {
            if (args.EventFormId == -1 || args.EventFormId == null)
                return;

            LogExtension.Log(args.EventFormId, args.Context);
            var onayForm = ServiceAPI.FormManager.Create(_workflowData.General.ProjectName, "ModalOnayaGonder", args.EventFormId).Result;
            varSonOnayciUserId.Value = onayForm.Controls["cboxOnayci"].Value;
            LogExtension.Log(varSonOnayciUserId.Value, args.Context);
            PositionLastApprover.Caption["tr-TR"] = onayForm.Controls["cboxOnayci"].Text.ToString();
            PositionLastApprover.Caption["en-US"] = onayForm.Controls["cboxOnayci"].Text.ToString();
        }

        public void FncSiradakiOnayciKontrol_Execute(object sender, OnExecuteEventArguments args)
        {
            var json = varOnaySiraDetay?.Value?.ToString();
            if (string.IsNullOrWhiteSpace(json))
                return;

            var onayciList = JsonConvert.DeserializeObject<List<SiraOnayDetayDTO>>(json);
            if (onayciList == null || onayciList.Count == 0)
                return;

            // Mevcut sıra no
            if (!int.TryParse(varMevcutSiraNo?.Value?.ToString(), out int currentOrderNo))
                return;


            var current = onayciList.FirstOrDefault(o => o.OrderNo == currentOrderNo);
            if (current == null)
                return;

            var type = (current.Type ?? "").Trim();
            varMevcutOnayciTipi.Value = type;

            var editable = current.Editable;


            var actionConditions = ParseActionConditions(current.ActionConditions);

            if (type.Equals("Position", StringComparison.OrdinalIgnoreCase))
            {
                PrmPosition.Caption["tr-TR"] = current.Description;
                PrmPosition.Caption["en-US"] = current.Description;

                long? managerOf = long.TryParse(current.ManagerOf, out var val) ? val : null;

                bool managerExist = true;
                var approverRaw = (current.Approver ?? "").Trim();
                if (long.TryParse(approverRaw, out long approverValue))
                {
                    if (approverValue == -1)
                    {
                        if (PosStarterManager.GetUserInfo().Id != null)
                            PrmPosition.SetFromUser(PosStarterManager.GetUserInfo().Id);
                        else
                            managerExist = false;
                    }
                    else if (approverValue == -2)
                    {
                        PrmPosition.SetFromUser(PosStarterDepartmentManager.GetUserInfo().Id);
                    }
                    else if (approverValue == -3)
                    {
                        if (managerOf.HasValue)
                        {
                            long? userId = GetUserByPosition(managerOf, args.Context);
                            if (userId.HasValue)
                            {
                                long? userManagerId = GetUserManager(userId, args.Context);

                                if (userManagerId.HasValue)
                                    PrmPosition.SetFromUser(userManagerId.Value);
                                else
                                    managerExist = false;
                            }
                            ;
                        }
                    }
                    else
                    {
                        PrmPosition.SetFromPosition(approverValue);
                    }
                }
                if (managerExist)
                {
                    PrmPosition.Caption["tr-TR"] = current.Description;
                    PrmPosition.Caption["en-US"] = current.Description;
                }
                VarManagerExist.Value = managerExist;

                if (PrmPosition.Documents != null && PrmPosition.Documents.Count > 0)
                    PrmPosition.Documents[0].AllowEdit = editable;

                //son onayci gerekliliği
                if (Convert.ToBoolean(varSonOnayci.Value) == true && Convert.ToInt32(varMevcutSiraNo.Value) == Convert.ToInt32(varMaxSiraNo.Value))
                {
                    LogExtension.Log(PrmPosition.Events, args.Context);
                    LogExtension.Log(PrmPosition.Events[0], args.Context);
                    LogExtension.Log(PrmPosition.Events.First(e => e.Id == 5), args.Context);
                    LogExtension.Log(PrmPosition.Events.First(e => e.Id == 5).Form, args.Context);
                    PrmPosition.Events.First(e => e.Id == 5).Form = new EventForm
                    {
                        DocumentObjectName = DocOnayaGonder.Name,
                        PanelSize = PanelSize.Small,
                        DocumentObjectKey = DocOnayaGonder.Key
                    };
                    //PrmPosition.Events.First(e=> e.Id==5).Form.DocumentObjectName = "DocOnayaGonder";
                }

                var visibleIds = actionConditions
                    .Where(x => x.ActionId > 0)
                    .Select(x => x.ActionId)
                    .ToHashSet();

                ApplyEventVisibility(PrmPosition.Events, visibleIds);
            }
            else if (type.Equals("Group", StringComparison.OrdinalIgnoreCase))
            {
                PrmPositionGroup.Caption["tr-TR"] = current.Description;
                PrmPositionGroup.Caption["en-US"] = current.Description;

                PrmPositionGroup.ClearGroup();

                if (PrmPositionGroup.Documents != null && PrmPositionGroup.Documents.Count > 0)
                    PrmPositionGroup.Documents[0].AllowEdit = editable;

                foreach (var id in ParseCsvLongArray(current.Approver))
                    PrmPositionGroup.AddConstantPosition(id);

                var visibleIds = actionConditions
                    .Where(x => x.ActionId > 0)
                    .Select(x => x.ActionId)
                    .ToHashSet();

                ApplyEventVisibility(PrmPositionGroup.Events, visibleIds);

                var conditionMap = actionConditions
                    .Where(x => x.ActionId > 0)
                    .GroupBy(x => x.ActionId)
                    .ToDictionary(g => g.Key, g => g.First().Condition);

                ApplyEventConditions(PrmPositionGroup.Events, conditionMap);
            }
        }

        public void FncSetOnayciDetay_Execute(object sender, OnExecuteEventArguments args)
        {
            var OnayciList = DataSourceApi.GetData<SiraOnayDetayDTO, getTeklifMainOnaycilarRequest>("getTeklifMainOnaycilar", new getTeklifMainOnaycilarRequest(), Context);

            varMaxSiraNo.Value = OnayciList.Count;

            varOnaySiraDetay.Value = JsonConvert.SerializeObject(
                OnayciList,
                Formatting.None // Indented da olabilir
            );

            var sonOnayQuery = DataSourceApi.GetData<SonOnayDTO, getSonOnayciTeklifMainRequest>("getSonOnayciTeklifMain", new getSonOnayciTeklifMainRequest(), Context);
            varSonOnayci.Value = sonOnayQuery.FirstOrDefault()?.chcSonOnayci;

        }

        public static long? GetUserByPosition(long? positionId, Context context)
        {
            var userPositionQuery = DataSourceApi.GetData<UserPositionDTO, GetUserByPositionRequest>("GetUserByPosition", new GetUserByPositionRequest
            {
                prmPositionId = positionId.Value
            }, context);

            return userPositionQuery.FirstOrDefault()?.USERID;
        }

        public static long? GetUserManager(long? userId, Context context)
        {
            var userManagerQuery = DataSourceApi.GetData<UserManagerDTO, GetUserManagerByUserRequest>("GetUserManagerByUser", new GetUserManagerByUserRequest
            {
                prmUserId = userId.Value
            }, context);

            return userManagerQuery.FirstOrDefault()?.MANAGERID;
        }

        public static long[] ParseCsvLongArray(string? csv)
        {
            if (string.IsNullOrWhiteSpace(csv)) return Array.Empty<long>();

            return csv.Split(',', StringSplitOptions.RemoveEmptyEntries)
              .Select(s => s.Trim())
              .Where(s => s.Length > 0)
              .Select(long.Parse)
              .ToArray();
        }

        private static void ApplyEventVisibility(IReadOnlyList<Bimser.Synergy.Entities.Workflow.Interface.Properties.IEvent> events, HashSet<long> visibleIds)
        {
            foreach (var evt in events)
            {
                var id = Convert.ToInt64(evt.Id);
                evt.Visible = visibleIds.Contains(id);
            }
        }
        private static void ApplyEventConditions(IReadOnlyList<Bimser.Synergy.Entities.Workflow.Interface.Properties.IEvent> events, Dictionary<long, string> conditionMap)
        {
            foreach (var evt in events)
            {
                var id = Convert.ToInt64(evt.Id);

                if (conditionMap.TryGetValue(id, out var cond))
                {
                    evt.ConditionsType = ResolveConditionType(cond);

                    if (evt.ConditionsType == FlowGroupEventConditionType.Count)
                        evt.ConditionsValue = "1";
                }
                else
                {
                    evt.ConditionsType = FlowGroupEventConditionType.Count;
                    evt.ConditionsValue = "1";
                }
            }
        }
        private static FlowGroupEventConditionType ResolveConditionType(string cond)
        {
            if (string.IsNullOrWhiteSpace(cond))
                return FlowGroupEventConditionType.Count; // default ne istiyorsan

            return cond.Trim() switch
            {
                "Tumu" => FlowGroupEventConditionType.All,
                "Cogunluk" => FlowGroupEventConditionType.Majority,
                "Bir" => FlowGroupEventConditionType.Count,
                _ => FlowGroupEventConditionType.Count
            };
        }


        static List<ActionConditionDTO> ParseActionConditions(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<ActionConditionDTO>();

            return JsonConvert.DeserializeObject<List<ActionConditionDTO>>(json)
                ?? new List<ActionConditionDTO>();
        }


        private void SendTeklifMailWithSmtp(
        string mainMailAddress,
        string htmlBody,
        byte[] excelBytes,
        string excelFileName,
        OnExecuteEventArguments args)
        {
            using (var mail = new System.Net.Mail.MailMessage())
            {
                mail.From = new System.Net.Mail.MailAddress(
                    "satin.alma@example.com",
                    "Satın Alma"
                );

                mail.To.Add(mainMailAddress);
                mail.Subject = "Teklif Bilgilendirme";
                mail.Body = htmlBody;
                mail.IsBodyHtml = true;

                foreach (var position in PositionGroupSatGrubu.Positions)
                {
                    var userid = GetUserByPosition(position.Id, args.Context);
                    var user = ServiceAPI.HumanResources
                        .GetUserByUserId(userid.Value)
                        .Result
                        .Result;

                    if (!string.IsNullOrWhiteSpace(user.EMail?.Value))
                        mail.CC.Add(user.EMail.Value);
                }

                GridData gdMailList = GridData.FromControl(DocTeklif.Controls["dgMailList"]);

                foreach (var row in gdMailList.Rows)
                {
                    string mailType = row.Cells
                        .FirstOrDefault(c => c.Name == "MailType")
                        ?.Value?.ToString();

                    string mailAddress = row.Cells
                        .FirstOrDefault(c => c.Name == "MailAdress")
                        ?.Value?.ToString();

                    if (string.IsNullOrWhiteSpace(mailAddress))
                        continue;

                    switch (mailType?.ToUpperInvariant())
                    {
                        case "TO":
                            mail.To.Add(mailAddress);
                            break;

                        case "CC":
                            mail.CC.Add(mailAddress);
                            break;

                        case "BCC":
                            mail.Bcc.Add(mailAddress);
                            break;
                    }
                }

                if (mail.To.Count == 0)
                    throw new Exception("SMTP mail gönderilemedi: TO alıcısı bulunamadı.");

                var excelStream = new MemoryStream(excelBytes);

                mail.Attachments.Add(
                    new Attachment(
                        excelStream,
                        excelFileName,
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
                    )
                );

                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

                using (var smtp = new SmtpClient("smtp.office365.com", 587))
                {
                    smtp.Credentials = new NetworkCredential(
                        "satin.alma@example.com",
                        "Kiys@2025!!"
                    );

                    smtp.EnableSsl = true;

                    smtp.Send(mail);
                }
            }
        }

        public void SyncRelatedDocuments(FormInstance sourceDocument, FormInstance targetDocument, string sourceRelatedDocumentsName, string targetRelatedDocumentsName)
        {
            var docs = get_related_documents(sourceDocument, sourceRelatedDocumentsName);
            if (docs.Count > 0)
            {
                bind_related_documents(docs, targetDocument, targetRelatedDocumentsName);
            }
        }
        public void bind_related_documents(List<RelatedDocumentFile> docs,
        FormInstance targetDocument, string targetRelatedDocumentsName)
        {
            Control rdControl = targetDocument.Controls[targetRelatedDocumentsName];
            if (!((JToken)rdControl.Value).HasValues)
            {
                rdControl.Value = new List<RelatedDocumentFile>();
            }
            List<RelatedDocumentFile> rdFilesTarget = ((JArray)rdControl.Value)?.ToObject<List<RelatedDocumentFile>>();
            List<RelatedDocumentCategory> rdCategoriesTarget = ((JArray)rdControl.Categories)?.ToObject<List<RelatedDocumentCategory>>();
            foreach (RelatedDocumentFile file in docs)
            {
                file.Category = rdCategoriesTarget.Find(cat => cat.Name["tr-TR"].Equals("Varsayılan"));
                rdFilesTarget.Add(file);
            }
            targetDocument.Controls[targetRelatedDocumentsName].Value = rdFilesTarget;
            targetDocument.Save();
        }
        public List<RelatedDocumentFile> get_related_documents(FormInstance document, string relatedDocumentsName)
        {
            List<RelatedDocumentFile> files = new List<RelatedDocumentFile>();
            if (String.IsNullOrEmpty(document.Controls[relatedDocumentsName].Value.ToString()) == false)
            {
                files = JsonConvert.DeserializeObject<List<RelatedDocumentFile>>(document.Controls[relatedDocumentsName].Value.ToString());
            }
            return files;
        }


        public class TeklifVermeDTO
        {
            public long ProcessId { get; set; }
            public long RequestId { get; set; }
        }
    }
}