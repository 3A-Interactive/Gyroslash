# ADR-0003: Sürekli geliş açısı, sekiz geliş sektörü ve savunma eylemleri

- Tarih: 2026-10-19
- Durum: Accepted
- Karar sahipleri: Alkan, Atakan, Yiğit, Latif
- Revizyon: 2026-10-21 — savunma eylemlerinin referans çerçevesi ve başlangıç
  eşleme tablosu eklendi.

## Bağlam

Telefon ve ekrandaki kılıç 360 derece hareket edebilir. Girdiyi yalnızca dört ana
yöne indirgemek çapraz hareketleri kaybeder. Düşman için sürekli 360 derece procedural
savunma ise animasyon, IK ve temas kapsamını MVP'nin ötesine taşır.

Açı standardı oyuncunun/kameranın bakışına göre tanımlıdır; düşman ise oyuncuya
bakar. Bu nedenle ekranın sağı düşmanın soludur. “Sol koruma” ifadesinin hangi
çerçevede tanımlandığı yazılmazsa eşleme ters animasyon oynatabilir.

## Karar

Saldırı olayı gerçek `swingAngle` ve `incomingAngle` değerlerini derece cinsinden
koruyacaktır. PC'deki `AttackDetector`, `incomingAngle` değerini üretir. Düşman
savunması bu açıyı sekiz `AttackDirectionSector` değerinden birine dönüştürecek,
ardından `GuardLeft`, `GuardRight`, `GuardUp` veya `Dodge` eylemini seçecektir.

Kılıcın hareket yönü ile saldırının geldiği taraf ayrı alanlar olarak tutulacaktır.
Düzlemsel savuruşta `incomingAngle = Normalize(swingAngle + 180°)` olur. Hazır bir
`DefenseSector` saldırı girdisi olarak verilmez.

### Referans çerçeveleri

- `AttackDirectionSector` **oyuncu/kamera** çerçevesindedir: `East` ekranın sağıdır.
- `DefenseAction` **düşmanın kendi gövdesi** çerçevesindedir: `GuardLeft`, düşmanın
  sol kolu/tarafıyla korunmasıdır. Animasyonlar da bu çerçevede adlandırılır.
- Düşmanın kameraya baktığı varsayılır; ekranın sağından gelen saldırı düşmanın
  sol tarafına gelir.

### Başlangıç eşleme tablosu

| Geliş sektörü | Merkez açı | Savunma eylemi (düşman gövdesine göre) |
|---|---:|---|
| `East` | 0° | `GuardLeft` |
| `NorthEast` | 45° | `GuardUp` |
| `North` | 90° | `GuardUp` |
| `NorthWest` | 135° | `GuardUp` |
| `West` | 180° | `GuardRight` |
| `SouthWest` | 225° | `GuardRight` |
| `South` | 270° | `Dodge` |
| `SouthEast` | 315° | `GuardLeft` |

Her sektör merkezinin ±22.5° çevresini kapsar. Tablo, karar stratejisinin
yapılandırılabilir verisidir; değiştirilmesi FSM'i değiştirmez. `Dodge` saldırının
reddi değil, savunma türüdür; alttan gelen saldırı da kimlik alır, örüntüye sayılır ve
dövüş sonucu üretir.

Tablo başlangıç değeridir. Yiğit/Latif'in animasyonlarının hangi açıları görsel olarak
karşılayabildiği görüldükten sonra yeniden değerlendirilecektir.

## Alternatifler

- Dört yönlü giriş ve savunma.
- Sürekli 360 derece procedural savunma.
- Yalnızca animasyon adını telefondan göndermek.
- Savunma eylemlerini ekran çerçevesinde adlandırmak (`GuardScreenLeft`). Animasyon
  ekibinin karakter gövdesine göre çalışma alışkanlığıyla çeliştiği için seçilmedi.
- Bütün alt sektörleri (`SouthWest`, `South`, `SouthEast`) `Dodge` yapmak. Çapraz alt
  saldırıların yan korumayla karşılanabileceği düşünülerek seçilmedi.

## Sonuçlar

### Olumlu

- Oyuncunun çapraz ve alt saldırıları korunur.
- Üç koruma pozu ve kaçınma, yönetilebilir bir animasyon kapsamı sunar.
- Gerçek açı ileride daha hassas savunmaya geçiş için kaybolmaz.
- Çerçeve açıkça yazıldığı için sol/sağ ters bağlama hatası testte yakalanabilir.

### Olumsuz ve riskler

- Sektör sınırlarında titremeyi önlemek için histerezis veya yumuşatma gerekir.
- Sekiz geliş yönü test edilmelidir; görsel savunma içeriği üç koruma pozu ve
  kaçınmayla sınırlı tutulur.
- Kamera düşmanın arkasına geçecek biçimde değişirse çerçeve dönüşümü yeniden
  doğrulanmalıdır.

## Doğrulama

Sektör merkezleri ve sınırlarının iki yanındaki açılar test edilmeli; küçük sensör
gürültüsü tek saldırı içinde sektörün sürekli değişmesine neden olmamalıdır.
Ekranın sağından gelen saldırıda düşman sol tarafını korumalıdır; bu, gerçek sahnede
Yiğit/Latif ile görsel olarak doğrulanır.
