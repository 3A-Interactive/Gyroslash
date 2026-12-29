# ADR-0005: Saldırı ve savunma veri sözleşmeleri

- Tarih: 2026-10-19
- Durum: Accepted
- Karar sahipleri: Alkan, Enes, Atakan, Yiğit, Latif
- Revizyon: 2026-10-21 — alan türleri ve birimleri kesinleştirildi;
  `DefenseCommand` içine `action` eklendi; `CombatResult`, `EnemyKnockedOut` ve
  `DefenseTimingConfig` tanımlandı. Henüz bu sözleşmeye bağlı kod yoktu.
- Revizyon: 2026-10-22 — `AttackEvent`'in üreticisi Atakan'ın Attack Detector'ı oldu
  (ADR-0012). Zaman ve sıra alanlarını artık Detector doldurur.

## Bağlam

Sensör, ağ, kılıç, AI ve hasar kodunun aynı ham verilere doğrudan bağlanması ekipler
arasında sıkı bağımlılık oluşturur. `direction` kelimesi de hareket yönü, geliş
yönü ve savunma yönü için farklı anlamlarda kullanılabilir.

## Karar

AI, ham jiroskop değerleri yerine PC'deki `Attack Detector` tarafından üretilen
normalleştirilmiş `AttackEvent` alacaktır. `attackId`, hareket saldırı eşiğini
geçtiğinde oluşturulur; ilk çarpışmaya kadar beklenmez. Bu yaşam döngüsünün
ayrıntıları ADR-0008'de, olayların AI tarafından işlenme kuralları ADR-0009'da
tanımlanmıştır. Karar sistemi, FSM'e `DefenseCommand` gönderecektir.

Bütün süreler ve zaman damgaları **tamsayı milisaniyedir**. Açılar derece cinsinden
`float` değerdir. JSON alan adları aşağıdaki camelCase adlarla aynıdır.

### `AttackEvent` (girdi, üreticisi Attack Detector)

```text
attackId            : long    benzersiz saldırı kimliği
phase               : Started | Active | Ended | Cancelled
swingAngle          : float   kılıcın hareket açısı, [0, 360)
incomingAngle       : float   saldırının hedefe geliş açısı, [0, 360)
speed               : float   normalize hız, 0..1
confidence          : float   yorumlamanın güveni, 0..1
sourceTimestampMs   : long    saldırıyı oluşturan hareket örneğinin Detector saatiyle zamanı
receivedTimestampMs : long    olayın yayımlandığı an (Detector saati); teşhis için
sequenceNumber      : long    Detector'ın hareket örneği sayacı; kayıt oynatma sırası için
```

`incomingSector` girdi sözleşmesinde bulunmaz. Düşman modülü sürekli
`incomingAngle` değerinden sekiz `AttackDirectionSector` değerini, ardından
`GuardLeft | GuardRight | GuardUp | Dodge` eylemini kendisi üretir (ADR-0003).

Yiğit tarafı zaman damgası ve sıra numarası sağlamaz; bu alanlar Detector tarafından
doldurulur (ADR-0012). Savunma kararı saldırı sırasını `attackId` ve evre sırasıyla izler.

### `DefenseCommand` (strateji → FSM)

```text
attackId            : long    yanıt verilen saldırı
incomingSector      : AttackDirectionSector  saldırının geldiği sektör
action              : GuardLeft | GuardRight | GuardUp | Dodge
reactionDelayMs     : int     savunmaya başlamadan önceki süre, >= 0
activeDurationMs    : int     blok penceresinin süresi, > 0
confidence          : float   karar güveni, 0..1
```

`incomingSector` saldırının nereden geldiğini, `action` düşmanın ne yapacağını anlatır.
FSM, `action == Dodge` ise `Dodging`, aksi halde `Guarding` yoluna girer.
`activeDurationMs` yalnızca koruma eylemlerinde kullanılır.

### `DefenseTimingConfig` (düşmanın sabit özellikleri, FSM ayarı)

```text
guardRaiseDurationMs : int   korumayı kaldırma süresi, > 0
dodgeDurationMs      : int   kaçınma hareketinin süresi, > 0
recoveryDurationMs   : int   toparlanma süresi, > 0
respawnDurationMs    : int   KO sonrası yeniden doğma süresi, > 0
```

Bu süreler saldırı kararına değil düşmanın animasyon/fizik özelliklerine bağlıdır; her
komutta taşınmaz.

### Dövüş katmanından gelen olaylar (üreticisi Combat Resolver)

```text
CombatResult
  attackId : long
  outcome  : Blocked | Hit | Missed

EnemyKnockedOut
  (alan yok)
```

Can, hasar ve zırh hesabı dövüş katmanına aittir; FSM can değeri tutmaz. Can sıfıra
indiğinde dövüş katmanı `EnemyKnockedOut` yayımlar. Yeniden doğma süresini FSM tutar;
dövüş katmanı FSM'in `KnockedOut → Observing` geçişini dinleyerek canı yeniler.

## Alternatifler

- AI'ın ham `gyroX/Y/Z` paketlerini doğrudan yorumlaması.
- Telefonun doğrudan animasyon adı göndermesi.
- Sözleşmesiz, bileşenler arası ortak değişken kullanımı.
- Süreleri saniye cinsinden `float` tutmak. Kare başına yuvarlama farkları ve JSON'da
  birim belirsizliği nedeniyle seçilmedi.
- `guardRaise` süresini her `DefenseCommand` içinde taşımak.
- Canı FSM içinde tutmak.

## Sonuçlar

### Olumlu

- Sensör yorumlama ve düşman kararı ayrılır.
- Otomatik testler, kayıt oynatma ve telefon aynı saldırı olayını üretebilir.
- Alan adlarındaki `Ms` eki birimi okunur kılar.
- FSM oyun kurallarını (hasar, can) bilmeden test edilebilir.

### Olumsuz ve riskler

- Sözleşme değişiklikleri bütün üretici ve tüketicilerle koordine edilmelidir.
- Telefon ve Unity saatleri farklı kaynaklardır; doğrudan birbirinden çıkarılamaz.
- Alan adları ve türleri Atakan tarafında kesinleşmiştir; Yiğit/Latif ve Enes'in
  onayı bekleniyor.

## Doğrulama

Aynı kaydedilmiş `AttackEvent` dizisi telefon bağlantısı olmadan yeniden oynatıldığında
aynı sektör ve savunma kararlarını üretmelidir. Sözleşme türleri geçersiz değerleri
(sonsuz/NaN açı, aralık dışı güven veya hız, negatif süre) oluşturma anında reddetmelidir.
