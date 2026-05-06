/**
 * Yerel test: `index.html?siparis=1` — Mukayese yerine sade sipariş alanları + PDF API.
 * API: POST /api/export/siparis-pdf-base64 (Purchasing.Api)
 *
 * Kalemler: app.ts içindeki `purchasingItemsRaw` id 1–5 ile uyumlu (ilk teklif birim fiyatı).
 * Logo: ./assets/kentim-logo.png (import.meta.url ile yüklenir).
 */
const SIPARIS_DEV_LINES_FROM_MUKAYESE = [
    {
        kod: "IT-HW-LAP-001",
        tanim: "Dizüstü Bilgisayar – i7 eşdeğer, 16GB RAM, 512GB SSD",
        marka: "Dell",
        model: "Latitude 5540",
        miktar: "2",
        birim: "adet",
        birimFiyat: "28500,5",
        kdv: "20",
        iskonto: "0",
        satirToplam: "57101",
        teslimTarihi: "2026-04-15",
        satirAciklamasi: "Donanım · Bilgisayar/Dizüstü · — · i7 / 16GB / 512GB · Talep: TAL-2026-IT-HW-LAP-001",
    },
    {
        kod: "IT-SW-OFF-ANN",
        tanim: "Ofis Yazılımı Yıllık Kullanıcı Lisansı",
        marka: "Microsoft",
        model: "Microsoft 365 Apps",
        miktar: "5",
        birim: "adet",
        birimFiyat: "2000,5",
        kdv: "20",
        iskonto: "5",
        satirToplam: "10002,5",
        teslimTarihi: "2026-05-01",
        satirAciklamasi: "Yazılım · Ofis uygulamaları/Lisans · — · Yıllık kullanıcı",
    },
    {
        kod: "MKT-SRV-DIV-ADV",
        tanim: "Dijital Reklam ve Tanıtım Hizmeti (1 Ay)",
        marka: "—",
        model: "Standart paket",
        miktar: "1",
        birim: "hizmet",
        birimFiyat: "20000,5",
        kdv: "20",
        iskonto: "0",
        satirToplam: "20000,5",
        teslimTarihi: "2026-04-30",
        satirAciklamasi: "Hizmet · Pazarlama/Dijital · — · 1 ay paket",
    },
    {
        kod: "MTL-SS-PL-304",
        tanim: "Paslanmaz çelik levha — lazer kesim (AISI 304)",
        marka: "Outokumpu",
        model: "AISI 304 / 2 mm",
        miktar: "13,65",
        birim: "KG",
        birimFiyat: "185,5",
        kdv: "20",
        iskonto: "2,5",
        satirToplam: "2532,08",
        teslimTarihi: "2026-06-10",
        satirAciklamasi: "Malzeme · Metal/Levha · AISI 304 · Lazer kesim",
    },
    {
        kod: "OFF-FUR-CHA-001",
        tanim: "Ergonomik ofis koltuğu — mesh sırt, ayarlanabilir kol",
        marka: "Herman Miller",
        model: "Aeron C",
        miktar: "8",
        birim: "adet",
        birimFiyat: "4250",
        kdv: "20",
        iskonto: "0",
        satirToplam: "34000",
        teslimTarihi: "2026-05-20",
        satirAciklamasi: "Mobilya · Ofis/Koltuk · — · Mesh sırt",
    },
];
function lineRowFromSeed(s) {
    const esc = (t) => t.replace(/&/g, "&amp;").replace(/"/g, "&quot;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
    return `
<tr data-siparis-line>
  <td><input type="text" data-line="kod" size="8" value="${esc(s.kod)}" /></td>
  <td><input type="text" data-line="tanim" size="14" value="${esc(s.tanim)}" /></td>
  <td><input type="text" data-line="marka" size="8" value="${esc(s.marka)}" /></td>
  <td><input type="text" data-line="model" size="10" value="${esc(s.model)}" /></td>
  <td><input type="text" data-line="miktar" size="4" value="${esc(s.miktar)}" /></td>
  <td><input type="text" data-line="birim" size="4" value="${esc(s.birim)}" /></td>
  <td><input type="text" data-line="birimFiyat" size="7" value="${esc(s.birimFiyat)}" /></td>
  <td><input type="text" data-line="paraBirimi" size="3" value="TRY" title="PDF'te sütun yok; tutar yanında gösterilir" /></td>
  <td><input type="text" data-line="kdvYuzde" size="4" value="${esc(s.kdv)}" /></td>
  <td><input type="text" data-line="iskontoYuzde" size="4" value="${esc(s.iskonto)}" /></td>
  <td><input type="text" data-line="satirToplam" size="7" value="${esc(s.satirToplam)}" /></td>
  <td><input type="text" data-line="teslimTarihi" size="10" value="${esc(s.teslimTarihi)}" /></td>
  <td><textarea data-line="satirAciklamasi" rows="2" cols="12">${esc(s.satirAciklamasi)}</textarea></td>
</tr>`;
}
function tbodyHtmlFromMukayese() {
    return SIPARIS_DEV_LINES_FROM_MUKAYESE.map(lineRowFromSeed).join("");
}
const DEFAULT_SABIT_METIN = "Bu belge elektronik ortamda oluşturulmuş olup 5070 sayılı Elektronik İmza Kanunu ve ilgili mevzuat kapsamında düzenlenmiştir. " +
    "Siparişin kabulü, tedarikçinin yükümlülüklerini doğurur; bedel ve teslim şartları yürürlükteki sözleşme ve idari hükümlere tabidir. " +
    "İtiraz ve bildirimler yazılı olarak siparişte belirtilen yetkili birim adresine yapılır. (Metin parametre ile değiştirilebilir.)";
function getSiparisPdfBase64Url() {
    const w = window;
    const origin = (w.__QCT_EXPORT_API_ORIGIN__?.trim() || "http://localhost:5000").replace(/\/+$/, "");
    return `${origin}/api/export/siparis-pdf-base64`;
}
function getKentimLogoUrl() {
    return new URL("./assets/kentim-logo.png", import.meta.url).href;
}
async function fetchAsDataUrl(url) {
    try {
        const res = await fetch(url);
        if (!res.ok)
            return null;
        const blob = await res.blob();
        return await new Promise((resolve, reject) => {
            const r = new FileReader();
            r.onload = () => resolve(typeof r.result === "string" ? r.result : "");
            r.onerror = () => reject(new Error("FileReader"));
            r.readAsDataURL(blob);
        });
    }
    catch {
        return null;
    }
}
/** `?siparis=1` veya `?mode=siparis` */
export function siparisFormDevModeFromLocation() {
    if (typeof window === "undefined")
        return false;
    const p = new URLSearchParams(window.location.search);
    return p.get("siparis") === "1" || p.get("mode") === "siparis";
}
function downloadPdfBase64(fileBase64, fileName) {
    const bin = atob(fileBase64);
    const bytes = new Uint8Array(bin.length);
    for (let i = 0; i < bin.length; i++)
        bytes[i] = bin.charCodeAt(i);
    const blob = new Blob([bytes], { type: "application/pdf" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = fileName || "siparis.pdf";
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
}
function collectPayload(root) {
    const val = (name) => root.querySelector(`[data-siparis-field="${name}"]`)
        ?.value?.trim() ?? "";
    const dateInput = root.querySelector('[data-siparis-field="documentDate"]');
    const documentDate = dateInput?.value && /^\d{4}-\d{2}-\d{2}$/.test(dateInput.value) ? dateInput.value : null;
    const lines = [];
    root.querySelectorAll("[data-siparis-line]").forEach((row) => {
        const el = row;
        const num = (name) => {
            const v = el.querySelector(`[data-line="${name}"]`)?.value?.trim();
            if (v == null || v === "")
                return null;
            const n = Number(v.replace(/\s/g, "").replace(",", "."));
            return Number.isFinite(n) ? n : null;
        };
        const str = (name) => {
            const v = el.querySelector(`[data-line="${name}"]`)
                ?.value?.trim();
            return v === "" || v == null ? null : v;
        };
        lines.push({
            kod: str("kod"),
            tanim: str("tanim"),
            marka: str("marka"),
            model: str("model"),
            miktar: num("miktar"),
            birim: str("birim"),
            birimFiyat: num("birimFiyat"),
            paraBirimi: str("paraBirimi"),
            kdvYuzde: num("kdvYuzde"),
            iskontoYuzde: num("iskontoYuzde"),
            satirToplam: num("satirToplam"),
            teslimTarihi: str("teslimTarihi"),
            satirAciklamasi: str("satirAciklamasi"),
        });
    });
    return {
        siparisNo: val("siparisNo") || "SIP-DEV-001",
        documentDate,
        teklifNo: val("teklifNo") || null,
        genelAciklama: val("genelAciklama") || null,
        sabitMetin: val("sabitMetin") || null,
        logoBase64: val("logoBase64") || null,
        firma: {
            kod: val("firmaKod") || null,
            ad: val("firmaAd") || null,
            yetkili: val("firmaYetkili") || null,
        },
        lines,
    };
}
function defaultEmptyLineRow() {
    return `
<tr data-siparis-line>
  <td><input type="text" data-line="kod" size="8" placeholder="Kod" /></td>
  <td><input type="text" data-line="tanim" size="14" placeholder="Tanım" /></td>
  <td><input type="text" data-line="marka" size="8" placeholder="Marka" /></td>
  <td><input type="text" data-line="model" size="10" placeholder="Model" /></td>
  <td><input type="text" data-line="miktar" size="4" placeholder="Miktar" /></td>
  <td><input type="text" data-line="birim" size="4" placeholder="Birim" /></td>
  <td><input type="text" data-line="birimFiyat" size="7" placeholder="B.fiyat" /></td>
  <td><input type="text" data-line="paraBirimi" size="3" placeholder="TRY" /></td>
  <td><input type="text" data-line="kdvYuzde" size="4" placeholder="KDV" /></td>
  <td><input type="text" data-line="iskontoYuzde" size="4" placeholder="İsk." /></td>
  <td><input type="text" data-line="satirToplam" size="7" placeholder="Toplam" /></td>
  <td><input type="text" data-line="teslimTarihi" size="10" placeholder="YYYY-MM-DD" /></td>
  <td><textarea data-line="satirAciklamasi" rows="2" cols="12" placeholder="Açıklama"></textarea></td>
</tr>`;
}
function applyMukayeseDefaults(wrap, tbody) {
    wrap.querySelector('[data-siparis-field="siparisNo"]').value = "SIP.19042026.0034";
    wrap.querySelector('[data-siparis-field="documentDate"]').value = "2026-04-19";
    wrap.querySelector('[data-siparis-field="teklifNo"]').value = "TKF.13042026.0032";
    wrap.querySelector('[data-siparis-field="firmaKod"]').value = "KB-001";
    wrap.querySelector('[data-siparis-field="firmaAd"]').value = "KENTİM BİLİŞİM A.Ş.";
    wrap.querySelector('[data-siparis-field="firmaYetkili"]').value =
        "Satın Alma · satinalma@kentim.example";
    wrap.querySelector('[data-siparis-field="genelAciklama"]').value =
        "Mukayese örnek verisinden (app.ts purchasingItemsRaw, id 1–5) otomatik doldurulmuş 5 kalem. Logo: assets/kentim-logo.png";
    wrap.querySelector('[data-siparis-field="sabitMetin"]').value =
        DEFAULT_SABIT_METIN;
    tbody.innerHTML = tbodyHtmlFromMukayese();
}
export function mountSiparisFormDev(host) {
    host.innerHTML = "";
    host.className = "siparis-dev-host";
    host.style.cssText = "padding:12px;font-family:system-ui,sans-serif;max-width:1100px;margin:0 auto;";
    const wrap = document.createElement("div");
    wrap.innerHTML = `
<h2 style="margin:0 0 8px">Sipariş PDF — yerel test <small style="font-weight:400;color:#666">(?siparis=1)</small></h2>
<p style="margin:0 0 12px;color:#444;font-size:13px">API: <code>${getSiparisPdfBase64Url()}</code> · Logo: <code>${getKentimLogoUrl()}</code></p>

<div style="display:grid;grid-template-columns:1fr 1fr;gap:8px;margin-bottom:12px">
  <label>Sipariş No <input type="text" data-siparis-field="siparisNo" style="width:100%"/></label>
  <label>Tarih (PDF) <input type="date" data-siparis-field="documentDate" style="width:100%"/></label>
  <label>Teklif No <input type="text" data-siparis-field="teklifNo" style="width:100%"/></label>
  <label>Logo (data URL) <input type="text" data-siparis-field="logoBase64" placeholder="yükleniyor…" style="width:100%"/></label>
</div>

<div style="display:grid;grid-template-columns:1fr 1fr 1fr;gap:8px;margin-bottom:12px">
  <label>Firma kodu <input type="text" data-siparis-field="firmaKod" style="width:100%"/></label>
  <label>Firma adı <input type="text" data-siparis-field="firmaAd" style="width:100%"/></label>
  <label>Yetkili <input type="text" data-siparis-field="firmaYetkili" style="width:100%"/></label>
</div>

<label>Genel açıklama<br/><textarea data-siparis-field="genelAciklama" rows="3" style="width:100%"></textarea></label>

<label style="display:block;margin-top:10px">Sabit metin (bildirim / yasal şerh — parametre)<br/><textarea data-siparis-field="sabitMetin" rows="4" style="width:100%;font-size:12px"></textarea></label>

<h3 style="margin:16px 0 8px">Kalemler (5 adet — mukayese verisi)</h3>
<table style="border-collapse:collapse;width:100%;font-size:12px" border="1" cellpadding="4">
<thead><tr>
  <th>Kod</th><th>Tanım</th><th>Marka</th><th>Model</th><th>Miktar</th><th>Birim</th><th>B.Fiyat</th><th>PB</th><th>KDV%</th><th>İsk%</th><th>Toplam</th><th>Teslim</th><th>Açıklama</th>
</tr></thead>
<tbody id="siparisDevLines">
  ${tbodyHtmlFromMukayese()}
</tbody>
</table>
<p style="margin:8px 0">
  <button type="button" id="siparisDevAddRow" style="margin-right:8px">Satır ekle</button>
  <button type="button" id="siparisDevFillSample">Veriyi / logoyu yenile</button>
</p>
<p style="margin:12px 0">
  <button type="button" id="siparisDevPdfBtn" style="padding:8px 16px;font-weight:600">PDF indir (API → base64)</button>
  <span id="siparisDevStatus" style="margin-left:12px;color:#666"></span>
</p>
`;
    host.appendChild(wrap);
    const tbody = wrap.querySelector("#siparisDevLines");
    const logoInput = wrap.querySelector('[data-siparis-field="logoBase64"]');
    const status = wrap.querySelector("#siparisDevStatus");
    applyMukayeseDefaults(wrap, tbody);
    void (async () => {
        status.textContent = "Logo yükleniyor…";
        const dataUrl = await fetchAsDataUrl(getKentimLogoUrl());
        if (dataUrl) {
            logoInput.value = dataUrl;
            logoInput.placeholder = "Kentim logo yüklendi";
            status.textContent = "Hazır — PDF indirebilirsiniz.";
        }
        else {
            logoInput.placeholder = "Logo yüklenemedi; assets/kentim-logo.png yolunu kontrol edin";
            status.textContent = "Logo yüklenemedi (CORS veya dosya yolu).";
        }
    })();
    wrap.querySelector("#siparisDevAddRow")?.addEventListener("click", () => {
        tbody.insertAdjacentHTML("beforeend", defaultEmptyLineRow());
    });
    wrap.querySelector("#siparisDevFillSample")?.addEventListener("click", () => {
        applyMukayeseDefaults(wrap, tbody);
        void (async () => {
            const dataUrl = await fetchAsDataUrl(getKentimLogoUrl());
            if (dataUrl)
                logoInput.value = dataUrl;
            status.textContent = "Mukayese verisi + logo yenilendi.";
        })();
    });
    wrap.querySelector("#siparisDevPdfBtn")?.addEventListener("click", async () => {
        status.textContent = "İstek gönderiliyor…";
        try {
            const body = collectPayload(wrap);
            const res = await fetch(getSiparisPdfBase64Url(), {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(body),
            });
            if (!res.ok) {
                const t = await res.text();
                status.textContent = `Hata ${res.status}: ${t.slice(0, 200)}`;
                return;
            }
            const data = (await res.json());
            if (!data.fileBase64) {
                status.textContent = "Yanıtta fileBase64 yok.";
                return;
            }
            downloadPdfBase64(data.fileBase64, data.fileName || "siparis.pdf");
            status.textContent = "İndirildi: " + (data.fileName || "siparis.pdf");
        }
        catch (e) {
            status.textContent = e instanceof Error ? e.message : String(e);
        }
    });
}
