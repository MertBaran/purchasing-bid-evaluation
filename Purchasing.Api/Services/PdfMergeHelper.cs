using System;
using System.Collections.Generic;
using System.IO;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace Purchasing.Api.Services
{

    /// <summary>Birden fazla PDF bayt dizisini tek belgede birleştirir.</summary>
    public static class PdfMergeHelper
    {
        public static byte[] Merge(IEnumerable<byte[]> sources)
        {
            using var output = new MemoryStream();
            using var outputDoc = new PdfDocument();

            foreach (var source in sources)
            {
                if (source == null || source.Length == 0)
                    continue;

                using var inputStream = new MemoryStream(source);
                using var inputDoc = PdfReader.Open(inputStream, PdfDocumentOpenMode.Import);

                for (int pageIndex = 0; pageIndex < inputDoc.PageCount; pageIndex++)
                    outputDoc.AddPage(inputDoc.Pages[pageIndex]);
            }

            if (outputDoc.PageCount == 0)
                throw new InvalidOperationException("Birleştirilecek geçerli PDF sayfası bulunamadı.");

            outputDoc.Save(output, false);
            return output.ToArray();
        }
    }
}