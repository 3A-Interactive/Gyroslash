# Düşman Savunma Modülü — Mimari Genel Bakış

> Modülün ilk tasarım belgesi. Güncel yapı: [docs/ARCHITECTURE.md](../../ARCHITECTURE.md). Attack Detector sonradan oyun tarafına
> geçti ([K7](../../DECISIONS.md)); 60 saniyelik tur da kalktı.

Bu belge Atakan'ın geliştireceği modülün iç yapısını ve dış sistemlerle sınırını
tanımlar. Telefon, sensör, kılıç, animasyon, hasar ve tur sistemlerinin iç
uygulaması bu modülün kapsamında değildir.

## Modül sınırı

```mermaid
flowchart TB
    subgraph Mobil["Mobil Katman (Enes / Alkan)"]
        P[Telefon hareket verisi]
        B[Telefondaki Başlat / Bitir]
    end

    subgraph UnityCore["Unity Kılıç & Tur Otoritesi (Yiğit / Latif)"]
        M[Sword Motion Adapter]
        K[Ekrandaki kılıç hareketi]
        R[Round Manager]
    end

    subgraph AI["Düşman Savunma AI Modülü (Atakan)"]
        D[Attack Detector]
        Tracker[Player Pattern Tracker]
        Strategy[Defense Decision Strategy]
        FSM[Enemy Defense FSM]
        TestSrc["AI Tests / Test Doubles / Replay Input"]

        Tracker -->|Örüntü Profili| Strategy
        Strategy -->|DefenseCommand| FSM
    end

    subgraph UnityCombat["Unity Çözümleme & Görsel (Yiğit / Latif)"]
        C[Combat Resolver]
        Y[Animator Adapter]
    end

    %% Tur yaşam döngüsü
    B -->|StartRequested / StopRequested| R
    R -->|RoundStarted / RoundEnded| FSM
    R -->|Tur Sıfırlama| Tracker

    %% Saldırı hattı
    P --> M --> K -->|Kılıç yönü + açısal hız| D
    D -->|AttackEvent| Tracker
    D -->|AttackEvent| Strategy
    TestSrc -.->|Sahte AttackEvent| Strategy
    TestSrc -.->|Sahte AttackEvent| Tracker

    %% Savunma ve görsel çıktı
    FSM -->|State ve block window| C
    FSM -->|State ve savunma eylemi| Y
    C -->|CombatResult: Blocked / Hit / Missed| FSM
    C -.->|Tamamlanan saldırı sonucu| Tracker
```

Modülün iç akışı:

```text
AttackEvent → PlayerPatternTracker → DefenseDecisionStrategy
                                         ↓
                                  EnemyDefenseFSM
```

## Atakan'ın bileşenleri

### Attack Detector

Yiğit'in her karede verdiği kılıç yönü ve açısal hızdan savuruşları çıkarır: başlangıç/bitiş
eşikleri, `attackId`, saldırı evreleri, açı, hız ve güven. (ADR-0012)

### Player Pattern Tracker

Mevcut turdaki tamamlanmış ve benzersiz saldırılardan sekiz sektörlü eğilim ve
profil güveni üretir. Ham sensör paketlerini yorumlamaz.

### Defense Decision Strategy

`AttackEvent.incomingAngle` ile oyuncu örüntüsünü birleştirerek `DefenseCommand`
üretir. Sürekli geliş açısını sekiz `AttackDirectionSector` değerine, ardından
`GuardLeft`, `GuardRight`, `GuardUp` veya `Dodge` eylemine dönüştürür. Temel
strateji anlık saldırıyı; adaptif strateji geçmişi ikincil sinyal olarak kullanır.
Animasyon oynatmaz ve blok sonucunu belirlemez.

### Enemy Defense FSM

`Inactive`, `Observing`, `Reacting`, `Guarding`, `Dodging`, `Recovering` ve
`KnockedOut` durumlarıyla savunmanın yaşam döngüsünü yönetir. Animator Controller
ayrıntılarını bilmez.

## Harici bağımlılıklar

| Harici sistem | Sağlaması gereken | Beklenen ekip |
|---|---|---|
| Sword Motion Adapter | Her karede kılıç yönü ve açısal hız (ADR-0012) | Yiğit |
| Round Manager | Tur olayları | Yiğit ve Latif |
| Combat Resolver | `Blocked`, `Hit`, `Missed` | Yiğit ve Latif |
| Animator Adapter | State/sektöre uygun görsel | Yiğit ve Latif |
| Connection State | Bağlantı durumu | Enes |

Atakan bu sistemler yerine test doubles kullanır. Gerçek uygulamalar hazır olduğunda
savunma modülünün iç karar kodu değiştirilmeden bağlanmalıdır.

Telefon `AttackEvent` veya çarpışma sonucu üretmez. Telefon hareket paketini sağlar;
`attackId` hareket saldırı eşiğini geçtiğinde PC tarafındaki `Attack Detector`
tarafından oluşturulur. Tur butonları da istek üretir; yetkili `Round Manager`
kesinleşmiş `RoundStarted` ve `RoundEnded` olaylarını yayımlar.

## Behavior ve FSM ilişkisi

Strategy, **hangi savunmanın seçileceğine** karar verir. FSM, **seçilen savunmanın
nasıl ve ne zaman uygulanacağını** yönetir.

```text
AdaptiveDefenseStrategy
  "Üst-sol sektörü için 220 ms sonra savun"
                       ↓
DefenseCommand
                       ↓
EnemyDefenseFSM
  Observing → Reacting → Guarding/Dodging → Recovering
```

Farklı behavior'lar farklı FSM'ler değildir; aynı FSM'e farklı komut üreten
stratejilerdir.

## Değişmezler

- Aynı `attackId` savunmayı iki kez başlatamaz.
- Aynı anda yalnızca bir güncel state vardır.
- `Guarding` olmadan aktif blok penceresi açılamaz.
- Tur dışında yeni savunma başlamaz.
- Adaptasyon kapatılsa da temel savunma çalışır.
- Savunma modülü hasar veya başarılı blok ilan etmez.

## Önerilen kod sınırları

Kod `Packages/com.gyroslash.enemydefense` yerel UPM paketindedir (ADR-0010).
İşaretli (✓) klasörler mevcuttur; diğerleri ilgili fazda eklenecek önerilerdir:

```text
Runtime/                       EnemyDefense.Runtime (UnityEngine referansı kapalı)
  Domain/        ✓ AttackEvent, AttackPhase, AttackDirectionSector, DefenseAction,
                   DefenseCommand, CombatResult, CombatOutcome
  Configuration/ ✓ DefenseTimingConfig
  Timing/        ✓ IClock
  FSM/           ✓ EnemyDefenseFsm, DefenseState, TransitionReason, StateTransition (A1)
  Detection/       AttackDetector (AD)
  Decision/      ✓ SectorClassifier, DefenseMapping, DirectDefenseStrategy, DefenseCoordinator (A2)
                   AdaptiveDefenseStrategy (A5)
  Adaptation/      PlayerPatternTracker (A4)
Integration/                   Unity bileşenleri; ayrı, UnityEngine kullanan assembly (A3)
Tests/Editor/    ✓ Edit Mode testleri ve test doubles (FakeAttackSource, FakeClock)
```

`Tests/EditMode` ve test doubles Atakan'ın sorumluluğundadır. Bunlar Unity Test
Framework ile çalışır; Yiğit/Latif'in oyun sahnesi veya gerçek telefon bağlantısı
hazır olmadan AI çekirdeğini doğrular.
