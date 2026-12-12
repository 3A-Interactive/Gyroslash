# Düşman Savunma Modülünü Geliştirme ve Öğrenme Rehberi

Bu belge, düşman savunma sistemini hangi mühendislik sırasıyla geliştireceğini
öğretir. Amaç yalnızca çalışan kod çıkarmak değil; sistemi parçalara ayırabilmek,
kararlarını gerekçelendirebilmek, hatayı izleyebilmek ve başka bir geliştiriciye
anlatabilmektir.

AI bu süreçte açıklama, kod inceleme ve hata ayıklama desteği verebilir. Asıl odak,
Atakan'ın uygulayacağı mühendislik yöntemi ve öğrenme sırasıdır.

## Önce zihinsel modeli kur

Savunma modülünü tek bir büyük “AI” sınıfı olarak düşünme. Sistem üç ayrı soruya
cevap verir:

```text
1. Oyuncu ne yaptı?
   AttackEvent

2. Düşman ne yapmaya karar verdi?
   DefenseDecisionStrategy → DefenseCommand

3. Bu karar zaman içinde nasıl uygulanacak?
   EnemyDefenseFSM
```

Oyuncu geçmişini takip eden `PlayerPatternTracker`, ikinci soruya ek bilgi sağlar.
Animasyon ve hasar sistemi ise üçüncü sorunun dış tüketicileridir.

Bu ayrım bozulursa tek bir sınıf sensör, karar, zaman, animasyon ve hasarı yönetmeye
başlar. Böyle bir sınıfı test etmek ve değiştirmek zorlaşır.

## Geliştirme sırası

### 1. Davranışı cümleyle tanımla

Koda başlamadan önce tek bir gözlenebilir davranış seç:

> Geçerli bir saldırı geldiğinde düşman `Observing` durumundan `Reacting`
> durumuna geçer ve seçilen savunma eylemini saklar.

Bir davranışta şu dört bilgi bulunmalı:

| Soru | Örnek cevap |
|---|---|
| Başlangıç durumu nedir? | `Observing` |
| Hangi olay gelir? | Geçerli `AttackEvent` |
| Hangi koşullar gerekir? | Tur aktif ve saldırı daha önce işlenmemiş |
| Gözlenebilir sonuç nedir? | `Reacting`, seçilmiş eylem ve reaction timer |

Bu dört soruya cevap veremiyorsan görev henüz kodlanabilecek kadar açık değildir.

### 2. Değişmezleri yaz

Değişmez, sistem çalışırken hiçbir zaman bozulmaması gereken kuraldır:

- FSM aynı anda yalnızca bir state'tedir.
- Aynı `attackId` iki savunma başlatamaz.
- `Guarding` dışında blok penceresi açık olamaz.
- Tur aktif değilken yeni saldırı işlenmez.
- Bir state değişimi yalnızca state machine üzerinden yapılır.

Değişmezler testlerin ve hata mesajlarının temelidir.

### 3. Geçiş tablosunu oluştur

FSM kodundan önce bütün geçişleri tabloya yaz. Her hücreyi bir test senaryosu gibi düşün:

| Kaynak | Olay/koşul | Hedef | Yan etki |
|---|---|---|---|
| Observing | Saldırı kabul edildi | Reacting | Timer sıfırlanır |
| Reacting | Koruma süresi doldu | Guarding | Blok penceresi açılır |
| Reacting | Eylem Dodge ve süre doldu | Dodging | Kaçınma başlar |
| Reacting | Darbe/iptal/ıska | Recovering | Savunma iptal edilir |
| Guarding | Saldırı bitti | Recovering | Blok penceresi kapanır |
| Dodging | Kaçınma bitti | Recovering | Recovery başlar |
| Recovering | Süre doldu | Observing | Aktif saldırı temizlenir |

Kod ile tablo uyuşmuyorsa ya kodda hata vardır ya da karar belgesi güncel değildir.

### 4. Unity'den bağımsız çekirdeği yaz

İlk FSM sürümünün çalışmak için şunlara ihtiyacı olmamalı:

- Gerçek telefon,
- Animator,
- collider,
- sahne nesnesi,
- hasar sistemi.

FSM'e dışarıdan olay ve `deltaTime` ver. Böylece aynı saldırı dizisini hızlı ve
tekrarlanabilir biçimde test edebilirsin.

```text
fsm.StartRound()
fsm.HandleAttack(fakeAttack)
fsm.Tick(0.10)
fsm.Tick(0.12)
```

Bu adımların sonunda beklenen state'i kontrol et. Saf çekirdek doğru çalıştıktan
sonra Unity adaptörü eklenir.

### 5. Önce temel stratejiyi tamamla

Adaptasyona başlamadan önce doğrudan savunma çalışmalıdır:

```text
incomingAngle → AttackDirectionSector → Guard/Dodge → DefenseCommand → FSM
```

Temel strateji sekiz geliş sektörü dönüşümünü, savunma eylemi eşlemesini, tepki
süresini ve güven eşiğini yönetir.
Adaptasyon ayrı bir strateji olarak daha sonra eklenir. Temel sistem bozuksa
adaptasyon yalnızca hatayı gizler.

### 6. Unity'yi adaptörle bağla

Domain kodu “UpperLeft animasyonunu oynat” dememelidir. Yalnızca şunu bildirmelidir:

```text
State = Guarding
Action = GuardLeft
BlockWindow = Open
```

Unity adaptörü bu bilgiyi Animator parametresine dönüştürür. Böylece animasyon
değiştiğinde FSM'i değiştirmek gerekmez.

### 7. Adaptasyonu en son ekle

`PlayerPatternTracker` yalnızca sonuçlanmış ve benzersiz saldırıları işler. İlk
sürümde aşağıdaki bilgiler yeterlidir:

- Sekiz sektörün ağırlıklı kullanım oranı.
- Toplam geçerli saldırı sayısı.
- Profil güveni.
- Eski saldırıların etkisini azaltan decay.

Adaptif strateji, anlık saldırı bilgisini ana sinyal olarak tutar. Geçmiş bilgi
yalnızca hazırlık ve tepki süresini sınırlı biçimde etkiler.

## Bir özelliği nasıl küçük parçalara ayırırsın?

“Reacting state'ini geliştir” hâlâ büyük bir görevdir. Şöyle böl:

1. State'e girince timer'ı sıfırla.
2. `Tick(deltaTime)` ile timer'ı artır.
3. Süre dolunca komuta göre `Guarding` veya `Dodging` geçişini iste.
4. Erken darbe olayında `Recovering` geçişini iste.
5. State'ten çıkınca geçici veriyi temizle.
6. Her davranış için ayrı test yaz.

Her adım çalıştıktan sonra diğerine geç. Bir hata çıktığında hangi küçük değişikliğin
sebep olduğunu bu şekilde bulabilirsin.

## Test yöntemi

Her davranış için üç sınıf senaryo kullan:

### Normal senaryo

Beklenen sırada gelen olaylar:

```text
Observing → Attack → Reacting → süre doldu → Guarding/Dodging
```

### Sınır senaryosu

Tam eşik değerleri ve komşu açılar:

```text
reactionTimer = reactionDelay
incomingAngle = sektör sınırı - 0.01
incomingAngle = sektör sınırı + 0.01
```

### Hata senaryosu

Beklenmeyen veya yinelenen olaylar:

```text
Aynı attackId tekrar geldi.
Tur bittikten sonra saldırı geldi.
Reacting sırasında ikinci saldırı geldi.
Negatif deltaTime verildi.
```

Test adı davranışı anlatmalıdır:

```text
GivenObserving_WhenNewAttackArrives_EntersReacting
GivenProcessedAttack_WhenDuplicateArrives_DoesNotRestartReaction
```

## Hata ayıklama yöntemi

Bir sorun çıktığında kodu rastgele değiştirme. Tek bir saldırıyı zaman çizelgesinde izle:

```text
t=0.000 AttackEvent alındı: id=42, sector=UpperLeft
t=0.000 Observing → Reacting: reason=NewAttack
t=0.210 Reacting → Blocking: reason=ReactionElapsed
t=0.210 BlockWindow opened
t=0.340 CombatResult received: Blocked
t=0.340 Blocking → Recovering
```

Her log satırı şu dört soruya cevap vermeli:

- Ne zaman oldu?
- Hangi saldırıyla ilgiliydi?
- Hangi state değişti?
- Geçişin nedeni neydi?

Bu izde yanlış olan ilk satırı bul. Sonraki hatalar genellikle ilk hatanın sonucudur.

## Refactor ne zaman yapılır?

Bir abstraction yalnızca somut bir tekrar veya değişim ihtiyacı varsa eklenir.

`IDefenseStrategy` anlamlıdır; çünkü temel ve adaptif olmak üzere en az iki strateji
vardır. Her state için interface veya factory oluşturmak ise henüz ihtiyaç yoksa
gereksiz olabilir.

Refactor için doğru zaman:

- Davranış testlerle korunuyor.
- Tekrar veya sorumluluk karışıklığı gösterilebiliyor.
- Refactor sırasında davranış değiştirilmiyor.

Yeni özellik, bug fix ve refactor aynı değişiklikte yapılmamalıdır.

## Git ve dokümantasyon disiplini

Her commit tek bir anlaşılır davranışı taşımalıdır:

```text
feat(defense): add reacting-to-blocking transition
test(defense): cover duplicate attack events
fix(defense): close block window before recovery
docs(adr): record sector boundary decision
```

- Mimari karar değişiyorsa ADR yazılır.
- Entegrasyonu veya davranışı etkileyen değişiklik changelog'a eklenir.
- Küçük uygulama ayrıntısı commit mesajında kalır.
- Tamamlanmamış ve test edilmemiş büyük değişiklikler tek committe biriktirilmez.

## Fazlara göre öğrenilecek konular

| Faz | Öğrenilecek temel konu |
|---|---|
| A0 | Veri sözleşmesi, enum, immutable veri ve modül sınırı |
| A1 | FSM, state transition, composition ve zaman yönetimi |
| AD | Sinyal eşikleri, histerezis, sakinleşme süresi ve yumuşatma |
| A2 | Vektör, açı, `atan2`, normalizasyon ve histerezis |
| A3 | Unity yaşam döngüsü, event, adapter ve Animator sınırı |
| A4 | Ağırlıklı sayaç, moving average, decay ve güven değeri |
| A5 | Karar puanlama, parametre ayarı ve adil adaptasyon |
| A6 | Reset, lifecycle, geç/yanlış sıralı olaylar |
| A7 | Test, loglama, profiling, dokümantasyon ve teslim |

## Bir parçanın tamamlanma kontrolü

Bir özelliği tamamladım demeden önce şunları doğrula:

- Davranışı tek cümleyle tarif edebiliyorum.
- Girdi ve çıktısını biliyorum.
- Hangi sınıfın neden sorumlu olduğunu açıklayabiliyorum.
- Normal, sınır ve hata testleri var.
- Debug çıktısından bir saldırıyı izleyebiliyorum.
- Başka ekip sistemi hazır değilse test double ile çalışıyor.
- İlgisiz kod değiştirilmedi.
- Gerekli ADR/changelog kaydı yapıldı.

Bir kod parçası çalışıyor fakat neden çalıştığını açıklayamıyorsan öğrenme henüz
tamamlanmamıştır. O noktada yeni özellik eklemek yerine mevcut akışı yeniden izle.
