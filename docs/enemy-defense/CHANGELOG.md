# Değişiklik Günlüğü

Bu dosya projedeki kullanıcıya görünen, entegrasyonu etkileyen ve mimari kapsamı
değiştiren gelişmeleri kaydeder. Biçim, [Keep a Changelog](https://keepachangelog.com/en/1.1.0/)
yaklaşımını temel alır.

## [Unreleased]

### Added

- `Combatants`: `EnemyProfile` (Savaşçı, Zırhlı Gladyatör, Arena Şampiyonu, Arena Efendisi), `GuardStamina` (gard dayanıklılığı) ve `CounterPlanner` (karşı saldırı seçimi). `AdaptiveDefenseStrategy.Retune` düşman değişince öğrenileni silmeden ayarları değiştirir. 10 yeni test.
- plan-v2 K11: `DefenseCoordinator.OnContact(attackId)` eklendi. Temas anında Guarding → `Blocked`, Dodging → `Missed`, diğer durumlar → `Hit`; aynı saldırının ikinci teması `null` döner. 9 yeni test (toplam 180).
- `Assets/Sandbox/MouseSandbox`: telefonsuz, fareyle elle deneme ortamı (yeni ve eski Input System desteği).
- `docs/PLANS.md`: plan-v2'ye göre aşamalı yapılacaklar planı.
- `README.gyroslash-branch.md`: oyun reposu (Gyroslash) dalı için Yiğit, Latif, Enes ve Alkan'a entegrasyon rehberi.
- Proje kapsamını ve ekip sorumluluklarını açıklayan ana README eklendi.
- Fazlar, bağımlılıklar ve tamamlanma kapıları için faz rehberi eklendi.
- Sistem bileşenleri ve uçtan uca veri akışı belgelendi.
- ADR şablonu ve kronolojik karar dizini eklendi.
- Faz rehberi Atakan'ın düşman savunma sorumluluğuna göre daraltıldı; diğer ekip işleri dış bağımlılık olarak işaretlendi.
- Prompt örnekleri yerine FSM tasarımı, küçük adımlarla uygulama, test, hata ayıklama ve öğrenme kontrolü odaklı geliştirme rehberi eklendi.
- README yalnızca düşman savunma AI deposunu tarif edecek şekilde daraltıldı; veri akışı, açı standardı, saldırı/tur yaşam döngüsü ve Mermaid FSM diyagramı eklendi.
- Nötr telefon tutuşu kalp merkezinin altında, ekran sağa ve sanal kılıç `270°` aşağı bakacak biçimde netleştirildi.
- AI testleri, test doubles ve kayıt oynatma girdilerinin Atakan'a ait olduğu mimari diyagramlarda belirtildi.
- Unity 6000.6.6f1 host projesi ve `com.gyroslash.enemydefense` yerel UPM paketi eklendi; çekirdek assembly `UnityEngine` referansı olmadan derlenir.
- Faz A0 sözleşme türleri eklendi: `AttackEvent`, `DefenseCommand`, `CombatResult`, `DefenseTimingConfig` ve ilgili enum'lar. Geçersiz değerler oluşturma anında reddedilir.
- Sekiz sektör merkezinden `Started → Active → Ended|Cancelled` dizisi üreten `FakeAttackSource` test double'ı ve 52 Edit Mode testi eklendi.
- Faz A2: Temel savunma kararı eklendi. `SectorClassifier` açıyı sekiz sektöre çevirir; `DefenseMapping` ADR-0003 tablosunu tutar; `DirectDefenseStrategy` komut üretir; `DefenseCoordinator` ADR-0009 kurallarını uygular.
- Faz A1: Unity'den bağımsız `EnemyDefenseFsm` eklendi. Zamanı `IClock` üzerinden alır, bitiş anlarını state girişinden hesaplar, büyük zaman atlamalarında geçişleri kendi bitiş anlarında zincirler ve her geçişi nedeniyle `Transitioned` olayında yayımlar. `FakeClock` ve 64 yeni FSM testi eklendi (toplam 116).

### Changed

- plan-v2 K7: [ADR-0012](docs/adr/0012-attack-detector-ownership.md) geçersiz (Superseded); Attack Detector artık Yiğit'te. Faz AD kapsam dışıdır.
- Merkezi `plans` belgeleriyle açı, olay ve FSM sözleşmeleri harmanlandı:
  `AttackDetector` sürekli `incomingAngle` üretir; AI sekiz geliş sektörünü
  `GuardLeft`, `GuardRight`, `GuardUp` veya `Dodge` eylemine çevirir.
- FSM; `Inactive`, `Observing`, `Reacting`, `Guarding`, `Dodging`, `Recovering`
  ve `KnockedOut` durumlarıyla güncellendi.
- `RoundActive` birleşik state'i geri getirildi; tur bitişi veya bağlantı kopması tüm savunma state'lerini güvenli biçimde keser.
- FSM geçişleri `DefenseCommand`, `CombatResult` ve blok penceresi süresiyle tutarlı hale getirildi.
- FSM diyagramı ADR-0009 ile hizalandı: `health = 0` yerine `EnemyKnockedOut`; `Reacting` saldırı bitince toparlanır; `Dodging` yalnızca süre dolunca veya `Hit` ile biter; süreler `Ms` alan adlarıyla gösterilir.
- Mimari akış şeması güncellendi: `PlayerPatternTracker`, `Animator Adapter`, tur sıfırlama döngüsü ve alt sistem sınırları (`Mobil`, `Unity`, `AI`) şemaya eklendi; Mermaid yerleşim bozukluğu giderildi.

### Decisions

- [ADR-0001](docs/adr/0001-mvp-scope.md): MVP, 60 saniyelik ve savunma yapan tek düşmanlı skor deneyimi olarak sınırlandı.
- [ADR-0002](docs/adr/0002-single-defense-fsm.md): Tek savunma FSM'i ve değiştirilebilir karar stratejileri seçildi.
- [ADR-0003](docs/adr/0003-continuous-angle-eight-sectors.md): 360 derece geliş açısı sekiz geliş sektöründe korunurken savunma üç koruma yönü veya kaçınma eylemine ayrıldı.
- [ADR-0004](docs/adr/0004-rule-based-adaptation.md): MVP adaptasyonu için eğitilmiş model yerine tur içi örüntü takibi seçildi.
- [ADR-0005](docs/adr/0005-combat-data-contracts.md): Mobil giriş ile AI arasındaki `AttackEvent` ve `DefenseCommand` sözleşmeleri tanımlandı.
- [ADR-0006](docs/adr/0006-input-source-independence.md): Unity dövüş çekirdeğinin telefon bağlantısından bağımsız geliştirilebilmesi kararlaştırıldı.
- [ADR-0007](docs/adr/0007-enemy-defense-ownership-boundary.md): Atakan'ın sorumluluğu düşman savunma modülüyle sınırlandı.
- [ADR-0008](docs/adr/0008-motion-attack-round-lifecycle.md): Hareket koordinatı, saldırı kimliği ve tur otoritesi tanımlandı.
- [ADR-0003](docs/adr/0003-continuous-angle-eight-sectors.md) revizyonu: Savunma eylemleri düşmanın gövdesine göre tanımlandı; sekiz sektör için başlangıç eşleme tablosu eklendi (yalnızca `South` → `Dodge`).
- [ADR-0005](docs/adr/0005-combat-data-contracts.md) revizyonu: Süreler tamsayı milisaniye oldu; `DefenseCommand` içine `action` eklendi, `sector` → `incomingSector` oldu; `DefenseTimingConfig`, `CombatResult` ve `EnemyKnockedOut` tanımlandı. FSM can tutmaz.
- [ADR-0009](docs/adr/0009-event-handling-and-timing.md): Karar yalnızca `Started` evresinde verilir; meşgulken gelen saldırı savunmayı kesmez; FSM zamanı enjekte edilen monoton saatten alır.
- [ADR-0010](docs/adr/0010-unity-host-project-and-package.md): AI modülü Unity 6000.6.6f1 host projesinde yerel UPM paketi olarak geliştirilir ve Edit Mode testleriyle sınanır.
- Fake ve geç tepki basitlik için kaldırıldı (ADR-0009 ve ADR-0011 revizyonları): meşgulken başlayan saldırı hiçbir zaman savunulmaz; adaptasyon sıklık, sıra ve hasar sayaçlarıyla yapılır. Toplam test sayısı 171.
- [ADR-0012](docs/adr/0012-attack-detector-ownership.md): Attack Detector Atakan'ın modülüne alındı; Yiğit'in sınırı kılıç hareket örnekleri (x, y, z) oldu, formatı açık. ADR-0007/0008 buna göre revize edildi; faz rehberine Faz AD eklendi. Sınır netleşti: Yiğit her karede kılıç yön vektörünü ve jiroskoptan açısal hızı verir; eşikleri Detector uygular; zaman ve sıra Detector tarafından damgalanır.
- Saplama kapsamdan çıkarıldı: telefon konum izleyemediği için Yiğit tarafı saplamayı ayırt edemiyor. Bir gün önce eklenen ADR-0013 ve `AttackType` alanı kaldırıldı (git geçmişinde duruyor).
- [ADR-0006](docs/adr/0006-input-source-independence.md) revizyonu: Klavye/Inspector saldırı üreticisi kaldırıldı; oyuncu yalnızca telefon hareketiyle oynar, test kaynağı `FakeAttackSource`'tur.
- [ADR-0011](docs/adr/0011-predictive-round-adaptation.md) (Proposed): Adaptasyon sıklık, sıra ve hasar sayaçlarına genişletildi; tahmin hazırlık duruşu ve sınırlı tepki ödülü/cezası olarak kullanılır, savunma eylemi yine güncel saldırıdan seçilir.

## [0.0.0] - 2026-10-19

### Added

- Depo oluşturuldu.
