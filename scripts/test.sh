#!/usr/bin/env bash
# test.sh - Grup 03: Kutuphane Yonetim Sistemi (KYS) API dogrulama betigi
set -euo pipefail

BASE_URL="${1:-http://localhost:8080}"
BASE_URL="${BASE_URL%/}"

echo "=== Kutuphane Yonetim Sistemi API Testleri ($BASE_URL) ==="

istek_test() {
    local metod="$1"
    local yol="$2"
    local beklenen_kod="$3"
    local veri="${4:-}"

    local tam_yanit
    if [[ -n "$veri" ]]; then
        tam_yanit=$(curl -sS -w "\n%{http_code}" -X "$metod" \
            -H "Content-Type: application/json" \
            -d "$veri" \
            "$BASE_URL$yol")
    else
        tam_yanit=$(curl -sS -w "\n%{http_code}" -X "$metod" "$BASE_URL$yol")
    fi

    local durum_kodu
    durum_kodu=$(printf '%s\n' "$tam_yanit" | tail -n1)
    local govde
    govde=$(printf '%s\n' "$tam_yanit" | sed '$d')

    echo "[$metod $yol] HTTP $durum_kodu (beklenen: $beklenen_kod)"
    printf '%s\n\n' "$govde"

    if [[ "$durum_kodu" != "$beklenen_kod" ]]; then
        echo "HATA: $metod $yol beklenen durum kodu $beklenen_kod yerine $durum_kodu dondu." >&2
        exit 1
    fi

    SON_GOVDE="$govde"
}

istek_test "GET" "/saglik" "200"
istek_test "GET" "/api/kitaplar" "200"
istek_test "GET" "/api/kitaplar/1" "200"
istek_test "GET" "/api/uyeler" "200"
istek_test "GET" "/api/odunc" "200"
istek_test "GET" "/api/rapor" "200"

echo "--- Ornek Odunc Verme ve Iade Dongusu ---"
istek_test "POST" "/api/odunc" "201" '{"kitapId": 1, "uyeId": 1}'

if command -v python3 >/dev/null 2>&1; then
    ODUNC_ID=$(printf '%s' "$SON_GOVDE" | python3 -c "import sys,json; print(json.load(sys.stdin)['oduncId'])")
else
    ODUNC_ID=$(printf '%s' "$SON_GOVDE" | sed -n 's/.*"oduncId"[[:space:]]*:[[:space:]]*\([0-9][0-9]*\).*/\1/p')
fi

if [[ -z "${ODUNC_ID:-}" ]]; then
    echo "HATA: POST /api/odunc yanitindan oduncId okunamadi." >&2
    exit 1
fi

echo "Olusturulan oduncId: $ODUNC_ID"
istek_test "PUT" "/api/odunc/$ODUNC_ID/iade" "200"

echo "--- Stok Tukenmesi (409 Conflict) ve Gecersiz Kitap (404 Not Found) Testi ---"
istek_test "POST" "/api/odunc" "409" '{"kitapId": 13, "uyeId": 1}'
istek_test "GET" "/api/kitaplar/99999" "404"

echo "=== TUM TESTLER BASARIYLA TAMAMLANDI ==="