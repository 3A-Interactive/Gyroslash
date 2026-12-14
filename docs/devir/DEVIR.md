# Gyroslash: raunt, HUD ve duraklatma menüsü devri

Tarih: 2026-12-14. Güncelleyen: Antigravity (Latif ile). Dil: Türkçe.

Bu dosyayı baştan sona oku, sonra `README.md`, `AGENTS.md` ve `docs/enemy-defense/` içinden yalnız ihtiyacın olanı aç. Bütün repoyu tarama.

## Görev sözleşmesi

**Kimlik ve amaç.** Gyroslash: telefonu kılıç gibi tutup savurduğun birinci şahıs düello oyunu (Unity 6000.6.10f1, URP, yeni Input System). Latif'in payı: arena, raunt, hasar/skor ve arayüz. Düşman savunma AI'ı Atakan'ın, telefon girdisi ve saldırı algılama Yiğit'in.

**Beklenen sonuç.** Oynanabilir, eğlenceli bir süreli raunt: can barı, puan, kombo, süre, açıya göre vuruş yazıları, raunt sonu, ESC menüsü; ardından ana menü, ses ve ses ayarı.

**İlgili kaynaklar.**
- `Assets/Scripts/Round/RoundModel.cs`: süre, düşman canı, skor, kombo, savuşturma (`Parries`) mantığı. Unity'den bağımsız düz C#.
- `Assets/Scripts/Round/RoundManager.cs`: modeli savunma paketine ve savuşturma/saldırı bileşenlerine bağlar. `StartNewGame()`, `Restart()`, `NextRound()`, `ReturnToMenu()` akışlarını yönetir.
- `Assets/Scripts/Round/RoundHud.cs`: sprite tabanlı HUD (`name_banner`, ayrı `ribbon_gold` raunt etiketi, kilit uyarısı, savuşturma uyarısı + zaman çubuğu, raunt sonu paneli).
- `Assets/Scripts/Round/MainMenu.cs`: asimetrik ana menü, kayıtlı durum/kariyer parşömeni (`end_panel`), ayarlar ve nasıl oynanır çekmeceleri.
- `Assets/Scripts/Round/PauseMenu.cs`, `MenuButton.cs`, `VolumeControl.cs`: dikey 9-slice ESC duraklatma menüsü ve pirinç-altın ses kontrolü.
- `Assets/Scripts/Round/CombatInputGate.cs`: menü/duraklatma/raunt-sonu sırasında `AttackDetector` ve `FakePhone` girişini keser, sol tık bırakılıp 2 temiz kare geçmeden açmaz.
- `Assets/Scripts/Round/ArenaCameraDirector.cs`: ana menüde yüksek çapraz `MenuCamera` yörüngesi, oyuna girişte 1,75 sn Bezier alçalma ve `Main Camera`'ya geçiş.
- `Assets/Scripts/Round/ColosseumBuilder.cs` & `ArenaEnvironment.cs`: prosedürel 3B Kolezyum (kademeli tribün, revaklar, imparator locası, demir kapı, gökyüzü, dağ silüeti), normal map'li dokular, kömürlü mangallar, meşaleler, proplar, bake edilmiş seyirciler ve parçacıklar.
- `Assets/Scripts/Round/SwingJudge.cs` & `SwordSlashFx.cs`: dairesel savurma/spam filtresi, geniş/güçlü kesik ve 3 yön gard kırma bonusu; altın-çelik kılıç izi ve blok geri tepmesi.
- `Assets/Scripts/Round/EnemyCombatTelegraph.cs`: düşman öngörü (`AnticipatedAction`) kalkan ipucu ve telegraphed karşı saldırı / savuşturma (parry) durum makinesi.
- `Assets/Scripts/Round/RoundAudio.cs`, `GamePreferences.cs`, `AudioPreferences.cs`, `HudStyle.cs`: `PlayerPrefs` ayarları/rekorlar, Türkçe uyumlu `EBGaramond-Bold.ttf` yazı tipi ve `earshot` ile üretilmiş 11 WAV ses efekti/ortam sesi (`Assets/Resources/Hud/Audio/`).
- `Assets/Scripts/Editor/PhoneTestSceneSetup.cs`: menü komutu "Gyroslash → Telefon Test Sahnesini Kur". Tüm `Round/` bileşenlerini `PhoneSystems` nesnesine ekler (`RoundManager.Awake()` içinde de otomatik sağlanır).
- `Assets/Scripts/Editor/HudSpriteImporter.cs`: `Assets/Resources/Hud/*.png` için sprite import ayarı.
- `Assets/Resources/Hud/`: 22 HUD sprite'ı, özel `logo_gyroslash.png` amblemi, `Fonts/EBGaramond-Bold.ttf` (SIL OFL) ve `Audio/*.wav`.
- Dokunma: `Packages/com.gyroslash.enemydefense/` (Atakan'ın paketi, tek kaynak bu repo, yalnız Atakan değiştirir) ve Yiğit'in `Assets/Scripts/Combat`, `Phone`, `Enemy` klasörleri. Gerekirse okur, olay ve genel alanlardan yararlanırsın.

**Okuma-yazma sınırı.** `Assets/Scripts/Round/`, `Assets/Resources/Hud/`, `docs/devir/` serbest. Yiğit ve Atakan'ın klasörlerini değiştirme. Asset Store paket klasörlerini (`Axe Warrior`, `Korzanowski`, `OtherworldForge`, `SwordSoundPack`) commit'leme (`.gitignore`'da). `.codex/` klasörü bu çalışmanın değil, ekleme.

**Kabul ölçütü ve doğrulama.**
1. `docs/devir/compile-check.sh` "DERLEME TEMİZ" demeli (Unity açık olmadan çalışır, Unity'nin kendi Roslyn derleyicisini kullanır).
2. Unity'de Play: `Logs/Editor.log` içinde `RoundManager` satırları var, kırmızı hata yok. Kullanıcı (Latif) Unity'yi açıp dener, sen Unity'yi çalıştıramazsın. Görsel doğrulamayı ondan iste.
3. Değişiklikten sonra "çalışıyor" deme: neyi doğruladığını (derleme mi, mantık testi mi, kullanıcı Play denemesi mi) ayrı ayrı yaz.

**Bağımlılık.** Unity Editor `~/Unity/Hub/Editor/6000.6.10f1`. Unity MCP (`http://127.0.0.1:8080/mcp`) yalnız Unity'de "Window → MCP for Unity → Start Server" basılıyken çalışır. Antigravity'de MCP tanımlı değil, ona güvenme.

**Dönüş biçimi.** Her teslimde: durum (tamamlandı / kısmi / engelli), değişen dosyalar, yapılan doğrulama ve sonucu, kalan belirsizlik.

## Teslim durumu: neredeyse tamam

**Yapıldı ve Unity Play'de doğrulandı (Latif).**
- HUD yerleşimi, `EBGaramond-Bold` Türkçe karakter desteği, raunt döngüsü, raunt sonu butonları ve yeni rekor akışı.
- `MainMenu` (özel logo, ayarlar/kayıt/zorluk/süre) + `PauseMenu` + `CombatInputGate` (menü tıklamalarında hayalet vuruş engeli).
- `ArenaCameraDirector` (uzak çapraz menü kamerası + 1,75 sn sinematik iniş).
- `ColosseumBuilder` & `ArenaEnvironment` (3B arena, bake edilmiş titreşimsiz seyirciler, mangal alevleri, meşaleler, proplar).
- `SwingJudge` & `SwordSlashFx` (daire/spam savuşturma filtresi, Güçlü Kesik, Gard Kırıldı, kılıç izi).

**Yapıldı ve derleme/mantık olarak doğrulandı (Unity Play kontrolü bekleniyor).**
- `EnemyCombatTelegraph.cs` + `RoundModel` / `RoundManager` / `RoundHud` / `RoundAudio` / `ArenaEnvironment` savuşturma (parry) ve öngörü (telegraph) entegrasyonu + 3 `earshot` savuşturma sesi (`parry_warn`, `parry_success`, `parry_fail`).
- `docs/devir/compile-check.sh`: `DERLEME TEMİZ`.
- Bağımsız `RoundModelTests`: `49/49` geçti.
- `grep -nE '//|/\*' Assets/Scripts/Round/*.cs`: `NO_COMMENTS`.

**Temizlik.**
- Kullanılmayan `LiberationSerif-Bold.ttf` (ve lisansı/`.meta`) ile `~/Belgeler/gyroslash-tema-onizleme/` temizlendi.
- Tüm değişiklikler `feature/round-hud` dalında commitlendi; Asset Store klasörleri, `Packages/`, `UniversalRenderPipelineGlobalSettings.asset` ve `.codex/` hariç tutuldu.

## Yapılacaklar (kalan tek kontrol)

1. **Unity Play'de Savuşturma ve Öngörü testi (Latif):**
   - İstersen `Gyroslash → Telefon Test Sahnesini Kur` çalıştırıp `Ctrl+S` ile yeni bileşeni sahneye kaydet (`RoundManager.Awake()` de çalışma anında otomatik ekler).
   - Play'de 2 kez bloklandıktan veya ~15 sn aktif savaştan sonra düşmanın sağ balta kolunun altın küreyle parlayarak açılıp `"KARŞI SALDIRI (...) — SAVUR!"` uyarısını verdiğini, savurunca `"Savuşturma! +300"` + tökezleme, kaçırınca `"Darbe yedin! -3 sn"` cezası geldiğini doğrula.
   - `Observing` anlarında düşman kalkanının beklenen yöne (`AnticipatedAction`) hafifçe kaydığını kontrol et.
2. **Ekip değerlendirmesi:** Dilersen bu dalı `main`'e merge etmeden önce gerçek telefonla (`PhoneReceiver`) bir kez dene.

## Kararlar ve gerekçeleri

- **Süreli raunt ve puan, oyuncu canı yok.** Düşman saldırmıyor (FSM yalnız savunma). Oyuncu canı eklemek yeni bir saldırı sistemi ve Atakan'ın paketiyle konuşmayı gerektirir. Kullanıcı bunu net onaylamadı, ama itiraz da etmedi. Sorulursa tekrar teyit et.
- **Skor:** her Hit için 100 çarpı kombo (en çok 5), düşürmede +500. Blocked ve Missed komboyu sıfırlar. Düşman 5 Hit'te düşer (her Hit 20 hasar).
- **Kamera sarsıntısı ve hit-stop yok.** `AttackDetector` açı hesabında kamerayı referans alıyor (sarsarsan yön bozulur). `Time.timeScale` değişimi, `Time.timeAsDouble` kullanan savunma FSM'i ile gerçek zamanlı `Stopwatch` kullanan algılayıcı arasında kayma yaratır. Sarsıntı yalnız HUD'a uygulanıyor.
- **Duraklatma:** `Time.timeScale = 0`, `AudioListener.pause = true`, ayrıca `AttackDetector` kapatılıyor (menüde fareyle savuruş algılanmasın).
- **Vuruş yazısı yönü:** "saldırının geldiği taraf" (`IncomingAngle`). "Kılıcın gittiği yön" istenirse `RoundHud.OnAttack` içinde `IncomingAngle` yerine `SwingAngle` kullan.
- **Tema:** kullanıcı GPT'nin ürettiği "parşömen, şerit, deri kayış, pirinç madalyon, mühür" konseptini seçti. Liquid Glass web siteleri içindi, oyun HUD'unda istenmedi. Şablon veya "yapay zekâ çıktısı" görünümünü beğenmiyor.
- **Can barı:** ana bar anında düşer, arkasında aynı boyutta ikinci katman yavaşça yetişir. Ayrı bir şerit olarak altında değil.

## Tuzaklar

- **Play sürerken betik değiştirme.** Unity "Recompile And Continue Playing" ile oyun açıkken betikleri yeniden yükler, `Model` ve `Coordinator` gibi seri hale gelmeyen alanlar sıfırlanır ve her karede `NullReferenceException` yağar. Çözüm: Play'i durdur, Console'u temizle, yeniden Play. Kalıcı çözüm: Unity'de **Edit → Preferences → General → Script Changes While Playing → Recompile After Finished Playing**. Kod hatası değildir.
- Unity açıkken `Library`, sahne ve `.meta` dosyaları Unity tarafından değişir. `git status`'taki `UniversalRenderPipelineGlobalSettings.asset`, `packages-lock.json` değişiklikleri Unity'nin kendisidir.
- Unity 6.6 günlüğü: `Logs/Editor.log`.
- Yazı tipi dosya adları `Resources.Load` ile yüklenir: `Resources/Hud/Fonts/EBGaramond-Bold`, uzantısız.
- Menü komutu "Gyroslash → Asset'leri Sahneye Tak" tekrar çalıştırılabilir, ama sahne açıkken (`SampleScene`, başlık "Untitled" değil) çalıştır, sonra Ctrl+S.
- `RoundHud` Canvas'ı kodla kurar. Inspector'da değer ayarı beklenmez, sabitler kodda.
- Sprite parçaları düşük çözünürlüklü (en geniş 385 px) ve yaklaşık 2 kat büyütülüyor, kenarlar yumuşak görünebilir. Beğenilmezse aynı dosya adlarıyla daha büyük çizim iste, kod değişmez (yerleşim oranlarla tutuluyor, yalnız sağlık çerçevesinin iç boşluğu `HoleXMin/XMax/YMin/YMax` sabitleriyle).

## Komutlar

```bash
docs/devir/compile-check.sh
git status --short
grep -a '\[RoundManager\]' Logs/Editor.log | tail
grep -a -E 'Exception|error CS' Logs/Editor.log | tail
```

## Kullanıcının çalışma kuralları

- Türkçe yaz. Dolgu cümlesi yok.
- Kodda yorum yazma. Anlamı adlandırma ve yapıyla ver, gerekçeyi commit mesajına yaz.
- Önce düşün, varsayımını söyle, birden çok okuma varsa sor. İstenmeyen özellik, soyutlama veya ayar ekleme. Yalnızca görevin gerektirdiğini değiştir, çevredeki kodun biçimine uy. İlgisiz sorunları düzeltme, söyle.
- Başarı ölçütünü baştan belirle, çalıştır ve neyin geçtiğini, kaldığını, kontrol edilmediğini raporla.
- Commit mesajı Conventional Commits: `tür(kapsam): kısa buyruk cümlesi`, türler feat, fix, docs, refactor, test, chore. Commit yalnızca kullanıcı isterse.
- İndirme, hesap oluşturma, dış servise gönderme gibi geri dönüşü zor işlerde önce sor.
- "Daha iyi yol varsa uygulamadan önce öner, karar kullanıcıda."

## Commit durumu

Değişiklikler `feature/round-hud` dalında commitlendi (`Assets/Scripts/Round`, `Assets/Resources`, `PhoneTestSceneSetup.cs`, `HudSpriteImporter.cs`, `SampleScene.unity`, `docs/devir`). `Packages/manifest.json`, `Packages/packages-lock.json`, `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset` ve `.codex/` dokunulmadan çalışma ağacında hariç tutuldu.

## Gemini'ye toplu parça promptu (ana menü ve ses için)

Mevcut parça sayfasını ve beğenilen konsept görselini yükleyerek ver. Çıktıyı sen kes, düz magenta zemin şeffafa çevrilir.

```text
Attached are the HUD concept I love and the asset sheet of its pieces. Create ONE new asset sheet with additional pieces in EXACTLY the same style, materials, palette, outline softness and lighting (soft light from top-left).

Rules:
- Flat pure magenta (#FF00FF) background, no gradient, no glow or shadow bleeding onto it. Nothing overlapping, generous spacing.
- NO text, numbers or letters on any element, except the logo in item 1.
- 9-slice friendly: ornaments only at corners or ends, plain straight middle.
- Straight-on, symmetrical, no perspective. At least 2048 px on the long side.

Pieces:
1. Game logo "Gyroslash": hand-lettered medieval serif style on a parchment banner with a crossed sword and shield emblem above it. Letters must be exact and fully legible.
2. Volume slider: long empty track (brass-trimmed, dark inner groove), a separate filled-part strip (warm gold), and a separate round knob handle (brass with leather band).
3. On/off toggle: two states side by side, off (dark, knob left) and on (gold, knob right), brass-trimmed.
4. Large parchment menu panel for the main menu with brass corners and flourishes, empty.
5. Four tall menu button shapes (normal, hovered, pressed, disabled), empty, parchment and brass.
6. Small round icon buttons, empty: sound on (speaker) and sound off (speaker with a cross), plus a small gear icon.

After the sheet, list the hex codes of the main colors used.
```

## Kaynak not

`~/Belgeler/gyroslash-tema-onizleme/` eski tema seçimi dosyaları temizlenmiştir.
