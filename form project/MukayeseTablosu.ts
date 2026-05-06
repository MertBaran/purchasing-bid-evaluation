export interface Currency {
  symbol: string;
  rate: number;
  /** Kur geçerlilik tarihi (ISO `YYYY-MM-DD`); gösterimde (GG.AA.YYYY tarihli) */
  rateDate?: string;
}

export interface Quote {
  supplierId: number;
  supplierCode: string;
  supplierName: string;
  processId: number;
  requestId: number;
  teklifNo: string;
  teklifMiktari: number;
  unitPrice: number;
  total: number;
  quoteTerminDate?: string;
  /** PDF’de öncelikli cari kodu; yoksa `supplierCode` kullanılır */
  cariKodu?: string;
  /** PDF “Teklif No”; yoksa `teklifNo` veya `TT-{kalemId}-{firmaId}` */
  teklifTalepNo?: string;
  /** Firmaya uygulanan iskonto yüzdesi (örn. 5 = %5); export’ta kullanılır */
  iskontoOrani?: number;
  /** GetMukayeseFirmalar `CariDocumentId` — cari kartı formu */
  cariDocumentId?: number;
  /** GetMukayeseQuotes `DocumentId` — teklif verme formu dokümanı */
  documentId?: number;
}

export interface Item {
  id: number;
  material: string;
  code: string;
  unit: string;
  quantity: number;
  requestTerminDate?: string;
  vatRate?: string | number;
  quotes: Quote[];
  /** GetMukayeseQuotes `ItemMatchId` — malzeme kartı `openForm({ documentId })` */
  materialDocumentId?: number;

  teklifFormId?: string | number;
  teklifVermeFormId?: string | number;
  teklifIstemeFormId?: string | number;
  talepFormId?: string | number;
  /** PDF “Talep No(lar)” tek metin */
  requestNumbers?: string;
  /** Birden fazla talep no (API önceliği) */
  requestNumbersList?: string[];
  /** PDF malzeme kartı gerekçesi */
  justification?: string;
  itemType?: string;
  mainGroup?: string;
  subGroup?: string;
  brand?: string;
  model?: string;
  kikArticle?: string;
}

export interface ExportQuote {
  supplierId: number;
  supplierName: string;
  teklifMiktari: number;
  unitPrice: number;
  total: number;
  isMin: boolean;
  isMax: boolean;
  /** Yoksa PDF’de teklif miktarı kullanılır */
  alinacakMiktar?: number;
  /** Birim fiyat × alınacak (ham para birimi) */
  lineTotalAdjusted: number;
  quoteTerminDate?: string;
  cariKodu?: string;
  teklifTalepNo?: string;
  /** Firmaya uygulanan iskonto yüzdesi; PDF/Word/özet Excel */
  iskontoOrani?: number;
}

/** Çoklu firma seçimi — sunucu doğrulaması ile aynı yapı */
export interface SupplierAllocation {
  supplierId: number;
  alinacakMiktar: number;
}

export interface ExportItem {
  material: string;
  code: string;
  quantity: number;
  unit: string;
  itemId: number;
  selectedSupplierId: number | null;
  /** İki veya daha fazla seçimde dolu; tek seçimde yalnızca selectedSupplierId kullanılır */
  supplierAllocations?: SupplierAllocation[];
  requestTerminDate?: string;
  vatRate?: string;
  quotes: ExportQuote[];
  requestNumbers?: string;
  requestNumbersList?: string[];
  justification?: string;
  itemType?: string;
  mainGroup?: string;
  subGroup?: string;
  brand?: string;
  model?: string;
  kikArticle?: string;
}

export interface ExportData {
  currency: string;
  currencySymbol: string;
  items: ExportItem[];
  totals: number[];
  minTotal: number;
  maxTotal: number;
  selectedItems: Record<number, number>;
  /** PDF özet: seçilen teklif satırlarının toplamı */
  selectedTotal: number;
  teklifGrupNo?: string;
  documentDate?: string;
  /** Karar özeti PDF sonu */
  kararSonucu?: string;
  /** TRY dışı: döviz kuru satış + tarih */
  currencyExchangeRateNote?: string;
  /** İstemci bayrağı (export payload); sunucu talep toplamı doğrulaması yapmaz. */
  capAlinacakSumAtTalep?: boolean;
}

export type MukayeseViewMode = "column" | "row" | "card";

/** `onSelectionChange` ile dönen tek satır: hangi kalemde hangi firma seçildi */
export interface MukayeseSelectionDetail {
  itemId: number;
  material: string;
  code: string;
  supplierId: number;
  supplierCode: string;
  supplierName: string;
  /** API `TeklifNo` → `Quote.teklifNo` (PDF’deki `teklifTalepNo` birleşimi kullanılmaz) */
  teklifNo: string;
  /** API `DocumentId` → `Quote.documentId` (teklif verme; grid `TeklifVermeDocumentId`) */
  teklifVermeDocumentId?: number;
  /** Seçilen teklifin toplamı (tablodaki aktif para birimine göre) */
  quoteTotal: number;
  /** Birim fiyat (aktif para birimine göre; `formatPrice` ile aynı temel) */
  unitPriceDisplay: number;
  /** Seçilen teklif satırı için alınacak miktar */
  alinacakMiktar: number;
  /** Alınacak miktar — tablodaki `formatQtyForItem` ile aynı metin */
  alinacakText: string;
  /** Birim fiyat — tablodaki `formatPrice` ile aynı metin */
  birimFiyatText: string;
  /** Satır toplamı — tablodaki `formatPrice` ile aynı metin */
  toplamTutarText: string;
}

/**
 * Tab değişimi / yeniden DOMReady sonrası seçimleri geri yüklemek için anlık görüntü.
 * `getSelectionState` / `applySelectionState` ile kullanılır.
 */
export interface MukayeseTablosuSelectionState {
  selectedSupplierIdsByItem: Record<number, number[]>;
  siparisQtyByQuote: Record<string, number>;
  currentCurrency: string;
}

/** Kalem içinde tedarikçi id ile teklif satırı (DOM string / API number uyumu) */
export function findQuoteBySupplierId(
  item: Item,
  supplierId: number | null,
): Quote | undefined {
  if (supplierId == null) return undefined;
  const sid = Number(supplierId);
  if (Number.isNaN(sid)) return undefined;
  return item.quotes.find((q) => Number(q.supplierId) === sid);
}

/** Form before save vb. için: teklifli kalemlerde firma seçimi tam mı */
export interface MukayeseSelectionCompletenessResult {
  /** En az bir teklifi olan her kalemde geçerli bir firma seçilmiş mi */
  isComplete: boolean;
  /** Teklifi var ama seçim yok veya seçilen id bu kalemin tekliflerinde yok */
  missingItemIds: number[];
  missingItems: Array<{ itemId: number; material: string; code: string }>;
  /** Teklifi olmayan kalemler (firma seçilemez; ayrı iş kuralı gerekebilir) */
  itemsWithoutQuotes: Array<{ itemId: number; material: string; code: string }>;
  summary: {
    totalItems: number;
    itemsWithQuotes: number;
    itemsWithValidSelection: number;
  };
}

/**
 * CSP form before save veya özel doğrulama: `items` + `selectedItems` ile seçim bütünlüğü.
 * `MukayeseTablosu.validateSelectionCompleteness()` bu fonksiyonu sınıf durumuyla çağırır.
 */
export function evaluateMukayeseSelectionCompleteness(
  items: Item[],
  selectedSupplierIdsByItem: Record<number, number[]>,
): MukayeseSelectionCompletenessResult {
  const missingItems: Array<{
    itemId: number;
    material: string;
    code: string;
  }> = [];
  const missingItemIds: number[] = [];
  const itemsWithoutQuotes: Array<{
    itemId: number;
    material: string;
    code: string;
  }> = [];

  for (const item of items) {
    const row = {
      itemId: item.id,
      material: item.material,
      code: item.code,
    };
    if (!item.quotes || item.quotes.length === 0) {
      itemsWithoutQuotes.push(row);
      continue;
    }
    const ids = selectedSupplierIdsByItem[item.id] ?? [];
    if (ids.length === 0) {
      missingItems.push(row);
      missingItemIds.push(item.id);
      continue;
    }
    const allValid = ids.every((sid) => findQuoteBySupplierId(item, sid));
    if (!allValid) {
      missingItems.push(row);
      missingItemIds.push(item.id);
    }
  }

  const itemsWithQuotes = items.filter(
    (i) => i.quotes && i.quotes.length > 0,
  ).length;
  const itemsWithValidSelection = items.filter((i) => {
    if (!i.quotes || i.quotes.length === 0) return false;
    const ids = selectedSupplierIdsByItem[i.id] ?? [];
    return ids.length > 0 && ids.every((sid) => findQuoteBySupplierId(i, sid));
  }).length;

  return {
    isComplete: missingItemIds.length === 0,
    missingItemIds,
    missingItems,
    itemsWithoutQuotes,
    summary: {
      totalItems: items.length,
      itemsWithQuotes,
      itemsWithValidSelection,
    },
  };
}

/** PDF / seçim özeti: önce `teklifTalepNo` (örn. TKFV…), yoksa API `TeklifNo` */
export function exportTeklifTalepNoForPdf(quote: Quote): string {
  if (quote.teklifTalepNo != null && quote.teklifTalepNo.trim() !== "") {
    return quote.teklifTalepNo.trim();
  }
  if (quote.teklifNo != null && quote.teklifNo.trim() !== "") {
    return quote.teklifNo.trim();
  }
  return "";
}

/** PDF export: yalnızca teklif satırındaki alanlar; boşsa sunucu “—” gösterir */
function exportCariKoduForPdf(quote: Quote): string {
  if (quote.cariKodu != null && quote.cariKodu.trim() !== "") {
    return quote.cariKodu.trim();
  }
  if (quote.supplierCode != null && quote.supplierCode.trim() !== "") {
    return quote.supplierCode.trim();
  }
  return "";
}

/** Malzeme bloğu + firma başına alt sütun sayısı (Teklif No yok; tasarım CSS ile uyumlu) */
const LEFT_COL_COUNT = 7;

/**
 * Form (`TeklifDegerlendirme` vb.) `new MukayeseTablosu(form, items, flags)` ile geçirir.
 * `enableAlinacakMiktarInput === false` iken diğer iki bayrak etkisiz sayılır.
 */
export type MukayeseTablosuFeatureFlags = {
  /** `true`: Alınacak sütunu ve input; `false`: satır tutarı teklif miktarı × birim fiyat. */
  enableAlinacakMiktarInput?: boolean;
  /** Yalnız alınacak açıkken anlamlı. Birden fazla firma seçimi (Alınacak her seçim için ayrı). */
  enableMultiSupplierSelection?: boolean;
  /** Açıksa `applySiparisClampsForItem` ek istemci sıkıştırması (talep toplamı sunucuda kontrol edilmez). */
  capAlinacakSumAtTalep?: boolean;
};

export const DEFAULT_MUKAYESE_TABLOSU_FLAGS: Required<MukayeseTablosuFeatureFlags> =
  {
    enableAlinacakMiktarInput: true,
    enableMultiSupplierSelection: true,
    capAlinacakSumAtTalep: false,
  };

const COLUMN_STICKY_STORAGE_KEY = "qct-mukayese-column-sticky";

/** Satır görünümü colgroup — resize/render’da yeniden tahsis edilmez */
const ROW_COL_WIDTHS_WITH_ALINACAK = [
  "3%",
  "14%",
  "8%",
  "5%",
  "6%",
  "8%",
  "5%",
  "11%",
  "6%",
  "6%",
  "8%",
  "8%",
  "7%",
  "5%",
] as const;
const ROW_COL_WIDTHS_NO_ALINACAK = [
  "3%",
  "14%",
  "8%",
  "5%",
  "6%",
  "8%",
  "5%",
  "16%",
  "7%",
  "8%",
  "8%",
  "7%",
  "5%",
] as const;

/** Tablet / telefon — bu genişlik ve altında satır görünümü (otomatik) */
const MOBILE_MAX_WIDTH = 1024;

/** TCMB satış (1 döviz = kaç TRY). Dahili `rate` = 1 / TRY_PER (TRY → döviz dönüşümü). */
const DEFAULT_FX_RATE_DATE = "2026-04-14";
const DEFAULT_TRY_PER_USD = 44.7278;
const DEFAULT_TRY_PER_EUR = 52.7229;
const DEFAULT_TRY_PER_GBP = 60.6833;

/** Şablonda buton yok; `renderCurrencySelectors` doldurur. `setCurrencies` ile değiştirilebilir. */
const DEFAULT_CURRENCIES: Record<string, Currency> = {
  TRY: { symbol: "₺", rate: 1 },
  USD: {
    symbol: "$",
    rate: 1 / DEFAULT_TRY_PER_USD,
    rateDate: DEFAULT_FX_RATE_DATE,
  },
  EUR: {
    symbol: "€",
    rate: 1 / DEFAULT_TRY_PER_EUR,
    rateDate: DEFAULT_FX_RATE_DATE,
  },
  GBP: {
    symbol: "£",
    rate: 1 / DEFAULT_TRY_PER_GBP,
    rateDate: DEFAULT_FX_RATE_DATE,
  },
};
const DEFAULT_CURRENCY_CODES = Object.keys(DEFAULT_CURRENCIES);

/** API / form tarafından: sıra korunur */
export type CurrencyOption = {
  code: string;
  symbol: string;
  rate: number;
  rateDate?: string;
};

export type CurrenciesInput = Record<string, Currency> | CurrencyOption[];

function extractMessageFromExportErrorPayload(data: unknown): string | null {
  if (typeof data === "string" && data.trim().length > 0) {
    return data.trim();
  }
  if (data != null && typeof data === "object") {
    const o = data as Record<string, unknown>;
    const m = o.result ?? o.message ?? o.title;
    if (typeof m === "string" && m.trim().length > 0) {
      let line = m.trim();
      const err = o.error;
      if (err != null && typeof err === "object") {
        const e = err as Record<string, unknown>;
        const t = typeof e.type === "string" ? e.type : "";
        const msg = typeof e.message === "string" ? e.message : "";
        if (t || msg) line = `${line} | ${t}: ${msg}`;
      }
      if (o.exportDiagnostics != null) {
        line = `${line} | [exportDiagnostics var — ayrıntı için konsoldaki tam yanıta bakın]`;
      }
      if (
        typeof o.exportDiagnosticsError === "string" &&
        o.exportDiagnosticsError
      ) {
        line = `${line} | diagnosticsError: ${o.exportDiagnosticsError}`;
      }
      return line;
    }
    const bareErr = o.error;
    if (bareErr != null && typeof bareErr === "object") {
      const e = bareErr as Record<string, unknown>;
      const t = typeof e.type === "string" ? e.type : "";
      const msg = typeof e.message === "string" ? e.message : "";
      if (t || msg) return `${t}: ${msg}`;
    }
  }
  return null;
}

function parseExportHttpClientError(
  error: unknown,
  formatLabel: string,
): Error {
  const e = error as {
    response?: { status?: number; data?: unknown };
    message?: string;
  };
  const status = e.response?.status;
  const rawData = e.response?.data;
  if (rawData != null && typeof rawData === "object") {
    console.error(
      `[Export ${formatLabel}] Tam sunucu JSON yanıtı (kopyalamak için):`,
      JSON.stringify(rawData, null, 2),
    );
  }
  const extracted = extractMessageFromExportErrorPayload(rawData);
  if (extracted != null) {
    return new Error(
      `${formatLabel} oluşturma hatası (${status ?? "?"}): ${extracted}`,
    );
  }
  return new Error(
    `API bağlantı hatası: ${e.message ?? String(error)}. TeklifDegerlendirme endpoint'inin erişilebilir olduğundan emin olun.`,
  );
}

function extractMessageFromExportErrorBodyText(bodyText: string): string {
  const t = bodyText.trim();
  if (t.startsWith("{")) {
    try {
      const parsed = JSON.parse(t) as unknown;
      const extracted = extractMessageFromExportErrorPayload(parsed);
      if (extracted != null) {
        return extracted;
      }
    } catch {}
  }
  return t;
}

function logExportErrorResponseBodyForCopy(bodyText: string): void {
  const t = bodyText.trim();
  if (!t.startsWith("{")) return;
  try {
    const parsed = JSON.parse(t) as unknown;
    if (parsed != null && typeof parsed === "object") {
      console.error(
        "[Export] Tam sunucu JSON yanıtı (response.ok false, kopyalamak için):",
        JSON.stringify(parsed, null, 2),
      );
    }
  } catch {
    /* ignore */
  }
}

function unwrapFormFetchData(raw: unknown): unknown {
  if (raw != null && typeof raw === "object" && "data" in raw) {
    const d = (raw as { data?: unknown }).data;
    if (d !== undefined) return d;
  }
  return raw;
}

function unwrapExportDebugEnvelope(raw: unknown): unknown {
  const d = unwrapFormFetchData(raw);
  if (d == null || typeof d !== "object") return d;
  const o = d as Record<string, unknown>;
  const r = o.result;
  if (r == null || typeof r !== "object") return d;
  const mid = r as Record<string, unknown>;
  const deep = mid.result;
  if (
    deep != null &&
    typeof deep === "object" &&
    typeof (deep as Record<string, unknown>).validationOk === "boolean"
  ) {
    return {
      success: mid.success ?? o.success ?? true,
      result: deep,
    };
  }
  if (
    typeof (mid as Record<string, unknown>).requestNull === "boolean" &&
    typeof mid.validationOk === "boolean"
  ) {
    return { success: o.success ?? true, result: r };
  }
  return d;
}

const MIME_PDF = "application/pdf";
const MIME_XLSX =
  "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
const MIME_DOCX =
  "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

function base64ToBlob(base64: string, mimeType: string): Blob {
  const binary = atob(base64);
  const len = binary.length;
  const bytes = new Uint8Array(len);
  for (let i = 0; i < len; i++) bytes[i] = binary.charCodeAt(i);
  return new Blob([bytes], { type: mimeType });
}

/** Export*Base64 yanıtından pdfBase64 veya fileBase64 alanını çıkarır (result sarmalaması dahil). */
function extractFileBase64FromJsonEnvelope(
  raw: unknown,
  fieldName: "pdfBase64" | "fileBase64",
): string | null {
  let d = unwrapFormFetchData(raw);
  for (let depth = 0; depth < 6; depth++) {
    if (d == null || typeof d !== "object") return null;
    const o = d as Record<string, unknown>;
    const r = o.result;
    if (r != null && typeof r === "object") {
      const rr = r as Record<string, unknown>;
      const b64 = rr[fieldName];
      if (typeof b64 === "string" && b64.length > 0) return b64;
      d = r;
      continue;
    }
    return null;
  }
  return null;
}

export class MukayeseTablosu {
  private currencies: Record<string, Currency> = { ...DEFAULT_CURRENCIES };
  private currencyCodes: string[] = [...DEFAULT_CURRENCY_CODES];

  private currentCurrency: string = "TRY";
  /** Kalem başına seçili firma id listesi (benzersiz) */
  private selectedSupplierIdsByItem: Record<number, number[]> = {};
  private root?: HTMLElement;
  private viewMode: MukayeseViewMode = "column";
  private contextMenuItemId: number | null = null;
  private contextMenuSupplierId: number | null = null;
  /** `${itemId}-${supplierId}` → alınacak miktar (≤ teklif miktarı) */
  private siparisQtyByQuote: Record<string, number> = {};
  private suppliers: {
    supplierId: number;
    supplierCode?: string;
    supplierName: string;
    cariDocumentId?: number;
  }[] = [];

  /** `getSuppliers()` sonucu — render içinde onlarca kez çağrılabilir */
  private supplierListCache:
    | {
        supplierId: number;
        supplierCode?: string;
        supplierName: string;
        cariDocumentId?: number;
      }[]
    | null = null;

  /** Kolon görünümü — masaüstünde malzeme sticky (sessionStorage ile hatırlanır) */
  private columnStickyEnabled = true;

  private firmColumnHoverCurrent: {
    tr: HTMLTableRowElement;
    id: string;
  } | null = null;

  private cardFirmHoverCurrent: {
    itemCard: HTMLElement;
    id: string;
  } | null = null;

  /** Son resize’ta dar ekran mıydı? (≤MOBILE_MAX_WIDTH) — eşik geçişinde görünüm güncellenir */
  private lastBreakpointWasMobile = false;

  private resizeRaf = 0;

  private mobileCardsRibbonResizeObserver: ResizeObserver | null = null;

  private cardRibbonScrollRaf = 0;

  private onWindowScrollForCardRibbon = (): void => {
    if (this.viewMode !== "card") return;
    if (this.cardRibbonScrollRaf) return;
    this.cardRibbonScrollRaf = requestAnimationFrame(() => {
      this.cardRibbonScrollRaf = 0;
      this.syncCardOfferRibbons();
    });
  };

  private readonly enableAlinacakMiktarInput: boolean;
  private readonly enableMultiSupplierSelection: boolean;
  private readonly capAlinacakSumAtTalep: boolean;

  private get supplierSubcolCount(): number {
    return this.enableAlinacakMiktarInput ? 6 : 5;
  }

  private get rowViewQuoteColCount(): number {
    return this.enableAlinacakMiktarInput ? 7 : 6;
  }

  constructor(
    private form: any,
    private items: Item[] = [],
    flags?: MukayeseTablosuFeatureFlags,
  ) {
    const f = { ...DEFAULT_MUKAYESE_TABLOSU_FLAGS, ...flags };
    this.enableAlinacakMiktarInput = f.enableAlinacakMiktarInput;
    this.enableMultiSupplierSelection =
      this.enableAlinacakMiktarInput && f.enableMultiSupplierSelection;
    this.capAlinacakSumAtTalep =
      this.enableAlinacakMiktarInput &&
      this.enableMultiSupplierSelection &&
      f.capAlinacakSumAtTalep;
  }

  public onSelectionChange?: (
    selections: MukayeseSelectionDetail[],
    selectedTotal: number,
    currency: string,
  ) => void | Promise<void>;

  public onOpenTeklifForm?: (
    item: Item | null,
    supplierId: number | null,
  ) => void | Promise<void>;

  public onOpenMalzemeCard?: (item: Item | null) => void | Promise<void>;

  public onOpenCariCard?: (
    item: Item | null,
    supplierId: number | null,
  ) => void | Promise<void>;

  public onOpenTalepForm?: (item: Item | null) => void | Promise<void>;

  public onExport?: (data: ExportData) => Promise<void> | void;
  public onStartOrderProcess?: (data: ExportData) => Promise<void> | void;

  async initialize(document: Document): Promise<boolean> {
    const host = document.querySelector("#DOMMukayese") as HTMLElement | null;
    if (!host) return false;

    const html = await this.render();
    host.innerHTML = html;

    this.root = host.querySelector('[data-qct-root="1"]') as
      | HTMLElement
      | undefined;
    if (!this.root) return false;

    this.columnStickyEnabled = this.readColumnStickyPreference();

    if (typeof window !== "undefined") {
      this.lastBreakpointWasMobile = window.innerWidth <= MOBILE_MAX_WIDTH;
      if (this.lastBreakpointWasMobile) {
        this.viewMode = "card";
      }
    }

    window.addEventListener("resize", this.handleResize, { passive: true });
    window.addEventListener("scroll", this.onWindowScrollForCardRibbon, {
      passive: true,
      capture: true,
    });

    this.setRootStateAttributes();

    this.renderCurrencySelectors();
    this.attachEvents();
    this.renderHeader();
    this.renderTable();
    this.updateSelectedTotal();
    this.updateCurrencyButtons();
    this.updateViewModeButtons();
    this.syncHeaderDetailsOpen();
    this.syncCurrencyDetailsOpen();

    return true;
  }

  /** Seçim + alınacak + PB — form sekmesi yenilense bile geri yüklenebilir */
  public getSelectionState(): MukayeseTablosuSelectionState {
    const selectedSupplierIdsByItem: Record<number, number[]> = {};
    for (const k of Object.keys(this.selectedSupplierIdsByItem)) {
      const itemId = Number(k);
      const arr = this.selectedSupplierIdsByItem[itemId];
      if (arr && arr.length) selectedSupplierIdsByItem[itemId] = [...arr];
    }
    return {
      selectedSupplierIdsByItem,
      siparisQtyByQuote: { ...this.siparisQtyByQuote },
      currentCurrency: this.currentCurrency,
    };
  }

  /** Grid vb. kaynaklardan gelen PB kodu geçerli değilse geçerli varsayılanı döner */
  public resolveCurrencyCode(code: string | undefined | null): string {
    const c = String(code ?? "").trim();
    if (c && this.currencies[c]) return c;
    if (c && !this.currencies[c]) {
      const fallback = this.currencyCodes[0] ?? "TRY";
      try {
        window.alert(
          `Geçersiz para birimi kodu: "${c}". ${fallback} kullanılacak.`,
        );
      } catch {
        /* alert yok */
      }
      return fallback;
    }
    return this.currencyCodes[0] ?? "TRY";
  }

  /**
   * Aynı teklif grubu verisiyle yeniden `initialize` sonrası çağrılır.
   * Geçersiz kalem/firma anahtarları süzülür.
   */
  public applySelectionState(state: MukayeseTablosuSelectionState): void {
    const nextSel: Record<number, number[]> = {};
    for (const item of this.items) {
      const prev = state.selectedSupplierIdsByItem[item.id];
      if (!prev || !Array.isArray(prev) || prev.length === 0) continue;
      const valid = prev.filter((sid) =>
        item.quotes.some((q) => q.supplierId === sid),
      );
      if (valid.length) nextSel[item.id] = valid;
    }

    const nextQty: Record<string, number> = {};
    for (const [k, v] of Object.entries(state.siparisQtyByQuote)) {
      if (typeof v !== "number" || !Number.isFinite(v)) continue;
      const dash = k.indexOf("-");
      if (dash <= 0) continue;
      const itemId = Number(k.slice(0, dash));
      const supplierId = Number(k.slice(dash + 1));
      if (!Number.isFinite(itemId) || !Number.isFinite(supplierId)) continue;
      const item = this.items.find((i) => i.id === itemId);
      if (!item) continue;
      if (!item.quotes.some((q) => q.supplierId === supplierId)) continue;
      if (!nextSel[itemId]?.includes(supplierId)) continue;
      nextQty[k] = v;
    }

    this.selectedSupplierIdsByItem = nextSel;
    this.siparisQtyByQuote = nextQty;
    if (state.currentCurrency && this.currencies[state.currentCurrency]) {
      this.currentCurrency = state.currentCurrency;
    }
    if (!this.root) return;

    this.renderCurrencySelectors();
    this.updateCurrencyButtons();
    this.renderTable();
    this.updateSelectedTotal();
    this.updateViewModeButtons();
    this.syncHeaderDetailsOpen();
    this.syncCurrencyDetailsOpen();
  }

  private setRootStateAttributes(): void {
    if (!this.root) return;

    this.root.setAttribute("data-view-mode", this.viewMode);

    const table = this.root.querySelector(".qct-table");
    if (table) {
      table.setAttribute("data-table-view", this.viewMode);
    }

    if (
      typeof window !== "undefined" &&
      window.innerWidth <= MOBILE_MAX_WIDTH
    ) {
      this.root.setAttribute("data-mobile", "1");
    } else {
      this.root.setAttribute("data-mobile", "0");
    }

    this.syncDocumentRowViewClass();
    this.syncEmbedClass();
    this.syncColumnStickyState();
  }

  private readColumnStickyPreference(): boolean {
    try {
      const v = sessionStorage.getItem(COLUMN_STICKY_STORAGE_KEY);
      if (v === "0") return false;
      if (v === "1") return true;
    } catch {
      console.error("error");
    }
    return true;
  }

  private syncColumnStickyState(): void {
    if (!this.root) return;

    const mobile =
      typeof window !== "undefined" && window.innerWidth <= MOBILE_MAX_WIDTH;

    if (this.viewMode !== "column" || mobile) {
      this.root.classList.remove("qct-column-sticky-off");
      return;
    }

    this.root.classList.toggle(
      "qct-column-sticky-off",
      !this.columnStickyEnabled,
    );
  }

  private toggleColumnSticky(): void {
    this.columnStickyEnabled = !this.columnStickyEnabled;
    try {
      sessionStorage.setItem(
        COLUMN_STICKY_STORAGE_KEY,
        this.columnStickyEnabled ? "1" : "0",
      );
    } catch {
      console.error("error");
    }
    this.syncColumnStickyState();
  }

  private syncDocumentRowViewClass(): void {
    if (typeof document === "undefined") return;
    const isRow = this.viewMode === "row" || this.viewMode === "card";

    if (document.body.classList.contains("qct-page")) {
      document.documentElement.classList.toggle("qct-row-view", isRow);
      document.body.classList.toggle("qct-row-view", isRow);
    } else {
      document.documentElement.classList.remove("qct-row-view");
      document.body.classList.remove("qct-row-view");
    }
  }

  /** Gömülü çalışma: kökte `.qct-embed` — `styles.css` (form projesi) yükseklik zinciri */
  private syncEmbedClass(): void {
    if (!this.root) return;
    if (document.body.classList.contains("qct-page")) {
      this.root.classList.remove("qct-embed");
    } else {
      this.root.classList.add("qct-embed");
    }
  }

  private handleResize = (): void => {
    if (typeof window === "undefined") return;
    if (this.resizeRaf) cancelAnimationFrame(this.resizeRaf);
    this.resizeRaf = requestAnimationFrame(() => {
      this.resizeRaf = 0;
      const mobile = window.innerWidth <= MOBILE_MAX_WIDTH;
      if (mobile && !this.lastBreakpointWasMobile) {
        this.setViewMode("card");
      } else if (!mobile && this.lastBreakpointWasMobile) {
        this.setViewMode("column");
      }
      this.lastBreakpointWasMobile = mobile;

      this.setRootStateAttributes();
      this.syncRowColgroup();
      this.syncHeaderDetailsOpen();
      this.syncCurrencyDetailsOpen();
      this.updateCurrencyRateDisplay();
      requestAnimationFrame(() => {
        this.fitAllSiparisInputs(this.root);
        this.syncCardOfferRibbons();
      });
    });
  };

  /** Dar ekranda üst işlem paneli kapalı; genişte açık */
  private syncHeaderDetailsOpen(): void {
    if (!this.root || typeof window === "undefined") return;
    const details = this.root.querySelector(
      ".qct-header-details",
    ) as HTMLDetailsElement | null;
    if (!details) return;
    details.open = window.innerWidth > MOBILE_MAX_WIDTH;
  }

  /** Dar ekranda para birimi seçimi kapalı; genişte açık */
  private syncCurrencyDetailsOpen(): void {
    if (!this.root || typeof window === "undefined") return;
    const details = this.root.querySelector(
      ".qct-currency-details",
    ) as HTMLDetailsElement | null;
    if (!details) return;
    details.open = window.innerWidth > MOBILE_MAX_WIDTH;
  }

  /**
   * Satır görünümü + geniş ekran: table-layout:fixed için <colgroup> ile sütun oranları (malzeme ~%22, firma ~%15).
   * Dar ekranda colgroup yok — mobil CSS’teki min/max genişlikler geçerli kalır.
   */
  private syncRowColgroup(): void {
    if (!this.root) return;
    const table = this.root.querySelector("table.qct-table") as
      | HTMLTableElement
      | undefined;
    if (!table) return;

    table.querySelector("colgroup.qct-row-cols")?.remove();

    if (this.viewMode !== "row") return;

    const desktop =
      typeof window !== "undefined" && window.innerWidth > MOBILE_MAX_WIDTH;
    if (!desktop) return;

    const cg = document.createElement("colgroup");
    cg.className = "qct-row-cols";
    const rowColWidths = this.enableAlinacakMiktarInput
      ? ROW_COL_WIDTHS_WITH_ALINACAK
      : ROW_COL_WIDTHS_NO_ALINACAK;
    cg.innerHTML = rowColWidths
      .map((w) => `<col style="width:${w}" />`)
      .join("");
    const thead = table.querySelector("thead");
    if (thead) {
      table.insertBefore(cg, thead);
    } else {
      table.insertBefore(cg, table.firstChild);
    }
  }

  private e(v: any): string {
    return String(v ?? "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;")
      .replace(/'/g, "&#39;");
  }

  private formatDateDisplay(iso?: string): string {
    if (!iso) return "-";
    const d = new Date(String(iso).includes("T") ? iso : `${iso}T12:00:00`);
    if (Number.isNaN(d.getTime())) return this.e(String(iso));
    return d.toLocaleDateString("tr-TR");
  }

  /**
   * `formatDateDisplay` ile uyumlu: tam ISO (içinde `T` var) olduğu gibi parse edilir;
   * sadece tarih (`YYYY-MM-DD`) ise öğlen eklenir. DD.MM.YYYY desteklenir.
   */
  private parseDateForCompare(raw?: string | null): number | null {
    if (raw == null) return null;
    const s = String(raw).trim();
    if (!s) return null;

    let d = new Date(s.includes("T") ? s : `${s}T12:00:00`);
    if (!Number.isNaN(d.getTime())) return d.getTime();

    const m = s.match(/^(\d{1,2})\.(\d{1,2})\.(\d{4})$/);
    if (m) {
      const day = Number(m[1]);
      const month = Number(m[2]) - 1;
      const year = Number(m[3]);
      d = new Date(year, month, day, 12, 0, 0, 0);
      if (!Number.isNaN(d.getTime())) return d.getTime();
    }

    return null;
  }

  /** Yerel takvim günü (YYYY×10000 + MM×100 + DD) — saat yok sayılır */
  private localCalendarDayKey(ms: number): number {
    const d = new Date(ms);
    return d.getFullYear() * 10000 + (d.getMonth() + 1) * 100 + d.getDate();
  }

  private formatKdvDisplay(v?: string | number): string {
    if (v === undefined || v === null || v === "") return "-";
    if (typeof v === "number") return `%${v}`;
    return String(v);
  }

  /** PDF/Word ile aynı: boş → "—" */
  private displayMetaField(value?: string | null): string {
    const s = value == null ? "" : String(value).trim();
    return s === "" ? "—" : s;
  }

  /** Kart görünümü malzeme bilgisi: `ETİKET: değer` (örn. İSTENEN TESLİM: 13.04.2026) */
  private cardItemMetaColonLine(label: string, valueEscaped: string): string {
    return `<div class="qct-item-card__meta-row qct-item-card__meta-row--colon"><span class="qct-item-card__meta-k">${this.e(label)}</span>: ${valueEscaped}</div>`;
  }

  private cardItemMetaExtraRow(
    label: string,
    value: string | undefined,
  ): string {
    return this.cardItemMetaColonLine(
      label,
      this.e(this.displayMetaField(value)),
    );
  }

  private siparisQuoteKey(itemId: number, supplierId: number): string {
    return `${itemId}-${supplierId}`;
  }

  private getSelectedSupplierIds(itemId: number): number[] {
    return this.selectedSupplierIdsByItem[itemId] ?? [];
  }

  private isQuoteSelected(itemId: number, supplierId: number): boolean {
    return this.getSelectedSupplierIds(itemId).includes(supplierId);
  }

  /** Alınacak üst sınırı: yalnızca bu firmanın teklif miktarı (talep miktarı ile kısıtlanmaz). */
  private maxAlinacakForQuote(_item: Item, quote: Quote): number {
    const teklif = quote.teklifMiktari;
    if (!Number.isFinite(teklif) || teklif <= 0) return 0;
    return teklif;
  }

  private applySiparisClampsForItem(itemId: number): void {
    if (
      !this.capAlinacakSumAtTalep ||
      !this.enableMultiSupplierSelection ||
      !this.enableAlinacakMiktarInput
    ) {
      return;
    }
    const item = this.items.find((i) => i.id === itemId);
    if (!item) return;
    for (const q of item.quotes) {
      if (!this.isQuoteSelected(item.id, q.supplierId)) continue;
      const k = this.siparisQuoteKey(itemId, q.supplierId);
      const v = this.siparisQtyByQuote[k];
      if (v === undefined || Number.isNaN(v)) continue;
      const minQ = this.minSiparisForQuote(q);
      const maxQ = this.maxAlinacakForQuote(item, q);
      const clamped = this.normalizeSiparisQtyClamped(item, v, minQ, maxQ);
      if (clamped !== v) {
        this.siparisQtyByQuote[k] = clamped;
        this.root
          ?.querySelectorAll<HTMLInputElement>(
            `.qct-siparis-input[data-item-id="${itemId}"][data-supplier-id="${q.supplierId}"]`,
          )
          .forEach((inp) => {
            inp.value = this.formatQtyForItem(item, clamped);
            this.fitSiparisInput(inp);
          });
      }
    }
  }

  private lineTotalAdjustedForExport(item: Item, quote: Quote): number {
    if (!this.isQuoteSelected(item.id, quote.supplierId)) {
      if (this.enableMultiSupplierSelection && this.enableAlinacakMiktarInput) {
        return 0;
      }
    }
    return this.lineTotalAdjusted(item, quote);
  }

  private minSiparisForQuote(quote: Quote): number {
    const max = quote.teklifMiktari;
    if (max <= 0) return 0;
    if (max < 1) return max;
    return 1;
  }

  private getEffectiveSiparisQty(item: Item, quote: Quote): number {
    const max = quote.teklifMiktari;
    if (max <= 0) return 0;
    if (!this.enableAlinacakMiktarInput) {
      return max;
    }
    if (!this.isQuoteSelected(item.id, quote.supplierId)) {
      return max;
    }
    const minQ = this.minSiparisForQuote(quote);
    const maxQ = this.maxAlinacakForQuote(item, quote);
    const k = this.siparisQuoteKey(item.id, quote.supplierId);
    const v = this.siparisQtyByQuote[k];
    if (v === undefined || Number.isNaN(v)) return maxQ;
    return this.normalizeSiparisQtyClamped(item, v, minQ, maxQ);
  }

  private lineTotalAdjusted(item: Item, quote: Quote): number {
    if (!this.enableAlinacakMiktarInput) {
      return quote.total;
    }
    if (!this.isQuoteSelected(item.id, quote.supplierId)) {
      return quote.total;
    }
    return quote.unitPrice * this.getEffectiveSiparisQty(item, quote);
  }

  private clearSiparisForItem(itemId: number): void {
    const item = this.items.find((i) => i.id === itemId);
    if (!item) return;
    for (const q of item.quotes) {
      delete this.siparisQtyByQuote[this.siparisQuoteKey(itemId, q.supplierId)];
    }
  }

  private getSiparisItem(inp: HTMLInputElement): Item | undefined {
    const itemId = Number(inp.getAttribute("data-item-id"));
    if (Number.isNaN(itemId)) return undefined;
    return this.items.find((i) => i.id === itemId);
  }

  private fitSiparisInput(inp: HTMLInputElement): void {
    inp.style.fontSize = "";
    if (inp.closest('table.qct-table[data-table-view="row"]') != null) {
      return;
    }
    if (inp.clientWidth <= 0) return;
    let px = parseFloat(getComputedStyle(inp).fontSize);
    if (Number.isNaN(px)) px = 13;
    const minPx = 9;
    const maxIt = 100;
    let i = 0;
    inp.style.fontSize = `${px}px`;
    while (inp.scrollWidth > inp.clientWidth && px > minPx && i < maxIt) {
      px -= 0.5;
      inp.style.fontSize = `${px}px`;
      i++;
    }
  }

  private fitAllSiparisInputs(root: ParentNode | null | undefined): void {
    if (!this.enableAlinacakMiktarInput || !root) return;
    root
      .querySelectorAll<HTMLInputElement>(".qct-siparis-input:not(:disabled)")
      .forEach((el) => {
        this.fitSiparisInput(el);
      });
  }

  private siparisInputHtml(item: Item, quote: Quote): string {
    if (!this.isQuoteSelected(item.id, quote.supplierId)) {
      return `<input type="text" class="qct-siparis-input qct-siparis-input--idle" value="—" disabled tabindex="-1" title="Bu kalemi bu firmadan almak için satırı seçin" />`;
    }
    const max = quote.teklifMiktari;
    const minQ = this.minSiparisForQuote(quote);
    const eff = this.getEffectiveSiparisQty(item, quote);
    const maxAttr = Number.isFinite(max) ? String(max) : "0";
    const minAttr = Number.isFinite(minQ) ? String(minQ) : "0";
    const val = this.e(this.formatQtyForItem(item, eff));
    const im = this.itemQuantityHasFractionalPart(item) ? "decimal" : "numeric";
    const titleHint = this.itemQuantityHasFractionalPart(item)
      ? `Alınacak miktar (${minAttr}–${maxAttr}, teklif miktarını aşamaz)`
      : `Alınacak miktar — tam sayı (${minAttr}–${maxAttr}, teklif miktarını aşamaz)`;
    return `<input type="text" class="qct-siparis-input" data-action="siparis-qty" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}" inputmode="${im}" autocomplete="off" spellcheck="false" data-min="${minAttr}" data-max="${maxAttr}" value="${val}" title="${this.e(titleHint)}" />`;
  }

  private refreshQuoteTotalsUi(itemId: number, supplierId: number): void {
    const item = this.items.find((i) => i.id === itemId);
    const quote = item?.quotes.find((q) => q.supplierId === supplierId);
    if (!item || !quote || !this.root) return;
    const html = this.moneyCellHtml(this.lineTotalAdjusted(item, quote));
    this.root
      .querySelectorAll(
        `td.qct-col-total[data-item-id="${itemId}"][data-supplier-id="${supplierId}"]`,
      )
      .forEach((el) => {
        (el as HTMLElement).innerHTML = html;
      });
    this.root
      .querySelectorAll(
        `.qct-quote-row[data-item-id="${itemId}"][data-supplier-id="${supplierId}"] .qct-quote-stat__val--total`,
      )
      .forEach((el) => {
        (el as HTMLElement).innerHTML = html;
      });
  }

  private onSiparisInput(inp: HTMLInputElement): void {
    const itemId = Number(inp.getAttribute("data-item-id"));
    const supplierId = Number(inp.getAttribute("data-supplier-id"));
    const item = this.items.find((i) => i.id === itemId);
    const quote = item?.quotes.find((q) => q.supplierId === supplierId);
    if (!item || !quote) return;
    const max = this.maxAlinacakForQuote(item, quote);
    const minQ = this.minSiparisForQuote(quote);
    const parsed = this.parseSiparisQtyFromText(inp.value, max, minQ, item);
    if (parsed === null) {
      this.updateSelectedTotal();
      return;
    }
    this.siparisQtyByQuote[this.siparisQuoteKey(itemId, supplierId)] = parsed;
    if (!this.itemQuantityHasFractionalPart(item)) {
      const display = this.formatQtyForItem(item, parsed);
      if (inp.value !== display) {
        inp.value = display;
      }
    }
    this.fitSiparisInput(inp);
    this.refreshQuoteTotalsUi(itemId, supplierId);
    this.updateSelectedTotal();
  }

  private onSiparisBlur(inp: HTMLInputElement): void {
    const itemId = Number(inp.getAttribute("data-item-id"));
    const supplierId = Number(inp.getAttribute("data-supplier-id"));
    const item = this.items.find((i) => i.id === itemId);
    const quote = item?.quotes.find((q) => q.supplierId === supplierId);
    if (!item || !quote) return;
    const max = this.maxAlinacakForQuote(item, quote);
    const minQ = this.minSiparisForQuote(quote);
    const parsed = this.parseSiparisQtyFromText(inp.value, max, minQ, item);
    const final =
      parsed === null
        ? this.normalizeSiparisQtyClamped(item, max, minQ, max)
        : parsed;
    this.siparisQtyByQuote[this.siparisQuoteKey(itemId, supplierId)] = final;
    inp.value = this.formatQtyForItem(item, final);
    this.fitSiparisInput(inp);
    this.applySiparisClampsForItem(itemId);
    for (const q of item.quotes) {
      this.refreshQuoteTotalsUi(itemId, q.supplierId);
    }
    this.updateSelectedTotal();
  }

  private siparisIncompleteZeroDecimal(t: string): boolean {
    const s = t.trim().replace(/\s/g, "");
    return /^0[.,]$/.test(s) || /^0[.,]\d+$/.test(s);
  }

  private siparisProposedTextAllowed(
    nextRaw: string,
    min: number,
    max: number,
    item: Item,
  ): boolean {
    const t = nextRaw.trim();
    if (t === "" || t === "." || t === ",") return true;
    if (/[^\d.,\s]/.test(t)) return false;
    if (!this.itemQuantityHasFractionalPart(item)) {
      if (/,/.test(t)) return false;
      const n = this.parseIntegerQtyInput(t);
      if (n !== null) {
        if (n < 0 || n > max) return false;
        if (n < min) {
          const target = this.formatQtyForItem(item, min);
          return target.startsWith(t);
        }
        return true;
      }
      return /^[\d.]*$/.test(t);
    }
    const n = parseFloat(t.replace(",", "."));
    if (Number.isNaN(n)) return true;
    if (n < 0 || n > max) return false;
    if (n === 0) {
      if (t === "0") return true;
      return this.siparisIncompleteZeroDecimal(t);
    }
    if (n < min) {
      const target = this.formatQtyForItem(item, min);
      return target.startsWith(t);
    }
    return true;
  }

  private getSiparisTeklifBounds(inp: HTMLInputElement): {
    min: number;
    max: number;
  } {
    const itemId = Number(inp.getAttribute("data-item-id"));
    const supplierId = Number(inp.getAttribute("data-supplier-id"));
    const item = this.items.find((i) => i.id === itemId);
    const quote = item?.quotes.find((q) => q.supplierId === supplierId);
    if (!item || !quote) return { min: Number.NaN, max: Number.NaN };
    const maxCap = this.maxAlinacakForQuote(item, quote);
    return {
      min: this.minSiparisForQuote(quote),
      max: maxCap,
    };
  }

  private onSiparisKeydown(ev: KeyboardEvent): void {
    const t = ev.target;
    if (!(t instanceof HTMLInputElement)) return;
    if (t.getAttribute("data-action") !== "siparis-qty") return;
    const item = this.getSiparisItem(t);
    const k = ev.key;
    if (item && !this.itemQuantityHasFractionalPart(item) && k === ",") {
      ev.preventDefault();
      return;
    }
    if (k === "-" || k === "e" || k === "E" || k === "+" || k === "Subtract") {
      ev.preventDefault();
      return;
    }
    if (
      k.length === 1 &&
      !/[\d.,]/.test(k) &&
      !ev.ctrlKey &&
      !ev.metaKey &&
      !ev.altKey
    ) {
      ev.preventDefault();
    }
  }

  private onSiparisBeforeInput(ev: Event): void {
    const e = ev as InputEvent;
    const t = ev.target;
    if (!(t instanceof HTMLInputElement)) return;
    if (t.getAttribute("data-action") !== "siparis-qty") return;
    const { min, max } = this.getSiparisTeklifBounds(t);
    if (!Number.isFinite(max) || !Number.isFinite(min)) return;

    const type = e.inputType;
    if (
      type !== "insertText" &&
      type !== "insertCompositionText" &&
      type !== "insertFromPaste"
    ) {
      return;
    }
    let insert = e.data ?? "";
    if (type === "insertFromPaste") {
      const clip = (e as InputEvent & { clipboardData?: DataTransfer | null })
        .clipboardData;
      insert = e.data ?? (clip ? clip.getData("text/plain") : "") ?? "";
    }
    const start = t.selectionStart ?? 0;
    const end = t.selectionEnd ?? 0;
    const nextRaw = t.value.slice(0, start) + insert + t.value.slice(end);
    const item = this.getSiparisItem(t);
    if (!item) return;
    if (!this.siparisProposedTextAllowed(nextRaw, min, max, item)) {
      ev.preventDefault();
    }
  }

  private selectedTotalForSupplier(supplierId: number): number {
    let sum = 0;
    for (const item of this.items) {
      if (this.isQuoteSelected(item.id, supplierId)) {
        const quote = item.quotes.find((q) => q.supplierId === supplierId);
        if (quote) sum += this.lineTotalAdjusted(item, quote);
      }
    }
    return sum;
  }

  /** GENEL TOPLAM satırı — bu firmaya ait tüm kalemlerde birim fiyat toplamı (seçimden bağımsız) */
  private unitPriceSumForSupplier(supplierId: number): number {
    let sum = 0;
    for (const item of this.items) {
      const quote = item.quotes.find((q) => q.supplierId === supplierId);
      if (quote) sum += quote.unitPrice;
    }
    return sum;
  }

  private async render(): Promise<string> {
    const baseUrl = this.form.fetch.BaseUrl.slice(0, -3) + "asset/";
    const endpoint = "Templates/MukayeseTable.html";
    const url = baseUrl + endpoint;

    const template = await fetch(url).then((r) => r.text());

    return template;
  }

  /** En az bir kaleme teklif vermiş tedarikçi id’leri (firma master’da olup teklifi yoksa kolon üretilmez) */
  private supplierIdsWithAtLeastOneQuote(): Set<number> {
    const ids = new Set<number>();
    for (const item of this.items) {
      for (const q of item.quotes) {
        ids.add(q.supplierId);
      }
    }
    return ids;
  }

  private getSuppliers(): {
    supplierId: number;
    supplierCode?: string;
    supplierName: string;
    cariDocumentId?: number;
  }[] {
    if (this.supplierListCache) return this.supplierListCache;

    const withQuotes = this.supplierIdsWithAtLeastOneQuote();

    if (this.suppliers.length) {
      const fromMaster = this.suppliers.filter((s) =>
        withQuotes.has(s.supplierId),
      );
      const covered = new Set(fromMaster.map((s) => s.supplierId));
      const extra: {
        supplierId: number;
        supplierCode?: string;
        supplierName: string;
        cariDocumentId?: number;
      }[] = [];
      for (const item of this.items) {
        for (const q of item.quotes) {
          if (covered.has(q.supplierId)) continue;
          covered.add(q.supplierId);
          extra.push({
            supplierId: q.supplierId,
            supplierCode: q.supplierCode,
            supplierName: q.supplierName,
            ...(q.cariDocumentId != null
              ? { cariDocumentId: q.cariDocumentId }
              : {}),
          });
        }
      }
      this.supplierListCache = [...fromMaster, ...extra].sort(
        (a, b) => a.supplierId - b.supplierId,
      );
      return this.supplierListCache;
    }

    const map = new Map<number, string>();

    this.items.forEach((item) => {
      item.quotes.forEach((quote) => {
        if (!map.has(quote.supplierId)) {
          map.set(quote.supplierId, quote.supplierName);
        }
      });
    });

    this.supplierListCache = Array.from(map.entries())
      .map(([supplierId, supplierName]) => ({ supplierId, supplierName }))
      .sort((a, b) => a.supplierId - b.supplierId);
    return this.supplierListCache;
  }

  public setSuppliers(
    suppliers: {
      supplierId: number;
      supplierCode?: string;
      supplierName: string;
      cariDocumentId?: number;
    }[],
  ): void {
    this.suppliers = suppliers || [];
    this.supplierListCache = null;
    this.renderHeader();
    this.renderTable();
  }

  private buildColumnModeHeader(): string {
    const suppliers = this.getSuppliers();
    const lastSupplierIdx = suppliers.length - 1;

    let row1 = `<tr class="qct-thead-row qct-thead-row-main">`;
    row1 += `<th class="qct-th qct-th-sticky-group" colspan="${LEFT_COL_COUNT}">Malzeme Detayı</th>`;
    suppliers.forEach((s, idx) => {
      const borderClass =
        idx === lastSupplierIdx ? "qct-th-supplier-last" : "qct-th-supplier";
      row1 += `<th class="qct-th ${borderClass}" colspan="${this.supplierSubcolCount}" data-supplier-id="${s.supplierId}" data-context-zone="quote">${this.e(s.supplierName)}</th>`;
    });
    row1 += `</tr>`;

    let row2 = `<tr class="qct-thead-row qct-thead-row-sub">`;
    row2 += `<th class="qct-th qct-th-sub qct-sticky-col qct-sticky-col-0" scope="col">#</th>`;
    row2 += `<th class="qct-th qct-th-sub qct-sticky-col qct-sticky-col-1">Malzeme Adı</th>`;
    row2 += `<th class="qct-th qct-th-sub qct-sticky-col qct-sticky-col-2">Kodu</th>`;
    row2 += `<th class="qct-th qct-th-sub qct-sticky-col qct-sticky-col-3">Miktar</th>`;
    row2 += `<th class="qct-th qct-th-sub qct-sticky-col qct-sticky-col-4">Birim</th>`;
    row2 += `<th class="qct-th qct-th-sub qct-sticky-col qct-sticky-col-5">İstenen Teslim Tarihi</th>`;
    row2 += `<th class="qct-th qct-th-sub qct-sticky-col qct-sticky-col-6 qct-th-left-group-end">KDV Oranı</th>`;
    suppliers.forEach((s, idx) => {
      const endClass =
        idx === lastSupplierIdx
          ? "qct-th-supplier-sub-last"
          : "qct-th-supplier-sub-divider";
      row2 += `<th class="qct-th qct-th-sub qct-col-qty" data-supplier-id="${s.supplierId}" data-context-zone="quote">Teklif Miktarı</th>`;
      if (this.enableAlinacakMiktarInput) {
        row2 += `<th class="qct-th qct-th-sub qct-col-siparis" data-supplier-id="${s.supplierId}" data-context-zone="quote">Alınacak</th>`;
      }
      row2 += `<th class="qct-th qct-th-sub qct-col-unit-price" data-supplier-id="${s.supplierId}" data-context-zone="quote">Birim Fiyat</th>`;
      row2 += `<th class="qct-th qct-th-sub qct-col-total" data-supplier-id="${s.supplierId}" data-context-zone="quote">Toplam Fiyat</th>`;
      row2 += `<th class="qct-th qct-th-sub qct-col-termin" data-supplier-id="${s.supplierId}" data-context-zone="quote">Teslim Tarihi</th>`;
      row2 += `<th class="qct-th qct-th-sub qct-th-select qct-col-select ${endClass}" data-supplier-id="${s.supplierId}" data-context-zone="quote">Seç</th>`;
    });
    row2 += `</tr>`;

    return row1 + row2;
  }

  private buildRowModeHeader(): string {
    const colCount = LEFT_COL_COUNT + this.rowViewQuoteColCount;
    let row1 = `<tr class="qct-thead-row qct-thead-row-main">`;
    row1 += `<th class="qct-th" colspan="${colCount}">Mukayese Detayları</th>`;
    row1 += `</tr>`;
    let row2 = `<tr class="qct-thead-row qct-thead-row-sub">`;
    row2 += `<th class="qct-th">#</th>`;
    row2 += `<th class="qct-th">Malzeme Adı</th>`;
    row2 += `<th class="qct-th">Kodu</th>`;
    row2 += `<th class="qct-th qct-th-row-miktar">Miktar</th>`;
    row2 += `<th class="qct-th qct-th-row-birim">Birim</th>`;
    row2 += `<th class="qct-th qct-th-row-istenen" title="İstenen Teslim Tarihi">İstenen Teslim Tarihi</th>`;
    row2 += `<th class="qct-th qct-th-left-group-end">KDV Oranı</th>`;
    row2 += `<th class="qct-th">Firma</th>`;
    row2 += `<th class="qct-th">Teklif Miktarı</th>`;
    if (this.enableAlinacakMiktarInput) {
      row2 += `<th class="qct-th">Alınacak</th>`;
    }
    row2 += `<th class="qct-th">Birim Fiyat</th>`;
    row2 += `<th class="qct-th">Toplam Fiyat</th>`;
    row2 += `<th class="qct-th qct-th-row-termin" title="Teslim Tarihi">Teslim Tarihi</th>`;
    row2 += `<th class="qct-th qct-th-row-select qct-th-select">Seç</th>`;
    row2 += `</tr>`;
    return row1 + row2;
  }

  private renderHeader(): void {
    if (!this.root) return;

    const thead = this.root.querySelector("#tableHead");
    if (!thead) return;

    if (this.viewMode === "card") {
      thead.innerHTML = `<tr class="qct-thead-row qct-thead-row-main"><th class="qct-th qct-th-sr-only" scope="colgroup">Kalemler ve teklifler</th></tr>`;
      return;
    }
    if (this.viewMode === "row") {
      thead.innerHTML = this.buildRowModeHeader();
    } else {
      thead.innerHTML = this.buildColumnModeHeader();
    }
  }

  private convertPrice(price: number): number {
    return price * this.currencies[this.currentCurrency].rate;
  }

  private formatPrice(price: number): string {
    const converted = this.convertPrice(price);
    return converted.toLocaleString("tr-TR", {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    });
  }

  /** Tutar + PB; uzun tutarlarda satır kırılınca ₺/sembolün alta kaymasını önler */
  private moneyCellHtml(price: number): string {
    const sym = this.getCurrencySymbol();
    const num = this.formatPrice(price);
    return `<span class="qct-money" dir="ltr"><span class="qct-money__num">${this.e(num)}</span><span class="qct-money__sym">${this.e(sym)}</span></span>`;
  }

  /** Talep miktarında anlamlı ondalık var mı (API virgüllü gelse de sayıya indirgenmiş) */
  private itemQuantityHasFractionalPart(item: Item): boolean {
    const q = item.quantity;
    return Math.abs(q - Math.round(q)) > 1e-9;
  }

  /**
   * Kalem bazında miktar gösterimi: talep tam sayıysa tüm miktarlar tam sayı;
   * talep virgüllüyse teklif miktarları da virgüllü.
   */
  private formatQtyForItem(item: Item, value: number): string {
    if (!this.itemQuantityHasFractionalPart(item)) {
      return Math.round(value).toLocaleString("tr-TR", {
        maximumFractionDigits: 0,
      });
    }
    return value.toLocaleString("tr-TR", {
      minimumFractionDigits: 2,
      maximumFractionDigits: 4,
    });
  }

  private normalizeSiparisQtyClamped(
    item: Item,
    value: number,
    minQ: number,
    max: number,
  ): number {
    let x = value;
    if (!this.itemQuantityHasFractionalPart(item)) {
      x = Math.round(x);
    }
    return Math.min(Math.max(minQ, x), max);
  }

  private parseIntegerQtyInput(t: string): number | null {
    const s = t.trim().replace(/\s/g, "");
    if (s === "") return null;
    if (/,/.test(s)) return null;
    const lastDot = s.lastIndexOf(".");
    if (lastDot === -1) {
      const n = parseInt(s, 10);
      return Number.isNaN(n) ? null : n;
    }
    const firstDot = s.indexOf(".");
    const after = s.slice(lastDot + 1);
    if (firstDot === lastDot && after.length <= 2) {
      if (after.length === 0) {
        const head = s.slice(0, lastDot);
        const n = parseInt(head, 10);
        return Number.isNaN(n) ? null : n;
      }
      const n = parseFloat(s);
      if (Number.isNaN(n)) return null;
      return Math.round(n);
    }
    const n = parseInt(s.replace(/\./g, ""), 10);
    return Number.isNaN(n) ? null : n;
  }

  private parseSiparisQtyFromText(
    raw: string,
    max: number,
    min: number,
    item: Item,
  ): number | null {
    const t = raw.trim();
    if (t === "") return null;
    if (!this.itemQuantityHasFractionalPart(item)) {
      const n = this.parseIntegerQtyInput(t);
      if (n === null) return null;
      return this.normalizeSiparisQtyClamped(item, n, min, max);
    }
    const n = parseFloat(t.replace(/\s/g, "").replace(",", "."));
    if (Number.isNaN(n)) return null;
    return Math.min(Math.max(min, n), max);
  }

  private getCurrencySymbol(): string {
    return this.currencies[this.currentCurrency].symbol;
  }

  private getPriceColorClass(item: Item, supplierId: number): string {
    const quote = item.quotes.find((q) => q.supplierId === supplierId);
    if (!quote || item.quotes.length === 0) return "";

    const unitPrices = item.quotes.map((q) => q.unitPrice);
    const minUnitPrice = Math.min(...unitPrices);
    const maxUnitPrice = Math.max(...unitPrices);

    if (quote.unitPrice === minUnitPrice) return "price-min";
    if (quote.unitPrice === maxUnitPrice) return "price-max";
    return "";
  }

  /** Teklif miktarı talep miktarına göre: düşük / yüksek vurgu */
  private qtyVsRequestClass(item: Item, quote: Quote): string {
    if (quote.teklifMiktari < item.quantity) return " qct-qty-below-request";
    if (quote.teklifMiktari > item.quantity) return " qct-qty-above-request";
    return "";
  }

  /** Firma teslim tarihi, istenen teslimden sonra bir takvim günü ise (saat dikkate alınmaz) */
  private terminLateClass(item: Item, quote: Quote): string {
    const wantMs = this.parseDateForCompare(item.requestTerminDate);
    const gotMs = this.parseDateForCompare(quote.quoteTerminDate);
    if (wantMs == null || gotMs == null) return "";
    const wantDay = this.localCalendarDayKey(wantMs);
    const gotDay = this.localCalendarDayKey(gotMs);
    return gotDay > wantDay ? " qct-termin-late" : "";
  }

  private getLastOfferQuote(item: Item): Quote | undefined {
    const qs = item.quotes;
    if (!qs.length) return undefined;
    return qs[qs.length - 1];
  }

  private syncCardCollapseAllToggleButtons(): void {
    if (!this.root) return;
    const container = this.root.querySelector("#qctMobileRowCards");
    const cards = container?.querySelectorAll<HTMLElement>(".qct-item-card");
    let allCollapsed = false;
    if (cards && cards.length > 0) {
      allCollapsed = Array.from(cards).every((c) =>
        c.classList.contains("qct-item-card--collapsed"),
      );
    }
    const label = allCollapsed ? "Tümünü genişlet" : "Tümünü daralt";
    this.root
      .querySelectorAll<HTMLButtonElement>(".qct-card-collapse-all-toggle")
      .forEach((btn) => {
        btn.textContent = label;
        btn.setAttribute("aria-label", label);
      });
  }

  private syncCardOfferRibbons(): void {
    if (this.viewMode !== "card" || !this.root) return;
    const container =
      this.root.querySelector<HTMLElement>("#qctMobileRowCards");
    if (!container || container.hidden) return;

    container
      .querySelectorAll<HTMLElement>(".qct-item-card")
      .forEach((card) => {
        const ribbon = card.querySelector<HTMLElement>(
          ".qct-item-card__ribbon",
        );
        if (!ribbon) return;
        if (card.classList.contains("qct-item-card--collapsed")) {
          const headRow = card.querySelector<HTMLElement>(
            ".qct-item-card__head-row",
          );
          if (headRow) {
            const cardRect = card.getBoundingClientRect();
            const headRect = headRow.getBoundingClientRect();
            ribbon.style.height = `${Math.max(0, headRect.bottom - cardRect.top)}px`;
            return;
          }
        }
        const lastRow = card.querySelector<HTMLElement>(
          ".qct-quote-row--last-offer",
        );
        if (!lastRow) {
          ribbon.style.height = "0";
          return;
        }
        const cardRect = card.getBoundingClientRect();
        const rowRect = lastRow.getBoundingClientRect();
        const h = rowRect.bottom - cardRect.top;
        ribbon.style.height = `${Math.max(0, h)}px`;
      });
  }

  private bindCardRibbonResizeObserver(mobileCards: HTMLElement | null): void {
    if (typeof ResizeObserver === "undefined") {
      return;
    }
    if (this.mobileCardsRibbonResizeObserver) {
      this.mobileCardsRibbonResizeObserver.disconnect();
      this.mobileCardsRibbonResizeObserver = null;
    }
    if (!mobileCards || this.viewMode !== "card") return;
    this.mobileCardsRibbonResizeObserver = new ResizeObserver(() => {
      this.syncCardOfferRibbons();
    });
    this.mobileCardsRibbonResizeObserver.observe(mobileCards);
  }

  /** Kart görünümü: malzeme kartı + teklif satırları (tablo yok) */
  private buildCardViewHtml(): string {
    let html = "";
    const collapseSvg = `<svg class="qct-item-card__collapse-svg" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M6 9l6 6 6-6"/></svg>`;

    this.items.forEach((item, cardIdx) => {
      const cardTone =
        item.id % 2 === 0 ? "qct-item-card--even" : "qct-item-card--odd";
      const lastOffer = this.getLastOfferQuote(item);
      const lastOfferSupplierId = lastOffer?.supplierId;
      const cardBodyId = `qct-card-collapsible-${item.id}`;
      html += `<article class="qct-item-card ${cardTone}" data-item-id="${item.id}" data-context-zone="item">`;
      html += `<div class="qct-item-card__ribbon" aria-hidden="true"></div>`;
      html += `<header class="qct-item-card__head">`;
      html += `<div class="qct-item-card__head-row">`;
      html += `<h3 class="qct-item-card__title">${cardIdx + 1}- ${this.e(item.material)}</h3>`;
      html += `<button type="button" class="qct-item-card__collapse-toggle" aria-expanded="true" aria-controls="${cardBodyId}" data-action="toggle-item-card-collapse" data-item-id="${item.id}" title="Malzeme detayı ve teklifleri göster veya gizle">`;
      html += `<span class="qct-item-card__collapse-icon">${collapseSvg}</span>`;
      html += `</button>`;
      html += `</div>`;
      html += `<div class="qct-item-card__collapsible" id="${cardBodyId}">`;
      html += `<div class="qct-item-card__collapsible-inner">`;
      html += `<div class="qct-item-card__meta-wrap">`;
      html += `<div class="qct-item-card__meta qct-item-card__meta--grid" aria-label="Malzeme bilgileri">`;
      html += `<div class="qct-item-card__meta-col">`;
      html += this.cardItemMetaColonLine("KOD", this.e(item.code));
      html += this.cardItemMetaColonLine(
        "MİKTAR",
        `${this.e(String(this.formatQtyForItem(item, item.quantity)))} ${this.e(item.unit)}`.trim(),
      );
      html += `</div>`;
      html += `<div class="qct-item-card__meta-col">`;
      html += this.cardItemMetaColonLine(
        "İSTENEN TESLİM",
        this.e(this.formatDateDisplay(item.requestTerminDate)),
      );
      html += this.cardItemMetaColonLine(
        "KDV",
        this.e(this.formatKdvDisplay(item.vatRate)),
      );
      html += `</div>`;
      html += `<div class="qct-item-card__meta-col qct-item-card__meta-col--extra">`;
      html += this.cardItemMetaExtraRow("TİPİ", item.itemType);
      html += this.cardItemMetaExtraRow("KİK MADDESİ", item.kikArticle);
      html += `</div>`;
      html += `<div class="qct-item-card__meta-col qct-item-card__meta-col--extra">`;
      html += this.cardItemMetaExtraRow("ANA GRUP", item.mainGroup);
      html += this.cardItemMetaExtraRow("ALT GRUP", item.subGroup);
      html += `</div>`;
      html += `<div class="qct-item-card__meta-col qct-item-card__meta-col--extra">`;
      html += this.cardItemMetaExtraRow("MARKA", item.brand);
      html += this.cardItemMetaExtraRow("MODEL", item.model);
      html += `</div>`;
      html += `</div>`;
      html += `</div>`;
      html += `<fieldset class="qct-item-card__quotes">`;
      html += `<legend class="qct-item-card__quotes-label">TEKLİFLER</legend>`;

      item.quotes.forEach((quote) => {
        const priceColorClass = this.getPriceColorClass(item, quote.supplierId);
        const isSelected = this.isQuoteSelected(item.id, quote.supplierId);
        const lastOfferClass =
          lastOfferSupplierId != null &&
          quote.supplierId === lastOfferSupplierId
            ? " qct-quote-row--last-offer"
            : "";
        html += `<div class="qct-quote-row ${priceColorClass}${lastOfferClass}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">`;
        html += `<div class="qct-quote-row__title-row">`;
        html += `<div class="qct-quote-row__firm">${this.e(quote.supplierName)}</div>`;
        html += `</div>`;
        html += `<div class="qct-quote-row__termin qct-quote-row__termin--mobile" aria-label="Teslim tarihi"><span class="qct-quote-row__termin-val${this.terminLateClass(item, quote)}">${this.e(this.formatDateDisplay(quote.quoteTerminDate))}</span></div>`;
        html += `<div class="qct-quote-row__main">`;
        html += `<div class="qct-quote-row__stats">`;
        html += `<span class="qct-quote-stat"><span class="qct-quote-stat__label">TEKLİF MİKTARI</span><span class="qct-quote-stat__val${this.qtyVsRequestClass(item, quote)}">${this.formatQtyForItem(item, quote.teklifMiktari)}</span></span>`;
        if (this.enableAlinacakMiktarInput) {
          html += `<div class="qct-quote-stat qct-quote-stat--siparis"><div class="qct-quote-stat__siparis-stack"><div class="qct-quote-stat__label">ALINACAK</div><div class="qct-quote-stat__val">${this.siparisInputHtml(item, quote)}</div></div></div>`;
        }
        html += `<span class="qct-quote-stat"><span class="qct-quote-stat__label">BİRİM FİYAT</span><span class="qct-quote-stat__val">${this.moneyCellHtml(quote.unitPrice)}</span></span>`;
        html += `<span class="qct-quote-stat"><span class="qct-quote-stat__label">TOPLAM</span><span class="qct-quote-stat__val qct-quote-stat__val--total">${this.moneyCellHtml(this.lineTotalAdjusted(item, quote))}</span></span>`;
        html += `<span class="qct-quote-stat qct-quote-stat--teslim-desktop"><span class="qct-quote-stat__label">TESLİM</span><span class="qct-quote-stat__val${this.terminLateClass(item, quote)}">${this.e(this.formatDateDisplay(quote.quoteTerminDate))}</span></span>`;
        html += `</div></div>`;
        html += `<div class="qct-quote-row__action">`;
        html += `<button type="button" class="select-btn ${isSelected ? "selected" : ""}" data-action="select-item" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${isSelected ? "✓" : ""}</button>`;
        html += `</div></div>`;
      });

      html += `</fieldset>`;
      html += `</div></div>`;
      html += `</header></article>`;
    });

    return html;
  }

  private buildColumnModeRows(): string {
    const suppliers = this.getSuppliers();
    let html = "";

    this.items.forEach((item, idx) => {
      const rowClass =
        idx % 2 === 0 ? "qct-tr qct-tr-even" : "qct-tr qct-tr-odd";
      html += `<tr class="${rowClass}">`;

      html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-0" data-context-zone="item" data-item-id="${item.id}">${idx + 1}</td>`;
      html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-1" data-context-zone="item" data-item-id="${item.id}">${this.e(item.material)}</td>`;
      html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-2" data-context-zone="item" data-item-id="${item.id}">${this.e(item.code)}</td>`;
      html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-3" data-context-zone="item" data-item-id="${item.id}">${this.formatQtyForItem(item, item.quantity)}</td>`;
      html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-4" data-context-zone="item" data-item-id="${item.id}">${this.e(item.unit)}</td>`;
      html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-5" data-context-zone="item" data-item-id="${item.id}">${this.e(this.formatDateDisplay(item.requestTerminDate))}</td>`;
      html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-6 qct-td-left-group-end" data-context-zone="item" data-item-id="${item.id}">${this.e(this.formatKdvDisplay(item.vatRate))}</td>`;

      suppliers.forEach((s, sIdx) => {
        const quote = item.quotes.find((q) => q.supplierId === s.supplierId);
        const firmDividerClass =
          sIdx < suppliers.length - 1 ? "qct-td-firm-divider" : "";

        if (!quote) {
          const zQty = this.formatQtyForItem(item, 0);
          const zMoney = this.moneyCellHtml(0);
          const noOfferTitle = "Bu firma bu malzeme için teklif vermedi";
          html += `<td class="qct-td qct-col-qty qct-td--no-offer" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.supplierId}" title="${this.e(noOfferTitle)}">${zQty}</td>`;
          if (this.enableAlinacakMiktarInput) {
            html += `<td class="qct-td qct-col-siparis qct-td--no-offer" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.supplierId}"><input type="text" class="qct-siparis-input qct-siparis-input--idle" value="0" disabled tabindex="-1" title="${this.e(noOfferTitle)}" /></td>`;
          }
          html += `<td class="qct-td qct-td-price qct-col-unit-price qct-td--no-offer" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.supplierId}">${zMoney}</td>`;
          html += `<td class="qct-td qct-td-total qct-col-total qct-td--no-offer" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.supplierId}">${zMoney}</td>`;
          html += `<td class="qct-td qct-col-termin qct-td--no-offer" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.supplierId}">${this.e(this.formatDateDisplay(""))}</td>`;
          html += `<td class="qct-td qct-td-select qct-col-select ${firmDividerClass} qct-td--no-offer" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.supplierId}">
          <button type="button" class="select-btn select-btn--no-offer" disabled aria-disabled="true" tabindex="-1" data-item-id="${item.id}" data-supplier-id="${s.supplierId}" title="${this.e(noOfferTitle)}"></button>
        </td>`;
          return;
        }

        const isSelected = this.isQuoteSelected(item.id, s.supplierId);
        const priceColorClass = this.getPriceColorClass(item, s.supplierId);
        const qtyVsClass = this.qtyVsRequestClass(item, quote);

        html += `<td class="qct-td qct-col-qty${qtyVsClass}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.supplierId}">${this.formatQtyForItem(item, quote.teklifMiktari)}</td>`;
        if (this.enableAlinacakMiktarInput) {
          html += `<td class="qct-td qct-col-siparis" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.supplierId}">${this.siparisInputHtml(item, quote)}</td>`;
        }
        html += `<td class="qct-td qct-td-price qct-col-unit-price ${priceColorClass}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.supplierId}">${this.moneyCellHtml(quote.unitPrice)}</td>`;
        html += `<td class="qct-td qct-td-total qct-col-total" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.supplierId}">${this.moneyCellHtml(this.lineTotalAdjusted(item, quote))}</td>`;
        html += `<td class="qct-td qct-col-termin${this.terminLateClass(item, quote)}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.supplierId}">${this.e(this.formatDateDisplay(quote.quoteTerminDate))}</td>`;
        html += `<td class="qct-td qct-td-select qct-col-select ${firmDividerClass}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.supplierId}">
          <button type="button" class="select-btn ${isSelected ? "selected" : ""}" data-action="select-item" data-item-id="${item.id}" data-supplier-id="${s.supplierId}">${isSelected ? "✓" : ""}</button>
        </td>`;
      });

      html += "</tr>";
    });

    const totals: number[] = [];
    for (const s of suppliers) {
      const total = this.items.reduce((sum, item) => {
        const quote = item.quotes.find((q) => q.supplierId === s.supplierId);
        return sum + (quote?.total || 0);
      }, 0);
      totals.push(total);
    }

    html += '<tr class="qct-tr qct-tr-total">';
    html += `<td class="qct-td qct-td-total-label qct-td-sticky-group" colspan="${LEFT_COL_COUNT}">GENEL TOPLAM</td>`;

    for (let i = 0; i < suppliers.length; i++) {
      const total = totals[i];
      const sid = suppliers[i].supplierId;
      const selectedSum = this.selectedTotalForSupplier(sid);
      const unitPriceSum = this.unitPriceSumForSupplier(sid);
      const selectedCellText =
        selectedSum > 0 ? this.moneyCellHtml(selectedSum) : "—";
      const unitPriceCellText = this.moneyCellHtml(unitPriceSum);
      const firmDividerClass =
        i < suppliers.length - 1 ? "qct-td-firm-divider" : "";
      html += `<td class="qct-td qct-td-total-row qct-col-qty" data-supplier-id="${sid}"></td>`;
      if (this.enableAlinacakMiktarInput) {
        html += `<td class="qct-td qct-td-total-row qct-col-siparis" data-supplier-id="${sid}"></td>`;
      }
      html += `<td class="qct-td qct-td-total-row qct-td-total-unit-aggregate qct-col-unit-price" data-supplier-id="${sid}" title="Bu firmaya ait tüm kalemlerde birim fiyat toplamı">${unitPriceCellText}</td>`;
      html += `<td class="qct-td qct-td-total-row qct-td-total-amount qct-col-total" data-supplier-id="${sid}">${this.moneyCellHtml(total)}</td>`;
      html += `<td class="qct-td qct-td-total-row qct-col-termin" data-supplier-id="${sid}"></td>`;
      html += `<td class="qct-td qct-td-total-row qct-td-total-selected qct-col-select ${firmDividerClass}" data-supplier-id="${sid}" title="Bu firmada seçilen kalemlerin toplamı">${selectedCellText}</td>`;
    }

    html += "</tr>";
    return html;
  }

  private buildRowModeRows(): string {
    const colCount = LEFT_COL_COUNT + this.rowViewQuoteColCount;
    let html = "";

    this.items.forEach((item, itemIdx) => {
      item.quotes.forEach((quote, qIdx) => {
        const isFirst = qIdx === 0;
        const rowClass =
          item.id % 2 === 0 ? "qct-tr qct-tr-even" : "qct-tr qct-tr-odd";
        html += `<tr class="${rowClass}">`;

        if (isFirst) {
          const rs = item.quotes.length;
          html += `<td class="qct-td qct-sticky-col qct-sticky-col-0" rowspan="${rs}" data-context-zone="item" data-item-id="${item.id}">${itemIdx + 1}</td>`;
          html += `<td class="qct-td qct-sticky-col qct-sticky-col-1" rowspan="${rs}" data-context-zone="item" data-item-id="${item.id}">${this.e(item.material)}</td>`;
          html += `<td class="qct-td qct-sticky-col qct-sticky-col-2" rowspan="${rs}" data-context-zone="item" data-item-id="${item.id}">${this.e(item.code)}</td>`;
          html += `<td class="qct-td qct-sticky-col qct-sticky-col-3" rowspan="${rs}" data-context-zone="item" data-item-id="${item.id}">${this.formatQtyForItem(item, item.quantity)}</td>`;
          html += `<td class="qct-td qct-sticky-col qct-sticky-col-4" rowspan="${rs}" data-context-zone="item" data-item-id="${item.id}">${this.e(item.unit)}</td>`;
          html += `<td class="qct-td qct-sticky-col qct-sticky-col-5" rowspan="${rs}" data-context-zone="item" data-item-id="${item.id}">${this.e(this.formatDateDisplay(item.requestTerminDate))}</td>`;
          html += `<td class="qct-td qct-sticky-col qct-sticky-col-6 qct-td-left-group-end" rowspan="${rs}" data-context-zone="item" data-item-id="${item.id}">${this.e(this.formatKdvDisplay(item.vatRate))}</td>`;
        }

        const priceColorClass = this.getPriceColorClass(item, quote.supplierId);
        const isSelected = this.isQuoteSelected(item.id, quote.supplierId);

        html += `<td class="qct-td qct-col-firma" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${this.e(quote.supplierName)}</td>`;
        html += `<td class="qct-td qct-col-qty${this.qtyVsRequestClass(item, quote)}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${this.formatQtyForItem(item, quote.teklifMiktari)}</td>`;
        if (this.enableAlinacakMiktarInput) {
          html += `<td class="qct-td qct-col-siparis" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${this.siparisInputHtml(item, quote)}</td>`;
        }
        html += `<td class="qct-td qct-td-price qct-col-unit-price ${priceColorClass}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${this.moneyCellHtml(quote.unitPrice)}</td>`;
        html += `<td class="qct-td qct-td-total qct-col-total" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${this.moneyCellHtml(this.lineTotalAdjusted(item, quote))}</td>`;
        html += `<td class="qct-td qct-col-termin${this.terminLateClass(item, quote)}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${this.e(this.formatDateDisplay(quote.quoteTerminDate))}</td>`;
        html += `<td class="qct-td qct-td-select qct-col-select" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">
          <button type="button" class="select-btn ${isSelected ? "selected" : ""}" data-action="select-item" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${isSelected ? "✓" : ""}</button>
        </td>`;
        html += "</tr>";
      });

      html += `<tr class="qct-tr qct-tr-sep"><td class="qct-td qct-td-sep" colspan="${colCount}"></td></tr>`;
    });

    return html;
  }

  private buildContextMenuHtml(
    zone: "quote" | "sticky" | "item",
    itemId: number | null = null,
    supplierId: number | null = null,
  ): string {
    if (zone === "sticky") {
      const label = this.columnStickyEnabled
        ? "Malzeme sütunlarını kaydır"
        : "Malzeme sütunlarını sabitle";
      return `<button type="button" class="qct-context-menu-item" data-action="toggle-column-sticky">${this.e(label)}</button>`;
    }

    const itemAttr =
      itemId != null && !Number.isNaN(Number(itemId))
        ? ` data-menu-item-id="${itemId}"`
        : "";

    if (zone === "item") {
      return `
        <button type="button" class="qct-context-menu-item" data-action="open-malzeme-card"${itemAttr}>Malzeme Kartını görüntüle</button>
        <button type="button" class="qct-context-menu-item" data-action="open-talep-form"${itemAttr}>Talep(ler)i görüntüle</button>
      `;
    }

    const supAttr =
      supplierId != null && !Number.isNaN(Number(supplierId))
        ? ` data-menu-supplier-id="${supplierId}"`
        : "";

    return `
      <button type="button" class="qct-context-menu-item" data-action="open-teklif-form"${itemAttr}${supAttr}>
        Teklif formunu görüntüle
      </button>
      <button type="button" class="qct-context-menu-item" data-action="open-cari-card"${itemAttr}${supAttr}>
        Cari kartını görüntüle
      </button>
    `;
  }

  private renderTable(): void {
    if (!this.root) return;

    const tbody = this.root.querySelector("#tableBody");
    if (!tbody) return;

    this.setRootStateAttributes();

    const mobileCards = this.root.querySelector(
      "#qctMobileRowCards",
    ) as HTMLElement | null;

    if (this.viewMode === "card") {
      tbody.innerHTML = "";
      if (mobileCards) {
        mobileCards.innerHTML = this.buildCardViewHtml();
        mobileCards.hidden = false;
        this.bindCardRibbonResizeObserver(mobileCards);
        this.syncCardCollapseAllToggleButtons();
      } else {
        this.bindCardRibbonResizeObserver(null);
        tbody.innerHTML = this.buildRowModeRows();
      }
    } else {
      this.bindCardRibbonResizeObserver(null);
      if (mobileCards) {
        mobileCards.innerHTML = "";
        mobileCards.hidden = true;
      }
      tbody.innerHTML =
        this.viewMode === "row"
          ? this.buildRowModeRows()
          : this.buildColumnModeRows();
    }

    this.firmColumnHoverCurrent = null;
    this.cardFirmHoverCurrent = null;
    this.ensureFirmColumnHoverOnTbody(tbody as HTMLElement);
    if (mobileCards && this.viewMode === "card") {
      this.ensureCardFirmHoverOnCards(mobileCards);
    }
    this.syncRowColgroup();
    requestAnimationFrame(() => {
      requestAnimationFrame(() => {
        this.fitAllSiparisInputs(this.root);
        this.syncCardOfferRibbons();
      });
    });
  }

  private supplierCellsSelector(id: string): string {
    const safe =
      typeof CSS !== "undefined" && typeof CSS.escape === "function"
        ? CSS.escape(id)
        : id;
    return `td[data-supplier-id="${safe}"]`;
  }

  private clearFirmColumnHover(): void {
    if (!this.firmColumnHoverCurrent) return;
    const { tr, id } = this.firmColumnHoverCurrent;
    this.firmColumnHoverCurrent = null;
    if (!tr.isConnected) return;
    tr.querySelectorAll(this.supplierCellsSelector(id)).forEach((el) => {
      el.classList.remove("qct-firm-hover");
    });
  }

  private applyFirmColumnHover(tr: HTMLTableRowElement, id: string): void {
    if (
      this.firmColumnHoverCurrent &&
      this.firmColumnHoverCurrent.tr === tr &&
      this.firmColumnHoverCurrent.id === id
    ) {
      return;
    }
    this.clearFirmColumnHover();
    this.firmColumnHoverCurrent = { tr, id };
    tr.querySelectorAll(this.supplierCellsSelector(id)).forEach((el) => {
      el.classList.add("qct-firm-hover");
    });
  }

  /** Text düğümünde event.target olunca Element.closest çalışmaz */
  private getPointerTargetElement(e: Event): Element | null {
    const t = e.target;
    if (t instanceof Element) return t;
    if (t instanceof Text && t.parentElement) return t.parentElement;
    return null;
  }

  /** tbody düğümü kalıcı; innerHTML satırları yeniler — dinleyici tbody’de bir kez */
  private ensureFirmColumnHoverOnTbody(tbody: HTMLElement): void {
    if (tbody.dataset.qctFirmHoverBound === "1") return;
    tbody.dataset.qctFirmHoverBound = "1";

    const onMoveOver = (e: Event): void => {
      const table = tbody.closest("table");
      if (!table || table.getAttribute("data-table-view") !== "column") {
        this.clearFirmColumnHover();
        return;
      }
      const from = this.getPointerTargetElement(e);
      const td = from?.closest("td[data-supplier-id]") ?? null;
      if (!td || !tbody.contains(td)) {
        this.clearFirmColumnHover();
        return;
      }
      const tr = td.closest("tr");
      const id = td.getAttribute("data-supplier-id");
      if (!tr || !id) return;
      if ((tr as HTMLElement).classList.contains("qct-tr-total")) {
        this.clearFirmColumnHover();
        return;
      }
      this.applyFirmColumnHover(tr as HTMLTableRowElement, id);
    };

    tbody.addEventListener("mouseover", onMoveOver);
    tbody.addEventListener("mouseleave", () => {
      this.clearFirmColumnHover();
    });
  }

  private clearCardFirmHover(cardsEl: HTMLElement): void {
    this.cardFirmHoverCurrent = null;
    cardsEl.querySelectorAll(".qct-quote-row.qct-firm-hover").forEach((el) => {
      el.classList.remove("qct-firm-hover");
    });
  }

  private applyCardFirmHover(
    cardsEl: HTMLElement,
    itemCard: HTMLElement,
    id: string,
  ): void {
    if (
      this.cardFirmHoverCurrent &&
      this.cardFirmHoverCurrent.itemCard === itemCard &&
      this.cardFirmHoverCurrent.id === id
    ) {
      return;
    }
    this.clearCardFirmHover(cardsEl);
    this.cardFirmHoverCurrent = { itemCard, id };
    const safe =
      typeof CSS !== "undefined" && typeof CSS.escape === "function"
        ? CSS.escape(id)
        : id;
    itemCard
      .querySelectorAll(`.qct-quote-row[data-supplier-id="${safe}"]`)
      .forEach((el) => {
        el.classList.add("qct-firm-hover");
      });
  }

  /** #qctMobileRowCards kalıcı; içerik yenilenir — dinleyici konteynerde bir kez */
  private ensureCardFirmHoverOnCards(cardsEl: HTMLElement): void {
    if (cardsEl.dataset.qctCardFirmHoverBound === "1") return;
    cardsEl.dataset.qctCardFirmHoverBound = "1";

    const onMoveOver = (e: Event): void => {
      const table = this.root?.querySelector("table.qct-table");
      if (!table || table.getAttribute("data-table-view") !== "card") {
        this.clearCardFirmHover(cardsEl);
        return;
      }
      const from = this.getPointerTargetElement(e);
      const row = from?.closest(".qct-quote-row[data-supplier-id]") ?? null;
      if (!row || !cardsEl.contains(row)) {
        this.clearCardFirmHover(cardsEl);
        return;
      }
      const raw = row.getAttribute("data-supplier-id");
      if (raw == null || String(raw).trim() === "") {
        this.clearCardFirmHover(cardsEl);
        return;
      }
      const itemCard = row.closest(".qct-item-card") as HTMLElement | null;
      if (!itemCard || !cardsEl.contains(itemCard)) {
        this.clearCardFirmHover(cardsEl);
        return;
      }
      this.applyCardFirmHover(cardsEl, itemCard, String(raw).trim());
    };

    cardsEl.addEventListener("mouseover", onMoveOver);
    cardsEl.addEventListener("mouseleave", () => {
      this.clearCardFirmHover(cardsEl);
    });
  }

  private getTotalsBySupplier(): number[] {
    const suppliers = this.getSuppliers();

    return suppliers.map((supplier) => {
      return this.items.reduce((sum, item) => {
        const quote = item.quotes.find(
          (q) => q.supplierId === supplier.supplierId,
        );
        return sum + (quote?.total || 0);
      }, 0);
    });
  }

  private getSelectedTotalRaw(): number {
    let total = 0;
    for (const item of this.items) {
      for (const quote of item.quotes) {
        if (this.isQuoteSelected(item.id, quote.supplierId)) {
          total += this.lineTotalAdjusted(item, quote);
        }
      }
    }
    return total;
  }

  private buildSelectionDetails(): MukayeseSelectionDetail[] {
    const out: MukayeseSelectionDetail[] = [];

    for (const item of this.items) {
      for (const sid of this.getSelectedSupplierIds(item.id)) {
        const quote = item.quotes.find((q) => q.supplierId === sid);
        if (!quote) continue;

        const effQty = this.getEffectiveSiparisQty(item, quote);
        const lineAdj = this.lineTotalAdjusted(item, quote);
        out.push({
          itemId: item.id,
          material: item.material,
          code: item.code,
          supplierCode: quote.supplierCode,
          supplierId: quote.supplierId,
          supplierName: quote.supplierName,
          teklifNo: (quote.teklifNo ?? "").trim(),
          ...(quote.documentId != null &&
          Number.isFinite(Number(quote.documentId))
            ? { teklifVermeDocumentId: Number(quote.documentId) }
            : {}),
          quoteTotal: this.convertPrice(lineAdj),
          unitPriceDisplay: this.convertPrice(quote.unitPrice),
          alinacakMiktar: effQty,
          alinacakText: this.formatQtyForItem(item, effQty),
          birimFiyatText: this.formatPrice(quote.unitPrice),
          toplamTutarText: this.formatPrice(lineAdj),
        });
      }
    }

    return out;
  }

  private updateSelectedTotal(): void {
    if (!this.root) return;

    const selectedTotalElement = this.root.querySelector("#selectedTotal");
    if (!selectedTotalElement) return;

    const total = this.getSelectedTotalRaw();

    if (total > 0) {
      (selectedTotalElement as HTMLElement).innerHTML =
        this.moneyCellHtml(total);
    } else {
      selectedTotalElement.textContent = "-";
    }

    for (const s of this.getSuppliers()) {
      const sum = this.selectedTotalForSupplier(s.supplierId);
      this.root
        .querySelectorAll(
          `.qct-td-total-selected[data-supplier-id="${s.supplierId}"]`,
        )
        .forEach((el) => {
          const h = el as HTMLElement;
          if (sum > 0) {
            h.innerHTML = this.moneyCellHtml(sum);
          } else {
            h.textContent = "—";
          }
        });
    }

    if (this.onSelectionChange) {
      void Promise.resolve(
        this.onSelectionChange(
          this.buildSelectionDetails(),
          this.convertPrice(total),
          this.currentCurrency,
        ),
      ).catch((err) =>
        console.error("[MukayeseTablosu] onSelectionChange", err),
      );
    }
  }

  /**
   * Para birimleri ve kurlar (ör. API’den). Dizi ile gönderirseniz sıra korunur.
   * Boş veya geçersiz liste: varsayılan TRY/EUR/USD/GBP.
   */
  public setCurrencies(input: CurrenciesInput, defaultCurrency?: string): void {
    const { map, codes } = this.normalizeCurrencyInput(input);
    if (codes.length === 0) {
      this.currencies = { ...DEFAULT_CURRENCIES };
      this.currencyCodes = [...DEFAULT_CURRENCY_CODES];
    } else {
      this.currencies = map;
      this.currencyCodes = codes;
    }
    if (defaultCurrency && this.currencies[defaultCurrency]) {
      this.currentCurrency = defaultCurrency;
    } else if (!this.currencies[this.currentCurrency]) {
      this.currentCurrency = this.currencyCodes[0];
    }
    if (this.root) {
      this.renderCurrencySelectors();
      this.updateCurrencyButtons();
      this.renderTable();
      this.updateSelectedTotal();
    }
  }

  private normalizeCurrencyInput(input: CurrenciesInput): {
    map: Record<string, Currency>;
    codes: string[];
  } {
    if (Array.isArray(input)) {
      const map: Record<string, Currency> = {};
      const codes: string[] = [];
      for (const row of input) {
        const code = String(row.code ?? "").trim();
        if (!code) continue;
        let rate = Number(row.rate);
        if (!Number.isFinite(rate)) rate = 1;
        const rowAny = row as Record<string, unknown>;
        const rateDate = this.parseOptionalRateDate(
          rowAny.rateDate ?? rowAny.rate_date ?? rowAny.asOfDate,
        );
        map[code] = {
          symbol: String(row.symbol ?? ""),
          rate,
          ...(rateDate ? { rateDate } : {}),
        };
        codes.push(code);
      }
      return { map, codes };
    }
    const codes = Object.keys(input);
    const map: Record<string, Currency> = {};
    for (const k of codes) {
      const v = input[k];
      let rate = Number(v.rate);
      if (!Number.isFinite(rate)) rate = 1;
      const vAny = v as unknown as Record<string, unknown>;
      const rateDate = this.parseOptionalRateDate(
        vAny.rateDate ?? vAny.rate_date ?? vAny.asOfDate,
      );
      map[k] = {
        symbol: String(v.symbol ?? ""),
        rate,
        ...(rateDate ? { rateDate } : {}),
      };
    }
    return { map, codes };
  }

  private parseOptionalRateDate(value: unknown): string | undefined {
    if (value == null) return undefined;
    const s = String(value).trim();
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

  private formatRateAsOfDateLabel(iso?: string): string {
    const d = iso ? new Date(iso + "T12:00:00") : new Date();
    if (Number.isNaN(d.getTime())) return "";
    return d.toLocaleDateString("tr-TR", {
      day: "2-digit",
      month: "2-digit",
      year: "numeric",
    });
  }

  /**
   * Seçili PB için tek kur + tarih (ekran ve export ile aynı).
   * Ekran: `Döviz Kuru Satış : CODE …` + sonda `(GG.AA.YYYY tarihli)`.
   */
  private buildExchangeRatesParts(): {
    ratesSegment: string;
    dateStr: string;
  } | null {
    const code = this.currentCurrency;
    if (code === "TRY") return null;
    const c = this.currencies[code];
    if (!c || !Number.isFinite(c.rate) || c.rate <= 0) return null;
    const tryPer = (1 / c.rate).toLocaleString("tr-TR", {
      minimumFractionDigits: 4,
      maximumFractionDigits: 4,
    });
    return {
      ratesSegment: `${code} ${tryPer}`,
      dateStr: this.formatRateAsOfDateLabel(c.rateDate),
    };
  }

  /** PDF/Word/Excel — ekrandaki kur satırı ile uyumlu */
  private buildCurrencyExchangeRateNote(): string | undefined {
    if (this.currentCurrency === "TRY") return undefined;
    const p = this.buildExchangeRatesParts();
    if (!p) return undefined;
    const d = p.dateStr.trim();
    if (d) {
      return `Döviz kuru satış: ${p.ratesSegment} (${d} tarihli).`;
    }
    return `Döviz kuru satış: ${p.ratesSegment}.`;
  }

  private renderCurrencySelectors(): void {
    if (!this.root) return;
    const desktop = this.root.querySelector(".qct-currency-buttons");
    const mobile = this.root.querySelector(".qct-currency-mobile__panel");
    if (!desktop || !mobile) return;

    const partsD: string[] = [];
    const partsM: string[] = [];
    for (const code of this.currencyCodes) {
      const c = this.currencies[code];
      if (!c) continue;
      const esc = this.e(code);
      const sym = this.e(c.symbol);
      partsD.push(
        `<button type="button" class="qct-currency-btn" data-action="change-currency" data-currency="${esc}">${sym} ${esc}</button>`,
      );
      partsM.push(
        `<button type="button" class="qct-currency-mobile__opt" data-action="change-currency" data-currency="${esc}">${sym} ${esc}</button>`,
      );
    }
    desktop.innerHTML = partsD.join("");
    mobile.innerHTML = partsM.join("");
  }

  private updateCurrencyButtons(): void {
    if (!this.root) return;

    this.root
      .querySelectorAll('[data-action="change-currency"]')
      .forEach((el) => {
        const curr = el.getAttribute("data-currency");
        if (!curr) return;
        el.classList.toggle("active", curr === this.currentCurrency);
      });

    const c = this.currencies[this.currentCurrency];
    if (!c) return;
    const label = `${c.symbol} ${this.currentCurrency}`;
    const summaryEl = this.root.querySelector("#qctCurrencySummaryCurrent");
    if (summaryEl) summaryEl.textContent = label;
    const mobileLbl = this.root.querySelector("#qctCurrencyMobileLabel");
    if (mobileLbl) mobileLbl.textContent = label;
    this.updateCurrencyRateDisplay();
  }

  /** TRY dışı: 1 yabancı birim = kaç TRY (Satış); rate = fiyat dönüşüm katsayısı (yabancı/TRY). Mobilde kur satırı yok. */
  private updateCurrencyRateDisplay(): void {
    if (!this.root) return;
    const desktopEl = this.root.querySelector(
      "#qctCurrencyRateDesktop",
    ) as HTMLElement | null;
    const mobileEl = this.root.querySelector(
      "#qctCurrencyRateMobile",
    ) as HTMLElement | null;
    const isMobileViewport =
      typeof window !== "undefined" && window.innerWidth <= MOBILE_MAX_WIDTH;

    if (this.currentCurrency === "TRY") {
      for (const el of [desktopEl, mobileEl]) {
        if (el) {
          el.textContent = "";
          el.hidden = true;
        }
      }
      return;
    }
    const p = this.buildExchangeRatesParts();
    const html = p
      ? `<span class="qct-currency-rate__main">${this.e(`Döviz Kuru Satış : ${p.ratesSegment}`)}</span>${
          p.dateStr.trim()
            ? `<span class="qct-currency-rate__date"> (${this.e(p.dateStr.trim())} tarihli)</span>`
            : ""
        }`
      : `<span class="qct-currency-rate__main">—</span>`;

    if (desktopEl) {
      desktopEl.innerHTML = html;
      desktopEl.hidden = false;
    }
    if (mobileEl) {
      if (isMobileViewport) {
        mobileEl.textContent = "";
        mobileEl.hidden = true;
      } else {
        mobileEl.innerHTML = html;
        mobileEl.hidden = false;
      }
    }
  }

  private updateViewModeButtons(): void {
    if (!this.root) return;

    const buttons = this.root.querySelectorAll("[data-action='set-view-mode']");
    buttons.forEach((btn) => {
      const mode = (btn as HTMLElement).getAttribute("data-view-mode");
      btn.classList.toggle("active", mode === this.viewMode);
    });
  }

  private changeCurrency(currency: string): void {
    if (!this.currencies[currency]) return;
    this.currentCurrency = currency;
    this.root
      ?.querySelector("details.qct-currency-mobile")
      ?.removeAttribute("open");
    this.updateCurrencyButtons();
    this.renderTable();
    this.updateSelectedTotal();
  }

  private selectItem(itemId: number, supplierId: number): void {
    const item = this.items.find((i) => i.id === itemId);
    const quote = item?.quotes.find((q) => q.supplierId === supplierId);
    if (!item || !quote) return;
    let ids = [...this.getSelectedSupplierIds(itemId)];
    const idx = ids.indexOf(supplierId);

    if (
      this.enableMultiSupplierSelection &&
      this.enableAlinacakMiktarInput &&
      item &&
      quote
    ) {
      if (idx >= 0) {
        ids = ids.filter((x) => x !== supplierId);
        delete this.siparisQtyByQuote[this.siparisQuoteKey(itemId, supplierId)];
        if (ids.length === 0) {
          delete this.selectedSupplierIdsByItem[itemId];
        } else {
          this.selectedSupplierIdsByItem[itemId] = ids;
        }
      } else {
        ids.push(supplierId);
        this.selectedSupplierIdsByItem[itemId] = ids;
        if (this.enableAlinacakMiktarInput) {
          const k = this.siparisQuoteKey(itemId, supplierId);
          if (this.siparisQtyByQuote[k] === undefined) {
            const minQ = this.minSiparisForQuote(quote);
            const maxQ = this.maxAlinacakForQuote(item, quote);
            this.siparisQtyByQuote[k] = this.normalizeSiparisQtyClamped(
              item,
              quote.teklifMiktari,
              minQ,
              maxQ,
            );
          }
        }
        this.applySiparisClampsForItem(itemId);
      }
    } else {
      if (idx >= 0) {
        delete this.selectedSupplierIdsByItem[itemId];
        this.clearSiparisForItem(itemId);
      } else {
        const prev = ids[0];
        if (prev != null && prev !== supplierId) {
          delete this.siparisQtyByQuote[this.siparisQuoteKey(itemId, prev)];
        }
        this.selectedSupplierIdsByItem[itemId] = [supplierId];
        if (this.enableAlinacakMiktarInput && item && quote) {
          const k = this.siparisQuoteKey(itemId, supplierId);
          if (this.siparisQtyByQuote[k] === undefined) {
            const minQ = this.minSiparisForQuote(quote);
            const maxQ = this.maxAlinacakForQuote(item, quote);
            this.siparisQtyByQuote[k] = this.normalizeSiparisQtyClamped(
              item,
              quote.teklifMiktari,
              minQ,
              maxQ,
            );
          }
        }
      }
    }
    this.renderTable();
    this.updateSelectedTotal();
  }

  public setViewMode(mode: MukayeseViewMode): void {
    this.viewMode = mode;
    this.setRootStateAttributes();
    this.renderHeader();
    this.renderTable();
    this.updateSelectedTotal();
    this.updateViewModeButtons();
  }

  public getViewMode(): MukayeseViewMode {
    return this.viewMode;
  }

  private getTeklifGrupNoForExport(): string {
    const v = this.root?.getAttribute("data-teklif-grup-no");
    if (v != null && v.trim() !== "") return v.trim();
    return "TG-2026-001";
  }

  private getDocumentDateIsoForExport(): string {
    const v = this.root?.getAttribute("data-document-date");
    if (v != null && /^\d{4}-\d{2}-\d{2}$/.test(v.trim())) return v.trim();
    return new Date().toISOString().slice(0, 10);
  }

  private getKararSonucuForExport(): string | undefined {
    try {
      const ctrl = this.form?.txtKararSonucu;
      if (ctrl != null) {
        const raw =
          typeof ctrl.text === "string"
            ? ctrl.text
            : typeof ctrl.value === "string"
              ? ctrl.value
              : (ctrl.text ?? ctrl.value);
        if (raw != null && String(raw).trim() !== "") return String(raw).trim();
      }
    } catch {
      /* form kontrolü yok */
    }
    const v = this.root?.getAttribute("data-karar-sonucu");
    if (v != null && v.trim() !== "") return v.trim();
    return undefined;
  }

  private sanitizeExportFilenameSegment(raw: string): string {
    let t = raw.trim();
    if (!t) return "Grup";
    t = t.replace(/[<>:"\/\\|?*\u0000-\u001f]/g, "");
    t = t.replace(/\s+/g, "_");
    return t.length > 80 ? t.slice(0, 80) : t;
  }

  private buildExportDownloadBasename(): string {
    const grup = this.sanitizeExportFilenameSegment(
      this.getTeklifGrupNoForExport(),
    );
    const dateStr = this.getDocumentDateIsoForExport().replace(/-/g, "");
    return `Mukayese_${grup}_${dateStr}`;
  }

  private buildExportData(): ExportData {
    try {
      const fn = this.form?.syncMukayeseItemsFromGridForExport;
      if (typeof fn === "function") {
        fn.call(this.form);
      }
    } catch (e) {
      console.error("[MukayeseTablosu] syncMukayeseItemsFromGridForExport", e);
    }

    const cv = (n: number) => this.convertPrice(n);
    const totals = this.getTotalsBySupplier().map((t) => cv(t));

    return {
      currency: this.currentCurrency,
      currencySymbol: this.getCurrencySymbol(),
      currencyExchangeRateNote: this.buildCurrencyExchangeRateNote(),
      teklifGrupNo: this.getTeklifGrupNoForExport(),
      documentDate: this.getDocumentDateIsoForExport(),
      kararSonucu: this.getKararSonucuForExport(),
      items: this.items.map((item) => {
        const unitPricesConv = item.quotes.map((q) => cv(q.unitPrice));
        const minUnitPrice =
          unitPricesConv.length > 0 ? Math.min(...unitPricesConv) : 0;
        const maxUnitPrice =
          unitPricesConv.length > 0 ? Math.max(...unitPricesConv) : 0;
        const selIds = this.getSelectedSupplierIds(item.id);
        const primarySid = selIds[0];

        return {
          material: item.material,
          code: item.code,
          quantity: item.quantity,
          unit: item.unit,
          itemId: item.id,
          selectedSupplierId: primarySid !== undefined ? primarySid : null,
          ...(this.enableMultiSupplierSelection &&
          this.enableAlinacakMiktarInput &&
          selIds.length > 1
            ? {
                supplierAllocations: selIds.map((sid) => {
                  const q = item.quotes.find((x) => x.supplierId === sid)!;
                  return {
                    supplierId: sid,
                    alinacakMiktar: this.getEffectiveSiparisQty(item, q),
                  };
                }),
              }
            : {}),
          requestTerminDate: item.requestTerminDate,
          vatRate:
            item.vatRate != null && item.vatRate !== ""
              ? this.formatKdvDisplay(item.vatRate)
              : undefined,
          requestNumbers: item.requestNumbers,
          requestNumbersList: item.requestNumbersList,
          justification: item.justification,
          itemType: item.itemType,
          mainGroup: item.mainGroup,
          subGroup: item.subGroup,
          brand: item.brand,
          model: item.model,
          kikArticle: item.kikArticle,
          quotes: item.quotes.map((quote) => {
            const unitConv = cv(quote.unitPrice);
            return {
              supplierId: quote.supplierId,
              supplierName: quote.supplierName,
              teklifMiktari: quote.teklifMiktari,
              unitPrice: unitConv,
              total: cv(quote.total),
              isMin: unitPricesConv.length > 0 && unitConv === minUnitPrice,
              isMax: unitPricesConv.length > 0 && unitConv === maxUnitPrice,
              cariKodu: exportCariKoduForPdf(quote),
              teklifTalepNo: exportTeklifTalepNoForPdf(quote),
              ...(this.enableAlinacakMiktarInput &&
              this.isQuoteSelected(item.id, quote.supplierId)
                ? { alinacakMiktar: this.getEffectiveSiparisQty(item, quote) }
                : {}),
              lineTotalAdjusted: cv(
                this.lineTotalAdjustedForExport(item, quote),
              ),
              quoteTerminDate: quote.quoteTerminDate,
              ...(quote.iskontoOrani != null &&
              !Number.isNaN(Number(quote.iskontoOrani))
                ? { iskontoOrani: Number(quote.iskontoOrani) }
                : {}),
            };
          }),
        };
      }),
      totals,
      minTotal: totals.length ? Math.min(...totals) : 0,
      maxTotal: totals.length ? Math.max(...totals) : 0,
      selectedItems: { ...this.getSelectedItems() },
      selectedTotal: cv(this.getSelectedTotalRaw()),
      capAlinacakSumAtTalep: this.capAlinacakSumAtTalep,
    };
  }

  private getExportPdfUrl(): string {
    return `/TeklifDegerlendirme/ExportPdf`;
  }

  /** PDF’i JSON+Base64 döner — axios binary sorunlarında yedek (ExportDebug ile aynı kanal). */
  private getExportPdfBase64Url(): string {
    return `/TeklifDegerlendirme/ExportPdfBase64`;
  }

  private getExportExcelUrl(): string {
    return `/TeklifDegerlendirme/ExportExcel`;
  }

  private getExportWordUrl(): string {
    return `/TeklifDegerlendirme/ExportWord`;
  }

  /** Export ile aynı route kalıbı — sunucuda `ExportDebug` aksiyonu. */
  private getExportDebugUrl(): string {
    return `/TeklifDegerlendirme/ExportDebug`;
  }

  /**
   * PDF (ve yazdır) isteğinden hemen önce aynı payload ile ExportDebug’a POST atar.
   * Başarılı yanıt konsola yazılır; hata olursa PDF isteği gönderilmez.
   */
  private async postExportDebugProbe(payload: ExportData): Promise<unknown> {
    try {
      const raw = await this.form.fetch.post(this.getExportDebugUrl(), payload);
      const data = unwrapExportDebugEnvelope(raw);
      console.log("[ExportDebug] PDF öncesi sunucu yanıtı:", data);
      return data;
    } catch (error: unknown) {
      console.error("[ExportDebug] PDF öncesi hata:", error);
      throw parseExportHttpClientError(error, "ExportDebug (PDF öncesi)");
    }
  }

  /**
   * Manuel test: aynı probu çalıştırır, sonucu alert’te gösterir.
   * Konsol: `await tablo.debugExportPayload()`
   */
  public async debugExportPayload(): Promise<void> {
    const payload = this.buildExportData();
    try {
      const data = await this.postExportDebugProbe(payload);
      const text =
        typeof data === "string" ? data : JSON.stringify(data, null, 2);
      window.alert(
        text.length > 4500 ? `${text.slice(0, 4500)}\n… (kısaltıldı)` : text,
      );
    } catch (error: unknown) {
      const err = error as Error;
      window.alert(err.message);
    }
  }

  /**
   * Önce binary PDF (axios `responseType: 'blob'` — aksi halde PDF UTF-8 bozulur / 500 görünür).
   * Başarısızsa ExportPdfBase64 (ExportDebug ile aynı JSON yolu).
   */
  private async fetchPdfBlob(): Promise<Blob> {
    const payload = this.buildExportData();
    await this.postExportDebugProbe(payload);
    return this.fetchExportBlobWithBase64Fallback(payload, {
      binaryUrl: this.getExportPdfUrl(),
      base64Url: this.getExportPdfBase64Url(),
      mime: MIME_PDF,
      formatLabel: "PDF",
      base64Field: "pdfBase64",
      logPrefix: "PDF",
    });
  }

  /**
   * Binary export — `responseType: 'blob'` (axios). PDF / Excel / Word ortak.
   */
  private async fetchExportBlobBinaryPost(
    url: string,
    payload: ExportData,
    mimeType: string,
    formatLabel: string,
  ): Promise<Blob> {
    const post = this.form.fetch.post as (
      url: string,
      body: unknown,
      config?: Record<string, unknown>,
    ) => Promise<unknown>;
    const raw = await post(url, payload, { responseType: "blob" });

    if (
      raw != null &&
      typeof raw === "object" &&
      "status" in raw &&
      "data" in raw
    ) {
      const ax = raw as { status: number; data: unknown };
      if (ax.status >= 400) {
        let msg = "";
        if (ax.data instanceof Blob) {
          msg = (await ax.data.text()).slice(0, 4000);
        } else {
          msg = String(ax.data ?? "");
        }
        logExportErrorResponseBodyForCopy(msg);
        throw new Error(
          `${formatLabel} oluşturma hatası (${ax.status}): ${extractMessageFromExportErrorBodyText(msg)}`,
        );
      }
      if (ax.data instanceof Blob) {
        if (ax.data.size === 0) {
          throw new Error(`${formatLabel}: sunucu boş gövde döndü`);
        }
        return ax.data;
      }
      if (ax.data instanceof ArrayBuffer) {
        return new Blob([ax.data], { type: mimeType });
      }
    }

    const response = raw as Response;
    if (
      response != null &&
      typeof response === "object" &&
      typeof response.status === "number"
    ) {
      if (!response.ok) {
        const errorText = await response.text();
        logExportErrorResponseBodyForCopy(errorText);
        throw new Error(
          `${formatLabel} oluşturma hatası (${response.status}): ${extractMessageFromExportErrorBodyText(errorText)}`,
        );
      }
      return response.blob();
    }

    throw new Error(
      `${formatLabel}: form.fetch yanıtı tanınamadı (axios responseType:blob veya Fetch Response beklenir)`,
    );
  }

  /**
   * Önce binary blob; olmazsa ilgili Export*Base64 JSON yolu (PDF: pdfBase64, diğerleri: fileBase64).
   */
  private async fetchExportBlobWithBase64Fallback(
    payload: ExportData,
    options: {
      binaryUrl: string;
      base64Url: string;
      mime: string;
      formatLabel: string;
      base64Field: "pdfBase64" | "fileBase64";
      logPrefix: string;
    },
  ): Promise<Blob> {
    const { binaryUrl, base64Url, mime, formatLabel, base64Field, logPrefix } =
      options;
    try {
      return await this.fetchExportBlobBinaryPost(
        binaryUrl,
        payload,
        mime,
        formatLabel,
      );
    } catch (binaryErr: unknown) {
      console.warn(
        `[${logPrefix}] Binary indirme başarısız, Base64 deneniyor:`,
        binaryErr,
      );
    }
    try {
      const raw = await this.form.fetch.post(base64Url, payload);
      const b64 = extractFileBase64FromJsonEnvelope(raw, base64Field);
      if (b64 != null) return base64ToBlob(b64, mime);
      throw new Error(`${formatLabel}: Base64 alanı yok (${base64Field})`);
    } catch (error: unknown) {
      throw parseExportHttpClientError(error, `${formatLabel} (Base64)`);
    }
  }

  private async fetchExcelBlob(payload: ExportData): Promise<Blob> {
    return this.fetchExportBlobWithBase64Fallback(payload, {
      binaryUrl: this.getExportExcelUrl(),
      base64Url: "/TeklifDegerlendirme/ExportExcelBase64",
      mime: MIME_XLSX,
      formatLabel: "Excel",
      base64Field: "fileBase64",
      logPrefix: "Excel",
    });
  }

  private async fetchWordBlob(payload: ExportData): Promise<Blob> {
    return this.fetchExportBlobWithBase64Fallback(payload, {
      binaryUrl: this.getExportWordUrl(),
      base64Url: "/TeklifDegerlendirme/ExportWordBase64",
      mime: MIME_DOCX,
      formatLabel: "Word",
      base64Field: "fileBase64",
      logPrefix: "Word",
    });
  }

  private printPdfBlob(blob: Blob): void {
    const blobUrl = URL.createObjectURL(blob);
    const iframe = document.createElement("iframe");
    iframe.setAttribute(
      "style",
      "position:fixed;right:0;bottom:0;width:0;height:0;border:0;visibility:hidden;pointer-events:none",
    );
    iframe.src = blobUrl;
    document.body.appendChild(iframe);
    let printed = false;
    const trigger = (): void => {
      if (printed) return;
      const cw = iframe.contentWindow;
      if (!cw) return;
      printed = true;
      cw.focus();
      cw.print();
      setTimeout(() => {
        URL.revokeObjectURL(blobUrl);
        iframe.remove();
      }, 750);
    };
    iframe.onload = () => {
      setTimeout(trigger, 250);
    };
    setTimeout(() => {
      if (!printed) trigger();
    }, 1800);
  }

  private hasSelectionGaps(): boolean {
    return this.items.some(
      (item) =>
        item.quotes.length > 0 &&
        this.getSelectedSupplierIds(item.id).length === 0,
    );
  }

  private confirmProceedWithSelectionGaps(): boolean {
    if (!this.hasSelectionGaps()) return true;
    return window.confirm(
      "Bazı malzemelerde firma seçimi yapılmadı. Yine de devam etmek istiyor musunuz?",
    );
  }

  private async exportToFormat(format: "xlsx" | "pdf" | "docx"): Promise<void> {
    if (!this.confirmProceedWithSelectionGaps()) return;

    const payload = this.buildExportData();
    if (format === "xlsx") {
      if (this.onExport) {
        await this.onExport(payload);
        return;
      }
      try {
        const blob = await this.fetchExcelBlob(payload);
        const objectUrl = window.URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = objectUrl;
        a.download = `${this.buildExportDownloadBasename()}.xlsx`;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        window.URL.revokeObjectURL(objectUrl);
      } catch (error) {
        console.error("Excel export hatası:", error);
        const errorMessage =
          error instanceof Error ? error.message : "Bilinmeyen hata";
        alert("Excel dosyası oluşturulurken bir hata oluştu: " + errorMessage);
      }
      return;
    }

    if (format === "docx") {
      try {
        const blob = await this.fetchWordBlob(payload);
        const objectUrl = window.URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = objectUrl;
        a.download = `${this.buildExportDownloadBasename()}.docx`;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        window.URL.revokeObjectURL(objectUrl);
      } catch (error) {
        console.error("Word export hatası:", error);
        const errorMessage =
          error instanceof Error ? error.message : "Bilinmeyen hata";
        alert("Word dosyası oluşturulurken bir hata oluştu: " + errorMessage);
      }
      return;
    }

    try {
      const blob = await this.fetchPdfBlob();
      const objectUrl = window.URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = objectUrl;
      a.download = `${this.buildExportDownloadBasename()}.pdf`;
      document.body.appendChild(a);
      a.click();
      document.body.removeChild(a);
      window.URL.revokeObjectURL(objectUrl);
    } catch (error) {
      console.error("PDF export hatası:", error);
      const errorMessage =
        error instanceof Error ? error.message : "Bilinmeyen hata";
      alert("PDF dosyası oluşturulurken bir hata oluştu: " + errorMessage);
    }
  }

  private async exportToExcel(): Promise<void> {
    await this.exportToFormat("xlsx");
  }

  private generateShareLink(): void {
    console.log("[qct] Link üret — henüz uygulanmadı");
  }

  private async printMukayesePage(): Promise<void> {
    if (typeof window === "undefined") return;
    try {
      if (!this.confirmProceedWithSelectionGaps()) return;
      const blob = await this.fetchPdfBlob();
      this.printPdfBlob(blob);
    } catch (error) {
      console.error("Yazdırma (PDF) hatası:", error);
      const errorMessage =
        error instanceof Error ? error.message : "Bilinmeyen hata";
      alert("PDF oluşturulamadığı için yazdırılamıyor: " + errorMessage);
    }
  }
  private getItemById(itemId: number): Item | undefined {
    return this.items.find((i) => i.id === itemId);
  }

  private hideContextMenu(): void {
    if (!this.root) return;

    const menu = this.root.querySelector(
      "#qctContextMenu",
    ) as HTMLElement | null;
    if (!menu) return;

    menu.classList.add("qct-hidden");
    menu.style.left = "";
    menu.style.top = "";
    menu.innerHTML = "";
    this.contextMenuItemId = null;
    this.contextMenuSupplierId = null;
  }

  /** Menü butonunda saklanan id (document capture’ta sıfırlanan instance alanlarına yedek). */
  private parseMenuItemIdFromButton(btn: HTMLElement | null): number | null {
    if (!btn) return null;
    const raw = btn.getAttribute("data-menu-item-id");
    if (raw == null || String(raw).trim() === "") return null;
    const n = Number(String(raw).trim());
    return Number.isNaN(n) ? null : n;
  }

  private parseMenuSupplierIdFromButton(
    btn: HTMLElement | null,
  ): number | null {
    if (!btn) return null;
    const raw = btn.getAttribute("data-menu-supplier-id");
    if (raw == null || String(raw).trim() === "") return null;
    const n = Number(String(raw).trim());
    return Number.isNaN(n) ? null : n;
  }
  private showContextMenu(
    x: number,
    y: number,
    itemId: number | null,
    zone: "quote" | "sticky" | "item",
    supplierId?: number | null,
  ): void {
    if (!this.root) return;

    const menu = this.root.querySelector(
      "#qctContextMenu",
    ) as HTMLElement | null;
    if (!menu) return;

    if (zone === "sticky") {
      this.contextMenuItemId = null;
      this.contextMenuSupplierId = null;
    } else if (zone === "item") {
      this.contextMenuItemId = itemId;
      this.contextMenuSupplierId = null;
    } else {
      this.contextMenuItemId = itemId;
      this.contextMenuSupplierId = supplierId ?? null;
    }

    menu.innerHTML = this.buildContextMenuHtml(
      zone,
      this.contextMenuItemId,
      this.contextMenuSupplierId,
    );
    menu.classList.remove("qct-hidden");
    menu.style.left = `${x}px`;
    menu.style.top = `${y}px`;
  }

  /** Before save */
  private runSelectionCompletenessSimulation(): void {
    const r = this.validateSelectionCompleteness();
    console.log("[MukayeseTablosu] validateSelectionCompleteness()", r);
    if (r.isComplete) {
      alert(
        `Before save: tamam. Teklifli ${r.summary.itemsWithQuotes} kalemde seçim var.`,
      );
    } else {
      const codes = r.missingItems.map((m) => m.code).join(", ");
      alert(
        `Before save: eksik seçim (${r.missingItemIds.length} kalem). Kodlar: ${codes}`,
      );
    }
  }

  private attachEvents(): void {
    if (!this.root) return;

    this.root.addEventListener("click", async (ev) => {
      const target = ev.target as HTMLElement;
      if (!target) return;

      const currencyButton = target.closest(
        "[data-action='change-currency']",
      ) as HTMLElement | null;
      if (currencyButton) {
        const currency = currencyButton.getAttribute("data-currency");
        if (currency) {
          this.changeCurrency(currency);
        }
        return;
      }

      const modeButton = target.closest(
        "[data-action='set-view-mode']",
      ) as HTMLElement | null;
      if (modeButton) {
        const mode = modeButton.getAttribute(
          "data-view-mode",
        ) as MukayeseViewMode | null;
        if (mode === "column" || mode === "row" || mode === "card") {
          this.setViewMode(mode);
        }
        return;
      }

      const checkSel = target.closest(
        "[data-action='check-selection-completeness']",
      ) as HTMLElement | null;
      if (checkSel) {
        this.runSelectionCompletenessSimulation();
        return;
      }

      const stickyToggle = target.closest(
        "[data-action='toggle-column-sticky']",
      ) as HTMLElement | null;
      if (stickyToggle) {
        this.toggleColumnSticky();
        this.hideContextMenu();
        return;
      }

      const selectButton = target.closest(
        "[data-action='select-item']",
      ) as HTMLElement | null;
      if (selectButton) {
        const itemId = Number(selectButton.getAttribute("data-item-id"));
        const supplierId = Number(
          selectButton.getAttribute("data-supplier-id"),
        );

        if (!isNaN(itemId) && !isNaN(supplierId)) {
          this.selectItem(itemId, supplierId);
        }
        return;
      }

      const cardCollapseBtn = target.closest(
        "[data-action='toggle-item-card-collapse']",
      ) as HTMLElement | null;
      if (cardCollapseBtn) {
        const card = cardCollapseBtn.closest(
          ".qct-item-card",
        ) as HTMLElement | null;
        if (card) {
          const collapsed = card.classList.toggle("qct-item-card--collapsed");
          cardCollapseBtn.setAttribute(
            "aria-expanded",
            collapsed ? "false" : "true",
          );
          this.syncCardCollapseAllToggleButtons();
          requestAnimationFrame(() => {
            this.syncCardOfferRibbons();
          });
        }
        return;
      }

      const toggleAllCardsBtn = target.closest(
        "[data-action='toggle-all-item-cards']",
      ) as HTMLElement | null;
      if (toggleAllCardsBtn) {
        if (!this.root) return;
        const container = this.root.querySelector("#qctMobileRowCards");
        if (!container) return;
        const cardEls =
          container.querySelectorAll<HTMLElement>(".qct-item-card");
        if (!cardEls.length) return;
        const allCollapsed = Array.from(cardEls).every((c) =>
          c.classList.contains("qct-item-card--collapsed"),
        );
        const nextCollapsed = !allCollapsed;
        cardEls.forEach((card) => {
          card.classList.toggle("qct-item-card--collapsed", nextCollapsed);
          const t = card.querySelector<HTMLButtonElement>(
            '[data-action="toggle-item-card-collapse"]',
          );
          if (t) {
            t.setAttribute("aria-expanded", nextCollapsed ? "false" : "true");
          }
        });
        this.syncCardCollapseAllToggleButtons();
        requestAnimationFrame(() => {
          this.syncCardOfferRibbons();
        });
        return;
      }

      const exportFormatBtn = target.closest(
        "[data-action='export-format']",
      ) as HTMLElement | null;
      if (exportFormatBtn) {
        const fmt = exportFormatBtn.getAttribute("data-format");
        if (fmt === "xlsx" || fmt === "pdf" || fmt === "docx") {
          const details = exportFormatBtn.closest("details.qct-download-menu");
          if (details) details.removeAttribute("open");
          await this.exportToFormat(fmt);
        }
        return;
      }

      const linkGen = target.closest(
        "[data-action='generate-link']",
      ) as HTMLElement | null;
      if (linkGen) {
        this.generateShareLink();
        return;
      }

      const printBtn = target.closest(
        "[data-action='print-page']",
      ) as HTMLElement | null;
      if (printBtn) {
        void this.printMukayesePage();
        return;
      }

      const exportButton = target.closest(
        "[data-action='export-excel']",
      ) as HTMLElement | null;
      if (exportButton) {
        await this.exportToFormat("xlsx");
        return;
      }

      const startButton = target.closest(
        "[data-action='start-order']",
      ) as HTMLElement | null;
      if (startButton) {
        return;
      }

      const malzemeCardButton = target.closest(
        "[data-action='open-malzeme-card']",
      ) as HTMLElement | null;
      if (malzemeCardButton) {
        const savedItemId =
          this.parseMenuItemIdFromButton(malzemeCardButton) ??
          this.contextMenuItemId;
        this.hideContextMenu();
        if (savedItemId == null || Number.isNaN(Number(savedItemId))) {
          return;
        }
        const item = this.getItemById(savedItemId);
        if (this.onOpenMalzemeCard) {
          await this.onOpenMalzemeCard(item ?? null);
        } else {
          console.log(
            "[MukayeseTablosu] Malzeme kartı (onOpenMalzemeCard atanmadı)",
            { item },
          );
        }
        return;
      }

      const teklifFormButton = target.closest(
        "[data-action='open-teklif-form']",
      ) as HTMLElement | null;
      if (teklifFormButton) {
        const savedItemId =
          this.parseMenuItemIdFromButton(teklifFormButton) ??
          this.contextMenuItemId;
        const savedSupplierId =
          this.parseMenuSupplierIdFromButton(teklifFormButton) ??
          this.contextMenuSupplierId;
        this.hideContextMenu();

        if (savedSupplierId == null || Number.isNaN(Number(savedSupplierId))) {
          return;
        }

        const item =
          savedItemId != null ? this.getItemById(savedItemId) : undefined;

        let quote: Quote | undefined;
        let firma: { supplierId: number; supplierName: string } | null = null;

        if (item) {
          quote = findQuoteBySupplierId(item, savedSupplierId);
          firma = quote
            ? {
                supplierId: quote.supplierId,
                supplierName: quote.supplierName,
              }
            : null;
          const sup = this.getSuppliers().find(
            (s) => Number(s.supplierId) === Number(savedSupplierId),
          );
          if (!firma && sup) {
            firma = {
              supplierId: sup.supplierId,
              supplierName: sup.supplierName,
            };
          }
        } else {
          const sup = this.getSuppliers().find(
            (s) => Number(s.supplierId) === Number(savedSupplierId),
          );
          firma = sup
            ? { supplierId: sup.supplierId, supplierName: sup.supplierName }
            : null;
        }

        if (this.onOpenTeklifForm) {
          await this.onOpenTeklifForm(item ?? null, savedSupplierId);
        } else {
          console.log(
            "[MukayeseTablosu] Teklif formu (onOpenTeklifForm atanmadı)",
            {
              kalem: item,
              firma,
              quote,
            },
          );
        }
        return;
      }

      const cariCardButton = target.closest(
        "[data-action='open-cari-card']",
      ) as HTMLElement | null;
      if (cariCardButton) {
        const savedItemId =
          this.parseMenuItemIdFromButton(cariCardButton) ??
          this.contextMenuItemId;
        const savedSupplierId =
          this.parseMenuSupplierIdFromButton(cariCardButton) ??
          this.contextMenuSupplierId;
        this.hideContextMenu();

        if (savedSupplierId == null || Number.isNaN(Number(savedSupplierId))) {
          return;
        }

        const item =
          savedItemId != null ? this.getItemById(savedItemId) : undefined;

        let quote: Quote | undefined;
        let firma: { supplierId: number; supplierName: string } | null = null;

        if (item) {
          quote = findQuoteBySupplierId(item, savedSupplierId);
          firma = quote
            ? {
                supplierId: quote.supplierId,
                supplierName: quote.supplierName,
              }
            : null;
          const sup = this.getSuppliers().find(
            (s) => Number(s.supplierId) === Number(savedSupplierId),
          );
          if (!firma && sup) {
            firma = {
              supplierId: sup.supplierId,
              supplierName: sup.supplierName,
            };
          }
        } else {
          const sup = this.getSuppliers().find(
            (s) => Number(s.supplierId) === Number(savedSupplierId),
          );
          firma = sup
            ? { supplierId: sup.supplierId, supplierName: sup.supplierName }
            : null;
        }

        if (this.onOpenCariCard) {
          await this.onOpenCariCard(item ?? null, savedSupplierId);
        } else {
          console.log(
            "[MukayeseTablosu] Cari kartı (onOpenCariCard atanmadı)",
            {
              kalem: item,
              firma,
              quote,
            },
          );
        }
        return;
      }

      const talepFormButton = target.closest(
        "[data-action='open-talep-form']",
      ) as HTMLElement | null;
      if (talepFormButton) {
        const savedItemId =
          this.parseMenuItemIdFromButton(talepFormButton) ??
          this.contextMenuItemId;
        this.hideContextMenu();
        if (savedItemId == null || Number.isNaN(Number(savedItemId))) {
          return;
        }
        const item = this.getItemById(savedItemId);
        if (this.onOpenTalepForm) {
          await this.onOpenTalepForm(item ?? null);
        } else {
          console.log(
            "[MukayeseTablosu] Talep formu (onOpenTalepForm atanmadı)",
            { item },
          );
        }
        return;
      }
    });
    this.root.addEventListener("contextmenu", (ev) => {
      const target =
        ev.target instanceof Element
          ? ev.target
          : (ev.target as Node | null)?.parentElement;
      if (!target) {
        this.hideContextMenu();
        return;
      }

      const stickyTh = target.closest(
        "thead .qct-th-sticky-group, thead .qct-sticky-col",
      ) as HTMLElement | null;
      const desktop =
        typeof window !== "undefined" && window.innerWidth > MOBILE_MAX_WIDTH;
      if (
        stickyTh &&
        this.root!.contains(stickyTh) &&
        this.viewMode === "column" &&
        desktop
      ) {
        ev.preventDefault();
        this.showContextMenu(ev.clientX, ev.clientY, null, "sticky");
        return;
      }

      if (!this.root) return;
      const table = this.root.querySelector("table");
      const mobileCards = this.root.querySelector("#qctMobileRowCards");

      const quoteHit =
        (target.closest('[data-context-zone="quote"]') as HTMLElement | null) ||
        (target.closest("[data-supplier-id]") as HTMLElement | null);
      const quoteInScope =
        quoteHit &&
        (table?.contains(quoteHit) || mobileCards?.contains(quoteHit));
      if (quoteInScope) {
        const supplierIdRaw = quoteHit.getAttribute("data-supplier-id");
        if (supplierIdRaw == null || String(supplierIdRaw).trim() === "") {
          this.hideContextMenu();
          return;
        }
        const supplierId = Number(String(supplierIdRaw).trim());
        if (Number.isNaN(supplierId)) {
          this.hideContextMenu();
          return;
        }
        const itemIdAttr = quoteHit.getAttribute("data-item-id");
        let itemId: number | null = null;
        if (itemIdAttr != null && String(itemIdAttr).trim() !== "") {
          const n = Number(String(itemIdAttr).trim());
          if (!Number.isNaN(n)) itemId = n;
        }
        ev.preventDefault();
        this.showContextMenu(
          ev.clientX,
          ev.clientY,
          itemId,
          "quote",
          supplierId,
        );
        return;
      }

      const itemHit = target.closest(
        '[data-context-zone="item"]',
      ) as HTMLElement | null;
      const itemInScope =
        itemHit && (table?.contains(itemHit) || mobileCards?.contains(itemHit));
      if (itemInScope) {
        const itemIdRaw = itemHit.getAttribute("data-item-id");
        if (itemIdRaw == null || String(itemIdRaw).trim() === "") {
          this.hideContextMenu();
          return;
        }
        const itemId = Number(String(itemIdRaw).trim());
        if (Number.isNaN(itemId)) {
          this.hideContextMenu();
          return;
        }
        ev.preventDefault();
        this.showContextMenu(ev.clientX, ev.clientY, itemId, "item");
        return;
      }

      this.hideContextMenu();
    });

    if (this.enableAlinacakMiktarInput) {
      this.root.addEventListener("input", (ev) => {
        const el = ev.target as HTMLElement;
        if (el.getAttribute("data-action") === "siparis-qty") {
          this.onSiparisInput(el as HTMLInputElement);
        }
      });
      this.root.addEventListener("keydown", (ev) => {
        this.onSiparisKeydown(ev);
      });
      this.root.addEventListener("beforeinput", (ev) => {
        this.onSiparisBeforeInput(ev);
      });
      this.root.addEventListener("focusout", (ev) => {
        const el = ev.target as HTMLElement;
        if (el.getAttribute("data-action") === "siparis-qty") {
          this.onSiparisBlur(el as HTMLInputElement);
        }
      });
    }

    const clickInsideDownloadMenu = (ev: MouseEvent): boolean => {
      const path =
        typeof ev.composedPath === "function" ? ev.composedPath() : [];
      for (const n of path) {
        if (n instanceof Element && n.closest(".qct-download-menu")) {
          return true;
        }
      }
      const t = ev.target;
      return t instanceof Element && !!t.closest(".qct-download-menu");
    };

    document.addEventListener(
      "click",
      (ev) => {
        const t = ev.target;
        if (t instanceof Element && t.closest("#qctContextMenu")) {
          return;
        }
        this.hideContextMenu();
        if (clickInsideDownloadMenu(ev)) return;
        const scope = this.root ?? document;
        scope
          .querySelectorAll("details.qct-download-menu[open]")
          .forEach((d) => {
            d.removeAttribute("open");
          });
      },
      true,
    );
  }

  public setItems(items: Item[]): void {
    this.items = items || [];
    this.selectedSupplierIdsByItem = {};
    this.siparisQtyByQuote = {};
    this.supplierListCache = null;
    this.renderHeader();
    this.renderTable();
    this.updateSelectedTotal();
  }

  public getItems(): Item[] {
    return [...this.items];
  }

  public getSelectedItems(): Record<number, number> {
    const out: Record<number, number> = {};
    for (const [k, ids] of Object.entries(this.selectedSupplierIdsByItem)) {
      if (ids.length > 0) out[Number(k)] = ids[0];
    }
    return out;
  }

  public getExportData(): ExportData {
    return this.buildExportData();
  }

  /**
   * Before save / kayıt öncesi: tüm teklifli kalemlerde firma seçilmiş mi kontrolü.
   * Örnek: `const r = table.validateSelectionCompleteness(); if (!r.isComplete) { cancel(); }`
   */
  public validateSelectionCompleteness(): MukayeseSelectionCompletenessResult {
    return evaluateMukayeseSelectionCompleteness(
      this.items,
      this.selectedSupplierIdsByItem,
    );
  }
}
