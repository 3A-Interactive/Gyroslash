# ADR-0008: Hareket, saldırı ve tur yaşam döngüsü

- Tarih: 2026-10-19
- Durum: Accepted
- Karar sahibi: Atakan
- Entegrasyon incelemesi: Alkan, Enes, Yiğit ve Latif tarafından doğrulanacak
- Revizyon: 2026-10-22 — Attack Detector Atakan'ın modülüne alındı
  ([ADR-0012](0012-attack-detector-ownership.md)).

## Bağlam

Telefon hareket paketlerinin hangi koordinat sisteminde yorumlanacağı, saldırı
kimliğinin ne zaman üretileceği ve mobil Başlat/Bitir komutlarının turu doğrudan
yönetip yönetmeyeceği belirsizdir. Kimlik yalnızca çarpışmada üretilirse düşman
darbeden önce tepki veremez. Mobil cihaz tur için tek otorite olursa geciken veya
yinelenen ağ mesajları oyun state'ini bozabilir.

## Karar

- Oyuncu/kamera açısından `0°` sağ/doğudur; pozitif açı saat yönünün tersine
  artar. `90°` üst/kuzey, `180°` sol/batı ve `270°` alt/güneydir.
- Nötr tutuşta oyuncunun kolu doğal biçimde aşağıdadır; telefon kalp merkezinin
  altında bulunur, ekran yüzü oyuncunun sağına bakar ve sanal kılıç `270°` aşağı
  yönüne eşlenir. Cihaz eksenleri bu başlangıç kalibrasyonundan sonra kullanıcı
  koordinatına dönüştürülür.
- Telefon zaman damgalı hareket verisi gönderir. Unity bu veriyi kılıca uygular;
  PC'deki `AttackDetector` saldırı evrelerini üretir.
- `attackId`, hareket başlangıç eşiğini geçtiğinde üretilir. Temas anında yeni
  kimlik üretilmez; dövüş sonucu açık saldırı kimliğiyle ilişkilendirilir.
- Saldırı `Started`, `Active`, `Ended` ve `Cancelled` evrelerini kullanır.
- Mobil Başlat/Bitir düğmeleri yalnızca `StartRequested` ve `StopRequested`
  üretir. Yetkili Unity `Round Manager`, doğrulanmış `RoundStarted` ve
  `RoundEnded` olaylarını yayımlar ve 60 saniyelik süreyi PC'de tutar.
- Atakan AI sınırının sözleşmesine, test doubles'a ve saldırı algılamaya (ADR-0012)
  sahiptir. Gerçek sensör, kılıç hareketi ve tur uygulamaları ilgili ekip
  sahiplerince üretilir.

## Alternatifler

- Telefonun doğrudan `AttackEvent` ve `attackId` üretmesi.
- `attackId` değerinin ilk collider temasında oluşturulması.
- Telefonun doğrudan turu başlatıp bitirmesi ve süreyi tutması.
- Ham cihaz eksenlerinin düşman FSM'i içinde yorumlanması.
- Pozitif açının ekran koordinatları nedeniyle saat yönünde tanımlanması.

## Sonuçlar

### Olumlu

- Düşman çarpışmadan önce saldırıya tepki verebilir.
- Aynı savuruştaki birden fazla temas yinelenen saldırı olarak sayılmaz.
- Telefon yönü ve sensör farkları AI kodundan ayrılır.
- Tur süresi bağlantı gecikmesi ve kopmasından etkilenmez.
- Otomatik testler, kayıt oynatma ve telefon aynı AI sözleşmesini besleyebilir.

### Olumsuz ve riskler

- Başlangıç/bitiş eşikleri ile sakinleşme süresi gerçek telefon kayıtlarıyla
  ayarlanmalıdır.
- `swingAngle` ve `incomingAngle` dönüşümü kamera, kılıç ve düşman tarafları için
  entegrasyon testine ihtiyaç duyar.
- Dış ekipler sözleşmeyi doğrulamadan alan adları ve kesin veri türleri son kabul
  edilmemelidir.

## Doğrulama

- Sağdan sola tek savuruş tam olarak bir `attackId` üretmelidir.
- Aynı savuruşun iki collider teması yalnızca bir dövüş sonucu oluşturmalıdır.
- Telefon kalbin altında, ekranı sağa ve sanal kılıç `270°` aşağı bakarken yapılan
  kalibrasyondan sonra sekiz test yönü beklenen açı ve sektöre dönüşmelidir.
- Yinelenen `StartRequested` iki aktif tur oluşturmamalıdır.
- Bağlantı koptuğunda açık saldırı iptal edilmeli ve AI güvenli duruma geçmelidir.
