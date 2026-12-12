# ADR-0010: Unity host projesi ve yerel UPM paketi

- Tarih: 2026-10-21
- Durum: Accepted
- Karar sahibi: Atakan
- Entegrasyon incelemesi: Yiğit ve Latif (oyun projesinin sürümü ve paketin eklenmesi)

## Bağlam

AI çekirdeği Unity Edit Mode testleriyle sınanacaktır; fakat ekibin oyun projesi bu
depoya bağlı değildir ve tam Unity sürümü sabitlenmemiştir. Testler için bir Unity
projesine ve çekirdeğin oyun projesine kopyalanmadan eklenebileceği bir yapıya ihtiyaç
vardır.

## Karar

- Depo kökünde, yalnızca AI modülünü test etmek için **Unity 6000.6.6f1** host projesi
  bulunur. Sahne, oyun içeriği veya entegrasyon kodu içermez.
- AI modülü `Packages/com.gyroslash.enemydefense` altında gömülü (embedded) UPM
  paketidir ve `testables` listesine eklenmiştir.
- `EnemyDefense.Runtime` assembly'si `noEngineReferences: true` ile derlenir; çekirdeğin
  `UnityEngine` kullanmaması derleyici tarafından zorlanır.
- Testler `EnemyDefense.Tests.Editor` assembly'sinde, Unity Test Framework 1.8.0 (NUnit
  3.5) ile yazılır.
- Yiğit/Latif'in oyun projesi paketi git URL'si ile ekler:
  `<depo-url>?path=/Packages/com.gyroslash.enemydefense`.

## Alternatifler

- Yiğit'in oyun projesini beklemek.
- Çekirdeği düz bir .NET + NUnit projesinde geliştirmek. Testlerin doğrudan Unity'de
  çalışması istendiği için seçilmedi.
- Kodu `Assets/EnemyDefense` altında tutmak. Oyun projesine taşırken dosya kopyalamayı
  gerektirdiği için seçilmedi.

## Sonuçlar

### Olumlu

- Testler hedef motorda, Unity'nin derleyici ve NUnit sürümüyle çalışır.
- Oyun projesi modülü kopyalamadan, sürümlenmiş bir paket olarak alır.
- AI çekirdeğinin Unity'den bağımsızlığı derleme düzeyinde korunur.

### Olumsuz ve riskler

- Oyun projesi farklı bir Unity sürümü seçerse host projesi o sürüme geçirilmelidir.
- Komut satırı testleri Unity lisansı etkin bir makine gerektirir.

## Doğrulama

Komut satırından EditMode test çalıştırması bütün testleri geçmeli; `EnemyDefense.Runtime`
içine `using UnityEngine;` eklendiğinde derleme başarısız olmalıdır.
