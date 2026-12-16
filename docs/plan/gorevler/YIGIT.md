# Görev — Yiğit: Unity girdi, kılıç, saldırı algılama (+ entegrasyon lideri)

**Rolün:** Telefon verisini Unity'de kılıca çevirmek ve kılıç hareketinden saldırı çıkarmak. Oyun reposunu sen açarsın; herkesin işi senin sahnende birleşir.

**Repo:** yeni Unity **6.6** oyun reposu. Atakan'ın `com.gyroslash.enemydefense` paketini yerel UPM paketi olarak ekle.

## Ne alırsın
- Telefondan UDP paketleri (`02-PROTOKOL.md`).

## Ne verirsin
- Her kare kılıç yönelimi (sahnede kılıç).
- Atakan'a `AttackEvent` (sözleşme 01-MIMARI'de, paket içinde hazır).
- Kılıç düşmana değince "temas" olayı (attackId ile).

## Demo için bitti
1. Oyun reposu açık, Unity 6.6, `.gitignore` doğru, AI paketi ekli ve derleniyor.
2. **PhoneReceiver:** UDP 9000'i ayrı thread'de dinler, son örneği ana thread'e verir; `hello`'ya `ack` döner; 3 sn paket yoksa "koptu".
3. **Eksen dönüşümü:** Android (sağ el) → Unity (sol el). Telefonu tek tek her eksende çevir, kılıç aynı eksende aynı yöne dönüyor mu bak. Bu deneyerek bulunur, kesin bir gün yer.
4. **Kalibrasyon:** `recenter` gelince (veya PC'de `R`) o anki yönelim referans olur; sadece yaw sıfırlanır.
5. **SwordController:** kılıç kameraya bağlı, 1:1 döner. Gözle gecikme hissedilmiyor.
6. **AttackDetector:** her kare kılıç yönü + açısal hız alır.
   - Uç hızı = `açısal hız × yön` (vektör çarpımı). `swingAngle = atan2(uç.y, uç.x)`, `incomingAngle = swingAngle + 180°` (0-360'a normalize).
   - Hız eşiğini geçince `Started`, sürerken `Active`, eşiğin altına düşünce `Ended`; kısa sakinleşme süresi; çok kısa kalanlar `Cancelled`.
   - `speed` ve `confidence` 0-1 aralığına normalize. Eşikler config'te.
7. **Temas:** kılıç collider'ı düşmana değince saldırının attackId'siyle olay.
8. **Klavye/fare yedek girişi:** fare kılıcı döndürür, tık saldırı üretir (K10).

## Sonra (vakit kalırsa)
- Sensör akışını dosyaya kaydedip tekrar oynatma (eşik ayarı için çok işe yarar).

## Yapma
- Savunma kararı, Hit/Blocked hesabı, adaptasyon (Atakan'ın).
- Hasar/skor/raunt/UI (Latif'in).
- Konum, saplama (K6).

> **AI'a not:** kapsamı büyütme, bu listede olmayanı ekleme.
