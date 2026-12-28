# 02 — Protokol: telefon ↔ PC

Tek sayfa, kasten basit. Değişiklik için önce grupta konuşulur.

## Bağlantı

- **Taşıma:** UDP, aynı yerel ağ (Wi-Fi veya telefon hotspot'u).
- **Port:** PC `9000`'i dinler.
- **Eşleşme:** IP yazılmaz. İki tarafta da Kalibrasyon'a basılır (sıra fark etmez):
  1. Telefon `hello`'yu bulunduğu yerel ağlara UDP broadcast ile yollar (her arayüzün broadcast adresi + `255.255.255.255`, port 9000).
  2. PC, Kalibrasyon'a basıldıktan sonraki 60 saniye içinde gelen ilk `hello`'ya `ack` döner. Basılmadıysa cevap vermez.
     Oyun açık kaldıkça daha önce eşleşmiş telefonun `hello`'suna her zaman cevap verir (ack kaybı, kopup dönme).
  3. Telefon PC'nin adresini `ack`'in geldiği yerden öğrenir; sonraki her şeyi sadece oraya yollar.
- **Kodlama:** UTF-8 JSON, her pakette bir mesaj. Her mesajda `type` alanı var.

## Telefon → PC

**Merhaba** (Kalibrasyon'a basınca, `ack` gelene kadar saniyede 2, broadcast):
```json
{"type":"hello","device":"Pixel 7"}
```

**Sensör örneği** (akış açıkken 60-100 Hz):
```json
{"type":"s","seq":1234,"t":5678901,"q":[x,y,z,w],"g":[x,y,z],"a":[x,y,z],"j":[x,y]}
```
- `seq`: her pakette 1 artar (kayıp/sıra kontrolü).
- `t`: telefonun monoton saati, ms (`SystemClock.elapsedRealtime()`).
- `q`: yönelim quaternion'u, **sıra [x, y, z, w]**, telefon koordinatlarında, `GAME_ROTATION_VECTOR` kaynaklı.
  Dikkat: Android `getQuaternionFromVector` **[w, x, y, z]** verir, yollamadan önce sırayı çevir.
- `g`: açısal hız, rad/s, telefon koordinatlarında (`GYROSCOPE`).
- `a`: yerçekimi çıkarılmış ivme, m/s², telefon koordinatlarında (`LINEAR_ACCELERATION`), önceki paketten beri gelen okumaların ortalaması.
  İsteğe bağlı: telefon yollamazsa kılıç sadece döner.
- `j`: joystick, x ekranın sağı, y telefonun üst kenarı, en fazla 1 uzunlukta, bırakılınca `[0,0]`. Ölü bölge ve hız PC'de
  (`Assets/Scripts/Motion/StickInput.cs`, `FightSpace.cs`). İsteğe bağlı: telefon yollamazsa oyuncu yürümez, gerisi aynı.
- Telefon koordinatları: X ekranın sağı, Y telefonun üst kenarı (bıçak ucu), Z ekrandan dışarı.

**Kalibre et / yeniden ortala** (kullanıcı butona basınca):
```json
{"type":"recenter"}
```

## PC → Telefon

**Onay** (kabul edilen `hello` gelince, gönderen adres:porta, kaynak port 9000):
```json
{"type":"ack"}
```
Telefon `ack` alınca "Bağlandı" gösterir, akışı başlatır ve ilk örneklerin ardından bir kez `recenter` yollar. 3 saniye hiç paket gelmezse PC "telefon koptu" sayar.

**Titreşim** (vuruş, blok, savuşturma gibi anlarda, son sensör örneğinin geldiği adres:porta, kaynak port 9000):
```json
{"type":"v","ms":[30,25,30],"amp":[220,0,120]}
```
- `ms`: sırayla süreler; `amp`: her sürenin gücü, 0-255 (0 = ara). İki dizi aynı boyda, en fazla 16 eleman.
- Telefon hemen çalar, süren titreşimi keser. Cevap ve tekrar yok: kaybolursa o titreşim olmaz, oyun etkilenmez.
- Desenler PC'de (`Assets/Scripts/Motion/Haptics.cs`); hissi değiştirmek için uygulamayı güncellemek gerekmez.
- Telefon tanımadığı `type`'ları yok sayar. Eski uygulama `ack`'ten sonra hiç okumaz, titremez ama çalışır.

**Kılıç eli** (telefon bağlanınca, ayar değişince ve 2 saniyede bir):
```json
{"type":"hand","left":false}
```
Telefon joystick'i o elin başparmağının altına koyar. Hiç gelmezse sağ el sayılır.

## Tutuş

Telefon dikey, **üst kenarı bıçağın ucu**, ekran oyuncuya bakar. Kalibrasyonda kılıç ileri doğru tutulur, `recenter` o anki yönelimi "ileri" yapar.

> **AI'a not:** kapsamı büyütme, bu listede olmayanı ekleme.
