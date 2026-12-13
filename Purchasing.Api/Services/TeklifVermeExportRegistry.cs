using System;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

/// <summary>Yerel test: son üretilen Excel metadata kaydı (process belleği).</summary>
public static class TeklifVermeExportRegistry
{
    static readonly object Lock = new();
    static TeklifVermeExportMetadata? _last;

    public static void Register(TeklifVermeExportMetadata metadata)
    {
        lock (Lock)
            _last = metadata;
    }

    public static TeklifVermeExportMetadata? GetLast()
    {
        lock (Lock)
            return _last;
    }

    public static void Clear()
    {
        lock (Lock)
            _last = null;
    }
}
