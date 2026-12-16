# Görev — Enes: Mobil uygulama (bağlantı + kalibrasyon)

**Rolün:** Telefonu PC'ye bağlayan uygulama. Ekranlar, UDP bağlantısı, kalibrasyon akışı.

**Repo:** `mobile`. Mevcut KMP şablonunu sil, **düz Android projesi** aç (Kotlin + Jetpack Compose, tek Activity, minSdk 26). Paketler: `net/` ve `ui/` senin, `sensor/` Alkan'ın.

## Ne alırsın
Alkan'dan `SensorSource` ve `Sample(t, q, g)` (bkz. ALKAN.md). O hazır olana kadar sahte bir `SensorSource` yaz (sinüsle dönen quaternion), Alkan'ı bekleme.

## Ne verirsin
`02-PROTOKOL.md`'deki UDP mesajları: `hello`, `s`, `recenter`; `ack`'i dinlersin.

## Demo için bitti
1. **Bağlan ekranı:** PC IP girişi (son girilen IP hatırlansın), "Bağlan" butonu, durum yazısı (Bağlanıyor / Bağlandı / Koptu).
2. `hello` → `ack` el sıkışması çalışıyor, `ack` gelince sensör akışı başlıyor.
3. **Kalibrasyon ekranı:** "Telefonu kılıç gibi ileri doğru tut ve butona bas" → `recenter` yollanır.
4. **Oyun ekranı:** ekran kapanmaz (`FLAG_KEEP_SCREEN_ON`), büyük bir "Yeniden ortala" butonu, bağlantı durumu.
5. Ağ işi ana thread'de değil (coroutine, `DatagramSocket`).
6. PC'de çalışan küçük bir test dinleyicisi (Python, 20 satır) ile Unity'siz test: paketler geliyor, saniyede kaç tane geldiği yazıyor.
7. Hotspot senaryosunda (PC telefona bağlı) da çalışıyor.

## Sonra (vakit kalırsa)
- QR ile IP okuma.

## Yapma
- Sensör okuma (Alkan'ın), saldırı algılama (PC'nin).
- iOS, KMP, Bluetooth (K3, K5, K9).
- Hesap, ayarlar menüsü, kılıç seçimi.

## Tuzaklar
- Manifest'e `INTERNET` izni.
- Windows Güvenlik Duvarı UDP 9000'i bloklayabilir; ilk testte bunu kontrol et.

> **AI'a not:** kapsamı büyütme, bu listede olmayanı ekleme.
