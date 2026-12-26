# Telefon sistemi — notlar

- **FakePhone** (fareyle sanal telefon) gerçek telefon bağlanınca kendini otomatik kapatır. Oyunda **F2** ile tekrar açılır/kapanır. Sunumda telefon koparsa F2'ye bas, fareyle devam et.
- Kontroller: sağ tık basılıyken fare = kılıcı çevir, tekerlek = roll, **R** = yeniden ortala, **C** = FakePhone'dan recenter yolla, **F1** = debug kutusunu gizle.
- Sahne kurmak için: menü **Gyroslash → Telefon Test Sahnesini Kur**.
- Gerçek telefonla kılıç bir eksende ters dönerse sadece `PhoneOrientation.cs`'deki işaretler değişir.
- **Konum**: telefon ivme (`a`) yollarsa kılıç kısa hamleleri de takip eder. El durunca kılıç olduğu yerde kalır; ortaya ancak el hareket ettikçe döner. Yavaş (yaklaşık 1 saniyeden uzun) kol hareketi titremeden ayırt edilemediği için sayılmaz. Asıl kol hareketi yönelimden gelir: ön kol dirsekten dönüyor sayılır (`forearmLength`), bu yüzden kaymaz. İvme sadece bunun açıklamadığı ek hareketi verir ve çok hızlı dönüşte sayılmaz.
- **Savurma algılama**: bilek dönüşü ya da kolun kendi hızı (`AttackDetectorConfig.handSpeedWeight`), hangisi büyükse. Yanlış saldırı çoksa `startSpeed`i yükselt. Ayarlar `SwordController` → Konum başlığında; `trackPosition` kapatılırsa kılıç sadece döner. Bir eksende ters giderse `PhoneOrientation.AccelerationToUnityLocal`.
- Windows Güvenlik Duvarı ilk Play'de sorar: UDP 9000 için **izin ver**.

# Kılıç modları ve vuruş hissi

- **Solak**: Ayarlar → Kontroller → Kılıç Eli. Sadece kılıcın duruş yeri aynalanır, saldırı yönleri aynı kalır.
- **M** (ya da F4), duraklatma menüsü ya da Ayarlar'daki Kılıç Modu: **Birebir** (varsayılan, kılıç hep telefonu takip eder) / **Savurma** (saldırı algılanınca o yönde hazır savurma oynar, sonra takibe döner). Kod: `Round/SwordSwingAnimator.cs`.
- Savurma modunda vuruşu bıçağın collider'ı değil animasyon bildirir; düşmanın tepkisi de animasyonun gecikmesi kadar kaydırılır (`EnemyDefenseLink.attackDelayMs`). Animasyon süresini değiştirirsen bu ikisini birlikte ayarla.
- Vuruş duraklaması, kamera itmesi, kesik izi ve kıvılcım: `Round/CombatImpactFx.cs`. Duraklama + itme, Ayarlar'daki Vuruş Sarsıntısı ile kapanır.

# Saldırı + temas (Assets/Scripts/Combat)

- **AttackDetector**: kılıç yönü + açısal hızdan `AttackEvent` üretir (Started/Active/Ended/Cancelled). Eşikler `AttackDetectorConfig` asset'inde (Create → Gyroslash → Attack Detector Config); asset yoksa varsayılanlar.
- **SwordContact**: kılıç `SwordTarget` taşıyan objeye saldırı sırasında değince `(attackId, hedef)` olayı. Saldırı başına tek temas.
- **EnemyDefenseLink**: bunları Atakan'ın `DefenseCoordinator`'ına bağlar (`OnAttackEvent`, `OnContact`, `Tick`). Sonuç `CombatResolved` olayıyla çıkar (Latif hasar/skor için dinler). Raunt şimdilik Play'de otomatik başlar (`autoStartRound`).
- **Sol tık** (FakePhone açıkken): ekran ortasından fareye doğru savuruş. Telefon paketiyle aynı yoldan gider, yani gerçek algılamayı test eder.
- Atakan'ın paketi `Packages/com.gyroslash.enemydefense` altında, **tek kaynak bu repo** (Atakan'ın `enemy-state-machine` dalından geldi). Pakete sadece Atakan dokunur; biz sadece `AttackEvent` verip `OnContact` sonucunu okuruz.
