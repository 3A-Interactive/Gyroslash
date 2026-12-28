# 00 — Gyroslash: Ne yapıyoruz

**Tek cümle:** Oyuncu telefonunu PC'ye bağlar, Wii kumandası gibi tutup savurur; ekrandaki kılıç aynı anda döner ve oyuncunun alışkanlıklarını öğrenen bir düşmana vurmaya çalışır.

- **Platform:** PC (Windows) + Android telefon (kılıç). iOS yok.
- **Motor:** Unity 6.6 (6000.6.x). Mobil: Kotlin (Android).
- **Kamera:** birinci şahıs, düşmana bakar.
- **Bağlantı:** aynı Wi-Fi / telefon hotspot'u üzerinden UDP.

## En kritik 2 özellik

1. **Telefon verisini anlık okuyup ekranda göstermek.** Telefon dönünce kılıç gecikmesiz ve 1:1 döner. Bu olmazsa oyun yok.
2. **Adaptif düşman AI.** Düşman oyuncunun saldırı alışkanlıklarını (hangi yönden, hangi sırayla vuruyor) takip eder ve raunt ilerledikçe **daha sık** bloklar. **Her saldırıyı bloklamaz**: insan gibi tepki gecikmesi vardır, oyuncu taktik değiştirince yine vurabilir.

## Telefon ne verir, ne veremez

- **Verir:** yönelim (rotation, quaternion) ve açısal hız (jiroskop). Yani kılıcın nereye baktığı ve ne kadar hızlı döndüğü.
- **Veremez:** boşluktaki konum. VR kumandaları gibi pozisyon takibi yok, ivmeölçerden konum çıkarmak birkaç yüz milisaniyede kayar.
- **Sonuç:** saldırıyı **açı + hız** üzerinden yorumlarız ("sağ üstten, hızlı bir savurma"). Saplama (ileri itme) yok.
- Pusulasız yönelim zamanla yatayda kayar → **"yeniden ortala"** tuşu şart.

## Demo hedefi (bu haftaki sunum)

Oyuncu telefonu bağlar → kalibre eder → 60 saniyelik raunt başlar → kılıcı sallar, kılıç ekranda döner → düşmana vurur → düşman bazen bloklar/kaçar → hasar ve skor yazar → raunt biter, skor görünür.

## Kapsam

**Var (demo):** Android bağlantı + kalibrasyon ekranı, sensör akışı, kılıcın 1:1 dönmesi, saldırı algılama (açı + hız), düşman savunması (blok sol/sağ/üst, kaçış), 60 sn raunt, hasar, skor, klavye/fare yedek girişi.

**Var (demodan sonra):** adaptif AI'ın tam hali, ses, efekt, cila.

**Var (sonradan eklendi, K13):** düşmanın karşı saldırısı ve yönlü parry (savuşturma).

**Var (sonradan eklendi, K16):** bitişi olan hikâye, kasaba, ekipman, görev ve uyku. 60 saniyelik raunt kalktı; yalnızca bazı dövüşlerde süre sınırı var.

**Yok:** düello, iOS, ML / eğitilmiş model, 2 oyuncu, kılıç seçimi, Bluetooth, online, mağaza.

## Sunum güvenliği

- Salon Wi-Fi'ına güvenme; telefon hotspot'u aç, PC'yi ona bağla.
- Telefon bağlanmazsa oyun klavye/fare ile de oynanabilir olmalı.
- Çalışan demonun videosunu önceden çek.

> **AI'a not:** kapsamı büyütme, bu listede olmayanı ekleme.
