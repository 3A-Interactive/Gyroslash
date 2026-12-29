# ADR-0001: MVP kapsamı

- Tarih: 2026-10-19
- Durum: Accepted
- Karar sahipleri: 3A Interactive

## Bağlam

Projenin ana amacı telefonun düşük gecikmeli uzaktan kılıç kontrolcüsü olarak kullanarak bir dövüş oyunu geliştirmektir. Savunan düşman iki yönlü tam dövüş ve çevrim içi öğrenen sinir ağı
bu amacı gölgeleyip teslim riskini artırır.

## Karar

MVP, oyuncunun 60 saniye içinde yalnızca savunma yapan düşmana maksimum hasar
vermeye çalıştığı tek kişilik skor deneyimi olacaktır. Düşman oyuncuya saldırmaz.

## Alternatifler

- Süresiz serbest dövüş.
- Düşmanın hem saldırdığı hem savunduğu tam dövüş.
- Kalıcı oyuncu profiliyle oturumlar arası öğrenme.
sonraki aşamalarda eklenebilir.

## Sonuçlar

### Olumlu

- Mobil entegrasyon ve hareket hissi projenin merkezinde kalır.
- Hasar ve AI kapsamı test edilebilir bir sınıra iner.
- Bir dakikalık standart tur karşılaştırılabilir skor üretir.

### Olumsuz ve riskler

- Düşman tam bir düello rakibi gibi davranmaz.
- Kalıcı ilerleme ve uzun vadeli öğrenme MVP dışında kalır.

## Doğrulama

Oyuncu telefonu kullanarak tam 60 saniyelik bir turu tamamlayabilmeli, düşman
savunabilmeli ve tur sonunda toplam skor gösterilmelidir.
