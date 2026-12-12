# ADR-0007: Düşman savunma modülünün sahiplik sınırı

- Tarih: 2026-10-19
- Durum: Accepted
- Karar sahipleri: Atakan ve 3A Interactive
- Revizyon: 2026-10-22 — saldırı yorumlayıcı (Attack Detector) Atakan'a geçti
  ([ADR-0012](0012-attack-detector-ownership.md)).

## Bağlam

Düşman savunması telefon, sensör, kılıç, animasyon, hasar ve tur sistemleriyle
bağlantılıdır. Bu, bütün sistemlerin Atakan tarafından uygulanacağı anlamına
gelmemelidir. Belirsiz sahiplik işi büyütür ve çift geliştirmeye yol açar.

## Karar

Atakan yalnızca saldırı algılama (Attack Detector), düşman savunma FSM'i, savunma karar
stratejileri, oyuncu örüntüsü takibi, adaptasyon ve bu modülün test/debug araçlarından
sorumludur.

Atakan mobil bağlantı, sensör okuma, oyuncu kılıcı ve kılıç hareket örnekleri,
animasyon içeriği, temas/hasar/skor ve tur sayacını uygulamaz. Bu sistemler sözleşmeli
olaylar sağlar; Atakan geliştirme sırasında test doubles kullanır.

## Alternatifler

- Düşmanla ilişkili bütün sistemlerin Atakan tarafından yapılması.
- Entegrasyon gelene kadar AI geliştirmesini bekletmek.
- Bileşenlerin doğrudan birbirinin Unity nesnelerine erişmesi.

## Sonuçlar

### Olumlu

- Atakan'ın görevi ölçülebilir ve öğrenilebilir kalır.
- Ekip üyeleri paralel çalışabilir.
- Dış sistemler hazır olmadan savunma modülü test edilebilir.

### Olumsuz ve riskler

- Veri sözleşmeleri erken uzlaşma gerektirir.
- Gerçek entegrasyon yeni zamanlama sorunları çıkarabilir.

## Doğrulama

Modül sahte `AttackEvent`, `CombatResult` ve tur olaylarıyla tek başına test
edilebilmeli; gerçek sistem bağlandığında iç karar kodu değişmemelidir.
