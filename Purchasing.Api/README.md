# Purchasing API

Excel export özelliği için ASP.NET Core Minimal API backend (`ExportEndpoints`).

## Kurulum

1. .NET 9 SDK'nın yüklü olduğundan emin olun
2. Proje klasörüne gidin:
   ```bash
   cd Purchasing.Api
   ```
3. Paketleri restore edin:
   ```bash
   dotnet restore
   ```
4. Projeyi çalıştırın:
   ```bash
   dotnet run
   ```

API `http://localhost:5000` adresinde çalışacaktır.

## Endpoint

### POST /api/export/excel

Excel dosyası oluşturur ve indirir.

**Request Body:**
```json
{
  "currency": "TRY",
  "currencySymbol": "₺",
  "items": [
    {
      "material": "Dizüstü Bilgisayar...",
      "quantity": 2,
      "unit": "adet",
      "quotes": [
        {
          "supplierId": 1,
          "supplierName": "Alpheron Teknoloji Ltd. Şti.",
          "unitPrice": 28500.5,
          "total": 57001.0,
          "isMin": false,
          "isMax": false
        }
      ]
    }
  ],
  "totals": [86503.75, 83502.75, 88505.0],
  "minTotal": 83502.75,
  "maxTotal": 88505.0
}
```

**Response:**
- Content-Type: `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`
- Dosya adı: `YYYYMMDD_mukayese.xlsx`

### POST /api/export/pdf

Kart düzeninde PDF raporu. İstek gövdesi Excel ile aynı `ExportRequest` şemasıdır.

## CORS

Tarayıcı `fetch` ile farklı porta istek atarken önce **OPTIONS** (preflight) gönderir. Varsayılan CORS politikası `AllowAnyOrigin` / `AllowAnyMethod` / `AllowAnyHeader` ile bu istekler yanıtlanır; aksi halde yalnızca POST tanımlı olduğu için **405** görülebilir.

Üretimde sabit origin listesi ve kimlik doğrulama kullanın.

