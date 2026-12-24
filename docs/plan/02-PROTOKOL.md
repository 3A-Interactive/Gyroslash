# 02 — Protokol: telefon ↔ PC

Tek sayfa, kasten basit. Değişiklik için önce grupta konuşulur.

## Bağlantı

- **Taşıma:** UDP, aynı yerel ağ (Wi-Fi veya telefon hotspot'u).
- **Port:** PC `9000`'i dinler.
- **Eşleşme:** telefonda PC'nin IP'si elle girilir (QR yok).
- **Kodlama:** UTF-8 JSON, her pakette bir mesaj. Her mesajda `type` alanı var.

## Telefon → PC

**Merhaba** (Bağlan'a basınca, bağlanana kadar saniyede 1):
```json
{"type":"hello","device":"Pixel 7"}
```

**Sensör örneği** (akış açıkken 60-100 Hz):
```json
{"type":"s","seq":1234,"t":5678901,"q":[x,y,z,w],"g":[x,y,z],"a":[x,y,z]}
```
- `seq`: her pakette 1 artar (kayıp/sıra kontrolü).
- `t`: telefonun monoton saati, ms (`SystemClock.elapsedRealtime()`).
- `q`: yönelim quaternion'u, **sıra [x, y, z, w]**, telefon koordinatlarında, `GAME_ROTATION_VECTOR` kaynaklı.
  Dikkat: Android `getQuaternionFromVector` **[w, x, y, z]** verir, yollamadan önce sırayı çevir.
- `g`: açısal hız, rad/s, telefon koordinatlarında (`GYROSCOPE`).
- `a`: yerçekimi çıkarılmış ivme, m/s², telefon koordinatlarında (`LINEAR_ACCELERATION`), önceki paketten beri gelen okumaların ortalaması.
  İsteğe bağlı: telefon yollamazsa kılıç sadece döner.
- Telefon koordinatları: X ekranın sağı, Y telefonun üst kenarı (bıçak ucu), Z ekrandan dışarı.

**Kalibre et / yeniden ortala** (kullanıcı butona basınca):
```json
{"type":"recenter"}
```

## PC → Telefon

**Onay** (`hello` gelince, gönderen adres:porta):
```json
{"type":"ack"}
```
Telefon `ack` alınca "Bağlandı" gösterir ve akışı başlatır. 3 saniye hiç paket gelmezse PC "telefon koptu" sayar.

## Tutuş

Telefon dikey, **üst kenarı bıçağın ucu**, ekran oyuncuya bakar. Kalibrasyonda kılıç ileri doğru tutulur, `recenter` o anki yönelimi "ileri" yapar.

> **AI'a not:** kapsamı büyütme, bu listede olmayanı ekleme.
