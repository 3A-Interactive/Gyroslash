# ADR-0009: Savunma olaylarının işlenmesi ve zaman kaynağı

- Tarih: 2026-10-21
- Durum: Accepted
- Karar sahibi: Atakan
- Entegrasyon incelemesi: Yiğit ve Latif (dövüş ve tur olayları), Enes (zaman damgası)
- Revizyon: 2026-10-23 — 2026-10-22'de eklenen geç tepki, basitlik için kaldırıldı.

## Bağlam

ADR-0005 alanları, ADR-0008 saldırı evrelerini tanımlar; fakat şu sorular açıktır:
Karar hangi evrede verilir? Düşman meşgulken yeni saldırı gelirse ne olur? Düşük
güvenli saldırı savunma başlatır mı? FSM hangi saatle zamanlama yapar? Bu cevaplar
olmadan FSM testleri yazılamaz.

## Karar

### Zaman kaynağı

- FSM zamanı yalnızca enjekte edilen bir saat arayüzünden alır (`long` ms, monoton).
  Testlerde sahte saat kullanılır; Unity'de bu saat animasyonlarla aynı oyun zamanına
  bağlanır.
- Süreler kare başına biriktirilmez; state'e giriş anından bitiş anı hesaplanır
  (`deadline = enteredAtMs + durationMs`). Böylece yuvarlama kayması oluşmaz.
- Tepki süresi FSM'in `Started` olayını işlediği andan itibaren sayılır.
- `receivedTimestampMs` yalnızca teşhis ve gecikme ölçümü içindir. `sourceTimestampMs`
  yalnızca kayıt oynatma sırası içindir. İki saat birbirinden çıkarılmaz.
- Duvar saati (`DateTime.Now`) kullanılmaz.

### Saldırı evreleri

| Evre | AI davranışı |
|---|---|
| `Started` | Saldırı yeni, tur aktif, FSM `Observing` ve `confidence >= minConfidence` ise karar verilir ve `DefenseCommand` oluşturulur. |
| `Active` | Yeni karar oluşturulmaz. Saldırının son açısı güncellenir. |
| `Ended` | `Reacting` veya `Guarding` → `Recovering`. `Dodging` kaçınma süresini tamamlar. Tracker saldırıyı son açısıyla sayar. |
| `Cancelled` | `Reacting` veya `Guarding` → `Recovering`. `Dodging` süresini tamamlar. Tracker saymaz. |

- Aynı `attackId` için ikinci `Started` yok sayılır.
- Kapanmış (`Ended`/`Cancelled`) veya hiç `Started` görülmemiş kimliğe ait olaylar yok
  sayılır ve debug çıktısına yazılır.

### Özel durumlar

- **Düşük güven:** `Started` güveni eşiğin altındaysa savunma başlamaz; saldırı yine
  izlenir ve `Ended` gelirse tracker'a sayılır.
- **Meşgulken yeni saldırı:** FSM `Observing` dışındayken başlayan saldırı mevcut savunmayı
  kesmez ve hiçbir zaman savunulmaz; yalnızca izlenir ve tracker'a sayılır. Bu, kombo
  saldırılarının düşmana isabet edebilmesini bilinçli olarak sağlar.
- **Dövüş sonucu:** FSM yalnızca etkin savunmasının `attackId` değerine ait
  `CombatResult` ile geçiş yapar. Diğer kimliklerin sonuçlarını dövüş katmanı işler.
  `Dodging` sırasında `Hit` kaçınmayı keser; `Missed` başarılı kaçınmadır ve kaçınma
  süresini tamamlar.
- **KO:** `EnemyKnockedOut`, `RoundActive` içindeki her state'ten `KnockedOut`
  geçişine neden olur ve etkin savunmayı temizler.
- **Tur sonu ve bağlantı kaybı:** `RoundEnded` veya `Disconnect` her state'ten
  `Inactive` geçişine neden olur; açık saldırılar, etkin savunma ve tracker sıfırlanır.
  Tur dışında gelen saldırı olayları yok sayılır.

## Alternatifler

- Kararı `Active` güncellemeleriyle yeniden değerlendirmek. Daha doğru açı verebilir
  fakat düşmanın darbeden önce tepki vermesini geciktirir; MVP'de seçilmedi.
- Meşgulken yeni saldırının mevcut savunmayı kesmesi. Düşmanı kombolara karşı aşırı
  güçlü yapabileceği ve FSM'i karmaşıklaştırdığı için seçilmedi.
- Geç tepki: meşgulken başlayan saldırıya, düşman boşa çıktığında hâlâ sürüyorsa tepki
  vermek. Fake + yavaş gerçek saldırının garanti isabet olmasını önlüyordu; bekleyen saldırı,
  yaş sınırı ve gürültü kuralları gerektirdiği için 2026-10-23'te basitlik adına kaldırıldı.
- FSM zamanlamasını `receivedTimestampMs` ile yapmak. Unity'de bu değer ana thread
  dışında farklı saatten damgalanabildiği için seçilmedi.
- `Tick(deltaMs)` ile süre biriktirmek.

## Sonuçlar

### Olumlu

- Her olay/state çifti için beklenen davranış tablodan test senaryosuna çevrilebilir.
- Zamanlama testleri gerçek beklemeden, tekrarlanabilir biçimde çalışır.
- Yinelenen veya geç gelen olaylar savunmayı yeniden başlatmaz.

### Olumsuz ve riskler

- `Started` anındaki açı erken ve gürültülü olabilir; yanlış sektör seçilme oranı
  gerçek kayıtlarla ölçülmelidir.
- Korumayı kaldırma animasyonu `Reacting` state'i içinde başlar; Animator adaptörünün
  bunu bilmesi için A3'te ek bildirim gerekebilir.
- Oyuncu fake hareketle düşmanı toparlanmaya sokup hemen gerçek saldırı yaparsa isabet
  garantidir. Oyun testinde fazla kolay bulunursa geç tepki yeniden değerlendirilir.

## Doğrulama

- Sahte saatle bitiş anından (`reactionDelayMs + guardRaiseDurationMs`) 1 ms önce
  state `Reacting` kalmalı, bitiş anında `Guarding` olmalıdır.
- Aynı `Started` iki kez verildiğinde tek `DefenseCommand` oluşmalıdır.
- `Reacting` sırasında farklı kimlikli `Started` mevcut savunmayı değiştirmemelidir.
- `Dodging` sırasında `Ended` geldiğinde state `dodgeDurationMs` dolana kadar
  `Dodging` kalmalıdır.
- Meşgulken başlayan saldırı, düşman `Observing` durumuna döndükten sonra da
  savunulmamalıdır.
