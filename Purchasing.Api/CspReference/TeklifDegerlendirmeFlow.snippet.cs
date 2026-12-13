using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Newtonsoft.Json;
using System.Globalization;
using Bimser.Synergy.Entities.Workflow.Enums;
using Bimser.Synergy.Entities.Workflow.EventArguments;
using Bimser.Synergy.Entities.Workflow.Models.Properties;
using Bimser.Synergy.ServiceAPI;
using Bimser.Synergy.ServiceAPI.Models.Form;
using Bimser.CSP.Runtime.Common.Extensions;
using Newtonsoft.Json.Linq;
using Bimser.CSP.Workflow.Api.Steps;
using Bimser.Synergy.Entities.Workflow.Interface.Properties;
using BC_SatinAlma_Teklif.DTO;
using BC_SatinAlma_Teklif.DataSources;
using Bimser.CSP.DataSource.Api;
using Bimser.Synergy.Entities.Workflow.Runtime.Models.Controller;
using Bimser.Synergy.Entities.Shared.Business.Objects;
using Bimser.Synergy.Entities.Studio.Common.Enums;
using BC_SatinAlma_Teklif.Models;
using BC_SatinAlma_Teklif.Helpers;
using BC_SatinAlma_Teklif.Services;
using BC_SatinAlma_Teklif.Validation;
using Bimser.Framework.Entities;
using Bimser.CSP.FormControls.Controls;


namespace BC_SatinAlma_Teklif.Flows
{
    public partial class TeklifDegerlendirmeFlow
    {

        //public bool SIGNATURE_REQUIRED_TEST { get; set; }

        public void FncFillSatGroup_Execute(object sender, OnExecuteEventArguments args)
        {
            // var teklifSatGrup = new List<SATGrupDTO>();

            // teklifSatGrup = DataSourceApi.GetData<SATGrupDTO, getTeklifDegerlendirmeSATGrubuRequest>("getTeklifDegerlendirmeSATGrubu", new getTeklifDegerlendirmeSATGrubuRequest(), Context);
            // foreach (var row in teklifSatGrup)
            // {
            //     PositionGroupSatGrubu.AddConstantPosition(row.POSITIONID);
            // }

            PositionGroupSatGrubu.AddConstantUser(_workflowData.FlowStarter.Id);
        }


        public void FncFillInfoUser_Execute(object sender, OnExecuteEventArguments args)
        {
            var infoPositions = DataSourceApi.GetData<InfoPositionDTO, getTeklifDegerlendirmeInfoUsersRequest>("getTeklifDegerlendirmeInfoUsers", new getTeklifDegerlendirmeInfoUsersRequest(), Context);

            foreach (var infoPosition in infoPositions)
            {
                if (infoPosition.POSITIONID == -1)
                {
                    NotifyTeklifDegerlendirmeInfoUsers.IncludeFlowInitiator = true;
                    NotifyTeklifDegerlendirmeInfoUsers2.IncludeFlowInitiator = true;
                    continue;
                }
                else if (infoPosition.POSITIONID == -2)
                {
                    NotifyTeklifDegerlendirmeInfoUsers.IncludeDocumentApproversOrRefusers = true;
                    NotifyTeklifDegerlendirmeInfoUsers2.IncludeDocumentApproversOrRefusers = true;
                    continue;
                }
                else
                {
                    NotifyTeklifDegerlendirmeInfoUsers.AddConstantPosition(infoPosition.POSITIONID);
                    NotifyTeklifDegerlendirmeInfoUsers2.AddConstantPosition(infoPosition.POSITIONID);
                }
            }
        }

        public void FuncDeletePDF_Execute(object sender, OnExecuteEventArguments args)
        {
            var rdExportDocs = RelatedDocumentsData.FromControl(Document1.Controls["rdExportDocs"]);
            int fileCount = rdExportDocs.Files.Count();
            if (fileCount > 0)
            {
                rdExportDocs.Files.Clear();
                FormData data = new FormData();
                data.ControlValues.Add("rdExportDocs", JsonConvert.SerializeObject(rdExportDocs));
                Document1.FormInstance.MergeData(data.ControlValues);
                Document1.SaveDocument().Wait();
                varPDFDmPath.Value = "";
            }
        }

        public void FuncCreatePDFIfNotExist_Execute(object sender, OnExecuteEventArguments args)
        {
            int fileCount = GetGeneratedTeklifDegerlendirmePdfFileCount();
            if (fileCount > 0)
                return;

            string dmPath = CreateFileAndAttach();
            varPDFDmPath.Value = dmPath;
        }


        public void FncShowMessage_Execute(object sender, OnExecuteEventArguments args)
        {

        }

        public void FuncTetikSiparisAuto_Execute(object sender, OnExecuteEventArguments args)
        {
            StartSiparisByRules(args, onlyAuto: true);
        }

        public void FuncTetikSiparisFlow_Execute(object sender, OnExecuteEventArguments args)
        {
            if (string.IsNullOrEmpty(Convert.ToString(VarSiparisProcessIds.Value)))
            {
                StartSiparisByRules(args);
                return;
            }

            ContinueSiparisFlows(5);
        }

        public void FuncCancelSiparis_Execute(object sender, OnExecuteEventArguments args)
        {
            if (string.IsNullOrEmpty(Convert.ToString(VarSiparisProcessIds.Value)))
            {
                StartSiparisByRules(args);
                return;
            }

            ContinueSiparisFlows(7);
            LogExtension.ShowMessage("Başarılı", "Sipariş süreçleri iptal edildi.", MessageType.SUCCESS, args.Context);
        }


        private void StartSiparisByRules(OnExecuteEventArguments args, bool onlyAuto = false)
        {
            var siparisResult = DataSourceApi
                .GetData<SiparisRulesDTO, getAutoSiparisRulesRequest>(
                    "getAutoSiparisRules",
                    new getAutoSiparisRulesRequest(),
                    Context)
                .FirstOrDefault();

            if (siparisResult == null)
            {
                StopWithError("Hata", "Sipariş kuralları bulunamadı.", args.Context);
                return;
            }

            var satYontem = Convert.ToString(Document1.Controls["rdlSatinAlmaYontemi"].Value);

            bool miktarDuzenleme;

            if (satYontem == "KISMI")
                miktarDuzenleme = siparisResult.chckKismiTeklifVermeMiktarDuzenleme;
            else if (satYontem == "GENEL")
                miktarDuzenleme = siparisResult.chckGenelTeklifVermeMiktarDuzenleme;
            else
            {
                StopWithError("Hata", "Satın Alma Yöntemi Bulunamadı", args.Context);
                return;
            }

            if (siparisResult.chcAutoSiparis && !miktarDuzenleme)
            {
                StartSiparis(args, "Auto");
                return;
            }

            if (!onlyAuto && !siparisResult.chcAutoSiparis)
                StartSiparis(args, "Manuel");
        }


        private void ContinueSiparisFlows(int eventId)
        {
            foreach (var processId in ParseSiparisProcessIds(Convert.ToString(VarSiparisProcessIds.Value)))
            {
                var continuedFlow = ServiceAPI.WorkflowManager.ContinueWorkflow("BC_Satinalma_Siparis", "SiparisFlow", processId, eventId).Result;
                LogExtension.Log(JsonConvert.SerializeObject(continuedFlow.Result), _workflowData.Context);
                LogExtension.Log(JsonConvert.SerializeObject(continuedFlow.Status), _workflowData.Context);
            }
        }

        /// <summary>
        /// VarSiparisProcessIds: "processId" veya "processId|documentId" (virgülle ayrılmış).
        /// </summary>
        static IEnumerable<long> ParseSiparisProcessIds(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                yield break;

            foreach (var part in raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var head = part.Trim().Split('|')[0].Trim();
                if (long.TryParse(head, out var id) && id > 0)
                    yield return id;
            }
        }

        static IEnumerable<long> ParseSiparisDocumentIds(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                yield break;

            foreach (var part in raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var bits = part.Trim().Split('|');
                if (bits.Length < 2)
                    continue;
                if (long.TryParse(bits[1].Trim(), out var docId) && docId > 0)
                    yield return docId;
            }
        }

        /// <summary>
        /// Merge öncesi sipariş PDF'lerini child formlardan çeker (parent RD sync'ine güvenmez).
        /// Child bulunamazsa mevcut Document1.Controls üzerindeki rdSiparisPdfleri kullanılır.
        /// </summary>
        static List<byte[]> CollectSiparisPdfBytes(
            ServiceAPI serviceApi,
            Context context,
            string siparisProcessIdsCsv,
            dynamic controls)
        {
            var result = new List<byte[]>();

            foreach (var docId in ParseSiparisDocumentIds(siparisProcessIdsCsv))
            {
                try
                {
                    var siparisForm = serviceApi.FormManager.Create(
                        "BC_Satinalma_Siparis",
                        "Siparis",
                        documentId: docId).Result;

                    var pdfs = DMHelper.CollectPdfBytesFromRelatedDocuments(
                        serviceApi, siparisForm.Controls, "rdGeneratedSiparisPDF", context);
                    result.AddRange(pdfs);
                    LogExtension.Log(
                        $"[PdfMerge] Siparis docId={docId}: {pdfs.Count} PDF",
                        context);
                }
                catch (Exception ex)
                {
                    LogExtension.Log(
                        $"[PdfMerge] Siparis docId={docId} okunamadi: {ex.Message}",
                        context);
                }
            }

            if (result.Count > 0)
                return result;

            return DMHelper.CollectPdfBytesFromRelatedDocuments(
                serviceApi, controls, "rdSiparisPdfleri", context);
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
            var saveResponse = targetDocument.Save().Result;
            if (saveResponse.ValidationErrors.Count > 0 || saveResponse.DocumentId <= 0)
            {
                throw new Exception("saveform 1256: " + JsonConvert.SerializeObject(saveResponse));
            }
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

        public void StartSiparis(OnExecuteEventArguments args, string dagitimOption)
        {
            //TODO: Burdaki grid doldurma işlemleri sipariş onload'una alınmalı performans için

            // 1. formdaki seçilen teklifler grid'i
            GridData gdSecilenTeklifler = GridData.FromControl(Document1.Controls["dgSecilenTeklifler"]);


            var teklifGrupNo = ControlText(Document1.Controls, "tboxteklifGrupNo");
            var talepList = FetchMalzemeTalepleriByGrupNo(
                teklifGrupNo,
                ServiceAPI,
                _workflowData.General.ProjectName);


            // processId|documentId — ContinueSiparisFlows processId, merge pull documentId kullanır
            var processIds = new List<string>();

            // Firma + TeklifVermeDocumentId bazında gruplama
            // => Her grup için 1 sipariş akışı açılacak
            var firmaGruplari = gdSecilenTeklifler.Rows
                .Select(r => new
                {
                    Row = r,
                    TeklifVermeDocumentId = r.Cells.FirstOrDefault(c => c.Name == "TeklifVermeDocumentId")?.Value?.ToString(),
                    FirmaKodu = r.Cells.FirstOrDefault(c => c.Name == "FirmaKodu")?.Value?.ToString(),
                    MalzemeKodu = r.Cells.FirstOrDefault(c => c.Name == "MalzemeKodu")?.Value?.ToString()
                })
                .Where(x =>
                    !string.IsNullOrWhiteSpace(x.FirmaKodu) &&
                    !string.IsNullOrWhiteSpace(x.TeklifVermeDocumentId) &&
                    !string.IsNullOrWhiteSpace(x.MalzemeKodu))
                .GroupBy(x => new
                {
                    x.FirmaKodu,
                    x.TeklifVermeDocumentId
                });

            foreach (var firmaGrubu in firmaGruplari)
            {
                string firmaKodu = firmaGrubu.Key.FirmaKodu;
                string teklifVermeDocumentId = firmaGrubu.Key.TeklifVermeDocumentId;

                LogExtension.Log("Firma: " + firmaKodu, args.Context);
                LogExtension.Log("TeklifVermeDocumentId: " + teklifVermeDocumentId, args.Context);

                // Aynı malzeme koduna göre 1. form satırına hızlı erişim
                // Aynı grup içinde aynı malzeme tekil olduğu için dictionary güvenli
                var secilenSatirMap = firmaGrubu.ToDictionary(x => x.MalzemeKodu, x => x.Row);

                var siparisProcess = ServiceAPI.WorkflowManager.Create("BC_Satinalma_Siparis", "SiparisFlow").Result;

                long teklifVermeDocId = Convert.ToInt64(teklifVermeDocumentId);

                // 2. form (TeklifVerme)
                var formTeklifVerme = ServiceAPI.FormManager.Create(
                    _workflowData.General.ProjectName,
                    "TeklifVerme",
                    documentId: teklifVermeDocId
                ).Result;


                var formSiparis = siparisProcess.Documents["Document1"].FormInstance;

                // 1. formdaki ilk satırdan header alanlarına yazılacak değerler
                // Grup zaten TeklifVermeDocumentId bazlı olduğu için ilk satırı almak yeterli
                var firstRow = firmaGrubu.First().Row;

                var teklifNo = firstRow.Cells
                    .FirstOrDefault(c => c.Name == "TeklifNo")?.Value?.ToString();

                var teklifVermeIdStr = firstRow.Cells
                    .FirstOrDefault(c => c.Name == "TeklifVermeDocumentId")?.Value?.ToString();

                long teklifVermeId = 0;
                long.TryParse(teklifVermeIdStr, out teklifVermeId);

                formSiparis.Controls["tboxTeklifNo"].Value = teklifNo;
                formSiparis.Controls["nboxTeklifVermeDocumentId"].Value = teklifVermeId;

                var kikMaddesiValue = JsonConvert.DeserializeObject(JsonConvert.SerializeObject(Document1.Controls["luKikMaddesi"].Value));
                var kikMaddesiText = Document1.Controls["luKikMaddesi"].Text;

                formSiparis.Controls["tboxTeklifGrupNo"].Value = formTeklifVerme.Controls["tboxTeklifGrupNo"].Value;
                formSiparis.Controls["tboxSurecDurumu"].Value = "Onay Bekleniyor";
                formSiparis.Controls["tboxFirmaKodu"].Value = formTeklifVerme.Controls["tboxFirmaKodu"].Value;
                formSiparis.Controls["tboxFirma"].Value = formTeklifVerme.Controls["tboxFirma"].Value;
                formSiparis.Controls["tboxFirmaYetkiliAdSoyad"].Value = formTeklifVerme.Controls["tboxFirmaYetkiliAdSoyad"].Value;
                formSiparis.Controls["tboxFirmaYetkilieMail"].Value = formTeklifVerme.Controls["tboxFirmaYetkilieMail"].Value;
                formSiparis.Controls["tboxImageUrl"].Value = formTeklifVerme.Controls["tboxImageUrl"].Value;
                formSiparis.Controls["tboxVergiTCNo"].Value = formTeklifVerme.Controls["tboxVergiTCNo"].Value;
                formSiparis.Controls["tboxVergiDairesi"].Value = formTeklifVerme.Controls["tboxVergiDairesi"].Value;
                formSiparis.Controls["txtGenelMudurAdi"].Value = formTeklifVerme.Controls["txtGenelMudurAdi"].Value;
                formSiparis.Controls["tboxFirmaAdres"].Value = formTeklifVerme.Controls["tboxFirmaAdres"].Value;
                formSiparis.Controls["tboxFirmaTelefon"].Value = formTeklifVerme.Controls["tboxFirmaTelefon"].Value;
                formSiparis.Controls["luKikMaddesi"].Value = kikMaddesiValue;
                formSiparis.Controls["luKikMaddesi"].Text = kikMaddesiText;



                GridData sourceGrid = GridData.FromControl(formTeklifVerme.Controls["dgTeklifDetaylari"]);
                GridData targetGrid = GridData.FromControl(formSiparis.Controls["dgSiparisDetaylari"]);

                var targetCols = targetGrid.Columns;

                var overrideColumnMap = new Dictionary<string, string>
                {
                    { "SiparisMiktari", "Alinacak" },
                    { "ParaBirimiTEXT", "ParaBirimi" },
                    { "ToplamTutar", "ToplamTutar" }
                };

                decimal dipToplam = 0;
                string paraBirimi = "";

                foreach (var srcRow in sourceGrid.Rows)
                {
                    // 2. formdaki malzeme kodu
                    var malzemeKodu = srcRow.Cells
                        .FirstOrDefault(c => c.Name == "KoduTEXT")?.Value?.ToString();

                    if (string.IsNullOrWhiteSpace(malzemeKodu))
                        continue;

                    // 2. formdaki bu malzemenin 1. formdaki karşılığı
                    if (!secilenSatirMap.TryGetValue(malzemeKodu, out var secilenSatir))
                        continue;

                    // Hücrelere hızlı erişim için map
                    var srcMap = srcRow.Cells.ToDictionary(x => x.Name, x => x);
                    var secilenMap = secilenSatir.Cells.ToDictionary(x => x.Name, x => x);

                    var dstRow = new GridDataRow
                    {
                        Cells = new List<GridDataRowCell>()
                    };

                    foreach (var targetCol in targetCols)
                    {
                        var colName = targetCol.Name;
                        GridDataRowCell cellToUse = null;

                        // Override listesinde ise 1. formdan al, değilse 2. formdan al
                        if (overrideColumnMap.TryGetValue(colName, out var kaynakKolonAdi))
                        {
                            secilenMap.TryGetValue(kaynakKolonAdi, out cellToUse);
                        }
                        else
                        {
                            srcMap.TryGetValue(colName, out cellToUse);
                        }

                        dstRow.Cells.Add(new GridDataRowCell(
                            cellToUse?.Value,
                            colName,
                            cellToUse?.Text,
                            targetCol
                        ));
                    }

                    targetGrid.Rows.Add(dstRow);

                    // DEĞİŞTİ: Dip toplam ve para birimi artık hedef gridden değil,
                    // bu firma grubundaki 1. form seçili satırlarından hesaplanıyor.
                    var toplamTutar = secilenMap.GetValueOrDefault("ToplamTutar")?.Value;

                    if (toplamTutar != null)
                        dipToplam += Convert.ToDecimal(toplamTutar);

                    if (string.IsNullOrWhiteSpace(paraBirimi))
                    {
                        var paraBirimiCell = secilenMap.GetValueOrDefault("ParaBirimi");

                        paraBirimi = paraBirimiCell?.Text?.ToString()
                            ?? paraBirimiCell?.Value?.ToString();
                    }
                }

                formSiparis.Controls["nboxDipToplam"].Value = dipToplam;
                formSiparis.Controls["tboxParaBirimi"].Value = paraBirimi;

                if (TryGetEarliestTeklifVerilenTeslimTarihi(targetGrid, out var enErkenTeslim))
                    formSiparis.Controls["dtTeslimTarihi"].Value = enErkenTeslim;

                var secilenMalzemeKodlari = new HashSet<string>(
                    secilenSatirMap.Keys,
                    StringComparer.OrdinalIgnoreCase);

                GridData talepGrid = BuildMalzemeTalepleriGridForSiparis(
                    formSiparis.Controls["dgMalzemeTalepleri"],
                    talepList,
                    secilenMalzemeKodlari);

                FormData data = new FormData();
                data.ControlValues.Add("dgSiparisDetaylari", JsonConvert.SerializeObject(targetGrid));
                data.ControlValues.Add("dgMalzemeTalepleri", JsonConvert.SerializeObject(talepGrid));

                formSiparis.MergeData(data.ControlValues);

                siparisProcess.ParentProcessId = args.ProcessId;
                siparisProcess.Events[4].Validate = false;
                siparisProcess.StartingEvent = siparisProcess.Events[4];
                siparisProcess.Variables["varDagitimOption"] = dagitimOption;
                siparisProcess.Variables["varTeklifDegerlendirmeProcessId"] = _workflowData.General.ProcessId;
                siparisProcess.Variables["varTeklifDegerlendirmeDocumentId"] = Document1.DocumentId;
                //Todo
                //siparisProcess.SetStarterUserByUserId(_workflowData.Context.UserId).Wait();

                var saveResponse = siparisProcess.SaveAndContinue().Result;
                if (!(saveResponse.ProcessId > 0))
                    throw new Exception($"sipariş akışı kaydedilemedi: {JsonConvert.SerializeObject(saveResponse)}");

                long siparisDocumentId = 0;
                try
                {
                    siparisDocumentId = saveResponse.Forms
                        .First(f => f.DocumentName == "Document1")
                        .FormSaveResponse.Result.DocumentId;
                }
                catch
                {
                    throw new Exception($"sipariş dokümanı bulunamadı: {JsonConvert.SerializeObject(saveResponse)}");
                }

                // processId|documentId — Continue için processId, merge pull için documentId
                if (siparisDocumentId > 0)
                    processIds.Add($"{saveResponse.ProcessId}|{siparisDocumentId}");
                else
                    processIds.Add(saveResponse.ProcessId.ToString());
            }
            VarSiparisProcessIds.Value = string.Join(",", processIds);

            //SyncRelatedDocuments(Document1.FormInstance, formTeklif, "rdDokumanlar", "rdIcDokumanlar");

        }

        static bool TryGetEarliestTeklifVerilenTeslimTarihi(GridData grid, out DateTimeOffset earliest)
        {
            earliest = default;
            if (grid?.Rows == null || grid.Rows.Count == 0)
                return false;

            DateTimeOffset? min = null;
            foreach (var row in grid.Rows)
            {
                var cell = row.Cells?.FirstOrDefault(c =>
                    string.Equals(c.Name, "TeklifVerilenTeslimTarihi", StringComparison.OrdinalIgnoreCase));
                if (cell == null)
                    continue;

                if (!TryParseSiparisTeslimTarihi(cell.Value ?? cell.Text, out var dto))
                    continue;

                if (!min.HasValue || dto < min.Value)
                    min = dto;
            }

            if (!min.HasValue)
                return false;

            earliest = min.Value;
            return true;
        }

        static bool TryParseSiparisTeslimTarihi(object raw, out DateTimeOffset dto)
        {
            dto = default;
            if (raw == null)
                return false;

            if (raw is DateTimeOffset offset)
            {
                dto = offset;
                return true;
            }

            if (raw is DateTime dt)
            {
                dto = new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Unspecified));
                return true;
            }

            var s = Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrWhiteSpace(s))
                return false;

            if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out dto))
                return true;
            if (DateTimeOffset.TryParse(s, CultureInfo.GetCultureInfo("tr-TR"), DateTimeStyles.None, out dto))
                return true;
            if (DateTime.TryParse(s, CultureInfo.GetCultureInfo("tr-TR"), DateTimeStyles.None, out var parsedDt)
                || DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedDt))
            {
                dto = new DateTimeOffset(DateTime.SpecifyKind(parsedDt, DateTimeKind.Unspecified));
                return true;
            }

            return false;
        }

        public void PositionLastApprover_OnAfterEvent(object sender, OnAfterEventArguments args)
        {
            var positionEvent = PrmPosition.Events.First(e => e.Id == 5);
            positionEvent.Form = null;
            positionEvent.IsChanged = true;

            var groupEvent = PrmPositionGroup.Events.First(e => e.Id == 5);
            groupEvent.Form = null;
            groupEvent.IsChanged = true;
        }

        public void PrmPositionGroup_OnAfterEvent(object sender, OnAfterEventArguments args)
        {
            VarLastActionId.Value = args.EventCode;

            if (args.EventFormId == -1 || args.EventFormId == null)
            {
                LogExtension.Log(PrmPosition.Events.First(e => e.Id == 5).Form, args.Context);
                LogExtension.Log(varSonOnayciUserId.Value, args.Context);
                return;
            }

            var onayForm = ServiceAPI.FormManager.Create(
                _workflowData.General.ProjectName,
                "ModalOnayaGonder",
                documentId: args.EventFormId).Result;
            varSonOnayciUserId.Value = onayForm.Controls["cboxOnayci"].Value;
            LogExtension.Log(varSonOnayciUserId.Value, args.Context);
        }

        public void FncSiradakiOnayciKontrol_Execute(object sender, OnExecuteEventArguments args)
        {
            var current = GetCurrentApprover();

            if (current == null)
            {
                VarLastActionId.Value = null;
                return;
            }

            LogExtension.Log(current, args.Context);

            string type = (current.Type ?? "").Trim();
            varMevcutOnayciTipi.Value = type;

            bool editable = current.Editable;
            var actionConditions = ParseActionConditions(current.ActionConditions);

            int fileCount = GetGeneratedTeklifDegerlendirmePdfFileCount();
            int imzaciSiraNo = Convert.ToInt32(varImzaciSiraNo.Value);
            int mevcutSiraNo = Convert.ToInt32(varMevcutSiraNo.Value);

            fileCount = DeleteGeneratedPdfIfReturnedBeforeSigner(
                fileCount,
                mevcutSiraNo,
                imzaciSiraNo);

            if (fileCount > 0 && imzaciSiraNo > 0 && mevcutSiraNo >= imzaciSiraNo)
                editable = false;

            ApplyLastApproverFormIfNeeded();

            if (type.Equals("Position", StringComparison.OrdinalIgnoreCase))
            {
                bool approverPrepared = PreparePositionApprover(
                    current,
                    editable,
                    actionConditions,
                    fileCount);

                if (!approverPrepared)
                {
                    int lastActionId = Convert.ToInt32(VarLastActionId.Value);
                    SkipCurrentApproverAndPrepareNext(args, lastActionId);
                    VarLastActionId.Value = null;
                    return;
                }
            }
            else if (type.Equals("Group", StringComparison.OrdinalIgnoreCase))
            {
                PrepareGroupApprover(current, editable, actionConditions, fileCount);
            }

            VarLastActionId.Value = null;
        }

        private SiraOnayDetayDTO GetCurrentApprover()
        {
            var json = varOnaySiraDetay?.Value?.ToString();
            if (string.IsNullOrWhiteSpace(json))
                return null;

            var onayciList = JsonConvert.DeserializeObject<List<SiraOnayDetayDTO>>(json);
            if (onayciList == null || onayciList.Count == 0)
                return null;

            if (!int.TryParse(varMevcutSiraNo?.Value?.ToString(), out int currentOrderNo))
                return null;

            return onayciList.FirstOrDefault(o => o.OrderNo == currentOrderNo);
        }

        private int GetGeneratedTeklifDegerlendirmePdfFileCount()
        {
            string dmPath = Convert.ToString(varPDFDmPath.Value);
            if (string.IsNullOrWhiteSpace(dmPath))
                return 0;

            var rdExportDocs = RelatedDocumentsData.FromControl(Document1.Controls["rdExportDocs"]);

            return rdExportDocs.Files.Any(file => IsGeneratedTeklifDegerlendirmePdf(file, dmPath))
                ? 1
                : 0;
        }

        private static bool IsGeneratedTeklifDegerlendirmePdf(
            RelatedFile file,
            string dmPath)
        {
            if (file == null || string.IsNullOrWhiteSpace(dmPath))
                return false;

            if (string.Equals(file.Path, dmPath, StringComparison.OrdinalIgnoreCase))
                return true;

            return string.Equals(
                file.Name,
                Path.GetFileName(dmPath),
                StringComparison.OrdinalIgnoreCase);
        }

        private int DeleteGeneratedPdfIfReturnedBeforeSigner(
            int fileCount,
            int mevcutSiraNo,
            int imzaciSiraNo)
        {
            if (fileCount == 0 || imzaciSiraNo <= 0 || mevcutSiraNo >= imzaciSiraNo)
                return fileCount;

            LogExtension.Log(
                $"Teklif değerlendirme PDF'i siliniyor. mevcutSiraNo: {mevcutSiraNo}, imzaciSiraNo: {imzaciSiraNo}",
                _workflowData.Context);

            DeleteFiles();
            return 0;
        }

        private void ApplyLastApproverFormIfNeeded()
        {
            if (Convert.ToBoolean(varSonOnayci.Value) != true)
                return;

            if (Convert.ToInt32(varMevcutSiraNo.Value) != Convert.ToInt32(varMaxSiraNo.Value))
                return;

            var form = new EventForm
            {
                DocumentObjectName = DocOnayaGonder.Name,
                PanelSize = PanelSize.Small,
                DocumentObjectKey = DocOnayaGonder.Key
            };

            var positionEvent = PrmPosition.Events.FirstOrDefault(e => e.Id == 5);
            if (positionEvent != null)
            {
                positionEvent.Form = form;
                positionEvent.IsChanged = true;
            }

            var groupEvent = PrmPositionGroup.Events.FirstOrDefault(e => e.Id == 5);
            if (groupEvent != null)
            {
                groupEvent.Form = form;
                groupEvent.IsChanged = true;
            }
        }

        private bool PreparePositionApprover(
        SiraOnayDetayDTO current,
        bool editable,
        List<ActionConditionDTO> actionConditions,
        int fileCount)
        {
            PrmPosition.Caption["tr-TR"] = current.Description;
            PrmPosition.Caption["en-US"] = current.Description;

            bool managerExist = SetPositionApprover(current);

            VarManagerExist.Value = managerExist;

            if (!managerExist)
            {
                LogExtension.Log(
                    $"Onaycı bulunamadı, adım atlanacak. " +
                    $"MdlDocumentId: {current.MdlDocumentId}, " +
                    $"Approver: {current.Approver}",
                    _workflowData.Context
                );

                return false;
            }

            if (PrmPosition.Documents != null && PrmPosition.Documents.Count > 0)
            {
                PrmPosition.Documents[0].AllowEdit = editable;
                PrmPosition.Documents[0].IsChanged = true;
            }

            var visibleIds = GetVisibleActionIds(actionConditions);
            ApplyEventVisibility(PrmPosition.Events, visibleIds);

            ApplyDigitalSignatureToEvents(PrmPosition.Events, actionConditions);

            HandleDigitalSignatureIfRequired(
                "Position",
                PrmPosition,
                actionConditions,
                fileCount
            );

            return true;
        }

        private bool SetPositionApprover(SiraOnayDetayDTO current)
        {
            long? managerOf = long.TryParse(
                (current.ManagerOf ?? "").Trim(),
                out var managerOfValue
            )
                ? managerOfValue
                : null;

            var approverRaw = (current.Approver ?? "").Trim();

            if (!long.TryParse(approverRaw, out var approverValue))
                return false;

            if (approverValue == -1)
            {
                long starterUserId = _workflowData.FlowStarter.Id;
                var starterManagerUserId = GetUserManager(starterUserId, _workflowData.Context);

                if (!starterManagerUserId.HasValue)
                {
                    LogExtension.Log(
                        "Uyarı " + $"Akış Başlatanın yöneticisi bulunamadı, Onay Sıra No:{current.OrderNo}",
                        _workflowData.Context);
                    return false;
                }

                PrmPosition.SetFromUser(starterManagerUserId.Value);

                return true;
            }

            if (approverValue == -2)
            {
                try
                {
                    AssignStarterDepartmentManager.SetDepartmentManagerUserFromDepartment(
                        DepartmentStarter,
                        PosStarterDepartmentManager);
                }
                catch
                {
                    LogExtension.Log(
                        "Uyarı " + $"Akış Başlatanın departman yöneticisi bulunamadı, Onay Sıra No:{current.OrderNo}",
                        _workflowData.Context);
                    return false;
                }

                var departmentManager = PosStarterDepartmentManager.GetUserInfo();

                if (departmentManager == null || departmentManager.UserName == "admin" || !departmentManager.Status)
                {
                    LogExtension.Log(
                        "Uyarı " + $"Akış Başlatanın departman yöneticisi bulunamadı, Onay Sıra No:{current.OrderNo}",
                        _workflowData.Context);
                    return false;
                }

                PrmPosition.SetFromUser(departmentManager.Id);
                return true;
            }

            if (approverValue == -3)
            {
                var approverManagerUserId = GetApproverManager(managerOf);

                if (!approverManagerUserId.HasValue)
                    return false;

                PrmPosition.SetFromUser(approverManagerUserId.Value);

                return true;
            }

            if (approverValue == -4)
            {
                long starterUserId = _workflowData.FlowStarter.Id;
                PrmPosition.SetFromUser(starterUserId);

                return true;
            }

            if (approverValue > 0)
            {
                PrmPosition.SetFromPosition(approverValue);
                var approverStatusDetail = PrmPosition.GetUserInfoWithPositionId().Result;

                if (!approverStatusDetail.PositionIsActive)
                {
                    StopWithError(
                        "Onay Adımı Hatası",
                        $"Bir Sonraki Onay Pozisyonu Pasif: Sıra No:{current.OrderNo} Başlık:{current.Description} PositionId: {approverStatusDetail.PositionId}, Lütfen Sistem Yöneticisi ile iletişime geçiniz.",
                        _workflowData.Context);
                }
                else if (!approverStatusDetail.UserIsActive)
                {
                    if (approverStatusDetail.UserInfo == null)
                    {
                        StopWithError(
                            "Onay Adımı Hatası",
                            $"Bir Sonraki Onay Pozisyonuna Bağlı Kullanıcı Bulunamadı: Sıra No:{current.OrderNo} UserId:{approverStatusDetail.UserInfo?.Id}, Lütfen Sistem Yöneticisi ile iletişime geçiniz.",
                            _workflowData.Context);
                    }

                    StopWithError(
                        "Onay Adımı Hatası",
                        $"Bir Sonraki Onay Kullanıcısı Pasif: Sıra No:{current.OrderNo} UserId:{approverStatusDetail.UserInfo.Id}, Lütfen Sistem Yöneticisi ile iletişime geçiniz.",
                        _workflowData.Context);
                }

                return true;
            }

            return false;
        }

        private void PrepareGroupApprover(
            SiraOnayDetayDTO current,
            bool editable,
            List<ActionConditionDTO> actionConditions,
            int fileCount)
        {
            PrmPositionGroup.Caption["tr-TR"] = current.Description;
            PrmPositionGroup.Caption["en-US"] = current.Description;

            PrmPositionGroup.ClearGroup();

            if (PrmPositionGroup.Documents != null && PrmPositionGroup.Documents.Count > 0)
            {
                PrmPositionGroup.Documents[0].AllowEdit = editable;
                PrmPositionGroup.Documents[0].IsChanged = true;
            }

            foreach (var id in ParseCsvLongArray(current.Approver))
                PrmPositionGroup.AddConstantPosition(id);

            var visibleIds = GetVisibleActionIds(actionConditions);
            ApplyEventVisibility(PrmPositionGroup.Events, visibleIds);

            var conditionMap = actionConditions
                .Where(x => x.ActionId > 0)
                .GroupBy(x => x.ActionId)
                .ToDictionary(g => g.Key, g => g.First().Condition);

            ApplyEventConditions(PrmPositionGroup.Events, conditionMap);

            ApplyDigitalSignatureToEvents(PrmPositionGroup.Events, actionConditions);

            HandleDigitalSignatureIfRequired(
                "PositionGroup",
                PrmPositionGroup,
                actionConditions,
                fileCount
            );
        }

        private HashSet<int> GetVisibleActionIds(List<ActionConditionDTO> actionConditions)
        {
            return actionConditions
                .Where(x => x.ActionId > 0)
                .Select(x => x.ActionId)
                .ToHashSet();
        }

        private void ApplyDigitalSignatureToEvents(
            IReadOnlyList<IEvent> events,
            List<ActionConditionDTO> actionConditions)
        {
            if (events == null || actionConditions == null)
                return;

            foreach (var act in actionConditions.Where(x => x.ActionId > 0))
            {
                var eventItem = events.FirstOrDefault(e => e.Id == act.ActionId);

                if (eventItem != null)
                {
                    eventItem.DigitalSignatureRequired = act.DigitalSignatureRequired;
                    eventItem.IsChanged = true;
                }
            }
        }

        private void HandleDigitalSignatureIfRequired(
            string approverType,
            dynamic targetProperty,
            List<ActionConditionDTO> actionConditions,
            int fileCount)
        {
            bool signatureRequired =
                actionConditions?.Any(x => x != null && x.DigitalSignatureRequired) == true;
            //|| SIGNATURE_REQUIRED_TEST == true;

            if (!signatureRequired)
                return;

            if (Convert.ToInt32(varImzaciSiraNo.Value) <= 0)
                varImzaciSiraNo.Value = varMevcutSiraNo.Value;

            int imzaciSiraNo = Convert.ToInt32(varImzaciSiraNo.Value);
            int mevcutSiraNo = Convert.ToInt32(varMevcutSiraNo.Value);

            if (fileCount > 0)
            {
                string existingPath = Convert.ToString(varPDFDmPath.Value);
                if (!string.IsNullOrWhiteSpace(existingPath))
                    PrepareFileAndSignature(existingPath, approverType, actionConditions);
                return;
            }

            if (imzaciSiraNo != mevcutSiraNo)
                return;

            if (targetProperty.Documents != null && targetProperty.Documents.Count > 0)
            {
                targetProperty.Documents[0].AllowEdit = false;
                targetProperty.Documents[0].IsChanged = true;
            }

            string dmPath = CreateFileAndAttach();
            varPDFDmPath.Value = dmPath;

            LogExtension.Log(
                $"İmzalanacak teklif değerlendirme PDF'i oluşturuldu: {dmPath}",
                _workflowData.Context);

            PrepareFileAndSignature(dmPath, approverType, actionConditions);
        }

        public void FuncControlNoManagerNoLastApprover_Execute(object sender, OnExecuteEventArguments args)
        {
            VarManagerExist.Value = true;
            PrmPosition.Caption["tr-TR"] = "Son Onaycı";
            PrmPositionGroup.Caption["tr-TR"] = "Son Onaycılar";
            PrmPosition.Documents[0].AllowEdit = false;
            PrmPositionGroup.Documents[0].AllowEdit = false;
            PrmPosition.Documents[0].IsChanged = true;
            PrmPositionGroup.Documents[0].IsChanged = true;
            PrmPosition.Events.First(e => e.Id == 5).Form = new EventForm
            {
                DocumentObjectName = DocOnayaGonder.Name,
                PanelSize = PanelSize.Small,
                DocumentObjectKey = DocOnayaGonder.Key
            };
            PrmPosition.Events.First(e => e.Id == 5).IsChanged = true;
            PrmPositionGroup.Events.First(e => e.Id == 5).Form = new EventForm
            {
                DocumentObjectName = DocOnayaGonder.Name,
                PanelSize = PanelSize.Small,
                DocumentObjectKey = DocOnayaGonder.Key
            };
            PrmPositionGroup.Events.First(e => e.Id == 5).IsChanged = true;
            LogExtension.ShowMessage("Uyarı", "Tanımlardaki onaycı yöneticisi bulunamadı, lütfen yönlendirilecek kişi seçerek tekrar onaylayınız.", MessageType.WARNING, args.Context);
        }

        public void CompareManagerExist_OnAfterExecution(object sender, OnAfterExecutionArguments args)
        {
            LogExtension.Log(VarManagerExist.Value, args.Context);
            LogExtension.Log(varOnaySiraDetay.Value, args.Context);
        }

        public void PrmPosition_OnAfterEvent(object sender, OnAfterEventArguments args)
        {
            VarLastActionId.Value = args.EventCode;

            if (args.EventFormId == -1 || args.EventFormId == null)
            {
                LogExtension.Log(PrmPosition.Events.First(e => e.Id == 5).Form, args.Context);
                LogExtension.Log(varSonOnayciUserId.Value, args.Context);
                return;
            }

            LogExtension.Log(args.EventFormId, args.Context);
            var onayForm = ServiceAPI.FormManager.Create(
                _workflowData.General.ProjectName,
                "ModalOnayaGonder",
                Convert.ToInt64(args.EventFormId),
                view: "default").Result;
            if (onayForm.Controls["cboxOnayci"].Value == null)
            {
                LogExtension.Log("Onaycı seçilmedi", args.Context);
            }
            varSonOnayciUserId.Value = onayForm.Controls["cboxOnayci"].Value;
            LogExtension.Log(varSonOnayciUserId.Value, args.Context);
        }

        public void FncSetOnayciDetay_Execute(object sender, OnExecuteEventArguments args)
        {

            var OnayciList = DataSourceApi.GetData<SiraOnayDetayDTO, getTeklifDegerlendirmeOnaycilarRequest>("getTeklifDegerlendirmeOnaycilar", new getTeklifDegerlendirmeOnaycilarRequest(), Context);
            LogExtension.Log(OnayciList, args.Context);

            varMaxSiraNo.Value = OnayciList.Count;

            varOnaySiraDetay.Value = JsonConvert.SerializeObject(
                OnayciList,
                Formatting.None // Indented da olabilir
            );

            LogExtension.Log(varOnaySiraDetay.Value, args.Context);
            Document1.FormInstance.SetControlValue("txtLog", varOnaySiraDetay.Value);

            var sonOnayQuery = DataSourceApi.GetData<SonOnayDTO, getSonOnayciTeklifDegerlendirmeRequest>("getSonOnayciTeklifDegerlendirme", new getSonOnayciTeklifDegerlendirmeRequest(), Context);
            varSonOnayci.Value = sonOnayQuery.FirstOrDefault()?.chcSonOnayci;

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

        public static long? GetUserByPosition(long? positionId, Context context)
        {
            var userPositionQuery = DataSourceApi.GetData<UserPositionDTO, GetUserByPositionRequest>("GetUserByPosition", new GetUserByPositionRequest
            {
                prmPositionId = positionId.Value
            }, context);

            return userPositionQuery.FirstOrDefault()?.USERID;
        }


        public static long? GetUserManager(long userId, Context context)
        {
            var userManagerQuery = DataSourceApi.GetData<UserManagerDTO, GetUserManagerByUserRequest>("GetUserManagerByUser", new GetUserManagerByUserRequest
            {
                prmUserId = userId
            }, context);

            return userManagerQuery.FirstOrDefault()?.MANAGERUSERID;
        }

        private static void ApplyEventVisibility(IReadOnlyList<Bimser.Synergy.Entities.Workflow.Interface.Properties.IEvent> events, HashSet<int> visibleIds)
        {
            foreach (var evt in events)
            {
                var id = evt.Id;
                evt.Visible = visibleIds.Contains(id);
                evt.IsChanged = true;
            }
        }

        private static void ApplyEventConditions(IReadOnlyList<Bimser.Synergy.Entities.Workflow.Interface.Properties.IEvent> events, Dictionary<int, string> conditionMap)
        {
            foreach (var evt in events)
            {
                var id = evt.Id;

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

                evt.IsChanged = true;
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

        private static List<ActionConditionDTO> ParseActionConditions(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<ActionConditionDTO>();

            return JsonConvert.DeserializeObject<List<ActionConditionDTO>>(json)
                ?? new List<ActionConditionDTO>();
        }

        static byte[] BuildMukayeseExcelBytes(ExportRequest request)
        {
            if (!ExportRequestValidator.TryValidate(request, out string err))
                throw new InvalidOperationException(err);

            using var ms = new MemoryStream();
            MukayeseExcelBuilder.Write(ms, request);
            return ms.ToArray();
        }

        static byte[] BuildMukayesePdfBytes(ExportRequest request)
        {
            if (!ExportRequestValidator.TryValidate(request, out string err))
                throw new InvalidOperationException(err);

            using var ms = new MemoryStream();
            // Eski PDF: MukayesePdfBuilderLegacy.Write(request, ms);
            MukayesePdfBuilder.Write(request, ms);
            return ms.ToArray();
        }

        static byte[] BuildOnayPdfBytes(ExportRequest request)
        {
            if (!ExportRequestValidator.TryValidate(request, out string err))
                throw new InvalidOperationException(err);

            using var ms = new MemoryStream();
            DegerlendirmeOnayPdfBuilder.Write(request, ms);
            return ms.ToArray();
        }

        static byte[] BuildMergedDegerlendirmePdfBytes(
            ExportRequest request,
            dynamic controls,
            ServiceAPI serviceApi,
            Context context,
            bool siparisPdfZorunlu,
            string siparisProcessIdsCsv = null)
        {
            var sections = new List<byte[]>();

            void AddSection(string label, IEnumerable<byte[]> pdfs, bool zorunlu = true)
            {
                int count = 0;
                foreach (var pdf in pdfs)
                {
                    if (pdf == null || pdf.Length == 0)
                        continue;
                    sections.Add(pdf);
                    count++;
                }

                LogExtension.Log($"[PdfMerge] {label}: {count} PDF", context);

                if (zorunlu && count == 0)
                    throw new Exception($"Birleşik PDF oluşturulamadı: {label} belgesi bulunamadı.");
            }

            // Sipariş PDF: child formlardan pull; yoksa mevcut Document1 rdSiparisPdfleri
            AddSection(
                "Siparisler",
                CollectSiparisPdfBytes(
                    serviceApi,
                    context,
                    siparisProcessIdsCsv,
                    controls),
                zorunlu: siparisPdfZorunlu);
            AddSection("Onay belgeleri", new[] { BuildOnayPdfBytes(request) });
            AddSection("EKAP", DMHelper.CollectPdfBytesFromRelatedDocuments(
                serviceApi, controls, "rdEkapOnay", context), zorunlu: false);
            AddSection("Piyasa fiyat arastirmasi", new[] { BuildMukayesePdfBytes(request) });
            AddSection("Teklif istemeler", DMHelper.CollectPdfBytesFromRelatedDocuments(
                serviceApi, controls, "rdKaseliFiyatTeklifPdfleri", context));
            AddSection("Teklif isteme (bos)", DMHelper.CollectPdfBytesFromRelatedDocuments(
                serviceApi, controls, "rdTeklifIstemePdfleri", context), zorunlu: false);
            AddSection("Gorevlendirme belgesi", new[] { GorevlendirmePdfBuilder.ToByteArray(request) });
            AddSection("Talepler", DMHelper.CollectPdfBytesFromRelatedDocuments(
                serviceApi, controls, "rdTalepPdfleri", context));

            if (sections.Count == 0)
                throw new Exception("Birleştirilecek PDF bulunamadı.");

            return PdfMergeHelper.Merge(sections);
        }

        static byte[] BuildMukayeseWordBytes(ExportRequest request)
        {
            if (!ExportRequestValidator.TryValidate(request, out string err))
                throw new InvalidOperationException(err);

            using var ms = new MemoryStream();
            MukayeseWordBuilder.Write(ms, request);
            return ms.ToArray();
        }

        static void UploadToDm(ServiceAPI serviceApi, FlowDocument doc, string dmPath, byte[] bytes, string contentType)
        {
            dmPath = dmPath.Normalize(NormalizationForm.FormC);
            var resp = DMHelper.UploadDocumentWithByteArray(serviceApi, dmPath, bytes, contentType);
            if (!resp.Success)
                throw new Exception(resp.Result);

        }

        private void PrepareFileAndSignature(string dmPath, string approverType, List<ActionConditionDTO> actionConditions)
        {

            DocPdf.SetExistingDocumentByPathAsync(dmPath).Wait();
            DocPdf.ResetDocument();

            DocPdf.IsChanged = true;

            var documentPDF = new Bimser.Synergy.Entities.Workflow.Models.Properties.Document();

            documentPDF.DocumentObjectName = "DocPdf";
            documentPDF.AllowEdit = true;
            documentPDF.ShowEvents = true;

            documentPDF.IsChanged = true;

            if (approverType == "Position")
            {
                if (PrmPosition.Documents.Count == 2)
                {
                    PrmPosition.Documents.RemoveAt(0);
                }

                PrmPosition.Documents.Insert(0, documentPDF);
                PrmPosition.Documents.Find(d => d.DocumentObjectName == "DocPdf").PanelSize = PanelSize.Large;
                PrmPosition.Documents.Find(d => d.DocumentObjectName == "DocPdf").ShowEvents = true;
                PrmPosition.Documents.Find(d => d.DocumentObjectName == "DocPdf").SignatureOption = 2;
                PrmPosition.Documents.Find(d => d.DocumentObjectName == "DocPdf").SignatureFormat = 0;
                PrmPosition.Documents.Find(d => d.DocumentObjectName == "DocPdf").UseTimeStamp = false;
                PrmPosition.Documents.Find(d => d.DocumentObjectName == "DocPdf").CAdESSignatureType = 0;


                actionConditions.ForEach(act =>
                {
                    if (act.DigitalSignatureRequired)
                    {
                        //SIGNATURE_REQUIRED_TEST = true;
                        PrmPosition.Events.FirstOrDefault(e => e.Id == act.ActionId).DigitalSignatureRequired = act.DigitalSignatureRequired;
                    }
                });

                foreach (var doc in PrmPosition.Documents)
                    doc.IsChanged = true;

            }
            else if (approverType == "PositionGroup")
            {
                if (PrmPositionGroup.Documents.Count == 2)
                {
                    PrmPositionGroup.Documents.RemoveAt(0);
                }
                PrmPositionGroup.Documents.Insert(0, documentPDF);
                PrmPositionGroup.Documents.Find(d => d.DocumentObjectName == "DocPdf").PanelSize = PanelSize.Large;
                PrmPositionGroup.Documents.Find(d => d.DocumentObjectName == "DocPdf").ShowEvents = true;
                PrmPositionGroup.Documents.Find(d => d.DocumentObjectName == "DocPdf").SignatureOption = 2;
                PrmPositionGroup.Documents.Find(d => d.DocumentObjectName == "DocPdf").SignatureFormat = 0;
                PrmPositionGroup.Documents.Find(d => d.DocumentObjectName == "DocPdf").UseTimeStamp = false;
                PrmPositionGroup.Documents.Find(d => d.DocumentObjectName == "DocPdf").CAdESSignatureType = 0;


                actionConditions.ForEach(act =>
                {
                    if (act.DigitalSignatureRequired)
                    {
                        //SIGNATURE_REQUIRED_TEST = true;
                        PrmPositionGroup.Events.FirstOrDefault(e => e.Id == act.ActionId).DigitalSignatureRequired = act.DigitalSignatureRequired;
                        LogExtension.Log(act.ActionId, _workflowData.Context);
                    }
                });

                foreach (var doc in PrmPositionGroup.Documents)
                    doc.IsChanged = true;
            }
            else
            {
                throw new Exception("Approver Type does not found!");
            }
        }

        public long? GetApproverManager(long? managerOfDocumentId)
        {
            if (!managerOfDocumentId.HasValue)
                return null;

            var json = varOnaySiraDetay?.Value?.ToString();

            if (string.IsNullOrWhiteSpace(json))
                return null;

            var onayciList =
                JsonConvert.DeserializeObject<List<SiraOnayDetayDTO>>(json);

            if (onayciList == null || onayciList.Count == 0)
                return null;

            var visitedDocumentIds = new HashSet<long>();

            /*
            * Metoda mevcut -3 satırının ManagerOf değeri gönderiliyor.
            * Bu nedenle en az bir yönetici seviyesine çıkılacak.
            */
            var managerLevel = 1;
            var currentDocumentId = managerOfDocumentId.Value;

            SiraOnayDetayDTO baseApproverRow = null;

            while (true)
            {
                if (!visitedDocumentIds.Add(currentDocumentId))
                {
                    LogExtension.Log(
                        $"Onaycı yöneticisi zincirinde döngü tespit edildi. " +
                        $"MdlDocumentId: {currentDocumentId}",
                        _workflowData.Context
                    );

                    return null;
                }

                var currentRow = onayciList.FirstOrDefault(
                    x => x.MdlDocumentId == currentDocumentId
                );

                if (currentRow == null)
                {

                    throw new Exception("ManagerOf ile belirtilen onaycı satırı bulunamadı.");

                }

                /*
                * Approver string olduğu için önce long'a çevriliyor.
                */
                var approverRaw = (currentRow.Approver ?? "").Trim();

                if (!long.TryParse(approverRaw, out var currentApproverValue))
                {
                    LogExtension.Log(
                        $"Approver değeri sayısal değil. " +
                        $"MdlDocumentId: {currentRow.MdlDocumentId}, " +
                        $"Approver: {currentRow.Approver}",
                        _workflowData.Context
                    );

                    return null;
                }

                /*
                * Referans verilen satır da -3 ise ManagerOf zincirinde
                * temel onaycıya doğru ilerlemeye devam et.
                */
                if (currentApproverValue == -3)
                {
                    var managerOfRaw = (currentRow.ManagerOf ?? "").Trim();

                    if (!long.TryParse(managerOfRaw, out var nextDocumentId))
                    {
                        LogExtension.Log(
                            $"Approver değeri -3 olan satırın ManagerOf değeri boş veya geçersiz. " +
                            $"MdlDocumentId: {currentRow.MdlDocumentId}, " +
                            $"ManagerOf: {currentRow.ManagerOf}",
                            _workflowData.Context
                        );

                        return null;
                    }

                    managerLevel++;
                    currentDocumentId = nextDocumentId;
                    continue;
                }

                baseApproverRow = currentRow;
                break;
            }

            var baseApproverRaw = (baseApproverRow.Approver ?? "").Trim();

            if (!long.TryParse(baseApproverRaw, out var baseApproverValue))
            {
                LogExtension.Log(
                    $"Temel onaycı satırının Approver değeri geçersiz. " +
                    $"MdlDocumentId: {baseApproverRow.MdlDocumentId}, " +
                    $"Approver: {baseApproverRow.Approver}",
                    _workflowData.Context
                );

                return null;
            }

            long? currentUserId = null;

            if (baseApproverValue == -1)
            {
                long starterUserId = _workflowData.FlowStarter.Id;
                var starterManagerUserId = GetUserManager(starterUserId, _workflowData.Context);

                if (!starterManagerUserId.HasValue)
                {
                    LogExtension.Log("Uyarı " + $"Akış Başlatanın yöneticisi bulunamadı.", _workflowData.Context);
                }

                currentUserId = starterManagerUserId;
            }
            else if (baseApproverValue == -2)
            {
                try
                {
                    AssignStarterDepartmentManager.SetDepartmentManagerUserFromDepartment(
                        DepartmentStarter,
                        PosStarterDepartmentManager);
                }
                catch
                {
                    LogExtension.Log("Uyarı " + $"Akış Başlatanın departman yöneticisi bulunamadı", _workflowData.Context);
                    return null;
                }

                var departmentManager = PosStarterDepartmentManager.GetUserInfo();

                if (departmentManager == null || departmentManager.UserName == "admin" || !departmentManager.Status)
                {
                    LogExtension.Log("Uyarı " + $"Akış Başlatanın departman yöneticisi bulunamadı", _workflowData.Context);
                    return null;
                }

                currentUserId = departmentManager.Id;
            }
            else if (baseApproverValue == -4)
            {
                currentUserId = _workflowData.FlowStarter.Id;
            }
            else if (baseApproverValue > 0)
            {
                LogExtension.Log("approver positive", _workflowData.Context);
                currentUserId = GetUserByPosition(
                    baseApproverValue,
                    _workflowData.Context
                );
                LogExtension.Log(currentUserId, _workflowData.Context);
            }
            else
            {
                throw new Exception(
                    $"Desteklenmeyen temel Approver değeri. " +
                    $"MdlDocumentId: {baseApproverRow.MdlDocumentId}, " +
                    $"Approver: {baseApproverValue}");
            }

            if (!currentUserId.HasValue)
            {
                LogExtension.Log(
                    $"Temel onaycı kullanıcısı bulunamadı. " +
                    $"MdlDocumentId: {baseApproverRow.MdlDocumentId}, " +
                    $"Approver: {baseApproverValue}. Onay adımı atlanacak.",
                    _workflowData.Context
                );

                return null;
            }

            /*
            * Kaç tane -3 seviyesi geçildiyse o kadar kez yöneticiye çık.
            * İstenen seviyeye tam ulaşılamazsa eldeki son kullanıcı atanmaz.
            */
            for (var level = 0; level < managerLevel; level++)
            {
                LogExtension.Log(level, _workflowData.Context);
                var managerUserId = GetUserManager(
                    currentUserId.Value,
                    _workflowData.Context
                );

                LogExtension.Log(managerUserId, _workflowData.Context);

                if (!managerUserId.HasValue)
                {
                    LogExtension.Log(
                        $"{level + 1}. yönetici seviyesinde kullanıcı bulunamadı. " +
                        $"İstenen toplam seviye: {managerLevel}. " +
                        $"Onay adımı atlanacak.",
                        _workflowData.Context
                    );

                    return null;
                }

                currentUserId = managerUserId;
            }

            return currentUserId;
        }

        private void SkipCurrentApproverAndPrepareNext(OnExecuteEventArguments args, int actionId)
        {
            int mevcutSiraNo = Convert.ToInt32(varMevcutSiraNo.Value);

            if (actionId == 21)
                varMevcutSiraNo.Value = mevcutSiraNo - 1;
            else
                varMevcutSiraNo.Value = mevcutSiraNo + 1;

            LogExtension.Log($"Onaycı bulunamadığı için sıra atlandı. " + $"Yeni sıra: {varMevcutSiraNo.Value}", _workflowData.Context);

            FncSiradakiOnayciKontrol_Execute(this, args);
        }

        private string CreateFileAndAttach()
        {
            // request: form grid + mukayese tablosundan doldurulmuş ExportRequest
            // (istemci buildExportData() ile aynı JSON şeması — ExportModels.cs)
            LogExtension.Log("[MukayeseExport] CreateFileAndAttach basladi", _workflowData.Context);
            var request = BuildExportRequestFromForm(
                Document1.Controls,
                _workflowData.Context,
                ServiceAPI,
                _workflowData.General.ProjectName);
            LogExtension.Log("[MukayeseExport] CreateFileAndAttach ExportRequest hazir; PDF/Excel uretiliyor", _workflowData.Context);
            string grupNo = Document1.Controls["tboxteklifGrupNo"].Value.ToString();

            if (!ExportRequestValidator.TryValidate(request, out var validationError))
                throw new Exception(validationError);

            var excelBytes = BuildMukayeseExcelBytes(request);
            // Sipariş süreci oluşmuşsa PDF zorunludur; sipariş oluşmayan senaryoda bölüm atlanır.
            string siparisProcessIdsCsv = Convert.ToString(VarSiparisProcessIds.Value);
            bool siparisPdfZorunlu = !string.IsNullOrWhiteSpace(siparisProcessIdsCsv);
            var pdfBytes = BuildMergedDegerlendirmePdfBytes(
                request,
                Document1.Controls,
                ServiceAPI,
                _workflowData.Context,
                siparisPdfZorunlu,
                siparisProcessIdsCsv);
            // var wordBytes = BuildMukayeseWordBytes(request);

            var exportGuid = Guid.NewGuid();

            //TODO: Değerlendirme Belge No'dan(docNo) yapmak daha iyi olacak sanki
            var teklifGrupNo = ControlText(Document1.Controls, "tboxteklifGrupNo");
            Document1.Controls["tboxExportGUID"].Value = exportGuid.ToString("N");
            var xlsxName = ExportAttachmentNames.BuildMukayeseFlowFileName(
                "X", teklifGrupNo, exportGuid.ToString("N"), "xlsx");
            var pdfName = ExportAttachmentNames.BuildMukayeseFlowFileName(
                "P", teklifGrupNo, exportGuid.ToString("N"), "pdf");
            // var docxName = ExportAttachmentNames.BuildMukayeseFlowFileName(
            //     "W", teklifGrupNo, exportGuid.ToString("N"), "docx");

            const string dmFolder = "Dokümanlar/Satın Alma/Teklif/Teklif Değerlendirme/Değerlendirme Çıktıları";

            string xlsxDmPath = $"{dmFolder}/{xlsxName}";
            xlsxDmPath = xlsxDmPath.Normalize(NormalizationForm.FormC);
            UploadToDm(ServiceAPI, Document1, xlsxDmPath, excelBytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");

            string pdfDmPath = $"{dmFolder}/{pdfName}";
            pdfDmPath = pdfDmPath.Normalize(NormalizationForm.FormC);
            UploadToDm(ServiceAPI, Document1, pdfDmPath, pdfBytes,
                "application/pdf");

            // string wordDmPath = $"{dmFolder}/{docxName}";
            // wordDmPath = wordDmPath.Normalize(NormalizationForm.FormC);
            // UploadToDm(ServiceAPI, Document1, wordDmPath, wordBytes,
            //     "application/vnd.openxmlformats-officedocument.wordprocessingml.document");

            DMHelper.AddFiletoRelatedDocument(
                ServiceAPI,
                Document1,
                xlsxDmPath,
                "rdExportDocs",
                _workflowData.Context,
                "xlsx");

            DMHelper.AddFiletoRelatedDocument(
                ServiceAPI,
                Document1,
                pdfDmPath,
                "rdExportDocs",
                _workflowData.Context,
                "pdf");

            // DMHelper.AddFiletoRelatedDocument(
            //     ServiceAPI,
            //     Document1,
            //     wordDmPath,
            //     "rdExportDocs",
            //     _workflowData.Context,
            //     "docx");

            return pdfDmPath;
        }

        public void DeleteFiles()
        {
            var rdExportDocs = RelatedDocumentsData.FromControl(Document1.Controls["rdExportDocs"]);
            int fileCount = rdExportDocs.Files.Count();
            if (fileCount > 0)
            {
                rdExportDocs.Files.Clear();
                FormData data = new FormData();
                data.ControlValues.Add("rdExportDocs", JsonConvert.SerializeObject(rdExportDocs));
                Document1.FormInstance.MergeData(data.ControlValues);
                Document1.SaveDocument().Wait();
                varPDFDmPath.Value = "";
                varImzaciSiraNo.Value = -1;
            }
            LogExtension.Log("Deleted files", _workflowData.Context);

            if (PrmPosition.Documents != null && PrmPosition.Documents.Count > 0)
            {
                var pdfDoc = PrmPosition.Documents
                    .FirstOrDefault(d => d.DocumentObjectName == "DocPdf");

                if (pdfDoc != null)
                    PrmPosition.Documents.Remove(pdfDoc);
            }

            if (PrmPositionGroup.Documents != null && PrmPositionGroup.Documents.Count > 0)
            {
                var pdfDoc = PrmPositionGroup.Documents
                    .FirstOrDefault(d => d.DocumentObjectName == "DocPdf");

                if (pdfDoc != null)
                {
                    PrmPositionGroup.Documents.Remove(pdfDoc);
                    foreach (var doc in PrmPositionGroup.Documents)
                        doc.IsChanged = true;
                }
            }

            LogExtension.Log("Deleted files", _workflowData.Context);
        }


        static readonly Dictionary<string, string> FxCurrencySymbols = new(StringComparer.OrdinalIgnoreCase)
        {
            ["TRY"] = "₺",
            ["USD"] = "$",
            ["EUR"] = "€",
            ["GBP"] = "£",
        };

        sealed class MukayeseCurrencyOption
        {
            public string Code { get; set; } = "TRY";
            public string Symbol { get; set; } = "₺";
            /// <summary>Yabancı/TRY çarpanı — TS `MukayeseTablosu.currencies[code].rate`.</summary>
            public double Rate { get; set; } = 1d;
            public string? RateDate { get; set; }
        }

        sealed class MukayeseBuiltQuote
        {
            public int SupplierId { get; set; }
            public string SupplierCode { get; set; } = "";
            public string SupplierName { get; set; } = "";
            public string TeklifNo { get; set; } = "";
            public double TeklifMiktari { get; set; }
            public double UnitPrice { get; set; }
            public double Total { get; set; }
            public string QuoteTerminDate { get; set; } = "";
            public string? Currency { get; set; }
            public double? IskontoOrani { get; set; }
        }

        sealed class MukayeseBuiltItem
        {
            public int ItemId { get; set; }
            public string Material { get; set; } = "";
            public string Code { get; set; } = "";
            public string Unit { get; set; } = "-";
            public double Quantity { get; set; }
            public string RequestTerminDate { get; set; } = "";
            public string VatRate { get; set; } = "";
            public string? ItemType { get; set; }
            public string? MainGroup { get; set; }
            public string? SubGroup { get; set; }
            public string? Brand { get; set; }
            public string? Model { get; set; }
            public string? KikArticle { get; set; }
            public string? Justification { get; set; }
            public List<MukayeseBuiltQuote> Quotes { get; } = new();
        }

        sealed class MukayeseSupplierInfo
        {
            public int SupplierId { get; set; }
            public string SupplierCode { get; set; } = "";
            public string SupplierName { get; set; } = "";
        }

        sealed class MukayeseSelectionState
        {
            public Dictionary<int, List<int>> SelectedSupplierIdsByItem { get; } = new();
            public Dictionary<string, double> SiparisQtyByQuote { get; } = new(StringComparer.Ordinal);
            public string CurrentCurrency { get; set; } = "TRY";

            public bool IsQuoteSelected(int itemId, int supplierId)
            {
                if (!SelectedSupplierIdsByItem.TryGetValue(itemId, out List<int> ids))
                    return false;
                return ids.Contains(supplierId);
            }

            public IReadOnlyList<int> GetSelectedSupplierIds(int itemId)
            {
                if (SelectedSupplierIdsByItem.TryGetValue(itemId, out List<int> ids))
                    return ids;
                return Array.Empty<int>();
            }
        }

        static string BuildMukayeseFlowExportFileName(string grupNo, string formatCode, Guid exportGuid, string extension)
        {
            var ext = extension.TrimStart('.');
            return $"{grupNo}_{formatCode}_{exportGuid:N}.{ext}";
        }

        static List<T> ExecuteMukayeseExportQuery<T>(ServiceAPI serviceApi, string projectName, string queryName, object? parameters = null)
        {
            var rows = serviceApi.DataSourceManager.ExecuteQuery<T>(projectName, queryName, parameters ?? new { }).Result;
            return rows ?? new List<T>();
        }

        static ExportRequest BuildExportRequestFromForm(
            dynamic controls,
            Context logContext,
            ServiceAPI serviceApi,
            string projectName)
        {
            var teklifGrupNo = ControlText(controls, "tboxteklifGrupNo");
            if (string.IsNullOrWhiteSpace(teklifGrupNo))
                throw new InvalidOperationException("tboxteklifGrupNo boş; Mukayese export yapılamaz.");

            // 2.YÖNTEM Henüz Yapılmadı: İstemci export anında yazdıysa ve teklif meta doluysa kullan; aksi halde datasource'dan kur
            // tboxMukayeseExportJson yolu şimdilik kapalı — export datasource + grid seçiminden kurulur.
            // var prebuilt = TryLoadExportRequestFromJsonControl(controls, "tboxMukayeseExportJson");
            // if (prebuilt != null
            //     && ExportRequestHasRichQuoteMetadata(prebuilt)
            //     && ExportRequestValidator.TryValidate(prebuilt, out string _))
            // {
            //     EnrichExportRequestFromControls(prebuilt, controls, teklifGrupNo);
            //     return prebuilt;
            // }

            var teklifGrupParameters = new { prmTeklifGrupNo = teklifGrupNo };

            var firmaRows = ExecuteMukayeseExportQuery<MukayeseFirmaDTO>(
                serviceApi,
                projectName,
                "GetMukayeseFirmalarByTeklifGrupNo",
                teklifGrupParameters);

            var quoteRows = ExecuteMukayeseExportQuery<MukayeseQuoteDTO>(
                serviceApi,
                projectName,
                "GetMukayeseQuotesByTeklifGrupNo",
                teklifGrupParameters);

            if (quoteRows.Count == 0)
                throw new InvalidOperationException("GetMukayeseQuotesByTeklifGrupNo sonucu boş.");

            LogMukayeseQuoteDtoTypeInfo(logContext);
            LogQuoteRowsRawDiagnostics(logContext, teklifGrupNo, quoteRows);

            var isCokFirma = FetchIsCokFirmaMode(serviceApi, projectName);
            const string defaultCurrency = "TRY";
            var currencies = FetchMukayeseCurrencies(serviceApi, projectName, defaultCurrency);

            var items = BuildItemsFromQuoteRows(quoteRows);
            LogBuiltItemsDiagnostics(logContext, items);
            var selection = BuildSelectionFromGrid(controls, items);
            ApplyJustificationFromGrid(controls, items);
            var talepByMalzeme = FetchTalepUniqueIdsByMalzemeKodu(teklifGrupNo, serviceApi, projectName);
            var displayCurrency = ResolveDisplayCurrency(selection.CurrentCurrency, defaultCurrency, currencies);
            ValidateQuoteCurrenciesHaveRates(items, currencies, defaultCurrency, displayCurrency);
            var suppliers = BuildSupplierList(firmaRows);

            var exportRequest = AssembleExportRequest(
                controls,
                teklifGrupNo,
                items,
                suppliers,
                selection,
                currencies,
                displayCurrency,
                defaultCurrency,
                talepByMalzeme,
                enableMultiSupplierSelection: isCokFirma,
                enableAlinacakMiktarInput: isCokFirma,
                capAlinacakSumAtTalep: true);
            ApplyExportLogo(exportRequest, controls);
            LogExportRequestDiagnostics(logContext, exportRequest);
            return exportRequest;
        }

        static bool ExportRequestHasRichQuoteMetadata(ExportRequest req)
        {
            foreach (var item in req.Items)
            {
                if (!string.IsNullOrWhiteSpace(item.RequestTerminDate))
                    return true;
                if (!string.IsNullOrWhiteSpace(item.VatRate))
                    return true;
                foreach (var q in item.Quotes)
                {
                    if (q.IskontoOrani.HasValue)
                        return true;
                    if (!string.IsNullOrWhiteSpace(q.QuoteTerminDate))
                        return true;
                }
            }

            return false;
        }

        static void EnrichExportRequestFromControls(ExportRequest req, dynamic controls, string teklifGrupNo)
        {
            if (string.IsNullOrWhiteSpace(req.TeklifGrupNo))
                req.TeklifGrupNo = teklifGrupNo;
            if (string.IsNullOrWhiteSpace(req.KararSonucu))
                req.KararSonucu = NullIfEmpty(ControlText(controls, "txtKararSonucu"));
            if (string.IsNullOrWhiteSpace(req.KikMaddesi))
                req.KikMaddesi = NullIfEmpty(ControlText(controls, "luKikMaddesi"));
            if (string.IsNullOrWhiteSpace(req.DegerlendirmeBelgeNo))
                req.DegerlendirmeBelgeNo = NullIfEmpty(ControlText(controls, "docNo"));
            if (string.IsNullOrWhiteSpace(req.DocumentDate))
                req.DocumentDate = ResolveDocumentDateIso(controls);
            ApplyOnayBelgesiFormFields(req, controls);
        }

        static void ApplyOnayBelgesiFormFields(ExportRequest req, dynamic controls)
        {
            if (string.IsNullOrWhiteSpace(req.IsinAdi))
                req.IsinAdi = NullIfEmpty(ControlText(controls, "tboxIsinAdi"));
            if (!req.YaklasikMaliyet.HasValue)
                req.YaklasikMaliyet = ControlDouble(controls, "nboxYaklasikMaliyet");
            if (!req.KullanilabilirOdenekTutari.HasValue)
                req.KullanilabilirOdenekTutari = ControlDouble(controls, "nboxKullanilabilirOdenekTutari");
            if (string.IsNullOrWhiteSpace(req.ButceTertibi))
                req.ButceTertibi = NullIfEmpty(ControlText(controls, "tboxButceTertibi"));
            if (string.IsNullOrWhiteSpace(req.AvansVerilecekMi))
                req.AvansVerilecekMi = NullIfEmpty(ControlRadioValue(controls, "rdlAvansVerilecekmi"));
            if (string.IsNullOrWhiteSpace(req.IhaleVeyaAlimTuru))
                req.IhaleVeyaAlimTuru = NullIfEmpty(ControlText(controls, "tboxIhaleAlimTuru"));
            if (string.IsNullOrWhiteSpace(req.FiyatFarkiOdenecekMi))
                req.FiyatFarkiOdenecekMi = NullIfEmpty(ControlRadioValue(controls, "rdlFiyatFarkiOdenecekMi"));
            if (string.IsNullOrWhiteSpace(req.FiyatFarkiDayanak))
                req.FiyatFarkiDayanak = NullIfEmpty(ControlText(controls, "tboxDayanak"));
            if (string.IsNullOrWhiteSpace(req.AsilGorevli))
                req.AsilGorevli = NullIfEmpty(ControlText(controls, "tboxAsilGorevli"));
            if (string.IsNullOrWhiteSpace(req.YedekGorevli))
                req.YedekGorevli = NullIfEmpty(ControlText(controls, "tboxYedekGorevli"));
            if (string.IsNullOrWhiteSpace(req.MukayeseAciklama))
                req.MukayeseAciklama = NullIfEmpty(ControlText(controls, "txtMukayeseAciklama"));
            if (string.IsNullOrWhiteSpace(req.UsrFirmaAdi))
                req.UsrFirmaAdi = NullIfEmpty(ControlText(controls, "usrFirmaAdi"));
            if (string.IsNullOrWhiteSpace(req.AlimGorevlisiAdSoyad))
                req.AlimGorevlisiAdSoyad = NullIfEmpty(
                    req.AsilGorevli ?? ControlText(controls, "tboxAsilGorevli"));
            if (string.IsNullOrWhiteSpace(req.GenelMudurAdi))
                req.GenelMudurAdi = NullIfEmpty(ControlText(controls, "txtGenelMudurAdi"));
        }

        static void ApplyExportLogo(ExportRequest req, dynamic controls)
        {
            if (!string.IsNullOrWhiteSpace(req.LogoBase64))
                return;

            var imageUrl = ControlText(controls, "tboxImageUrl");
            req.LogoImageUrl = NullIfEmpty(imageUrl);
            req.LogoBase64 = TeklifVermeExportCommon.LoadLogoBase64FromImageUrl(imageUrl);
        }

        static List<TeklifIstemeMalzemeTalepDTO> FetchMalzemeTalepleriByGrupNo(
            string teklifGrupNo,
            ServiceAPI serviceApi,
            string projectName)
        {
            if (string.IsNullOrWhiteSpace(teklifGrupNo))
                return new List<TeklifIstemeMalzemeTalepDTO>();

            try
            {
                return ExecuteMukayeseExportQuery<TeklifIstemeMalzemeTalepDTO>(
                    serviceApi,
                    projectName,
                    "getTeklifIstemeMalzemeTalepleri",
                    new { prmTeklifGrupNo = teklifGrupNo });
            }
            catch
            {
                return new List<TeklifIstemeMalzemeTalepDTO>();
            }
        }

        static GridData BuildMalzemeTalepleriGridForSiparis(
            dynamic dgControl,
            IReadOnlyList<TeklifIstemeMalzemeTalepDTO> talepRows,
            ISet<string> secilenMalzemeKodlari)
        {
            var grid = GridData.FromControl(dgControl);
            grid.Rows = new List<GridDataRow>();

            var cols = grid.Columns;
            int rowId = 1;

            foreach (var talep in talepRows)
            {
                var malzemeKodu = NormalizeText(talep.MalzemeKodu);
                if (string.IsNullOrEmpty(malzemeKodu) || !secilenMalzemeKodlari.Contains(malzemeKodu))
                    continue;

                var dstRow = new GridDataRow
                {
                    Cells = new List<GridDataRowCell>()
                };

                foreach (var col in cols)
                {
                    object? value = null;
                    string? text = null;

                    switch (col.Name)
                    {
                        case "GridRowId":
                            value = rowId;
                            text = rowId.ToString(CultureInfo.InvariantCulture);
                            break;
                        case "MalzemeKartiDocumentId":
                            value = talep.MalzemeKartiDocumentId;
                            text = talep.MalzemeKartiDocumentId?.ToString(CultureInfo.InvariantCulture) ?? "";
                            break;
                        case "MalzemeKodu":
                            value = malzemeKodu;
                            text = malzemeKodu;
                            break;
                        case "TalepProcessId":
                            value = talep.TalepProcessId;
                            text = talep.TalepProcessId?.ToString(CultureInfo.InvariantCulture) ?? "";
                            break;
                        case "TalepRequestId":
                            value = talep.TalepRequestId;
                            text = talep.TalepRequestId?.ToString(CultureInfo.InvariantCulture) ?? "";
                            break;
                        case "TalepUniqueId":
                            value = talep.TalepUniqueId;
                            text = talep.TalepUniqueId ?? "";
                            break;
                        case "TalepMiktari":
                            value = talep.TalepMiktari;
                            text = talep.TalepMiktari?.ToString(CultureInfo.InvariantCulture) ?? "";
                            break;
                    }

                    dstRow.Cells.Add(new GridDataRowCell(value, col.Name, text, col));
                }

                grid.Rows.Add(dstRow);
                rowId++;
            }

            return grid;
        }

        static Dictionary<string, List<string>> FetchTalepUniqueIdsByMalzemeKodu(
            string teklifGrupNo,
            ServiceAPI serviceApi,
            string projectName)
        {
            var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var rows = FetchMalzemeTalepleriByGrupNo(teklifGrupNo, serviceApi, projectName);

                foreach (var row in rows)
                {
                    var code = NormalizeText(row.MalzemeKodu);
                    var tid = NormalizeText(row.TalepUniqueId);
                    if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(tid))
                        continue;
                    if (!map.TryGetValue(code, out List<string>? list))
                    {
                        list = new List<string>();
                        map[code] = list;
                    }

                    if (!list.Any(x => string.Equals(x, tid, StringComparison.OrdinalIgnoreCase)))
                        list.Add(tid);
                }

                foreach (var list in map.Values)
                    list.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch
            {
                // talep listesi yoksa export devam eder
            }

            return map;
        }

        static List<TeklifIstemeMalzemeTalepDTO> FetchTaleplerByGrupNo(
            string teklifGrupNo,
            ServiceAPI serviceApi,
            string projectName)
        {

            try
            {
                var rows = ExecuteMukayeseExportQuery<TeklifIstemeMalzemeTalepDTO>(
                    serviceApi,
                    projectName,
                    "getTeklifIstemeMalzemeTalepleri",
                    new { prmTeklifGrupNo = teklifGrupNo });
                return rows;

            }
            catch
            {
                throw new Exception("Malzemelerin Talepleri bulunamadı");
            }

        }

        static void ApplyRequestNumbersToExportItem(
            ExportItem exportItem,
            MukayeseBuiltItem item,
            IReadOnlyDictionary<string, List<string>> talepByMalzeme)
        {
            var code = NormalizeText(item.Code) ?? "";
            if (string.IsNullOrEmpty(code)
                || !talepByMalzeme.TryGetValue(code, out List<string>? ids)
                || ids == null
                || ids.Count == 0)
                return;

            exportItem.RequestNumbersList = ids.ToList();
            exportItem.RequestNumbers = string.Join(", ", ids);
        }

        static ExportRequest? TryLoadExportRequestFromJsonControl(dynamic controls, string controlName)
        {
            var json = ControlText(controls, controlName);
            if (string.IsNullOrWhiteSpace(json))
                return null;
            try
            {
                return System.Text.Json.JsonSerializer.Deserialize<ExportRequest>(json,
                    new System.Text.Json.JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true,
                    });
            }
            catch
            {
                return null;
            }
        }

        static bool FetchIsCokFirmaMode(ServiceAPI serviceApi, string projectName)
        {
            var rows = ExecuteMukayeseExportQuery<TeklifDegerlendirmeKalemParcalamaDTO>(
                serviceApi,
                projectName,
                "getTeklifDegerlendirmeKalemParcalama");

            if (rows.Count == 0)
                return false;

            return rows[0].VALUE == 2;
        }

        static Dictionary<string, MukayeseCurrencyOption> FetchMukayeseCurrencies(
            ServiceAPI serviceApi,
            string projectName,
            string defaultCurrency)
        {
            var map = new Dictionary<string, MukayeseCurrencyOption>(StringComparer.OrdinalIgnoreCase)
            {
                [defaultCurrency] = new MukayeseCurrencyOption
                {
                    Code = defaultCurrency,
                    Symbol = FxCurrencySymbols.TryGetValue(defaultCurrency, out string sym) ? sym : defaultCurrency,
                    Rate = 1d,
                },
            };

            var rows = ExecuteMukayeseExportQuery<ExchangeRatesTodayDTO>(
                serviceApi,
                projectName,
                "getExchangeRatesToday");

            string? fallbackRateDate = null;

            foreach (var row in rows)
            {
                var code = NormalizeText(row.CurrencyCode)?.ToUpperInvariant();
                if (string.IsNullOrEmpty(code) || code == "TRY")
                    continue;

                if (row.ForexSelling <= 0)
                    continue;

                var rateDate = ParseIsoDateFromExchangeRateRow(row);
                if (!string.IsNullOrEmpty(rateDate) && fallbackRateDate == null)
                    fallbackRateDate = rateDate;

                map[code] = new MukayeseCurrencyOption
                {
                    Code = code,
                    Symbol = FxCurrencySymbols.TryGetValue(code, out string fxSym) ? fxSym : code,
                    Rate = 1d / row.ForexSelling,
                    RateDate = rateDate,
                };
            }

            if (!map.ContainsKey("TRY"))
            {
                map["TRY"] = new MukayeseCurrencyOption
                {
                    Code = "TRY",
                    Symbol = "₺",
                    Rate = 1d,
                    RateDate = fallbackRateDate,
                };
            }

            return map;
        }

        static string ResolveDisplayCurrency(
            string selectionCurrency,
            string defaultCurrency,
            Dictionary<string, MukayeseCurrencyOption> currencies)
        {
            var code = NormalizeText(selectionCurrency)?.ToUpperInvariant();
            if (!string.IsNullOrEmpty(code) && currencies.ContainsKey(code))
                return code;
            if (currencies.ContainsKey(defaultCurrency))
                return defaultCurrency;
            return currencies.Keys.FirstOrDefault() ?? "TRY";
        }

        static List<MukayeseSupplierInfo> BuildSupplierList(IEnumerable<MukayeseFirmaDTO> firmaRows)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<MukayeseSupplierInfo>();

            foreach (var row in firmaRows)
            {
                var supplierCode = NormalizeText(row.SupplierCode);
                if (string.IsNullOrEmpty(supplierCode) || !seen.Add(supplierCode))
                    continue;

                list.Add(new MukayeseSupplierInfo
                {
                    SupplierId = row.SupplierId,
                    SupplierCode = supplierCode,
                    SupplierName = NormalizeText(row.SupplierName) ?? "",
                });
            }

            return list;
        }

        static string ResolveMukayeseItemMaterial(MukayeseQuoteDTO row)
        {
            var name = NormalizeText(row.ItemName);
            if (!string.IsNullOrEmpty(name))
                return name;

            var desc = NormalizeText(row.ItemDesc);
            if (!string.IsNullOrEmpty(desc))
                return desc;

            return NormalizeText(row.ItemTechnicalDesc) ?? "";
        }

        static List<MukayeseBuiltItem> BuildItemsFromQuoteRows(IEnumerable<MukayeseQuoteDTO> quoteRows)
        {
            var itemMap = new Dictionary<string, MukayeseBuiltItem>(StringComparer.Ordinal);
            var rowIndex = 0;

            foreach (var row in quoteRows)
            {
                rowIndex++;
                var itemMatchId = NormalizeText(row.ItemMatchId);
                var itemCode = NormalizeText(row.ItemCode);
                var itemKey = !string.IsNullOrEmpty(itemMatchId)
                    ? itemMatchId
                    : !string.IsNullOrEmpty(itemCode)
                        ? itemCode
                        : $"ROW_{rowIndex}";

                if (!itemMap.TryGetValue(itemKey, out MukayeseBuiltItem item))
                {
                    item = new MukayeseBuiltItem
                    {
                        ItemId = itemMap.Count + 1,
                        Material = ResolveMukayeseItemMaterial(row),
                        Code = string.IsNullOrEmpty(itemCode) ? "-" : itemCode,
                        Unit = NormalizeText(row.Unit) ?? "-",
                        Quantity = ParseTrQty(row.RequestQuoteQuantity ?? row.QuoteQuantity),
                        RequestTerminDate = FormatExportTerminDate(row.RequestTerminDate),
                        VatRate = row.KDVOrani.HasValue
                            ? Convert.ToString(row.KDVOrani.Value, CultureInfo.InvariantCulture)
                            : "",
                    };
                    ApplyItemMetaFromQuoteRow(item, row);
                    itemMap[itemKey] = item;
                }
                else
                {
                    MergeItemMetaFromQuoteRowIfMissing(item, row);
                }
            }

            rowIndex = 0;
            foreach (var row in quoteRows)
            {
                rowIndex++;
                var itemMatchId = NormalizeText(row.ItemMatchId);
                var itemCode = NormalizeText(row.ItemCode);
                var itemKey = !string.IsNullOrEmpty(itemMatchId)
                    ? itemMatchId
                    : !string.IsNullOrEmpty(itemCode)
                        ? itemCode
                        : $"ROW_{rowIndex}";

                if (!itemMap.TryGetValue(itemKey, out MukayeseBuiltItem quoteItem))
                    continue;

                double? isk = null;
                if (row.Iskonto.HasValue)
                    isk = Math.Truncate(row.Iskonto.Value);

                var currency = NormalizeText(row.Currency)?.ToUpperInvariant();

                quoteItem.Quotes.Add(new MukayeseBuiltQuote
                {
                    SupplierId = row.SupplierId,
                    SupplierCode = NormalizeText(row.SupplierCode) ?? "",
                    SupplierName = NormalizeText(row.SupplierName) ?? "",
                    TeklifNo = NormalizeText(row.TeklifNo) ?? "",
                    TeklifMiktari = ParseTrQty(row.QuoteQuantity),
                    UnitPrice = row.QuoteUnitPrice,
                    Total = row.TotalPrice,
                    QuoteTerminDate = FormatExportTerminDate(row.QuoteTerminDate),
                    Currency = string.IsNullOrEmpty(currency) ? null : currency,
                    IskontoOrani = isk,
                });
            }

            return itemMap.Values.ToList();
        }

        static void ApplyItemMetaFromQuoteRow(MukayeseBuiltItem item, MukayeseQuoteDTO row)
        {
            item.ItemType = FirstNonEmpty(item.ItemType, NormalizeText(row.ItemType));
            item.KikArticle = FirstNonEmpty(item.KikArticle, NormalizeText(row.KikMaddesi));
            item.MainGroup = FirstNonEmpty(item.MainGroup, NormalizeText(row.MainGroup));
            item.SubGroup = FirstNonEmpty(item.SubGroup, NormalizeText(row.SubGroup));
            item.Brand = FirstNonEmpty(item.Brand, NormalizeText(row.Brand));
            item.Model = FirstNonEmpty(item.Model, NormalizeText(row.Model));
        }

        static void MergeItemMetaFromQuoteRowIfMissing(MukayeseBuiltItem item, MukayeseQuoteDTO row)
        {
            if (string.IsNullOrWhiteSpace(item.ItemType))
                item.ItemType = NormalizeText(row.ItemType);
            if (string.IsNullOrWhiteSpace(item.KikArticle))
                item.KikArticle = NormalizeText(row.KikMaddesi);
            if (string.IsNullOrWhiteSpace(item.MainGroup))
                item.MainGroup = NormalizeText(row.MainGroup);
            if (string.IsNullOrWhiteSpace(item.SubGroup))
                item.SubGroup = NormalizeText(row.SubGroup);
            if (string.IsNullOrWhiteSpace(item.Brand))
                item.Brand = NormalizeText(row.Brand);
            if (string.IsNullOrWhiteSpace(item.Model))
                item.Model = NormalizeText(row.Model);
            if (string.IsNullOrWhiteSpace(item.RequestTerminDate))
            {
                var reqTerm = FormatExportTerminDate(row.RequestTerminDate);
                if (!string.IsNullOrWhiteSpace(reqTerm))
                    item.RequestTerminDate = reqTerm;
            }

            if (string.IsNullOrWhiteSpace(item.VatRate) && row.KDVOrani.HasValue)
            {
                item.VatRate = Convert.ToString(row.KDVOrani.Value, CultureInfo.InvariantCulture);
            }
        }

        static MukayeseSelectionState BuildSelectionFromGrid(
            dynamic controls,
            IReadOnlyList<MukayeseBuiltItem> items)
        {
            var state = new MukayeseSelectionState();
            var gridData = TryReadGrid(controls, "dgSecilenTeklifler");
            if (gridData == null || gridData.Count == 0)
                return state;

            foreach (var row in gridData)
            {
                var malzemeKodu = NormalizeText(GridRowText(row, "MalzemeKodu"));
                var firmaKodu = NormalizeText(GridRowText(row, "FirmaKodu"));
                if (string.IsNullOrEmpty(malzemeKodu) || string.IsNullOrEmpty(firmaKodu))
                    continue;

                var item = items.FirstOrDefault(it =>
                    string.Equals(NormalizeText(it.Code), malzemeKodu, StringComparison.OrdinalIgnoreCase));
                if (item == null)
                    continue;

                var quote = item.Quotes.FirstOrDefault(q =>
                    string.Equals(NormalizeText(q.SupplierCode), firmaKodu, StringComparison.OrdinalIgnoreCase));
                if (quote == null)
                    continue;

                if (!state.SelectedSupplierIdsByItem.TryGetValue(item.ItemId, out List<int> ids))
                {
                    ids = new List<int>();
                    state.SelectedSupplierIdsByItem[item.ItemId] = ids;
                }
                if (!ids.Contains(quote.SupplierId))
                    ids.Add(quote.SupplierId);

                var alinacak = ParseTrQty(GridRowText(row, "Alinacak"));
                state.SiparisQtyByQuote[$"{item.ItemId}-{quote.SupplierId}"] = alinacak;

                if (string.IsNullOrEmpty(state.CurrentCurrency))
                {
                    var pb = NormalizeText(GridRowText(row, "ParaBirimi"));
                    if (!string.IsNullOrEmpty(pb))
                        state.CurrentCurrency = pb;
                }
            }

            return state;
        }

        static void ApplyJustificationFromGrid(dynamic controls, IList<MukayeseBuiltItem> items)
        {
            var gridData = TryReadGrid(controls, "dgSecilenTeklifler");
            if (gridData == null || gridData.Count == 0)
            {
                foreach (var it in items)
                    it.Justification = null;
                return;
            }

            foreach (var item in items)
            {
                var codeNorm = NormalizeText(item.Code) ?? "";
                var lines = new List<string>();
                foreach (var row in gridData)
                {
                    var mk = NormalizeText(GridRowText(row, "MalzemeKodu"));
                    if (!string.Equals(mk, codeNorm, StringComparison.OrdinalIgnoreCase))
                        continue;
                    var fk = NormalizeText(GridRowText(row, "FirmaKodu"));
                    var g = NormalizeText(GridRowText(row, "Gerekce"));
                    if (string.IsNullOrEmpty(g))
                        continue;
                    lines.Add(!string.IsNullOrEmpty(fk) ? $"{fk} - {g}" : g);
                }
                item.Justification = lines.Count > 0 ? string.Join("\n", lines) : "-";
            }
        }

        static ExportRequest AssembleExportRequest(
            dynamic controls,
            string teklifGrupNo,
            IReadOnlyList<MukayeseBuiltItem> items,
            IReadOnlyList<MukayeseSupplierInfo> suppliers,
            MukayeseSelectionState selection,
            Dictionary<string, MukayeseCurrencyOption> currencies,
            string displayCurrency,
            string defaultCurrency,
            IReadOnlyDictionary<string, List<string>> talepByMalzeme,
            bool enableMultiSupplierSelection,
            bool enableAlinacakMiktarInput,
            bool capAlinacakSumAtTalep)
        {
            var exportItems = new List<ExportItem>();

            foreach (var item in items)
            {
                var unitPricesConv = item.Quotes
                    .Select(q => ConvertQuoteAmountToCurrency(q, displayCurrency, q.UnitPrice, currencies, defaultCurrency))
                    .ToList();
                var minUnit = unitPricesConv.Count > 0 ? unitPricesConv.Min() : 0d;
                var maxUnit = unitPricesConv.Count > 0 ? unitPricesConv.Max() : 0d;
                var selIds = selection.GetSelectedSupplierIds(item.ItemId);
                int? primarySid = selIds.Count > 0 ? selIds[0] : null;

                var exportItem = new ExportItem
                {
                    Material = item.Material,
                    Code = item.Code,
                    Quantity = item.Quantity,
                    Unit = item.Unit,
                    ItemId = item.ItemId,
                    SelectedSupplierId = primarySid,
                    RequestTerminDate = string.IsNullOrWhiteSpace(item.RequestTerminDate) ? null : item.RequestTerminDate,
                    VatRate = FormatKdvDisplay(item.VatRate),
                    Justification = item.Justification,
                    ItemType = item.ItemType,
                    MainGroup = item.MainGroup,
                    SubGroup = item.SubGroup,
                    Brand = item.Brand,
                    Model = item.Model,
                    KikArticle = item.KikArticle,
                    Quotes = new List<ExportQuote>(),
                };

                ApplyRequestNumbersToExportItem(exportItem, item, talepByMalzeme);

                if (enableMultiSupplierSelection && enableAlinacakMiktarInput && selIds.Count > 1)
                {
                    exportItem.SupplierAllocations = selIds.Select(sid =>
                    {
                        var q = item.Quotes.First(x => x.SupplierId == sid);
                        return new SupplierAllocation
                        {
                            SupplierId = sid,
                            AlinacakMiktar = GetEffectiveSiparisQty(
                                item, q, selection, enableAlinacakMiktarInput),
                        };
                    }).ToList();
                }

                foreach (var quote in item.Quotes)
                {
                    var unitConv = ConvertQuoteAmountToCurrency(
                        quote, displayCurrency, quote.UnitPrice, currencies, defaultCurrency);
                    var isSelected = selection.IsQuoteSelected(item.ItemId, quote.SupplierId);
                    var lineAdj = LineTotalAdjustedForExport(
                        item, quote, selection, enableMultiSupplierSelection, enableAlinacakMiktarInput);

                    var eq = new ExportQuote
                    {
                        SupplierId = quote.SupplierId,
                        SupplierName = quote.SupplierName,
                        TeklifMiktari = quote.TeklifMiktari,
                        UnitPrice = unitConv,
                        Total = ConvertQuoteAmountToCurrency(
                            quote, displayCurrency, quote.Total, currencies, defaultCurrency),
                        IsMin = unitPricesConv.Count > 0 && Math.Abs(unitConv - minUnit) < 1e-9,
                        IsMax = unitPricesConv.Count > 0 && Math.Abs(unitConv - maxUnit) < 1e-9,
                        QuoteTerminDate = string.IsNullOrWhiteSpace(quote.QuoteTerminDate)
                            ? null
                            : quote.QuoteTerminDate,
                        LineTotalAdjusted = ConvertQuoteAmountToCurrency(
                            quote, displayCurrency, lineAdj, currencies, defaultCurrency),
                        CariKodu = ExportCariKoduForPdf(quote),
                        TeklifTalepNo = ExportTeklifTalepNoForPdf(quote),
                    };

                    if (enableAlinacakMiktarInput && isSelected)
                    {
                        eq.AlinacakMiktar = GetEffectiveSiparisQty(
                            item, quote, selection, enableAlinacakMiktarInput);
                    }

                    if (quote.IskontoOrani.HasValue)
                        eq.IskontoOrani = quote.IskontoOrani.Value;

                    exportItem.Quotes.Add(eq);
                }

                exportItems.Add(exportItem);
            }

            var totalsTry = suppliers.Select(sup =>
            {
                double sum = 0;
                foreach (var item in items)
                {
                    var q = item.Quotes.FirstOrDefault(x => x.SupplierId == sup.SupplierId);
                    if (q != null)
                        sum += QuoteAmountToTry(q, q.Total, currencies, defaultCurrency);
                }
                return sum;
            }).ToList();

            var totals = totalsTry
                .Select(t => ConvertTryToCurrency(displayCurrency, t, currencies))
                .ToList();

            double selectedTotalTry = 0;
            foreach (var item in items)
            {
                foreach (var quote in item.Quotes)
                {
                    if (!selection.IsQuoteSelected(item.ItemId, quote.SupplierId))
                        continue;
                    var lineAdj = LineTotalAdjusted(
                        item, quote, selection, enableAlinacakMiktarInput);
                    selectedTotalTry += QuoteAmountToTry(
                        quote, lineAdj, currencies, defaultCurrency);
                }
            }

            var curOpt = currencies.TryGetValue(displayCurrency, out MukayeseCurrencyOption curOptRow)
                ? curOptRow
                : new MukayeseCurrencyOption { Code = displayCurrency, Symbol = displayCurrency, Rate = 1 };

            var exportRequest = new ExportRequest
            {
                Currency = displayCurrency,
                CurrencySymbol = curOpt.Symbol,
                CurrencyExchangeRateNote = BuildCurrencyExchangeRateNote(displayCurrency, currencies),
                TeklifGrupNo = teklifGrupNo,
                DocumentDate = ResolveDocumentDateIso(controls),
                KararSonucu = NullIfEmpty(ControlText(controls, "txtKararSonucu")),
                KikMaddesi = NullIfEmpty(ControlText(controls, "luKikMaddesi")),
                DegerlendirmeBelgeNo = NullIfEmpty(ControlText(controls, "docNo")),
                Items = exportItems,
                Totals = totals,
                MinTotal = totals.Count > 0 ? totals.Min() : 0,
                MaxTotal = totals.Count > 0 ? totals.Max() : 0,
                SelectedTotal = ConvertTryToCurrency(displayCurrency, selectedTotalTry, currencies),
                CapAlinacakSumAtTalep = capAlinacakSumAtTalep,
            };
            ApplyOnayBelgesiFormFields(exportRequest, controls);
            return exportRequest;
        }

        static double GetEffectiveSiparisQty(
            MukayeseBuiltItem item,
            MukayeseBuiltQuote quote,
            MukayeseSelectionState selection,
            bool enableAlinacakMiktarInput)
        {
            if (quote.TeklifMiktari <= 0)
                return 0;
            if (!enableAlinacakMiktarInput)
                return quote.TeklifMiktari;
            if (!selection.IsQuoteSelected(item.ItemId, quote.SupplierId))
                return quote.TeklifMiktari;

            var key = $"{item.ItemId}-{quote.SupplierId}";
            if (selection.SiparisQtyByQuote.TryGetValue(key, out double qty) && qty > 0)
                return Math.Min(qty, quote.TeklifMiktari);
            return quote.TeklifMiktari;
        }

        static double LineTotalAdjusted(
            MukayeseBuiltItem item,
            MukayeseBuiltQuote quote,
            MukayeseSelectionState selection,
            bool enableAlinacakMiktarInput)
        {
            if (!enableAlinacakMiktarInput)
                return quote.Total;
            if (!selection.IsQuoteSelected(item.ItemId, quote.SupplierId))
                return quote.Total;
            return quote.UnitPrice * GetEffectiveSiparisQty(item, quote, selection, enableAlinacakMiktarInput);
        }

        static double LineTotalAdjustedForExport(
            MukayeseBuiltItem item,
            MukayeseBuiltQuote quote,
            MukayeseSelectionState selection,
            bool enableMultiSupplierSelection,
            bool enableAlinacakMiktarInput)
        {
            if (!selection.IsQuoteSelected(item.ItemId, quote.SupplierId)
                && enableMultiSupplierSelection
                && enableAlinacakMiktarInput)
                return 0;
            return LineTotalAdjusted(item, quote, selection, enableAlinacakMiktarInput);
        }

        static string QuoteCurrencyCode(
           MukayeseBuiltQuote quote,
           Dictionary<string, MukayeseCurrencyOption> currencies,
           string defaultCurrency)
        {
            var raw = NormalizeText(quote.Currency)?.ToUpperInvariant();
            if (!string.IsNullOrEmpty(raw))
            {
                if (raw == "TL")
                    raw = "TRY";
                EnsureCurrencyRateAvailable(raw, currencies);
                return raw;
            }

            var dc = NormalizeText(defaultCurrency)?.ToUpperInvariant();
            if (string.IsNullOrEmpty(dc))
                dc = "TRY";
            if (dc == "TL")
                dc = "TRY";
            EnsureCurrencyRateAvailable(dc, currencies);
            return dc;
        }

        static void EnsureCurrencyRateAvailable(
            string currencyCode,
            Dictionary<string, MukayeseCurrencyOption> currencies)
        {
            if (string.Equals(currencyCode, "TRY", StringComparison.OrdinalIgnoreCase))
                return;
            if (!currencies.TryGetValue(currencyCode, out MukayeseCurrencyOption cur) || cur.Rate <= 0)
                throw new InvalidOperationException(
                    $"Teklif satırlarında {currencyCode} para birimi var; döviz kuru kaydı bulunamadı veya eksik.");
        }

        static HashSet<string> CollectRequiredCurrencyCodes(
            IReadOnlyList<MukayeseBuiltItem> items,
            string defaultCurrency,
            string displayCurrency)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var dc = NormalizeText(defaultCurrency)?.ToUpperInvariant();
            if (string.IsNullOrEmpty(dc))
                dc = "TRY";
            if (dc == "TL")
                dc = "TRY";

            foreach (var item in items)
            {
                foreach (var quote in item.Quotes)
                {
                    var raw = NormalizeText(quote.Currency)?.ToUpperInvariant();
                    if (string.IsNullOrEmpty(raw))
                        set.Add(dc);
                    else
                        set.Add(raw == "TL" ? "TRY" : raw);
                }
            }

            var disp = NormalizeText(displayCurrency)?.ToUpperInvariant();
            if (!string.IsNullOrEmpty(disp))
                set.Add(disp == "TL" ? "TRY" : disp);

            return set;
        }

        static void ValidateQuoteCurrenciesHaveRates(
            IReadOnlyList<MukayeseBuiltItem> items,
            Dictionary<string, MukayeseCurrencyOption> currencies,
            string defaultCurrency,
            string displayCurrency)
        {
            var missing = new List<string>();
            foreach (var code in CollectRequiredCurrencyCodes(items, defaultCurrency, displayCurrency))
            {
                if (string.Equals(code, "TRY", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!currencies.TryGetValue(code, out MukayeseCurrencyOption cur) || cur.Rate <= 0)
                    missing.Add(code);
            }

            if (missing.Count == 0)
                return;

            missing.Sort(StringComparer.Ordinal);
            throw new InvalidOperationException(
                $"Teklif satırlarında {string.Join(", ", missing)} para birimi var; döviz kuru kaydı bulunamadı veya eksik.");
        }


        static double QuoteAmountToTry(
            MukayeseBuiltQuote quote,
            double amount,
            Dictionary<string, MukayeseCurrencyOption> currencies,
            string defaultCurrency)
        {
            var code = QuoteCurrencyCode(quote, currencies, defaultCurrency);
            if (code == "TRY")
                return amount;
            return amount / currencies[code].Rate;
        }

        static double ConvertTryToCurrency(
            string targetCurrency,
            double tryAmount,
            Dictionary<string, MukayeseCurrencyOption> currencies)
        {
            if (string.Equals(targetCurrency, "TRY", StringComparison.OrdinalIgnoreCase))
                return tryAmount;
            EnsureCurrencyRateAvailable(targetCurrency, currencies);
            return tryAmount * currencies[targetCurrency].Rate;
        }

        static double ConvertQuoteAmountToCurrency(
            MukayeseBuiltQuote quote,
            string targetCurrency,
            double amount,
            Dictionary<string, MukayeseCurrencyOption> currencies,
            string defaultCurrency)
        {
            var tryAmount = QuoteAmountToTry(quote, amount, currencies, defaultCurrency);
            return ConvertTryToCurrency(targetCurrency, tryAmount, currencies);
        }

        static string? BuildCurrencyExchangeRateNote(
            string displayCurrency,
            Dictionary<string, MukayeseCurrencyOption> currencies)
        {
            if (displayCurrency == "TRY")
                return null;
            if (!currencies.TryGetValue(displayCurrency, out MukayeseCurrencyOption noteCur) || noteCur.Rate <= 0)
                return null;

            var tryPer = (1d / noteCur.Rate).ToString("0.0000", CultureInfo.InvariantCulture);
            var dateLabel = FormatRateAsOfDateLabel(noteCur.RateDate);
            if (!string.IsNullOrEmpty(dateLabel))
                return $"Döviz kuru satış: {displayCurrency} {tryPer} ({dateLabel} tarihli).";
            return $"Döviz kuru satış: {displayCurrency} {tryPer}.";
        }

        static string FormatRateAsOfDateLabel(string? isoDate)
        {
            if (string.IsNullOrWhiteSpace(isoDate))
                return "";
            if (DateTime.TryParse(isoDate, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime rateDt)
                || DateTime.TryParse(isoDate, CultureInfo.GetCultureInfo("tr-TR"), DateTimeStyles.None, out rateDt))
                return rateDt.ToString("dd.MM.yyyy", CultureInfo.GetCultureInfo("tr-TR"));
            return "";
        }

        static string ExportCariKoduForPdf(MukayeseBuiltQuote quote)
        {
            if (!string.IsNullOrWhiteSpace(quote.SupplierCode))
                return quote.SupplierCode.Trim();
            return "";
        }

        static string ExportTeklifTalepNoForPdf(MukayeseBuiltQuote quote)
        {
            if (!string.IsNullOrWhiteSpace(quote.TeklifNo))
                return quote.TeklifNo.Trim();
            return "";
        }

        static string? FormatKdvDisplay(string? vatRate)
        {
            if (string.IsNullOrWhiteSpace(vatRate))
                return null;
            var t = vatRate.Trim().Replace("%", "", StringComparison.Ordinal).Trim();
            if (double.TryParse(t.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out double n))
                return n.ToString("0.##", CultureInfo.InvariantCulture);
            return t;
        }

        static string ResolveDocumentDateIso(dynamic controls)
        {
            var fromControl = ControlText(controls, "docDate");
            if (string.IsNullOrWhiteSpace(fromControl))
                fromControl = ControlText(controls, "dtBelgeTarihi");
            if (DateTime.TryParse(fromControl, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime docDt)
                || DateTime.TryParse(fromControl, CultureInfo.GetCultureInfo("tr-TR"), DateTimeStyles.None, out docDt))
                return docDt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        static string? ParseIsoDateFromExchangeRateRow(ExchangeRatesTodayDTO row)
        {
            var raw = row.ExchangeDate ?? row.CreatedDate;
            if (raw == null)
                return null;
            return raw.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        static List<IEnumerable<dynamic>> TryReadGrid(dynamic controls, string gridName)
        {
            var rows = new List<IEnumerable<dynamic>>();
            try
            {
                var gridData = GridData.FromControl(controls[gridName]);
                var gridRows = gridData?.Rows as IEnumerable<dynamic>;
                if (gridRows == null)
                    return rows;
                foreach (var row in gridRows)
                {
                    if (row?.Cells != null)
                        rows.Add((IEnumerable<dynamic>)row.Cells);
                }
            }
            catch
            {
                // ignore
            }
            return rows;
        }

        static string? GridRowText(IEnumerable<dynamic> cells, string columnName) =>
            GridCellText(cells, columnName);

        static string? GridCellText(object? cells, string columnName)
        {
            try
            {
                foreach (var cell in (IEnumerable<dynamic>)cells!)
                {
                    if (cell == null)
                        continue;
                    var n = Convert.ToString(cell.Name, CultureInfo.InvariantCulture);
                    if (!string.Equals(n, columnName, StringComparison.OrdinalIgnoreCase))
                        continue;
                    var t = cell.Text ?? cell.Value;
                    var s = Convert.ToString(t, CultureInfo.InvariantCulture)?.Trim();
                    return string.IsNullOrEmpty(s) ? null : s;
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }

        static double ParseTrQty(object? raw)
        {
            if (raw == null)
                return 0;
            if (raw is double d && double.IsFinite(d))
                return d;
            if (raw is float f && float.IsFinite(f))
                return f;
            if (raw is int i)
                return i;
            if (raw is long l)
                return l;
            var s = Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim().Replace(",", ".");
            if (string.IsNullOrEmpty(s))
                return 0;
            return double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out double n) ? n : 0;
        }

        static bool TryParseDouble(object? raw, out double value)
        {
            value = 0;
            if (raw == null)
                return false;
            if (raw is double d)
            {
                value = d;
                return true;
            }
            if (raw is float f)
            {
                value = f;
                return true;
            }
            if (raw is int i)
            {
                value = i;
                return true;
            }
            var s = Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim().Replace(",", ".");
            return !string.IsNullOrEmpty(s)
                && double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }

        static bool TryParseInt(object? raw, out int value)
        {
            value = 0;
            if (raw == null)
                return false;
            if (raw is int i)
            {
                value = i;
                return true;
            }
            if (raw is long l)
            {
                value = (int)l;
                return true;
            }
            var s = Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim();
            return !string.IsNullOrEmpty(s)
                && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        static string? NormalizeText(object? raw)
        {
            if (raw == null)
                return null;
            var s = Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim();
            return string.IsNullOrEmpty(s) ? null : s;
        }

        static string? FirstNonEmpty(string? a, string? b) =>
            !string.IsNullOrWhiteSpace(a) ? a.Trim() : string.IsNullOrWhiteSpace(b) ? null : b.Trim();

        static string? NullIfEmpty(string? s) =>
            string.IsNullOrWhiteSpace(s) ? null : s.Trim();

        static string FormatExportTerminDate(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "";
            var t = value.Trim();
            if (DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
                return dto.ToString("o", CultureInfo.InvariantCulture);
            if (MukayeseExportCommon.TryParseExportDateTime(t, out var wall))
                return wall.ToString("o", CultureInfo.InvariantCulture);
            return t;
        }

        static void LogMukayeseExportDiag(Context context, string stage, string message) =>
            LogExtension.Log($"[MukayeseExport] {stage}: {message}", context);

        static void LogMukayeseQuoteDtoTypeInfo(Context context)
        {
            var dto = typeof(MukayeseQuoteDTO);
            LogMukayeseExportDiag(context, "DTO",
                $"RequestTerminDate={dto.GetProperty(nameof(MukayeseQuoteDTO.RequestTerminDate))?.PropertyType.Name}, " +
                $"QuoteTerminDate={dto.GetProperty(nameof(MukayeseQuoteDTO.QuoteTerminDate))?.PropertyType.Name}, " +
                $"KDVOrani={dto.GetProperty(nameof(MukayeseQuoteDTO.KDVOrani))?.PropertyType.Name}, " +
                $"Iskonto={dto.GetProperty(nameof(MukayeseQuoteDTO.Iskonto))?.PropertyType.Name}");
        }

        static void LogQuoteRowsRawDiagnostics(Context context, string teklifGrupNo, IReadOnlyList<MukayeseQuoteDTO> quoteRows)
        {
            LogMukayeseExportDiag(context, "GetData",
                $"teklifGrupNo={teklifGrupNo}, quoteRows.Count={quoteRows.Count}");
            LogMukayeseExportDiag(context, "GetData",
                $"Dolu satir sayilari: RequestTerminDate={quoteRows.Count(r => !string.IsNullOrWhiteSpace(r.RequestTerminDate))}, " +
                $"QuoteTerminDate={quoteRows.Count(r => !string.IsNullOrWhiteSpace(r.QuoteTerminDate))}, " +
                $"KDVOrani={quoteRows.Count(r => r.KDVOrani.HasValue)}, " +
                $"Iskonto={quoteRows.Count(r => r.Iskonto.HasValue)}");

            foreach (var row in quoteRows.Take(5))
            {
                LogMukayeseExportDiag(context, "GetData.Sample",
                    $"ItemCode={row.ItemCode} Supplier={row.SupplierCode} TeklifNo={row.TeklifNo} " +
                    $"RequestTerminDate={FormatDiagDateTime(row.RequestTerminDate)} " +
                    $"QuoteTerminDate={FormatDiagDateTime(row.QuoteTerminDate)} " +
                    $"KDVOrani={FormatDiagNullableDouble(row.KDVOrani)} " +
                    $"Iskonto={FormatDiagNullableDouble(row.Iskonto)}");
            }
        }

        static void LogBuiltItemsDiagnostics(Context context, IReadOnlyList<MukayeseBuiltItem> items)
        {
            LogMukayeseExportDiag(context, "BuildItems", $"itemCount={items.Count}");
            LogMukayeseExportDiag(context, "BuildItems",
                $"Dolu kalem sayilari: RequestTerminDate={items.Count(i => !string.IsNullOrWhiteSpace(i.RequestTerminDate))}, " +
                $"VatRate={items.Count(i => !string.IsNullOrWhiteSpace(i.VatRate))}");

            int quoteTermCount = items.Sum(i => i.Quotes.Count(q => !string.IsNullOrWhiteSpace(q.QuoteTerminDate)));
            int iskCount = items.Sum(i => i.Quotes.Count(q => q.IskontoOrani.HasValue));
            LogMukayeseExportDiag(context, "BuildItems",
                $"Dolu teklif sayilari: QuoteTerminDate={quoteTermCount}, IskontoOrani={iskCount}");

            foreach (var item in items.Take(5))
            {
                LogMukayeseExportDiag(context, "BuildItems.Sample",
                    $"Code={item.Code} RequestTerminDate='{item.RequestTerminDate}' VatRate='{item.VatRate}' " +
                    $"quoteCount={item.Quotes.Count}");
                foreach (var q in item.Quotes.Take(3))
                {
                    LogMukayeseExportDiag(context, "BuildItems.Quote",
                        $"  Supplier={q.SupplierCode} QuoteTerminDate='{q.QuoteTerminDate}' " +
                        $"IskontoOrani={FormatDiagNullableDouble(q.IskontoOrani)}");
                }
            }
        }

        static void LogExportRequestDiagnostics(Context context, ExportRequest request)
        {
            LogMukayeseExportDiag(context, "ExportRequest", $"Items.Count={request.Items.Count}");
            LogMukayeseExportDiag(context, "ExportRequest",
                $"Dolu kalem sayilari: RequestTerminDate={request.Items.Count(i => !string.IsNullOrWhiteSpace(i.RequestTerminDate))}, " +
                $"VatRate={request.Items.Count(i => !string.IsNullOrWhiteSpace(i.VatRate))}");

            int quoteTermCount = request.Items.Sum(i => i.Quotes.Count(q => !string.IsNullOrWhiteSpace(q.QuoteTerminDate)));
            int iskCount = request.Items.Sum(i => i.Quotes.Count(q => q.IskontoOrani.HasValue));
            LogMukayeseExportDiag(context, "ExportRequest",
                $"Dolu teklif sayilari: QuoteTerminDate={quoteTermCount}, IskontoOrani={iskCount}");

            foreach (var item in request.Items.Take(5))
            {
                LogMukayeseExportDiag(context, "ExportRequest.Sample",
                    $"Code={item.Code} RequestTerminDate='{item.RequestTerminDate ?? "(null)"}' " +
                    $"VatRate='{item.VatRate ?? "(null)"}' quoteCount={item.Quotes.Count}");
                foreach (var q in item.Quotes.Take(3))
                {
                    LogMukayeseExportDiag(context, "ExportRequest.Quote",
                        $"  SupplierId={q.SupplierId} QuoteTerminDate='{q.QuoteTerminDate ?? "(null)"}' " +
                        $"IskontoOrani={FormatDiagNullableDouble(q.IskontoOrani)}");
                }
            }
        }

        static string FormatDiagDateTime(string? value) =>
            string.IsNullOrWhiteSpace(value) ? "(null)" : value.Trim();

        static string FormatDiagNullableDouble(double? value) =>
            value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : "(null)";

        static string ControlText(dynamic controls, string name)
        {
            try
            {
                var c = controls[name];
                if (c == null) return "";
                var t = c.Text ?? c.Value;
                return t == null ? "" : Convert.ToString(t, CultureInfo.InvariantCulture)?.Trim() ?? "";
            }
            catch
            {
                return "";
            }
        }

        static string ControlRadioValue(dynamic controls, string name)
        {
            try
            {
                var c = controls[name];
                if (c == null) return "";
                var v = c.Value ?? c.Text;
                return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture)?.Trim() ?? "";
            }
            catch
            {
                return "";
            }
        }

        static double? ControlDouble(dynamic controls, string name)
        {
            try
            {
                var c = controls[name];
                if (c == null) return null;
                var raw = c.Value ?? c.Text;
                if (raw == null) return null;
                if (raw is double d) return d;
                if (raw is float f) return f;
                if (raw is decimal m) return (double)m;
                if (raw is int i) return i;
                if (raw is long l) return l;
                var s = Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim();
                if (string.IsNullOrWhiteSpace(s))
                    return null;
                if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out double inv))
                    return inv;
                if (double.TryParse(s, NumberStyles.Any, CultureInfo.GetCultureInfo("tr-TR"), out double tr))
                    return tr;
                return null;
            }
            catch
            {
                return null;
            }
        }

    }

    public class SiparisRulesDTO
    {
        public bool chckKismiTeklifVermeMiktarDuzenleme { get; set; }
        public bool chckGenelTeklifVermeMiktarDuzenleme { get; set; }
        public bool chcAutoSiparis { get; set; }
    }
}
