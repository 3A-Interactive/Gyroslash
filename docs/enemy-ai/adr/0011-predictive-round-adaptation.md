# ADR-0011: Tahmine dayalı tur içi adaptasyon

- Tarih: 2026-10-22
- Durum: Proposed
- Karar sahibi: Atakan
- Onay bekleyen: Yiğit ve Latif (hazırlık duruşu animasyonu)
- Revizyon: 2026-10-23 — fake sayacı ve fake temkini basitlik için kaldırıldı.
- İlişki: ADR-0004'ü genişletir; ADR-0004'ün sınırları (model yok, tur başında sıfırlama,
  güncel saldırının ana sinyal olması) aynen geçerlidir.

## Bağlam

Projenin hedefi, oyuncunun nasıl vuracağını öğrenen bir kılıç düşmanıdır. ADR-0004
yalnızca sektör sıklığını sayar ve sık kullanılan yönde tepkiyi biraz hızlandırır. Bunun
iki sorunu vardır:

- Onlarca milisaniyelik hız farkı oyuncu tarafından fark edilmez; düşmanın “öğrendiği”
  hissedilmez.
- Saldırıların sırası ve düşmanın hasar aldığı yönler kullanılmaz.

Eğitilmiş model kullanılmayacaktır (ADR-0004). 60 saniyelik bir turda yalnızca birkaç
düzine saldırı olur; yöntem bu kadar az veriyle çalışmalıdır.

## Karar

### Öğrenilen bilgiler: üç sayaç

`PlayerPatternTracker` yalnızca sayma ve sönümleme yapar. Her tamamlanan saldırıdan sonra
bütün ağırlıklar aynı sönüm katsayısıyla çarpılır; eski davranışın etkisi azalır.

| Sayaç | Neyi sayar? | Boyut |
|---|---|---|
| Sıklık | Tamamlanan saldırının geliş sektörü | 8 |
| Sıra | Önceki saldırının savunma eylemi → sonraki saldırının savunma eylemi | 4 × 4 |
| Tehlike | `Hit` alınan saldırının savunma eylemi | 4 |

Sıra sayacı sekiz sektör yerine dört savunma eylemiyle tutulur. 8 × 8 = 64 hücre bir
turda dolmaz; 4 × 4 = 16 hücre dolabilir.

Saldırının sektörü ve eylemi `Ended` anındaki son açıdan hesaplanır (ADR-0009).
`Cancelled` saldırılar hiçbir sayaca eklenmez.

### Tahmin

Düşman `Observing` durumundayken bir sonraki saldırının savunma eylemi tahmin edilir:

1. Son saldırının eylemi için sıra sayacında yeterli ağırlık varsa o satır kullanılır.
2. Yoksa sıklık sayacı dört eyleme toplanarak kullanılır.
3. Her eylemin puanı, tehlike sayacıyla sınırlı biçimde artırılır (“buradan vuruldum,
   buraya dikkat edeyim”).
4. En yüksek puanlı eylemin olasılığı ve profil güveni eşiklerin üzerindeyse bu eylem
   **hazırlık eylemi** olur; değilse hazırlık yapılmaz.

### Tahminin kullanımı

- **Hazırlık duruşu:** Hazırlık eylemi `Observing` sırasında dışarıya bildirilir; Unity
  düşmanı o yöne hafifçe hazırlanmış gösterir. Oyuncu düşmanın kendisini okuduğunu buradan
  görür ve onu kandırmaya çalışabilir.
- **Doğru tahmin:** Gelen saldırının eylemi hazırlık eylemiyle aynıysa tepki süresi
  kısalır. Kısalma profil güveniyle orantılıdır ve üst sınırı vardır.
- **Yanlış tahmin:** Hazırlık yapılmış ama saldırı başka eylem gerektiriyorsa tepki süresi
  uzar. Uzamanın da üst sınırı vardır.

### Değişmeyen sınırlar

- **Savunma eylemi her zaman güncel saldırının açısından seçilir** (ADR-0003). Tahmin
  yalnızca hazırlığı ve tepki süresini etkiler; düşman saldırıyı görmeden doğru savunmayı
  bilemez.
- Belirli sayıda tamamlanmış saldırıdan önce adaptasyon uygulanmaz.
- Bütün katsayılar, eşikler ve üst sınırlar yapılandırılabilir; başlangıç değerleri A5'te
  belirlenir ve gerçek kayıtlarla ayarlanır.
- Bütün sayaçlar `RoundStarted` ile sıfırlanır.
- Adaptasyon kapatıldığında aynı FSM temel stratejiyle çalışır.
- Her karar debug çıktısına tahmini, güveni, hazırlık eylemini ve tepki süresi
  düzeltmesini yazar.

### Fazlara etkisi

- A1 (FSM) ve A2 (temel strateji) değişmez.
- A3: `Observing` sırasında hazırlık eylemi Unity'ye bildirilir.
- A4: Üç sayaç ve tahmin `PlayerPatternTracker` içinde uygulanır.
- A5: Adaptif strateji tahmini tepki süresine çevirir.

## Alternatifler

- Yalnızca sıklık sayacı (ADR-0004'ün ilk hâli). Öğrenme oyuncuya görünmediği için yetersiz.
- Sektör düzeyinde 8 × 8 sıra sayacı. Bir turdaki veriyle dolmadığı için seçilmedi.
- Eğitilmiş model (MLP, LSTM, PPO). ADR-0004'te reddedildi.
- Tahmine göre savunma eylemini önceden seçmek. Düşmanın saldırıyı görmeden doğru savunması
  haksız hissettireceği için seçilmedi.
- Fake sayacı ve fake temkini. Temas olmadan biten saldırıların oranına göre düşmanı
  temkinli yapıyordu; basitlik için 2026-10-23'te kaldırıldı.
- Profili turlar arasında aktarmak. ADR-0004'teki sıfırlama kuralı korunuyor; oyun
  testlerinden sonra yeniden değerlendirilebilir.

## Sonuçlar

### Olumlu

- Düşmanın oyuncuyu okuduğu hazırlık duruşuyla görünür hâle gelir.
- Yanlış tahmin cezası oyuncuya karşı strateji fırsatı verir; tek bir istismar edilebilir
  doğru hamle kalmaz.
- Bütün davranış sayaçlardan izlenebilir ve açıklanabilir.

### Olumsuz ve riskler

- Hazırlık duruşu Yiğit/Latif'ten ek animasyon veya poz gerektirir.
- Fazla güçlü ayarlar düşmanı haksız veya tahmin edilebilir yapabilir.
- Kısa turlarda veri azdır; sistem çoğu zaman sıklık sayacına geri düşebilir.

## Doğrulama

Sahte oyuncu profilleriyle, adaptasyon açık ve kapalı karşılaştırılır:

- **Örüntülü oyuncu** (Sol, Sol, Üst tekrarı): turun son üçte birindeki blok oranı ilk
  üçte birden yüksek olmalıdır.
- **Örüntüsünü değiştiren oyuncu:** değişiklikten sonra düşman hasar almaya devam etmelidir.
- **Rastgele oyuncu:** adaptasyon belirgin avantaj sağlamamalı; yanlış tahmin cezası
  düşmanı temel stratejiden belirgin biçimde zayıf yapmamalıdır.
