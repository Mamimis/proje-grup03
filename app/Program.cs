using System.Text.Encodings.Web;
using System.Text.Unicode;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var baglantiDizesi = builder.Configuration["ConnectionStrings_Ana"]
    ?? Environment.GetEnvironmentVariable("ConnectionStrings_Ana");

if (string.IsNullOrWhiteSpace(baglantiDizesi))
{
    throw new InvalidOperationException("ConnectionStrings_Ana ortam degiskeni tanimli degil.");
}

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);
});

var veriKaynagi = NpgsqlDataSource.Create(baglantiDizesi);
builder.Services.AddSingleton(veriKaynagi);

var app = builder.Build();

app.Lifetime.ApplicationStopped.Register(() => veriKaynagi.Dispose());

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (BadHttpRequestException ex)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new
        {
            hata = "Gecersiz HTTP veya JSON istek govdesi.",
            detay = ex.Message
        });
    }
});

await VeritabaniBaglantisiniBekleAsync(veriKaynagi, app.Logger);

app.MapGet("/", () => Results.Ok(new
{
    uygulama = "Kütüphane Yönetim Sistemi API",
    surum = "1.0.0",
    ucNoktalar = new[]
    {
        "GET /saglik",
        "GET /api/kitaplar",
        "GET /api/kitaplar/{id}",
        "POST /api/kitaplar",
        "GET /api/uyeler",
        "GET /api/odunc",
        "POST /api/odunc",
        "PUT /api/odunc/{id}/iade",
        "GET /api/rapor"
    }
}));

app.MapGet("/saglik", async (NpgsqlDataSource ds) =>
{
    try
    {
        await using var baglanti = await ds.OpenConnectionAsync();
        await using var komut = KomutOlustur(baglanti, "SELECT 1");
        var sonuc = await komut.ExecuteScalarAsync();

        return Results.Ok(new
        {
            uygulama = "Kütüphane Yönetim Sistemi API",
            durum = "Saglikli",
            veritabani = "Bagli",
            testSorguSonucu = sonuc,
            zaman = DateTime.UtcNow
        });
    }
    catch (Exception ex)
    {
        return Results.Json(new
        {
            uygulama = "Kütüphane Yönetim Sistemi API",
            durum = "Sagliksiz",
            veritabani = "BaglantiHatasi",
            hata = ex.Message,
            zaman = DateTime.UtcNow
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/kitaplar", async (NpgsqlDataSource ds) =>
{
    const string sql = """
        SELECT k.kitap_id,
               k.baslik,
               k.isbn,
               k.yazar_id,
               y.ad_soyad AS yazar_adi,
               y.ulke AS yazar_ulke,
               k.kategori,
               k.yayin_yili,
               k.toplam_adet,
               k.mevcut_adet
        FROM kitaplar k
        INNER JOIN yazarlar y ON k.yazar_id = y.yazar_id
        ORDER BY k.kitap_id
        """;

    await using var baglanti = await ds.OpenConnectionAsync();
    await using var komut = KomutOlustur(baglanti, sql);
    await using var okuyucu = await komut.ExecuteReaderAsync();

    var kitaplar = new List<KitapYanit>();
    while (await okuyucu.ReadAsync())
    {
        kitaplar.Add(KitapOku(okuyucu));
    }

    return Results.Ok(kitaplar);
});

app.MapGet("/api/kitaplar/{id:int}", async (int id, NpgsqlDataSource ds) =>
{
    if (id <= 0)
    {
        return Results.BadRequest(new { hata = "Gecersiz kitap kimligi." });
    }

    const string sql = """
        SELECT k.kitap_id,
               k.baslik,
               k.isbn,
               k.yazar_id,
               y.ad_soyad AS yazar_adi,
               y.ulke AS yazar_ulke,
               k.kategori,
               k.yayin_yili,
               k.toplam_adet,
               k.mevcut_adet
        FROM kitaplar k
        INNER JOIN yazarlar y ON k.yazar_id = y.yazar_id
        WHERE k.kitap_id = @id
        """;

    await using var baglanti = await ds.OpenConnectionAsync();
    await using var komut = KomutOlustur(baglanti, sql, null, ("@id", id));
    await using var okuyucu = await komut.ExecuteReaderAsync();

    if (!await okuyucu.ReadAsync())
    {
        return Results.NotFound(new { hata = "Kitap bulunamadi.", kitapId = id });
    }

    return Results.Ok(KitapOku(okuyucu));
});

app.MapPost("/api/kitaplar", async (KitapOlusturIstek istek, NpgsqlDataSource ds) =>
{
    if (string.IsNullOrWhiteSpace(istek.Baslik)
        || string.IsNullOrWhiteSpace(istek.Isbn)
        || string.IsNullOrWhiteSpace(istek.Kategori)
        || istek.YazarId <= 0
        || istek.YayinYili < 1000
        || istek.YayinYili > DateTime.UtcNow.Year + 1
        || istek.ToplamAdet < 1)
    {
        return Results.BadRequest(new
        {
            hata = "Baslik, isbn, kategori, gecerli yazarId, yayinYili ve toplamAdet (>= 1) zorunludur."
        });
    }

    var mevcutAdet = istek.MevcutAdet ?? istek.ToplamAdet;
    if (mevcutAdet < 0 || mevcutAdet > istek.ToplamAdet)
    {
        return Results.BadRequest(new
        {
            hata = "mevcutAdet 0 ile toplamAdet arasinda olmalidir."
        });
    }

    var baslik = istek.Baslik.Trim();
    var isbn = istek.Isbn.Trim();
    var kategori = istek.Kategori.Trim();

    await using var baglanti = await ds.OpenConnectionAsync();

    await using var yazarKomut = KomutOlustur(
        baglanti,
        "SELECT ad_soyad, ulke FROM yazarlar WHERE yazar_id = @yazar_id",
        null,
        ("@yazar_id", istek.YazarId));

    string yazarAdi;
    string yazarUlke;
    await using (var yazarOkuyucu = await yazarKomut.ExecuteReaderAsync())
    {
        if (!await yazarOkuyucu.ReadAsync())
        {
            return Results.NotFound(new { hata = "Belirtilen yazar bulunamadi.", yazarId = istek.YazarId });
        }

        yazarAdi = yazarOkuyucu.GetString(0);
        yazarUlke = yazarOkuyucu.GetString(1);
    }

    const string ekleSql = """
        INSERT INTO kitaplar (baslik, isbn, yazar_id, kategori, yayin_yili, toplam_adet, mevcut_adet)
        VALUES (@baslik, @isbn, @yazar_id, @kategori, @yayin_yili, @toplam_adet, @mevcut_adet)
        RETURNING kitap_id
        """;

    try
    {
        await using var ekleKomut = KomutOlustur(
            baglanti,
            ekleSql,
            null,
            ("@baslik", baslik),
            ("@isbn", isbn),
            ("@yazar_id", istek.YazarId),
            ("@kategori", kategori),
            ("@yayin_yili", istek.YayinYili),
            ("@toplam_adet", istek.ToplamAdet),
            ("@mevcut_adet", mevcutAdet));

        var yeniIdObj = await ekleKomut.ExecuteScalarAsync();
        var yeniId = Convert.ToInt32(yeniIdObj);

        var yanit = new KitapYanit(
            yeniId,
            baslik,
            isbn,
            istek.YazarId,
            yazarAdi,
            yazarUlke,
            kategori,
            istek.YayinYili,
            istek.ToplamAdet,
            mevcutAdet);

        return Results.Created($"/api/kitaplar/{yeniId}", yanit);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        return Results.Conflict(new { hata = "Bu ISBN numarasina sahip kitap zaten kayitli.", isbn });
    }
});

app.MapGet("/api/uyeler", async (NpgsqlDataSource ds) =>
{
    const string sql = """
        SELECT uye_id, ad_soyad, eposta, telefon, kayit_tarihi
        FROM uyeler
        ORDER BY uye_id
        """;

    await using var baglanti = await ds.OpenConnectionAsync();
    await using var komut = KomutOlustur(baglanti, sql);
    await using var okuyucu = await komut.ExecuteReaderAsync();

    var uyeler = new List<UyeYanit>();
    while (await okuyucu.ReadAsync())
    {
        uyeler.Add(new UyeYanit(
            okuyucu.GetInt32(0),
            okuyucu.GetString(1),
            okuyucu.GetString(2),
            okuyucu.GetString(3),
            okuyucu.GetDateTime(4)));
    }

    return Results.Ok(uyeler);
});

app.MapGet("/api/odunc", async (NpgsqlDataSource ds) =>
{
    const string sql = """
        SELECT o.odunc_id,
               o.kitap_id,
               k.baslik AS kitap_baslik,
               k.isbn AS kitap_isbn,
               o.uye_id,
               u.ad_soyad AS uye_ad_soyad,
               o.odunc_tarihi,
               o.son_teslim_tarihi,
               o.iade_tarihi,
               o.durum
        FROM odunc_islemleri o
        INNER JOIN kitaplar k ON o.kitap_id = k.kitap_id
        INNER JOIN uyeler u ON o.uye_id = u.uye_id
        ORDER BY o.odunc_id DESC
        """;

    await using var baglanti = await ds.OpenConnectionAsync();
    await using var komut = KomutOlustur(baglanti, sql);
    await using var okuyucu = await komut.ExecuteReaderAsync();

    var kayitlar = new List<OduncYanit>();
    while (await okuyucu.ReadAsync())
    {
        kayitlar.Add(new OduncYanit(
            okuyucu.GetInt32(0),
            okuyucu.GetInt32(1),
            okuyucu.GetString(2),
            okuyucu.GetString(3),
            okuyucu.GetInt32(4),
            okuyucu.GetString(5),
            okuyucu.GetDateTime(6),
            okuyucu.GetDateTime(7),
            okuyucu.IsDBNull(8) ? null : okuyucu.GetDateTime(8),
            okuyucu.GetString(9)));
    }

    return Results.Ok(kayitlar);
});

app.MapPost("/api/odunc", async (OduncVerIstek istek, NpgsqlDataSource ds) =>
{
    if (istek.KitapId <= 0 || istek.UyeId <= 0)
    {
        return Results.BadRequest(new { hata = "Gecerli kitapId ve uyeId degerleri zorunludur." });
    }

    var gunSayisi = istek.GunSayisi ?? 14;
    if (gunSayisi < 1 || gunSayisi > 90)
    {
        return Results.BadRequest(new { hata = "gunSayisi 1 ile 90 gun arasinda olmalidir." });
    }

    await using var baglanti = await ds.OpenConnectionAsync();
    await using var islem = await baglanti.BeginTransactionAsync();

    string uyeAdSoyad;
    await using (var uyeKomut = KomutOlustur(
        baglanti,
        "SELECT ad_soyad FROM uyeler WHERE uye_id = @uye_id",
        islem,
        ("@uye_id", istek.UyeId)))
    await using (var uyeOkuyucu = await uyeKomut.ExecuteReaderAsync())
    {
        if (!await uyeOkuyucu.ReadAsync())
        {
            await islem.RollbackAsync();
            return Results.NotFound(new { hata = "Uye bulunamadi.", uyeId = istek.UyeId });
        }

        uyeAdSoyad = uyeOkuyucu.GetString(0);
    }

    string kitapBaslik;
    string kitapIsbn;
    int mevcutAdet;
    await using (var kitapKomut = KomutOlustur(
        baglanti,
        "SELECT baslik, isbn, mevcut_adet FROM kitaplar WHERE kitap_id = @kitap_id FOR UPDATE",
        islem,
        ("@kitap_id", istek.KitapId)))
    await using (var kitapOkuyucu = await kitapKomut.ExecuteReaderAsync())
    {
        if (!await kitapOkuyucu.ReadAsync())
        {
            await islem.RollbackAsync();
            return Results.NotFound(new { hata = "Kitap bulunamadi.", kitapId = istek.KitapId });
        }

        kitapBaslik = kitapOkuyucu.GetString(0);
        kitapIsbn = kitapOkuyucu.GetString(1);
        mevcutAdet = kitapOkuyucu.GetInt32(2);
    }

    if (mevcutAdet <= 0)
    {
        await islem.RollbackAsync();
        return Results.Conflict(new
        {
            hata = "Kitap stogu tukenmistir; odunc verilemez.",
            kitapId = istek.KitapId,
            mevcutAdet
        });
    }

    await using (var stokKomut = KomutOlustur(
        baglanti,
        "UPDATE kitaplar SET mevcut_adet = mevcut_adet - 1 WHERE kitap_id = @kitap_id AND mevcut_adet > 0",
        islem,
        ("@kitap_id", istek.KitapId)))
    {
        var etkilenen = await stokKomut.ExecuteNonQueryAsync();
        if (etkilenen == 0)
        {
            await islem.RollbackAsync();
            return Results.Conflict(new { hata = "Kitap stogu guncellenemedi.", kitapId = istek.KitapId });
        }
    }

    const string oduncEkleSql = """
        INSERT INTO odunc_islemleri (kitap_id, uye_id, odunc_tarihi, son_teslim_tarihi, durum)
        VALUES (@kitap_id, @uye_id, NOW(), NOW() + make_interval(days => @gun), 'ODUNCTE')
        RETURNING odunc_id, odunc_tarihi, son_teslim_tarihi, durum
        """;

    int oduncId;
    DateTime oduncTarihi;
    DateTime sonTeslimTarihi;
    string durum;

    await using (var oduncKomut = KomutOlustur(
        baglanti,
        oduncEkleSql,
        islem,
        ("@kitap_id", istek.KitapId),
        ("@uye_id", istek.UyeId),
        ("@gun", gunSayisi)))
    await using (var oduncOkuyucu = await oduncKomut.ExecuteReaderAsync())
    {
        await oduncOkuyucu.ReadAsync();
        oduncId = oduncOkuyucu.GetInt32(0);
        oduncTarihi = oduncOkuyucu.GetDateTime(1);
        sonTeslimTarihi = oduncOkuyucu.GetDateTime(2);
        durum = oduncOkuyucu.GetString(3);
    }

    await islem.CommitAsync();

    var yanit = new OduncYanit(
        oduncId,
        istek.KitapId,
        kitapBaslik,
        kitapIsbn,
        istek.UyeId,
        uyeAdSoyad,
        oduncTarihi,
        sonTeslimTarihi,
        null,
        durum);

    return Results.Created($"/api/odunc/{oduncId}", yanit);
});

app.MapPut("/api/odunc/{id:int}/iade", async (int id, NpgsqlDataSource ds) =>
{
    if (id <= 0)
    {
        return Results.BadRequest(new { hata = "Gecersiz odunc islem kimligi." });
    }

    await using var baglanti = await ds.OpenConnectionAsync();
    await using var islem = await baglanti.BeginTransactionAsync();

    int kitapId;
    string mevcutDurum;

    await using (var bulKomut = KomutOlustur(
        baglanti,
        "SELECT kitap_id, durum FROM odunc_islemleri WHERE odunc_id = @id FOR UPDATE",
        islem,
        ("@id", id)))
    await using (var bulOkuyucu = await bulKomut.ExecuteReaderAsync())
    {
        if (!await bulOkuyucu.ReadAsync())
        {
            await islem.RollbackAsync();
            return Results.NotFound(new { hata = "Odunc kaydi bulunamadi.", oduncId = id });
        }

        kitapId = bulOkuyucu.GetInt32(0);
        mevcutDurum = bulOkuyucu.GetString(1);
    }

    if (string.Equals(mevcutDurum, "IADE_EDILDI", StringComparison.Ordinal))
    {
        await islem.RollbackAsync();
        return Results.Conflict(new { hata = "Bu odunc kaydi zaten iade edilmistir.", oduncId = id });
    }

    DateTime iadeTarihi;
    await using (var iadeKomut = KomutOlustur(
        baglanti,
        "UPDATE odunc_islemleri SET durum = 'IADE_EDILDI', iade_tarihi = NOW() WHERE odunc_id = @id RETURNING iade_tarihi",
        islem,
        ("@id", id)))
    {
        var iadeObj = await iadeKomut.ExecuteScalarAsync();
        iadeTarihi = Convert.ToDateTime(iadeObj);
    }

    int guncelMevcutAdet;
    await using (var stokArtirKomut = KomutOlustur(
        baglanti,
        "UPDATE kitaplar SET mevcut_adet = mevcut_adet + 1 WHERE kitap_id = @kitap_id RETURNING mevcut_adet",
        islem,
        ("@kitap_id", kitapId)))
    {
        var stokObj = await stokArtirKomut.ExecuteScalarAsync();
        guncelMevcutAdet = Convert.ToInt32(stokObj);
    }

    await islem.CommitAsync();

    return Results.Ok(new
    {
        oduncId = id,
        kitapId,
        durum = "IADE_EDILDI",
        iadeTarihi,
        guncelMevcutAdet,
        mesaj = "Kitap basariyla iade alindi."
    });
});

app.MapGet("/api/rapor", async (NpgsqlDataSource ds) =>
{
    const string sql = """
        SELECT y.yazar_id,
               y.ad_soyad AS yazar_adi,
               y.ulke,
               COUNT(k.kitap_id) AS kitap_sayisi,
               COALESCE(SUM(k.toplam_adet), 0) AS toplam_stok,
               COALESCE(SUM(k.mevcut_adet), 0) AS mevcut_stok,
               COALESCE(SUM(ao.aktif_odunc_sayisi), 0) AS aktif_odunc_sayisi
        FROM yazarlar y
        LEFT JOIN kitaplar k ON y.yazar_id = k.yazar_id
        LEFT JOIN (
            SELECT kitap_id, COUNT(*) AS aktif_odunc_sayisi
            FROM odunc_islemleri
            WHERE durum = 'ODUNCTE'
            GROUP BY kitap_id
        ) ao ON k.kitap_id = ao.kitap_id
        GROUP BY y.yazar_id, y.ad_soyad, y.ulke
        ORDER BY y.yazar_id
        """;

    await using var baglanti = await ds.OpenConnectionAsync();
    await using var komut = KomutOlustur(baglanti, sql);
    await using var okuyucu = await komut.ExecuteReaderAsync();

    var rapor = new List<YazarRaporYanit>();
    while (await okuyucu.ReadAsync())
    {
        rapor.Add(new YazarRaporYanit(
            okuyucu.GetInt32(0),
            okuyucu.GetString(1),
            okuyucu.GetString(2),
            okuyucu.GetInt64(3),
            okuyucu.GetInt64(4),
            okuyucu.GetInt64(5),
            okuyucu.GetInt64(6)));
    }

    return Results.Ok(rapor);
});

app.Run();

static async Task VeritabaniBaglantisiniBekleAsync(NpgsqlDataSource veriKaynagi, ILogger logger)
{
    const int azamiDeneme = 10;
    for (var deneme = 1; deneme <= azamiDeneme; deneme++)
    {
        try
        {
            await using var baglanti = await veriKaynagi.OpenConnectionAsync();
            await using var komut = KomutOlustur(baglanti, "SELECT 1");
            await komut.ExecuteScalarAsync();
            logger.LogInformation("PostgreSQL veritabani baglantisi kuruldu (deneme {Deneme}/{Azami}).", deneme, azamiDeneme);
            return;
        }
        catch (Exception ex) when (deneme < azamiDeneme)
        {
            logger.LogWarning(ex, "PostgreSQL henuz hazir degil (deneme {Deneme}/{Azami}). 2 saniye sonra yeniden denenecek.", deneme, azamiDeneme);
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }
}

static NpgsqlCommand KomutOlustur(
    NpgsqlConnection baglanti,
    string sql,
    NpgsqlTransaction? islem = null,
    params (string Ad, object? Deger)[] parametreler)
{
    var komut = new NpgsqlCommand(sql, baglanti, islem);
    foreach (var (ad, deger) in parametreler)
    {
        komut.Parameters.Add(new NpgsqlParameter(ad, deger ?? DBNull.Value));
    }

    return komut;
}

static KitapYanit KitapOku(NpgsqlDataReader okuyucu) => new(
    okuyucu.GetInt32(0),
    okuyucu.GetString(1),
    okuyucu.GetString(2),
    okuyucu.GetInt32(3),
    okuyucu.GetString(4),
    okuyucu.GetString(5),
    okuyucu.GetString(6),
    okuyucu.GetInt32(7),
    okuyucu.GetInt32(8),
    okuyucu.GetInt32(9));

record KitapOlusturIstek(
    string Baslik,
    string Isbn,
    int YazarId,
    string Kategori,
    int YayinYili,
    int ToplamAdet,
    int? MevcutAdet = null);

record KitapYanit(
    int KitapId,
    string Baslik,
    string Isbn,
    int YazarId,
    string YazarAdi,
    string YazarUlke,
    string Kategori,
    int YayinYili,
    int ToplamAdet,
    int MevcutAdet);

record UyeYanit(
    int UyeId,
    string AdSoyad,
    string Eposta,
    string Telefon,
    DateTime KayitTarihi);

record OduncVerIstek(
    int KitapId,
    int UyeId,
    int? GunSayisi = null);

record OduncYanit(
    int OduncId,
    int KitapId,
    string KitapBaslik,
    string KitapIsbn,
    int UyeId,
    string UyeAdSoyad,
    DateTime OduncTarihi,
    DateTime SonTeslimTarihi,
    DateTime? IadeTarihi,
    string Durum);

record YazarRaporYanit(
    int YazarId,
    string YazarAdi,
    string Ulke,
    long KitapSayisi,
    long ToplamStok,
    long MevcutStok,
    long AktifOduncSayisi);