SET client_encoding = 'UTF8';

CREATE TABLE IF NOT EXISTS yazarlar (
    yazar_id SERIAL PRIMARY KEY,
    ad_soyad VARCHAR(150) NOT NULL,
    ulke VARCHAR(100) NOT NULL
);

CREATE TABLE IF NOT EXISTS kitaplar (
    kitap_id SERIAL PRIMARY KEY,
    baslik VARCHAR(200) NOT NULL,
    isbn VARCHAR(20) NOT NULL UNIQUE,
    yazar_id INTEGER NOT NULL REFERENCES yazarlar(yazar_id) ON DELETE RESTRICT,
    kategori VARCHAR(100) NOT NULL,
    yayin_yili INTEGER NOT NULL,
    toplam_adet INTEGER NOT NULL CHECK (toplam_adet >= 0),
    mevcut_adet INTEGER NOT NULL CHECK (mevcut_adet >= 0 AND mevcut_adet <= toplam_adet)
);

CREATE TABLE IF NOT EXISTS uyeler (
    uye_id SERIAL PRIMARY KEY,
    ad_soyad VARCHAR(150) NOT NULL,
    eposta VARCHAR(150) NOT NULL UNIQUE,
    telefon VARCHAR(20) NOT NULL,
    kayit_tarihi TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS odunc_islemleri (
    odunc_id SERIAL PRIMARY KEY,
    kitap_id INTEGER NOT NULL REFERENCES kitaplar(kitap_id) ON DELETE RESTRICT,
    uye_id INTEGER NOT NULL REFERENCES uyeler(uye_id) ON DELETE RESTRICT,
    odunc_tarihi TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    son_teslim_tarihi TIMESTAMPTZ NOT NULL DEFAULT (NOW() + INTERVAL '14 days'),
    iade_tarihi TIMESTAMPTZ NULL,
    durum VARCHAR(20) NOT NULL DEFAULT 'ODUNCTE' CHECK (durum IN ('ODUNCTE', 'IADE_EDILDI'))
);

CREATE INDEX IF NOT EXISTS idx_kitaplar_yazar_id ON kitaplar(yazar_id);
CREATE INDEX IF NOT EXISTS idx_odunc_kitap_id ON odunc_islemleri(kitap_id);
CREATE INDEX IF NOT EXISTS idx_odunc_uye_id ON odunc_islemleri(uye_id);
CREATE INDEX IF NOT EXISTS idx_odunc_durum ON odunc_islemleri(durum);

-- Ornek Yazarlar (12 satir)
INSERT INTO yazarlar (ad_soyad, ulke) VALUES
    ('Sabahattin Ali', 'Türkiye'),
    ('Yaşar Kemal', 'Türkiye'),
    ('Orhan Pamuk', 'Türkiye'),
    ('Oğuz Atay', 'Türkiye'),
    ('Peyami Safa', 'Türkiye'),
    ('Reşat Nuri Güntekin', 'Türkiye'),
    ('Ahmet Hamdi Tanpınar', 'Türkiye'),
    ('Halide Edip Adıvar', 'Türkiye'),
    ('Zülfü Livaneli', 'Türkiye'),
    ('Fyodor Dostoyevski', 'Rusya'),
    ('George Orwell', 'Birleşik Krallık'),
    ('Stefan Zweig', 'Avusturya');

-- Ornek Kitaplar (14 satir)
INSERT INTO kitaplar (baslik, isbn, yazar_id, kategori, yayin_yili, toplam_adet, mevcut_adet) VALUES
    ('Kürk Mantolu Madonna', '9789753638029', 1, 'Roman', 1943, 5, 4),
    ('Kuyucaklı Yusuf', '9789753638036', 1, 'Roman', 1937, 3, 3),
    ('İnce Memed 1', '9789750807145', 2, 'Roman', 1955, 4, 3),
    ('Masumiyet Müzesi', '9789750826108', 3, 'Roman', 2008, 3, 3),
    ('Tutunamayanlar', '9789754700114', 4, 'Modern Klasik', 1972, 4, 3),
    ('Tehlikeli Oyunlar', '9789754700121', 4, 'Modern Klasik', 1973, 2, 2),
    ('Dokuzuncu Hariciye Koğuşu', '9789754370546', 5, 'Roman', 1930, 3, 2),
    ('Çalıkuşu', '9789751026514', 6, 'Roman', 1922, 5, 5),
    ('Saatleri Ayarlama Enstitüsü', '9789759955762', 7, 'Roman', 1961, 3, 3),
    ('Ateşten Gömlek', '9789751404527', 8, 'Tarihi Roman', 1922, 2, 2),
    ('Serenad', '9786050900286', 9, 'Roman', 2011, 4, 3),
    ('Suç ve Ceza', '9789754589023', 10, 'Dünya Klasikleri', 1866, 6, 6),
    ('1984', '9789750718533', 11, 'Distopya', 1949, 1, 0),
    ('Hayvan Çiftliği', '9789750719387', 11, 'Siyasi Alegori', 1945, 4, 4);

-- Ornek Uyeler (10 satir)
INSERT INTO uyeler (ad_soyad, eposta, telefon, kayit_tarihi) VALUES
    ('Muhammet Ali Değirmencioğlu', 'm.degirmencioglu@okan.edu.tr', '05321001001', NOW() - INTERVAL '90 days'),
    ('Gökhan Balcı', 'gokhan.balci@okan.edu.tr', '05321001002', NOW() - INTERVAL '85 days'),
    ('Ömer Efe Tuncer', 'omer.tuncer@okan.edu.tr', '05321001003', NOW() - INTERVAL '80 days'),
    ('Beyza Nur Narman', 'beyza.narman@okan.edu.tr', '05321001004', NOW() - INTERVAL '75 days'),
    ('Elif Yılmaz', 'elif.yilmaz@okan.edu.tr', '05332002005', NOW() - INTERVAL '60 days'),
    ('Kerem Demir', 'kerem.demir@okan.edu.tr', '05332002006', NOW() - INTERVAL '50 days'),
    ('Zeynep Kaya', 'zeynep.kaya@okan.edu.tr', '05343003007', NOW() - INTERVAL '45 days'),
    ('Ahmet Arslan', 'ahmet.arslan@okan.edu.tr', '05354004008', NOW() - INTERVAL '35 days'),
    ('Selin Şahin', 'selin.sahin@okan.edu.tr', '05365005009', NOW() - INTERVAL '25 days'),
    ('Burak Çelik', 'burak.celik@okan.edu.tr', '05376006010', NOW() - INTERVAL '15 days');

-- Ornek Odunc Islemleri (12 satir: 6 aktif ODUNCTE, 6 IADE_EDILDI)
INSERT INTO odunc_islemleri (kitap_id, uye_id, odunc_tarihi, son_teslim_tarihi, iade_tarihi, durum) VALUES
    (1, 1, NOW() - INTERVAL '5 days', NOW() + INTERVAL '9 days', NULL, 'ODUNCTE'),
    (3, 2, NOW() - INTERVAL '4 days', NOW() + INTERVAL '10 days', NULL, 'ODUNCTE'),
    (5, 3, NOW() - INTERVAL '3 days', NOW() + INTERVAL '11 days', NULL, 'ODUNCTE'),
    (7, 4, NOW() - INTERVAL '2 days', NOW() + INTERVAL '12 days', NULL, 'ODUNCTE'),
    (11, 5, NOW() - INTERVAL '1 day', NOW() + INTERVAL '13 days', NULL, 'ODUNCTE'),
    (13, 6, NOW() - INTERVAL '6 days', NOW() + INTERVAL '8 days', NULL, 'ODUNCTE'),
    (2, 7, NOW() - INTERVAL '30 days', NOW() - INTERVAL '16 days', NOW() - INTERVAL '18 days', 'IADE_EDILDI'),
    (4, 8, NOW() - INTERVAL '28 days', NOW() - INTERVAL '14 days', NOW() - INTERVAL '15 days', 'IADE_EDILDI'),
    (6, 9, NOW() - INTERVAL '25 days', NOW() - INTERVAL '11 days', NOW() - INTERVAL '12 days', 'IADE_EDILDI'),
    (8, 10, NOW() - INTERVAL '22 days', NOW() - INTERVAL '8 days', NOW() - INTERVAL '9 days', 'IADE_EDILDI'),
    (9, 1, NOW() - INTERVAL '20 days', NOW() - INTERVAL '6 days', NOW() - INTERVAL '7 days', 'IADE_EDILDI'),
    (12, 3, NOW() - INTERVAL '18 days', NOW() - INTERVAL '4 days', NOW() - INTERVAL '5 days', 'IADE_EDILDI');