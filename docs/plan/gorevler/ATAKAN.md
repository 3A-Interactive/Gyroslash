# Görev — Atakan: Düşman savunması + adaptif AI

**Rolün:** Oyunun 1 numaralı kritik özelliği senin: oyuncunun alışkanlıklarını öğrenip zamanla daha sık bloklayan, ama yenilmez olmayan düşman.

**Repo:** `enemy-state-machine` (paket `com.gyroslash.enemydefense`). FSM, `DefenseCoordinator`, `SectorClassifier`, `DefenseMapping` ve testler zaten var, iyi durumda.

## Değişiklik (K7)
**AttackDetector artık Yiğit'te.** Senin ADR-0012'n geçersiz; `AttackEvent` sözleşmesi aynen kalıyor, sadece üreticisi Yiğit. Senin girişin `DefenseCoordinator.OnAttackEvent`.

## Ne alırsın
- Yiğit'ten `AttackEvent` ve kılıç-düşman temas olayı.
- Latif'ten raunt başla/bitti.

## Ne verirsin
- Düşmanın anlık savunma durumu ve eylemi (GuardLeft/Right/Up, Dodge) → Latif animasyona/görsele bağlar.
- Temas geldiğinde sonuç: **Hit / Blocked / Missed** → Latif hasar/skor uygular.

## Demo için bitti
1. Paket oyun reposunda derleniyor, testler yeşil.
2. Temas → sonuç kuralı: temas anında düşman doğru yönde `Guarding` ise Blocked, `Dodging` ise Missed, değilse Hit.
3. **Adaptif strateji** (`IDefenseStrategy` yeni uygulaması):
   - Raunt içinde her sektörün saldırı sıklığını say (gerekirse son 2-3 saldırının sırası).
   - Bir sonraki saldırının sektörünü tahmin et; tahmin edilen sektöre hazırlık → tepki gecikmesi kısalır.
   - Tahmin tutmazsa normal (daha uzun) tepki gecikmesi → oyuncu vurabilir.
   - Blok oranı raunt ilerledikçe artar ama **üst sınırı var** (ör. en fazla %70-80). Sayılar config'te.
4. Demo'da gözle görülüyor: oyuncu hep aynı yerden vurunca düşman orayı kapatmaya başlıyor; yön değiştirince yine vurabiliyor.
5. Basit bir debug göstergesi (hangi sektörü tahmin ediyor), sunumda anlatmak için altın değerinde.

## Yapma
- AttackDetector (Yiğit'in, K7).
- Düşmanın saldırması / düello (K3).
- ML / eğitilmiş model / ML-Agents (K3).
- Yeni ADR seti; karar varsa `plans/03-KARARLAR.md`'ye 1-3 satır.

> **AI'a not:** kapsamı büyütme, bu listede olmayanı ekleme.
