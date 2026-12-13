using Bimser.Synergy.Entities.Workflow.EventArguments;
using System;
using Bimser.CSP.Runtime.Common.Extensions;
using System.Text;
using System.Globalization;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;
using Bimser.Synergy.Entities.Workflow.Enums;
using Bimser.Synergy.Entities.Workflow.Interface.Properties;
using BC_SatinAlma_Fatura.DataSources;
using Bimser.CSP.DataSource.Api;
using BC_SatinAlma_Fatura.DTO;
using Bimser.Synergy.Entities.Workflow.Models.Properties;
using Bimser.Synergy.Entities.Shared.Business.Objects;
using Bimser.Synergy.Entities.Studio.Common.Enums;
using Bimser.Synergy.ServiceAPI;
using BC_SatinAlma_Fatura.Services;
using BC_SatinAlma_Fatura.Helpers;
using BC_SatinAlma_Fatura.Models;
using Bimser.Synergy.ServiceAPI.Models.Form;

namespace BC_SatinAlma_Fatura.Flows
{

    public partial class FaturaFlow
    {

        public bool SIGNATURE_REQUIRED_TEST { get; set; }

		public void Function4_Execute(object sender, OnExecuteEventArguments args)
		{
            StopWithError("Hata","Onaycı Tipi Bulunamadı",args.Context);
		}

        public void Function3_Execute(object sender, OnExecuteEventArguments args)
		{
            StopWithError("Hata","Onaycı Bulunamadı",args.Context);
		}

        public void FuncDeletePDF_Execute(object sender, OnExecuteEventArguments args)
        {
            DeleteFiles();
        }

        public void FuncCreatePDFIfNotExist_Execute(object sender, OnExecuteEventArguments args)
        {
            var rdGeneratedFaturaPDF = RelatedDocumentsData.FromControl(Document1.Controls["rdGeneratedFaturaPDF"]);
            int fileCount = rdGeneratedFaturaPDF.Files.Count();
            if (fileCount == 0)
            {
                string dmPath = CreateFileAndAttach();
                varPDFDmPath.Value = dmPath;
            }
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

        public void CompareSiraNo_OnBeforeExecution(object sender, OnBeforeExecutionArguments args)
        {
            //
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
            var rdGeneratedFaturaPDF = RelatedDocumentsData.FromControl(Document1.Controls["rdGeneratedFaturaPDF"]);
            return rdGeneratedFaturaPDF.Files.Count();
        }

        private int DeleteExportFilesIfReturnedBeforeSigner(int fileCount, int mevcutSiraNo, int imzaciSiraNo)
        {
            if (fileCount > 0 && imzaciSiraNo > 0 && mevcutSiraNo < imzaciSiraNo)
            {
                LogExtension.Log(
                    $"Fatura PDF siliniyor. mevcutSiraNo: {mevcutSiraNo}, imzaciSiraNo: {imzaciSiraNo}",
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

        public void FncSetOnayciDetay_Execute(object sender, OnExecuteEventArguments args)
        {

            var OnayciList = DataSourceApi.GetData<SiraOnayDetayDTO, GetFaturaOnaycilarRequest>("GetFaturaOnaycilar", new GetFaturaOnaycilarRequest(), Context);
            LogExtension.Log(OnayciList, args.Context);

            varMaxSiraNo.Value = OnayciList.Count;

            varOnaySiraDetay.Value = JsonConvert.SerializeObject(
                OnayciList,
                Formatting.None // Indented da olabilir
            );

            LogExtension.Log(varOnaySiraDetay.Value, args.Context);
            //Document1.FormInstance.SetControlValue("txtLog", varOnaySiraDetay.Value);

            var sonOnayQuery = DataSourceApi.GetData<SonOnayDTO, getSonOnayciFaturaRequest>("getSonOnayciFatura", new getSonOnayciFaturaRequest(), Context);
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


        static List<ActionConditionDTO> ParseActionConditions(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<ActionConditionDTO>();

            return JsonConvert.DeserializeObject<List<ActionConditionDTO>>(json)
                ?? new List<ActionConditionDTO>();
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

        static FaturaExportRequest BuildFaturaExportRequest(dynamic controls, dynamic serviceApi)
        {
            var docCreateDate = controls["docCreateDate"];
            return new FaturaExportRequest
            {
                FaturaBelgeNo = ControlText(controls, "docFaturaNo"),
                DocumentDate = ResolveDocumentDate(docCreateDate?.Value, docCreateDate?.Text),
                FaturaNo = NullIfEmpty(ControlText(controls, "tboxFaturaNo")),
                FisNo = NullIfEmpty(ControlText(controls, "tboxFisNo")),
                IrsaliyeNo = NullIfEmpty(ControlText(controls, "tboxIrsaliyeNo")),
                FaturaTarihi = ControlDateOnlyRaw(controls, "dtFaturaTarihi"),
                FisTarihi = ControlDateOnlyRaw(controls, "dtFisTarihi"),
                IrsaliyeTarihi = ControlDateOnlyRaw(controls, "dtIrsaliyeTarihi"),
                SiparisNo = NullIfEmpty(ControlText(controls, "tboxSiparisNo")),
                TeklifGrupNo = NullIfEmpty(ControlText(controls, "tboxTeklifGrupNo")),
                TeklifNo = NullIfEmpty(ControlText(controls, "tboxTeklifNo")),
                GenelAciklama = NullIfEmpty(ControlText(controls, "txtEkAciklama")),
                LogoBase64 = FaturaExportCommon.LoadLogoBase64FromImageUrl(
                        ControlText(controls, "tboxImageUrl")),
                Firma = new FaturaFirma
                {
                    Kod = ControlText(controls, "tboxFirmaKodu"),
                    Ad = ControlText(controls, "tboxFirma"),
                    YetkiliAdSoyad = ControlText(controls, "tboxFirmaYetkiliAdSoyad"),
                    YetkiliEmail = ControlText(controls, "tboxFirmaYetkilieMail"),
                },
                Lines = new List<FaturaLineItem>(),
                OdemeTakvimi = new List<FaturaOdemeTakvimiItem>(),
            };
        }


        static List<FaturaLineItem> MapFaturaGridLines(IEnumerable<dynamic> rows)
        {
            var lines = new List<FaturaLineItem>();

            foreach (var row in rows)
            {
                if (row?.Cells == null)
                    continue;

                lines.Add(FaturaExportCommon.MapFaturaLine(row.Cells));
            }

            return lines;
        }

        static List<FaturaOdemeTakvimiItem> MapOdemeTakvimiLines(IEnumerable<dynamic>? rows)
        {
            var list = new List<FaturaOdemeTakvimiItem>();
            if (rows == null)
                return list;

            foreach (var row in rows)
            {
                if (row?.Cells == null)
                    continue;

                list.Add(FaturaExportCommon.MapOdemeTakvimiLine(row.Cells));
            }

            return list;
        }

        static string? ResolveFaturaParaBirimi(List<FaturaLineItem> lines)
        {
            foreach (var line in lines)
            {
                var p = line.ParaBirimi?.Trim();
                if (!string.IsNullOrEmpty(p))
                    return p;
            }

            return null;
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

        static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

        static string? ControlDateOnlyRaw(dynamic controls, string name)
        {
            try
            {
                var c = controls[name];
                if (c == null)
                    return null;

                var raw = c.Value ?? c.Text;
                if (raw == null)
                    return null;

                if (raw is DateTime dt)
                    return dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                if (raw is DateTimeOffset dto)
                    return dto.DateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

                var s = Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim();
                return string.IsNullOrEmpty(s) ? null : s;
            }
            catch
            {
                return null;
            }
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
            var rdGeneratedFaturaPDF = RelatedDocumentsData.FromControl(Document1.Controls["rdGeneratedFaturaPDF"]);
            int fileCount = rdGeneratedFaturaPDF.Files.Count();
            if (fileCount > 0)
            {
                rdGeneratedFaturaPDF.Files.Clear();
                FormData data = new FormData();
                data.ControlValues.Add("rdGeneratedFaturaPDF", JsonConvert.SerializeObject(rdGeneratedFaturaPDF));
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
            var req = BuildFaturaExportRequest(controls, ServiceAPI);

            if (string.IsNullOrWhiteSpace(req.FaturaBelgeNo))
                throw new Exception("Fatura belge numarası (docFaturaNo) boş; PDF üretilemez.");

            var kalemGrid = GridData.FromControl(controls["dgFaturaDetaylari"]);
            var kalemRows = kalemGrid?.Rows;
            if (kalemRows == null || kalemRows.Count == 0)
                throw new Exception("Fatura kalem grid'i (dgFaturaDetaylari) boş; PDF üretilemez.");

            req.Lines = MapFaturaGridLines(kalemRows);
            req.ParaBirimi = ResolveFaturaParaBirimi(req.Lines);

            var odemeGrid = GridData.FromControl(controls["dgOdemeTakvimi"]);
            req.OdemeTakvimi = MapOdemeTakvimiLines(odemeGrid?.Rows);

            var bytes = FaturaPdfBuilder.ToByteArray(req);
            string guid = Guid.NewGuid().ToString("N");
            string fileName = $"{req.FaturaBelgeNo.Trim()}_{guid}.pdf";
            string dmPath = $"Dokümanlar/Satın Alma/Fatura/Fatura Dokümanları/Fatura PDFleri/{fileName}";
            dmPath = dmPath.Normalize(NormalizationForm.FormC);

            var uploadResponse = DMHelper.UploadDocumentWithByteArray(ServiceAPI, dmPath, bytes);
            if (!uploadResponse.Success)
                throw new Exception(uploadResponse.Result);

            DMHelper.AddFiletoRelatedDocument(
                ServiceAPI,
                Document1,
                dmPath,
                "rdGeneratedFaturaPDF",
                _workflowData.Context,
                "pdf");

            return dmPath;
        }

    }

}
