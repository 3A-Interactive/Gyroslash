# Gyroslash

**Telefonunu kılıç gibi tutup savurduğun birinci şahıs dövüş oyunu.**

[English](README.md) · [İndir](https://github.com/3A-Interactive/Gyroslash/releases/latest) · [Telefon uygulaması](https://github.com/3A-Interactive/mobile-v2) · [Mimari](docs/ARCHITECTURE.md)

![Son patron saldırıyor, ok hangi yöne savuracağını gösteriyor](docs/images/arena-boss.jpg)

Android telefonu kılıcın kabzası gibi tut ve savur. Telefon hareket sensörlerini yerel ağdan PC'ye yollar, ekrandaki kılıç
elini takip eder. Düşman da en çok hangi yönden vurduğunu öğrenip oraları bloklamaya başlar.

## Oyun

Arena Efendisi Brutus, Taşova'yı haraca bağlamış. Ona meydan okuyan ustan geri dönmemiş, sana kılıcı kalmış. Brutus'un
karşısına çıkmak için dört şampiyonun mührünü topluyorsun: beş bölüm, on beş hikâye dövüşü, iki son.

Beş düşman tipi kendi temposunda saldırır. Yenilen düşmanı art arda hızlı savuruşlarla bitirirsin. Ölmek üzereyken çok daha zor
bir dizi gelir, hepsini tutturursan ayağa kalkarsın.

| | |
|---|---|
| ![Gelen saldırı ve yön oku](docs/images/incoming-attack.jpg) | ![Düşmanın gardı kırıldı](docs/images/guard-break.jpg) |
| **Saldırıya karşılık ver.** Darbe inmeden okun gösterdiği yöne savur. | **Gardı kır.** Yıprat, açık kalınca vur. |
| ![Kasaba haritası](docs/images/town.jpg) | ![Han](docs/images/inn.jpg) |
| Dövüşler arasında **kasabada dolaş**. | Handa **dinlen, görev al, bilek güreşi yap**. |
| ![Demirci mini oyunu](docs/images/forge.jpg) | ![Gece kasaba](docs/images/town-night.jpg) |
| Ritim oyunuyla **ekipman döv**. | **Uyu**, iyileş ve kaydet. Ölürsen son uykuna dönersin. |

## Teknik tarafı

- **Hareket kumandası olarak telefon.** Yönelim, açısal hız ve ivme UDP üzerinden JSON olarak yaklaşık 100 Hz gelir. Telefon
  PC'yi broadcast ile bulur, kimse IP yazmaz. PC de vuruşlarda titreşim deseni yollar.
- **Konum sensörü olmadan konum.** Telefon sadece dönüşü güvenilir ölçer. El hareketinin çoğu ön kol modeliyle yönelimden
  çıkar; kısa hamleler ise ivmenin sadece el gerçekten hareket ederken alınan integralinden gelir, böylece kayma sınırlı kalır.
  Kod: [`HandPositionEstimator`](Assets/Scripts/Motion/HandPositionEstimator.cs).
- **Uyum sağlayan düşman.** Yönleri ne sıklıkta ve hangi sırayla kullandığına bakıp sıradaki saldırıyı tahmin eder. Tahmin
  tutarsa daha hızlı tepki verir. Hazırlıklı blokların üst sınırı vardır, yani taktik değiştirmek işe yarar. Eğitilmiş model yok.
- **Motordan bağımsız AI çekirdeği.** Düşman AI'ı `UnityEngine` bilmeyen, düz C# ile yazılmış ayrı bir
  [paket](Packages/com.gyroslash.enemydefense): durum makinesi, değiştirilebilir stratejiler, dışarıdan verilen saat.
- **Yaklaşık 500 otomatik test.** Koda dokunan her PR, GitHub Actions'ta Unity ile derlenip test edilir.
- **Kodla üretilen görseller ve sesler.** Kolezyum, seyirciler ve kasaba çalışma anında kurulur. Düşmanlar, silahlar, müzik ve
  kılıç sesleri [`Tools`](Tools) altındaki betiklerden çıkar.

## Oyna

1. Oyunun Windows, macOS ya da Linux sürümünü [son release'ten](https://github.com/3A-Interactive/Gyroslash/releases/latest) indir. Her sistem için
   kurulum adımları release notlarında.
2. Aynı release'teki Android APK'sını Android 8.0 veya üstü bir telefona kur.
3. İkisini aynı Wi-Fi'a ya da telefon hotspot'una bağla. Güvenlik duvarı sorarsa izin ver.
4. Oyunda **Kalibrasyon**'a bas, telefonu kılıç gibi ileri tut, telefonda da **Kalibrasyon**'a bas.

**Telefon yoksa** `F2` ile fare modunu aç.

| Girdi | İş |
|---|---|
| Sağ tık basılıyken fare | Kılıcı çevir |
| Sol tık | İmlece doğru savur |
| `R` | Kılıcı ortala |
| `M` | Birebir / Savurma modu |
| `Esc` | Duraklat |

## Kaynaktan derleme

Unity **6000.6.10f1** ve [Git LFS](https://git-lfs.com) gerekir. Repoyu klonla, `Assets/Scenes/SampleScene`'i aç,
Play'e bas. Ayrıntılar: [docs/SETUP.md](docs/SETUP.md).

Klasör yapısı ve belge listesi [İngilizce README](README.md#project-layout)'de.

## Ekip

**3A Interactive**

| | Ana alan |
|---|---|
| Yiğit Emre ([@yigitemrertn](https://github.com/yigitemrertn)) | Sistem tasarımı, telefon girdisi, kılıç ve saldırı algılama, entegrasyon |
| Atakan ([@atakhanyilmaz](https://github.com/atakhanyilmaz)) | Uyum sağlayan düşman AI'ı |
| Latif ([@AbdullatifCengiz](https://github.com/AbdullatifCengiz)) | Arena, raunt, skor ve arayüz |
| Enes ([@nagodyasene](https://github.com/nagodyasene)) | Telefon uygulaması: bağlantı ve kalibrasyon |
| Alkan ([@arukandesu](https://github.com/arukandesu)) | Telefon uygulaması: sensör akışı |

## Lisans

Kendi kodumuz ve asset'lerimiz [MIT lisansı](LICENSE) altında. Üçüncü taraf içerik kendi lisansında kalır:

- EB Garamond yazı tipi [SIL Open Font License](Assets/Resources/Hud/Fonts/LICENSE-EBGaramond.txt) altında.
- Bazı düşman animasyonları Quaternius'un CC0 lisanslı Universal Animation Library'sinden. [Kaynaklar](Assets/Art/KAYNAKLAR.md).
