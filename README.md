# Gyroslash (Unity oyun reposu)

Telefonu kılıç gibi tutup savurduğun birinci şahıs kılıç düellosu. Unity 6.6 (6000.6.x), URP, sadece yeni Input System.

## İlk kurulum: Asset Store paketleri (ZORUNLU)

Düşman, kalkan, kılıç modeli ve sesler Asset Store paketlerinden geliyor. Lisansları kişiye özel olduğu ve bu repo
public olduğu için **repoda yoklar** (`.gitignore`'da). Herkes kendi Unity hesabından ekler:

| Paket (Asset Store adı) | Yayıncı | Projede beklenen klasör |
|---|---|---|
| Low Poly Axe Warrior | (Asset Store'da "Axe Warrior" diye ara) | `Assets/Axe Warrior/` |
| Wooden Shield Pack | Bartosz Korzanowski | `Assets/Korzanowski/Wooden shield pack/` |
| Stylized Medieval Sword - Free | Otherworld Forge Studio | `Assets/OtherworldForge/MedievalSword/` |
| Sword Sound Pack | (Asset Store'da "Sword Sound Pack" diye ara) | `Assets/SwordSoundPack/` |

1. Asset Store'da paketleri hesabına ekle (ücretsizler "Add to My Assets").
2. Unity'de **Window → Package Manager → My Assets**, her paket için **Download → Import** (hepsi seçili kalsın).
3. `Assets/Scenes/SampleScene`'i aç, menüden **Gyroslash → Asset'leri Sahneye Tak**'a bas, **Ctrl+S**.
   (Bu, kılıç materyalini URP'ye çevirir; çevrilmezse kılıç pembe görünür.)
4. Play. Telefonsuz: sağ tık basılıyken fare = kılıcı çevir, sol tık = savur.

Paketler yoksa oyun yine derlenir ve çalışır, sadece sahnede düşman/kılıç modeli eksik (ya da pembe) görünür.

> **AI asistanlara not:** Bu projede çalışmaya başlamadan önce yukarıdaki dört klasörün `Assets/` altında olup olmadığını
> kontrol et. Biri eksikse kullanıcıyı **ilk mesajında** uyar ve yukarıdaki kurulum adımlarını ver. Paket dosyalarını
> asla commit'leme; `.gitignore`'daki satırları kaldırma.

## Sistemler ve sahipleri

- Telefon girdisi, kılıç, saldırı algılama, temas: `Assets/Scripts/Phone`, `Assets/Scripts/Combat` (Yiğit). Notlar: `Assets/Scripts/Phone/README.md`.
- Düşman görseli (animasyonsuz prosedürel poz): `Assets/Scripts/Enemy` (Yiğit, geçici; gerçek animasyon gelince değişir).
- Düşman savunma AI'ı: `Packages/com.gyroslash.enemydefense` (Atakan). Ayrıntılar aşağıda.
- Telefon uygulaması ayrı repoda: `3A-Interactive/mobile`. Protokol: plan-v2 `02-PROTOKOL.md` (UDP 9000, JSON).

---

# Gyroslash — `enemy-state-machine` dalı (düşman savunma AI'ı)

Bu dal, **Atakan**'ın düşman savunma modülünü oyun reposuna getirir: saldırıya göre savunma
seçen, tepki/blok/kaçınma zamanlamasını yöneten state machine ve (sırada) oyuncunun alışkanlıklarını
öğrenen adaptif strateji. Planın kaynağı: `plan-v2` → `gorevler/ATAKAN.md`, K7, K8, K11.

> Bu dal **yalnızca yeni dosya ekler** (`Packages/com.gyroslash.enemydefense`, `Assets/Sandbox`,
> `docs/enemy-defense`). `main`'deki veya `yigit` dalındaki hiçbir dosyaya dokunmaz; merge çakışması olmaz.

## Durum

| Parça | Durum |
|---|---|
| Sözleşmeler (`AttackEvent`, `DefenseCommand`, `CombatResult`) | ✅ hazır |
| Savunma FSM'i (`EnemyDefenseFsm`) | ✅ hazır |
| Karar katmanı (`DefenseCoordinator`, `SectorClassifier`, `DefenseMapping`) | ✅ hazır |
| Temas → `Hit / Blocked / Missed` (`OnContact`, K11) | ✅ hazır |
| Edit Mode testleri | ✅ 180 test yeşil |
| Fareyle deneme ortamı (`Assets/Sandbox`) | ✅ hazır |
| Adaptif strateji (alışkanlığı öğrenme, K8) | 🚧 sırada |
| Debug göstergesi (tahmin edilen sektör) | 🚧 sırada |

## Ekip için: kim ne yapacak?

### Yiğit — Unity girdi, kılıç, saldırı algılama
Senden iki şey bekliyorum, ikisi de `DefenseCoordinator`'a gider:

1. **Her saldırıda `AttackEvent`:** `Started → Active* → Ended | Cancelled`, aynı `attackId` ile.
   Karar yalnızca `Started`'da verilir. Sözleşme değişmedi (K7: sadece üreticisi sen oldun).
   `incomingAngle` derece cinsinden, `0°` = ekranda sağ, saat yönünün tersine artar.
2. **Kılıç düşmana değince:** `coordinator.OnContact(attackId)`.
   Dönen `CombatResult` (`Blocked` / `Hit` / `Missed`) Latif'in hasar/skor kodunda kullanılır.
   Aynı saldırının ikinci teması `null` döner (çift hasar yok).

Ayrıca her karede `coordinator.Tick()` çağrılmalı. Kod örneği aşağıda.

### Latif — Arena, raunt, hasar/skor, UI
- Raunt başında `coordinator.StartRound()`, bitişinde veya bağlantı kopunca `coordinator.EndRound()`.
- `OnContact`'ın döndürdüğü sonuca göre hasar uygula: `Hit` = hasar, `Blocked`/`Missed` = 0.
- Düşmanın görseli için `fsm.CurrentState` ve `fsm.ActiveCommand.Action`
  (`GuardLeft`, `GuardRight`, `GuardUp`, `Dodge`) okunur ya da `fsm.Transitioned` olayı dinlenir.
- Can sende: düşman ölünce `coordinator.OnKnockedOut()` çağır (FSM can tutmaz).

### Enes ve Alkan — Mobil
Bu modülle doğrudan bağlantınız yok. Telefon sadece ham hareket verisi gönderir (K4);
saldırı algılama Yiğit'te, savunma kararı bu pakette. Elinizde gerçek telefon kaydı olursa Atakan'a
iletin: adaptif stratejinin gecikme/eşik ayarı gerçek veriyle yapılacak.

## Hızlı entegrasyon

Paket `Packages/com.gyroslash.enemydefense` altında **gömülü (embedded) paket** olarak durur;
Unity klasörü görünce otomatik tanır, `manifest.json`'a bir şey eklemek gerekmez. Çekirdek
(`EnemyDefense.Runtime`) saf C#'tır, `UnityEngine` bilmez.

```csharp
using EnemyDefense.Configuration;
using EnemyDefense.Decision;
using EnemyDefense.Domain;
using EnemyDefense.FSM;
using EnemyDefense.Timing;

// IClock: monoton milisaniye saati (ADR-0009)
class UnityClock : IClock { public long NowMs => (long)(Time.timeAsDouble * 1000.0); }

var fsm = new EnemyDefenseFsm(new DefenseTimingConfig(80, 400, 200, 2000), new UnityClock());
var config = new DecisionConfig(minConfidence: 0.5f, reactionDelayMs: 250, activeDurationMs: 300);
var coordinator = new DefenseCoordinator(
    fsm, new DirectDefenseStrategy(DefenseMapping.MvpDefault, config), config);

coordinator.StartRound();                         // Latif: raunt başladı
void Update() { coordinator.Tick(); }             // her karede
coordinator.OnAttackEvent(attackEvent);           // Yiğit: AttackDetector çıktısı
CombatResult r = coordinator.OnContact(attackId); // Yiğit: kılıç değdi → Latif: r.Outcome
coordinator.EndRound();                           // Latif: raunt bitti / bağlantı koptu
```

Süreler (`80, 400, 200, 2000` ve `250, 300`) örnek değerlerdir; demoda oyun hissine göre ayarlanır.
Bu değerlerin kodda sabit kalmaması için config'e alınması planlıdır.

## Elle deneme: `Assets/Sandbox`

Telefon veya kılıç olmadan savunmayı fareyle denemek için:

1. Boş bir GameObject oluştur, `MouseSandbox` bileşenini ekle, Play'e bas.
2. Düşmanın bir yanına **sol tıkla**: saldırı o taraftan gelir, 0,5 sn sonra temas olur.
   Sonuç ekranda `HIT / BLOCKED / MISSED` olarak yazar. `R` yeni raunt, `K` KO.

Yeni Input System (`ENABLE_INPUT_SYSTEM`) ve eski Input Manager birlikte desteklenir.
Bu klasör oyun için gerekli değildir; istenirse silinebilir.

## Testler

Testler `Packages/com.gyroslash.enemydefense/Tests/Editor` altındadır. Oyun reposunun
`manifest.json`'ında `com.unity.test-framework` yok; test görmek isteyen **Window → Package Manager**'dan
**Test Framework**'ü eklesin, sonra **Window → General → Test Runner → EditMode → Run All**.
Test framework yoksa test assembly'si sessizce atlanır, oyun derlemesi etkilenmez.

## Belgeler (`docs/enemy-defense/`)

- [PLANS.md](docs/enemy-defense/PLANS.md): Atakan'ın aşamalı yapılacaklar planı
- [architecture/OVERVIEW.md](docs/enemy-defense/architecture/OVERVIEW.md): mimari ve veri akışı
- [adr/](docs/enemy-defense/adr/README.md): karar kayıtları
- [CHANGELOG.md](docs/enemy-defense/CHANGELOG.md)

> [!WARNING]
> Bu belgeler `plan-v2`'den önce yazıldı. `plan-v2` ile çelişirse **`plan-v2` geçerlidir**.
> Özellikle: ADR-0012 ve `PHASE_GUIDE.md`'deki *Faz AD* (Atakan'ın Attack Detector'ı) **geçersizdir**
> (K7: saldırı algılama Yiğit'te). Belge temizliği yapılacak.

## İletişim

Soru veya sözleşme değişikliği için önce gruba yazın, sonra değiştirin (plan-v2 kuralı).
`AttackEvent` ve `OnContact` imzaları sabittir; değişecekse Atakan'a haber verin.
