using System;
using System.Collections.Generic;
using System.Linq;
using BC_SatinAlma_Teklif.DTO;
using Bimser.CSP.DataSource.Api;
using Bimser.Synergy.Entities.Workflow.Enums;
using Bimser.Synergy.Entities.Workflow.EventArguments;
using Bimser.Synergy.Entities.Workflow.Models.Properties;
using Bimser.Synergy.ServiceAPI.Models.Form;
using Newtonsoft.Json;
using Bimser.Synergy.Entities.Workflow.EventArguments;
using Bimser.CSP.Runtime.Common.Extensions;
using Newtonsoft.Json.Linq;
using Bimser.CSP.Workflow.Api.Steps;
using Bimser.Synergy.Entities.Workflow.Interface.Properties;
using BC_SatinAlma_Teklif.DataSources;
using Bimser.CSP.DataSource.Api;
using BC_SatinAlma_Teklif.DTO;
using Bimser.Synergy.Entities.Workflow.Models.Properties;
using Bimser.Synergy.Entities.Workflow.Runtime.Models.Controller;
using Bimser.Synergy.Entities.Shared.Business.Objects;
using Bimser.CSP.FormControls.Controls;
using Bimser.Synergy.ServiceAPI.Models.Workflow;
using BC_SatinAlma_Teklif.Helpers;
using BC_SatinAlma_Teklif.Models;
using BC_SatinAlma_Teklif.Services;
using BC_SatinAlma_Teklif.Validation;
using System.Globalization;
using System.IO;
using System.Text;

namespace BC_SatinAlma_Teklif.Flows
{
    public partial class TeklifIstemeFlow
    {
        /*
         * Akış tasarımında gerekli nesneler:
         * - DocPdf: Mevcut belge (Existing Document) türünde FlowDocument
         * - varPDFDmPath: string, başlangıç değeri boş
         * - varImzaciSiraNo: long/int, başlangıç değeri -1
         *
         * TeklifIsteme formunda gerekli kontrol:
         * - rdGeneratedTeklifIstemePDF: RelatedDocuments
         */

        public void FuncCreatePDFIfNotExist_Execute(object sender, OnExecuteEventArguments args)
        {
            int fileCount = GetGeneratedTeklifIstemePdfFileCount();
            if (fileCount > 0)
                return;

            string dmPath = CreateBlankTeklifIstemePdfAndAttach();
            varPDFDmPath.Value = dmPath;

            LogExtension.Log(
                $"Teklif isteme PDF'i akış adımında oluşturuldu: {dmPath}",
                args.Context);
        }

        public void FlowState9_OnAfterExecution(object sender, OnAfterExecutionArguments args)
        {
            varTekrarIsteme.Value = false;
        }

        public void Function3_Execute(object sender, OnExecuteEventArguments args)
        {
            StopWithError("Hata", "Hata", args.Context);
        }

        public void Function2_Execute(object sender, OnExecuteEventArguments args)
        {
            StopWithError("Hata", "Onaycı Tipi Bulunamadı", args.Context);
        }

        public void FlowStart2_OnAfterEvent(object sender, OnAfterEventArguments args)
        {
        }

        public void PositionLastApprover_OnAfterEvent(object sender, OnAfterEventArguments args)
        {
            PrmPosition.Events.First(e => e.Id == 5).Form = null;
            PrmPositionGroup.Events.First(e => e.Id == 5).Form = null;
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

            var onayForm = ServiceAPI.FormManager.Create(_workflowData.General.ProjectName, "ModalOnayaGonder", documentId: args.EventFormId).Result;
            varSonOnayciUserId.Value = onayForm.Controls["cboxOnayci"].Value;
            LogExtension.Log(varSonOnayciUserId.Value, args.Context);
        }

        public void CompareManagerExist_OnAfterExecution(object sender, OnAfterExecutionArguments args)
        {
            LogExtension.Log(VarManagerExist.Value, args.Context);
            LogExtension.Log(varOnaySiraDetay.Value, args.Context);
        }

        public void FuncResetTeklifIsteme_Execute(object sender, OnExecuteEventArguments args)
        {
            VarManagerExist.Value = true;
            varSonOnayciUserId.Value = null;
            varMevcutSiraNo.Value = 1;
            varMevcutOnayciTipi.Value = "";
            varSonOnayci.Value = false;
            varMaxSiraNo.Value = null;
            varOnaySiraDetay.Value = null;
            VarLastActionId.Value = null;
            varTekrarIsteme.Value = true;
        }

        public void FncTetikDegerlendirme_Execute(object sender, OnExecuteEventArguments args)
        {
            string teklifGrupNo = varTeklifGrupNo.Value.ToString();
            LogExtension.Log(teklifGrupNo, args.Context);
            var teklifDegerlendirmeFlow = ServiceAPI.WorkflowManager.Create(_workflowData.General.ProjectName, "TeklifDegerlendirmeFlow").Result;

            var formTeklifDegerlendirme = teklifDegerlendirmeFlow.Documents["Document1"].FormInstance;
            formTeklifDegerlendirme.Controls["tboxteklifGrupNo"].Value = teklifGrupNo;
            formTeklifDegerlendirme.Controls["tboxteklifGrupNo"].Text = teklifGrupNo;
            var kikMaddesiValue = JsonConvert.DeserializeObject(JsonConvert.SerializeObject(DocTeklifIsteme.Controls["luKikMaddesi"].Value));
            var kikMaddesiText = DocTeklifIsteme.Controls["luKikMaddesi"].Text;

            formTeklifDegerlendirme.Controls["txtGenelMudurAdi"].Value = DocTeklifIsteme.Controls["txtGenelMudurAdi"].Value;

            formTeklifDegerlendirme.Controls["luKikMaddesi"].Value = kikMaddesiValue;
            formTeklifDegerlendirme.Controls["luKikMaddesi"].Text = kikMaddesiText;

            formTeklifDegerlendirme.Controls["rdlSatinAlmaYontemi"].Value = DocTeklifIsteme.Controls["rdlSatinAlmaYontemi"].Value;

            teklifDegerlendirmeFlow.ParentProcessId = args.ProcessId;
            teklifDegerlendirmeFlow.Variables["varParentProcessId"] = args.ProcessId;
            teklifDegerlendirmeFlow.Variables["varParentDocumentId"] = DocTeklifIsteme.DocumentId;

            teklifDegerlendirmeFlow.Events[4].Validate = false;
            teklifDegerlendirmeFlow.StartingEvent = teklifDegerlendirmeFlow.Events[4];

            var saveResponse = teklifDegerlendirmeFlow.SaveAndContinue().Result;
            //teklifDegerlendirmeFlow.SetStarterUserByUserId(_workflowData.FlowStarter.Id);
        }

        public void FuncTetikMainFlow_Execute(object sender, OnExecuteEventArguments args)
        {

            bool tekrarTeklifIste = Convert.ToBoolean(varTekrarIsteme.Value);

            string teklifGrupNo = Convert.ToString(DocTeklifIsteme.Controls["docUniqueId"].Value);
            var kikMaddesiValue = JsonConvert.DeserializeObject(JsonConvert.SerializeObject(DocTeklifIsteme.Controls["luKikMaddesi"].Value));
            var kikMaddesiText = DocTeklifIsteme.Controls["luKikMaddesi"].Text;
            var teklifYontemi = DocTeklifIsteme.Controls["lsbTeklifYontemi"].Value;
            var teklifGecerlilik = DocTeklifIsteme.Controls["dtTeklifGecerlilikTarihi"].Value;
            var GenelMudurAdi = DocTeklifIsteme.Controls["txtGenelMudurAdi"]?.Value;


            GridData gdMalzemeler = GridData.FromControl(DocTeklifIsteme.Controls["dgSecilenMalzemeler"]);

            GridData gdMailListSource = GridData.FromControl(DocTeklifIsteme.Controls["dgMailList"]);


            GridData gdCari = GridData.FromControl(DocTeklifIsteme.Controls["dgCariSecim"]);

            int startedTeklifMainFlowCount = 0;

            foreach (var cariRow in gdCari.Rows)
            {
                var teklifIstendiValue = cariRow.Cells.Find(c => c.Name == "TeklifIstendi")?.Value;

                bool teklifIstendi = teklifIstendiValue is bool b
                    ? b
                    : bool.TryParse(Convert.ToString(teklifIstendiValue), out var parsed) && parsed;

                if (teklifIstendi && !tekrarTeklifIste)
                    continue;

                var teklifMainProcess = ServiceAPI.WorkflowManager
                    .Create(_workflowData.General.ProjectName, "TeklifMainFlow").Result;

                var formTeklif = teklifMainProcess.Documents["DocTeklif"].FormInstance;

                formTeklif.Controls["tboxTeklifGrupNo"].Value = teklifGrupNo;
                formTeklif.Controls["dtTeklifGecerlilikTarihi"].Value = teklifGecerlilik;
                formTeklif.Controls["lsbTeklifYontemi"].Value = teklifYontemi;
                formTeklif.Controls["txtGenelMudurAdi"].Value = GenelMudurAdi;
                formTeklif.Controls["usrFirmaAdi"].Text = DocTeklifIsteme.Controls["usrFirma"].Text;
                formTeklif.Controls["usrFirmaAdi"].Value = DocTeklifIsteme.Controls["usrFirma"].Value;
                formTeklif.Controls["luKikMaddesi"].Value = kikMaddesiValue;
                formTeklif.Controls["luKikMaddesi"].Text = kikMaddesiText;
                formTeklif.Controls["nboxKikUstLimit"].Value = DocTeklifIsteme.Controls["nboxKikUstLimit"].Value;
                formTeklif.Controls["tboxKikParaBirimi"].Value = DocTeklifIsteme.Controls["tboxKikParaBirimi"].Value;
                formTeklif.Controls["rdlSatinAlmaYontemi"].Value = DocTeklifIsteme.Controls["rdlSatinAlmaYontemi"].Value;
                formTeklif.Controls["nboxToplamTahminiTutar"].Value = DocTeklifIsteme.Controls["nboxToplamTahminiTutar"].Value;
                formTeklif.Controls["tboxParaBirimi"].Value = DocTeklifIsteme.Controls["tboxParaBirimi"].Value;

                formTeklif.Controls["tboxFirmaKodu"].Value = cariRow.Cells.Find(c => c.Name == "tboxCariKodu").Value;
                formTeklif.Controls["tboxFirma"].Value = cariRow.Cells.Find(c => c.Name == "tboxCariTanim").Value;
                formTeklif.Controls["tboxFirmaYetkiliAdSoyad"].Value = cariRow.Cells.Find(c => c.Name == "YetkiliAdSoyad").Value;
                formTeklif.Controls["tboxFirmaYetkilieMail"].Value = cariRow.Cells.Find(c => c.Name == "YetkilieMail").Value;
                formTeklif.Controls["tboxFirmaAdres"].Value = cariRow.Cells.Find(c => c.Name == "txtAdresTarif").Value;
                formTeklif.Controls["tboxFirmaTelefon"].Value = cariRow.Cells.Find(c => c.Name == "maskMobilTelefon").Value;
                formTeklif.Controls["tboxVergiTCNo"].Value = cariRow.Cells.Find(c => c.Name == "VergiVeyaTCNo").Value;
                formTeklif.Controls["tboxVergiDairesi"].Value = cariRow.Cells.Find(c => c.Name == "tboxVergiDairesi").Value;
                formTeklif.Controls["tboxSurecDurumu"].Value = "Teklif Hazırlanma Aşamasında";

                GridData gdTeklifDetaylari = GridData.FromControl(formTeklif.Controls["dgTeklifDetaylari"]);

                var targetCols = gdTeklifDetaylari.Columns;
                int k = targetCols.Count;

                foreach (var srcRow in gdMalzemeler.Rows)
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

                    gdTeklifDetaylari.Rows.Add(dstRow);
                }

                GridData gdMailList = GridData.FromControl(formTeklif.Controls["dgMailList"]);
                gdMailList.Rows.Clear();

                int nextMailToId = 1;
                nextMailToId = AppendMailListRows(
                    gdMailList,
                    gdMailListSource.Rows,
                    nextMailToId);

                var mailListDocumentIdValue = cariRow.Cells.Find(c => c.Name == "MailListDocumentId")?.Value;

                if (long.TryParse(Convert.ToString(mailListDocumentIdValue), out long mailListDocumentId) && mailListDocumentId > 0)
                {
                    var mailListForm = ServiceAPI.FormManager.Create(
                        _workflowData.General.ProjectName,
                        "MailList",
                        mailListDocumentId,
                        view: "default"
                    ).Result;

                    GridData firmaMailList = GridData.FromControl(mailListForm.Controls["dgMailList"]);

                    nextMailToId = AppendMailListRows(
                        gdMailList,
                        firmaMailList.Rows,
                        nextMailToId);
                }


                FormData data = new FormData();
                data.ControlValues.Add("dgTeklifDetaylari", JsonConvert.SerializeObject(gdTeklifDetaylari));
                data.ControlValues.Add("dgMailList", JsonConvert.SerializeObject(gdMailList));

                //Bu kod eğer categoryid'ler uyuşuyor ise çalışmaktadır, farklı bir yöntem daha sağlıklı olabilir
                // RelatedDocumentsData teklifIstemeDocuments = RelatedDocumentsData.FromControl(DocTeklifIsteme.Controls["rdDokumanlar"]);

                // RelatedDocumentsData teklifDocuments = RelatedDocumentsData.FromControl(formTeklif.Controls["rdEkDokumanlar"]);
                // teklifIstemeDocuments.Files.ForEach(file=> {
                //     teklifDocuments.Files.Add(file);
                // });

                // data.ControlValues.Add("rdEkDokumanlar",JsonConvert.SerializeObject(teklifDocuments));

                SyncRelatedDocuments(DocTeklifIsteme.FormInstance, formTeklif, "rdDokumanlar", "rdIcDokumanlar");

                formTeklif.MergeData(data.ControlValues);

                teklifMainProcess.ParentProcessId = args.ProcessId;
                teklifMainProcess.Variables["varParentProcessId"] = args.ProcessId;
                teklifMainProcess.Variables["varParentDocumentId"] = DocTeklifIsteme.DocumentId;
                teklifMainProcess.Events[4].Validate = false;
                teklifMainProcess.StartingEvent = teklifMainProcess.Events[4];
                teklifMainProcess.SetStarterUserByUserId(_workflowData.FlowStarter.Id);

                var saveResponse = teklifMainProcess.SaveAndContinue().Result;

                cariRow.Cells.Find(c => c.Name == "TeklifIstendi").Value = true;
                cariRow.Cells.Find(c => c.Name == "TeklifIstendi").Text = "True";
                LogExtension.Log(cariRow.Cells.Find(c => c.Name == "TeklifIstendi").Value, args.Context);

                startedTeklifMainFlowCount++;

            }

            FormData teklifIstemeData = new FormData();
            teklifIstemeData.ControlValues.Add("dgCariSecim", JsonConvert.SerializeObject(gdCari));
            DocTeklifIsteme.FormInstance.MergeData(teklifIstemeData.ControlValues);
            DocTeklifIsteme.SaveDocument().Wait();

            VarStartedTeklifMainFlowCount.Value = Convert.ToInt32(VarStartedTeklifMainFlowCount.Value) + startedTeklifMainFlowCount;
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

            int fileCount = GetGeneratedTeklifIstemePdfFileCount();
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
                PrepareGroupApprover(
                    current,
                    editable,
                    actionConditions,
                    fileCount);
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

            HandleDigitalSignatureIfRequired(
                "Position",
                PrmPosition,
                actionConditions,
                fileCount);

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
                        StarterDepartment,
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

            HandleDigitalSignatureIfRequired(
                "PositionGroup",
                PrmPositionGroup,
                actionConditions,
                fileCount);
        }

        private HashSet<int> GetVisibleActionIds(List<ActionConditionDTO> actionConditions)
        {
            return actionConditions
                .Where(x => x.ActionId > 0)
                .Select(x => x.ActionId)
                .ToHashSet();
        }

        public void FncSetOnayciDetay_Execute(object sender, OnExecuteEventArguments args)
        {
            var OnayciList = new List<SiraOnayDetayDTO>();
            var sonOnayQuery = new List<SonOnayDTO>();

            OnayciList = DataSourceApi.GetData<SiraOnayDetayDTO, getTeklifIstemeOnaycilarRequest>("getTeklifIstemeOnaycilar", new getTeklifIstemeOnaycilarRequest(), Context);
            sonOnayQuery = DataSourceApi.GetData<SonOnayDTO, getSonOnayciTeklifIstemeRequest>("getSonOnayciTeklifIsteme", new getSonOnayciTeklifIstemeRequest(), Context);

            varMaxSiraNo.Value = OnayciList.Count;

            varOnaySiraDetay.Value = JsonConvert.SerializeObject(
                OnayciList,
                Formatting.None // Indented da olabilir
            );


            varSonOnayci.Value = sonOnayQuery.FirstOrDefault()?.chcSonOnayci;

            var teklifIstemeSatGrup = new List<SATGrupDTO>();

            teklifIstemeSatGrup = DataSourceApi.GetData<SATGrupDTO, getTeklifIstemeSATGrubuRequest>("getTeklifIstemeSATGrubu", new getTeklifIstemeSATGrubuRequest(), Context);
            foreach (var row in teklifIstemeSatGrup)
            {
                PositionGroupSatinAlma.AddConstantPosition(row.POSITIONID);
                PositionGroupSatinAlma1.AddConstantPosition(row.POSITIONID);
                PositionGroupSatinAlma2.AddConstantPosition(row.POSITIONID);
            }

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

        public static long[] ParseCsvLongArray(string? csv)
        {
            if (string.IsNullOrWhiteSpace(csv)) return Array.Empty<long>();

            return csv.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0)
                    .Select(long.Parse)
                    .ToArray();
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


        static List<ActionConditionDTO> ParseActionConditions(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<ActionConditionDTO>();

            return JsonConvert.DeserializeObject<List<ActionConditionDTO>>(json)
                ?? new List<ActionConditionDTO>();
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
                        StarterDepartment,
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

        private int GetGeneratedTeklifIstemePdfFileCount()
        {
            string dmPath = Convert.ToString(varPDFDmPath.Value);
            if (string.IsNullOrWhiteSpace(dmPath))
                return 0;

            var rd = RelatedDocumentsData.FromControl(
                DocTeklifIsteme.Controls["rdGeneratedTeklifIstemePDF"]);

            return rd.Files.Any(file => IsGeneratedTeklifIstemePdf(file, dmPath))
                ? 1
                : 0;
        }

        private static bool IsGeneratedTeklifIstemePdf(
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
                $"Teklif isteme PDF'i siliniyor. mevcutSiraNo: {mevcutSiraNo}, imzaciSiraNo: {imzaciSiraNo}",
                _workflowData.Context);

            DeleteGeneratedTeklifIstemePdf();
            return 0;
        }

        private void HandleDigitalSignatureIfRequired(
            string approverType,
            dynamic targetProperty,
            List<ActionConditionDTO> actionConditions,
            int fileCount)
        {
            bool signatureRequired =
                actionConditions?.Any(x => x != null && x.DigitalSignatureRequired) == true;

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

            string dmPath = CreateBlankTeklifIstemePdfAndAttach();
            varPDFDmPath.Value = dmPath;

            LogExtension.Log(
                $"İmzalanacak boş teklif isteme PDF'i oluşturuldu: {dmPath}",
                _workflowData.Context);

            PrepareFileAndSignature(dmPath, approverType, actionConditions);
        }

        private void PrepareFileAndSignature(
            string dmPath,
            string approverType,
            List<ActionConditionDTO> actionConditions)
        {
            DocPdf.SetExistingDocumentByPathAsync(dmPath).Wait();
            DocPdf.ResetDocument();
            DocPdf.IsChanged = true;

            var documentPDF = new Bimser.Synergy.Entities.Workflow.Models.Properties.Document
            {
                DocumentObjectName = "DocPdf",
                AllowEdit = true,
                ShowEvents = true,
                IsChanged = true,
            };

            if (approverType == "Position")
            {
                if (PrmPosition.Documents.Count == 2)
                    PrmPosition.Documents.RemoveAt(0);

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
                        var evt = PrmPosition.Events.FirstOrDefault(e => e.Id == act.ActionId);
                        if (evt != null)
                        {
                            evt.DigitalSignatureRequired = act.DigitalSignatureRequired;
                            evt.IsChanged = true;
                        }
                    }
                });

                foreach (var doc in PrmPosition.Documents)
                    doc.IsChanged = true;
            }
            else if (approverType == "PositionGroup")
            {
                if (PrmPositionGroup.Documents.Count == 2)
                    PrmPositionGroup.Documents.RemoveAt(0);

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
                        var evt = PrmPositionGroup.Events.FirstOrDefault(e => e.Id == act.ActionId);
                        if (evt != null)
                        {
                            evt.DigitalSignatureRequired = act.DigitalSignatureRequired;
                            evt.IsChanged = true;
                        }
                    }
                });

                foreach (var doc in PrmPositionGroup.Documents)
                    doc.IsChanged = true;
            }
            else
            {
                throw new Exception("Onaycı tipi bulunamadı.");
            }
        }

        private void DeleteGeneratedTeklifIstemePdf()
        {
            string dmPath = Convert.ToString(varPDFDmPath.Value);
            var rd = RelatedDocumentsData.FromControl(
                DocTeklifIsteme.Controls["rdGeneratedTeklifIstemePDF"]);

            var generatedFiles = rd.Files
                .Where(file => IsGeneratedTeklifIstemePdf(file, dmPath))
                .ToList();

            foreach (var file in generatedFiles)
                rd.Files.Remove(file);

            FormData data = new FormData();
            data.ControlValues.Add(
                "rdGeneratedTeklifIstemePDF",
                JsonConvert.SerializeObject(rd));
            DocTeklifIsteme.FormInstance.MergeData(data.ControlValues);
            DocTeklifIsteme.SaveDocument().Wait();

            if (PrmPosition.Documents.Count == 2)
                PrmPosition.Documents.RemoveAt(0);
            foreach (var doc in PrmPosition.Documents)
                doc.IsChanged = true;

            if (PrmPositionGroup.Documents.Count == 2)
                PrmPositionGroup.Documents.RemoveAt(0);
            foreach (var doc in PrmPositionGroup.Documents)
                doc.IsChanged = true;

            if (!string.IsNullOrWhiteSpace(dmPath))
                DMHelper.DeleteDocumentByPath(ServiceAPI, dmPath, "Teklif isteme PDF'i revizyon nedeniyle yenilenecek.");

            varPDFDmPath.Value = "";
            varImzaciSiraNo.Value = -1;
        }

        private string CreateBlankTeklifIstemePdfAndAttach()
        {
            var controls = DocTeklifIsteme.Controls;
            var request = BuildBlankTeklifIstemeExportRequest(controls);
            var gridData = GridData.FromControl(controls["dgSecilenMalzemeler"]);

            if (gridData?.Rows == null || gridData.Rows.Count == 0)
                throw new Exception("Seçilen malzemeler grid'i boş; teklif isteme PDF'i üretilemez.");

            request.Lines = MapBlankTeklifIstemeLines(gridData.Rows);

            if (!TeklifVermeExportRequestValidator.TryValidate(request, out var error))
                throw new Exception(error);

            byte[] bytes = TeklifVermePdfBuilder.ToByteArray(request);
            string guid = Guid.NewGuid().ToString("N");
            string fileName = ExportAttachmentNames.BuildTeklifIsteme(request, guid);
            string dmPath =
                $"Dokümanlar/Satın Alma/Teklif/teklif İsteme/Pdf Çıktıları/{fileName}"
                .Normalize(NormalizationForm.FormC);

            var upload = DMHelper.UploadDocumentWithByteArray(
                ServiceAPI,
                dmPath,
                bytes,
                "application/pdf");
            if (!upload.Success)
                throw new Exception(upload.Result);

            DMHelper.AddFiletoRelatedDocument(
                ServiceAPI,
                DocTeklifIsteme,
                dmPath,
                "rdGeneratedTeklifIstemePDF",
                _workflowData.Context,
                "pdf");

            return dmPath;
        }

        private static TeklifVermeExportRequest BuildBlankTeklifIstemeExportRequest(
            dynamic controls)
        {
            string belgeNo = ControlText(controls, "docUniqueId");

            return new TeklifVermeExportRequest
            {
                BelgeNo = belgeNo,
                BelgeTarihi = ControlText(controls, "docCreatedAt"),
                TeklifNo = null,
                TeklifGrupNo = belgeNo,
                TeklifGecerlilikTarihi = null,
                SatinAlmaYontemi = ControlText(controls, "rdlSatinAlmaYontemi"),
                KikBend = null,
                IsBlankTeklifIstemeForm = true,
                LogoBase64 = TeklifVermeExportCommon.LoadLogoBase64FromImageUrl(
                    ControlText(controls, "tboxImageUrl")),
                DipToplamParaBirimi = "TRY",
                UsrFirmaAdi = ControlText(controls, "usrFirma"),
                GenelMudurAdi = ControlText(controls, "txtGenelMudurAdi"),
                FirmaAdi = null,
                FirmaKodu = null,
                FirmaAdres = null,
                FirmaTelefon = null,
                VergiDairesi = null,
                VergiTcNo = null,
                FirmaYetkilisi = null,
                TeklifiSunanAdSoyad = null,
                TeklifiSunanUnvan = null,
                TeklifVerenAdSoyadUnvan = null,
                DipToplamTutar = null,
                FirmaAdina = false,
                ShowSeparateTeklifiSunan = false,
                AllowEditOfferedQty = false,
                ExchangeRates = new List<TeklifVermeExchangeRate>(),
                Lines = new List<TeklifVermeLineItem>(),
            };
        }

        private static List<TeklifVermeLineItem> MapBlankTeklifIstemeLines(
            IEnumerable<dynamic> rows)
        {
            var lines = new List<TeklifVermeLineItem>();

            foreach (var row in rows)
            {
                if (row?.Cells == null)
                    continue;

                var cells = row.Cells;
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
                    TalepMiktari =
                        TeklifVermeExportCommon.GridCellDouble(cells, "TalepMiktari"),
                    TeklifVerilenMiktar = null,
                    Birim = TeklifVermeExportCommon.GridCellText(cells, "BirimText"),
                    ParaBirimi = null,
                    KdvOrani = null,
                    IskontoYuzde = null,
                    IstenenTeslimTarihi =
                        TeklifVermeExportCommon.GridCellDateTimeText(
                            cells,
                            "dtIstenenTeslimTarihi"),
                    Aciklama =
                        TeklifVermeExportCommon.GridCellText(cells, "TeklifAciklama"),
                    TahminiFiyat = null,
                    TeklifVerilenBirimFiyat = null,
                    TeslimTarihi = null,
                    TeklifAciklama = null,
                });
            }

            return lines;
        }

        private static int AppendMailListRows(
            GridData targetMailList,
            IEnumerable<GridDataRow> sourceRows,
            int nextMailToId)
        {
            var targetCols = targetMailList.Columns;

            foreach (var srcRow in sourceRows)
            {
                var srcMap = srcRow.Cells.ToDictionary(x => x.Name, x => x);

                var dstRow = new GridDataRow
                {
                    Cells = new List<GridDataRowCell>(targetCols.Count),
                };

                foreach (var targetCol in targetCols)
                {
                    var colName = targetCol.Name;

                    if (string.Equals(colName, "MailToId", StringComparison.OrdinalIgnoreCase))
                    {
                        dstRow.Cells.Add(new GridDataRowCell(
                            nextMailToId,
                            colName,
                            nextMailToId.ToString(CultureInfo.InvariantCulture),
                            targetCol));
                        continue;
                    }

                    srcMap.TryGetValue(colName, out var srcCell);

                    dstRow.Cells.Add(new GridDataRowCell(
                        srcCell?.Value,
                        colName,
                        srcCell?.Text,
                        targetCol));
                }

                targetMailList.Rows.Add(dstRow);
                nextMailToId++;
            }

            return nextMailToId;
        }

        private static string ControlText(dynamic controls, string name)
        {
            try
            {
                var control = controls[name];
                string text =
                    Convert.ToString(control?.Text, CultureInfo.InvariantCulture)?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(text))
                    return text;

                return Convert.ToString(
                    control?.Value,
                    CultureInfo.InvariantCulture)?.Trim() ?? "";
            }
            catch
            {
                return "";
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
    }
}