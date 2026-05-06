import { siparisFormDevModeFromLocation, mountSiparisFormDev } from "./siparisFormDev.js";
const DEFAULT_FX_RATE_DATE = "2026-04-14";
const DEFAULT_TRY_PER_USD = 44.7278;
const DEFAULT_TRY_PER_EUR = 52.7229;
const DEFAULT_TRY_PER_GBP = 60.6833;
const DEFAULT_CURRENCIES = {
    TRY: { symbol: "₺", rate: 1 },
    USD: { symbol: "$", rate: 1 / DEFAULT_TRY_PER_USD, rateDate: DEFAULT_FX_RATE_DATE },
    EUR: { symbol: "€", rate: 1 / DEFAULT_TRY_PER_EUR, rateDate: DEFAULT_FX_RATE_DATE },
    GBP: { symbol: "£", rate: 1 / DEFAULT_TRY_PER_GBP, rateDate: DEFAULT_FX_RATE_DATE },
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
const LEFT_COL_COUNT = 7;
const SUPPLIER_SUBCOL_COUNT = ENABLE_ALINACAK_MIKTAR_INPUT ? 6 : 5;
/** Satır görünümü: sol blok + firma + teklif sütunları (Alınacak açıksa +1) */
const ROW_VIEW_QUOTE_COL_COUNT = ENABLE_ALINACAK_MIKTAR_INPUT ? 7 : 6;
/** Tablet / telefon — bu genişlik ve altında satır görünümü (otomatik) */
const MOBILE_MAX_WIDTH = 1024;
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
function initTeklifGrupNoInput() {
    const el = qctGetElementById("qctTeklifGrupNoInput");
    if (!el)
        return;
    syncTeklifGrupNoInputFromRoot();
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
/** Satır görünümü colgroup genişlikleri — her resize’ta yeniden tahsis edilmez */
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
];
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
    const d = iso
        ? new Date(iso + "T12:00:00")
        : new Date();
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
        brand: "—",
        model: "i7 / 16GB / 512GB",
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
                supplierId: 3,
                supplierName: "Lumiona Bilişim Sistemleri A.Ş.",
                teklifMiktari: "1,00",
                unitPrice: 29000.25,
                total: 29000.25,
                quoteTerminDate: "2026-04-22",
                iskontoOrani: 4,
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
        brand: "—",
        model: "Yıllık kullanıcı",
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
            {
                supplierId: 4,
                supplierName: "Vektora Bilişim A.Ş.",
                teklifMiktari: "5,00",
                unitPrice: 2350.0,
                total: 11750.0,
                quoteTerminDate: "2026-05-06",
                iskontoOrani: 5,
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
                supplierId: 1,
                supplierName: "Alpheron Teknoloji Ltd. Şti.",
                teklifMiktari: "1,00",
                unitPrice: 20000.5,
                total: 20000.5,
                quoteTerminDate: "2026-04-30",
                iskontoOrani: 2,
            },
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
                supplierId: 3,
                supplierName: "Lumiona Bilişim Sistemleri A.Ş.",
                teklifMiktari: "1,00",
                unitPrice: 18500.75,
                total: 18500.75,
                quoteTerminDate: "2026-05-12",
                iskontoOrani: 4,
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
        brand: "AISI 304",
        model: "Lazer kesim",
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
                supplierId: 2,
                supplierName: "Metras Yazılım A.Ş.",
                teklifMiktari: "12,50",
                unitPrice: 192.25,
                total: 2403.125,
                quoteTerminDate: "2026-06-05",
                iskontoOrani: 3,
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
            {
                supplierId: 4,
                supplierName: "Vektora Bilişim A.Ş.",
                teklifMiktari: "10,00",
                unitPrice: 205.75,
                total: 2057.5,
                quoteTerminDate: "2026-06-08",
                iskontoOrani: 5,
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
        brand: "—",
        model: "Mesh sırt",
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
                supplierId: 3,
                supplierName: "Lumiona Bilişim Sistemleri A.Ş.",
                teklifMiktari: "8,00",
                unitPrice: 4399.25,
                total: 35194.0,
                quoteTerminDate: "2026-05-22",
                iskontoOrani: 4,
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
        brand: "—",
        model: '27" QHD',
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
            {
                supplierId: 4,
                supplierName: "Vektora Bilişim A.Ş.",
                teklifMiktari: "6,00",
                unitPrice: 8888.0,
                total: 53328.0,
                quoteTerminDate: "2026-05-13",
                iskontoOrani: 5,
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
        brand: "—",
        model: "Cat6 UTP 305 m",
        kikArticle: "22/c",
        quotes: [
            {
                supplierId: 1,
                supplierName: "Alpheron Teknoloji Ltd. Şti.",
                teklifMiktari: "4,00",
                unitPrice: 3850.0,
                total: 15400.0,
                quoteTerminDate: "2026-05-23",
                iskontoOrani: 2,
            },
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
        brand: "—",
        model: "HC siyah",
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
                supplierId: 2,
                supplierName: "Metras Yazılım A.Ş.",
                teklifMiktari: "15,00",
                unitPrice: 1155.25,
                total: 17328.75,
                quoteTerminDate: "2026-05-07",
                iskontoOrani: 3,
            },
            {
                supplierId: 3,
                supplierName: "Lumiona Bilişim Sistemleri A.Ş.",
                teklifMiktari: "12,00",
                unitPrice: 1225.0,
                total: 14700.0,
                quoteTerminDate: "2026-05-09",
                iskontoOrani: 4,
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
        brand: "—",
        model: "Sıcak koridor",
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
                supplierId: 2,
                supplierName: "Metras Yazılım A.Ş.",
                teklifMiktari: "2,00",
                unitPrice: 27250.5,
                total: 54501.0,
                quoteTerminDate: "2026-05-30",
                iskontoOrani: 3,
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
const items = purchasingItemsRaw.map(normalizePurchasingItem);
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
function formatDateDisplay(iso) {
    if (!iso)
        return "-";
    const d = new Date(iso + "T12:00:00");
    if (Number.isNaN(d.getTime()))
        return iso;
    return d.toLocaleDateString("tr-TR");
}
function formatKdvDisplay(v) {
    if (v === undefined || v === null || v === "")
        return "-";
    if (typeof v === "number")
        return `%${v}`;
    return String(v);
}
/** PDF/Word `DisplayMetaField` ile aynı: boş veya yalnızca boşluk → "—" */
function displayMetaField(value) {
    const s = value == null ? "" : String(value).trim();
    return s === "" ? "—" : s;
}
function cardItemMetaExtraRow(label, value) {
    return `<div class="qct-item-card__meta-row"><dt>${escapeHtml(label)}</dt><dd>${escapeHtml(displayMetaField(value))}</dd></div>`;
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
    return (inp.closest('table.qct-table[data-table-view="row"]') != null);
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
    const maxCap = maxAlinacakForQuote(item, quote);
    const minQ = minSiparisForQuote(quote);
    const eff = getEffectiveSiparisQty(item, quote);
    const maxAttr = Number.isFinite(maxCap) ? String(maxCap) : "0";
    const minAttr = Number.isFinite(minQ) ? String(minQ) : "0";
    const val = escapeHtml(formatQtyForItem(item, eff));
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
// Tedarikçi seçimi (aynı ✓’e tekrar tıklanınca seçim kalkar; çoklu modda birden fazla ✓)
function selectItem(itemId, supplierId) {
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
        row1 += `<th class="qct-th qct-th-sticky-group" colspan="${LEFT_COL_COUNT}">Malzeme Detayı</th>`;
        suppliers.forEach((s, idx) => {
            const borderClass = idx === lastSupplierIdx ? "qct-th-supplier-last" : "qct-th-supplier";
            row1 += `<th class="qct-th ${borderClass}" colspan="${SUPPLIER_SUBCOL_COUNT}" data-supplier-id="${s.id}" data-context-zone="quote">${escapeHtml(s.name)}</th>`;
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
            const endClass = idx === lastSupplierIdx
                ? "qct-th-supplier-sub-last"
                : "qct-th-supplier-sub-divider";
            const sid = ` data-supplier-id="${s.id}" data-context-zone="quote"`;
            row2 += `<th class="qct-th qct-th-sub qct-col-qty"${sid}>Teklif Miktarı</th>`;
            if (ENABLE_ALINACAK_MIKTAR_INPUT) {
                row2 += `<th class="qct-th qct-th-sub qct-col-siparis"${sid}>Alınacak</th>`;
            }
            row2 += `<th class="qct-th qct-th-sub qct-col-unit-price"${sid}>Birim Fiyat</th>`;
            row2 += `<th class="qct-th qct-th-sub qct-col-total"${sid}>Toplam Fiyat</th>`;
            row2 += `<th class="qct-th qct-th-sub qct-col-termin"${sid}>Teslim Tarihi</th>`;
            row2 += `<th class="qct-th qct-th-sub qct-th-select qct-col-select ${endClass}"${sid}>Seç</th>`;
        });
        row2 += `</tr>`;
        thead.innerHTML = row1 + row2;
    }
    else if (viewMode === "row") {
        const colCount = LEFT_COL_COUNT + ROW_VIEW_QUOTE_COL_COUNT;
        let row1 = `<tr class="qct-thead-row qct-thead-row-main">`;
        row1 += `<th class="qct-th" colspan="${colCount}">Satır Görünümü — Tedarikçi Bazlı</th>`;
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
        if (ENABLE_ALINACAK_MIKTAR_INPUT) {
            row2 += `<th class="qct-th">Alınacak</th>`;
        }
        row2 += `<th class="qct-th">Birim Fiyat</th>`;
        row2 += `<th class="qct-th">Toplam Fiyat</th>`;
        row2 += `<th class="qct-th qct-th-row-termin" title="Teslim Tarihi">Teslim Tarihi</th>`;
        row2 += `<th class="qct-th qct-th-row-select qct-th-select">Seç</th>`;
        row2 += `</tr>`;
        thead.innerHTML = row1 + row2;
    }
}
function renderColumnModeBody(symbol) {
    const suppliers = getSuppliers();
    let html = "";
    items.forEach((item, idx) => {
        const rowClass = idx % 2 === 0 ? "qct-tr qct-tr-even" : "qct-tr qct-tr-odd";
        html += `<tr class="${rowClass}">`;
        html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-0" data-context-zone="item" data-item-id="${item.id}">${idx + 1}</td>`;
        html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-1" data-context-zone="item" data-item-id="${item.id}">${escapeHtml(item.material)}</td>`;
        html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-2" data-context-zone="item" data-item-id="${item.id}">${escapeHtml(item.code)}</td>`;
        html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-3" data-context-zone="item" data-item-id="${item.id}">${formatQtyForItem(item, item.quantity)}</td>`;
        html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-4" data-context-zone="item" data-item-id="${item.id}">${escapeHtml(item.unit)}</td>`;
        html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-5" data-context-zone="item" data-item-id="${item.id}">${escapeHtml(formatDateDisplay(item.requestTerminDate))}</td>`;
        html += `<td class="qct-td qct-td-sticky qct-sticky-col qct-sticky-col-6 qct-td-left-group-end" data-context-zone="item" data-item-id="${item.id}">${escapeHtml(formatKdvDisplay(item.vatRate))}</td>`;
        suppliers.forEach((s, sIdx) => {
            const quote = item.quotes.find((q) => q.supplierId === s.id);
            const firmDividerClass = sIdx < suppliers.length - 1 ? "qct-td-firm-divider" : "";
            if (!quote) {
                html += `<td class="qct-td qct-td-empty ${firmDividerClass}" colspan="${SUPPLIER_SUBCOL_COUNT}">-</td>`;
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
        <button type="button" class="select-btn ${isSelected ? "selected" : ""}" data-action="select-item" data-item-id="${item.id}" data-supplier-id="${s.id}">
          ${isSelected ? "✓" : ""}
        </button>
      </td>`;
        });
        html += "</tr>";
    });
    const totals = [];
    for (const s of suppliers) {
        const total = items.reduce((sum, item) => {
            const quote = item.quotes.find((q) => q.supplierId === s.id);
            return sum + (quote?.total || 0);
        }, 0);
        totals.push(total);
    }
    html += '<tr class="qct-tr qct-tr-total">';
    html += `<td class="qct-td qct-td-total-label qct-td-sticky-group" colspan="${LEFT_COL_COUNT}">GENEL TOPLAM</td>`;
    for (let i = 0; i < suppliers.length; i++) {
        const total = totals[i];
        const sid = suppliers[i].id;
        const selectedSum = selectedTotalForSupplier(sid);
        const unitPriceSum = unitPriceSumForSupplier(sid);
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
    let html = "";
    items.forEach((item, cardIdx) => {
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
        html += `<div class="qct-item-card__meta-row"><dt>Miktar</dt><dd>${formatQtyForItem(item, item.quantity)} ${escapeHtml(item.unit)}</dd></div>`;
        html += `</div>`;
        html += `<div class="qct-item-card__meta-col">`;
        html += `<div class="qct-item-card__meta-row"><dt>İstenen teslim</dt><dd>${escapeHtml(formatDateDisplay(item.requestTerminDate))}</dd></div>`;
        html += `<div class="qct-item-card__meta-row"><dt>KDV</dt><dd>${escapeHtml(formatKdvDisplay(item.vatRate))}</dd></div>`;
        html += `</div>`;
        html += `<div class="qct-item-card__meta-col qct-item-card__meta-col--extra">`;
        html += cardItemMetaExtraRow("Tipi", item.itemType);
        html += cardItemMetaExtraRow("KİK maddesi", item.kikArticle);
        html += `</div>`;
        html += `<div class="qct-item-card__meta-col qct-item-card__meta-col--extra">`;
        html += cardItemMetaExtraRow("Ana grup", item.mainGroup);
        html += cardItemMetaExtraRow("Alt grup", item.subGroup);
        html += `</div>`;
        html += `<div class="qct-item-card__meta-col qct-item-card__meta-col--extra">`;
        html += cardItemMetaExtraRow("Marka", item.brand);
        html += cardItemMetaExtraRow("Model", item.model);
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
            html += `<span class="qct-quote-stat"><span class="qct-quote-stat__label">Teklif miktarı</span><span class="qct-quote-stat__val${qtyVsRequestClass(item, quote)}">${formatQtyForItem(item, quote.teklifMiktari)}</span></span>`;
            if (ENABLE_ALINACAK_MIKTAR_INPUT) {
                html += `<div class="qct-quote-stat qct-quote-stat--siparis"><div class="qct-quote-stat__siparis-stack"><div class="qct-quote-stat__label">Alınacak</div><div class="qct-quote-stat__val">${siparisInputHtml(item, quote)}</div></div></div>`;
            }
            html += `<span class="qct-quote-stat"><span class="qct-quote-stat__label">Birim fiyat</span><span class="qct-quote-stat__val">${formatPrice(quote.unitPrice)} ${symbol}</span></span>`;
            html += `<span class="qct-quote-stat"><span class="qct-quote-stat__label">Toplam</span><span class="qct-quote-stat__val qct-quote-stat__val--total">${formatPrice(lineTotalAdjusted(item, quote))} ${symbol}</span></span>`;
            html += `<span class="qct-quote-stat qct-quote-stat--teslim-desktop"><span class="qct-quote-stat__label">Teslim</span><span class="qct-quote-stat__val${terminLateClass(item, quote)}">${escapeHtml(formatDateDisplay(quote.quoteTerminDate))}</span></span>`;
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
function renderRowModeBody(symbol) {
    let html = "";
    const colCount = LEFT_COL_COUNT + ROW_VIEW_QUOTE_COL_COUNT;
    items.forEach((item, itemIdx) => {
        item.quotes.forEach((quote, qIdx) => {
            const isFirst = qIdx === 0;
            const rowClass = item.id % 2 === 0 ? "qct-tr qct-tr-even" : "qct-tr qct-tr-odd";
            html += `<tr class="${rowClass}">`;
            if (isFirst) {
                html += `<td class="qct-td qct-sticky-col qct-sticky-col-0" rowspan="${item.quotes.length}" data-context-zone="item" data-item-id="${item.id}">${itemIdx + 1}</td>`;
                html += `<td class="qct-td qct-sticky-col qct-sticky-col-1" rowspan="${item.quotes.length}" data-context-zone="item" data-item-id="${item.id}">${escapeHtml(item.material)}</td>`;
                html += `<td class="qct-td qct-sticky-col qct-sticky-col-2" rowspan="${item.quotes.length}" data-context-zone="item" data-item-id="${item.id}">${escapeHtml(item.code)}</td>`;
                html += `<td class="qct-td qct-sticky-col qct-sticky-col-3" rowspan="${item.quotes.length}" data-context-zone="item" data-item-id="${item.id}">${formatQtyForItem(item, item.quantity)}</td>`;
                html += `<td class="qct-td qct-sticky-col qct-sticky-col-4" rowspan="${item.quotes.length}" data-context-zone="item" data-item-id="${item.id}">${escapeHtml(item.unit)}</td>`;
                html += `<td class="qct-td qct-sticky-col qct-sticky-col-5" rowspan="${item.quotes.length}" data-context-zone="item" data-item-id="${item.id}">${escapeHtml(formatDateDisplay(item.requestTerminDate))}</td>`;
                html += `<td class="qct-td qct-sticky-col qct-sticky-col-6 qct-td-left-group-end" rowspan="${item.quotes.length}" data-context-zone="item" data-item-id="${item.id}">${escapeHtml(formatKdvDisplay(item.vatRate))}</td>`;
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
        <button type="button" class="select-btn ${isSelected ? "selected" : ""}" data-action="select-item" data-item-id="${item.id}" data-supplier-id="${quote.supplierId}">
          ${isSelected ? "✓" : ""}
        </button>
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
    const rowColWidths = ENABLE_ALINACAK_MIKTAR_INPUT
        ? ROW_COL_WIDTHS_WITH_ALINACAK
        : ROW_COL_WIDTHS_NO_ALINACAK;
    cg.innerHTML = rowColWidths.map((w) => `<col style="width:${w}" />`).join("");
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
    root.querySelectorAll(".qct-card-collapse-all-toggle").forEach((btn) => {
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
        capAlinacakSumAtTalep: CAP_ALINACAK_SUM_AT_TALEP,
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
async function generateShareLink() {
    console.log("[qct] Link üret — henüz uygulanmadı");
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
    const completeness = validateSelectionCompleteness();
    if (!completeness.isComplete) {
        alert(`Lütfen teklifi olan tüm malzemeler için bir tedarikçi seçiniz. Seçim eksik kalem: ${completeness.missingItemIds.length}.`);
        return;
    }
    const selectedCount = completeness.summary.itemsWithValidSelection;
    alert(`Seçilen ${selectedCount} kalem için sipariş süreçleri başlatılıyor...`);
}
/** Before save simülasyonu: uyarı + konsola tam sonuç */
function runSelectionCompletenessSimulation() {
    const r = validateSelectionCompleteness();
    console.log("[qct] validateSelectionCompleteness()", r);
    if (r.isComplete) {
        alert(`Before save: tamam. Teklifli ${r.summary.itemsWithQuotes} kalemde seçim var.`);
    }
    else {
        const codes = r.missingItems.map((m) => m.code).join(", ");
        alert(`Before save: eksik seçim (${r.missingItemIds.length} kalem). Kodlar: ${codes}`);
    }
}
let contextMenuTarget = null;
function hideContextMenu() {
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
    if (!menu)
        return;
    menu.classList.remove("qct-hidden");
    menu.style.left = `${clientX}px`;
    menu.style.top = `${clientY}px`;
}
/** Hangi bağlam menü öğelerinin görüneceği: sticky = malzeme başlıkları, item = malzeme hücreleri/kart, quote = teklif */
function setContextMenuMode(zone) {
    const menu = qctGetElementById("qctContextMenu");
    if (!menu)
        return;
    menu.querySelectorAll("[data-ctx-for]").forEach((el) => {
        const forAttr = el.getAttribute("data-ctx-for");
        const show = forAttr === zone;
        el.classList.toggle("qct-hidden", !show);
    });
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
            if (action === "generate-link") {
                void generateShareLink();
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
            if (action === "start-order") {
                startOrderProcess();
                return;
            }
            if (action === "select-item") {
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
        const desktop = typeof window !== "undefined" && window.innerWidth > MOBILE_MAX_WIDTH;
        if (stickyTh &&
            root.contains(stickyTh) &&
            viewMode === "column" &&
            desktop) {
            ev.preventDefault();
            contextMenuTarget = { zone: "sticky" };
            const stickyBtn = root.querySelector('#qctContextMenu [data-action="toggle-column-sticky"]');
            if (stickyBtn) {
                stickyBtn.textContent = columnStickyEnabled
                    ? "Sütunları kaydır"
                    : "Malzeme sütunlarını sabitle";
            }
            setContextMenuMode("sticky");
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
            setContextMenuMode("quote");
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
            setContextMenuMode("item");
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
    document.addEventListener("click", hideContextMenu);
    document.addEventListener("click", closeDownloadMenuOnOutsideClick);
    document.addEventListener("scroll", hideContextMenu, true);
}
function attachContextMenuActions() {
    const menu = qctGetElementById("qctContextMenu");
    if (!menu)
        return;
    menu.querySelectorAll("[data-action]").forEach((el) => {
        el.addEventListener("click", (e) => {
            e.stopPropagation();
            const action = el.getAttribute("data-action");
            const t = contextMenuTarget;
            if (action === "toggle-column-sticky") {
                hideContextMenu();
                toggleColumnSticky();
                return;
            }
            hideContextMenu();
            if (!t || t.zone === "sticky")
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
                let quote = item
                    ? findQuoteBySupplierId(item, t.supplierId)
                    : undefined;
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
                let quote = item
                    ? findQuoteBySupplierId(item, t.supplierId)
                    : undefined;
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
                return;
            }
        });
    });
}
const qctWindow = window;
qctWindow.exportToExcel = exportToExcel;
qctWindow.exportToFormat = exportToFormat;
qctWindow.generateShareLink = generateShareLink;
qctWindow.printMukayesePage = printMukayesePage;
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
    columnStickyEnabled = readColumnStickyPreference();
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
    initTeklifGrupNoInput();
    syncHeaderDetailsOpen();
    syncCurrencyDetailsOpen();
    renderCurrencySelectors();
    syncCurrencyButtonActive();
    updateCurrencySummaryLabel();
    renderTable();
    updateSelectedTotal();
    /** content-visibility / scroll sonrası şerit yüksekliği */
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
