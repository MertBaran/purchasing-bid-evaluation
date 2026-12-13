// @ts-ignore
import {
  MukayeseTablosu,
  type MukayeseTablosuFeatureFlags,
  type MukayeseTablosuSelectionState,
  type CurrencyOption,
  Item,
  findQuoteBySupplierId,
  validateQuoteCurrenciesHaveRates,
  currencyOptionsToRecord,
} from "/Components/MukayeseTablosu";

/** MukayeseTablosu: alınacak / çoklu firma / talep tavanı — buradan yönetilir. */
const mukayeseTablosuFlags: MukayeseTablosuFeatureFlags = {
  enableAlinacakMiktarInput: true,
  enableMultiSupplierSelection: true,
  capAlinacakSumAtTalep: false,
  readOnly: false,
  autoSelectMinPriceQuotes: false,
};

/** API’den virgüllü gelen miktarı tabloya vermeden sayıya çevirir */
function parseTrQty(raw: unknown): number {
  if (typeof raw === "number" && Number.isFinite(raw)) return raw;
  const s = String(raw ?? "")
    .trim()
    .replace(",", ".");
  const n = parseFloat(s);
  return Number.isNaN(n) ? 0 : n;
}

function coalesceBool(
  p: Record<string, unknown>,
  keys: string[],
  fallback: boolean,
): boolean {
  for (const k of keys) {
    const v = p[k];
    if (typeof v === "boolean") return v;
  }
  return fallback;
}

/** Satır dizisinden `CurrencyOption[]` — `rate` = yabancı/TRY çarpanı (`MukayeseTablosu` / app.ts ile aynı) */
function rowsToCurrencyOptions(rows: unknown[]): CurrencyOption[] {
  const options: CurrencyOption[] = [];
  for (const row of rows) {
    if (!row || typeof row !== "object") continue;
    const r = row as Record<string, unknown>;
    const code = String(
      r.code ?? r.Code ?? r.currency ?? r.Currency ?? "",
    ).trim();
    if (!code) continue;
    const rateRaw = r.rate ?? r.Rate;
    const rate = Number(rateRaw);
    const rd =
      r.rateDate ?? r.RateDate ?? r.asOfDate ?? r.AsOfDate ?? r.As_of_date;
    const sym = String(r.symbol ?? r.Symbol ?? "").trim();
    const opt: CurrencyOption = {
      code,
      symbol: sym,
      rate: Number.isFinite(rate) && rate > 0 ? rate : 1,
    };
    if (rd != null) {
      const ds = String(rd).trim();
      if (ds) opt.rateDate = ds;
    }
    options.push(opt);
  }
  return options;
}

/** GetMukayeseParameters: başlangıç para birimi — `defaultCurrency` / `DefaultCurrency` */
function parseDefaultCurrencyFromParameters(raw: unknown): string | undefined {
  if (raw == null || typeof raw !== "object" || Array.isArray(raw)) {
    return undefined;
  }
  const p = raw as Record<string, unknown>;
  const dc = p.defaultCurrency ?? p.DefaultCurrency;
  return typeof dc === "string" && dc.trim() ? dc.trim() : undefined;
}

/** GetMukayeseParameters — isteğe bağlı `currencies` (genelde kur listesi `GetExchangeRates`) */
function parseCurrencyOptionsFromMukayeseParameters(
  raw: unknown,
): { options: CurrencyOption[] } | undefined {
  if (raw == null || typeof raw !== "object" || Array.isArray(raw)) {
    return undefined;
  }
  const p = raw as Record<string, unknown>;
  const arr =
    p.currencies ?? p.Currencies ?? p.currencyRates ?? p.CurrencyRates;
  if (!Array.isArray(arr) || arr.length === 0) return undefined;
  const options = rowsToCurrencyOptions(arr);
  if (options.length === 0) return undefined;
  return { options };
}

/**
 * Ayrı kur endpoint’i (örn. `GetExchangeRates`) — dizi veya
 * `{ rates | exchangeRates | currencies }`. Varsayılan PB parametrelerden (`parseDefaultCurrencyFromParameters`).
 */
function parseCurrencyOptionsFromExchangeRates(
  raw: unknown,
): { options: CurrencyOption[] } | undefined {
  if (raw == null) return undefined;
  let arr: unknown[] | undefined;

  if (Array.isArray(raw)) {
    arr = raw;
  } else if (typeof raw === "object" && !Array.isArray(raw)) {
    const o = raw as Record<string, unknown>;
    const nested =
      o.rates ??
      o.exchangeRates ??
      o.Rates ??
      o.ExchangeRates ??
      o.currencies ??
      o.Currencies;
    if (!Array.isArray(nested)) return undefined;
    arr = nested;
  } else {
    return undefined;
  }

  if (!arr) return undefined;
  const options = rowsToCurrencyOptions(arr);
  if (options.length === 0) return undefined;
  return { options };
}

const FX_CURRENCY_SYMBOLS: Record<string, string> = {
  TRY: "₺",
  USD: "$",
  EUR: "€",
  GBP: "£",
};

function parseIsoDateFromExchangeRateRow(
  row: Record<string, unknown>,
): string | undefined {
  const raw =
    row.ExchangeDate ?? row.exchangeDate ?? row.CreatedDate ?? row.createdDate;
  if (raw == null) return undefined;
  const s = String(raw).trim();
  if (!s) return undefined;
  const m = s.match(/^(\d{4}-\d{2}-\d{2})/);
  if (m) return m[1];
  const d = new Date(s);
  if (Number.isNaN(d.getTime())) return undefined;
  const y = d.getFullYear();
  const mo = String(d.getMonth() + 1).padStart(2, "0");
  const da = String(d.getDate()).padStart(2, "0");
  return `${y}-${mo}-${da}`;
}

/**
 * `getExchangeRatesToday` → EXCHANGERATES satırları (`CurrencyCode`, `ForexSelling`, …).
 * `MukayeseTablosu` iç `rate` = 1 / ForexSelling (TRY fiyat → yabancı PB).
 */
function parseCurrencyOptionsFromExchangeRatesToday(
  raw: unknown,
): { options: CurrencyOption[] } | undefined {
  if (raw == null || !Array.isArray(raw) || raw.length === 0) {
    return undefined;
  }

  const byCode = new Map<string, CurrencyOption>();
  let fallbackRateDate: string | undefined;

  for (const row of raw) {
    if (!row || typeof row !== "object") continue;
    const r = row as Record<string, unknown>;
    const code = String(r.CurrencyCode ?? r.currencyCode ?? "")
      .trim()
      .toUpperCase();
    if (!code || code === "TRY") continue;
    const tryPerForexSelling = Number(r.ForexSelling ?? r.forexSelling);
    if (!Number.isFinite(tryPerForexSelling) || tryPerForexSelling <= 0) {
      continue;
    }
    const rateDate = parseIsoDateFromExchangeRateRow(r);
    if (rateDate && !fallbackRateDate) fallbackRateDate = rateDate;
    byCode.set(code, {
      code,
      symbol: FX_CURRENCY_SYMBOLS[code] ?? code,
      rate: 1 / tryPerForexSelling,
      ...(rateDate ? { rateDate } : {}),
    });
  }

  if (byCode.size === 0) return undefined;

  const options: CurrencyOption[] = [
    {
      code: "TRY",
      symbol: "₺",
      rate: 1,
      ...(fallbackRateDate ? { rateDate: fallbackRateDate } : {}),
    },
  ];
  for (const code of ["USD", "EUR", "GBP"]) {
    const opt = byCode.get(code);
    if (opt) options.push(opt);
  }
  for (const [code, opt] of byCode) {
    if (code !== "USD" && code !== "EUR" && code !== "GBP") {
      options.push(opt);
    }
  }

  return { options };
}

var quoteTable: MukayeseTablosu;

/** Aynı form + teklif grubu için sekme / tekrar DOMReady’de seçimleri korur */
let lastMukayeseTeklifGrupNo: string | undefined;
let lastMukayeseSelectionState: MukayeseTablosuSelectionState | undefined;

/**
 * OnLoad’da `dgSecilenTeklifler` veritabanından doluysa true; DOMMukayese’de seçim sadece grid’den hydrate edilir.
 * Yeni / boş formda false — bellekteki `lastMukayeseSelectionState` ile karışmaz.
 */
let mukayeseHydrateFromSavedGrid = false;
let clickedAciklamaYorum = false;

export default class TeklifDegerlendirme extends Form.Designer {
  async TabsMukayese_OnPropertyChanged(
    args: Controls.EventArgs.IPropertyChangedEventArgs<any>,
  ) {
    //TODO
    if (args?.name == "selectedIndex") {
      if (args?.newValue == 3) {
        clickedAciklamaYorum = true;
      }
    }
  }

  async cboxTeklifGrupNo_OnValueChanged(
    args: Controls.EventArgs.IPropertyChangedEventArgs<any>,
  ) {
    this.tboxteklifGrupNo.value = args.newValue;
    this.syncMukayeseTeklifGrupNoToDom();
  }

  /** Mukayese export dosya adı / payload — `data-teklif-grup-no` */
  private syncMukayeseTeklifGrupNoToDom(): void {
    const root = this.__form
      .getDocument()
      ?.querySelector('[data-qct-root="1"]') as HTMLElement | null;
    if (!root) return;
    const v = String(this.tboxteklifGrupNo?.value ?? "").trim();
    if (v) root.setAttribute("data-teklif-grup-no", v);
  }

  /** Workflow export — gizli alan `tboxMukayeseExportJson` */
  syncMukayeseExportJsonToForm(): void {
    if (!quoteTable) return;
    this.syncMukayeseItemsFromGridForExport();
    const payload = quoteTable.getExportData();
    const json = JSON.stringify(payload);
    try {
      const c = (this as any).tboxMukayeseExportJson;
      if (c != null) {
        c.value = json;
        c.text = json;
      }
    } catch {
      // gizli alan yoksa atla
    }
  }

  getKikMaddesiForExport(): string {
    try {
      const lu = (this as any).luKikMaddesi;
      const raw = lu?.text ?? lu?.value?.[0] ?? "";
      return String(raw ?? "").trim();
    } catch {
      return "";
    }
  }

  getDegerlendirmeBelgeNoForExport(): string {
    try {
      const doc = (this as any).docNo;
      const raw = doc?.text ?? doc?.value ?? "";
      return String(raw ?? "").trim();
    } catch {
      return "";
    }
  }

  private applyTalepUniqueIdsToItems(
    items: Item[],
    talepRows: Array<{ MalzemeKodu?: string; TalepUniqueId?: string }>,
  ): void {
    if (!Array.isArray(talepRows) || talepRows.length === 0) return;
    const byCode = new Map<string, string[]>();
    for (const row of talepRows) {
      const code = this.normalizeText(row.MalzemeKodu);
      const tid = this.normalizeText(row.TalepUniqueId);
      if (!code || !tid) continue;
      const list = byCode.get(code) ?? [];
      if (!list.some((x) => x.toLowerCase() === tid.toLowerCase())) {
        list.push(tid);
      }
      byCode.set(code, list);
    }
    for (const item of items) {
      const code = this.normalizeText(item.code);
      const ids = byCode.get(code);
      if (!ids || ids.length === 0) continue;
      ids.sort((a, b) => a.localeCompare(b, "tr"));
      item.requestNumbersList = ids;
      item.requestNumbers = ids.join(", ");
    }
  }
  async dgSecilenTeklifler_OnCellPrepared(
    args: Controls.EventArgs.ICellPreparedEventArgs,
  ) {
    if (args.column.name !== "Gerekce") return;
    if (args.data.Gerekce != null && args.data.Gerekce !== "") return;

    const malzemeKodu = this.normalizeText(args.data.MalzemeKodu);
    const firmaKodu = this.normalizeText(args.data.FirmaKodu);
    if (!quoteTable?.isNonOptimalGridSelection(malzemeKodu, firmaKodu)) {
      return;
    }

    args.cellElement.style.backgroundColor = "rgba(255, 0, 0, 0.06)";
    args.cellElement.style.outline = "1px solid rgba(255, 0, 0, 0.25)";
  }

  async dgComments_OnRowRemoving(
    args: Controls.EventArgs.IRowRemovingEventArgs,
  ) {
    if (this.session.User.Id != args.row["usrID"]) {
      args.cancel = true;
      this.showToaster("Yetkisiz İşlem", "", "Blocked");
    }
  }
  async btnViewTeklifIsteme_OnClick(args: Controls.EventArgs.IClickEventArgs) {
    const teklifIstemeProcess = await this.fetch
      .post<any>("DataSource/getTeklifIstemeProcessRequestByUniqueId", {
        prmTeklifGrupNo: this.tboxteklifGrupNo.value,
      })
      .catch((e) => {
        console.log(e);
        return undefined;
      });
    var processId = teklifIstemeProcess.data.result[0].ProcessId;
    var requestId = teklifIstemeProcess.data.result[0].RequestId;

    this.openProcess({
      typeName: "OpenProcessArgs",
      processId: processId,
      processRequestId: requestId,
      showOn: "panel",
      size: 2,
    });
  }

  async TeklifDegerlendirme_OnBeforeSave(
    args: Controls.EventArgs.IBeforeSaveEventArgs,
  ) {
    if (args.triggerKey != 4 && args.triggerKey != 5) {
      return;
    }
    if (!quoteTable) return;

    if (clickedAciklamaYorum != true) {
      this.showMessage(
        "Uyarı",
        `Lütfen devam etmeden önce Açıklama ve Yorumlara göz atınız.`,
        "Warning",
      );
      this.Tab_Aciklamalar.selected = true;
      clickedAciklamaYorum = true;
      args.cancel = true;
      return;
    }
    const r = quoteTable.validateSelectionCompleteness();
    if (!r.isComplete) {
      const codes = r.missingItems.map((m) => m.code).join(", ");
      this.showMessage(
        "Eksik seçim",
        `Lütfen teklifi olan tüm malzemeler için bir firma seçiniz. Eksik kalem: ${r.missingItemIds.length}. Kodlar: ${codes}`,
        "Warning",
      );
      args.cancel = true;
      return;
    }

    const gerekceCheck = this.validateGerekceForNonOptimalSelections();
    if (!gerekceCheck.ok) {
      const opt = quoteTable.validateOptimalSelection();
      const modeLabel = opt.mode === "GENEL" ? "Genel" : "Kısmi";
      const preview = gerekceCheck.missing.slice(0, 10).join("\n");
      const more =
        gerekceCheck.missing.length > 10
          ? `\n… (+${gerekceCheck.missing.length - 10} satır)`
          : "";
      this.showMessage(
        "Gerekçe zorunlu",
        `${modeLabel} satın alma kuralına uymayan seçimler için Karar Özeti - Seçilen Teklifler tablosunda Gerekçe girilmelidir:\n${preview}${more}`,
        "Warning",
      );
      args.cancel = true;
      return;
    }

    this.syncMukayeseExportJsonToForm();
  }

  /**
   * KISMI/GENEL optimal değilse ilgili grid satırlarında Gerekçe dolu olmalı.
   */
  private validateGerekceForNonOptimalSelections(): {
    ok: boolean;
    missing: string[];
  } {
    if (!quoteTable) return { ok: true, missing: [] };

    const rows = this.dgSecilenTeklifler?.rows as unknown[] | undefined;
    if (!Array.isArray(rows)) {
      return { ok: false, missing: ["dgSecilenTeklifler okunamadı"] };
    }

    const missing: string[] = [];
    for (const row of rows) {
      const malzemeKodu = this.normalizeText(
        this.getGridCellValue(row, "MalzemeKodu"),
      );
      const firmaKodu = this.normalizeText(
        this.getGridCellValue(row, "FirmaKodu"),
      );
      const malzemeAdi = this.normalizeText(
        this.getGridCellValue(row, "MalzemeAdi"),
      );
      const firmaAdi = this.normalizeText(
        this.getGridCellValue(row, "FirmaAdi"),
      );
      if (!malzemeKodu || !firmaKodu) continue;
      if (!quoteTable.isNonOptimalGridSelection(malzemeKodu, firmaKodu)) {
        continue;
      }

      const gerekce = this.normalizeText(this.getGridCellValue(row, "Gerekce"));
      if (!gerekce) {
        const malzemeLabel = malzemeAdi
          ? `${malzemeKodu} — ${malzemeAdi}`
          : malzemeKodu;
        const firmaLabel = firmaAdi ? `${firmaKodu} — ${firmaAdi}` : firmaKodu;
        missing.push(`Malzeme: ${malzemeLabel} | Firma: ${firmaLabel}`);
      }
    }

    return { ok: missing.length === 0, missing };
  }

  async TeklifDegerlendirme_OnLoad(_args: Controls.EventArgs.ILoadEventArgs) {
    if (this.responseParameters) {
      if (this.responseParameters?.menuParameters?.openView2 == "true") {
        this.viewModeChange.value = "true";
      }
    }
    //await this.tboxteklifGrupNo.setValue(this.responseParameters.prTeklifGrupNo);
    mukayeseHydrateFromSavedGrid = this.hasPersistedMukayeseGridSelection();
    // CORS: tarayıcıdan çapraz origin Ping istekleri bloklanabiliyor — geçici kapalı
    // this.fireServiceWarmupPings();
  }

  /*
   * `serviceUrl` tam deploy path içerir; yalnızca origin (`https://host/`) kullanılır.
   * Uygulama / API ısınsın diye Ping uçlarına parametresiz GET (sonuç beklenmez).
   * CORS nedeniyle kapalı — tekrar açılırken çağrı: TeklifDegerlendirme_OnLoad içinde fireServiceWarmupPings().
  private fireServiceWarmupPings(): void {
    const raw = (this as unknown as { serviceUrl?: string }).serviceUrl;
    if (typeof raw !== "string" || !raw.trim()) return;

    let base: string;
    try {
      base = new URL(raw.trim()).origin + "/";
    } catch {
      return;
    }

    const paths = [
      "BC_CariTanim/latest/api/MCariTanim/Ping",
      "BC_SatinAlma_Teklif/latest/api/TeklifVerme/Ping",
      "BC_MalzemeYonetimi/latest/api/frmMalzeme/Ping",
      "BC_SatınAlmaTalep/latest/api/Talep/Ping",
      "BC_SatinAlma_Teklif/latest/api/TalepList/Ping",
    ];

    for (const p of paths) {
      let url: string;
      try {
        url = new URL(p, base).href;
      } catch {
        continue;
      }
      void this.fetch.get(url).catch(() => {});
    }
  }
  */

  async DOMMukayese_OnDOMReady(args: Controls.EventArgs.IDOMReadyEventArgs) {
    const formDocument = this.__form.getDocument();

    if (
      this.tboxteklifGrupNo.value == null ||
      this.tboxteklifGrupNo.value == ""
    ) {
      if (this.responseParameters?.menuParameters?.prTeklifGrupNo != "") {
        await this.tboxteklifGrupNo.setValue(
          this.responseParameters?.menuParameters?.prTeklifGrupNo,
        );
      }
    }
    const teklifGrupNo = this.tboxteklifGrupNo.value;
    //const teklifGrupNo = "TKFI.11032026.0019";

    if (lastMukayeseTeklifGrupNo !== teklifGrupNo) {
      lastMukayeseSelectionState = undefined;
    }

    const mukayeseHost = formDocument.querySelector(
      "#DOMMukayese",
    ) as HTMLElement | null;

    if (
      mukayeseHost?.querySelector('[data-qct-root="1"]') &&
      quoteTable &&
      lastMukayeseTeklifGrupNo === teklifGrupNo
    ) {
      return;
    }

    this.loading = true;
    try {
      const firmaResponse = await this.fetch
        .post<any>("DataSource/GetMukayeseFirmalarByTeklifGrupNo", {
          prmTeklifGrupNo: teklifGrupNo,
        })
        .catch((e) => {
          console.log(e);
          return undefined;
        });

      const quoteResponse = await this.fetch
        .post<any>("DataSource/GetMukayeseQuotesByTeklifGrupNo", {
          prmTeklifGrupNo: teklifGrupNo,
        })
        .catch((e) => {
          console.log(e);
          return undefined;
        });

      const parcalama = await this.fetch
        .post<any>("DataSource/getTeklifDegerlendirmeKalemParcalama")
        .catch((e) => {
          console.log(e);
          return undefined;
        });

      const todayExchangeRates = await this.fetch
        .post<any>("DataSource/getExchangeRatesToday")
        .catch((e) => {
          console.log(e);
          return undefined;
        });

      const talepRowsResponse = await this.fetch
        .post<any>("DataSource/getTeklifIstemeMalzemeTalepleri", {
          prmTeklifGrupNo: teklifGrupNo,
        })
        .catch((e) => {
          console.log(e);
          return undefined;
        });

      const tekFirmaCokFirma = parcalama.data?.result?.[0].VALUE;

      // --- Parametreler (şimdilik kapalı) ---
      // const parameterResponse = await this.fetch
      //   .post<any>("DataSource/GetMukayeseParameters")
      //   .catch((e) => {
      //     console.log(e);
      //     return undefined;
      //   });
      // const rawParams = parameterResponse?.data?.result;

      // --- Kur listesi ayrı endpoint (şimdilik kapalı); `parseCurrencyOptionsFromExchangeRates` ile `setCurrencies` ---
      // const exchangeRateResponse = await this.fetch
      //   .post<any>("DataSource/GetExchangeRates", {
      //     prmTeklifGrupNo: teklifGrupNo,
      //   })
      //   .catch((e) => {
      //     console.log(e);
      //     return undefined;
      //   });
      // const rawExchangeRates = exchangeRateResponse?.data?.result;

      const rawParams: unknown = null;
      const parameters: Record<string, unknown> =
        rawParams != null &&
        typeof rawParams === "object" &&
        !Array.isArray(rawParams)
          ? (rawParams as Record<string, unknown>)
          : {};

      // 1: tek firma
      // 2: çok firma
      const isCokFirma = tekFirmaCokFirma === 2;

      mukayeseTablosuFlags.enableMultiSupplierSelection = isCokFirma;
      mukayeseTablosuFlags.enableAlinacakMiktarInput = isCokFirma;
      mukayeseTablosuFlags.capAlinacakSumAtTalep = true;
      mukayeseTablosuFlags.readOnly = coalesceBool(
        parameters,
        ["readOnly", "ReadOnly"],
        this.readOnly === true,
      );
      mukayeseTablosuFlags.autoSelectMinPriceQuotes = coalesceBool(
        parameters,
        ["autoSelectMinPriceQuotes", "AutoSelectMinPriceQuotes"],
        mukayeseTablosuFlags.autoSelectMinPriceQuotes === true,
      );

      const firmaRows: MukayeseFirmaRow[] = firmaResponse?.data?.result ?? [];
      const quoteRows: MukayeseQuoteRow[] = quoteResponse?.data?.result ?? [];

      const mapped = this.buildMukayeseData(firmaRows, quoteRows);
      this.applyTalepUniqueIdsToItems(
        mapped.items,
        (talepRowsResponse?.data?.result as Array<{
          MalzemeKodu?: string;
          TalepUniqueId?: string;
        }>) ?? [],
      );

      const defaultCurrency =
        parseDefaultCurrencyFromParameters(parameters) ?? "TRY";
      const currencyFromToday = parseCurrencyOptionsFromExchangeRatesToday(
        todayExchangeRates?.data?.result,
      );
      const tryOnlyCurrencies = currencyOptionsToRecord([
        { code: "TRY", symbol: "₺", rate: 1 },
      ]);
      const loadedCurrencies = currencyFromToday
        ? currencyOptionsToRecord(currencyFromToday.options)
        : tryOnlyCurrencies;
      const currencyError = validateQuoteCurrenciesHaveRates(
        mapped.items,
        loadedCurrencies,
        defaultCurrency,
        defaultCurrency,
      );
      if (currencyError) {
        this.showMessage("Hata", currencyError, "Error");
        quoteTable = undefined as unknown as MukayeseTablosu;
        return;
      }

      const table = new MukayeseTablosu(
        this,
        mapped.items,
        mukayeseTablosuFlags,
      );
      await table.initialize(this.__form.getDocument());
      this.syncMukayeseTeklifGrupNoToDom();

      quoteTable = table;

      table.setSuppliers(mapped.suppliers);

      if (!currencyFromToday) {
        table.setCurrencies([{ code: "TRY", symbol: "₺", rate: 1 }], "TRY");
        table.setCurrencyChangeEnabled(false);
      } else {
        table.setCurrencies(currencyFromToday.options, defaultCurrency);
        table.setCurrencyChangeEnabled(true);
      }

      table.onSelectionChange = async (
        selections,
        selectedTotal,
        gridDefaultCurrency,
      ) => {
        console.log("[TeklifDegerlendirme] Seçimler", {
          selections,
          selectedTotal,
          gridDefaultCurrency,
        });

        const gerekceByMalzemeFirma = this.snapshotGerekceFromSecilenGrid();

        this.dgSecilenTeklifler.rows = [];
        await this.applyChanges();

        for (let i = 0; i < selections.length; i++) {
          const selection = selections[i];
          const seq = i + 1;
          const newRow = this.dgSecilenTeklifler.newRow();
          const dgId = newRow.cells.find((c) => c.name === "DGID");
          const firma = newRow.cells.find((c) => c.name === "FirmaKodu");
          const teklifVermeDocumentId = newRow.cells.find(
            (c) => c.name === "TeklifVermeDocumentId",
          );
          const firmaAdi = newRow.cells.find((c) => c.name === "FirmaAdi");
          const teklifNo = newRow.cells.find((c) => c.name === "TeklifNo");
          const malzeme = newRow.cells.find((c) => c.name === "MalzemeKodu");
          const malzemeAdi = newRow.cells.find((c) => c.name === "MalzemeAdi");
          const paraBirimi = newRow.cells.find((c) => c.name === "ParaBirimi");
          const alinacak = newRow.cells.find((c) => c.name === "Alinacak");
          const birimFiyat = newRow.cells.find((c) => c.name === "BirimFiyat");
          const toplamTutar = newRow.cells.find(
            (c) => c.name === "ToplamTutar",
          );
          const gerekce = newRow.cells.find((c) => c.name === "Gerekce");
          if (dgId) {
            dgId.value = seq;
            dgId.text = String(seq);
          }
          if (
            teklifVermeDocumentId &&
            selection.teklifVermeDocumentId != null
          ) {
            teklifVermeDocumentId.value = selection.teklifVermeDocumentId;
            teklifVermeDocumentId.text = String(
              selection.teklifVermeDocumentId,
            );
          }
          if (firma) {
            firma.value = selection.supplierCode;
            firma.text = selection.supplierCode;
          }
          if (firmaAdi) {
            firmaAdi.value = selection.supplierName;
            firmaAdi.text = selection.supplierName;
          }
          if (teklifNo) {
            teklifNo.value = selection.teklifNo;
            teklifNo.text = selection.teklifNo;
          }
          if (malzeme) {
            malzeme.value = selection.code;
            malzeme.text = selection.code;
          }
          if (malzemeAdi) {
            malzemeAdi.value = selection.material;
            malzemeAdi.text = selection.material;
          }
          if (paraBirimi) {
            paraBirimi.value = gridDefaultCurrency;
            paraBirimi.text = gridDefaultCurrency;
          }
          if (alinacak) {
            alinacak.value = selection.alinacakMiktar;
            alinacak.text = selection.alinacakText;
          }
          if (birimFiyat) {
            birimFiyat.value = selection.unitPriceDisplay;
            birimFiyat.text = selection.birimFiyatText;
          }
          if (toplamTutar) {
            toplamTutar.value = selection.quoteTotal;
            toplamTutar.text = selection.toplamTutarText;
          }
          const gKey = this.gerekceGridPairKey(
            selection.code,
            selection.supplierCode,
          );
          const preservedGerekce = gerekceByMalzemeFirma.get(gKey);
          if (gerekce && preservedGerekce !== undefined) {
            gerekce.value = preservedGerekce;
            gerekce.text = preservedGerekce;
          }
          this.dgSecilenTeklifler.rows.push(newRow);
          await this.applyChanges();
        }
        if (quoteTable) {
          lastMukayeseSelectionState = quoteTable.getSelectionState();
        }
      };

      table.onOpenTeklifForm = (item, supplierId) => {
        let quote = item ? findQuoteBySupplierId(item, supplierId) : undefined;
        if (!quote && supplierId != null) {
          for (const it of quoteTable.getItems()) {
            const q = findQuoteBySupplierId(it, supplierId);
            if (q) {
              quote = q;
              break;
            }
          }
        }
        if (!quote) {
          console.warn(
            "[TeklifDegerlendirme] Bu firma için teklif bulunamadı",
            {
              supplierId,
            },
          );
          return;
        }
        const firma = {
          supplierId: quote.supplierId,
          supplierName: quote.supplierName,
        };
        console.log("[TeklifDegerlendirme] Teklif formu", {
          kalem: item,
          firma,
          quote,
        });
        this.openProcess({
          typeName: "OpenProcessArgs",
          processId: quote.processId.toString(),
          processRequestId: quote.requestId.toString(),
          showOn: "panel",
          size: 2,
        });
      };

      table.onOpenCariCard = (item, supplierId) => {
        if (supplierId == null || Number.isNaN(Number(supplierId))) {
          return;
        }
        let quote = item ? findQuoteBySupplierId(item, supplierId) : undefined;
        if (!quote) {
          for (const it of quoteTable.getItems()) {
            const q = findQuoteBySupplierId(it, supplierId);
            if (q) {
              quote = q;
              break;
            }
          }
        }
        const cariDocumentId = quote?.cariDocumentId;
        if (
          cariDocumentId == null ||
          !Number.isFinite(Number(cariDocumentId))
        ) {
          console.warn(
            "[TeklifDegerlendirme] Bu firma için CariDocumentId yok",
            { supplierId },
          );
          return;
        }
        this.openForm({
          typeName: "OpenFormArgs",
          documentId: String(cariDocumentId),
          editable: false,
          showOn: "panel",
          size: 2,
        });
      };

      table.onOpenMalzemeCard = (item) => {
        if (!item) {
          console.warn("[TeklifDegerlendirme] Malzeme kartı (kalem yok)");
          return;
        }
        if (!item?.code) {
          this.showMessage("Uyarı", "Malzeme kodu bulunamadı.", "Warning");
          return;
        }

        const malzemeKodu = this.normalizeText(item.code);

        this.createForm({
          projectName: "BC_MalzemeYonetimi",
          formName: "frmMalzemeView",
          typeName: "CreateFormArgs",
          size: 2,
          showOn: "modal",
          parameters: [
            {
              name: "MALZEMEKODU",
              type: "string",
              value: malzemeKodu,
            },
          ],
        });
      };

      table.onOpenTalepForm = async (item) => {
        if (!item?.code) {
          this.showMessage("Uyarı", "Malzeme kodu bulunamadı.", "Warning");
          return;
        }

        const malzemeKodu = this.normalizeText(item.code);
        const tanim = this.normalizeText(item.material);
        const teknik = this.normalizeText(item.technicalDesc);
        const malzemeAdi = teknik ? `${tanim} - ${teknik}` : tanim;

        const queryResponse = await this.fetch
          .post<any>("DataSource/getTeklifIstemeMalzemeTalepleri", {
            prmTeklifGrupNo: this.tboxteklifGrupNo.value,
          })
          .catch((e) => {
            console.log(e);
            return undefined;
          });

        const talepQueryResult = queryResponse?.data?.result as
          | Array<{
              MalzemeKodu?: string;
              TalepProcessId?: number | string;
              TalepRequestId?: number | string;
            }>
          | undefined;

        if (!Array.isArray(talepQueryResult)) {
          this.showMessage("Uyarı", "Talep kayıtları alınamadı.", "Warning");
          return;
        }

        const matchedRows = talepQueryResult.filter(
          (row) => this.normalizeText(row.MalzemeKodu) === malzemeKodu,
        );

        if (matchedRows.length === 1) {
          const rowData = matchedRows[0];
          this.openProcess({
            typeName: "OpenProcessArgs",
            processId: String(rowData.TalepProcessId ?? ""),
            processRequestId: String(rowData.TalepRequestId ?? ""),
            showOn: "panel",
            size: 2,
          });
        } else if (matchedRows.length > 1) {
          this.createForm({
            typeName: "CreateFormArgs",
            projectName: this.projectName,
            formName: "TalepList",
            showOn: "panel",
            size: 2,
            parameters: [
              {
                type: "string",
                name: "prmMalzemeTalepRows",
                value: JSON.stringify(matchedRows),
              },
              {
                type: "string",
                name: "prmTeklifGrupNo",
                value: String(this.tboxteklifGrupNo.value ?? ""),
              },
              {
                type: "string",
                name: "prmMalzemeAdi",
                value: malzemeAdi,
              },
            ],
          });
        } else {
          this.showMessage(
            "Uyarı",
            "Bu malzeme koduna ait talep kaydı bulunamadı.",
            "Warning",
          );
        }
      };

      if (mukayeseHydrateFromSavedGrid) {
        const gridState = this.buildMukayeseSelectionStateFromGrid();
        if (gridState) {
          table.applySelectionState(gridState);
        }
        mukayeseHydrateFromSavedGrid = false;
      } else if (lastMukayeseSelectionState) {
        table.applySelectionState(lastMukayeseSelectionState);
      } else {
        table.applyOptimalSelectionBySatinAlmaYontemi();
      }
      lastMukayeseSelectionState = quoteTable.getSelectionState();
      lastMukayeseTeklifGrupNo = teklifGrupNo;
    } finally {
      this.loading = false;
    }
  }

  private normalizeText(v: any): string {
    return String(v ?? "").trim();
  }

  /**
   * DataGrid satırından hücre değeri (Synergy: cells[] veya düz özellik).
   */
  private getGridCellValue(row: any, columnName: string): string {
    if (!row) return "";
    if (Array.isArray(row.cells)) {
      const c = row.cells.find(
        (cell: { name?: string }) => cell?.name === columnName,
      );
      if (c != null) {
        const v = (c as { value?: unknown; text?: unknown }).value;
        const t = (c as { value?: unknown; text?: unknown }).text;
        if (v != null && v !== "") return String(v).trim();
        if (t != null && t !== "") return String(t).trim();
      }
    }
    const direct = row[columnName];
    if (direct != null) return String(direct).trim();
    return "";
  }

  /** `onSelectionChange` öncesi grid satırlarıyla eşleşmek için (MalzemeKodu + FirmaKodu, normalize). */
  private gerekceGridPairKey(malzemeKodu: string, firmaKodu: string): string {
    return `${this.normalizeText(malzemeKodu)}\x1f${this.normalizeText(firmaKodu)}`;
  }

  /**
   * Seçim yenilenirken grid sıfırlanmadan önce elle girilen Gerekçe metinlerini alır.
   * Tab değişimi / DOMReady / toplam güncellemesi aynı seçimi yeniden yazdığında kaybolmasın.
   */
  private snapshotGerekceFromSecilenGrid(): Map<string, string> {
    const map = new Map<string, string>();
    const rows = this.dgSecilenTeklifler?.rows as unknown[] | undefined;
    if (!Array.isArray(rows)) return map;
    for (const row of rows) {
      const mk = this.getGridCellValue(row, "MalzemeKodu");
      const fk = this.getGridCellValue(row, "FirmaKodu");
      if (!this.normalizeText(mk) || !this.normalizeText(fk)) continue;
      const key = this.gerekceGridPairKey(mk, fk);
      map.set(key, this.getGridCellValue(row, "Gerekce"));
    }
    return map;
  }

  /**
   * Kayıtlı form: veritabanından gelen `dgSecilenTeklifler` satırları var mı (en az bir MalzemeKodu + FirmaKodu).
   * `quoteTable` gerekmez — sadece OnLoad’da bayrak için kullanılır.
   */
  private hasPersistedMukayeseGridSelection(): boolean {
    const rows = this.dgSecilenTeklifler?.rows as unknown[] | undefined;
    if (!Array.isArray(rows) || rows.length === 0) return false;
    for (const row of rows) {
      const malzemeKodu = this.getGridCellValue(row, "MalzemeKodu");
      const firmaKodu = this.getGridCellValue(row, "FirmaKodu");
      if (malzemeKodu && firmaKodu) return true;
    }
    return false;
  }

  /** Kayıtlı grid satırlarından mukayese seçim durumu (MalzemeKodu + FirmaKodu eşleşmesi) */
  private buildMukayeseSelectionStateFromGrid(): MukayeseTablosuSelectionState | null {
    if (!quoteTable) return null;
    const rows = this.dgSecilenTeklifler?.rows as unknown[] | undefined;
    if (!Array.isArray(rows) || rows.length === 0) return null;

    const items = quoteTable.getItems();
    const selectedSupplierIdsByItem: Record<number, number[]> = {};
    const siparisQtyByQuote: Record<string, number> = {};
    let currentCurrency = "";
    let any = false;

    for (const row of rows) {
      const malzemeKodu = this.getGridCellValue(row, "MalzemeKodu");
      const firmaKodu = this.getGridCellValue(row, "FirmaKodu");
      if (!malzemeKodu || !firmaKodu) continue;

      const item = items.find(
        (it) => this.normalizeText(it.code) === this.normalizeText(malzemeKodu),
      );
      if (!item) continue;

      const quote = item.quotes.find(
        (q) =>
          this.normalizeText(q.supplierCode) === this.normalizeText(firmaKodu),
      );
      if (!quote) continue;

      any = true;
      const itemId = item.id;
      const sid = quote.supplierId;
      if (!selectedSupplierIdsByItem[itemId]) {
        selectedSupplierIdsByItem[itemId] = [];
      }
      if (!selectedSupplierIdsByItem[itemId].includes(sid)) {
        selectedSupplierIdsByItem[itemId].push(sid);
      }

      const alinacakRaw = this.getGridCellValue(row, "Alinacak");
      const qty = parseTrQty(alinacakRaw);
      siparisQtyByQuote[`${itemId}-${sid}`] = qty;

      if (!currentCurrency) {
        const pb = this.getGridCellValue(row, "ParaBirimi");
        if (pb) currentCurrency = pb;
      }
    }

    if (!any) return null;

    return {
      selectedSupplierIdsByItem,
      siparisQtyByQuote,
      currentCurrency: quoteTable.resolveCurrencyCode(
        currentCurrency || undefined,
      ),
    };
  }

  /**
   * PDF/Word/Excel öncesi: kalemlere `justification` grid Gerekçe sütunundan (firma kodu - metin).
   * Export payload’da kullanılır; `MukayeseTablosu.buildExportData` başında çağrılır.
   */
  syncMukayeseItemsFromGridForExport(): void {
    if (!quoteTable) return;
    const rows = this.dgSecilenTeklifler?.rows as unknown[] | undefined;
    const items = quoteTable.getItems();

    if (!Array.isArray(rows) || rows.length === 0) {
      for (const it of items) {
        it.justification = undefined;
      }
      return;
    }

    for (const item of items) {
      const codeNorm = this.normalizeText(item.code);
      const lines: string[] = [];
      for (const row of rows) {
        const mk = this.normalizeText(
          this.getGridCellValue(row, "MalzemeKodu"),
        );
        if (mk !== codeNorm) continue;
        const fk = this.normalizeText(this.getGridCellValue(row, "FirmaKodu"));
        const g = this.normalizeText(this.getGridCellValue(row, "Gerekce"));
        if (!g) continue;
        lines.push(fk ? `${fk} - ${g}` : g);
      }
      item.justification = lines.length > 0 ? lines.join("\n") : "-";
    }
  }

  /** GetMukayeseQuotes — SQL alias alanları (ItemType, KikMaddesi, …) */
  private itemMetaFromQuoteRow(row: MukayeseQuoteRow): {
    itemType?: string;
    kikArticle?: string;
    mainGroup?: string;
    subGroup?: string;
    brand?: string;
    model?: string;
  } {
    const itemType = this.normalizeText(row.ItemType);
    const kikArticle = this.normalizeText(row.KikMaddesi);
    const mainGroup = this.normalizeText(row.MainGroup);
    const subGroup = this.normalizeText(row.SubGroup);
    const brand = this.normalizeText(row.Brand);
    const model = this.normalizeText(row.Model);
    return {
      ...(itemType ? { itemType } : {}),
      ...(kikArticle ? { kikArticle } : {}),
      ...(mainGroup ? { mainGroup } : {}),
      ...(subGroup ? { subGroup } : {}),
      ...(brand ? { brand } : {}),
      ...(model ? { model } : {}),
    };
  }

  /** İlk oluşturmayı atlayan satırlardan eksik meta alanlarını tamamla */
  private mergeItemMetaFromQuoteRowIfMissing(
    item: Item,
    row: MukayeseQuoteRow,
  ): void {
    const m = this.itemMetaFromQuoteRow(row);
    if (m.itemType && !item.itemType) item.itemType = m.itemType;
    if (m.kikArticle && !item.kikArticle) item.kikArticle = m.kikArticle;
    if (m.mainGroup && !item.mainGroup) item.mainGroup = m.mainGroup;
    if (m.subGroup && !item.subGroup) item.subGroup = m.subGroup;
    if (m.brand && !item.brand) item.brand = m.brand;
    if (m.model && !item.model) item.model = m.model;
    const reqTerm = this.normalizeText(row.RequestTerminDate);
    if (reqTerm && !this.normalizeText(item.requestTerminDate)) {
      item.requestTerminDate = reqTerm;
    }
    if (
      (item.vatRate == null ||
        item.vatRate === "" ||
        Number.isNaN(Number(item.vatRate))) &&
      row.KDVOrani != null &&
      Number.isFinite(Number(row.KDVOrani))
    ) {
      item.vatRate = row.KDVOrani;
    }
    const teknik = this.normalizeText(row.ItemTechnicalDesc);
    if (teknik && !item.technicalDesc) item.technicalDesc = teknik;
    if (
      (item.materialDocumentId == null ||
        !Number.isFinite(item.materialDocumentId)) &&
      row.ItemMatchId != null &&
      Number.isFinite(Number(row.ItemMatchId))
    ) {
      item.materialDocumentId = Number(row.ItemMatchId);
    }
  }

  /** Teknik tanım yoksa en azından MalzemeTanim (ItemDesc) görünsün. */
  private resolveMukayeseItemMaterial(row: MukayeseQuoteRow): string {
    return (
      this.normalizeText(row.ItemName) ||
      this.normalizeText(row.ItemDesc) ||
      this.normalizeText(row.ItemTechnicalDesc) ||
      ""
    );
  }

  private buildMukayeseData(
    firmaRows: MukayeseFirmaRow[],
    quoteRows: MukayeseQuoteRow[],
  ): {
    suppliers: {
      supplierId: number;
      supplierCode?: string;
      supplierName: string;
      cariDocumentId?: number;
    }[];
    items: Item[];
  } {
    // 1) Supplier master listesi
    const supplierCodeToId = new Map<string, number>();
    const suppliers: {
      supplierId: number;
      supplierCode?: string;
      supplierName: string;
      cariDocumentId?: number;
    }[] = [];

    firmaRows.forEach((row, index) => {
      const supplierId = row.SupplierId;
      const supplierCode = this.normalizeText(row.SupplierCode);
      const supplierName = this.normalizeText(row.SupplierName);

      if (!supplierCode) return;

      if (!supplierCodeToId.has(supplierCode)) {
        supplierCodeToId.set(supplierCode, supplierId);

        const cariFromFirma =
          row.CariDocumentId != null &&
          Number.isFinite(Number(row.CariDocumentId))
            ? Number(row.CariDocumentId)
            : Number(supplierId);
        suppliers.push({
          supplierId,
          supplierCode,
          supplierName,
          cariDocumentId: cariFromFirma,
        });
      }
    });

    // 2) Item master listesi
    // Şimdilik quotes'tan türetiyoruz
    const itemMap = new Map<string, Item>();

    quoteRows.forEach((row, index) => {
      const itemMatchId = this.normalizeText(row.ItemMatchId);
      const itemName = this.resolveMukayeseItemMaterial(row);
      const itemCode = this.normalizeText(row.ItemCode);
      const itemKey = itemMatchId || itemCode || `ROW_${index + 1}`;

      if (!itemMap.has(itemKey)) {
        const rawMid = row.ItemMatchId;
        const materialDocumentId =
          rawMid != null && Number.isFinite(Number(rawMid))
            ? Number(rawMid)
            : undefined;
        itemMap.set(itemKey, {
          id: itemMap.size + 1,
          ...(materialDocumentId != null ? { materialDocumentId } : {}),
          material: itemName,
          ...(this.normalizeText(row.ItemTechnicalDesc)
            ? { technicalDesc: this.normalizeText(row.ItemTechnicalDesc) }
            : {}),
          code: itemCode || "-",
          unit: row.Unit || "-",
          quantity: parseTrQty(
            row.RequestQuoteQuantity ?? row.QuoteQuantity ?? 0,
          ),
          requestTerminDate: row.RequestTerminDate || "",
          vatRate: row.KDVOrani ?? "",
          quotes: [],
          ...this.itemMetaFromQuoteRow(row),
        });
      }
    });

    // 3) Quote'ları item'lara dağıt
    quoteRows.forEach((row, index) => {
      const itemMatchId = this.normalizeText(row.ItemMatchId);
      const itemCode = this.normalizeText(row.ItemCode);
      const itemKey = itemMatchId || itemCode || `ROW_${index + 1}`;

      const item = itemMap.get(itemKey);
      if (!item) return;

      this.mergeItemMetaFromQuoteRowIfMissing(item, row);

      const rawSupplierId = row.SupplierId;
      if (rawSupplierId === null || rawSupplierId === undefined) {
        return;
      }
      const supplierId = Number(rawSupplierId);
      if (!Number.isFinite(supplierId)) return;

      const isk =
        row.Iskonto != null && Number.isFinite(Number(row.Iskonto))
          ? Math.trunc(Number(row.Iskonto))
          : undefined;

      /** Quotes’ta açık `CariDocumentId` yoksa `SupplierId` = cari kartı doküman id (aynı sayı). */
      const cariDocumentId =
        row.CariDocumentId != null &&
        Number.isFinite(Number(row.CariDocumentId))
          ? Number(row.CariDocumentId)
          : supplierId;

      item.quotes.push({
        supplierId,
        supplierCode: this.normalizeText(row.SupplierCode),
        supplierName: this.normalizeText(row.SupplierName),
        teklifNo: row.TeklifNo || "",
        processId: row.ProcessId || "",
        requestId: row.RequestId || "",
        documentId:
          row.DocumentId != null && Number.isFinite(Number(row.DocumentId))
            ? Number(row.DocumentId)
            : undefined,
        teklifMiktari: parseTrQty(row.QuoteQuantity ?? 0),
        unitPrice: Number(row.QuoteUnitPrice || 0),
        total: Number(row.TotalPrice || 0),
        quoteTerminDate: row.QuoteTerminDate || "",
        ...(this.normalizeText(row.Currency)
          ? { currency: this.normalizeText(row.Currency).toUpperCase() }
          : {}),
        ...(isk !== undefined ? { iskontoOrani: isk } : {}),
        cariDocumentId,
      });
    });

    // 4) items array
    const items = Array.from(itemMap.values());

    return {
      suppliers,
      items,
    };
  }
}

interface MukayeseFirmaRow {
  ProcessId: number;
  FormId: number;
  DocumentId: number;
  TeklifGrupNo: string;
  FirmaRowId: number;
  SupplierId: number;
  SupplierUniqueId: string;
  SupplierCode: string;
  SupplierName: string;
  /** Cari kartı — `openForm({ documentId })` */
  CariDocumentId?: number;
  VergiVeyaTCNo?: string;
  YetkiliAdSoyad?: string;
  YetkilieMail?: string;
}

interface MukayeseQuoteRow {
  ProcessId: number;
  RequestId: number;
  FormId: number;
  DocumentId: number;
  TeklifVermeUniqueId: string;
  TeklifAlinmaTarihi?: string;
  TeklifGrupNo: string;
  /** Sütun anahtarı + cari kartı için doküman id (GetMukayeseQuotes). */
  SupplierId: number;
  /** Ayrı gelirse öncelik; yoksa `SupplierId` kullanılır */
  CariDocumentId?: number;
  SupplierCode: string;
  SupplierName: string;
  TeklifNo?: string;
  SurecDurumu?: string;
  QuoteRowId: number;
  ItemMatchId: number;
  ItemCode: string;
  ItemName: string;
  ItemDesc: string;
  ItemTechnicalDesc: string;
  RequestQuoteQuantity: number;
  QuoteQuantity: number;
  Unit: string;
  QuoteUnitPrice: number;
  TotalPrice: number;
  KDVOrani: number;
  Currency?: string;
  /** SQL ISO offset, örn. `2026-06-24T08:00:00+03:00` */
  RequestTerminDate?: string;
  /** SQL ISO offset, örn. `2026-06-26T00:20:00+03:00` */
  QuoteTerminDate?: string;
  Dahil?: any;
  ItemType?: string;
  KikMaddesi?: string;
  MainGroup?: string;
  SubGroup?: string;
  Brand?: string;
  Model?: string;
  /** GetMukayeseQuotes — iskonto yüzdesi tam sayı (UI/export `Quote.iskontoOrani`) */
  Iskonto?: number;
}

// --- Örnek: GetMukayeseParameters → `data.result` (bayraklar + başlangıç PB) ---
// Kur satırları `GetExchangeRates`; `defaultCurrency` burada (`parseDefaultCurrencyFromParameters`).
// (İsteğe bağlı `currencies` alanı geri uyumluluk için `parseCurrencyOptionsFromMukayeseParameters`.)
//
// {
//   "enableAlinacakMiktarInput": true,
//   "enableMultiSupplierSelection": true,
//   "capAlinacakSumAtTalep": false,
//   "autoSelectMinPriceQuotes": false,
//   "defaultCurrency": "TRY"
// }
//
// --- Örnek: GetExchangeRates → `data.result` (yalnızca PB/kur listesi) ---
// Dizi veya `{ "rates": [ ... ] }`; varsayılan PB yukarıdaki parametrelerden gelir.
// Satırda kod: `code` / `Currency`, `symbol` / `Symbol`, `rate` / `Rate`, `rateDate` / `RateDate`.
//
// [
//   { "Currency": "TRY", "Symbol": "₺", "Rate": 1, "RateDate": "2026-04-08T00:00:00" },
//   { "code": "EUR", "symbol": "€", "rate": 0.029, "rateDate": "2026-04-08" },
//   { "code": "USD", "symbol": "$", "rate": 0.031, "rateDate": "2026-04-08" }
// ]
//
// --- Örnek veri şekli (güncel) ---
// `buildMukayeseData(firmaRows, quoteRows)` şunu döndürür: `{ suppliers, items }`.
// Aşağıdaki yapı `MukayeseTablosu` / export’un beklediği `Item` + `Quote` ile uyumludur.
// API tarafı: firma satırları `GetMukayeseFirmalarByTeklifGrupNo`, teklif satırları
// `GetMukayeseQuotesByTeklifGrupNo` (`MukayeseFirmaRow` / `MukayeseQuoteRow`).
//
// const suppliers = [
//   { supplierId: 101, supplierCode: "C-001", supplierName: "Alpheron Teknoloji Ltd. Şti." },
//   { supplierId: 102, supplierCode: "C-002", supplierName: "Metras Yazılım A.Ş." },
//   { supplierId: 103, supplierCode: "C-003", supplierName: "Lumiona Bilişim Sistemleri A.Ş." },
// ];
//
// const items: Item[] = [
//   {
//     id: 1,
//     material: "Dizüstü Bilgisayar – i7 eşdeğer, 16GB RAM, 512GB SSD",
//     code: "IT-HW-LAP-001",
//     unit: "adet",
//     quantity: 2,
//     requestTerminDate: "2026-05-15",
//     vatRate: "20",
//     requestNumbers: "TALEP-1001",
//     requestNumbersList: ["TALEP-1001"],
//     justification: "Örnek gerekçe",
//     itemType: "Stok",
//     mainGroup: "IT",
//     subGroup: "Donanım",
//     brand: "Genel",
//     model: "—",
//     kikArticle: "",
//     quotes: [
//       {
//         supplierId: 101,
//         supplierCode: "C-001",
//         supplierName: "Alpheron Teknoloji Ltd. Şti.",
//         processId: 5001,
//         requestId: 9001,
//         teklifNo: "TK-2026-001",
//         teklifMiktari: 2,
//         unitPrice: 28500.5,
//         total: 57001.0,
//         quoteTerminDate: "2026-06-01",
//         cariKodu: "C-001",
//         teklifTalepNo: "TT-1-101",
//         iskontoOrani: 0,
//       },
//       {
//         supplierId: 102,
//         supplierCode: "C-002",
//         supplierName: "Metras Yazılım A.Ş.",
//         processId: 5002,
//         requestId: 9002,
//         teklifNo: "TK-2026-002",
//         teklifMiktari: 2,
//         unitPrice: 27500.75,
//         total: 55001.5,
//         quoteTerminDate: "2026-06-02",
//       },
//       {
//         supplierId: 103,
//         supplierCode: "C-003",
//         supplierName: "Lumiona Bilişim Sistemleri A.Ş.",
//         processId: 5003,
//         requestId: 9003,
//         teklifNo: "TK-2026-003",
//         teklifMiktari: 1,
//         unitPrice: 29000.25,
//         total: 29000.25,
//         quoteTerminDate: "2026-06-03",
//       },
//     ],
//   },
//   {
//     id: 2,
//     material: "Ofis Yazılımı Yıllık Kullanıcı Lisansı",
//     code: "IT-SW-OFF-ANN",
//     unit: "adet",
//     quantity: 5,
//     requestTerminDate: "",
//     vatRate: 20,
//     quotes: [
//       {
//         supplierId: 101,
//         supplierCode: "C-001",
//         supplierName: "Alpheron Teknoloji Ltd. Şti.",
//         processId: 5011,
//         requestId: 9011,
//         teklifNo: "TK-2026-011",
//         teklifMiktari: 5,
//         unitPrice: 2000.5,
//         total: 10002.5,
//         quoteTerminDate: "",
//       },
//       {
//         supplierId: 102,
//         supplierCode: "C-002",
//         supplierName: "Metras Yazılım A.Ş.",
//         processId: 5012,
//         requestId: 9012,
//         teklifNo: "TK-2026-012",
//         teklifMiktari: 4,
//         unitPrice: 2200.25,
//         total: 8801.0,
//         quoteTerminDate: "",
//       },
//       {
//         supplierId: 103,
//         supplierCode: "C-003",
//         supplierName: "Lumiona Bilişim Sistemleri A.Ş.",
//         processId: 5013,
//         requestId: 9013,
//         teklifNo: "TK-2026-013",
//         teklifMiktari: 5,
//         unitPrice: 2400.75,
//         total: 12003.75,
//         quoteTerminDate: "",
//       },
//     ],
//   },
//   {
//     id: 3,
//     material: "Dijital Reklam ve Tanıtım Hizmeti (1 Ay)",
//     code: "MKT-SRV-DIV-ADV",
//     unit: "hizmet",
//     quantity: 1,
//     requestTerminDate: "2026-04-30",
//     vatRate: "10",
//     quotes: [
//       {
//         supplierId: 101,
//         supplierCode: "C-001",
//         supplierName: "Alpheron Teknoloji Ltd. Şti.",
//         processId: 5021,
//         requestId: 9021,
//         teklifNo: "TK-2026-021",
//         teklifMiktari: 1,
//         unitPrice: 20000.5,
//         total: 20000.5,
//         quoteTerminDate: "2026-05-10",
//       },
//       {
//         supplierId: 102,
//         supplierCode: "C-002",
//         supplierName: "Metras Yazılım A.Ş.",
//         processId: 5022,
//         requestId: 9022,
//         teklifNo: "TK-2026-022",
//         teklifMiktari: 1,
//         unitPrice: 17500.25,
//         total: 17500.25,
//         quoteTerminDate: "2026-05-12",
//       },
//       {
//         supplierId: 103,
//         supplierCode: "C-003",
//         supplierName: "Lumiona Bilişim Sistemleri A.Ş.",
//         processId: 5023,
//         requestId: 9023,
//         teklifNo: "TK-2026-023",
//         teklifMiktari: 1,
//         unitPrice: 18500.75,
//         total: 18500.75,
//         quoteTerminDate: "2026-05-11",
//       },
//     ],
//   },
// ];
