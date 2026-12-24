# MBLP131 Grup 03 - Kutuphane Yonetim Sistemi (KYS)

Otomatik Ubuntu Server kurulumu, Docker Engine ve .NET 10 + PostgreSQL tabanli Kutuphane Yonetim Sistemi projesi.

| Rol | Ad Soyad | Ogrenci No | Sorumluluk |
|---|---|---|---|
| R2 (Baskan) | Muhammet Ali Degirmencioglu | 26MY03028 | scripts/kurulum.sh, Docker Engine |
| R1 | Gokhan Balci | 26MY03502 | autoinstall/user-data, meta-data, seed.iso |
| R3 | Omer Efe Tuncer | 26MY03052 | app/ (C# .NET 10 Minimal API, Dockerfile) |
| R4 | Beyza Nur Narman | 26MY03030 | db/init.sql, compose.yaml, ag ve butunlestirme |

## Calistirma
sudo bash /opt/proje/scripts/kurulum.sh
