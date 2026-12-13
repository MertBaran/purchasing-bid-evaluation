# purchasing-bid-evaluation

Teklif değerlendirme ekranı: mukayese tablosu, kısmi veya genel satın alma seçimi ve onaylı tekliflerin Excel, PDF ve Word çıktısı.

Kolon görünümünde malzeme alanları ve tedarikçi kolonlarının tamamı görünür.

![Kolon görünümü](docs/teklif-degerlendirme.png)

Kart görünümü.

![Kart görünümü](docs/teklif-degerlendirme-kart.png)

Örnek Excel çıktısı ekrandaki veriyle üretildi: [teklif-mukayese.xlsx](docs/teklif-mukayese.xlsx)

Değerlendirme çıktıları görevlendirilen personel bilgileri, piyasa fiyat araştırma formu ve onay belgesidir. Repoda kurum logosu yoktur. PDF logosu, istek gövdesinde `logoImageUrl` verilirse oradan okunur.

## Gereksinimler

- .NET 9.0 SDK
- Node.js (TypeScript derleme için)
- Python 3 (frontend sunucusu için - alternatif olarak Node.js http-server kullanılabilir)

## Proje Yapısı

- `index.html` - Ana HTML dosyası
- `styles.css` - Stil dosyası
- `app.ts` - TypeScript kaynak kodu
- `app.js` - Derlenmiş JavaScript dosyası
- `dev/order-form.ts` - Yerel sipariş formu (`index.html?siparis=1`)
- `form/` - Forma gömülen mukayese bileşeni
- `Purchasing.Api/` - C# .NET 9.0 Minimal API backend

## Çalıştırma

### 1. Backend'i Başlatma

Backend'i başlatmak için ayrı bir terminal penceresi açın:

```bash
cd Purchasing.Api
dotnet run
```

Backend `http://localhost:5000` adresinde çalışacaktır.

### 2. Frontend'i Başlatma

Frontend'i başlatmak için proje kök dizininde başka bir terminal penceresi açın:

**Python ile (önerilen):**

```bash
npm start
```

veya doğrudan:

```bash
python3 -m http.server 8000
```

**Node.js ile:**

```bash
npm run start:node
```

veya doğrudan:

```bash
npx http-server -p 8000 -c-1
```

Frontend `http://localhost:8000` adresinde çalışacaktır.

### 3. Tarayıcıda Açma

Tarayıcınızda `http://localhost:8000` adresine gidin.

## TypeScript Derleme

TypeScript kodunu derlemek için:

```bash
npm run build
```

Otomatik derleme (watch mode) için:

```bash
npm run watch
```

## Notlar

- Backend ve frontend'in aynı anda çalışması gerekmektedir.
- Backend CORS ayarları `localhost` ve `127.0.0.1` için yapılandırılmıştır.
- Excel export özelliği backend API'sini kullanır (`http://localhost:5000/api/export/excel`).
