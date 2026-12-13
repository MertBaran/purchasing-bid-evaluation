// CSP workflow — Sipariş PDF eki ile mail gövdesi / konu (referans)
// Şablon: Purchasing.Api/Templates/SiparisMailBody.html, SiparisMailSubject.txt
//
// HTML içinde {{Var...}} placeholder'ları workflow değişkenleriyle eşleşir;
// SendMail öncesinde aşağıdaki Variable'ları doldurun (Replace gerekmez).
//
//   VarFirmaYetkiliAdSoyad   ← tboxFirmaYetkiliAdSoyad
//   VarFirmaAdi              ← tboxFirmaAd
//   VarSiparisNo             ← docSiparisNo
//   VarTeslimTarihi          ← tboxTeslimTarihi (Text)
//   VarTeklifNo              ← tboxTeklifNo
//   VarGenelToplamTutar      ← grid toplam (N2)
//   VarGenelParaBirimi       ← ParaBirimiTEXT / tboxParaBirimi
//
// Yorum satırındaki opsiyonel alanlar:
//   VarSiparisTarihi, VarTeklifGrupNo, VarKalemSayisi, VarGenelAciklama,
//   VarGonderenBirim, VarGonderenAd
//
// SendSiparisMail:
//   To      = tboxFirmaYetkilieMail
//   Subject = varHTMLSiparisMailSubject (veya doğrudan konu metni)
//   Message = varHTMLSiparisMailBody
//   Attachments = rdGeneratedSiparisPDF

// Örnek konu: Sipariş Belgesi — {{VarSiparisNo.Value}} | {{VarFirmaAdi.Value}}
