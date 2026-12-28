# 03 — Kararlar

Her karar 1-3 satır. Yeni karar en alta eklenir.

| # | Tarih | Karar | Neden |
|---|---|---|---|
| K1 | 2026-12-10 | Eski v0.2 plan seti (GDD, 13 ADR, WBS, test planı vs.) kaldırıldı, yerine bu sade set geldi. Eskisi git geçmişinde. | Overengineering; kimse kullanamadı, AI kapsamı şişirmişti. |
| K2 | 2026-12-10 | Unity sürümü **6.6** (6000.6.x). | Atakan'ın projesi zaten 6.6. |
| K3 | 2026-12-10 | Sadece **Android**. iOS, düello, ML, 2 oyuncu, kılıç seçimi kapsam dışı. | Bu haftaki sunuma demo yetişmeli. |
| K4 | 2026-12-10 | Telefon sadece ham veri yollar (yönelim + jiroskop). Saldırıyı **PC** algılar. | Aynı işi iki yerde yazmamak için. |
| K5 | 2026-12-10 | Taşıma: Wi-Fi/hotspot üzerinden **UDP + JSON**, port 9000. Bluetooth yok. | Basit; Unity'de Windows Bluetooth zahmetli. |
| K6 | 2026-12-10 | Konum yok; saldırı **açı + hız** ile yorumlanır. Saplama yok. | Telefon pozisyon takibi yapamaz. |
| K7 | 2026-12-10 | **Saldırı algılama (AttackDetector) Yiğit'te**; savunma ve adaptif AI Atakan'da. Atakan'ın repodaki ADR-0012'si bu kararla geçersiz. `AttackEvent` sözleşmesi aynen kalır. | Atakan tüm enerjisini kritik özellik olan adaptif AI'a versin. |
| K8 | 2026-12-10 | Düşman her saldırıyı bloklamaz; alışkanlığı öğrendikçe **daha sık** bloklar, tepki gecikmesi vardır. | Oyun kazanılabilir ve gerçekçi kalsın. |
| K9 | 2026-12-10 | Mobil repo KMP değil, düz Android (Kotlin + Compose). | iOS yok; KMP gereksiz karmaşa. |
| K10 | 2026-12-10 | Demoda klavye/fare yedek girişi olacak. | Sunumda Wi-Fi patlarsa demo yine çalışsın. |
| K12 | 2026-12-16 | Repolar ikiye indi: `Gyroslash` (oyun + AI paketi + `docs/plan`) ve `mobile`. `plan-v2` ve `enemy-state-machine` arşivlendi. | Aynı kod/belge iki yerde durunca hangisinin güncel olduğu karışıyordu. |
| K13 | 2026-12-16 | Düşmanın karşı saldırısı ve parry oyunda kalıyor (K3'teki "düello yok" kuralına istisna). | Latif ekledi; oyunun monotonluğunu kırdı. |
| K14 | 2026-12-24 | Kılıç kısa el hamlelerini de takip eder (ivmenin çift integrali, merkeze dönen ve menzili sınırlı). K6'daki "konum yok" bununla değişti; saldırı yorumu hâlâ açı + hız, saplama yok. | Yiğit VR kolu hissi istedi. Çift integral kaydığı için kalıcı 1:1 konum vermez. |
| K15 | 2026-12-26 | Tek 60 sn maç yerine **koşu**: can, raunt hedefi, her 3. rauntta boss, raunt arası yükseltme, kalıcı rütbe ve görev. | Kaybetme riski ve biriken bir şey yoktu; tekrar oynatacak sebep gerekiyordu. |
| K16 | 2026-12-28 | Sonsuz koşu yerine **hikâye**: 5 bölüm, 15 dövüş, 2 son. Dövüşler arasında kasaba (han, demirci, görev, uyku). Yara uyuyana kadar kalır, ölünce son uykuya dönülür. Rütbe, şan ve rekor kalktı. K15'in yerine geçer. | Oyun hiç bitmiyordu ve tekrara sarıyordu. |
