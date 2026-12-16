# Görev — Alkan: Telefonda sensör okuma

**Rolün:** Telefonun sensörlerini okuyup temiz, düzenli örnekler üretmek. Kılıcın "hissi" senin verinin kalitesine bağlı.

**Repo:** `mobile`, paket `sensor/`. Enes ile aynı Android projesindesiniz; sen sadece `sensor/` içinde çalış.

## Ne verirsin
Enes'in kullanacağı tek arayüz:
```kotlin
data class Sample(val t: Long, val q: FloatArray /* x,y,z,w */, val g: FloatArray /* rad/s */)
interface SensorSource { fun start(onSample: (Sample) -> Unit); fun stop() }
```

## Demo için bitti
1. `GAME_ROTATION_VECTOR` ve `GYROSCOPE` dinleniyor, örnekleme ~100 Hz (`samplingPeriodUs = 10_000`).
2. Quaternion **[x, y, z, w]** sırasında (Android'in `getQuaternionFromVector` çıktısı [w,x,y,z], çevir).
3. Her örnekte en son yönelim + en son jiroskop birleşip tek `Sample` olur, `t = SystemClock.elapsedRealtime()`.
4. Akış sadece `start()` ile açılır, `stop()` ile kapanır (pil).
5. Test ekranında (Enes'le) değerler canlı görünüyor; telefonu çevirince mantıklı değişiyor.
6. Gerçek telefonda kaç Hz geldiğini ölç ve gruba söyle.

## Sonra (vakit kalırsa)
- Basit yumuşatma gerekiyorsa sadece jiroskopa, çok hafif (gecikme yaratmasın).

## Yapma
- Saldırı / savurma algılama yazma (PC'nin işi, K4).
- Konum hesaplama, ivmeölçer entegrasyonu (K6).
- Ağ kodu, ekran (Enes'in).

## Tuzaklar
- `ROTATION_VECTOR` değil **`GAME_`**`ROTATION_VECTOR` kullan; pusulalı olan manyetik parazitte zıplar.
- Bazı ucuz telefonlarda jiroskop yok; ekip telefonlarını baştan kontrol et.

> **AI'a not:** kapsamı büyütme, bu listede olmayanı ekleme.
