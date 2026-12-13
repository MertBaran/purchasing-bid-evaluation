using Bimser.Synergy.Entities.Workflow.EventArguments;
using System;
using Bimser.CSP.Runtime.Common.Extensions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text;
using Bimser.Synergy.Entities.Workflow.Enums;
using Bimser.Synergy.Entities.Workflow.Interface.Properties;
using Bimser.CSP.DataSource.Api;
using Bimser.Synergy.Entities.Workflow.Models.Properties;
using Bimser.Synergy.Entities.Shared.Business.Objects;
using Bimser.Synergy.Entities.Studio.Common.Enums;
using Bimser.Synergy.ServiceAPI;
using BC_SatinAlma_TeslimTesellum.DTO;
using BC_SatinAlma_TeslimTesellum.DataSources;
using Bimser.Synergy.ServiceAPI.Models.Form;
using BC_SatinAlma_TeslimTesellum.Models;
using BC_SatinAlma_TeslimTesellum.Services;
using BC_SatinAlma_TeslimTesellum.Helpers;

namespace BC_SatinAlma_TeslimTesellum.Flows
{
    public partial class TeslimFlow
    {

        //public bool SIGNATURE_REQUIRED_TEST { get; set; }

        public void Function2_Execute(object sender, OnExecuteEventArguments args)
        {
            StopWithError("Uyarı", "Onaycı Tipi bulunamadı", args.Context);
        }

        public void FuncDeletePDF_Execute(object sender, OnExecuteEventArguments args)
        {
            DeleteFiles();
        }

        public void FuncCreatePDFIfNotExist_Execute(object sender, OnExecuteEventArguments args)
        {
            var rdGeneratedTeslimPDF = RelatedDocumentsData.FromControl(Document1.Controls["rdGeneratedTeslimPDF"]);
            int fileCount = rdGeneratedTeslimPDF.Files.Count();
            if (fileCount == 0)
            {
                string dmPath = CreateFileAndAttach();
                varPDFDmPath.Value = dmPath;
            }
        }

        public void FuncTetikMalzemeHareketi_Execute(object sender, OnExecuteEventArguments args)
        {
            var malzemeHareketiFlow = ServiceAPI.WorkflowManager.Create("BC_MalzemeYonetimi", "Flow1").Result;
            var formHareket = malzemeHareketiFlow.Documents["Document1"].FormInstance;
            formHareket.Controls["rlHareketTuru"].Value = "Giriş";
            formHareket.Controls["cb_HareketTanimi"].Value = 2; //Satinalma Girişi

            var depoKodu = Document1.Controls["tboxDepoKodu"].Value?.ToString();

            var val = formHareket.Controls["lu_GirisDeposu"].Value;
            LogExtension.Log(val?.GetType().FullName, args.Context);
            formHareket.Controls["lu_GirisDeposu"].Value = JArray.FromObject(
                new[] { depoKodu }
            );

            GridData gdMalzemeTeslim = GridData.FromControl(Document1.Controls["dgMalzemeTeslim"]);
            GridData gdMalzemeler = GridData.FromControl(formHareket.Controls["dgMalzemeler"]);

            //kaynak cols MalzemeKodu,MalzemeTanim,MalzemeTeknikTanim,Marka,Model,TeslimMiktari   Birim ??
            //hedef cols MalzemeKodu,MalzemeTanim,MalzemeTeknikTanim,Marka,Model,Miktar

            var allowedMap = new Dictionary<string, string>
        {
            { "MalzemeKodu", "MalzemeKodu" },
            { "MalzemeTanim", "MalzemeTanim" },
            { "MalzemeTeknikTanim", "MalzemeTeknikTanim" },
            { "Marka", "Marka" },
            { "Model", "Model" },
            { "Miktar", "TeslimMiktari" }
        };

            foreach (var srcRow in gdMalzemeTeslim.Rows)
            {
                var srcMap = srcRow.Cells.ToDictionary(c => c.Name, c => c);


                if (!srcMap.TryGetValue("TeslimMiktari", out var teslimCell))
                    continue;

                if (!decimal.TryParse(teslimCell.Value?.ToString(), out decimal teslimMiktari))
                    continue;

                if (teslimMiktari <= 0)
                    continue;

                var dstRow = new GridDataRow
                {
                    Cells = new List<GridDataRowCell>()
                };

                foreach (var targetCol in gdMalzemeler.Columns)
                {
                    if (!allowedMap.ContainsKey(targetCol.Name))
                        continue;

                    string sourceName = allowedMap[targetCol.Name];

                    if (!srcMap.ContainsKey(sourceName))
                        continue;

                    var srcCell = srcMap[sourceName];

                    object value;
                    string text;

                    if (targetCol.Name == "Miktar")
                    {
                        decimal miktar = 0;

                        if (srcCell.Value != null)
                        {
                            miktar = Convert.ToDecimal(srcCell.Value);
                        }

                        value = Convert.ToInt64(miktar);
                        text = value.ToString();
                    }
                    else
                    {
                        value = srcCell.Value;
                        text = srcCell.Text ?? value?.ToString() ?? "";
                    }

                    dstRow.Cells.Add(new GridDataRowCell(
                        value,
                        targetCol.Name,
                        text,
                        targetCol
                    ));
                }

                gdMalzemeler.Rows.Add(dstRow);
            }

            FormData data = new FormData();
            data.ControlValues.Add("dgMalzemeler", JsonConvert.SerializeObject(gdMalzemeler));

            formHareket.MergeData(data.ControlValues);

            malzemeHareketiFlow.ParentProcessId = args.ProcessId;
            malzemeHareketiFlow.Events[4].Validate = false;
            malzemeHareketiFlow.StartingEvent = malzemeHareketiFlow.Events[4];


            malzemeHareketiFlow.SetStarterUserByUserId(args.Context.UserId);

            var saveResponse = malzemeHareketiFlow.SaveAndContinue().Result;
            LogExtension.ShowMessage("Başarılı", "Malzeme Girişi Başarılı", MessageType.SUCCESS, args.Context);
            Document1.Controls["chcMalzemeGirisiYapildi"].Value = true;
            Document1.SaveDocument();
        }

        // 	public void FuncShowSuccesfullMessage_Execute(object sender, OnExecuteEventArguments args)
        // 	{

        // 	}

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

        private int GetExportFileCount()
        {
            var rdGeneratedTeslimPDF = RelatedDocumentsData.FromControl(Document1.Controls["rdGeneratedTeslimPDF"]);
            return rdGeneratedTeslimPDF.Files.Count();
        }

        private int DeleteExportFilesIfReturnedBeforeSigner(int fileCount, int mevcutSiraNo, int imzaciSiraNo)
        {
            if (fileCount > 0 && imzaciSiraNo > 0 && mevcutSiraNo < imzaciSiraNo)
            {
                LogExtension.Log(
                    $"Teslim PDF siliniyor. mevcutSiraNo: {mevcutSiraNo}, imzaciSiraNo: {imzaciSiraNo}",
                    _workflowData.Context
                );

                DeleteFiles();

                varPDFDmPath.Value = "";
                varImzaciSiraNo.Value = -1;

                return 0;
            }

            return fileCount;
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
            PositionLastApprover.Caption["tr-TR"] = onayForm.Controls["cboxOnayci"].Text.ToString();
            PositionLastApprover.Caption["en-US"] = onayForm.Controls["cboxOnayci"].Text.ToString();
        }

        public void FncSetOnayciDetay_Execute(object sender, OnExecuteEventArguments args)
        {
            var OnayciList = DataSourceApi.GetData<SiraOnayDetayDTO, GetTeslimTesellumOnaycilarRequest>("GetTeslimTesellumOnaycilar", new GetTeslimTesellumOnaycilarRequest(), Context);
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
                    PrmPosition.Documents.RemoveAt(0);

                PrmPosition.Documents.Insert(0, documentPDF);
                PrmPosition.Documents.Find(d => d.DocumentObjectName == "DocPdf").PanelSize = PanelSize.Large;
                PrmPosition.Documents.Find(d => d.DocumentObjectName == "DocPdf").ShowEvents = true;
                PrmPosition.Documents.Find(d => d.DocumentObjectName == "DocPdf").SignatureOption = 2;
                PrmPosition.Documents.Find(d => d.DocumentObjectName == "DocPdf").SignatureFormat = 0;
                PrmPosition.Documents.Find(d => d.DocumentObjectName == "DocPdf").UseTimeStamp = false;
                PrmPosition.Documents.Find(d => d.DocumentObjectName == "DocPdf").CAdESSignatureType = 0;

                //SIGNATURE_REQUIRED_TEST = false;
                actionConditions.ForEach(act =>
                {
                    if (act.DigitalSignatureRequired)
                    {
                        LogExtension.Log("sign req", _workflowData.Context);
                        PrmPosition.Events.FirstOrDefault(e => e.Id == act.ActionId).DigitalSignatureRequired = act.DigitalSignatureRequired;
                        //SIGNATURE_REQUIRED_TEST = true;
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

                //SIGNATURE_REQUIRED_TEST = false;
                actionConditions.ForEach(act =>
                {
                    if (act.DigitalSignatureRequired)
                    {
                        PrmPositionGroup.Events.FirstOrDefault(e => e.Id == act.ActionId).DigitalSignatureRequired = act.DigitalSignatureRequired;
                        LogExtension.Log(act.ActionId, _workflowData.Context);
                        //SIGNATURE_REQUIRED_TEST = true;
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
            var rdGeneratedTeslimPDF = RelatedDocumentsData.FromControl(Document1.Controls["rdGeneratedTeslimPDF"]);
            int fileCount = rdGeneratedTeslimPDF.Files.Count();
            if (fileCount > 0)
            {
                rdGeneratedTeslimPDF.Files.Clear();
                FormData data = new FormData();
                data.ControlValues.Add("rdGeneratedTeslimPDF", JsonConvert.SerializeObject(rdGeneratedTeslimPDF));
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

        /// <summary>
        /// İmza adımında mal kabul PDF üretimi.
        /// Form: rdGeneratedTeslimPDF, DocPdf, varPDFDmPath. Miktar = KaliteliMiktar toplamı.
        /// </summary>
        private string CreateFileAndAttach()
        {
            Document1.SaveDocument().Wait();
            var controls = Document1.Controls;
            var req = BuildTeslimExportRequest(controls);

            if (string.IsNullOrWhiteSpace(req.BelgeNo))
                throw new Exception("Teslim belge numarası (docNo) boş; PDF üretilemez.");

            var gridData = GridData.FromControl(controls["dgMalzemeTeslim"]);
            var rows = gridData?.Rows;
            if (rows == null || rows.Count == 0)
                throw new Exception("Malzeme grid'i (dgMalzemeTeslim) boş; PDF üretilemez.");

            ApplyDepoFieldsForPdf(req, controls);
            req.Lines = MapTeslimGridLines(rows);

            var bytes = TeslimPdfBuilder.ToByteArray(req);
            string guid = Guid.NewGuid().ToString("N");
            string fileName = $"{req.BelgeNo.Trim()}_{guid}.pdf";
            string dmPath = $"Dokümanlar/Satın Alma/Teslim Tesellüm/Pdf Çıktıları/{fileName}";
            dmPath = dmPath.Normalize(NormalizationForm.FormC);

            var uploadResponse = DMHelper.UploadDocumentWithByteArray(ServiceAPI, dmPath, bytes);
            if (!uploadResponse.Success)
                throw new Exception(uploadResponse.Result);

            DMHelper.AddFiletoRelatedDocument(
                ServiceAPI,
                Document1,
                dmPath,
                "rdGeneratedTeslimPDF",
                _workflowData.Context,
                "pdf");

            return dmPath;
        }

        static void ApplyDepoFieldsForPdf(TeslimExportRequest req, dynamic controls)
        {
            var depoKodu = FirstNonEmpty(
                ControlText(controls, "tboxDepoKodu"),
                ReadControlValueOrText(controls, "tboxDepoKodu"));
            if (!string.IsNullOrWhiteSpace(depoKodu))
                req.DepoKodu = depoKodu;

            var depoAdi = FirstNonEmpty(
                ControlText(controls, "tboxDepoAdi"),
                ReadControlValueOrText(controls, "tboxDepoAdi"));
            if (!string.IsNullOrWhiteSpace(depoAdi))
                req.DepoAdi = depoAdi;
        }

        static string FirstNonEmpty(params string[] values)
        {
            foreach (var v in values)
            {
                if (!string.IsNullOrWhiteSpace(v))
                    return v.Trim();
            }
            return "";
        }

        static string ReadControlValueOrText(dynamic controls, string name)
        {
            try
            {
                var c = controls[name];
                if (c == null) return "";

                object val = null;
                object text = null;
                try { val = c.Value; } catch { /* ignore */ }
                try { text = c.Text; } catch { /* ignore */ }

                return FirstNonEmpty(AsControlString(val), AsControlString(text));
            }
            catch
            {
                return "";
            }
        }

        static string AsControlString(object o)
        {
            if (o == null) return "";
            if (o is string s) return s.Trim();
            return Convert.ToString(o, CultureInfo.InvariantCulture)?.Trim() ?? "";
        }

        static TeslimExportRequest BuildTeslimExportRequest(dynamic controls)
        {
            return new TeslimExportRequest
            {
                BelgeNo = ControlText(controls, "docNo"),
                DocumentDate = DateTime.Today,
                TeslimTarihi = ControlText(controls, "dtTeslimTarihi"),
                SiparisNo = ControlText(controls, "tboxSiparisNo"),
                TeklifGrupNo = ControlText(controls, "tboxTeklifGrupNo"),
                TeklifNo = ControlText(controls, "tboxTeklifNo"),
                FaturaNo = ControlText(controls, "tboxFaturaNo"),
                FisNo = ControlText(controls, "tboxFisNo"),
                IrsaliyeNo = ControlText(controls, "tboxIrsaliyeNo"),
                FaturaTarihi = ControlText(controls, "dtFaturaTarihi"),
                FisTarihi = ControlText(controls, "dtFisTarihi"),
                IrsaliyeTarihi = ControlText(controls, "dtIrsaliyeTarihi"),
                DepoKodu = ControlText(controls, "tboxDepoKodu"),
                DepoAdi = ControlText(controls, "tboxDepoAdi"),
                DepoSorumlusu = ControlText(controls, "tboxDepoSorumlusu"),
                FirmaKodu = ControlText(controls, "tboxFirmaKodu"),
                FirmaAdi = ControlText(controls, "tboxTeslimEdenFirmaAdi"),
                GenelAciklama = ControlText(controls, "txtAciklama"),
                LogoBase64 = TeslimExportCommon.LoadDefaultLogoBase64(),
                Lines = new List<TeslimLineItem>(),
            };
        }

        static List<TeslimLineItem> MapTeslimGridLines(IEnumerable<dynamic> rows)
        {
            var lines = new List<TeslimLineItem>();
            foreach (var row in rows)
            {
                if (row?.Cells == null)
                    continue;
                lines.Add(TeslimExportCommon.MapGridLine(row.Cells));
            }
            return lines;
        }

        static string ControlText(dynamic controls, string name)
        {
            try
            {
                var c = controls[name];
                if (c == null)
                    return "";

                object val = null;
                object text = null;
                try { val = c.Value; } catch { /* ignore */ }
                try { text = c.Text; } catch { /* ignore */ }

                // DateTimePicker: Text çoğu zaman saatsiz; Value'dan saatli ISO alınır.
                if (val is DateTimeOffset dto)
                    return dto.ToString("o", CultureInfo.InvariantCulture);
                if (val is DateTime dt)
                    return dt.ToString("o", CultureInfo.InvariantCulture);

                // Value önce (firma/depo kodları Value'da; Text boş string olabiliyor)
                var fromVal = FlattenControlValue(val);
                if (!string.IsNullOrWhiteSpace(fromVal))
                    return fromVal;

                return FlattenControlValue(text);
            }
            catch
            {
                return "";
            }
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

    }
}