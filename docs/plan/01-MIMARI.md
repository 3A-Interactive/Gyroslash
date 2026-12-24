# 01 — Mimari: sistemler ve sahipler

## Veri akışı

```
[TELEFON - Android]
  Alkan: SensorReader  --Sample(q, g, t)-->  Enes: Sender (UDP)  +  Ekranlar (bağlan, kalibre et)
                                                   |
                                            UDP, JSON (02-PROTOKOL)
                                                   v
[PC - Unity 6.6]
  Yiğit:  PhoneReceiver -> Calibration -> SwordController (kılıç 1:1 döner)
                                             |
                                       AttackDetector  --AttackEvent-->  Atakan: DefenseCoordinator + FSM
                                             |                                   |  (adaptif strateji)
                                       Kılıç-düşman teması                 Düşman savunma durumu
                                             |                                   |
                                             +-----------> sonuç: Hit / Blocked / Missed
                                                                    |
  Latif:  RoundManager (60 sn) <- hasar, skor <---------------------+
          Arena, kamera, UI, build
```

## Sahipler

| Sistem | Sahip | Girdi | Çıktı |
|---|---|---|---|
| Sensör okuma | **Alkan** | Android `SensorManager` | `Sample(q, g, t)` (uygulama içi) |
| Bağlantı + ekranlar | **Enes** | `Sample`, PC'nin `ack`'i | UDP paketleri (02-PROTOKOL) |
| Telefon alıcı, kalibrasyon, kılıç | **Yiğit** | UDP paketleri | Kılıç yönelimi (her kare) |
| Saldırı algılama | **Yiğit** | Kılıç yönü + açısal hız | `AttackEvent` |
| Kılıç-düşman teması | **Yiğit** | Kılıç collider | "temas oldu" olayı |
| Savunma + adaptif AI | **Atakan** | `AttackEvent`, temas | Savunma eylemi, `Hit/Blocked/Missed` |
| Arena, raunt, hasar, skor, UI, build | **Latif** | Raunt olayları, sonuçlar | Oynanabilir build |

## Sınır kuralları

- **Mobil ↔ PC** arası tek sözleşme: `02-PROTOKOL.md`.
- **Yiğit ↔ Atakan** arası tek sözleşme: `AttackEvent` (Atakan'ın `com.gyroslash.enemydefense` paketinde zaten var, değiştirilmez):
  `attackId, phase (Started/Active/Ended/Cancelled), swingAngle, incomingAngle (derece), speed (0-1), confidence (0-1), sourceTimestampMs, receivedTimestampMs, sequenceNumber`.
- Atakan'ın paketi saf C#'tır (UnityEngine bilmez); oyun reposuna yerel UPM paketi olarak eklenir.
- **Alkan ↔ Enes** aynı Android projesinde: Alkan `sensor/` paketinde, Enes `net/` ve `ui/` paketlerinde. Ortak nokta sadece `Sample` sınıfı.
- Oyun sayıları (hasar, süreler, eşikler) koda gömülmez; ScriptableObject / config dosyasında durur.

## Repolar

| Repo | İçerik |
|---|---|
| `Gyroslash` | Unity 6.6 oyun projesi. Atakan'ın paketi `Packages/com.gyroslash.enemydefense` içinde, bu dökümanlar `docs/plan/` içinde |
| `mobile` | Android uygulaması (düz Kotlin + Compose, KMP değil) |

Eski `plans`, `plan-v2` ve `enemy-state-machine` repoları arşivlendi (K12); güncel olan sadece bu ikisi.

> **AI'a not:** kapsamı büyütme, bu listede olmayanı ekleme.
