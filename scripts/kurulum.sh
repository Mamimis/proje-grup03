#!/usr/bin/env bash
# kurulum.sh - Grup 03: Docker Engine kurar, uygulamayi derler ve baslatir
set -euo pipefail

LOG="/var/log/proje-kurulum.log"
exec > >(tee -a "$LOG") 2>&1

echo "=== [$(date '+%Y-%m-%d %H:%M:%S')] Kurulum baslatildi ==="

# 1. Root denetimi
if [[ $EUID -ne 0 ]]; then
    echo "HATA: Bu betik root olarak calistirilmalidir. (sudo bash kurulum.sh)"
    exit 1
fi

# 2. Docker Engine resmi depo kurulumu (tekrar calistirilabilir)
docker_kur() {
    if command -v docker >/dev/null 2>&1; then
        echo "[BILGI] Docker zaten kurulu, kurulum adimi atlanıyor."
        return 0
    fi

    echo "[ISLEM] Gerekli paketler kuruluyor..."
    apt-get update -y
    apt-get install -y ca-certificates curl gnupg

    echo "[ISLEM] Docker resmi GPG anahtari ve deposu ekleniyor..."
    install -m 0755 -d /etc/apt/keyrings
    curl -fsSL https://download.docker.com/linux/ubuntu/gpg | gpg --dearmor -o /etc/apt/keyrings/docker.gpg
    chmod a+r /etc/apt/keyrings/docker.gpg

    echo \
      "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.gpg] https://download.docker.com/linux/ubuntu \
      $(. /etc/os-release && echo "$VERSION_CODENAME") stable" | \
      tee /etc/apt/sources.list.d/docker.list > /dev/null

    echo "[ISLEM] docker-ce ve docker-compose-plugin kuruluyor..."
    apt-get update -y
    apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin

    systemctl enable --now docker
    echo "[TAMAM] Docker kuruldu ve servis etkinlestirildi."
}

# 3. Uygulamayi baslatma (compose.yaml hazirsa calistirir)
uygulama_baslat() {
    cd /opt/proje
    if [[ -f "compose.yaml" ]]; then
        echo "[ISLEM] Docker Compose ile uygulama derleniyor ve baslatiliyor..."
        docker compose up -d --build
    else
        echo "[UYARI] compose.yaml henuz bulunamadi. Docker kurulumu tamamlandi."
    fi
}

# 4. Ozet bilgi
ozet_yaz() {
    echo "=== KURULUM OZETI ==="
    docker --version
    docker compose version
    ip -4 -brief addr show scope global
    echo "Test adresi: http://<VM_IP>:8080/saglik"
    echo "Log dosyasi: $LOG"
}

docker_kur
uygulama_baslat
ozet_yaz
