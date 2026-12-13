using Purchasing.Api.Examples;

var dir = AppContext.BaseDirectory;
string? apiRoot = null;
while (dir != null)
{
    if (File.Exists(Path.Combine(dir, "Purchasing.Api.csproj")))
    {
        apiRoot = dir;
        break;
    }
    dir = Directory.GetParent(dir)?.FullName;
}

if (apiRoot == null)
    throw new InvalidOperationException("Purchasing.Api.csproj bulunamadı.");

var outDir = Path.Combine(apiRoot, "output");
Directory.CreateDirectory(outDir);

var pdfPath = Path.Combine(outDir, "gorevlendirme-sample.pdf");
File.WriteAllBytes(pdfPath, GorevlendirmePdfSample.GenerateSamplePdfBytes());
Console.WriteLine($"Yazıldı: {pdfPath}");
