# Görev — Latif: Arena, raunt döngüsü, hasar/skor, UI, demo build

**Rolün:** Herkesin parçasını oynanabilir bir oyuna çeviren kabuk. Demo günü çalışan build senin sorumluluğunda.

**Repo:** Yiğit'in açtığı Unity 6.6 oyun reposu.

## Ne alırsın
- Yiğit'ten kılıç ve temas olayları.
- Atakan'dan düşman savunma durumu/eylemi ve Hit/Blocked/Missed sonuçları.

## Ne verirsin
- Raunt başla / bitti olayları (Atakan'a).
- Oynanabilir sahne ve Windows build.

## Demo için bitti
1. **Arena:** basit zemin + ışık, birinci şahıs kamera düşmana bakar. Sanat yapma: Unity Asset Store / Kenney gibi ücretsiz paketler, lisanslarını bir `VARLIKLAR.md`'ye yaz.
2. **Düşman:** model/basit karakter; Atakan'ın eylemlerine göre görsel tepki (GuardLeft/Right/Up, Dodge). Animasyon yoksa poz veya renk değişimi bile yeter.
3. **Raunt:** Bağlantı bekleniyor → Kalibrasyon → 3-2-1 → 60 sn → Sonuç ekranı → Tekrar.
4. **Hasar/skor:** Hit'te hasar = taban + hıza göre bonus (sayılar config'te), Blocked'da 0; ekranda uçan hasar sayısı, toplam skor, kalan süre.
5. **HUD:** telefon bağlantı durumu, "R: yeniden ortala" ipucu.
6. **Build:** Windows build alınıyor, sunum PC'sinde denendi. Demonun yedek videosu çekildi.

## Sonra (vakit kalırsa)
- Vuruş sesi, blok sesi, küçük ekran sarsıntısı.

## Yapma
- Kılıç girdisi ve saldırı algılama (Yiğit'in), savunma kararı (Atakan'ın).
- Menü sistemi, ayarlar, kılıç seçimi, yüksek skor tablosu.

> **AI'a not:** kapsamı büyütme, bu listede olmayanı ekleme.
