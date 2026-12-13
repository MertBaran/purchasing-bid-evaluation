#!/usr/bin/env bash
# macOS PDF → PNG önizleme. sips PDF'den siyah arka planlı PNG üretir; Quick Look kullanın.
set -euo pipefail

if [[ $# -lt 1 ]]; then
  echo "Kullanım: $0 <dosya.pdf> [çıktı-dizini]" >&2
  exit 1
fi

pdf="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"
if [[ ! -f "$pdf" ]]; then
  echo "PDF bulunamadı: $pdf" >&2
  exit 1
fi

out_dir="${2:-$(dirname "$pdf")}"
mkdir -p "$out_dir"

qlmanage -t -s 1600 -o "$out_dir" "$pdf" >/dev/null 2>&1

base="$(basename "$pdf")"
png="$out_dir/${base}.png"
if [[ ! -f "$png" ]]; then
  echo "PNG oluşturulamadı: $png" >&2
  exit 1
fi

echo "$png"
