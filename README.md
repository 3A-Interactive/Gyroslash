# Gyroslash (Unity oyun reposu)

Telefonu kılıç gibi tutup savurduğun birinci şahıs kılıç düellosu. Unity 6.6 (`6000.6.10f1`), URP, sadece yeni Input System.

## Gereksinimler

- **Unity:** `6000.6.10f1` (Unity 6.6, URP, yeni Input System). Unity paket bağımlılıkları `Packages/manifest.json` üzerinden otomatik yüklenir.
- **Git LFS:** `.gitattributes` ses, görsel, font ve 3B model dosyalarını Git LFS ile işaretler. `git diff` / `git checkout` sırasında `git-lfs: command not found` hatası almamak için sistemde kurulu olmalıdır:
  - macOS: `brew install git-lfs && git lfs install`
  - Windows / Linux: [git-lfs.com](https://git-lfs.com) üzerinden kurulum sonrası `git lfs install`

## İlk kurulum: Asset Store paketleri (ZORUNLU)

Düşman, kalkan, kılıç modeli ve sesler Asset Store paketlerinden geliyor. Lisansları kişiye özel olduğu ve bu repo
public olduğu için **repoda yoklar** (`.gitignore`'da). Herkes kendi Unity hesabından ekler:

| Paket (Asset Store adı) | Yayıncı | Projede beklenen klasör |
|---|---|---|
| Low Poly Axe Warrior | (Asset Store'da adıyla ara) | `Assets/Axe Warrior/` |
| Low poly 3D wooden shield pack | Korzanowski | `Assets/Korzanowski/Wooden shield pack/` |
| Stylized Medieval Sword - Free | Otherworld Forge Studio | `Assets/OtherworldForge/MedievalSword/` |
| SwordSoundPack | (Asset Store'da adıyla ara) | `Assets/SwordSoundPack/` |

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
- Arena görünümü: `Assets/Scripts/Round` içinde `ArenaEnvironment`, `ColosseumBuilder`, `ArenaProps`, `ArenaCrowd`. Doku ve materyaller `Assets/Resources/Arena` altında; hepsi `ArenaAssetBaker` ile koddan üretildi (dış asset yok). Renk/parlaklık için materyali elle değiştir; **Gyroslash → Arena Doku ve Materyallerini Üret** menüsü elle yapılan ayarların üstüne yazar.
- Düşman savunma AI'ı: `Packages/com.gyroslash.enemydefense` (Atakan). Ayrıntılar aşağıda.
- Hikâye (bölümler, dövüşler, sahneler, para, ekipman, görev, uyku, kayıt): `Assets/Scripts/Run/Story`. Metin ve sayılar `StoryContent` ile `Shop`'ta, kurallar `StoryGame`'de, kayıt `StorySession`'da, zorluk eğrisi `StoryPlan`'da.
- Dövüş kuralları (can, gard, kombo, yetenekler): `Assets/Scripts/Run`. Birim testleri `Assets/Tests/Editor`. Sahneye bağlayan `RoundManager`.
- Dövüş ekranı: `RoundHud` (düşman çubukları, ok, süre), `PlayerVitalsHud` (oyuncu çubukları), `FightMessageHud` (tek mesaj satırı). Dövüşte yeni yazı gerekiyorsa `FightMessageHud`'a ekle, ayrı panel açma; sıralama `UiLogic/MessageQueue`, öğretilen hareketler `UiLogic/FightLessons`.
- Ekranlar arası geçiş (menü, kasaba, dövüş, sonuç, ölüm, son): `GameFlow`. Sonuç ekranı `FightResultScreen`, yetenek seçimi `RewardScreen`.
- Kasaba (harita, han, demirci, falcı, bilek güreşi, çekiç oyunu): `Assets/Scripts/Town`. `TownScreen` ekranı yönetir ve `GameFlow` olaylarını dinler, `TownStage` 3B maketi, ışığı ve kamerayı tutar; model tamamen koddan kurulur. Fiyat, görev ve uyku kuralları burada değil, `StoryGame` içinde. Mini oyun kuralları `Assets/Scripts/UiLogic` altında (`ArmWrestle`, `ForgeRhythm`).
- Arayüz: `Assets/Scripts/Round` içinde `MainMenu`, `PauseMenu`, `SettingsPanel`, `RoundHud`. Telefon bağlama ve hizalama `PhoneSetupScreen`, menüde kılıçla seçim `SwordPointer`, ilk oyun eğitimi `TutorialScreen`. Ortak parçalar `UiKit`, arayüz ayarları `UiPreferences`. Sahnesiz kurallar `Assets/Scripts/UiLogic`, testleri `Assets/Tests/Ui`.
- Telefon uygulaması ayrı repoda: `3A-Interactive/mobile-v2`. Protokol: `docs/plan/02-PROTOKOL.md` (UDP 9000, JSON).

---
# Düşman Savunma AI'ı (`Packages/com.gyroslash.enemydefense` — Atakan)

Saldırıya göre savunma seçen, tepki/blok/kaçınma zamanlamasını yöneten FSM ve oyuncunun raunt içi
alışkanlıklarını öğrenen adaptif strateji. Plan kaynağı: `docs/plan/` → `gorevler/ATAKAN.md`, K7, K8, K11.

## Durum

| Parça | Durum |
|---|---|
| Sözleşmeler (`AttackEvent`, `DefenseCommand`, `CombatResult`) | ✅ hazır |
| Savunma FSM'i (`EnemyDefenseFsm`) | ✅ hazır |
| Karar katmanı (`DefenseCoordinator`, `SectorClassifier`, `DefenseMapping`) | ✅ hazır |
| Temas → `Hit / Blocked / Missed` (`OnContact`, K11) | ✅ hazır |
| Adaptif strateji (`AdaptiveDefenseStrategy`: sıklık + sıra + `Hit` hafızası + üssel sönümleme + rampa + ardışık sınır + ritim bozma) | ✅ hazır |
| Baskın Yön Kilidi (`LockedSector`: son 10'da 5 veya üst üste 4 → o yön %100 blok/dodge, yön değişince çözülür) | ✅ hazır |
| Simetrik + Opsiyonel Hıza Duyarlı `Dodge` (alt 3 sektör `225°/270°/315°` → `Dodge`; `dodgeSpeedThreshold` opsiyonel, varsayılan kapalı) | ✅ hazır |
| Ön-duruş ve debug sinyalleri (`AnticipatedSector`, `AnticipatedAction`, `LockedSector`, `LastPrediction`, `LastWasPrepared`) | ✅ hazır |
| `EnemyDefenseLink.cs` adaptif strateji bağlantısı (gerçek sahne ~20-150 ms ölçümüne göre) | ✅ hazır |
| Fareyle deneme ortamı (`Assets/Sandbox/MouseSandbox.cs`, `P` ayar paneli, `T` otomatik deney) | ✅ hazır |

## Ekip için notlar

### Yiğit — Unity girdi, kılıç, saldırı algılama
- `AttackEvent` ve `OnContact(attackId)` sözleşmeleri **değişmedi**.
- `EnemyDefenseLink.cs` artık `AdaptiveDefenseStrategy` kullanıyor (`useAdaptiveStrategy = true`; istersen Inspector'dan kapatıp eski `DirectDefenseStrategy`'ye dönebilirsin).
- Gerçek sahne ölçümüne (`~20-150 ms` savuruş) göre varsayılanlar: `guardRaiseDurationMs = 1`, normal `reactionDelayMs = 90` (`91 ms` → savuruşlar `Hit`), hazırlıklı/kilitli `preparedReactionDelayMs = 0` (`1 ms` blok / `0 ms` dodge → sol `<40 ms` dahil tüm yönler yakalanır). Inspector'dan ince ayar yapabilirsin.
- `AttackEvent.Speed` için `dodgeSpeedThreshold` desteği eklendi (varsayılan `0` = kapalı, çünkü `FakePhone` hep `0.90-0.97` hız üretiyor; gerçek telefonda hız aralığı ölçülünce Inspector'dan açılabilir).
- `DefenseMapping.MvpDefault` güncellendi: alt 3 sektör (`SouthWest`, `South`, `SouthEast`) artık `Dodge`, üst 3'lü `GuardUp`, sağ `GuardLeft`, sol `GuardRight`.

### Latif — Arena, raunt, hasar/skor, UI
- Raunt başında `Coordinator.StartRound()`, bitişinde veya bağlantı kopunca `Coordinator.EndRound()` çağır (tüm adaptif hafıza, kilit ve sayaçlar otomatik sıfırlanır).
- `EnemyDefenseLink.CombatResolved` olayından gelen sonuca göre hasar uygula: `Hit` = hasar, `Blocked`/`Missed` = `0`.
- Düşman görseli ve HUD için `EnemyDefenseLink.AdaptiveStrategy` üzerinden şu alanları doğrudan okuyabilirsin:
  - `AnticipatedSector` / `AnticipatedAction`: bir sonraki saldırı gelmeden önce düşmanın beklediği yön/eylem (hazırlık duruşu veya sunum HUD'u için).
  - `LockedSector`: oyuncu tek yönü spamladığında kilitlenen sektör (`null` değilse ekranda `"KİLİTLİ"` gösterilebilir).
  - `LastPrediction`, `LastPredictionShare`, `LastWasPrepared`, `LastRhythmBroken`.
- Can sende: düşman ölünce `Coordinator.OnKnockedOut()` çağır (FSM can tutmaz).

### Enes ve Alkan — Mobil
- Değişiklik yok; telefon sadece ham sensör verisi yollar (K4). Gerçek telefon kayıtlarıyla `EnemyDefenseLink`'teki `90 ms / 15 ms` ve `dodgeSpeedThreshold = 0.85` değerlerini birlikte ince ayar yapacağız.

## Elle deneme: `Assets/Sandbox`

Telefon veya kılıç olmadan adaptif AI'ı fareyle denemek için boş bir GameObject'e `MouseSandbox` ekle ve Play'e bas (`AutoStart = false`, oyun sahnelerini bozmaz):
- **Sol tık:** saldırı yönü | **`P`:** canlı ayar paneli | **`T`:** otomatik deney raporu | **`R`:** yeni raunt | **`K`:** KO.

## Testler

Testler `Packages/com.gyroslash.enemydefense/Tests/Editor` altındadır. Test görmek isteyen **Window → Package Manager**'dan **Test Framework**'ü ekleyip **Window → General → Test Runner → EditMode → Run All** çalıştırabilir.

### GitHub'da otomatik testler

`.github/workflows/unity-testleri.yml` her PR'da ve main'e her push'ta projeyi GitHub'ın sunucusunda Unity ile açar, derler ve
EditMode testlerini çalıştırır. Sadece doküman değişen PR'larda çalışmaz. Elle başlatmak için: **Actions → Unity testleri → Run workflow**.

**Settings → Secrets and variables → Actions** altında üç secret ister: `UNITY_LICENSE` (Windows'ta
`C:\ProgramData\Unity\Unity_lic.ulf` dosyasının içeriğinin tamamı), `UNITY_EMAIL` ve `UNITY_PASSWORD`. Bunları asla repoya ya da sohbete
yazma. Asset Store paketleri sunucuda olmadığı için testler onlarsız çalışır.
