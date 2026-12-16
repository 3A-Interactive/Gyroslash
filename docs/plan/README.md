# Gyroslash — Plan Klasörü

Telefonu Wii kumandası gibi tutup savurduğun, PC'de (Unity) birinci şahıs oynanan kılıç oyunu. Takım: **3A Interactive**.

## AI ile nasıl kullanılır

Kendi işin için AI'a (Claude, ChatGPT vs.) **şu 4 dosyayı** yükle:

1. `00-OYUN.md` (ne yapıyoruz)
2. `01-MIMARI.md` (sistemler ve kim neyin sahibi)
3. `02-PROTOKOL.md` (telefon ↔ PC sözleşmesi)
4. `gorevler/<SEN>.md` (senin işin)

Karar geçmişi lazımsa `03-KARARLAR.md`'yi de ekle.

Sonra şöyle başla: *"Bu dökümanlara göre benim görevimi yapıyoruz. Önce görev dosyamdaki 'Demo için bitti' listesinin ilk maddesiyle başla."*

## Kim kim

| Kişi | Alan | Görev dosyası |
|---|---|---|
| Enes | Mobil uygulama: bağlantı + kalibrasyon ekranı | [gorevler/ENES.md](gorevler/ENES.md) |
| Alkan | Telefonda sensör okuma + veri akışı | [gorevler/ALKAN.md](gorevler/ALKAN.md) |
| Yiğit | Unity: telefon girdisi, kılıç, saldırı algılama | [gorevler/YIGIT.md](gorevler/YIGIT.md) |
| Atakan | Düşman savunması + adaptif AI | [gorevler/ATAKAN.md](gorevler/ATAKAN.md) |
| Latif | Unity: arena, raunt döngüsü, hasar/skor, UI, build | [gorevler/LATIF.md](gorevler/LATIF.md) |

## Kurallar

- Dökümanlar **kısa** kalır. Bir şey eklemeden önce "demo için şart mı?" diye sor.
- Sözleşme (`02-PROTOKOL.md`, `AttackEvent`) değişecekse önce grupta söyle, sonra değiştir.
- Yeni karar → `03-KARARLAR.md`'ye 1-3 satır.

> **AI'a not:** kapsamı büyütme, bu listede olmayanı ekleme.
