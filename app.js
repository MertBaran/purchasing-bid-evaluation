import { siparisFormDevModeFromLocation, mountSiparisFormDev, } from "./siparisFormDev.js";
const DEFAULT_FX_RATE_DATE = "2026-04-14";
const DEFAULT_TRY_PER_USD = 44.7278;
const DEFAULT_TRY_PER_EUR = 52.7229;
const DEFAULT_TRY_PER_GBP = 60.6833;
const DEFAULT_CURRENCIES = {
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
let currencies = { ...DEFAULT_CURRENCIES };
let currencyCodes = [...DEFAULT_CURRENCY_CODES];
// Global state
let currentCurrency = "TRY";
/** Kalem başına seçili firma id listesi (benzersiz) */
let selectedSupplierIdsByItem = {};
/** Kalem–firma bazında alınacak miktar (≤ teklif miktarı); anahtar: `${itemId}-${supplierId}` */
let siparisQtyByQuote = {};
let viewMode = "column";
const COLUMN_STICKY_STORAGE_KEY = "qct-mukayese-column-sticky";
/** Kolon görünümü — masaüstünde malzeme sticky (sessionStorage ile hatırlanır) */
let columnStickyEnabled = true;
/** Son resize’ta dar ekran mıydı? */
let lastBreakpointWasMobile = false;
/**
 * Alınacak miktarı: teklif hücresinde kullanıcı girişi.
 * `false`: Alınacak sütunu/kart alanı yok; satır tutarı teklif miktarı × birim fiyat.
 * `true`: Kolon, satır ve kartta Alınacak sütunu ve input açılır.
 * Harici sisteme kopyalanan tablo bileşenindeki `ENABLE_ALINACAK_MIKTAR_INPUT` ile aynı değerde tutun.
 */
const ENABLE_ALINACAK_MIKTAR_INPUT = true;
const ENABLE_MULTI_SUPPLIER_SELECTION = ENABLE_ALINACAK_MIKTAR_INPUT && true;
const CAP_ALINACAK_SUM_AT_TALEP = ENABLE_ALINACAK_MIKTAR_INPUT && ENABLE_MULTI_SUPPLIER_SELECTION && false;
const DEFAULT_SATIN_ALMA_YONTEMI = "KISMI";
const SATIN_ALMA_YONTEMI_STORAGE_KEY = "qct-satin-alma-yontemi";
let satinAlmaYontemi = DEFAULT_SATIN_ALMA_YONTEMI;
function normalizeSatinAlmaYontemi(raw) {
    const s = String(raw ?? "")
        .trim()
        .toUpperCase();
    return s === "GENEL" ? "GENEL" : "KISMI";
}
function getSatinAlmaYontemi() {
    if (typeof window !== "undefined") {
        const override = window.__QCT_SATIN_ALMA_YONTEMI__;
        if (override != null && String(override).trim() !== "") {
            return normalizeSatinAlmaYontemi(override);
        }
    }
    return satinAlmaYontemi;
}
function setSatinAlmaYontemi(value) {
    satinAlmaYontemi = normalizeSatinAlmaYontemi(value);
    if (typeof window !== "undefined") {
        window.__QCT_SATIN_ALMA_YONTEMI__ = satinAlmaYontemi;
        try {
            sessionStorage.setItem(SATIN_ALMA_YONTEMI_STORAGE_KEY, satinAlmaYontemi);
        }
        catch {
            /* ignore */
        }
    }
    syncSatinAlmaYontemiUi();
    applyOptimalSelectionBySatinAlmaYontemi();
    renderTable();
    updateSelectedTotal();
}
function loadSatinAlmaYontemiFromStorage() {
    if (typeof window === "undefined")
        return;
    try {
        const stored = sessionStorage.getItem(SATIN_ALMA_YONTEMI_STORAGE_KEY);
        if (stored)
            satinAlmaYontemi = normalizeSatinAlmaYontemi(stored);
    }
    catch {
        /* ignore */
    }
}
function syncSatinAlmaYontemiUi() {
    const v = getSatinAlmaYontemi();
    getQctScope()
        .querySelectorAll('input[name="qctSatinAlmaYontemi"]')
        .forEach((el) => {
        el.checked = el.value === v;
    });
    const bar = getQctScope().querySelector(".qct-teklif-grup-bar");
    bar?.setAttribute("data-satin-alma-yontemi", v);
}
function initSatinAlmaYontemiControl() {
    loadSatinAlmaYontemiFromStorage();
    syncSatinAlmaYontemiUi();
    getQctScope()
        .querySelectorAll('input[name="qctSatinAlmaYontemi"]')
        .forEach((el) => {
        el.addEventListener("change", () => {
            if (!el.checked)
                return;
            setSatinAlmaYontemi(normalizeSatinAlmaYontemi(el.value));
        });
    });
}
/**
 * Mukayese tablosu salt okunur mod.
 * Dev/test: `window.__QCT_READ_ONLY__ = false` ile kapatılabilir.
 */
const READ_ONLY = false;
function isReadOnly() {
    if (typeof window !== "undefined") {
        const override = window
            .__QCT_READ_ONLY__;
        if (typeof override === "boolean")
            return override;
    }
    return READ_ONLY;
}
function selectButtonHtml(isSelected, itemId, supplierId) {
    const ro = isReadOnly();
    const dis = ro ? ' disabled aria-disabled="true" tabindex="-1"' : "";
    const title = ro ? ' title="Salt okunur mod"' : "";
    const cls = `select-btn${isSelected ? " selected" : ""}${ro ? " select-btn--readonly" : ""}`;
    return `<button type="button" class="${cls}" data-action="select-item" data-item-id="${itemId}" data-supplier-id="${supplierId}"${dis}${title}>${isSelected ? "✓" : ""}</button>`;
}
function syncReadOnlyToolbar(rootEl) {
    if (!rootEl)
        return;
    rootEl.setAttribute("data-read-only", isReadOnly() ? "1" : "0");
}
const MATERIAL_DETAIL_COLUMNS = [
    { id: "idx", label: "#", stickyIndex: 0, widthPx: 44, hideable: false },
    {
        id: "material",
        label: "Malzeme Adı",
        stickyIndex: 1,
        widthPx: 350,
        hideable: false,
    },
    { id: "code", label: "Kodu", stickyIndex: 2, widthPx: 150, hideable: false },
    {
        id: "itemType",
        label: "Tipi",
        stickyIndex: 3,
        widthPx: 112,
        hideable: true,
    },
    { id: "brand", label: "Marka", stickyIndex: 4, widthPx: 120, hideable: true },
    { id: "model", label: "Model", stickyIndex: 5, widthPx: 140, hideable: true },
    {
        id: "mainGroup",
        label: "Ana Grup",
        stickyIndex: 6,
        widthPx: 112,
        hideable: true,
    },
    {
        id: "subGroup",
        label: "Alt Grup",
        stickyIndex: 7,
        widthPx: 104,
        hideable: true,
    },
    {
        id: "quantity",
        label: "Miktar",
        stickyIndex: 8,
        widthPx: 100,
        hideable: true,
    },
    { id: "unit", label: "Birim", stickyIndex: 9, widthPx: 80, hideable: true },
    {
        id: "requestTermin",
        label: "İstenen Teslim Tarihi",
        stickyIndex: 10,
        widthPx: 156,
        hideable: true,
    },
    {
        id: "vat",
        label: "KDV (%)",
        stickyIndex: 11,
        widthPx: 100,
        hideable: true,
    },
];
const LEFT_COL_COUNT = MATERIAL_DETAIL_COLUMNS.length;
const MATERIAL_COL_HIDDEN_STORAGE_KEY = "qct-mukayese-hidden-material-cols";
/** Kolon görünümü — session yokken gizli: Ana Grup, Alt Grup */
const DEFAULT_HIDDEN_MATERIAL_COLS = [
    "mainGroup",
    "subGroup",
];
let hiddenMaterialCols = new Set();
const DEFAULT_ITEM_FILTER = {
    search: "",
};
let itemFilter = { ...DEFAULT_ITEM_FILTER };
let itemFilterSearchDebounce = null;
const SUPPLIER_SUBCOL_COUNT = ENABLE_ALINACAK_MIKTAR_INPUT ? 6 : 5;
/** Satır görünümü: sol blok + firma + teklif sütunları (Alınacak açıksa +1) */
const ROW_VIEW_QUOTE_COL_COUNT = ENABLE_ALINACAK_MIKTAR_INPUT ? 7 : 6;
/** Tablet / telefon — bu genişlik ve altında satır görünümü (otomatik) */
const MOBILE_MAX_WIDTH = 1024;
/** Demo: kolon/s satır görünümü sütun genişliği (sessionStorage). */
const DEMO_COL_WIDTH_STORAGE_KEY = "qct-demo-col-widths-v1";
let demoColWidthOverrides = {};
const ROW_MATERIAL_DEFAULT_WIDTHS = {
    0: 38,
    1: 120,
    2: 84,
    3: 92,
    4: 108,
    5: 124,
    6: 92,
    7: 88,
    8: 68,
    9: 60,
    10: 112,
    11: 84,
};
const COLUMN_QUOTE_COL_RESIZE_DEFS = [
    { key: "qty", cssVar: "--qct-col-qty-w", default: 100, min: 72, max: 160 },
    ...(ENABLE_ALINACAK_MIKTAR_INPUT
        ? [
            {
                key: "siparis",
                cssVar: "--qct-col-siparis-w",
                default: 118,
                min: 88,
                max: 180,
            },
        ]
        : []),
    {
        key: "unit-price",
        cssVar: "--qct-col-unit-price-w",
        default: 130,
        min: 96,
        max: 220,
    },
    {
        key: "total",
        cssVar: "--qct-col-total-w",
        default: 140,
        min: 104,
        max: 240,
    },
    {
        key: "termin",
        cssVar: "--qct-col-termin-w",
        default: 140,
        min: 96,
        max: 220,
    },
    {
        key: "select",
        cssVar: "--qct-col-select-w",
        default: 136,
        min: 80,
        max: 200,
    },
];
const ROW_QUOTE_COL_RESIZE_DEFS = [
    {
        key: "firma",
        cssVar: "--qct-row-col-min-firma",
        default: 176,
        min: 100,
        max: 320,
    },
    { key: "qty", cssVar: "--qct-row-col-min-qty", default: 94, min: 68, max: 150 },
    ...(ENABLE_ALINACAK_MIKTAR_INPUT
        ? [
            {
                key: "siparis",
                cssVar: "--qct-row-col-min-siparis",
                default: 112,
                min: 80,
                max: 180,
            },
        ]
        : []),
    {
        key: "unit-price",
        cssVar: "--qct-row-col-min-unit",
        default: 122,
        min: 88,
        max: 220,
    },
    {
        key: "total",
        cssVar: "--qct-row-col-min-total-col",
        default: 132,
        min: 96,
        max: 240,
    },
    {
        key: "termin",
        cssVar: "--qct-row-col-min-termin-q",
        default: 112,
        min: 80,
        max: 200,
    },
    {
        key: "select",
        cssVar: "--qct-row-col-min-select",
        default: 90,
        min: 64,
        max: 140,
    },
];
function loadDemoColWidthOverrides() {
    demoColWidthOverrides = {};
    try {
        const raw = sessionStorage.getItem(DEMO_COL_WIDTH_STORAGE_KEY);
        if (!raw)
            return;
        const parsed = JSON.parse(raw);
        if (!parsed || typeof parsed !== "object")
            return;
        for (const [k, v] of Object.entries(parsed)) {
            if (typeof v === "number" && Number.isFinite(v)) {
                demoColWidthOverrides[k] = v;
            }
        }
    }
    catch {
        demoColWidthOverrides = {};
    }
}
function saveDemoColWidthOverrides() {
    try {
        sessionStorage.setItem(DEMO_COL_WIDTH_STORAGE_KEY, JSON.stringify(demoColWidthOverrides));
    }
    catch {
        /* ignore */
    }
}
function clampDemoColWidth(w, min, max) {
    return Math.max(min, Math.min(max, Math.round(w)));
}
function getStoredDemoColWidth(storageKey, defaultPx, minPx, maxPx) {
    const o = demoColWidthOverrides[storageKey];
    if (o == null || !Number.isFinite(o))
        return defaultPx;
    return clampDemoColWidth(o, minPx, maxPx);
}
function setStoredDemoColWidth(storageKey, px, minPx, maxPx) {
    demoColWidthOverrides[storageKey] = clampDemoColWidth(px, minPx, maxPx);
    saveDemoColWidthOverrides();
}
function getMaterialColDefaultWidthPx(def) {
    if (viewMode === "row") {
        return ROW_MATERIAL_DEFAULT_WIDTHS[def.stickyIndex] ?? def.widthPx;
    }
    return def.widthPx;
}
function getMaterialColWidthBounds(def) {
    const defW = getMaterialColDefaultWidthPx(def);
    const max = Math.round(defW * 2.5);
    if (viewMode === "column") {
        if (def.id === "unit") {
            return { min: 52, max };
        }
        if (def.id === "requestTermin") {
            return { min: 108, max };
        }
    }
    return {
        min: Math.max(28, Math.round(defW * 0.55)),
        max,
    };
}
function getMaterialColWidthPx(def) {
    const defW = getMaterialColDefaultWidthPx(def);
    const { min, max } = getMaterialColWidthBounds(def);
    const scope = viewMode === "row" ? "row" : "column";
    return getStoredDemoColWidth(`${scope}:mat:${def.id}`, defW, min, max);
}
function getQuoteColWidthPx(scope, def) {
    return getStoredDemoColWidth(`${scope}:quote:${def.key}`, def.default, def.min, def.max);
}
function sumColumnQuoteBlockWidthPx() {
    return COLUMN_QUOTE_COL_RESIZE_DEFS.reduce((sum, def) => sum + getQuoteColWidthPx("column", def), 0);
}
function syncColumnTableMinWidth(table) {
    if (viewMode !== "column")
        return;
    let materialSpan = 0;
    for (const def of MATERIAL_DETAIL_COLUMNS) {
        if (def.hideable && isMaterialColHidden(def.id))
            continue;
        materialSpan += getMaterialColWidthPx(def);
    }
    const supplierCount = getSuppliers().length;
    const minW = materialSpan + supplierCount * sumColumnQuoteBlockWidthPx();
    table.style.setProperty("--qct-column-table-min-w", `${minW}px`);
}
function getRowLayoutColumnWidthsPx() {
    const widths = [];
    for (const def of MATERIAL_DETAIL_COLUMNS) {
        if (def.hideable && isMaterialColHidden(def.id))
            continue;
        widths.push(getMaterialColWidthPx(def));
    }
    for (const def of ROW_QUOTE_COL_RESIZE_DEFS) {
        widths.push(getQuoteColWidthPx("row", def));
    }
    return widths;
}
let activeDemoColResize = null;
function resolveDemoThColResizeTarget(th) {
    const raw = th.getAttribute("data-col-resize");
    if (!raw)
        return null;
    if (raw.startsWith("mat:")) {
        const id = raw.slice(4);
        const def = MATERIAL_DETAIL_COLUMNS.find((c) => c.id === id);
        if (!def || (def.hideable && isMaterialColHidden(def.id)))
            return null;
        const { min, max } = getMaterialColWidthBounds(def);
        const scope = viewMode === "row" ? "row" : "column";
        return {
            storageKey: `${scope}:mat:${id}`,
            getWidth: () => getMaterialColWidthPx(def),
            min,
            max,
        };
    }
    if (raw.startsWith("col:") && viewMode === "column") {
        const key = raw.slice(4);
        const def = COLUMN_QUOTE_COL_RESIZE_DEFS.find((d) => d.key === key);
        if (!def)
            return null;
        return {
            storageKey: `column:quote:${key}`,
            getWidth: () => getQuoteColWidthPx("column", def),
            min: def.min,
            max: def.max,
        };
    }
    if (raw.startsWith("row:") && viewMode === "row") {
        const key = raw.slice(4);
        const def = ROW_QUOTE_COL_RESIZE_DEFS.find((d) => d.key === key);
        if (!def)
            return null;
        return {
            storageKey: `row:quote:${key}`,
            getWidth: () => getQuoteColWidthPx("row", def),
            min: def.min,
            max: def.max,
        };
    }
    return null;
}
function applyDemoColumnWidthRefresh() {
    const table = getQctTableEl();
    if (!table || viewMode === "card")
        return;
    syncMaterialColumnStickyLayout();
    syncRowColgroup();
    syncColumnColgroup();
    requestAnimationFrame(() => {
        fitAllSiparisInputs(getRoot() ?? undefined);
    });
}
function finishDemoColResize(handle, pointerId) {
    if (activeDemoColResize?.pointerId === pointerId) {
        activeDemoColResize = null;
    }
    document.body.classList.remove("qct-col-resizing");
    try {
        handle.releasePointerCapture(pointerId);
    }
    catch {
        /* ignore */
    }
}
function onDemoColResizePointerMove(ev) {
    const session = activeDemoColResize;
    if (!session || ev.pointerId !== session.pointerId)
        return;
    ev.preventDefault();
    const next = session.startWidth + (ev.clientX - session.startX);
    setStoredDemoColWidth(session.storageKey, next, session.min, session.max);
    applyDemoColumnWidthRefresh();
}
function onDemoColResizePointerEnd(ev, handle, endHandler) {
    const session = activeDemoColResize;
    if (!session || ev.pointerId !== session.pointerId)
        return;
    finishDemoColResize(handle, ev.pointerId);
    handle.removeEventListener("pointermove", onDemoColResizePointerMove);
    handle.removeEventListener("pointerup", endHandler);
    handle.removeEventListener("pointercancel", endHandler);
}
function startDemoColResize(ev, target, handle) {
    if (ev.button !== 0)
        return;
    ev.preventDefault();
    ev.stopPropagation();
    activeDemoColResize = {
        pointerId: ev.pointerId,
        storageKey: target.storageKey,
        startX: ev.clientX,
        startWidth: target.getWidth(),
        min: target.min,
        max: target.max,
    };
    document.body.classList.add("qct-col-resizing");
    try {
        handle.setPointerCapture(ev.pointerId);
    }
    catch {
        /* ignore */
    }
    const endHandler = (e) => onDemoColResizePointerEnd(e, handle, endHandler);
    handle.addEventListener("pointermove", onDemoColResizePointerMove);
    handle.addEventListener("pointerup", endHandler);
    handle.addEventListener("pointercancel", endHandler);
}
function setupDemoColumnResizeHandles() {
    const table = getQctTableEl();
    if (!table || viewMode === "card")
        return;
    if (typeof window !== "undefined" && window.innerWidth <= MOBILE_MAX_WIDTH) {
        return;
    }
    table
        .querySelectorAll(".qct-thead-row-sub th[data-col-resize]")
        .forEach((th) => {
        if (th.classList.contains("qct-material-col-hidden"))
            return;
        const target = resolveDemoThColResizeTarget(th);
        if (!target)
            return;
        th.classList.add("qct-th--resizable");
        let handle = th.querySelector(".qct-col-resize-handle");
        if (!handle) {
            handle = document.createElement("span");
            handle.className = "qct-col-resize-handle";
            handle.setAttribute("aria-hidden", "true");
            handle.title = "Sütun genişliği";
            th.appendChild(handle);
            handle.addEventListener("pointerdown", (ev) => {
                const t = resolveDemoThColResizeTarget(th);
                if (!t)
                    return;
                startDemoColResize(ev, t, handle);
            });
        }
    });
}
/** Purchasing.Api — yerel varsayılan. */
const DEFAULT_QCT_EXPORT_API_ORIGIN = "http://localhost:5000";
function getExportApiOrigin() {
    if (typeof window === "undefined")
        return DEFAULT_QCT_EXPORT_API_ORIGIN;
    const w = window;
    const o = w.__QCT_EXPORT_API_ORIGIN__;
    if (typeof o === "string" && o.trim() !== "")
        return o.trim().replace(/\/+$/, "");
    return DEFAULT_QCT_EXPORT_API_ORIGIN;
}
/**
 * Excel export — varsayılan yerel `Purchasing.Api` (`/api/export/excel`).
 * Tam URL: `window.__QCT_EXPORT_EXCEL_URL__`. Kök/port: `window.__QCT_EXPORT_API_ORIGIN__`.
 */
function getExportExcelUrl() {
    if (typeof window === "undefined") {
        return `${DEFAULT_QCT_EXPORT_API_ORIGIN}/api/export/excel`;
    }
    const w = window;
    const custom = w.__QCT_EXPORT_EXCEL_URL__;
    if (typeof custom === "string" && custom.trim() !== "") {
        return custom.trim();
    }
    return `${getExportApiOrigin()}/api/export/excel`;
}
/**
 * PDF export — varsayılan yerel `Purchasing.Api` (`/api/export/pdf`).
 */
function getExportPdfUrl() {
    if (typeof window === "undefined") {
        return `${DEFAULT_QCT_EXPORT_API_ORIGIN}/api/export/pdf`;
    }
    const w = window;
    const custom = w.__QCT_EXPORT_PDF_URL__;
    if (typeof custom === "string" && custom.trim() !== "") {
        return custom.trim();
    }
    return `${getExportApiOrigin()}/api/export/pdf`;
}
/**
 * Word (DOCX) export — varsayılan yerel `Purchasing.Api` (`/api/export/word`).
 */
function getExportWordUrl() {
    if (typeof window === "undefined") {
        return `${DEFAULT_QCT_EXPORT_API_ORIGIN}/api/export/word`;
    }
    const w = window;
    const custom = w.__QCT_EXPORT_WORD_URL__;
    if (typeof custom === "string" && custom.trim() !== "") {
        return custom.trim();
    }
    return `${getExportApiOrigin()}/api/export/word`;
}
/** CSP yanıtlarında sık: `{ result: "mesaj" }` */
function extractMessageFromExportErrorPayload(data) {
    if (typeof data === "string" && data.trim().length > 0) {
        return data.trim();
    }
    if (data != null && typeof data === "object") {
        const o = data;
        const m = o.result ?? o.message ?? o.error ?? o.title;
        if (typeof m === "string" && m.trim().length > 0) {
            return m.trim();
        }
    }
    return null;
}
function extractMessageFromExportErrorBodyText(bodyText) {
    const t = bodyText.trim();
    if (t.startsWith("{")) {
        try {
            const parsed = JSON.parse(t);
            const extracted = extractMessageFromExportErrorPayload(parsed);
            if (extracted != null) {
                return extracted;
            }
        }
        catch {
            /* düz metin */
        }
    }
    return t;
}
/** Shadow mount (index: `#qctAppHost` + `#qctAppContent`) — bileşen stilleri gölgede yüklenir */
let qctShadowRoot = null;
/** Kök öğe bulunduğunda önbelleklenir; ilk sorgu null ise sonraki çağrılarda tekrar denenir */
let qctRootElement = null;
function getQctScope() {
    return qctShadowRoot ?? document;
}
function qctGetElementById(id) {
    return getQctScope().getElementById(id);
}
/** Standalone demo: `realcss.css`. Form gömme: `styles.css` (form project). */
const QCT_APP_STYLESHEET = "realcss.css";
/**
 * Mukayese içeriğini Shadow DOM’a taşır; üstte sayfa başlığı kabuğu eklenir.
 * `realcss.css` gölge içinde tekrar yüklenir (head’deki link ile aynı dosya, önbellek tek istek).
 */
function mountQctAppIntoShadow() {
    const host = document.getElementById("qctAppHost");
    const tpl = document.getElementById("qctAppContent");
    if (!host || !tpl?.content?.hasChildNodes())
        return;
    const shadow = host.attachShadow({ mode: "open" });
    qctShadowRoot = shadow;
    const link = document.createElement("link");
    link.rel = "stylesheet";
    const existing = document.querySelector(`link[rel="stylesheet"][href*="${QCT_APP_STYLESHEET.replace(".css", "")}"]`);
    link.href =
        existing?.href ?? new URL(QCT_APP_STYLESHEET, document.baseURI).href;
    shadow.appendChild(link);
    const shell = document.createElement("div");
    shell.className = "qct-page-shell";
    const top = document.createElement("header");
    top.className = "qct-page-container qct-page-container--top";
    top.setAttribute("role", "banner");
    top.innerHTML = `<h1 class="qct-page-container__title">Teklif değerlendirme</h1><p class="qct-page-container__subtitle">Mukayese tablosu ve onaylı seçimler</p>`;
    const body = document.createElement("div");
    body.className = "qct-page-body";
    body.appendChild(tpl.content.cloneNode(true));
    shell.appendChild(top);
    shell.appendChild(body);
    shadow.appendChild(shell);
    host.classList.add("qct-app-host");
    qctRootElement = null;
}
function getRoot() {
    if (qctRootElement)
        return qctRootElement;
    qctRootElement = getQctScope().querySelector('[data-qct-root="1"]');
    return qctRootElement;
}
/** PDF / dışa aktarım: kök `data-teklif-grup-no` veya varsayılan */
function getTeklifGrupNoForExport() {
    const root = getRoot();
    const v = root?.getAttribute("data-teklif-grup-no");
    if (v != null && v.trim() !== "")
        return v.trim();
    return "TG-2026-001";
}
function getDegerlendirmeBelgeNoForExport() {
    const root = getRoot();
    const v = root?.getAttribute("data-degerlendirme-belge-no");
    if (v != null && v.trim() !== "")
        return v.trim();
    return "TKFD.24062026.0001";
}
function getKikMaddesiForExport() {
    const root = getRoot();
    const v = root?.getAttribute("data-kik-maddesi");
    if (v != null && v.trim() !== "")
        return v.trim();
    return "22/z";
}
function getDocumentDateIsoForExport() {
    const root = getRoot();
    const v = root?.getAttribute("data-document-date");
    if (v != null && /^\d{4}-\d{2}-\d{2}$/.test(v.trim()))
        return v.trim();
    return new Date().toISOString().slice(0, 10);
}
function sanitizeExportFilenameSegment(raw) {
    let t = raw.trim();
    if (!t)
        return "Grup";
    t = t.replace(/[<>:"\/\\|?*\u0000-\u001f]/g, "");
    t = t.replace(/\s+/g, "_");
    return t.length > 80 ? t.slice(0, 80) : t;
}
/** İndirme: Mukayese_{teklifGrupNo}_{yyyyMMdd} */
function buildExportDownloadBasename() {
    const grup = sanitizeExportFilenameSegment(getTeklifGrupNoForExport());
    const dateStr = getDocumentDateIsoForExport().replace(/-/g, "");
    return `Mukayese_${grup}_${dateStr}`;
}
/** Teklifli en az bir kalemde firma seçilmemiş mi? */
function hasSelectionGaps() {
    return items.some((item) => item.quotes.length > 0 && getSelectedSupplierIds(item.id).length === 0);
}
/**
 * İndirme / yazdırma öncesi: seçim eksikse uyarı. Tamam → true, İptal → false.
 */
function confirmProceedWithSelectionGaps() {
    if (!hasSelectionGaps())
        return true;
    return window.confirm("Bazı malzemelerde firma seçimi yapılmadı. Yine de devam etmek istiyor musunuz?");
}
function syncTeklifGrupNoInputFromRoot() {
    const root = getRoot();
    const el = qctGetElementById("qctTeklifGrupNoInput");
    if (!root || !el)
        return;
    const v = root.getAttribute("data-teklif-grup-no");
    el.value = v != null && v.trim() !== "" ? v.trim() : "TG-2026-001";
}
function persistTeklifGrupNoFromInput() {
    const root = getRoot();
    const el = qctGetElementById("qctTeklifGrupNoInput");
    if (!root || !el)
        return;
    const v = el.value.trim();
    root.setAttribute("data-teklif-grup-no", v !== "" ? v : "TG-2026-001");
}
function syncSessionMetaInputsFromRoot() {
    const root = getRoot();
    if (!root)
        return;
    const belgeEl = qctGetElementById("qctDegerlendirmeBelgeNoInput");
    const kikEl = qctGetElementById("qctKikMaddesiInput");
    if (belgeEl) {
        const v = root.getAttribute("data-degerlendirme-belge-no");
        belgeEl.value =
            v != null && v.trim() !== "" ? v.trim() : "TKFD.24062026.0001";
    }
    if (kikEl) {
        const v = root.getAttribute("data-kik-maddesi");
        kikEl.value = v != null && v.trim() !== "" ? v.trim() : "22/z";
    }
}
function persistSessionMetaFromInputs() {
    const root = getRoot();
    if (!root)
        return;
    const belgeEl = qctGetElementById("qctDegerlendirmeBelgeNoInput");
    const kikEl = qctGetElementById("qctKikMaddesiInput");
    if (belgeEl) {
        const v = belgeEl.value.trim();
        root.setAttribute("data-degerlendirme-belge-no", v !== "" ? v : "TKFD.24062026.0001");
    }
    if (kikEl) {
        const v = kikEl.value.trim();
        root.setAttribute("data-kik-maddesi", v !== "" ? v : "22/z");
    }
}
/** Teklif grup no: dar ekranda kısa, geniş görünümde uzun maxlength (maxLength üst sınırı). */
const TEKLIF_GRUP_NO_MAXLENGTH_CAP = 220;
const TEKLIF_GRUP_NO_MAXLENGTH_FLOOR = 72;
function teklifGrupNoMaxLengthForInnerWidth(innerWidth) {
    const scaled = Math.round(52 + innerWidth / 12);
    return Math.min(TEKLIF_GRUP_NO_MAXLENGTH_CAP, Math.max(TEKLIF_GRUP_NO_MAXLENGTH_FLOOR, scaled));
}
function applyTeklifGrupNoViewportMaxlength(el) {
    el.maxLength = teklifGrupNoMaxLengthForInnerWidth(window.innerWidth);
}
let teklifGrupNoResizeTimer = null;
function scheduleTeklifGrupNoViewportMaxlength(el) {
    if (teklifGrupNoResizeTimer != null)
        clearTimeout(teklifGrupNoResizeTimer);
    teklifGrupNoResizeTimer = window.setTimeout(() => {
        teklifGrupNoResizeTimer = null;
        applyTeklifGrupNoViewportMaxlength(el);
    }, 150);
}
function initTeklifGrupNoInput() {
    const el = qctGetElementById("qctTeklifGrupNoInput");
    if (!el)
        return;
    syncTeklifGrupNoInputFromRoot();
    applyTeklifGrupNoViewportMaxlength(el);
    window.addEventListener("resize", () => scheduleTeklifGrupNoViewportMaxlength(el));
    el.addEventListener("change", () => {
        persistTeklifGrupNoFromInput();
    });
    el.addEventListener("blur", () => {
        persistTeklifGrupNoFromInput();
    });
    const bar = el.closest(".qct-teklif-grup-bar");
    if (bar) {
        bar.addEventListener("click", (ev) => {
            const btn = ev.target.closest("[data-action]");
            if (btn?.getAttribute("data-action") === "check-selection-completeness") {
                runSelectionCompletenessSimulation();
            }
        });
    }
}
function initSessionMetaInputs() {
    const ids = ["qctDegerlendirmeBelgeNoInput", "qctKikMaddesiInput"];
    syncSessionMetaInputsFromRoot();
    ids.forEach((id) => {
        const el = qctGetElementById(id);
        if (!el)
            return;
        el.addEventListener("change", () => {
            persistSessionMetaFromInputs();
        });
        el.addEventListener("blur", () => {
            persistSessionMetaFromInputs();
        });
    });
}
/** Satır görünümü colgroup genişlikleri — her resize’ta yeniden tahsis edilmez */
const ROW_COL_WIDTHS_WITH_ALINACAK = [
    "2.8%",
    "11.5%",
    "6.5%",
    "5%",
    "5%",
    "5.5%",
    "3.5%",
    "3.5%",
    "3.8%",
    "4.5%",
    "5.5%",
    "3.8%",
    "8.5%",
    "4.6%",
    "4.6%",
    "6.5%",
    "6.5%",
    "5.6%",
    "3.8%",
];
const ROW_COL_WIDTHS_NO_ALINACAK = [
    "2.8%",
    "11.5%",
    "6.5%",
    "5%",
    "5%",
    "5.5%",
    "3.5%",
    "3.5%",
    "3.8%",
    "4.5%",
    "5.5%",
    "3.8%",
    "12.5%",
    "5.6%",
    "6.5%",
    "6.5%",
    "5.6%",
    "3.8%",
];
/** Dar ekranda üst panel kapalı; genişte açık (özet satırı CSS ile gizli) */
function syncHeaderDetailsOpen() {
    const root = getRoot();
    if (!root || typeof window === "undefined")
        return;
    const details = root.querySelector(".qct-header-details");
    if (!details)
        return;
    details.open = window.innerWidth > MOBILE_MAX_WIDTH;
}
/** Dar ekranda para birimi kapalı; genişte açık (üst başlık ile aynı kırılım) */
function syncCurrencyDetailsOpen() {
    const root = getRoot();
    if (!root || typeof window === "undefined")
        return;
    const details = root.querySelector(".qct-currency-details");
    if (!details)
        return;
    details.open = window.innerWidth > MOBILE_MAX_WIDTH;
}
/** TRY cinsinden 1 yabancı birim için kur (gösterim: Döviz Kuru Satış); rate = yabancı/TRY çarpanı */
function formatTryPerForeignSellRate(rate) {
    if (!Number.isFinite(rate) || rate <= 0)
        return "—";
    const tryPerForeign = 1 / rate;
    return tryPerForeign.toLocaleString("tr-TR", {
        minimumFractionDigits: 4,
        maximumFractionDigits: 4,
    });
}
function parseOptionalRateDate(value) {
    if (value == null)
        return undefined;
    const s = String(value).trim();
    if (!s)
        return undefined;
    const m = s.match(/^(\d{4}-\d{2}-\d{2})/);
    if (m)
        return m[1];
    const d = new Date(s);
    if (Number.isNaN(d.getTime()))
        return undefined;
    const y = d.getFullYear();
    const mo = String(d.getMonth() + 1).padStart(2, "0");
    const da = String(d.getDate()).padStart(2, "0");
    return `${y}-${mo}-${da}`;
}
/** GG.AA.YYYY; `iso` yoksa bugün */
function formatRateAsOfDateLabel(iso) {
    const d = iso ? new Date(iso + "T12:00:00") : new Date();
    if (Number.isNaN(d.getTime()))
        return "";
    return d.toLocaleDateString("tr-TR", {
        day: "2-digit",
        month: "2-digit",
        year: "numeric",
    });
}
function buildExchangeRatesParts() {
    const code = currentCurrency;
    if (code === "TRY")
        return null;
    const c = currencies[code];
    if (!c || !Number.isFinite(c.rate) || c.rate <= 0)
        return null;
    return {
        ratesSegment: `${code} ${formatTryPerForeignSellRate(c.rate)}`,
        dateStr: formatRateAsOfDateLabel(c.rateDate),
    };
}
function updateCurrencyRateDisplay() {
    const root = getRoot();
    if (!root)
        return;
    const desktopEl = root.querySelector("#qctCurrencyRateDesktop");
    const mobileEl = root.querySelector("#qctCurrencyRateMobile");
    const isMobileViewport = typeof window !== "undefined" && window.innerWidth <= MOBILE_MAX_WIDTH;
    if (currentCurrency === "TRY") {
        for (const el of [desktopEl, mobileEl]) {
            if (el) {
                el.textContent = "";
                el.hidden = true;
            }
        }
        return;
    }
    const p = buildExchangeRatesParts();
    const html = p
        ? `<span class="qct-currency-rate__main">${escapeHtml(`Döviz Kuru Satış : ${p.ratesSegment}`)}</span>${p.dateStr.trim()
            ? `<span class="qct-currency-rate__date"> (${escapeHtml(p.dateStr.trim())} tarihli)</span>`
            : ""}`
        : `<span class="qct-currency-rate__main">—</span>`;
    if (desktopEl) {
        desktopEl.innerHTML = html;
        desktopEl.hidden = false;
    }
    if (mobileEl) {
        if (isMobileViewport) {
            mobileEl.textContent = "";
            mobileEl.hidden = true;
        }
        else {
            mobileEl.innerHTML = html;
            mobileEl.hidden = false;
        }
    }
}
function updateCurrencySummaryLabel() {
    const root = getRoot();
    if (!root)
        return;
    const c = currencies[currentCurrency];
    if (!c)
        return;
    const label = `${c.symbol} ${currentCurrency}`;
    const el = root.querySelector("#qctCurrencySummaryCurrent");
    if (el)
        el.textContent = label;
    const mobileLbl = root.querySelector("#qctCurrencyMobileLabel");
    if (mobileLbl)
        mobileLbl.textContent = label;
    updateCurrencyRateDisplay();
}
function escapeHtml(text) {
    const div = document.createElement("div");
    div.textContent = text;
    return div.innerHTML;
}
function normalizeCurrencyInput(input) {
    if (Array.isArray(input)) {
        const map = {};
        const codes = [];
        for (const row of input) {
            const code = String(row.code ?? "").trim();
            if (!code)
                continue;
            let rate = Number(row.rate);
            if (!Number.isFinite(rate))
                rate = 1;
            const rowAny = row;
            const rateDate = parseOptionalRateDate(rowAny.rateDate ?? rowAny.rate_date ?? rowAny.asOfDate);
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
    const map = {};
    for (const k of codes) {
        const v = input[k];
        let rate = Number(v.rate);
        if (!Number.isFinite(rate))
            rate = 1;
        const vAny = v;
        const rateDate = parseOptionalRateDate(vAny.rateDate ?? vAny.rate_date ?? vAny.asOfDate);
        map[k] = {
            symbol: String(v.symbol ?? ""),
            rate,
            ...(rateDate ? { rateDate } : {}),
        };
    }
    return { map, codes };
}
function renderCurrencySelectors() {
    const root = getRoot();
    if (!root)
        return;
    const desktop = root.querySelector(".qct-currency-buttons");
    const mobile = root.querySelector(".qct-currency-mobile__panel");
    if (!desktop || !mobile)
        return;
    const partsD = [];
    const partsM = [];
    for (const code of currencyCodes) {
        const c = currencies[code];
        if (!c)
            continue;
        const esc = escapeHtml(code);
        const sym = escapeHtml(c.symbol);
        partsD.push(`<button type="button" class="qct-currency-btn" data-action="change-currency" data-currency="${esc}">${sym} ${esc}</button>`);
        partsM.push(`<button type="button" class="qct-currency-mobile__opt" data-action="change-currency" data-currency="${esc}">${sym} ${esc}</button>`);
    }
    desktop.innerHTML = partsD.join("");
    mobile.innerHTML = partsM.join("");
}
function syncCurrencyButtonActive() {
    const root = getRoot();
    if (!root)
        return;
    root.querySelectorAll('[data-action="change-currency"]').forEach((el) => {
        const cur = el.getAttribute("data-currency");
        el.classList.toggle("active", cur === currentCurrency);
    });
}
/**
 * Para birimleri ve kurlar (ör. API’den). Boş / geçersiz liste: varsayılan TRY/EUR/USD/GBP.
 */
function setCurrencies(input, defaultCurrency) {
    const { map, codes } = normalizeCurrencyInput(input);
    if (codes.length === 0) {
        currencies = { ...DEFAULT_CURRENCIES };
        currencyCodes = [...DEFAULT_CURRENCY_CODES];
    }
    else {
        currencies = map;
        currencyCodes = codes;
    }
    if (defaultCurrency && currencies[defaultCurrency]) {
        currentCurrency = defaultCurrency;
    }
    else if (!currencies[currentCurrency]) {
        currentCurrency = currencyCodes[0];
    }
    renderCurrencySelectors();
    syncCurrencyButtonActive();
    updateCurrencySummaryLabel();
    renderTable();
    updateSelectedTotal();
}
/** Tabloya / hesaba alınırken virgüllü miktar stringini sayıya çevirir */
function parseTrQty(raw) {
    const t = String(raw).trim().replace(",", ".");
    const n = parseFloat(t);
    return Number.isNaN(n) ? 0 : n;
}
/** CSP/API: teklif satırı iskonto yüzdesi (örn. 5 = %5) */
function parseOptionalIskontoOrani(raw) {
    if (raw == null || raw === "")
        return undefined;
    if (typeof raw === "number" && Number.isFinite(raw))
        return raw;
    const t = String(raw).trim().replace(",", ".");
    const n = parseFloat(t);
    return Number.isFinite(n) ? n : undefined;
}
function normalizePurchasingItem(raw) {
    return {
        id: raw.id,
        material: raw.material,
        code: raw.code,
        unit: raw.unit,
        quantity: parseTrQty(raw.quantity),
        requestTerminDate: raw.requestTerminDate,
        vatRate: raw.vatRate,
        requestNumbers: raw.requestNumbers,
        requestNumbersList: raw.requestNumbersList,
        itemType: raw.itemType,
        mainGroup: raw.mainGroup,
        subGroup: raw.subGroup,
        brand: raw.brand,
        model: raw.model,
        kikArticle: raw.kikArticle,
        quotes: raw.quotes.map((q) => {
            const io = parseOptionalIskontoOrani(q.iskontoOrani);
            return {
                supplierId: q.supplierId,
                supplierName: q.supplierName,
                teklifMiktari: parseTrQty(q.teklifMiktari),
                unitPrice: q.unitPrice,
                total: q.total,
                quoteTerminDate: q.quoteTerminDate,
                cariKodu: q.cariKodu,
                teklifNo: String(q.teklifNo ?? "").trim(),
                teklifTalepNo: q.teklifTalepNo,
                ...(io !== undefined ? { iskontoOrani: io } : {}),
            };
        }),
    };
}
/** PDF: cari kodu — ham veride yoksa firma kimliğine göre varsayılan */
function defaultCariKoduForSupplier(supplierId) {
    const map = {
        1: "CR-ALP-001",
        2: "CR-MET-002",
        3: "CR-LUM-003",
        4: "CR-VEK-004",
    };
    return map[supplierId] ?? `CR-${supplierId}`;
}
function defaultTeklifTalepNo(itemId, supplierId) {
    return `TT-${itemId}-${supplierId}`;
}
function defaultRequestNumbersForItem(item) {
    return `TAL-2026-${item.code}`;
}
/** Malzeme talep miktarında anlamlı ondalık var mı */
function itemQuantityHasFractionalPart(item) {
    const q = item.quantity;
    return Math.abs(q - Math.round(q)) > 1e-9;
}
/**
 * Kalem bazında miktar: talep tam sayıysa tüm miktarlar tam sayı;
 * talep virgüllüyse (ör. 13,65) teklif miktarları da aynı biçimde.
 */
function formatQtyForItem(item, value) {
    if (!itemQuantityHasFractionalPart(item)) {
        return Math.round(value).toLocaleString("tr-TR", {
            maximumFractionDigits: 0,
        });
    }
    return value.toLocaleString("tr-TR", {
        minimumFractionDigits: 2,
        maximumFractionDigits: 4,
    });
}
/** Talep miktarı tam sayıysa alınacak da tam sayıya sabitlenir (hesap + depolama). */
function normalizeSiparisQtyClamped(item, value, minQ, max) {
    let x = value;
    if (!itemQuantityHasFractionalPart(item)) {
        x = Math.round(x);
    }
    return Math.min(Math.max(minQ, x), max);
}
/**
 * Tam sayı alınacak girişi: virgül yok; tek noktada en fazla 2 hane kesir (2.5) ondalık,
 * aksi halde noktalar binlik ayracı kabul edilir (1.234 → 1234).
 */
function parseIntegerQtyInput(t) {
    const s = t.trim().replace(/\s/g, "");
    if (s === "")
        return null;
    if (/,/.test(s))
        return null;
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
        if (Number.isNaN(n))
            return null;
        return Math.round(n);
    }
    const n = parseInt(s.replace(/\./g, ""), 10);
    return Number.isNaN(n) ? null : n;
}
function parseSiparisQtyFromText(raw, max, min, item) {
    const t = raw.trim();
    if (t === "")
        return null;
    if (!itemQuantityHasFractionalPart(item)) {
        const n = parseIntegerQtyInput(t);
        if (n === null)
            return null;
        return normalizeSiparisQtyClamped(item, n, min, max);
    }
    const n = parseFloat(t.replace(/\s/g, "").replace(",", "."));
    if (Number.isNaN(n))
        return null;
    return Math.min(Math.max(min, n), max);
}
/** Ham API/CSP yükü — miktar alanları daima virgüllü string */
const purchasingItemsRaw = [
    {
        id: 1,
        material: "Dizüstü Bilgisayar – i7 eşdeğer, 16GB RAM, 512GB SSD",
        code: "IT-HW-LAP-001",
        unit: "adet",
        quantity: "2,00",
        requestTerminDate: "2026-04-15",
        vatRate: 20,
        itemType: "Donanım",
        mainGroup: "Bilgisayar",
        subGroup: "Dizüstü",
        brand: "Dell",
        model: "Latitude 5540",
        kikArticle: "22/b",
        requestNumbers: "TAL-2026-IT-HW-LAP-001",
        quotes: [
            {
                supplierId: 1,
                supplierName: "Alpheron Teknoloji Ltd. Şti.",
                teklifMiktari: "3,00",
                unitPrice: 28500.5,
                total: 85501.5,
                quoteTerminDate: "2026-04-16",
                iskontoOrani: 5,
            },
            {
                supplierId: 2,
                supplierName: "Metras Yazılım A.Ş.",
                teklifMiktari: "2,50",
                unitPrice: 27500.75,
                total: 68751.875,
                quoteTerminDate: "2026-04-14",
                iskontoOrani: 3,
            },
            {
                supplierId: 4,
                supplierName: "Vektora Bilişim A.Ş.",
                teklifMiktari: "2,00",
                unitPrice: 27950.0,
                total: 55900.0,
                quoteTerminDate: "2026-04-19",
            },
        ],
    },
    {
        id: 2,
        material: "Ofis Yazılımı Yıllık Kullanıcı Lisansı",
        code: "IT-SW-OFF-ANN",
        unit: "adet",
        quantity: "5,00",
        requestTerminDate: "2026-05-01",
        vatRate: 20,
        itemType: "Yazılım",
        mainGroup: "Ofis uygulamaları",
        subGroup: "Lisans",
        brand: "Microsoft",
        model: "365 E3",
        kikArticle: "22/a",
        quotes: [
            {
                supplierId: 1,
                supplierName: "Alpheron Teknoloji Ltd. Şti.",
                teklifMiktari: "5,00",
                unitPrice: 2000.5,
                total: 10002.5,
                quoteTerminDate: "2026-05-01",
                iskontoOrani: 2,
            },
            {
                supplierId: 2,
                supplierName: "Metras Yazılım A.Ş.",
                teklifMiktari: "4,00",
                unitPrice: 2200.25,
                total: 8801.0,
                quoteTerminDate: "2026-04-28",
                iskontoOrani: 3,
            },
            {
                supplierId: 3,
                supplierName: "Lumiona Bilişim Sistemleri A.Ş.",
                teklifMiktari: "6,00",
                unitPrice: 2400.75,
                total: 14404.5,
                quoteTerminDate: "2026-05-07",
                iskontoOrani: 4,
            },
        ],
    },
    {
        id: 3,
        material: "Dijital Reklam ve Tanıtım Hizmeti (1 Ay)",
        code: "MKT-SRV-DIV-ADV",
        unit: "hizmet",
        quantity: "1,00",
        requestTerminDate: "2026-04-30",
        vatRate: 20,
        itemType: "Hizmet",
        mainGroup: "Pazarlama",
        subGroup: "Dijital",
        brand: "—",
        model: "1 ay paket",
        kikArticle: "22/c",
        quotes: [
            {
                supplierId: 2,
                supplierName: "Metras Yazılım A.Ş.",
                teklifMiktari: "1,00",
                unitPrice: 17500.25,
                total: 17500.25,
                quoteTerminDate: "2026-04-25",
                iskontoOrani: 3,
            },
            {
                supplierId: 4,
                supplierName: "Vektora Bilişim A.Ş.",
                teklifMiktari: "2,00",
                unitPrice: 18200.0,
                total: 36400.0,
                quoteTerminDate: "2026-05-11",
                iskontoOrani: 5,
            },
        ],
    },
    {
        id: 4,
        material: "Paslanmaz çelik levha — lazer kesim (AISI 304)",
        code: "MTL-SS-PL-304",
        unit: "KG",
        quantity: "13,65",
        requestTerminDate: "2026-06-10",
        vatRate: 20,
        itemType: "Malzeme",
        mainGroup: "Metal",
        subGroup: "Levha",
        brand: "Outokumpu",
        model: "304-2mm",
        kikArticle: "22/d",
        quotes: [
            {
                supplierId: 1,
                supplierName: "Alpheron Teknoloji Ltd. Şti.",
                teklifMiktari: "13,65",
                unitPrice: 185.5,
                total: 2532.075,
                quoteTerminDate: "2026-06-10",
                iskontoOrani: 2,
            },
            {
                supplierId: 3,
                supplierName: "Lumiona Bilişim Sistemleri A.Ş.",
                teklifMiktari: "13,65",
                unitPrice: 188.0,
                total: 2566.2,
                quoteTerminDate: "2026-06-15",
                iskontoOrani: 4,
            },
        ],
    },
    {
        id: 5,
        material: "Ergonomik ofis koltuğu — mesh sırt, ayarlanabilir kol",
        code: "OFF-FUR-CHA-001",
        unit: "adet",
        quantity: "8,00",
        requestTerminDate: "2026-05-20",
        vatRate: 20,
        itemType: "Mobilya",
        mainGroup: "Ofis",
        subGroup: "Koltuk",
        brand: "Steelcase",
        model: "Leap V2",
        kikArticle: "22/a",
        quotes: [
            {
                supplierId: 1,
                supplierName: "Alpheron Teknoloji Ltd. Şti.",
                teklifMiktari: "10,00",
                unitPrice: 4250.0,
                total: 42500.0,
                quoteTerminDate: "2026-05-18",
                iskontoOrani: 2,
            },
            {
                supplierId: 2,
                supplierName: "Metras Yazılım A.Ş.",
                teklifMiktari: "8,00",
                unitPrice: 4180.5,
                total: 33444.0,
                quoteTerminDate: "2026-05-19",
                iskontoOrani: 3,
            },
            {
                supplierId: 4,
                supplierName: "Vektora Bilişim A.Ş.",
                teklifMiktari: "8,00",
                unitPrice: 4295.75,
                total: 34366.0,
                quoteTerminDate: "2026-05-21",
                iskontoOrani: 5,
            },
        ],
    },
    {
        id: 6,
        material: '27" IPS monitör — QHD, 100 Hz, pivot',
        code: "IT-HW-MON-027",
        unit: "adet",
        quantity: "6,00",
        requestTerminDate: "2026-05-12",
        vatRate: 20,
        itemType: "Donanım",
        mainGroup: "Görüntü",
        subGroup: "Monitör",
        brand: "LG",
        model: "27QP850-W",
        kikArticle: "22/b",
        quotes: [
            {
                supplierId: 1,
                supplierName: "Alpheron Teknoloji Ltd. Şti.",
                teklifMiktari: "6,00",
                unitPrice: 8950.0,
                total: 53700.0,
                quoteTerminDate: "2026-05-10",
                iskontoOrani: 2,
            },
            {
                supplierId: 2,
                supplierName: "Metras Yazılım A.Ş.",
                teklifMiktari: "6,00",
                unitPrice: 8725.5,
                total: 52353.0,
                quoteTerminDate: "2026-05-11",
                iskontoOrani: 3,
            },
            {
                supplierId: 3,
                supplierName: "Lumiona Bilişim Sistemleri A.Ş.",
                teklifMiktari: "8,00",
                unitPrice: 9100.25,
                total: 72802.0,
                quoteTerminDate: "2026-05-14",
                iskontoOrani: 4,
            },
        ],
    },
    {
        id: 7,
        material: "Cat6 UTP ağ kablosu — 305 m makara",
        code: "NET-CAB-CAT6-305",
        unit: "makara",
        quantity: "4,00",
        requestTerminDate: "2026-05-25",
        vatRate: 20,
        itemType: "Donanım",
        mainGroup: "Ağ",
        subGroup: "Kablolama",
        brand: "CommScope",
        model: "CAT6-305-LSZH",
        kikArticle: "22/c",
        quotes: [
            {
                supplierId: 2,
                supplierName: "Metras Yazılım A.Ş.",
                teklifMiktari: "4,00",
                unitPrice: 3725.75,
                total: 14903.0,
                quoteTerminDate: "2026-05-24",
                iskontoOrani: 3,
            },
            {
                supplierId: 3,
                supplierName: "Lumiona Bilişim Sistemleri A.Ş.",
                teklifMiktari: "4,00",
                unitPrice: 3990.5,
                total: 15962.0,
                quoteTerminDate: "2026-05-26",
                iskontoOrani: 4,
            },
            {
                supplierId: 4,
                supplierName: "Vektora Bilişim A.Ş.",
                teklifMiktari: "4,00",
                unitPrice: 3810.0,
                total: 15240.0,
                quoteTerminDate: "2026-05-25",
                iskontoOrani: 5,
            },
        ],
    },
    {
        id: 8,
        material: "Lazer yazıcı toner kartuşu — siyah, yüksek kapasite",
        code: "PRN-TON-HC-BK",
        unit: "adet",
        quantity: "12,00",
        requestTerminDate: "2026-05-08",
        vatRate: 20,
        itemType: "Sarf",
        mainGroup: "Yazıcı",
        subGroup: "Toner",
        brand: "HP",
        model: "CF410X",
        kikArticle: "22/d",
        quotes: [
            {
                supplierId: 1,
                supplierName: "Alpheron Teknoloji Ltd. Şti.",
                teklifMiktari: "12,00",
                unitPrice: 1180.5,
                total: 14166.0,
                quoteTerminDate: "2026-05-06",
                iskontoOrani: 2,
            },
            {
                supplierId: 4,
                supplierName: "Vektora Bilişim A.Ş.",
                teklifMiktari: "12,00",
                unitPrice: 1199.75,
                total: 14397.0,
                quoteTerminDate: "2026-05-08",
                iskontoOrani: 5,
            },
        ],
    },
    {
        id: 9,
        material: "Sunucu kabini sıcak koridor kiti — fan modülü dahil",
        code: "DC-CAB-HOT-01",
        unit: "set",
        quantity: "2,00",
        requestTerminDate: "2026-06-01",
        vatRate: 20,
        itemType: "Donanım",
        mainGroup: "Veri merkezi",
        subGroup: "Kabin",
        brand: "APC",
        model: "HotAisle-HAC42",
        kikArticle: "22/a",
        quotes: [
            {
                supplierId: 1,
                supplierName: "Alpheron Teknoloji Ltd. Şti.",
                teklifMiktari: "3,00",
                unitPrice: 28500.0,
                total: 85500.0,
                quoteTerminDate: "2026-05-28",
                iskontoOrani: 2,
            },
            {
                supplierId: 3,
                supplierName: "Lumiona Bilişim Sistemleri A.Ş.",
                teklifMiktari: "2,00",
                unitPrice: 29100.75,
                total: 58201.5,
                quoteTerminDate: "2026-06-02",
                iskontoOrani: 4,
            },
            {
                supplierId: 4,
                supplierName: "Vektora Bilişim A.Ş.",
                teklifMiktari: "2,00",
                unitPrice: 27888.0,
                total: 55776.0,
                quoteTerminDate: "2026-06-01",
                iskontoOrani: 5,
            },
        ],
    },
];
const items = purchasingItemsRaw.map((raw) => {
    const item = normalizePurchasingItem(raw);
    for (const q of item.quotes) {
        if (!q.teklifNo.trim()) {
            q.teklifNo = `TKF-${item.id}-${q.supplierId}`;
        }
    }
    return item;
});
/** Tedarikçi listesi sabit veriyle bir kez hesaplanır (render başına tekrar Map yok) */
const SUPPLIERS_LIST = (() => {
    const map = new Map();
    for (const item of items) {
        for (const q of item.quotes) {
            map.set(q.supplierId, q.supplierName);
        }
    }
    return Array.from(map.entries())
        .map(([id, name]) => ({ id, name }))
        .sort((a, b) => a.id - b.id);
})();
function getSuppliers() {
    return SUPPLIERS_LIST;
}
function siparisQuoteKey(itemId, supplierId) {
    return `${itemId}-${supplierId}`;
}
function getSelectedSupplierIds(itemId) {
    return selectedSupplierIdsByItem[itemId] ?? [];
}
function isQuoteSelected(itemId, supplierId) {
    return getSelectedSupplierIds(itemId).includes(supplierId);
}
function sumAlinacakForItemExcept(item, excludeSupplierId) {
    let s = 0;
    for (const q of item.quotes) {
        if (q.supplierId === excludeSupplierId)
            continue;
        if (!isQuoteSelected(item.id, q.supplierId))
            continue;
        const k = siparisQuoteKey(item.id, q.supplierId);
        const v = siparisQtyByQuote[k];
        if (v === undefined || Number.isNaN(v)) {
            s += q.teklifMiktari;
            continue;
        }
        const minQ = minSiparisForQuote(q);
        const maxTeklif = q.teklifMiktari;
        s += normalizeSiparisQtyClamped(item, v, minQ, maxTeklif);
    }
    return s;
}
function maxAlinacakForQuote(item, quote) {
    const teklif = quote.teklifMiktari;
    if (!CAP_ALINACAK_SUM_AT_TALEP ||
        !ENABLE_MULTI_SUPPLIER_SELECTION ||
        !ENABLE_ALINACAK_MIKTAR_INPUT) {
        return teklif;
    }
    const others = sumAlinacakForItemExcept(item, quote.supplierId);
    const talep = item.quantity;
    return Math.min(teklif, Math.max(0, talep - others));
}
function applySiparisClampsForItem(itemId) {
    if (!CAP_ALINACAK_SUM_AT_TALEP ||
        !ENABLE_MULTI_SUPPLIER_SELECTION ||
        !ENABLE_ALINACAK_MIKTAR_INPUT) {
        return;
    }
    const item = items.find((i) => i.id === itemId);
    if (!item)
        return;
    const root = getRoot();
    for (const q of item.quotes) {
        if (!isQuoteSelected(item.id, q.supplierId))
            continue;
        const k = siparisQuoteKey(itemId, q.supplierId);
        const v = siparisQtyByQuote[k];
        if (v === undefined || Number.isNaN(v))
            continue;
        const minQ = minSiparisForQuote(q);
        const maxQ = maxAlinacakForQuote(item, q);
        const clamped = normalizeSiparisQtyClamped(item, v, minQ, maxQ);
        if (clamped !== v) {
            siparisQtyByQuote[k] = clamped;
            root
                ?.querySelectorAll(`.qct-siparis-input[data-item-id="${itemId}"][data-supplier-id="${q.supplierId}"]`)
                .forEach((inp) => {
                inp.value = formatQtyForItem(item, clamped);
                fitSiparisInput(inp);
            });
        }
    }
}
function lineTotalAdjustedForExport(item, quote) {
    if (!isQuoteSelected(item.id, quote.supplierId)) {
        if (ENABLE_MULTI_SUPPLIER_SELECTION && ENABLE_ALINACAK_MIKTAR_INPUT) {
            return 0;
        }
    }
    return lineTotalAdjusted(item, quote);
}
/** Geri uyumluluk: ilk seçilen firma */
function getSelectedItemsFirstIdMap() {
    const out = {};
    for (const [k, ids] of Object.entries(selectedSupplierIdsByItem)) {
        if (ids.length > 0)
            out[Number(k)] = ids[0];
    }
    return out;
}
/** Alınacak miktar > 0; teklif ≥ 1 ise en az 1, aksi halde tam teklif (küçük kesirli teklifler) */
function minSiparisForQuote(quote) {
    const max = quote.teklifMiktari;
    if (max <= 0)
        return 0;
    if (max < 1)
        return max;
    return 1;
}
function getEffectiveSiparisQty(item, quote) {
    const max = quote.teklifMiktari;
    if (max <= 0)
        return 0;
    if (!ENABLE_ALINACAK_MIKTAR_INPUT) {
        return max;
    }
    if (!isQuoteSelected(item.id, quote.supplierId)) {
        return max;
    }
    const minQ = minSiparisForQuote(quote);
    const maxQ = maxAlinacakForQuote(item, quote);
    const k = siparisQuoteKey(item.id, quote.supplierId);
    const v = siparisQtyByQuote[k];
    if (v === undefined || Number.isNaN(v))
        return maxQ;
    return normalizeSiparisQtyClamped(item, v, minQ, maxQ);
}
/** Seçili satırda birim fiyat × alınacak; aksi halde teklif satırı toplamı (karşılaştırma) */
function lineTotalAdjusted(item, quote) {
    if (!ENABLE_ALINACAK_MIKTAR_INPUT) {
        return quote.total;
    }
    if (!isQuoteSelected(item.id, quote.supplierId)) {
        return quote.total;
    }
    return quote.unitPrice * getEffectiveSiparisQty(item, quote);
}
function clearSiparisForItem(itemId) {
    const item = items.find((i) => i.id === itemId);
    if (!item)
        return;
    for (const q of item.quotes) {
        delete siparisQtyByQuote[siparisQuoteKey(itemId, q.supplierId)];
    }
}
/** Kolon görünümü GENEL TOPLAM satırı: bu firmada seçili kalemlerin tutar toplamı (ham TRY; gösterimde formatPrice) */
function selectedTotalForSupplier(supplierId) {
    let sum = 0;
    for (const item of items) {
        if (!isQuoteSelected(item.id, supplierId))
            continue;
        const quote = item.quotes.find((q) => q.supplierId === supplierId);
        if (quote)
            sum += lineTotalAdjusted(item, quote);
    }
    return sum;
}
/** GENEL TOPLAM — bu firmaya ait tüm kalemlerde birim fiyat toplamı (seçimden bağımsız) */
function unitPriceSumForSupplier(supplierId) {
    let sum = 0;
    for (const item of items) {
        const quote = item.quotes.find((q) => q.supplierId === supplierId);
        if (quote)
            sum += quote.unitPrice;
    }
    return sum;
}
/** GENEL yöntem: tüm kalemlere teklif veren firma için alt toplam (quote.total toplamı) */
function supplierSubtotalIfComplete(supplierId) {
    let sum = 0;
    for (const item of items) {
        if (!item.quotes.length)
            continue;
        const quote = item.quotes.find((q) => q.supplierId === supplierId);
        if (!quote)
            return null;
        sum += quote.total;
    }
    return sum;
}
function getBestSupplierIdBySubtotal() {
    let bestId = null;
    let bestSum = Infinity;
    for (const s of getSuppliers()) {
        const sub = supplierSubtotalIfComplete(s.id);
        if (sub === null)
            continue;
        if (sub < bestSum) {
            bestSum = sub;
            bestId = s.id;
        }
    }
    return bestId;
}
function getSupplierName(supplierId) {
    return (getSuppliers().find((s) => s.id === supplierId)?.name ?? String(supplierId));
}
function supplierIdsEqualSets(a, b) {
    if (a.length !== b.length)
        return false;
    const sa = [...a].sort((x, y) => x - y);
    const sb = [...b].sort((x, y) => x - y);
    return sa.every((v, i) => v === sb[i]);
}
/** KISMI: en düşük birim fiyatlı tüm firmalar. GENEL: en düşük alt toplamlı firma. */
function getExpectedSelectionForItem(item) {
    if (getSatinAlmaYontemi() === "GENEL") {
        const bestId = getBestSupplierIdBySubtotal();
        if (bestId == null)
            return [];
        return item.quotes.some((q) => q.supplierId === bestId) ? [bestId] : [];
    }
    return getMinPriceSupplierIds(item);
}
/**
 * KISMI tek firma: seçilen firma en düşük fiyatlılar arasındaysa optimal.
 * KISMI çok firma / GENEL: seçim kümesi beklenen küme ile aynı olmalı.
 */
function isItemSelectionOptimal(item, ids) {
    const expected = getExpectedSelectionForItem(item);
    if (!expected.length || !ids.length)
        return false;
    if (getSatinAlmaYontemi() === "GENEL") {
        return supplierIdsEqualSets(ids, expected);
    }
    if (ENABLE_MULTI_SUPPLIER_SELECTION && ENABLE_ALINACAK_MIKTAR_INPUT) {
        return supplierIdsEqualSets(ids, expected);
    }
    return ids.length === 1 && expected.includes(ids[0]);
}
/** KISMI: yalnızca tek bir en düşük fiyat varsa o firma; beraberlikte null */
function getUniqueMinPriceSupplierId(item) {
    const minIds = getMinPriceSupplierIds(item);
    return minIds.length === 1 ? minIds[0] : null;
}
function validateOptimalSelection() {
    const mode = getSatinAlmaYontemi();
    const issues = [];
    const bestSupplierId = mode === "GENEL" ? getBestSupplierIdBySubtotal() : null;
    if (mode === "GENEL") {
        if (bestSupplierId == null) {
            issues.push("Genel satın alma: tüm kalemlere teklif veren firma bulunamadı.");
        }
        else {
            const selectedSuppliers = new Set();
            for (const item of items) {
                if (!item.quotes.length)
                    continue;
                const ids = getSelectedSupplierIds(item.id);
                if (!ids.length)
                    continue;
                ids.forEach((id) => selectedSuppliers.add(id));
                if (!isItemSelectionOptimal(item, ids)) {
                    issues.push(`${item.code}: ${getSupplierName(bestSupplierId)} seçilmeli (genel alım — en düşük alt toplam).`);
                }
            }
            if (selectedSuppliers.size > 1) {
                issues.push("Genel satın almada tüm kalemler aynı firmadan seçilmelidir.");
            }
        }
    }
    else {
        for (const item of items) {
            if (!item.quotes.length)
                continue;
            const ids = getSelectedSupplierIds(item.id);
            if (!ids.length)
                continue;
            if (!isItemSelectionOptimal(item, ids)) {
                issues.push(`${item.code}: en düşük birim fiyatlı teklif(ler) seçilmeli (kısmi alım).`);
            }
        }
    }
    return {
        isOptimal: issues.length === 0,
        issues,
        mode,
        bestSupplierId,
    };
}
/** Tek kalem için optimal seçim uyarı metni; seçim yok veya optimal ise `null`. */
function getOptimalIssueForItem(item) {
    if (!item.quotes.length)
        return null;
    const ids = getSelectedSupplierIds(item.id);
    if (!ids.length)
        return null;
    if (isItemSelectionOptimal(item, ids)) {
        return null;
    }
    const mode = getSatinAlmaYontemi();
    if (mode === "GENEL") {
        const bestId = getBestSupplierIdBySubtotal();
        if (bestId == null) {
            return `${item.code}: genel alımda tüm kalemlere teklif veren firma bulunamadı.`;
        }
        return `${item.code}: ${getSupplierName(bestId)} seçilmeli (genel alım — en düşük alt toplam).`;
    }
    return `${item.code}: en düşük birim fiyatlı teklif(ler) seçilmeli (kısmi alım).`;
}
function warnIfItemSelectionNotOptimal(itemId) {
    if (isReadOnly())
        return;
    const item = items.find((i) => i.id === itemId);
    if (!item)
        return;
    const issue = getOptimalIssueForItem(item);
    if (!issue)
        return;
    const modeLabel = getSatinAlmaYontemi() === "GENEL" ? "Genel" : "Kısmi";
    alert(`${modeLabel} satın alma yöntemine göre:\n\n${issue}`);
}
/**
 * KISMI: tek en düşük fiyat → seç; aynı fiyatta birden fazla firma → seçimsiz.
 * GENEL: en düşük alt toplamlı firma, teklif verdiği her kalemde seçilir.
 */
function applyOptimalSelectionBySatinAlmaYontemi() {
    selectedSupplierIdsByItem = {};
    siparisQtyByQuote = {};
    if (getSatinAlmaYontemi() === "GENEL") {
        const bestId = getBestSupplierIdBySubtotal();
        if (bestId != null) {
            for (const item of items) {
                if (!item.quotes.length)
                    continue;
                const quote = item.quotes.find((q) => q.supplierId === bestId);
                if (!quote)
                    continue;
                selectedSupplierIdsByItem[item.id] = [bestId];
                initSiparisQtyForSelectedQuote(item, quote);
                applySiparisClampsForItem(item.id);
            }
        }
        return;
    }
    for (const item of items) {
        const supplierId = getUniqueMinPriceSupplierId(item);
        if (supplierId == null)
            continue;
        selectedSupplierIdsByItem[item.id] = [supplierId];
        const quote = item.quotes.find((q) => q.supplierId === supplierId);
        if (quote) {
            initSiparisQtyForSelectedQuote(item, quote);
            applySiparisClampsForItem(item.id);
        }
    }
}
function formatDateDisplay(iso) {
    if (!iso)
        return "-";
    const s = String(iso).trim();
    const trMatch = s.match(/^(\d{1,2})\.(\d{1,2})\.(\d{4})(?:\s+(\d{1,2}):(\d{2})(?::(\d{2}))?)?$/);
    if (trMatch) {
        const dd = trMatch[1].padStart(2, "0");
        const mm = trMatch[2].padStart(2, "0");
        const yyyy = trMatch[3];
        if (trMatch[4] != null) {
            return `${dd}.${mm}.${yyyy} ${trMatch[4].padStart(2, "0")}:${trMatch[5]}`;
        }
        return `${dd}.${mm}.${yyyy}`;
    }
    const hasClock = (s.includes("T") && /T\d{1,2}:\d{2}/.test(s)) || /\d{1,2}:\d{2}/.test(s);
    const d = new Date(s.includes("T") ? s : `${s}T12:00:00`);
    if (Number.isNaN(d.getTime()))
        return iso;
    const tz = "Europe/Istanbul";
    if (hasClock) {
        return d
            .toLocaleString("tr-TR", {
            timeZone: tz,
            day: "2-digit",
            month: "2-digit",
            year: "numeric",
            hour: "2-digit",
            minute: "2-digit",
            hour12: false,
        })
            .replace(",", "");
    }
    return d.toLocaleDateString("tr-TR", { timeZone: tz });
}
function formatKdvDisplay(v) {
    if (v === undefined || v === null || v === "")
        return "-";
    if (typeof v === "number") {
        return Number.isInteger(v) ? String(v) : String(v).replace(".", ",");
    }
    const t = String(v)
        .trim()
        .replace(/^%+/, "")
        .replace(/%+$/, "")
        .trim();
    if (/^\d+([.,]\d+)?$/.test(t))
        return t.replace(",", ".");
    return t;
}
/** PDF/Word `DisplayMetaField` ile aynı: boş veya yalnızca boşluk → "—" */
function displayMetaField(value) {
    const s = value == null ? "" : String(value).trim();
    return s === "" ? "—" : s;
}
/** Kart görünümü etiketleri: ikinci kelimenin ilk harfi büyük (Ana grup → Ana Grup) */
function cardViewLabel(label) {
    const parts = label.trim().split(/\s+/);
    if (parts.length < 2)
        return label;
    const second = parts[1];
    parts[1] = second.charAt(0).toLocaleUpperCase("tr-TR") + second.slice(1);
    return parts.join(" ");
}
function cardItemMetaExtraRow(label, value) {
    return `<div class="qct-item-card__meta-row"><dt>${escapeHtml(cardViewLabel(label))}</dt><dd>${escapeHtml(displayMetaField(value))}</dd></div>`;
}
// Fiyat dönüştürme
function convertPrice(price) {
    const c = currencies[currentCurrency];
    return price * (c?.rate ?? 1);
}
function getCurrencySymbol() {
    return currencies[currentCurrency]?.symbol ?? "₺";
}
// Fiyat formatlama - Türkçe formatında (binlik ayraç nokta, ondalık ayraç virgül)
function formatPrice(price) {
    const converted = convertPrice(price);
    return converted.toLocaleString("tr-TR", {
        minimumFractionDigits: 2,
        maximumFractionDigits: 2,
    });
}
function getSiparisItem(inp) {
    const itemId = Number(inp.getAttribute("data-item-id"));
    if (Number.isNaN(itemId))
        return undefined;
    return items.find((i) => i.id === itemId);
}
function isSiparisInputInRowTableView(inp) {
    return inp.closest('table.qct-table[data-table-view="row"]') != null;
}
/** Alınacak alanında metin taşmasını önler (font küçültür). Satır görünümünde uygulanmaz — sütun daralınca font küçülmesi istenmez. */
function fitSiparisInput(inp) {
    inp.style.fontSize = "";
    if (isSiparisInputInRowTableView(inp))
        return;
    if (inp.clientWidth <= 0)
        return;
    let px = parseFloat(getComputedStyle(inp).fontSize);
    if (Number.isNaN(px))
        px = 13;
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
function fitAllSiparisInputs(root) {
    if (!ENABLE_ALINACAK_MIKTAR_INPUT || !root)
        return;
    root
        .querySelectorAll(".qct-siparis-input:not(:disabled)")
        .forEach((el) => {
        fitSiparisInput(el);
    });
}
function siparisInputHtml(item, quote) {
    if (!isQuoteSelected(item.id, quote.supplierId)) {
        return `<input type="text" class="qct-siparis-input qct-siparis-input--idle" value="—" disabled tabindex="-1" title="Bu kalemi bu firmadan almak için satırı seçin" />`;
    }
    const eff = getEffectiveSiparisQty(item, quote);
    const val = escapeHtml(formatQtyForItem(item, eff));
    if (isReadOnly()) {
        return `<input type="text" class="qct-siparis-input qct-siparis-input--readonly" value="${val}" disabled readonly tabindex="-1" title="Salt okunur mod" />`;
    }
    const maxCap = maxAlinacakForQuote(item, quote);
    const minQ = minSiparisForQuote(quote);
    const maxAttr = Number.isFinite(maxCap) ? String(maxCap) : "0";
    const minAttr = Number.isFinite(minQ) ? String(minQ) : "0";
    const im = itemQuantityHasFractionalPart(item) ? "decimal" : "numeric";
    const titleHint = itemQuantityHasFractionalPart(item)
        ? `Alınacak miktar (${minAttr}–${maxAttr}, teklif miktarını aşamaz)`
        : `Alınacak miktar — tam sayı (${minAttr}–${maxAttr}, teklif miktarını aşamaz)`;
    return `<input type="text" class="qct-siparis-input" data-action="siparis-qty" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}" inputmode="${im}" autocomplete="off" spellcheck="false" data-min="${minAttr}" data-max="${maxAttr}" value="${val}" title="${escapeHtml(titleHint)}" />`;
}
function refreshQuoteTotalsUi(itemId, supplierId) {
    const item = items.find((i) => i.id === itemId);
    const quote = item?.quotes.find((q) => q.supplierId === supplierId);
    if (!item || !quote)
        return;
    const symbol = getCurrencySymbol();
    const text = `${formatPrice(lineTotalAdjusted(item, quote))} ${symbol}`;
    const root = getRoot();
    if (!root)
        return;
    root
        .querySelectorAll(`td.qct-col-total[data-item-id="${itemId}"][data-supplier-id="${supplierId}"]`)
        .forEach((el) => {
        el.textContent = text;
    });
    root
        .querySelectorAll(`.qct-quote-row[data-item-id="${itemId}"][data-supplier-id="${supplierId}"] .qct-quote-stat__val--total`)
        .forEach((el) => {
        el.textContent = text;
    });
}
function onSiparisInput(inp) {
    if (isReadOnly())
        return;
    const itemId = Number(inp.getAttribute("data-item-id"));
    const supplierId = Number(inp.getAttribute("data-supplier-id"));
    const item = items.find((i) => i.id === itemId);
    const quote = item?.quotes.find((q) => q.supplierId === supplierId);
    if (!item || !quote)
        return;
    const max = maxAlinacakForQuote(item, quote);
    const minQ = minSiparisForQuote(quote);
    const parsed = parseSiparisQtyFromText(inp.value, max, minQ, item);
    if (parsed === null) {
        updateSelectedTotal();
        return;
    }
    siparisQtyByQuote[siparisQuoteKey(itemId, supplierId)] = parsed;
    if (!itemQuantityHasFractionalPart(item)) {
        const display = formatQtyForItem(item, parsed);
        if (inp.value !== display) {
            inp.value = display;
        }
    }
    fitSiparisInput(inp);
    refreshQuoteTotalsUi(itemId, supplierId);
    updateSelectedTotal();
}
function onSiparisBlur(inp) {
    if (isReadOnly())
        return;
    const itemId = Number(inp.getAttribute("data-item-id"));
    const supplierId = Number(inp.getAttribute("data-supplier-id"));
    const item = items.find((i) => i.id === itemId);
    const quote = item?.quotes.find((q) => q.supplierId === supplierId);
    if (!item || !quote)
        return;
    const max = maxAlinacakForQuote(item, quote);
    const minQ = minSiparisForQuote(quote);
    const parsed = parseSiparisQtyFromText(inp.value, max, minQ, item);
    const final = parsed === null ? normalizeSiparisQtyClamped(item, max, minQ, max) : parsed;
    siparisQtyByQuote[siparisQuoteKey(itemId, supplierId)] = final;
    inp.value = formatQtyForItem(item, final);
    fitSiparisInput(inp);
    applySiparisClampsForItem(itemId);
    for (const q of item.quotes) {
        refreshQuoteTotalsUi(itemId, q.supplierId);
    }
    updateSelectedTotal();
}
/** "0." / "0,12" gibi sıfırı tamamlamadan yazımlar */
function siparisIncompleteZeroDecimal(t) {
    const s = t.trim().replace(/\s/g, "");
    return /^0[.,]$/.test(s) || /^0[.,]\d+$/.test(s);
}
/** Klavye ile yazılan metin (min, max] aralığına uyuyor mu */
function siparisProposedTextAllowed(nextRaw, min, max, item) {
    const t = nextRaw.trim();
    if (t === "" || t === "." || t === ",")
        return true;
    if (/[^\d.,\s]/.test(t))
        return false;
    if (!itemQuantityHasFractionalPart(item)) {
        if (/,/.test(t))
            return false;
        const n = parseIntegerQtyInput(t);
        if (n !== null) {
            if (n < 0 || n > max)
                return false;
            if (n < min) {
                const target = formatQtyForItem(item, min);
                return target.startsWith(t);
            }
            return true;
        }
        return /^[\d.]*$/.test(t);
    }
    const n = parseFloat(t.replace(",", "."));
    if (Number.isNaN(n))
        return true;
    if (n < 0 || n > max)
        return false;
    if (n === 0) {
        if (t === "0")
            return true;
        return siparisIncompleteZeroDecimal(t);
    }
    if (n < min) {
        const target = formatQtyForItem(item, min);
        return target.startsWith(t);
    }
    return true;
}
function getSiparisTeklifBounds(inp) {
    const itemId = Number(inp.getAttribute("data-item-id"));
    const supplierId = Number(inp.getAttribute("data-supplier-id"));
    const item = items.find((i) => i.id === itemId);
    const quote = item?.quotes.find((q) => q.supplierId === supplierId);
    if (!item || !quote)
        return { min: Number.NaN, max: Number.NaN };
    return {
        min: minSiparisForQuote(quote),
        max: maxAlinacakForQuote(item, quote),
    };
}
function onSiparisKeydown(ev) {
    const t = ev.target;
    if (!(t instanceof HTMLInputElement))
        return;
    if (t.getAttribute("data-action") !== "siparis-qty")
        return;
    const item = getSiparisItem(t);
    const k = ev.key;
    if (item && !itemQuantityHasFractionalPart(item) && k === ",") {
        ev.preventDefault();
        return;
    }
    if (k === "-" || k === "e" || k === "E" || k === "+" || k === "Subtract") {
        ev.preventDefault();
        return;
    }
    if (k.length === 1 &&
        !/[\d.,]/.test(k) &&
        !ev.ctrlKey &&
        !ev.metaKey &&
        !ev.altKey) {
        ev.preventDefault();
    }
}
function onSiparisBeforeInput(ev) {
    const e = ev;
    const t = ev.target;
    if (!(t instanceof HTMLInputElement))
        return;
    if (t.getAttribute("data-action") !== "siparis-qty")
        return;
    const { min, max } = getSiparisTeklifBounds(t);
    if (!Number.isFinite(max) || !Number.isFinite(min))
        return;
    const type = e.inputType;
    if (type !== "insertText" &&
        type !== "insertCompositionText" &&
        type !== "insertFromPaste") {
        return;
    }
    let insert = e.data ?? "";
    if (type === "insertFromPaste") {
        const clip = e
            .clipboardData;
        insert = e.data ?? (clip ? clip.getData("text/plain") : "") ?? "";
    }
    const start = t.selectionStart ?? 0;
    const end = t.selectionEnd ?? 0;
    const nextRaw = t.value.slice(0, start) + insert + t.value.slice(end);
    const item = getSiparisItem(t);
    if (!item)
        return;
    if (!siparisProposedTextAllowed(nextRaw, min, max, item)) {
        ev.preventDefault();
    }
}
/** Teklif miktarı talep miktarına göre: düşük (kırmızı) / yüksek (açık kahve) */
function qtyVsRequestClass(item, quote) {
    if (quote.teklifMiktari < item.quantity)
        return " qct-qty-below-request";
    if (quote.teklifMiktari > item.quantity)
        return " qct-qty-above-request";
    return "";
}
/** Firma teslim tarihi, malzemedeki istenen teslim tarihinden sonraysa vurgu sınıfı */
function terminLateClass(item, quote) {
    const req = item.requestTerminDate;
    const qd = quote.quoteTerminDate;
    if (!req || !qd)
        return "";
    const want = new Date(req + "T12:00:00");
    const got = new Date(qd + "T12:00:00");
    if (Number.isNaN(want.getTime()) || Number.isNaN(got.getTime()))
        return "";
    return got.getTime() > want.getTime() ? " qct-termin-late" : "";
}
// Fiyat renk sınıfı (birim fiyata göre)
function getPriceColorClass(item, supplierId) {
    const quote = item.quotes.find((q) => q.supplierId === supplierId);
    if (!quote)
        return "";
    const unitPrices = item.quotes.map((q) => q.unitPrice);
    const minUnitPrice = Math.min(...unitPrices);
    const maxUnitPrice = Math.max(...unitPrices);
    if (quote.unitPrice === minUnitPrice)
        return "price-min";
    if (quote.unitPrice === maxUnitPrice)
        return "price-max";
    return "";
}
function getMinPriceSupplierIds(item) {
    if (!item.quotes.length)
        return [];
    const minUnitPrice = Math.min(...item.quotes.map((q) => q.unitPrice));
    return item.quotes
        .filter((q) => q.unitPrice === minUnitPrice)
        .map((q) => q.supplierId);
}
function initSiparisQtyForSelectedQuote(item, quote) {
    if (!ENABLE_ALINACAK_MIKTAR_INPUT)
        return;
    if (!isQuoteSelected(item.id, quote.supplierId))
        return;
    const k = siparisQuoteKey(item.id, quote.supplierId);
    if (siparisQtyByQuote[k] !== undefined)
        return;
    const minQ = minSiparisForQuote(quote);
    const maxQ = maxAlinacakForQuote(item, quote);
    siparisQtyByQuote[k] = normalizeSiparisQtyClamped(item, quote.teklifMiktari, minQ, maxQ);
}
// Tedarikçi seçimi (aynı ✓’e tekrar tıklanınca seçim kalkar; çoklu modda birden fazla ✓)
function selectItem(itemId, supplierId) {
    if (isReadOnly())
        return;
    const item = items.find((i) => i.id === itemId);
    const quote = item?.quotes.find((q) => q.supplierId === supplierId);
    let ids = [...getSelectedSupplierIds(itemId)];
    const idx = ids.indexOf(supplierId);
    if (ENABLE_MULTI_SUPPLIER_SELECTION &&
        ENABLE_ALINACAK_MIKTAR_INPUT &&
        item &&
        quote) {
        if (idx >= 0) {
            ids = ids.filter((x) => x !== supplierId);
            delete siparisQtyByQuote[siparisQuoteKey(itemId, supplierId)];
            if (ids.length === 0) {
                delete selectedSupplierIdsByItem[itemId];
            }
            else {
                selectedSupplierIdsByItem[itemId] = ids;
            }
        }
        else {
            ids.push(supplierId);
            selectedSupplierIdsByItem[itemId] = ids;
            if (ENABLE_ALINACAK_MIKTAR_INPUT) {
                const k = siparisQuoteKey(itemId, supplierId);
                if (siparisQtyByQuote[k] === undefined) {
                    const minQ = minSiparisForQuote(quote);
                    const maxQ = maxAlinacakForQuote(item, quote);
                    siparisQtyByQuote[k] = normalizeSiparisQtyClamped(item, quote.teklifMiktari, minQ, maxQ);
                }
            }
            applySiparisClampsForItem(itemId);
        }
    }
    else {
        if (idx >= 0) {
            delete selectedSupplierIdsByItem[itemId];
            clearSiparisForItem(itemId);
        }
        else {
            const prev = ids[0];
            if (prev != null && prev !== supplierId) {
                delete siparisQtyByQuote[siparisQuoteKey(itemId, prev)];
            }
            selectedSupplierIdsByItem[itemId] = [supplierId];
            if (ENABLE_ALINACAK_MIKTAR_INPUT && item && quote) {
                const k = siparisQuoteKey(itemId, supplierId);
                if (siparisQtyByQuote[k] === undefined) {
                    const minQ = minSiparisForQuote(quote);
                    const maxQ = maxAlinacakForQuote(item, quote);
                    siparisQtyByQuote[k] = normalizeSiparisQtyClamped(item, quote.teklifMiktari, minQ, maxQ);
                }
            }
        }
    }
    renderTable();
    updateSelectedTotal();
    warnIfItemSelectionNotOptimal(itemId);
}
function findQuoteBySupplierId(item, supplierId) {
    if (supplierId == null)
        return undefined;
    const sid = Number(supplierId);
    if (Number.isNaN(sid))
        return undefined;
    return item.quotes.find((q) => Number(q.supplierId) === sid);
}
function evaluateMukayeseSelectionCompleteness(itemList, selectedByItem) {
    const missingItems = [];
    const missingItemIds = [];
    const itemsWithoutQuotes = [];
    for (const item of itemList) {
        const row = {
            itemId: item.id,
            material: item.material,
            code: item.code,
        };
        if (!item.quotes || item.quotes.length === 0) {
            itemsWithoutQuotes.push(row);
            continue;
        }
        const ids = selectedByItem[item.id] ?? [];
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
    const itemsWithQuotes = itemList.filter((i) => i.quotes && i.quotes.length > 0).length;
    const itemsWithValidSelection = itemList.filter((i) => {
        if (!i.quotes || i.quotes.length === 0)
            return false;
        const ids = selectedByItem[i.id] ?? [];
        return ids.length > 0 && ids.every((sid) => findQuoteBySupplierId(i, sid));
    }).length;
    return {
        isComplete: missingItemIds.length === 0,
        missingItemIds,
        missingItems,
        itemsWithoutQuotes,
        summary: {
            totalItems: itemList.length,
            itemsWithQuotes,
            itemsWithValidSelection,
        },
    };
}
function validateSelectionCompleteness() {
    return evaluateMukayeseSelectionCompleteness(items, selectedSupplierIdsByItem);
}
// Para birimi değiştirme
function changeCurrency(currency) {
    if (!currencies[currency])
        return;
    currentCurrency = currency;
    const root = getRoot();
    root?.querySelector("details.qct-currency-mobile")?.removeAttribute("open");
    syncCurrencyButtonActive();
    updateCurrencySummaryLabel();
    renderTable();
    updateSelectedTotal();
}
function readColumnStickyPreference() {
    try {
        const v = sessionStorage.getItem(COLUMN_STICKY_STORAGE_KEY);
        if (v === "0")
            return false;
        if (v === "1")
            return true;
    }
    catch {
        /* ignore */
    }
    return true;
}
function readHiddenMaterialCols() {
    try {
        const raw = sessionStorage.getItem(MATERIAL_COL_HIDDEN_STORAGE_KEY);
        if (!raw)
            return new Set(DEFAULT_HIDDEN_MATERIAL_COLS);
        const parsed = JSON.parse(raw);
        if (!Array.isArray(parsed))
            return new Set(DEFAULT_HIDDEN_MATERIAL_COLS);
        const hideable = new Set(MATERIAL_DETAIL_COLUMNS.filter((c) => c.hideable).map((c) => c.id));
        return new Set(parsed.filter((id) => typeof id === "string" && hideable.has(id)));
    }
    catch {
        return new Set(DEFAULT_HIDDEN_MATERIAL_COLS);
    }
}
function isMaterialColHidden(colId) {
    return hiddenMaterialCols.has(colId);
}
function visibleMaterialColCount() {
    return MATERIAL_DETAIL_COLUMNS.filter((c) => !c.hideable || !isMaterialColHidden(c.id)).length;
}
function isItemFilterActive() {
    return itemFilter.search.trim() !== "";
}
function itemFilterSearchHaystack(item) {
    const parts = [
        item.material,
        item.code,
        item.brand,
        item.model,
        item.mainGroup,
        item.subGroup,
        item.itemType,
        item.requestNumbers,
        ...(item.requestNumbersList ?? []),
    ];
    return parts
        .map((p) => String(p ?? "").trim())
        .filter(Boolean)
        .join(" ")
        .toLocaleLowerCase("tr-TR");
}
function matchesItemFilter(item) {
    const q = itemFilter.search.trim().toLocaleLowerCase("tr-TR");
    if (!q)
        return true;
    return itemFilterSearchHaystack(item).includes(q);
}
function getDisplayItems() {
    if (!isItemFilterActive())
        return items;
    return items.filter(matchesItemFilter);
}
function syncFilterBarUi() {
    const searchEl = qctGetElementById("qctFilterSearch");
    const bar = qctGetElementById("qctFilterBar");
    if (searchEl && document.activeElement !== searchEl) {
        searchEl.value = itemFilter.search;
    }
    bar?.classList.toggle("qct-filter-bar--active", isItemFilterActive());
}
function applyItemFilterUpdate(rerender = true) {
    syncFilterBarUi();
    if (rerender)
        renderTable();
}
function clearItemFilter() {
    itemFilter = { ...DEFAULT_ITEM_FILTER };
    applyItemFilterUpdate();
}
function attachFilterBarListeners() {
    const searchEl = qctGetElementById("qctFilterSearch");
    if (!searchEl)
        return;
    searchEl.addEventListener("input", () => {
        itemFilter.search = searchEl.value;
        if (itemFilterSearchDebounce)
            clearTimeout(itemFilterSearchDebounce);
        itemFilterSearchDebounce = setTimeout(() => {
            itemFilterSearchDebounce = null;
            applyItemFilterUpdate();
        }, 200);
    });
    searchEl.addEventListener("keydown", (ev) => {
        if (ev.key === "Escape") {
            ev.preventDefault();
            itemFilter.search = "";
            searchEl.value = "";
            applyItemFilterUpdate();
        }
    });
}
function buildRowColgroupWidthPercents() {
    const widths = getRowLayoutColumnWidthsPx();
    const total = widths.reduce((sum, w) => sum + w, 0) || 1;
    return widths.map((w) => `${(w / total) * 100}%`);
}
function materialColVisibilityPanel() {
    const checks = MATERIAL_DETAIL_COLUMNS.filter((c) => c.hideable)
        .map((c) => {
        const checked = !isMaterialColHidden(c.id) ? " checked" : "";
        return `<label class="qct-context-menu-check"><input type="checkbox" data-action="set-material-col-visible" data-material-col="${c.id}"${checked} /><span>${escapeHtml(c.label)}</span></label>`;
    })
        .join("");
    return `<div class="qct-context-menu-section"><div class="qct-context-menu-section-title">Kolon göster/gizle</div>${checks}</div>`;
}
function setMaterialColVisibility(colId, visible) {
    const def = MATERIAL_DETAIL_COLUMNS.find((c) => c.id === colId);
    if (!def?.hideable)
        return;
    const shouldHide = !visible;
    if (shouldHide === hiddenMaterialCols.has(colId))
        return;
    if (shouldHide)
        hiddenMaterialCols.add(colId);
    else
        hiddenMaterialCols.delete(colId);
    try {
        sessionStorage.setItem(MATERIAL_COL_HIDDEN_STORAGE_KEY, JSON.stringify([...hiddenMaterialCols]));
    }
    catch {
        /* ignore */
    }
    renderHeader();
    renderTable();
    refreshMaterialColContextMenu();
    contextMenuSuppressCloseUntil = Date.now() + 300;
}
function refreshMaterialColContextMenu() {
    if (!contextMenuTarget)
        return;
    if (contextMenuTarget.zone !== "sticky" &&
        contextMenuTarget.zone !== "materialCol") {
        return;
    }
    const menu = qctGetElementById("qctContextMenu");
    if (!menu || menu.classList.contains("qct-hidden"))
        return;
    const left = menu.style.left;
    const top = menu.style.top;
    menu.innerHTML = buildContextMenuHtml(contextMenuTarget);
    menu.style.left = left;
    menu.style.top = top;
}
function buildContextMenuHtml(target) {
    if (target.zone === "sticky") {
        const label = columnStickyEnabled
            ? "Malzeme sütunlarını kaydır"
            : "Malzeme sütunlarını sabitle";
        return (`<button type="button" class="qct-context-menu-item" data-action="toggle-column-sticky">${escapeHtml(label)}</button>` +
            materialColVisibilityPanel());
    }
    if (target.zone === "materialCol") {
        const def = MATERIAL_DETAIL_COLUMNS.find((c) => c.id === target.colId);
        let html = "";
        if (def?.hideable) {
            html = `<button type="button" class="qct-context-menu-item" data-action="hide-material-col" data-material-col="${target.colId}">${escapeHtml(def.label)} sütununu gizle</button>`;
        }
        return html + materialColVisibilityPanel();
    }
    if (target.zone === "item") {
        return `
      <button type="button" class="qct-context-menu-item" data-action="open-malzeme-card">Malzeme Kartını görüntüle</button>
      <button type="button" class="qct-context-menu-item" data-action="open-talep-form">Talep(ler)i görüntüle</button>
    `;
    }
    return `
    <button type="button" class="qct-context-menu-item" data-action="open-teklif-form">Teklif formunu görüntüle</button>
    <button type="button" class="qct-context-menu-item" data-action="open-cari-card">Cari kartını görüntüle</button>
  `;
}
function materialColCellHtml(item, colId) {
    switch (colId) {
        case "idx":
            return "";
        case "material":
            return escapeHtml(item.material);
        case "code":
            return escapeHtml(item.code);
        case "itemType":
            return escapeHtml(displayMetaField(item.itemType));
        case "brand":
            return escapeHtml(displayMetaField(item.brand));
        case "model":
            return escapeHtml(displayMetaField(item.model));
        case "mainGroup":
            return escapeHtml(displayMetaField(item.mainGroup));
        case "subGroup":
            return escapeHtml(displayMetaField(item.subGroup));
        case "quantity":
            return formatQtyForItem(item, item.quantity);
        case "unit":
            return escapeHtml(item.unit);
        case "requestTermin":
            return escapeHtml(formatDateDisplay(item.requestTerminDate));
        case "vat":
            return escapeHtml(formatKdvDisplay(item.vatRate));
        default:
            return "—";
    }
}
function materialColHeaderHtml(def) {
    if (def.hideable && isMaterialColHidden(def.id))
        return "";
    return `<th class="qct-th qct-th-sub qct-sticky-col qct-sticky-col-${def.stickyIndex}" data-material-col="${def.id}" data-col-resize="mat:${def.id}" scope="col">${escapeHtml(def.label)}</th>`;
}
function materialColBodyHtml(item, def, rowIndex) {
    if (def.hideable && isMaterialColHidden(def.id))
        return "";
    const val = def.id === "idx" ? String(rowIndex + 1) : materialColCellHtml(item, def.id);
    return `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-${def.stickyIndex}" data-context-zone="item" data-item-id="${item.id}" data-material-col="${def.id}">${val}</td>`;
}
function materialColRowModeHeaderHtml(def) {
    const hiddenClass = isMaterialColHidden(def.id)
        ? " qct-material-col-hidden"
        : "";
    const extraClass = def.id === "quantity"
        ? " qct-th-row-miktar"
        : def.id === "unit"
            ? " qct-th-row-birim"
            : def.id === "requestTermin"
                ? " qct-th-row-istenen"
                : "";
    return `<th class="qct-th${extraClass}${hiddenClass}" data-material-col="${def.id}" data-col-resize="mat:${def.id}">${escapeHtml(def.label)}</th>`;
}
function materialColRowModeBodyHtml(item, def, itemIdx, rowspan) {
    const hiddenClass = isMaterialColHidden(def.id)
        ? " qct-material-col-hidden"
        : "";
    const val = def.id === "idx" ? String(itemIdx + 1) : materialColCellHtml(item, def.id);
    return `<td class="qct-td qct-sticky-col qct-sticky-col-${def.stickyIndex}${hiddenClass}" rowspan="${rowspan}" data-context-zone="item" data-item-id="${item.id}" data-material-col="${def.id}">${val}</td>`;
}
function applyMaterialColumnHiddenClasses(table) {
    table.querySelectorAll("[data-material-col]").forEach((el) => {
        const colId = el.getAttribute("data-material-col");
        if (!colId)
            return;
        const def = MATERIAL_DETAIL_COLUMNS.find((c) => c.id === colId);
        const hidden = !!def?.hideable && isMaterialColHidden(colId);
        el.classList.toggle("qct-material-col-hidden", hidden);
        el.classList.remove("qct-th-left-group-end", "qct-td-left-group-end");
    });
}
function syncMaterialColumnStickyLayout() {
    const root = getRoot();
    if (!root || viewMode === "card")
        return;
    const table = root.querySelector("table.qct-table");
    if (!table)
        return;
    applyMaterialColumnHiddenClasses(table);
    let left = 0;
    let lastVisibleColId = null;
    for (const def of MATERIAL_DETAIL_COLUMNS) {
        const hidden = def.hideable && isMaterialColHidden(def.id);
        const w = hidden ? 0 : getMaterialColWidthPx(def);
        if (viewMode === "column") {
            table.style.setProperty(`--qct-sticky-w${def.stickyIndex}`, `${w}px`);
            table.style.setProperty(`--qct-sticky-left-${def.stickyIndex}`, `${left}px`);
        }
        else if (viewMode === "row") {
            table.style.setProperty(`--qct-row-col-min-${def.stickyIndex}`, `${w}px`);
        }
        if (!hidden) {
            left += w;
            lastVisibleColId = def.id;
        }
    }
    if (viewMode === "column") {
        table.style.setProperty("--qct-sticky-material-span", `${left}px`);
        const visCount = visibleMaterialColCount();
        table
            .querySelectorAll(".qct-th-sticky-group, .qct-td-sticky-group")
            .forEach((el) => {
            el.colSpan = visCount;
        });
        for (const def of COLUMN_QUOTE_COL_RESIZE_DEFS) {
            const qw = getQuoteColWidthPx("column", def);
            table.style.setProperty(def.cssVar, `${qw}px`);
        }
        syncColumnTableMinWidth(table);
    }
    else if (viewMode === "row") {
        for (const def of ROW_QUOTE_COL_RESIZE_DEFS) {
            const qw = getQuoteColWidthPx("row", def);
            table.style.setProperty(def.cssVar, `${qw}px`);
        }
    }
    if (lastVisibleColId != null) {
        table
            .querySelectorAll(`[data-material-col="${lastVisibleColId}"]`)
            .forEach((el) => {
            if (viewMode === "row" && el.tagName === "TH")
                return;
            el.classList.add(el.tagName === "TH"
                ? "qct-th-left-group-end"
                : "qct-td-left-group-end");
        });
    }
}
function toggleMaterialColVisibility(colId) {
    setMaterialColVisibility(colId, isMaterialColHidden(colId));
}
function syncColumnStickyState() {
    const root = getRoot();
    if (!root)
        return;
    const mobile = typeof window !== "undefined" && window.innerWidth <= MOBILE_MAX_WIDTH;
    if (viewMode !== "column" || mobile) {
        root.classList.remove("qct-column-sticky-off");
        return;
    }
    root.classList.toggle("qct-column-sticky-off", !columnStickyEnabled);
}
function toggleColumnSticky() {
    columnStickyEnabled = !columnStickyEnabled;
    try {
        sessionStorage.setItem(COLUMN_STICKY_STORAGE_KEY, columnStickyEnabled ? "1" : "0");
    }
    catch {
        /* ignore */
    }
    syncColumnStickyState();
    applyDemoColumnWidthRefresh();
}
function setViewMode(mode) {
    viewMode = mode;
    const root = getRoot();
    if (root) {
        root.querySelectorAll('[data-action="set-view-mode"]').forEach((el) => {
            const btn = el;
            const m = btn.getAttribute("data-view-mode");
            btn.classList.toggle("active", m === mode);
        });
    }
    renderTable();
}
function renderHeader() {
    const thead = qctGetElementById("tableHead");
    if (!thead)
        return;
    if (viewMode === "card") {
        thead.innerHTML = `<tr class="qct-thead-row qct-thead-row-main"><th class="qct-th qct-th-sr-only" scope="colgroup">Kalemler ve teklifler</th></tr>`;
        return;
    }
    const suppliers = getSuppliers();
    const lastSupplierIdx = suppliers.length - 1;
    if (viewMode === "column") {
        let row1 = `<tr class="qct-thead-row qct-thead-row-main">`;
        row1 += `<th class="qct-th qct-th-sticky-group" colspan="${visibleMaterialColCount()}">Malzeme Detayı</th>`;
        suppliers.forEach((s, idx) => {
            const borderClass = idx === lastSupplierIdx ? "qct-th-supplier-last" : "qct-th-supplier";
            row1 += `<th class="qct-th ${borderClass}" colspan="${SUPPLIER_SUBCOL_COUNT}" data-supplier-id="${s.id}" data-context-zone="quote">${escapeHtml(s.name)}</th>`;
        });
        row1 += `</tr>`;
        let row2 = `<tr class="qct-thead-row qct-thead-row-sub">`;
        for (const def of MATERIAL_DETAIL_COLUMNS) {
            row2 += materialColHeaderHtml(def);
        }
        suppliers.forEach((s, idx) => {
            const endClass = idx === lastSupplierIdx
                ? "qct-th-supplier-sub-last"
                : "qct-th-supplier-sub-divider";
            const sid = ` data-supplier-id="${s.id}" data-context-zone="quote"`;
            const resize = (key) => ` data-col-resize="col:${key}"`;
            row2 += `<th class="qct-th qct-th-sub qct-col-qty"${resize("qty")}${sid}>Teklif Miktarı</th>`;
            if (ENABLE_ALINACAK_MIKTAR_INPUT) {
                row2 += `<th class="qct-th qct-th-sub qct-col-siparis"${resize("siparis")}${sid}>Alınacak</th>`;
            }
            row2 += `<th class="qct-th qct-th-sub qct-col-unit-price"${resize("unit-price")}${sid}>Birim Fiyat</th>`;
            row2 += `<th class="qct-th qct-th-sub qct-col-total"${resize("total")}${sid}>Toplam Tutar</th>`;
            row2 += `<th class="qct-th qct-th-sub qct-col-termin"${resize("termin")}${sid}>Teslim Tarihi</th>`;
            row2 += `<th class="qct-th qct-th-sub qct-th-select qct-col-select ${endClass}"${resize("select")}${sid}>Seç</th>`;
        });
        row2 += `</tr>`;
        thead.innerHTML = row1 + row2;
    }
    else if (viewMode === "row") {
        const colCount = visibleMaterialColCount() + ROW_VIEW_QUOTE_COL_COUNT;
        let row1 = `<tr class="qct-thead-row qct-thead-row-main">`;
        row1 += `<th class="qct-th" colspan="${colCount}">Satır Görünümü — Tedarikçi Bazlı</th>`;
        row1 += `</tr>`;
        let row2 = `<tr class="qct-thead-row qct-thead-row-sub">`;
        for (const def of MATERIAL_DETAIL_COLUMNS) {
            row2 += materialColRowModeHeaderHtml(def);
        }
        row2 += `<th class="qct-th" data-col-resize="row:firma">Firma</th>`;
        row2 += `<th class="qct-th" data-col-resize="row:qty">Teklif Miktarı</th>`;
        if (ENABLE_ALINACAK_MIKTAR_INPUT) {
            row2 += `<th class="qct-th" data-col-resize="row:siparis">Alınacak</th>`;
        }
        row2 += `<th class="qct-th" data-col-resize="row:unit-price">Birim Fiyat</th>`;
        row2 += `<th class="qct-th" data-col-resize="row:total">Toplam Tutar</th>`;
        row2 += `<th class="qct-th qct-th-row-termin" data-col-resize="row:termin" title="Teslim Tarihi">Teslim Tarihi</th>`;
        row2 += `<th class="qct-th qct-th-row-select qct-th-select" data-col-resize="row:select">Seç</th>`;
        row2 += `</tr>`;
        thead.innerHTML = row1 + row2;
    }
    syncMaterialColumnStickyLayout();
}
function renderColumnModeBody(symbol) {
    const suppliers = getSuppliers();
    const displayItems = getDisplayItems();
    let html = "";
    if (displayItems.length === 0) {
        const colSpan = visibleMaterialColCount() + suppliers.length * SUPPLIER_SUBCOL_COUNT;
        return `<tr class="qct-tr qct-tr-filter-empty"><td class="qct-td qct-td-filter-empty" colspan="${colSpan}">Filtreye uyan kalem yok. Filtreleri temizleyin veya arama metnini değiştirin.</td></tr>`;
    }
    displayItems.forEach((item, idx) => {
        const rowClass = idx % 2 === 0 ? "qct-tr qct-tr-even" : "qct-tr qct-tr-odd";
        html += `<tr class="${rowClass}">`;
        for (const def of MATERIAL_DETAIL_COLUMNS) {
            html += materialColBodyHtml(item, def, idx);
        }
        suppliers.forEach((s, sIdx) => {
            const quote = item.quotes.find((q) => q.supplierId === s.id);
            const firmDividerClass = sIdx < suppliers.length - 1 ? "qct-td-firm-divider" : "";
            if (!quote) {
                const noOfferTitle = "Bu firma bu malzeme için teklif vermedi";
                const zQty = formatQtyForItem(item, 0);
                const zMoney = `${formatPrice(0)} ${symbol}`;
                html += `<td class="qct-td qct-col-qty qct-td--no-offer" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.id}" title="${escapeHtml(noOfferTitle)}">${zQty}</td>`;
                if (ENABLE_ALINACAK_MIKTAR_INPUT) {
                    html += `<td class="qct-td qct-col-siparis qct-td--no-offer" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.id}"><input type="text" class="qct-siparis-input qct-siparis-input--idle" value="0" disabled tabindex="-1" title="${escapeHtml(noOfferTitle)}" /></td>`;
                }
                html += `<td class="qct-td qct-td-price qct-col-unit-price qct-td--no-offer" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.id}">${zMoney}</td>`;
                html += `<td class="qct-td qct-td-total qct-col-total qct-td--no-offer" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.id}">${zMoney}</td>`;
                html += `<td class="qct-td qct-col-termin qct-td--no-offer" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.id}">${escapeHtml(formatDateDisplay(""))}</td>`;
                html += `<td class="qct-td qct-td-select qct-col-select ${firmDividerClass} qct-td--no-offer" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.id}">
          <button type="button" class="select-btn select-btn--no-offer" disabled aria-disabled="true" tabindex="-1" data-item-id="${item.id}" data-supplier-id="${s.id}" title="${escapeHtml(noOfferTitle)}"></button>
        </td>`;
                return;
            }
            const isSelected = isQuoteSelected(item.id, s.id);
            const priceColorClass = getPriceColorClass(item, s.id);
            const qtyVsClass = qtyVsRequestClass(item, quote);
            html += `<td class="qct-td qct-col-qty${qtyVsClass}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.id}">${formatQtyForItem(item, quote.teklifMiktari)}</td>`;
            if (ENABLE_ALINACAK_MIKTAR_INPUT) {
                html += `<td class="qct-td qct-col-siparis" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.id}">${siparisInputHtml(item, quote)}</td>`;
            }
            html += `<td class="qct-td qct-td-price qct-col-unit-price ${priceColorClass}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.id}">${formatPrice(quote.unitPrice)} ${symbol}</td>`;
            html += `<td class="qct-td qct-td-total qct-col-total" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.id}">${formatPrice(lineTotalAdjusted(item, quote))} ${symbol}</td>`;
            html += `<td class="qct-td qct-col-termin${terminLateClass(item, quote)}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.id}">${escapeHtml(formatDateDisplay(quote.quoteTerminDate))}</td>`;
            html += `<td class="qct-td qct-td-select qct-col-select ${firmDividerClass}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${s.id}">
        ${selectButtonHtml(isSelected, item.id, s.id)}
      </td>`;
        });
        html += "</tr>";
    });
    const totals = [];
    for (const s of suppliers) {
        const total = displayItems.reduce((sum, item) => {
            const quote = item.quotes.find((q) => q.supplierId === s.id);
            return sum + (quote?.total || 0);
        }, 0);
        totals.push(total);
    }
    html += '<tr class="qct-tr qct-tr-total">';
    html += `<td class="qct-td qct-td-total-label qct-td-sticky-group" colspan="${visibleMaterialColCount()}">GENEL TOPLAM</td>`;
    for (let i = 0; i < suppliers.length; i++) {
        const total = totals[i];
        const sid = suppliers[i].id;
        let selectedSum = 0;
        let unitPriceSum = 0;
        for (const item of displayItems) {
            const quote = item.quotes.find((q) => q.supplierId === sid);
            if (quote)
                unitPriceSum += quote.unitPrice;
            if (quote && isQuoteSelected(item.id, sid)) {
                selectedSum += lineTotalAdjusted(item, quote);
            }
        }
        const selectedCellText = selectedSum > 0 ? `${formatPrice(selectedSum)} ${symbol}` : "—";
        const unitPriceCellText = `${formatPrice(unitPriceSum)} ${symbol}`;
        const firmDividerClass = i < suppliers.length - 1 ? "qct-td-firm-divider" : "";
        html += '<td class="qct-td qct-td-total-row qct-col-qty"></td>';
        if (ENABLE_ALINACAK_MIKTAR_INPUT) {
            html += '<td class="qct-td qct-td-total-row qct-col-siparis"></td>';
        }
        html += `<td class="qct-td qct-td-total-row qct-td-total-unit-aggregate qct-col-unit-price" title="Bu firmaya ait tüm kalemlerde birim fiyat toplamı">${unitPriceCellText}</td>`;
        html += `<td class="qct-td qct-td-total-row qct-td-total-amount qct-col-total">${formatPrice(total)} ${symbol}</td>`;
        html += '<td class="qct-td qct-td-total-row qct-col-termin"></td>';
        html += `<td class="qct-td qct-td-total-row qct-td-total-selected qct-col-select ${firmDividerClass}" data-supplier-id="${sid}" title="Bu firmada seçilen kalemlerin toplamı">${selectedCellText}</td>`;
    }
    html += "</tr>";
    return html;
}
/**
 * Kalem için “en son gelen teklif” — şimdilik `quotes` dizisindeki son satır (API genelde kronolojik ekler).
 * İleride teklif tarihi alanı eklendiğinde burada max tarih seçilebilir.
 */
function getLastOfferQuote(item) {
    const qs = item.quotes;
    if (!qs.length)
        return undefined;
    return qs[qs.length - 1];
}
const QCT_CARD_COLLAPSE_SVG = `<svg class="qct-item-card__collapse-svg" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M6 9l6 6 6-6"/></svg>`;
function buildCardViewHtml(symbol) {
    const displayItems = getDisplayItems();
    if (displayItems.length === 0) {
        return `<div class="qct-filter-empty" role="status">Filtreye uyan kalem yok. Filtreleri temizleyin veya arama metnini değiştirin.</div>`;
    }
    let html = "";
    displayItems.forEach((item, cardIdx) => {
        const cardTone = item.id % 2 === 0 ? "qct-item-card--even" : "qct-item-card--odd";
        const lastOffer = getLastOfferQuote(item);
        const lastOfferSupplierId = lastOffer?.supplierId;
        const cardBodyId = `qct-card-collapsible-${item.id}`;
        html += `<article class="qct-item-card ${cardTone}" data-item-id="${item.id}" data-context-zone="item">`;
        html += `<div class="qct-item-card__ribbon" aria-hidden="true"></div>`;
        html += `<header class="qct-item-card__head">`;
        html += `<div class="qct-item-card__head-row">`;
        html += `<h3 class="qct-item-card__title">${cardIdx + 1}- ${escapeHtml(item.material)}</h3>`;
        html += `<button type="button" class="qct-item-card__collapse-toggle" aria-expanded="true" aria-controls="${cardBodyId}" data-action="toggle-item-card-collapse" data-item-id="${item.id}" title="Malzeme detayı ve teklifleri göster veya gizle">`;
        html += `<span class="qct-item-card__collapse-icon">${QCT_CARD_COLLAPSE_SVG}</span>`;
        html += `</button>`;
        html += `</div>`;
        html += `<div class="qct-item-card__collapsible" id="${cardBodyId}">`;
        html += `<div class="qct-item-card__collapsible-inner">`;
        html += `<div class="qct-item-card__meta-wrap">`;
        html += `<dl class="qct-item-card__meta qct-item-card__meta--grid" aria-label="Malzeme bilgileri">`;
        html += `<div class="qct-item-card__meta-col">`;
        html += `<div class="qct-item-card__meta-row"><dt>Kod</dt><dd>${escapeHtml(item.code)}</dd></div>`;
        html += cardItemMetaExtraRow("Tipi", item.itemType);
        html += `</div>`;
        html += `<div class="qct-item-card__meta-col">`;
        html += cardItemMetaExtraRow("Marka", item.brand);
        html += cardItemMetaExtraRow("Model", item.model);
        html += `</div>`;
        html += `<div class="qct-item-card__meta-col qct-item-card__meta-col--extra">`;
        html += cardItemMetaExtraRow("Ana grup", item.mainGroup);
        html += cardItemMetaExtraRow("Alt grup", item.subGroup);
        html += `</div>`;
        html += `<div class="qct-item-card__meta-col qct-item-card__meta-col--extra">`;
        html += `<div class="qct-item-card__meta-row"><dt>${escapeHtml(cardViewLabel("İstenen teslim"))}</dt><dd>${escapeHtml(formatDateDisplay(item.requestTerminDate))}</dd></div>`;
        html += `<div class="qct-item-card__meta-row"><dt>KDV (%)</dt><dd>${escapeHtml(formatKdvDisplay(item.vatRate))}</dd></div>`;
        html += `</div>`;
        html += `</dl>`;
        html += `</div>`;
        html += `<fieldset class="qct-item-card__quotes">`;
        html += `<legend class="qct-item-card__quotes-label">Teklifler</legend>`;
        item.quotes.forEach((quote) => {
            const priceColorClass = getPriceColorClass(item, quote.supplierId);
            const isSelected = isQuoteSelected(item.id, quote.supplierId);
            const lastOfferClass = lastOfferSupplierId != null && quote.supplierId === lastOfferSupplierId
                ? " qct-quote-row--last-offer"
                : "";
            html += `<div class="qct-quote-row ${priceColorClass}${lastOfferClass}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">`;
            html += `<div class="qct-quote-row__title-row">`;
            html += `<div class="qct-quote-row__firm">${escapeHtml(quote.supplierName)}</div>`;
            html += `</div>`;
            html += `<div class="qct-quote-row__termin qct-quote-row__termin--mobile" aria-label="Teslim tarihi"><span class="qct-quote-row__termin-val${terminLateClass(item, quote)}">${escapeHtml(formatDateDisplay(quote.quoteTerminDate))}</span></div>`;
            html += `<div class="qct-quote-row__main">`;
            html += `<div class="qct-quote-row__stats">`;
            html += `<span class="qct-quote-stat"><span class="qct-quote-stat__label">${escapeHtml(cardViewLabel("Teklif miktarı"))}</span><span class="qct-quote-stat__val${qtyVsRequestClass(item, quote)}">${formatQtyForItem(item, quote.teklifMiktari)}</span></span>`;
            if (ENABLE_ALINACAK_MIKTAR_INPUT) {
                html += `<div class="qct-quote-stat qct-quote-stat--siparis"><div class="qct-quote-stat__siparis-stack"><div class="qct-quote-stat__label">Alınacak</div><div class="qct-quote-stat__val">${siparisInputHtml(item, quote)}</div></div></div>`;
            }
            html += `<span class="qct-quote-stat"><span class="qct-quote-stat__label">${escapeHtml(cardViewLabel("Birim fiyat"))}</span><span class="qct-quote-stat__val">${formatPrice(quote.unitPrice)} ${symbol}</span></span>`;
            html += `<span class="qct-quote-stat"><span class="qct-quote-stat__label">Toplam</span><span class="qct-quote-stat__val qct-quote-stat__val--total">${formatPrice(lineTotalAdjusted(item, quote))} ${symbol}</span></span>`;
            html += `<span class="qct-quote-stat qct-quote-stat--teslim-desktop"><span class="qct-quote-stat__label">Teslim</span><span class="qct-quote-stat__val${terminLateClass(item, quote)}">${escapeHtml(formatDateDisplay(quote.quoteTerminDate))}</span></span>`;
            html += `</div></div>`;
            html += `<div class="qct-quote-row__action">`;
            html += selectButtonHtml(isSelected, item.id, quote.supplierId);
            html += `</div></div>`;
        });
        html += `</fieldset>`;
        html += `</div></div>`;
        html += `</header></article>`;
    });
    return html;
}
function renderRowModeBody(symbol) {
    let html = "";
    const colCount = visibleMaterialColCount() + ROW_VIEW_QUOTE_COL_COUNT;
    const displayItems = getDisplayItems();
    if (displayItems.length === 0) {
        return `<tr class="qct-tr qct-tr-filter-empty"><td class="qct-td qct-td-filter-empty" colspan="${colCount}">Filtreye uyan kalem yok. Filtreleri temizleyin veya arama metnini değiştirin.</td></tr>`;
    }
    displayItems.forEach((item, itemIdx) => {
        item.quotes.forEach((quote, qIdx) => {
            const isFirst = qIdx === 0;
            const rowClass = item.id % 2 === 0 ? "qct-tr qct-tr-even" : "qct-tr qct-tr-odd";
            html += `<tr class="${rowClass}">`;
            if (isFirst) {
                for (const def of MATERIAL_DETAIL_COLUMNS) {
                    html += materialColRowModeBodyHtml(item, def, itemIdx, item.quotes.length);
                }
            }
            const priceColorClass = getPriceColorClass(item, quote.supplierId);
            const isSelected = isQuoteSelected(item.id, quote.supplierId);
            html += `<td class="qct-td qct-col-firma" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${escapeHtml(quote.supplierName)}</td>`;
            html += `<td class="qct-td qct-col-qty${qtyVsRequestClass(item, quote)}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${formatQtyForItem(item, quote.teklifMiktari)}</td>`;
            if (ENABLE_ALINACAK_MIKTAR_INPUT) {
                html += `<td class="qct-td qct-col-siparis" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${siparisInputHtml(item, quote)}</td>`;
            }
            html += `<td class="qct-td qct-td-price qct-col-unit-price ${priceColorClass}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${formatPrice(quote.unitPrice)} ${symbol}</td>`;
            html += `<td class="qct-td qct-td-total qct-col-total" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${formatPrice(lineTotalAdjusted(item, quote))} ${symbol}</td>`;
            html += `<td class="qct-td qct-col-termin${terminLateClass(item, quote)}" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">${escapeHtml(formatDateDisplay(quote.quoteTerminDate))}</td>`;
            html += `<td class="qct-td qct-td-select qct-col-select" data-context-zone="quote" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">
        ${selectButtonHtml(isSelected, item.id, quote.supplierId)}
      </td>`;
            html += "</tr>";
        });
        html += `<tr class="qct-tr qct-tr-sep"><td class="qct-td qct-td-sep" colspan="${colCount}"></td></tr>`;
    });
    return html;
}
/** `realcss.css` satır görünümü (`html`/`body` .qct-row-view). */
function syncRowViewLayoutClass() {
    const isRow = viewMode === "row" || viewMode === "card";
    if (document.body.classList.contains("qct-page")) {
        document.documentElement.classList.toggle("qct-row-view", isRow);
        document.body.classList.toggle("qct-row-view", isRow);
    }
    const host = document.getElementById("qctAppHost");
    if (host)
        host.classList.toggle("qct-row-view", isRow);
}
/** Geniş ekranda satır görünümü: `colgroup` ile sütun oranları (kopyalanan tablo bileşeniyle aynı oranlar). */
function getQctTableEl() {
    const root = getRoot();
    const fromRoot = root?.querySelector("table.qct-table");
    if (fromRoot)
        return fromRoot;
    return getQctScope().querySelector("table.qct-table");
}
function syncRowColgroup() {
    const table = getQctTableEl();
    if (!table)
        return;
    table.querySelector("colgroup.qct-row-cols")?.remove();
    if (viewMode !== "row")
        return;
    if (typeof window !== "undefined" && window.innerWidth <= MOBILE_MAX_WIDTH) {
        return;
    }
    const cg = document.createElement("colgroup");
    cg.className = "qct-row-cols";
    const rowColWidths = buildRowColgroupWidthPercents();
    cg.innerHTML = rowColWidths.map((w) => `<col style="width:${w}" />`).join("");
    const thead = table.querySelector("thead");
    if (thead) {
        table.insertBefore(cg, thead);
    }
    else {
        table.insertBefore(cg, table.firstChild);
    }
}
/** Kolon görünümü: piksel colgroup — sticky genişlikler ile hücreler birebir (width:100% şişmesin). */
function syncColumnColgroup() {
    const table = getQctTableEl();
    if (!table)
        return;
    table.querySelector("colgroup.qct-column-cols")?.remove();
    if (viewMode !== "column")
        return;
    if (typeof window !== "undefined" && window.innerWidth <= MOBILE_MAX_WIDTH) {
        return;
    }
    const cols = [];
    for (const def of MATERIAL_DETAIL_COLUMNS) {
        if (def.hideable && isMaterialColHidden(def.id))
            continue;
        cols.push(`<col style="width:${getMaterialColWidthPx(def)}px" />`);
    }
    const supplierCount = getSuppliers().length;
    for (let s = 0; s < supplierCount; s++) {
        for (const def of COLUMN_QUOTE_COL_RESIZE_DEFS) {
            cols.push(`<col style="width:${getQuoteColWidthPx("column", def)}px" />`);
        }
    }
    const cg = document.createElement("colgroup");
    cg.className = "qct-column-cols";
    cg.innerHTML = cols.join("");
    const thead = table.querySelector("thead");
    if (thead) {
        table.insertBefore(cg, thead);
    }
    else {
        table.insertBefore(cg, table.firstChild);
    }
}
/** Kart görünümü: sol şerit — kartın üstünden “son teklif” satırının altına kadar */
function syncCardOfferRibbons() {
    if (viewMode !== "card")
        return;
    const root = getRoot();
    const container = root?.querySelector("#qctMobileRowCards") ??
        qctGetElementById("qctMobileRowCards");
    if (!container || container.hidden)
        return;
    container.querySelectorAll(".qct-item-card").forEach((card) => {
        const ribbon = card.querySelector(".qct-item-card__ribbon");
        if (!ribbon)
            return;
        if (card.classList.contains("qct-item-card--collapsed")) {
            const headRow = card.querySelector(".qct-item-card__head-row");
            if (headRow) {
                const cardRect = card.getBoundingClientRect();
                const headRect = headRow.getBoundingClientRect();
                ribbon.style.height = `${Math.max(0, headRect.bottom - cardRect.top)}px`;
                return;
            }
        }
        const lastRow = card.querySelector(".qct-quote-row--last-offer");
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
let qctMobileCardsRibbonResizeObserver = null;
function syncCardCollapseAllToggleButtons() {
    const root = getRoot();
    if (!root)
        return;
    const container = root.querySelector("#qctMobileRowCards");
    const cards = container?.querySelectorAll(".qct-item-card");
    let allCollapsed = true;
    if (cards && cards.length > 0) {
        allCollapsed = true;
        cards.forEach((c) => {
            if (!c.classList.contains("qct-item-card--collapsed"))
                allCollapsed = false;
        });
    }
    else {
        allCollapsed = false;
    }
    const label = allCollapsed ? "Tümünü genişlet" : "Tümünü daralt";
    root
        .querySelectorAll(".qct-card-collapse-all-toggle")
        .forEach((btn) => {
        btn.textContent = label;
        btn.setAttribute("aria-label", label);
    });
}
function bindCardRibbonResizeObserver(mobileCards) {
    if (typeof ResizeObserver === "undefined") {
        return;
    }
    if (qctMobileCardsRibbonResizeObserver) {
        qctMobileCardsRibbonResizeObserver.disconnect();
        qctMobileCardsRibbonResizeObserver = null;
    }
    if (!mobileCards || viewMode !== "card")
        return;
    qctMobileCardsRibbonResizeObserver = new ResizeObserver(() => {
        syncCardOfferRibbons();
    });
    qctMobileCardsRibbonResizeObserver.observe(mobileCards);
}
// Tablo render
function renderTable() {
    const tbody = qctGetElementById("tableBody");
    if (!tbody)
        return;
    const rootEl = getRoot();
    const table = rootEl?.querySelector("table.qct-table") ??
        getQctTableEl();
    if (table) {
        table.setAttribute("data-table-view", viewMode);
    }
    if (rootEl) {
        rootEl.setAttribute("data-view-mode", viewMode);
        rootEl.setAttribute("data-mobile", typeof window !== "undefined" && window.innerWidth <= MOBILE_MAX_WIDTH
            ? "1"
            : "0");
        syncReadOnlyToolbar(rootEl);
    }
    syncRowViewLayoutClass();
    syncColumnStickyState();
    renderHeader();
    const symbol = getCurrencySymbol();
    const mobileCards = qctGetElementById("qctMobileRowCards");
    if (viewMode === "card") {
        tbody.innerHTML = "";
        if (mobileCards) {
            mobileCards.innerHTML = buildCardViewHtml(symbol);
            mobileCards.hidden = false;
            bindCardRibbonResizeObserver(mobileCards);
            syncCardCollapseAllToggleButtons();
        }
        else {
            bindCardRibbonResizeObserver(null);
            tbody.innerHTML = renderRowModeBody(symbol);
        }
    }
    else {
        bindCardRibbonResizeObserver(null);
        if (mobileCards) {
            mobileCards.innerHTML = "";
            mobileCards.hidden = true;
        }
        tbody.innerHTML =
            viewMode === "column"
                ? renderColumnModeBody(symbol)
                : renderRowModeBody(symbol);
    }
    resetCardFirmHoverState();
    ensureFirmColumnHoverOnTbody(tbody);
    resetFirmColumnHoverState();
    if (mobileCards && viewMode === "card") {
        ensureCardFirmHoverOnCards(mobileCards);
    }
    updateSelectedTotal();
    syncRowColgroup();
    syncColumnColgroup();
    syncMaterialColumnStickyLayout();
    setupDemoColumnResizeHandles();
    syncFilterBarUi();
    requestAnimationFrame(() => {
        requestAnimationFrame(() => {
            fitAllSiparisInputs(rootEl ?? getRoot() ?? undefined);
            syncCardOfferRibbons();
        });
    });
}
/** Kolon görünümünde aynı satırdaki aynı firmaya ait hücreleri hover ile hafif koyult */
let firmColumnHoverCurrent = null;
function resetFirmColumnHoverState() {
    firmColumnHoverCurrent = null;
}
function supplierCellsSelector(id) {
    const safe = typeof CSS !== "undefined" && typeof CSS.escape === "function"
        ? CSS.escape(id)
        : id;
    return `td[data-supplier-id="${safe}"]`;
}
function clearFirmColumnHover() {
    if (!firmColumnHoverCurrent)
        return;
    const { tr, id } = firmColumnHoverCurrent;
    firmColumnHoverCurrent = null;
    if (!tr.isConnected)
        return;
    tr.querySelectorAll(supplierCellsSelector(id)).forEach((el) => {
        el.classList.remove("qct-firm-hover");
    });
}
function applyFirmColumnHover(tr, id) {
    if (firmColumnHoverCurrent &&
        firmColumnHoverCurrent.tr === tr &&
        firmColumnHoverCurrent.id === id) {
        return;
    }
    clearFirmColumnHover();
    firmColumnHoverCurrent = { tr, id };
    tr.querySelectorAll(supplierCellsSelector(id)).forEach((el) => {
        el.classList.add("qct-firm-hover");
    });
}
/** Text düğümünde target olunca closest yok — kolon firma hover için gerekli */
function getPointerTargetElement(e) {
    const t = e.target;
    if (t instanceof Element)
        return t;
    if (t instanceof Text && t.parentElement)
        return t.parentElement;
    return null;
}
/**
 * tbody aynı DOM düğümü kalır (innerHTML sadece satırları değiştirir); dinleyiciler burada güvenilir.
 * renderTable her çağrıda ilk seferde bağlanır.
 */
function ensureFirmColumnHoverOnTbody(tbody) {
    if (tbody.dataset.qctFirmHoverBound === "1")
        return;
    tbody.dataset.qctFirmHoverBound = "1";
    const onMoveOver = (e) => {
        const table = tbody.closest("table");
        if (!table || table.getAttribute("data-table-view") !== "column") {
            clearFirmColumnHover();
            return;
        }
        const from = getPointerTargetElement(e);
        const td = from?.closest("td[data-supplier-id]") ?? null;
        if (!td || !tbody.contains(td)) {
            clearFirmColumnHover();
            return;
        }
        const tr = td.closest("tr");
        const id = td.getAttribute("data-supplier-id");
        if (!tr || !id)
            return;
        if (tr.classList.contains("qct-tr-total")) {
            clearFirmColumnHover();
            return;
        }
        applyFirmColumnHover(tr, id);
    };
    tbody.addEventListener("mouseover", onMoveOver);
    tbody.addEventListener("mouseleave", () => {
        clearFirmColumnHover();
    });
}
/** Kart görünümünde aynı malzeme kartı içinde aynı firmaya ait teklif satırlarını vurgula (kolon görünümüyle uyumlu kapsam) */
let cardFirmHoverCurrent = null;
function resetCardFirmHoverState() {
    cardFirmHoverCurrent = null;
}
function clearCardFirmHover(cardsEl) {
    cardFirmHoverCurrent = null;
    cardsEl.querySelectorAll(".qct-quote-row.qct-firm-hover").forEach((el) => {
        el.classList.remove("qct-firm-hover");
    });
}
function applyCardFirmHover(cardsEl, itemCard, id) {
    if (cardFirmHoverCurrent &&
        cardFirmHoverCurrent.itemCard === itemCard &&
        cardFirmHoverCurrent.id === id) {
        return;
    }
    clearCardFirmHover(cardsEl);
    cardFirmHoverCurrent = { itemCard, id };
    const safe = typeof CSS !== "undefined" && typeof CSS.escape === "function"
        ? CSS.escape(id)
        : id;
    itemCard
        .querySelectorAll(`.qct-quote-row[data-supplier-id="${safe}"]`)
        .forEach((el) => {
        el.classList.add("qct-firm-hover");
    });
}
function ensureCardFirmHoverOnCards(cardsEl) {
    if (cardsEl.dataset.qctCardFirmHoverBound === "1")
        return;
    cardsEl.dataset.qctCardFirmHoverBound = "1";
    const onMoveOver = (e) => {
        const table = getQctScope().querySelector(".qct-table");
        if (!table || table.getAttribute("data-table-view") !== "card") {
            clearCardFirmHover(cardsEl);
            return;
        }
        const from = getPointerTargetElement(e);
        const row = from?.closest(".qct-quote-row[data-supplier-id]") ?? null;
        if (!row || !cardsEl.contains(row)) {
            clearCardFirmHover(cardsEl);
            return;
        }
        const raw = row.getAttribute("data-supplier-id");
        if (raw == null || String(raw).trim() === "") {
            clearCardFirmHover(cardsEl);
            return;
        }
        const itemCard = row.closest(".qct-item-card");
        if (!itemCard || !cardsEl.contains(itemCard)) {
            clearCardFirmHover(cardsEl);
            return;
        }
        applyCardFirmHover(cardsEl, itemCard, String(raw).trim());
    };
    cardsEl.addEventListener("mouseover", onMoveOver);
    cardsEl.addEventListener("mouseleave", () => {
        clearCardFirmHover(cardsEl);
    });
}
// Seçilenler toplamını hesapla ve göster
function updateSelectedTotal() {
    const selectedTotalElement = qctGetElementById("selectedTotal");
    if (!selectedTotalElement)
        return;
    const symbol = getCurrencySymbol();
    let total = 0;
    for (const item of items) {
        for (const quote of item.quotes) {
            if (isQuoteSelected(item.id, quote.supplierId)) {
                total += lineTotalAdjusted(item, quote);
            }
        }
    }
    if (total > 0) {
        const num = formatPrice(total);
        selectedTotalElement.innerHTML = `<span class="qct-money" dir="ltr"><span class="qct-money__num">${escapeHtml(num)}</span><span class="qct-money__sym">${escapeHtml(symbol)}</span></span>`;
    }
    else {
        selectedTotalElement.textContent = "-";
    }
    const root = getRoot();
    if (root) {
        for (const s of getSuppliers()) {
            const sum = selectedTotalForSupplier(s.id);
            const cellText = sum > 0 ? `${formatPrice(sum)} ${symbol}` : "—";
            root
                .querySelectorAll(`.qct-td-total-selected[data-supplier-id="${s.id}"]`)
                .forEach((el) => {
                el.textContent = cellText;
            });
        }
    }
}
/** Demo kimlik. Gerçek kurum veya kişi adı yok. */
const DEMO_EXPORT_IDENTITY = {
    usrFirmaAdi: "Örnek Kurum A.Ş.",
    genelMudurAdi: "Ayşe Demir",
    alimGorevlisiAdSoyad: "Mehmet Kaya",
    alimGorevlisiUnvan: "Satın Alma Görevlisi",
};
/** TRY dışı seçimde PDF/Word/Excel için kur bilgisi (ekrandaki döviz satırı ile uyumlu). */
function buildCurrencyExchangeRateNote() {
    if (currentCurrency === "TRY")
        return undefined;
    const p = buildExchangeRatesParts();
    if (!p)
        return undefined;
    const d = p.dateStr.trim();
    if (d) {
        return `Döviz kuru satış: ${p.ratesSegment} (${d} tarihli).`;
    }
    return `Döviz kuru satış: ${p.ratesSegment}.`;
}
function buildExportPayload() {
    /** Teklif tutarları TRY bazlı; ekranda `convertPrice` ile seçilen PB’ye çevriliyor — çıktılar aynı değerleri kullanmalı. */
    const cv = (n) => convertPrice(n);
    const suppliers = getSuppliers();
    const totals = [];
    for (const s of suppliers) {
        const total = items.reduce((sum, item) => {
            const quote = item.quotes.find((q) => q.supplierId === s.id);
            return sum + (quote?.total || 0);
        }, 0);
        totals.push(cv(total));
    }
    let selectedTotalRaw = 0;
    for (const item of items) {
        for (const quote of item.quotes) {
            if (isQuoteSelected(item.id, quote.supplierId)) {
                selectedTotalRaw += lineTotalAdjusted(item, quote);
            }
        }
    }
    const selectedTotal = cv(selectedTotalRaw);
    return {
        currency: currentCurrency,
        currencySymbol: getCurrencySymbol(),
        currencyExchangeRateNote: buildCurrencyExchangeRateNote(),
        teklifGrupNo: getTeklifGrupNoForExport(),
        degerlendirmeBelgeNo: getDegerlendirmeBelgeNoForExport(),
        kikMaddesi: getKikMaddesiForExport(),
        documentDate: getDocumentDateIsoForExport(),
        items: items.map((item) => {
            const unitPricesConv = item.quotes.map((q) => cv(q.unitPrice));
            const minUnitPrice = unitPricesConv.length
                ? Math.min(...unitPricesConv)
                : 0;
            const maxUnitPrice = unitPricesConv.length
                ? Math.max(...unitPricesConv)
                : 0;
            const selIds = getSelectedSupplierIds(item.id);
            const primarySid = selIds[0];
            return {
                material: item.material,
                code: item.code,
                quantity: item.quantity,
                unit: item.unit,
                itemId: item.id,
                selectedSupplierId: primarySid !== undefined ? primarySid : null,
                ...(ENABLE_MULTI_SUPPLIER_SELECTION &&
                    ENABLE_ALINACAK_MIKTAR_INPUT &&
                    selIds.length > 1
                    ? {
                        supplierAllocations: selIds.map((sid) => {
                            const q = item.quotes.find((x) => x.supplierId === sid);
                            return {
                                supplierId: sid,
                                alinacakMiktar: getEffectiveSiparisQty(item, q),
                            };
                        }),
                    }
                    : {}),
                requestTerminDate: item.requestTerminDate,
                vatRate: item.vatRate != null && item.vatRate !== ""
                    ? formatKdvDisplay(item.vatRate)
                    : undefined,
                requestNumbers: item.requestNumbers ?? defaultRequestNumbersForItem(item),
                requestNumbersList: item.requestNumbersList,
                justification: item.justification,
                ...(item.technicalDesc != null &&
                    String(item.technicalDesc).trim() !== ""
                    ? { technicalDesc: String(item.technicalDesc).trim() }
                    : {}),
                ...(item.estimatedPrice != null &&
                    !Number.isNaN(Number(item.estimatedPrice))
                    ? { estimatedPrice: Number(item.estimatedPrice) }
                    : {}),
                itemType: item.itemType,
                mainGroup: item.mainGroup,
                subGroup: item.subGroup,
                brand: item.brand,
                model: item.model,
                kikArticle: item.kikArticle,
                quotes: item.quotes.map((quote) => {
                    const isk = parseOptionalIskontoOrani(quote.iskontoOrani);
                    const unitConv = cv(quote.unitPrice);
                    return {
                        supplierId: quote.supplierId,
                        supplierName: quote.supplierName,
                        teklifMiktari: quote.teklifMiktari,
                        unitPrice: unitConv,
                        total: cv(quote.total),
                        isMin: unitConv === minUnitPrice,
                        isMax: unitConv === maxUnitPrice,
                        cariKodu: quote.cariKodu ?? defaultCariKoduForSupplier(quote.supplierId),
                        teklifTalepNo: quote.teklifTalepNo ??
                            defaultTeklifTalepNo(item.id, quote.supplierId),
                        ...(ENABLE_ALINACAK_MIKTAR_INPUT &&
                            isQuoteSelected(item.id, quote.supplierId)
                            ? { alinacakMiktar: getEffectiveSiparisQty(item, quote) }
                            : {}),
                        lineTotalAdjusted: cv(lineTotalAdjustedForExport(item, quote)),
                        quoteTerminDate: quote.quoteTerminDate,
                        ...(isk !== undefined ? { iskontoOrani: isk } : {}),
                    };
                }),
            };
        }),
        totals,
        minTotal: totals.length ? Math.min(...totals) : 0,
        maxTotal: totals.length ? Math.max(...totals) : 0,
        selectedTotal,
        selectedItems: getSelectedItemsFirstIdMap(),
        capAlinacakSumAtTalep: CAP_ALINACAK_SUM_AT_TALEP,
        usrFirmaAdi: DEMO_EXPORT_IDENTITY.usrFirmaAdi,
        genelMudurAdi: DEMO_EXPORT_IDENTITY.genelMudurAdi,
        alimGorevlisiAdSoyad: DEMO_EXPORT_IDENTITY.alimGorevlisiAdSoyad,
        alimGorevlisiUnvan: DEMO_EXPORT_IDENTITY.alimGorevlisiUnvan,
    };
}
/** İndirme ve yazdırma ile aynı sunucu PDF’i (buildExportPayload). */
async function fetchMukayesePdfBlob() {
    const exportData = buildExportPayload();
    const response = await fetch(getExportPdfUrl(), {
        method: "POST",
        headers: {
            "Content-Type": "application/json",
        },
        body: JSON.stringify(exportData),
    }).catch((error) => {
        throw new Error(`API bağlantı hatası: ${error.message}. API'nin çalıştığından emin olun (http://localhost:5000)`);
    });
    if (!response.ok) {
        const errorText = await response.text();
        throw new Error(`PDF oluşturma hatası (${response.status}): ${extractMessageFromExportErrorBodyText(errorText)}`);
    }
    return response.blob();
}
/** PDF blob’u yazdırma iletişim kutusunda açar (indirilen PDF ile aynı içerik). */
function printPdfBlob(blob) {
    const blobUrl = URL.createObjectURL(blob);
    const iframe = document.createElement("iframe");
    iframe.setAttribute("style", "position:fixed;right:0;bottom:0;width:0;height:0;border:0;visibility:hidden;pointer-events:none");
    iframe.src = blobUrl;
    document.body.appendChild(iframe);
    let printed = false;
    const trigger = () => {
        if (printed)
            return;
        const cw = iframe.contentWindow;
        if (!cw)
            return;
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
        if (!printed)
            trigger();
    }, 1800);
}
async function exportToFormat(format) {
    if (!confirmProceedWithSelectionGaps())
        return;
    const label = format === "pdf" ? "PDF" : format === "docx" ? "Word" : "Excel";
    try {
        if (format === "pdf") {
            const blob = await fetchMukayesePdfBlob();
            const objectUrl = window.URL.createObjectURL(blob);
            const a = document.createElement("a");
            a.href = objectUrl;
            a.download = `${buildExportDownloadBasename()}.pdf`;
            document.body.appendChild(a);
            a.click();
            document.body.removeChild(a);
            window.URL.revokeObjectURL(objectUrl);
            return;
        }
        const exportData = buildExportPayload();
        const url = format === "docx" ? getExportWordUrl() : getExportExcelUrl();
        const ext = format === "docx" ? "docx" : "xlsx";
        const response = await fetch(url, {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
            },
            body: JSON.stringify(exportData),
        }).catch((error) => {
            throw new Error(`API bağlantı hatası: ${error.message}. API'nin çalıştığından emin olun (http://localhost:5000)`);
        });
        if (!response.ok) {
            const errorText = await response.text();
            throw new Error(`${label} oluşturma hatası (${response.status}): ${extractMessageFromExportErrorBodyText(errorText)}`);
        }
        const blob = await response.blob();
        const objectUrl = window.URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = objectUrl;
        a.download = `${buildExportDownloadBasename()}.${ext}`;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        window.URL.revokeObjectURL(objectUrl);
    }
    catch (error) {
        console.error(`${label} export hatası:`, error);
        const errorMessage = error instanceof Error ? error.message : "Bilinmeyen hata";
        alert(`${label} dosyası oluşturulurken bir hata oluştu: ` + errorMessage);
    }
}
async function exportToExcel() {
    await exportToFormat("xlsx");
}
async function printMukayesePage() {
    try {
        if (!confirmProceedWithSelectionGaps())
            return;
        const blob = await fetchMukayesePdfBlob();
        printPdfBlob(blob);
    }
    catch (error) {
        console.error("Yazdırma (PDF) hatası:", error);
        const errorMessage = error instanceof Error ? error.message : "Bilinmeyen hata";
        alert("PDF oluşturulamadığı için yazdırılamıyor: " + errorMessage);
    }
}
function startOrderProcess() {
    if (isReadOnly())
        return;
    const completeness = validateSelectionCompleteness();
    if (!completeness.isComplete) {
        alert(`Lütfen teklifi olan tüm malzemeler için bir tedarikçi seçiniz. Seçim eksik kalem: ${completeness.missingItemIds.length}.`);
        return;
    }
    const selectedCount = completeness.summary.itemsWithValidSelection;
    alert(`Seçilen ${selectedCount} kalem için sipariş süreçleri başlatılıyor...`);
}
/** Before save simülasyonu: eksik seçim + satın alma yöntemine göre en uygun seçim */
function runSelectionCompletenessSimulation() {
    const r = validateSelectionCompleteness();
    const opt = validateOptimalSelection();
    console.log("[qct] validateSelectionCompleteness()", r);
    console.log("[qct] validateOptimalSelection()", opt);
    const parts = [];
    if (!r.isComplete) {
        const codes = r.missingItems.map((m) => m.code).join(", ");
        parts.push(`Eksik seçim (${r.missingItemIds.length} kalem). Kodlar: ${codes}`);
    }
    if (!opt.isOptimal) {
        const preview = opt.issues.slice(0, 8).join("\n");
        const more = opt.issues.length > 8 ? `\n… (+${opt.issues.length - 8} kalem)` : "";
        parts.push(`${opt.mode === "GENEL" ? "Genel" : "Kısmi"} satın almada en uygun seçim değil:\n${preview}${more}`);
    }
    if (parts.length === 0) {
        alert(`Kaydetme öncesi: tamam. Teklifli ${r.summary.itemsWithQuotes} kalemde en uygun seçim yapılmış.`);
        return;
    }
    alert(`Kaydetme öncesi uyarı:\n\n${parts.join("\n\n")}`);
}
let contextMenuTarget = null;
/** Kolon göster/gizle menüsü açıkken tablo yenilemesinden gelen scroll/click kapanmayı engeller */
let contextMenuSuppressCloseUntil = 0;
function hideContextMenu() {
    if (Date.now() < contextMenuSuppressCloseUntil)
        return;
    const menu = qctGetElementById("qctContextMenu");
    if (menu)
        menu.classList.add("qct-hidden");
    contextMenuTarget = null;
}
/** İndirme Seçenekleri (details) — dışarı tıklanınca kapanır */
function closeDownloadMenuOnOutsideClick(ev) {
    const t = ev.target;
    if (t instanceof Element && t.closest(".qct-download-menu")) {
        return;
    }
    getQctScope()
        .querySelectorAll("details.qct-download-menu[open]")
        .forEach((d) => {
        d.removeAttribute("open");
    });
}
function showContextMenu(clientX, clientY) {
    const menu = qctGetElementById("qctContextMenu");
    if (!menu || !contextMenuTarget)
        return;
    menu.innerHTML = buildContextMenuHtml(contextMenuTarget);
    menu.classList.remove("qct-hidden");
    menu.style.left = `${clientX}px`;
    menu.style.top = `${clientY}px`;
}
function attachRootListeners(root) {
    root.addEventListener("click", (ev) => {
        const t = ev.target;
        const btn = t.closest("[data-action]");
        if (btn) {
            const action = btn.getAttribute("data-action");
            if (action === "change-currency") {
                const cur = btn.getAttribute("data-currency");
                if (cur)
                    changeCurrency(cur);
                return;
            }
            if (action === "set-view-mode") {
                const mode = btn.getAttribute("data-view-mode");
                if (mode === "column" || mode === "row" || mode === "card") {
                    setViewMode(mode);
                }
                return;
            }
            if (action === "export-excel") {
                void exportToFormat("xlsx");
                return;
            }
            if (action === "export-format") {
                const fmt = btn.getAttribute("data-format");
                if (fmt === "xlsx" || fmt === "pdf" || fmt === "docx") {
                    const details = btn.closest("details.qct-download-menu");
                    if (details)
                        details.removeAttribute("open");
                    void exportToFormat(fmt);
                }
                return;
            }
            if (action === "print-page") {
                void printMukayesePage();
                return;
            }
            if (action === "check-selection-completeness") {
                runSelectionCompletenessSimulation();
                return;
            }
            if (action === "clear-item-filter") {
                clearItemFilter();
                return;
            }
            if (action === "start-order") {
                if (isReadOnly())
                    return;
                startOrderProcess();
                return;
            }
            if (action === "select-item") {
                if (isReadOnly())
                    return;
                const itemId = Number(btn.getAttribute("data-item-id"));
                const supplierId = Number(btn.getAttribute("data-supplier-id"));
                if (!Number.isNaN(itemId) && !Number.isNaN(supplierId)) {
                    selectItem(itemId, supplierId);
                }
                return;
            }
            if (action === "toggle-item-card-collapse") {
                const card = btn.closest(".qct-item-card");
                if (!card)
                    return;
                const collapsed = card.classList.toggle("qct-item-card--collapsed");
                btn.setAttribute("aria-expanded", collapsed ? "false" : "true");
                syncCardCollapseAllToggleButtons();
                requestAnimationFrame(() => {
                    syncCardOfferRibbons();
                });
                return;
            }
            if (action === "toggle-all-item-cards") {
                const root = getRoot();
                const container = root?.querySelector("#qctMobileRowCards");
                if (!container)
                    return;
                const cardEls = container.querySelectorAll(".qct-item-card");
                if (!cardEls.length)
                    return;
                const allCollapsed = Array.from(cardEls).every((c) => c.classList.contains("qct-item-card--collapsed"));
                const nextCollapsed = !allCollapsed;
                cardEls.forEach((card) => {
                    card.classList.toggle("qct-item-card--collapsed", nextCollapsed);
                    const t = card.querySelector('[data-action="toggle-item-card-collapse"]');
                    if (t)
                        t.setAttribute("aria-expanded", nextCollapsed ? "false" : "true");
                });
                syncCardCollapseAllToggleButtons();
                requestAnimationFrame(() => {
                    syncCardOfferRibbons();
                });
                return;
            }
            /* Bağlam menüsü (teklif/malzeme): open-teklif-* tıklaması menü içinde; teklif hücresi sol tık yok — sağ tık contextmenu */
            return;
        }
    });
    root.addEventListener("contextmenu", (ev) => {
        const t = ev.target instanceof Element
            ? ev.target
            : ev.target?.parentElement;
        if (!t) {
            hideContextMenu();
            return;
        }
        const stickyTh = t.closest("thead .qct-th-sticky-group, thead .qct-sticky-col");
        const materialColTh = t.closest("thead [data-material-col]");
        const desktop = typeof window !== "undefined" && window.innerWidth > MOBILE_MAX_WIDTH;
        if (materialColTh &&
            root.contains(materialColTh) &&
            (viewMode === "column" || viewMode === "row") &&
            desktop) {
            const colId = materialColTh.getAttribute("data-material-col");
            const def = colId
                ? MATERIAL_DETAIL_COLUMNS.find((c) => c.id === colId)
                : undefined;
            if (def && colId) {
                ev.preventDefault();
                contextMenuTarget = { zone: "materialCol", colId };
                showContextMenu(ev.clientX, ev.clientY);
                return;
            }
        }
        if (stickyTh &&
            root.contains(stickyTh) &&
            viewMode === "column" &&
            desktop &&
            !materialColTh) {
            ev.preventDefault();
            contextMenuTarget = { zone: "sticky" };
            showContextMenu(ev.clientX, ev.clientY);
            return;
        }
        const table = root.querySelector("table");
        const mobileCards = root.querySelector("#qctMobileRowCards");
        const quoteHit = t.closest('[data-context-zone="quote"]') ||
            t.closest("[data-supplier-id]");
        const quoteInScope = quoteHit &&
            (table?.contains(quoteHit) || mobileCards?.contains(quoteHit));
        if (quoteInScope) {
            const supplierIdRaw = quoteHit.getAttribute("data-supplier-id");
            if (supplierIdRaw == null || String(supplierIdRaw).trim() === "") {
                hideContextMenu();
                return;
            }
            const supplierId = Number(String(supplierIdRaw).trim());
            if (Number.isNaN(supplierId)) {
                hideContextMenu();
                return;
            }
            const itemIdAttr = quoteHit.getAttribute("data-item-id");
            let itemId = null;
            if (itemIdAttr != null && String(itemIdAttr).trim() !== "") {
                const n = Number(String(itemIdAttr).trim());
                if (!Number.isNaN(n))
                    itemId = n;
            }
            ev.preventDefault();
            contextMenuTarget = { zone: "quote", itemId, supplierId };
            showContextMenu(ev.clientX, ev.clientY);
            return;
        }
        const itemHit = t.closest('[data-context-zone="item"]');
        const itemInScope = itemHit && (table?.contains(itemHit) || mobileCards?.contains(itemHit));
        if (itemInScope) {
            const itemIdRaw = itemHit.getAttribute("data-item-id");
            if (itemIdRaw == null || String(itemIdRaw).trim() === "") {
                hideContextMenu();
                return;
            }
            const itemId = Number(String(itemIdRaw).trim());
            if (Number.isNaN(itemId)) {
                hideContextMenu();
                return;
            }
            ev.preventDefault();
            contextMenuTarget = { zone: "item", itemId };
            showContextMenu(ev.clientX, ev.clientY);
            return;
        }
        hideContextMenu();
    });
    if (ENABLE_ALINACAK_MIKTAR_INPUT) {
        root.addEventListener("input", (ev) => {
            const el = ev.target;
            if (el.getAttribute("data-action") === "siparis-qty") {
                onSiparisInput(el);
            }
        });
        root.addEventListener("keydown", onSiparisKeydown);
        root.addEventListener("beforeinput", onSiparisBeforeInput);
        root.addEventListener("focusout", (ev) => {
            const el = ev.target;
            if (el.getAttribute("data-action") === "siparis-qty") {
                onSiparisBlur(el);
            }
        });
    }
    document.addEventListener("click", (ev) => {
        const t = ev.target;
        if (t instanceof Element && t.closest("#qctContextMenu"))
            return;
        hideContextMenu();
    });
    document.addEventListener("click", closeDownloadMenuOnOutsideClick);
    document.addEventListener("scroll", (ev) => {
        if (Date.now() < contextMenuSuppressCloseUntil)
            return;
        const menu = qctGetElementById("qctContextMenu");
        if (menu && !menu.classList.contains("qct-hidden")) {
            const t = ev.target;
            if (t instanceof Element &&
                t.closest(".qct-table-container, .qct-table-scroll, .qct-wrapper")) {
                return;
            }
        }
        hideContextMenu();
    }, true);
}
function attachContextMenuActions() {
    const menu = qctGetElementById("qctContextMenu");
    if (!menu)
        return;
    menu.addEventListener("change", (e) => {
        const input = e.target?.closest("[data-action='set-material-col-visible']");
        if (!input || !menu.contains(input))
            return;
        e.stopPropagation();
        const colId = input.getAttribute("data-material-col");
        if (colId)
            setMaterialColVisibility(colId, input.checked);
    });
    menu.addEventListener("click", (e) => {
        if (e.target.closest(".qct-context-menu-check")) {
            e.stopPropagation();
            return;
        }
        const el = e.target.closest("[data-action]");
        if (!el || !menu.contains(el))
            return;
        e.stopPropagation();
        const action = el.getAttribute("data-action");
        if (action === "set-material-col-visible")
            return;
        const t = contextMenuTarget;
        if (action === "toggle-column-sticky") {
            hideContextMenu();
            toggleColumnSticky();
            return;
        }
        if (action === "hide-material-col") {
            hideContextMenu();
            const colId = el.getAttribute("data-material-col");
            if (colId)
                setMaterialColVisibility(colId, false);
            return;
        }
        hideContextMenu();
        if (!t || t.zone === "sticky" || t.zone === "materialCol")
            return;
        if (action === "open-malzeme-card") {
            if (t.zone !== "item")
                return;
            const item = items.find((i) => i.id === t.itemId);
            console.log("[qct] Malzeme kartı", { item });
            return;
        }
        if (action === "open-talep-form") {
            if (t.zone !== "item")
                return;
            const item = items.find((i) => i.id === t.itemId);
            const hook = window.qctOnOpenTalepForm;
            if (item && hook) {
                void hook(item);
            }
            else {
                console.log("[qct] Talep formu", { item });
            }
            return;
        }
        if (action === "open-teklif-form") {
            if (t.zone !== "quote")
                return;
            let item = t.itemId != null ? items.find((i) => i.id === t.itemId) : undefined;
            let quote = item ? findQuoteBySupplierId(item, t.supplierId) : undefined;
            if (!quote) {
                for (const it of items) {
                    const q = findQuoteBySupplierId(it, t.supplierId);
                    if (q) {
                        quote = q;
                        if (!item)
                            item = it;
                        break;
                    }
                }
            }
            const firma = quote
                ? {
                    supplierId: quote.supplierId,
                    supplierName: quote.supplierName,
                }
                : null;
            console.log("[qct] Teklif formu", {
                kalem: item,
                firma,
                quote,
            });
            return;
        }
        if (action === "open-cari-card") {
            if (t.zone !== "quote")
                return;
            let item = t.itemId != null ? items.find((i) => i.id === t.itemId) : undefined;
            let quote = item ? findQuoteBySupplierId(item, t.supplierId) : undefined;
            if (!quote) {
                for (const it of items) {
                    const q = findQuoteBySupplierId(it, t.supplierId);
                    if (q) {
                        quote = q;
                        if (!item)
                            item = it;
                        break;
                    }
                }
            }
            const hook = window.qctOnOpenCariCard;
            const firma = quote
                ? {
                    supplierId: quote.supplierId,
                    supplierName: quote.supplierName,
                }
                : null;
            if (hook) {
                void hook({
                    item: item ?? null,
                    supplierId: t.supplierId,
                    ...(quote ? { quote } : {}),
                });
            }
            else {
                console.log("[qct] Cari kartı", {
                    kalem: item,
                    firma,
                    quote,
                });
            }
        }
    });
}
const qctWindow = window;
qctWindow.exportToExcel = exportToExcel;
qctWindow.exportToFormat = exportToFormat;
qctWindow.printMukayesePage = printMukayesePage;
qctWindow.getSatinAlmaYontemi = getSatinAlmaYontemi;
qctWindow.setSatinAlmaYontemi = setSatinAlmaYontemi;
qctWindow.validateOptimalSelection = validateOptimalSelection;
qctWindow.applyOptimalSelectionBySatinAlmaYontemi =
    applyOptimalSelectionBySatinAlmaYontemi;
qctWindow.qctValidateSelectionCompleteness = validateSelectionCompleteness;
qctWindow.qctEvaluateMukayeseSelectionCompleteness =
    evaluateMukayeseSelectionCompleteness;
qctWindow.setCurrencies = setCurrencies;
document.addEventListener("DOMContentLoaded", () => {
    const appHost = document.getElementById("qctAppHost");
    if (siparisFormDevModeFromLocation()) {
        document.title = "Sipariş PDF (dev)";
        if (appHost)
            mountSiparisFormDev(appHost);
        return;
    }
    mountQctAppIntoShadow();
    loadDemoColWidthOverrides();
    columnStickyEnabled = readColumnStickyPreference();
    hiddenMaterialCols = readHiddenMaterialCols();
    if (typeof window !== "undefined") {
        lastBreakpointWasMobile = window.innerWidth <= MOBILE_MAX_WIDTH;
        if (lastBreakpointWasMobile) {
            viewMode = "card";
        }
    }
    const root = getRoot();
    if (root) {
        attachRootListeners(root);
        attachContextMenuActions();
    }
    attachFilterBarListeners();
    syncFilterBarUi();
    initTeklifGrupNoInput();
    initSessionMetaInputs();
    initSatinAlmaYontemiControl();
    syncHeaderDetailsOpen();
    syncCurrencyDetailsOpen();
    renderCurrencySelectors();
    syncCurrencyButtonActive();
    updateCurrencySummaryLabel();
    applyOptimalSelectionBySatinAlmaYontemi();
    renderTable();
    updateSelectedTotal();
    let cardRibbonScrollRaf = 0;
    window.addEventListener("scroll", () => {
        if (viewMode !== "card")
            return;
        if (cardRibbonScrollRaf)
            return;
        cardRibbonScrollRaf = requestAnimationFrame(() => {
            cardRibbonScrollRaf = 0;
            syncCardOfferRibbons();
        });
    }, { passive: true, capture: true });
    /** Ardışık resize olaylarını tek animasyon karesinde birleştirir */
    let resizeRaf = 0;
    window.addEventListener("resize", () => {
        if (typeof window === "undefined")
            return;
        if (resizeRaf)
            cancelAnimationFrame(resizeRaf);
        resizeRaf = requestAnimationFrame(() => {
            resizeRaf = 0;
            const mobile = window.innerWidth <= MOBILE_MAX_WIDTH;
            if (mobile && !lastBreakpointWasMobile) {
                setViewMode("card");
            }
            else if (!mobile && lastBreakpointWasMobile) {
                setViewMode("column");
            }
            lastBreakpointWasMobile = mobile;
            const r = getRoot();
            if (r) {
                r.setAttribute("data-mobile", mobile ? "1" : "0");
            }
            syncColumnStickyState();
            syncRowColgroup();
            syncColumnColgroup();
            syncMaterialColumnStickyLayout();
            syncHeaderDetailsOpen();
            syncCurrencyDetailsOpen();
            updateCurrencyRateDisplay();
            requestAnimationFrame(() => {
                fitAllSiparisInputs(r ?? getRoot() ?? undefined);
                syncCardOfferRibbons();
            });
        });
    }, { passive: true });
});
