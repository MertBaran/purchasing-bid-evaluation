using System;
using System.Collections.Generic;

namespace Purchasing.Api.Models;

/// <summary>Teslim / mal kabul PDF DTO — form <c>TeslimTesellumGiris</c>.</summary>
public sealed class TeslimExportRequest
{
    /// <summary><c>docNo</c></summary>
    public string BelgeNo { get; set; } = string.Empty;

    public DateTime? DocumentDate { get; set; }

    /// <summary><c>dtTeslimTarihi</c></summary>
    public string? TeslimTarihi { get; set; }

    public string? SiparisNo { get; set; }
    public string? TeklifGrupNo { get; set; }
    public string? TeklifNo { get; set; }

    public string? FaturaNo { get; set; }
    public string? FisNo { get; set; }
    public string? IrsaliyeNo { get; set; }

    public string? FaturaTarihi { get; set; }
    public string? FisTarihi { get; set; }
    public string? IrsaliyeTarihi { get; set; }

    public string? DepoKodu { get; set; }
    public string? DepoAdi { get; set; }
    public string? DepoSorumlusu { get; set; }

    public string? FirmaKodu { get; set; }
    public string? FirmaAdi { get; set; }

    /// <summary><c>txtAciklama</c></summary>
    public string? GenelAciklama { get; set; }

    public string? LogoBase64 { get; set; }

    public List<TeslimLineItem> Lines { get; set; } = new();
}

/// <summary><c>dgMalzemeTeslim</c> satırı — miktar = kaliteli miktar.</summary>
public sealed class TeslimLineItem
{
    public string? Kod { get; set; }
    public string? Tanim { get; set; }
    public string? TeknikTanim { get; set; }
    public string? Marka { get; set; }
    public string? Model { get; set; }

    /// <summary><c>KaliteliMiktar</c> — PDF Miktar kolonu.</summary>
    public double? Miktar { get; set; }

    public string? Birim { get; set; }
    public string? Aciklama { get; set; }
}
