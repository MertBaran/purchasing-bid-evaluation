using Bimser.Synergy.Entities.Workflow.EventArguments;
using System;
using Bimser.CSP.Runtime.Common.Extensions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Linq;
using Bimser.Synergy.Entities.Workflow.Enums;
using Bimser.Synergy.Entities.Workflow.Interface.Properties;
using Bimser.CSP.DataSource.Api;
using Bimser.Synergy.Entities.Workflow.Models.Properties;
using Bimser.Synergy.Entities.Shared.Business.Objects;
using Bimser.Synergy.Entities.Studio.Common.Enums;
using Bimser.Synergy.ServiceAPI;
using BC_Satinalma_Siparis.DTO;
using BC_Satinalma_Siparis.DataSources;
using Bimser.Synergy.ServiceAPI.Models.Form;
using BC_Satinalma_Siparis.Models;
using BC_Satinalma_Siparis.Services;
using BC_Satinalma_Siparis.Helpers;
using System.Text;
using System.Globalization;
using Bimser.CSP.FormControls.Controls;

namespace BC_Satinalma_Siparis.Flows
{
    public partial class SiparisFlow
    {

		public void FncAutoFill_Execute(object sender, OnExecuteEventArguments args)
        {
            var siparisNo = Document1.Controls["docSiparisNo"].Value;
            var teklifGrupNo = Document1.Controls["tboxTeklifGrupNo"].Value;
            var teklifNo = Document1.Controls["tboxTeklifNo"].Value;

            GridData gdSiparisDetaylari = GridData.FromControl(Document1.Controls["dgSiparisDetaylari"]);
            GridData gdMalzemeTalepleri = GridData.FromControl(Document1.Controls["dgMalzemeTalepleri"]);

            foreach (var row in gdSiparisDetaylari.Rows)
            {
                var siparisCells = row.Cells.ToDictionary(c => c.Name, c => c, StringComparer.OrdinalIgnoreCase);
                var formDepoDagit = ServiceAPI.FormManager.Create(_workflowData.General.ProjectName, "DepolaraDagit", 0).GetAwaiter().GetResult();
                var controls = formDepoDagit.Controls;

                controls["tboxSiparisNo"].Value = siparisNo;
                controls["tboxTeklifGrupNo"].Value = teklifGrupNo;
                controls["tboxTeklifNo"].Value = teklifNo;

                controls["tboxMalzemeKodu"].Value = siparisCells["KoduTEXT"].Value?.ToString();
                controls["tboxMalzemeTanim"].Value = siparisCells["MalzemeTanim"].Value?.ToString();
                controls["tboxMalzemeTeknikTanim"].Value = siparisCells["MalzemeTeknikTanim"].Value?.ToString();
                controls["tboxMarka"].Value = siparisCells["Marka"].Value?.ToString();
                controls["tboxModel"].Value = siparisCells["Model"].Value?.ToString();
                controls["tboxGrubu"].Value = siparisCells["AnaGrupText"].Value?.ToString();
                controls["tboxAltGrubu"].Value = siparisCells["AltGrupText"].Value?.ToString();
                controls["dtTerminTarihi"].Value = DateTimeOffset.Parse(siparisCells["TeklifVerilenTeslimTarihi"].Value.ToString());
                controls["nboxSiparisMiktari"].Value = Convert.ToDecimal(siparisCells["SiparisMiktari"].Value.ToString());
                controls["tboxBirim"].Value = siparisCells["BirimText"].Value?.ToString();
                controls["nboxBirimFiyat"].Value = Convert.ToDecimal(siparisCells["TeklifFiyati"].Value.ToString());
                controls["nboxToplamTutar"].Value = Convert.ToDecimal(siparisCells["ToplamTutar"].Value.ToString());
                controls["tboxParaBirimi"].Value = siparisCells["ParaBirimiTEXT"].Value?.ToString();
                controls["nboxKDVorani"].Value = string.IsNullOrWhiteSpace(siparisCells["KDVOrani"].Value?.ToString()) ? 0m : Convert.ToDecimal(siparisCells["KDVOrani"].Value.ToString());
                controls["nboxIskonto"].Value = string.IsNullOrWhiteSpace(siparisCells["Iskonto"].Value?.ToString()) ? 0m : Convert.ToDecimal(siparisCells["Iskonto"].Value.ToString());

                var talepUniqueIds = gdMalzemeTalepleri.Rows
                    .Where(r => r.Cells.Any(c => c.Name == "MalzemeKodu" && Convert.ToString(c.Value) == Convert.ToString(siparisCells["KoduTEXT"].Value)))
                    .Select(r => Convert.ToString(r.Cells.First(c => c.Name == "TalepUniqueId").Value))
                    .Where(x => !string.IsNullOrEmpty(x))
                    .Cast<object>()
                    .ToList();

                var malzemeTalepDepoQueryResult = DataSourceApi.GetData<MalzemeTalepDTO, getMalzemeTalepDepolarRequest>("getMalzemeTalepDepolar", new getMalzemeTalepDepolarRequest{
                    prmTalepUniqueIds = talepUniqueIds,
                    prmMalzemeKodu = siparisCells["KoduTEXT"].Value?.ToString()
                }, Context);

                GridData gdDepolar = GridData.FromControl(controls["dgDepo"]);

                var colRowId = gdDepolar.Columns.Find(c => c.Name == "RowId");
                var colDepoKodu = gdDepolar.Columns.Find(c => c.Name == "DepoKodu");
                var colDepo = gdDepolar.Columns.Find(c => c.Name == "Depo");
                var colMiktar = gdDepolar.Columns.Find(c => c.Name == "Miktar");
                var colBirim = gdDepolar.Columns.Find(c => c.Name == "Birim");

                int rowId = 1;

                var depoGruplari = malzemeTalepDepoQueryResult
                    .GroupBy(x => x.AmbarValue)
                    .Select(g => new
                    {
                        DepoKodu = g.Key,
                        Depo = g.First().AmbarText,
                        Miktar = g.Sum(x => Convert.ToDecimal(x.TalepMiktari.ToString()))
                    })
                    .ToList();

                foreach (var depo in depoGruplari)
                {
                    var dstRow = new GridDataRow { Cells = new List<GridDataRowCell>() };
                    var birim = siparisCells["BirimText"].Value?.ToString();

                    dstRow.Cells.Add(new GridDataRowCell(rowId, "RowId", rowId.ToString(), colRowId));
                    dstRow.Cells.Add(new GridDataRowCell(depo.DepoKodu, "DepoKodu", depo.DepoKodu, colDepoKodu));
                    dstRow.Cells.Add(new GridDataRowCell(depo.DepoKodu, "Depo", depo.Depo, colDepo));
                    dstRow.Cells.Add(new GridDataRowCell(depo.Miktar, "Miktar", depo.Miktar.ToString(), colMiktar));
                    dstRow.Cells.Add(new GridDataRowCell(birim, "Birim", birim, colBirim));

                    gdDepolar.Rows.Add(dstRow);
                    rowId++;
                }

                controls["nboxTotalMiktar"].Value = depoGruplari.Sum(x => x.Miktar);
                controls["nboxFarkliDepoSayisi"].Value = depoGruplari.Count;

                FormData data = new FormData();
                data.ControlValues.Add("dgDepo", JsonConvert.SerializeObject(gdDepolar));
                formDepoDagit.MergeData(data.ControlValues);

                var savedForm = formDepoDagit.Save().Result;
                LogExtension.Log(JsonConvert.SerializeObject(savedForm), _workflowData.Context);

                if (!(savedForm.DocumentId > 0))
                    throw new Exception($"DepolaraDagit formu kaydedilemedi: {JsonConvert.SerializeObject(savedForm)}");

                
                int depoSayisi = gdDepolar.Rows.Count;

                LogExtension.Log($"savedForm.DocumentId: {savedForm.DocumentId}", _workflowData.Context);

                var dagitimMiktari = Convert.ToDecimal(siparisCells["SiparisMiktari"].Value.ToString());

                siparisCells["DepolaraDagitDocumentId"].Value = savedForm.DocumentId;
                siparisCells["DepolaraDagitDocumentId"].Text = savedForm.DocumentId.ToString();

                siparisCells["DepoDagitimDurumu"].Value = "1";
                siparisCells["DepoDagitimDurumu"].Text = "Tümü Dağıtıldı";

                siparisCells["DepoSayisi"].Value = depoSayisi;
                siparisCells["DepoSayisi"].Text = depoSayisi.ToString();

                siparisCells["dagitimMiktari"].Value = depoGruplari.Sum(x => x.Miktar);
                siparisCells["dagitimMiktari"].Text = depoGruplari.Sum(x => x.Miktar).ToString();
            }
            foreach (var row in gdSiparisDetaylari.Rows)
            {
                var cells = row.Cells.ToDictionary(c => c.Name, c => c, StringComparer.OrdinalIgnoreCase);
                LogExtension.Log($"DGID: {cells["DGID"].Value}, DepolaraDagitDocumentId: {cells["DepolaraDagitDocumentId"].Value}", _workflowData.Context);
            }

            FormData data2 = new FormData();
            data2.ControlValues.Add("dgSiparisDetaylari", JsonConvert.SerializeObject(gdSiparisDetaylari));
            Document1.FormInstance.MergeData(data2.ControlValues);
            var savedSiparisDocument = Document1.FormInstance.Save().Result;
            if (!(savedSiparisDocument.DocumentId > 0))
                throw new Exception($"Sipariş formu kaydedilemedi: {JsonConvert.SerializeObject(savedSiparisDocument)}");

        }

		public void CompareSiraNo_OnBeforeExecution(object sender,OnBeforeExecutionArguments args)
		{

		}

		public void Function4_Execute(object sender, OnExecuteEventArguments args)
		{
            StopWithError("Uyarı","Onaycı tipi belirsiz",args.Context);
		}

		public void Function3_Execute(object sender, OnExecuteEventArguments args)
		{
            //StopWithError("Uyarı","Sipariş Onay Akışı tanımlı değil",args.Context);
		}

        public bool SIGNATURE_REQUIRED_TEST { get; set; }

        public void FuncPrepareSiparisEmail_Execute(object sender, OnExecuteEventArguments args)
        {
            string html = VarSiparisHTMLTemplate.Value?.ToString() ?? "";
            html = html
                .Replace("{{VarFirmaYetkiliAdSoyad.Value}}", VarFirmaYetkiliAdSoyad.Value?.ToString() ?? "")
                .Replace("{{VarFirmaAdi.Value}}", VarFirmaAdi.Value?.ToString() ?? "")
                .Replace("{{VarSiparisNo.Value}}", VarSiparisNo.Value?.ToString() ?? "")
                .Replace("{{VarTeslimTarihi.Text}}", VarTeslimTarihi.Text?.ToString() ?? "")
                .Replace("{{VarTeklifNo.Value}}", VarTeklifNo.Value?.ToString() ?? "")
                .Replace("{{VarGenelToplamTutar.Value}}", VarGenelToplamTutar.Value?.ToString() ?? "")
                .Replace("{{VarGenelParaBirimi.Value}}", VarGenelParaBirimi.Value?.ToString() ?? "");

            SendMailFirmaSorumlusu.Message = html;

            string siparisNo = VarSiparisNo.Value?.ToString();
            if(siparisNo == null || siparisNo == ""){
                StopWithError("Hata","Sipariş No bulunamadı!",args.Context);
            }
            string usrfirmaAdi = VarusrFirmaAdi.Value?.ToString();
            string subject = $"{usrfirmaAdi} - Satın Alma Siparişi Hk. ({siparisNo})";

            SendMailFirmaSorumlusu.Subject = subject;

            foreach (var user in NotifySiparisPDFCC.Members.Users)
            {
                var hrUser = GetUserByUserName(user.UserName,_workflowData.Context);
                if (!string.IsNullOrWhiteSpace(hrUser?.EMAIL.ToString()))
                    SendMailFirmaSorumlusu.AddCC(hrUser.EMAIL.ToString());
            }
        }

        public void FuncDeletePDF_Execute(object sender, OnExecuteEventArguments args)
        {
            DeleteFiles();
        }

        public void FuncCreatePDFIfNotExist_Execute(object sender, OnExecuteEventArguments args)
        {
            var rdGeneratedSiparisPDF = RelatedDocumentsData.FromControl(Document1.Controls["rdGeneratedSiparisPDF"]);
            int fileCount = rdGeneratedSiparisPDF.Files.Count();
            if (fileCount == 0)
            {
                string dmPath = CreateFileAndAttach();
                varPDFDmPath.Value = dmPath;
            
            
            long degerlendirmeDocumentId = Convert.ToInt64(varTeklifDegerlendirmeDocumentId.Value.ToString());
            LogExtension.Log(degerlendirmeDocumentId,_workflowData.Context);
            
            FormInstance degerlendirmeForm = ServiceAPI.FormManager.Create("BC_SatinAlma_Teklif","TeklifDegerlendirme",degerlendirmeDocumentId).Result;
            SyncRelatedDocuments(Document1.FormInstance,degerlendirmeForm,"rdGeneratedSiparisPDF", "rdSiparisPdfleri");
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

            rdFilesTarget.Clear();
            
            List<RelatedDocumentCategory> rdCategoriesTarget = ((JArray)rdControl.Categories)?.ToObject<List<RelatedDocumentCategory>>();
            foreach (RelatedDocumentFile file in docs)
            {
                file.Category = rdCategoriesTarget.Find(cat => cat.Name["tr-TR"].Equals("Varsayılan"));
                rdFilesTarget.Add(file);
            }
            targetDocument.Controls[targetRelatedDocumentsName].Value = rdFilesTarget;
            var saveddoc = targetDocument.Save().Result;
            LogExtension.Log(JsonConvert.SerializeObject(saveddoc),_workflowData.Context);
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

        public void FncTetikFaturaProcess_Execute(object sender, OnExecuteEventArguments args)
        {
            var faturaFlow = ServiceAPI.WorkflowManager.Create("BC_SatinAlma_Fatura", "FaturaFlow").Result;
            var formFatura = faturaFlow.Documents["Document1"].FormInstance;
            formFatura.Controls["tboxTeklifGrupNo"].Value = Document1.Controls["tboxTeklifGrupNo"].Value;
            formFatura.Controls["tboxSiparisNo"].Value = Document1.Controls["docSiparisNo"].Value;
            formFatura.Controls["tboxTeklifNo"].Value = Document1.Controls["tboxTeklifNo"].Value;
            formFatura.Controls["tboxSurecDurumu"].Value = "Onay Bekleniyor";
            formFatura.Controls["tboxFirmaKodu"].Value = Document1.Controls["tboxFirmaKodu"].Value;
            formFatura.Controls["tboxFirma"].Value = Document1.Controls["tboxFirma"].Value;
            formFatura.Controls["tboxFirmaYetkiliAdSoyad"].Value = Document1.Controls["tboxFirmaYetkiliAdSoyad"].Value;
            formFatura.Controls["tboxFirmaYetkilieMail"].Value = Document1.Controls["tboxFirmaYetkilieMail"].Value;

            //grid sync
            GridData gdSiparisDetaylari = GridData.FromControl(Document1.Controls["dgSiparisDetaylari"]);
            GridData gdFaturaDetaylari = GridData.FromControl(formFatura.Controls["dgFaturaDetaylari"]);

            var targetCols = gdFaturaDetaylari.Columns;
            int k = targetCols.Count;

            foreach (var srcRow in gdSiparisDetaylari.Rows)
            {
                var srcMap = srcRow.Cells.ToDictionary(x => x.Name, x => x);

                var dstRow = new GridDataRow
                {
                    Cells = new List<GridDataRowCell>(k)
                };

                foreach (var targetCol in targetCols)
                {
                    var colName = targetCol.Name;
                    srcMap.TryGetValue(colName, out var srcCell);

                    dstRow.Cells.Add(new GridDataRowCell(
                        srcCell?.Value,
                        colName,
                        srcCell?.Text,
                        targetCol
                    ));
                }

                gdFaturaDetaylari.Rows.Add(dstRow);
            }

            FormData data = new FormData();
            data.ControlValues.Add("dgFaturaDetaylari", JsonConvert.SerializeObject(gdFaturaDetaylari));

            formFatura.MergeData(data.ControlValues);

            faturaFlow.ParentProcessId = args.ProcessId;
            faturaFlow.Variables["varParentProcessId"] = args.ProcessId;
            faturaFlow.Variables["varParentDocumentId"] = Document1.DocumentId;
            faturaFlow.Events[4].Validate = false;
            faturaFlow.StartingEvent = faturaFlow.Events[4];
            //faturaFlow.SetStarterUserByUserId(_workflowData.FlowStarter.Id);

            var saveResponse = faturaFlow.SaveAndContinue().Result;
            // VarStartedFaturaSubFlowDocumentId.Value = saveResponse.Forms.First(f=> f.DocumentName == "Document1").FormSaveResponse.Result.DocumentId;
            // VarStartedFaturaSubFlowProcessId.Value = saveResponse.ProcessId;

        }

        public void FuncShowSuccesfullMessage_Execute(object sender, OnExecuteEventArguments args)
        {
            LogExtension.ShowMessage("Başarılı", "Fatura Süreci başlatılmış, Sipariş PDF'i başarılı şekilde gönderilmiştir.", MessageType.SUCCESS, args.Context);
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

            int fileCount = GetExportFileCount();
            int imzaciSiraNo = Convert.ToInt32(varImzaciSiraNo.Value);
            int mevcutSiraNo = Convert.ToInt32(varMevcutSiraNo.Value);

            fileCount = DeleteExportFilesIfReturnedBeforeSigner(fileCount, mevcutSiraNo, imzaciSiraNo);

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

        private int GetExportFileCount()
        {
            var rdGeneratedSiparisPDF = RelatedDocumentsData.FromControl(Document1.Controls["rdGeneratedSiparisPDF"]);
            return rdGeneratedSiparisPDF.Files.Count();
        }

        private int DeleteExportFilesIfReturnedBeforeSigner(int fileCount, int mevcutSiraNo, int imzaciSiraNo)
        {
            if (fileCount > 0 && imzaciSiraNo > 0 && mevcutSiraNo < imzaciSiraNo)
            {
                LogExtension.Log(
                    $"Siparis PDF siliniyor. mevcutSiraNo: {mevcutSiraNo}, imzaciSiraNo: {imzaciSiraNo}",
                    _workflowData.Context
                );

                DeleteFiles();

                varPDFDmPath.Value = "";
                varImzaciSiraNo.Value = -1;

                return 0;
            }

            return fileCount;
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
        else if (baseApproverValue > 0)
        {
            LogExtension.Log("approver positive",_workflowData.Context);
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
                actionConditions?.Any(x => x != null && x.DigitalSignatureRequired) == true
                || SIGNATURE_REQUIRED_TEST == true;

            if (!signatureRequired)
                return;

            if (Convert.ToInt32(varImzaciSiraNo.Value) == -1)
                varImzaciSiraNo.Value = varMevcutSiraNo.Value;

            int imzaciSiraNo = Convert.ToInt32(varImzaciSiraNo.Value);
            int mevcutSiraNo = Convert.ToInt32(varMevcutSiraNo.Value);

            LogExtension.Log($"imzaciSiraNo: {imzaciSiraNo} - mevcutSiraNo: {mevcutSiraNo}", _workflowData.Context);
            LogExtension.Log($"fileCount: {fileCount}", _workflowData.Context);

            if (fileCount > 0)
            {
                string pdfDmPath = varPDFDmPath.Value?.ToString();

                if (!string.IsNullOrWhiteSpace(pdfDmPath))
                    PrepareFileAndSignature(pdfDmPath, approverType, actionConditions);

                return;
            }

            if (imzaciSiraNo == mevcutSiraNo)
            {
                if (targetProperty.Documents != null && targetProperty.Documents.Count > 0)
                {
                    targetProperty.Documents[0].AllowEdit = false;
                    targetProperty.Documents[0].IsChanged = true;
                }

                string dmPath = CreateFileAndAttach();
                varPDFDmPath.Value = dmPath;

                LogExtension.Log(dmPath, _workflowData.Context);
                PrepareFileAndSignature(dmPath, approverType, actionConditions);
            }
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
            var OnayciList = DataSourceApi.GetData<SiraOnayDetayDTO, GetSiparisOnaycilarRequest>("GetSiparisOnaycilar", new GetSiparisOnaycilarRequest(), Context);
            LogExtension.Log(OnayciList, args.Context);

            varMaxSiraNo.Value = OnayciList.Count;

            varOnaySiraDetay.Value = JsonConvert.SerializeObject(
                OnayciList,
                Formatting.None // Indented da olabilir
            );

            LogExtension.Log(varOnaySiraDetay.Value, args.Context);
            Document1.FormInstance.SetControlValue("txtLog", varOnaySiraDetay.Value);

            var sonOnayQuery = DataSourceApi.GetData<SonOnayDTO, sonOnayciSecimiRequest>("sonOnayciSecimi", new sonOnayciSecimiRequest(), Context);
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

        public UserDTO GetUserByUserName(string username, Context context)
        {
            var usernameQuery = DataSourceApi.GetData<UserDTO, GetUserByUserNameRequest>("GetUserByUserName", new GetUserByUserNameRequest
            {
                prmUserName = username
            }, context);

            return usernameQuery.FirstOrDefault();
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

        private static void ApplyEventVisibility(IReadOnlyList<IEvent> events, HashSet<int> visibleIds)
        {
            foreach (var evt in events)
            {
                var id = evt.Id;
                evt.Visible = visibleIds.Contains(id);
                evt.IsChanged = true;
            }
        }
        private static void ApplyEventConditions(IReadOnlyList<IEvent> events, Dictionary<int, string> conditionMap)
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

        static SiparisExportRequest BuildSiparisExportRequest(dynamic controls, dynamic serviceApi)
        {
            var docCreateDate = controls["docCreateDate"];
            var req = new SiparisExportRequest
            {
                SiparisNo = ControlText(controls, "docSiparisNo"),
                DocumentDate = ResolveDocumentDate(docCreateDate?.Value, docCreateDate?.Text),
                TeklifNo = ControlText(controls, "tboxTeklifNo"),
                TeklifGrupNo = ControlText(controls, "tboxTeklifGrupNo"),
                TeslimTarihi = ControlText(controls, "dtTeslimTarihi"),
                GenelAciklama = ControlText(controls, "txtEkAciklama"),
                SabitMetin = ResolveSabitMetin(controls),
                LogoBase64 = SiparisExportCommon.LoadLogoBase64FromImageUrl(
                        ControlText(controls, "tboxImageUrl")),
                Firma = new SiparisFirma
                {
                    Kod = ControlText(controls, "tboxFirmaKodu"),
                    Ad = ControlText(controls, "tboxFirma"),
                    Adres = ControlText(controls, "tboxFirmaAdres"),
                    VergiDairesi = ControlText(controls, "tboxVergiDairesi"),
                    VergiNo = ControlText(controls, "tboxVergiTCNo"),
                    YetkiliAdSoyad = ControlText(controls, "tboxFirmaYetkiliAdSoyad"),
                    YetkiliEmail = ControlText(controls, "tboxFirmaYetkilieMail"),
                },
                Lines = new List<SiparisLineItem>(),
            };
            SiparisExportCommon.NormalizeFirmaContact(req.Firma);
            return req;
        }

        static List<SiparisLineItem> MapSiparisGridLines(IEnumerable<dynamic> rows)
        {
            var lines = new List<SiparisLineItem>();

            foreach (var row in rows)
            {
                if (row?.Cells == null)
                    continue;

                lines.Add(SiparisExportCommon.MapGridLine(row.Cells));
            }

            return lines;
        }

        static string BuildFirmaYetkili(dynamic controls)
        {
            var ad = ControlText(controls, "tboxFirmaYetkiliAdSoyad");
            var mail = ControlText(controls, "tboxFirmaYetkilieMail");
            if (string.IsNullOrWhiteSpace(ad))
                return mail;
            if (string.IsNullOrWhiteSpace(mail))
                return ad;
            return ad + " · " + mail;
        }

        static string? ResolveSabitMetin(dynamic controls)
        {
            var fromForm = ControlText(controls, "tboxSiparisSabitMetin");
            if (!string.IsNullOrWhiteSpace(fromForm))
                return fromForm;
            // veya süreç parametresi:
            // return Convert.ToString(_workflowData.Context.Parameters["prmSiparisSabitMetin"], CultureInfo.InvariantCulture);
            return null;
        }

        static string? LoadLogoBase64(dynamic controls, dynamic serviceApi)
        {
            var url = ControlText(controls, "tboxImageUrl");
            if (string.IsNullOrWhiteSpace(url))
                return null;
            try
            {
                return SiparisExportCommon.LoadLogoBase64FromImageUrl(url, serviceApi?.BaseUrl);
            }
            catch
            {
                return null;
            }
        }

        static DateTime? ResolveDocumentDate(object? value, object? text)
        {
            var s = text as string ?? Convert.ToString(text, CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(s))
                s = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(s))
                return null;
            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d))
                return d;
            if (DateTime.TryParse(s, CultureInfo.GetCultureInfo("tr-TR"), DateTimeStyles.None, out d))
                return d;
            return null;
        }

        static string ControlText(dynamic controls, string name)
        {
            try
            {
                var c = controls[name];
                if (c == null)
                    return "";
                var t = c.Text;
                if (t == null)
                    t = c.Value;
                if (t == null)
                    return "";
                if (t is string s)
                    return s.Trim();
                return Convert.ToString(t, CultureInfo.InvariantCulture)?.Trim() ?? "";
            }
            catch
            {
                return "";
            }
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
                        LogExtension.Log("sign req", _workflowData.Context);
                        SIGNATURE_REQUIRED_TEST = true;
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
                        LogExtension.Log(act.ActionId, _workflowData.Context);
                        SIGNATURE_REQUIRED_TEST = true;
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

        public void DeleteFiles()
        {
            var rdGeneratedSiparisPDF = RelatedDocumentsData.FromControl(Document1.Controls["rdGeneratedSiparisPDF"]);
            int fileCount = rdGeneratedSiparisPDF.Files.Count();
            if (fileCount > 0)
            {
                rdGeneratedSiparisPDF.Files.Clear();
                FormData data = new FormData();
                data.ControlValues.Add("rdGeneratedSiparisPDF", JsonConvert.SerializeObject(rdGeneratedSiparisPDF));
                Document1.FormInstance.MergeData(data.ControlValues);
                Document1.SaveDocument().Wait();
                varPDFDmPath.Value = "";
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

        private string CreateFileAndAttach()
        {
            var controls = Document1.Controls; 
            var req = BuildSiparisExportRequest(controls, ServiceAPI);
            req.UsrFirmaAdi = VarusrFirmaAdi?.Value?.ToString();

            if (string.IsNullOrWhiteSpace(req.SiparisNo))
                throw new Exception("Sipariş numarası (docSiparisNo) boş; PDF üretilemez.");

            var gridData = GridData.FromControl(controls["dgSiparisDetaylari"]); 
            var rows = gridData?.Rows;
            if (rows == null || rows.Count == 0)
                throw new Exception("Kalem grid'i boş; PDF üretilemez.");

            req.Lines = MapSiparisGridLines(rows);

            var bytes = SiparisPdfBuilder.ToByteArray(req);
            string guid = Guid.NewGuid().ToString("N");
            Document1.Controls["tboxSiparisExportGuid"].Value = guid;
            string fileName = $"{req.SiparisNo.Trim()}_{guid}.pdf";
            string dmPath = $"Dokümanlar/Satın Alma/Sipariş/Sipariş PDFleri/{fileName}";
            dmPath = dmPath.Normalize(NormalizationForm.FormC);


            var uploadResponse = DMHelper.UploadDocumentWithByteArray(ServiceAPI, dmPath, bytes);
            if (!uploadResponse.Success)
                throw new Exception(uploadResponse.Result);

            DMHelper.AddFiletoRelatedDocument(
                ServiceAPI,
                Document1,
                dmPath,
                "rdGeneratedSiparisPDF",
                _workflowData.Context,
                "pdf");

            return dmPath;
        }

    }
}