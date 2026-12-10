# Atakan — Düşman Savunma FSM'i Faz Rehberi

Bu belge yalnızca Atakan'ın geliştireceği düşman savunma modülünü kapsar. Telefon,
sensör, arena, oyuncu kılıcı, animasyon içeriği, temas/hasar ve tur sayacı Atakan'ın
uygulama görevi değildir. Gerekli bağlantılar **Dış bağımlılık** olarak belirtilir.

## Atakan'ın teslim edeceği sistem

```text
Kılıç yönü + açısal hız (Yiğit)
    ↓
AttackDetector
    ↓
AttackEvent
    ↓
PlayerPatternTracker
    ↓
DefenseDecisionStrategy
    ↓
DefenseCommand
    ↓
EnemyDefenseFSM
    ↓
DefenseStateChanged / BlockWindowChanged
```

Atakan'ın sorumlulukları:

- Kılıç hareket örneklerinden saldırıyı algılamak (`AttackDetector`, ADR-0012).
- Düşmanın savunma durumları ve geçiş kuralları.
- Saldırıya göre savunma sektörü seçimi.
- Tepki, aktif blok ve toparlanma zamanlaması.
- Tur içindeki saldırı örüntülerinin takip edilmesi.
- Adaptif kararın temel savunma kararına eklenmesi.
- AI modülünün testleri, debug bilgileri ve ayarlanabilir parametreleri.

Atakan'ın sorumluluğunda olmayanlar:

- Telefon uygulaması ve socket bağlantısı — **Enes'ten bekleniyor.**
- Jiroskop/ivmeölçer ve kalibrasyon — **Alkan'dan bekleniyor.**
- Sensör hareket paketleri — **Alkan'dan bekleniyor.**
- Her karede kılıç yönü ve açısal hız — **Yiğit'ten bekleniyor (ADR-0012).**
- Arena, oyuncu ve kılıç — **Yiğit ve Latif'ten bekleniyor.**
- Animasyon, collider ve blok/hasar/ıska sonucu — **Yiğit ve Latif'ten bekleniyor.**
- 60 saniyelik sayaç ve skor — **Yiğit ve Latif'ten bekleniyor.**

Atakan dış parçaları geliştirmez; kendi modülünü beklemeden sınamak için yalnızca
sahte girdiler ve adaptör arayüzleri oluşturur.

## Her faz için öğrenme döngüsü

1. Kavramı somut örnek üzerinden açıkla.
2. Girdi, çıktı ve değişmezleri yaz.
3. Atakan akışı önce sözde kodla ifade etsin.
4. AI tasarımı eleştirsin ve riskleri göstersin.
5. En küçük çalışan parçayı birlikte kodlayın.
6. Normal, sınır ve hata senaryolarını çalıştırın.
7. Atakan kodu kendi cümleleriyle uçtan uca açıklasın.
8. Changelog'u ve gerekiyorsa ADR'yi güncelleyin.

Bir faz, Atakan yalnızca kodu çalıştırabildiğinde değil, neden çalıştığını ve hangi
durumda bozulacağını açıklayabildiğinde tamamlanır.

## Faz A0 — Sınırlar ve sözleşme

**Öğrenme hedefi:** Bir modülün sorumluluğunu, girdisini ve çıktısını ayırabilmek.

**Atakan'ın işleri**

- `AttackEvent`, `AttackDirectionSector`, `GuardZone`, `DefenseAction`,
  `DefenseCommand` ve saldırı evrelerinin anlamını kesinleştirmek.
- AI'ın hangi alanları zorunlu ve isteğe bağlı kullandığını yazmak.
- Sekiz sektörden sahte saldırı üreten test kaynağını tasarlamak.
- Eksik, geç veya düşük güvenli olayda FSM davranışını belirlemek.

**Dış bağımlılık**

- Alkan hareket paketini, Yiğit kılıç hareket örneklerinin formatını onaylar.
- Yiğit/Latif `DefenseCommand` ve state bildirimlerini nasıl tüketeceklerini onaylar.

**Çıkış kapısı**

- Bir saldırı girişten savunma komutuna kadar izlenebiliyor.
- Atakan `swingAngle` ile `incomingAngle` farkını açıklayabiliyor.
- Her sözleşme alanının üreticisi ve tüketicisi belli.

## Faz A1 — Saf FSM çekirdeği

**Öğrenme hedefi:** State, event, transition, guard condition ve side effect ayrımını anlamak.

**Atakan'ın işleri**

- `Inactive`, `Observing`, `Reacting`, `Guarding`, `Dodging`, `Recovering` ve
  `KnockedOut` durumlarını tanımlamak.
- İzin verilen geçiş tablosunu yazmak.
- `Enter`, `Tick` ve `Exit` sorumluluklarını ayırmak.
- Zamanı test edilebilir bir bağlamdan almak.
- Geçersiz geçişleri raporlamak.
- Önce animasyonsuz ve telefonsuz saf FSM'i çalıştırmak.

| Mevcut durum | Olay/koşul | Sonraki durum |
|---|---|---|
| Inactive | RoundStarted | Observing |
| Observing | Geçerli saldırı ve karar | Reacting |
| Reacting | Koruma zamanlaması doldu | Guarding |
| Reacting | Eylem Dodge ve zamanlama doldu | Dodging |
| Reacting | Saldırı iptal/ıska/isabet etti | Recovering |
| Guarding | Saldırı sonuçlandı veya pencere doldu | Recovering |
| Dodging | Kaçınma bitti veya saldırı sonuçlandı | Recovering |
| Recovering | Toparlanma bitti | Observing |
| Aktif durumlar | EnemyKnockedOut | KnockedOut |
| KnockedOut | Yeniden doğma süresi doldu | Observing |
| Aktif durumlar | RoundEnded / Disconnect | Inactive |

**Dış bağımlılık:** Animasyon gerekmez; Yiğit/Latif daha sonra state kancalarına bağlanır.

**Çıkış kapısı**

- FSM sabit zaman adımlarıyla Unity görselleri olmadan sınanabiliyor.
- İzinli geçişlerin testleri var.
- Atakan bir saldırıyı state ve zaman değerleriyle anlatabiliyor.

## Faz AD — Saldırı algılama (Attack Detector)

Bu faz ADR-0012 ile eklendi. Numara kaydırmamak için `AD` olarak adlandırıldı; A1'den
sonra, A2 ile paralel yürütülebilir. Gerçek eşik ayarı kayıtlı telefon verisi gerektirir.

**Öğrenme hedefi:** Gürültülü sürekli sinyalden ayrık olaylar çıkarmak: eşik, histerezis,
sakinleşme süresi ve yumuşatma.

**Atakan'ın işleri**

- ADR-0012'deki eksen varsayımını ilk gerçek kayıtla doğrulamak.
- Ayrı başlangıç ve bitiş eşikleriyle saldırının başlangıcını ve bitişini bulmak.
- Kısa sakinleşme süresiyle tek savuruşun ikiye bölünmesini önlemek.
- `attackId` üretmek; `Started`, `Active`, `Ended` ve `Cancelled` evrelerini yayımlamak.
- Hareketten `swingAngle`, `incomingAngle`, `speed` ve `confidence` hesaplamak.
- Kılıç ucunun hızını `açısal hız × yön` ile hesaplamak.
- Sentetik hareket dizileri ve kayıtlı telefon verisiyle test etmek.

**Dış bağımlılık**

- Hareket örnekleri ve formatı **Yiğit'ten beklenir.**
- Gerçek kayıtlar **Enes'in uygulamasıyla** alınır.

**Çıkış kapısı**

- Tek savuruş tam olarak bir `attackId` üretiyor.
- Eşiğin altındaki titreşim saldırı üretmiyor; kısa hız düşüşü saldırıyı bölmüyor.
- Kayıtlı savuruşlar doğru sayıda saldırıya dönüşüyor.
- Atakan bir hareket kaydını örnek örnek izleyip saldırının neden başladığını ve
  bittiğini açıklayabiliyor.

## Faz A2 — Temel savunma kararı

**Öğrenme hedefi:** Karar mantığı ile hareket uygulamasını ayırmak.

**Atakan'ın işleri**

- PC `AttackDetector` tarafından üretilen sürekli `incomingAngle` değerini sekiz
  `AttackDirectionSector` değerinden birine çevirmek.
- Geliş sektörünü `GuardLeft`, `GuardRight`, `GuardUp` veya `Dodge` eylemine
  eşlemek.
- Sektör sınırlarında titremeyi önleyecek kararlı sınıflandırmayı tasarlamak. Karar
  saldırı başına bir kez verildiği için MVP'de titreme oluşmaz ve histerezis gerekmez;
  sınır açısı saat yönünün tersindeki sektöre aittir.
- Adaptasyon kullanmayan `DirectDefenseStrategy` oluşturmak.
- Hız, güven ve saldırı evresinden tepki süresi hesaplamak.
- Aynı `attackId` için ikinci kararın FSM'i yeniden başlatmasını engellemek.

**Dış bağımlılık:** Yok. Gerçek açı, hız, güven ve saldırı kimliği Faz AD'deki Attack Detector'dan gelir; o hazır olana kadar sahte olay kullanılır.

**Çıkış kapısı**

- Sekiz geliş sektörü merkezi ve sınırları tekrarlanabilir sonuç üretiyor.
- Sekiz geliş sektörü üç koruma yönü veya kaçınmaya doğru eşleniyor.
- Aynı saldırı iki kez işlendiğinde yeni savunma başlamıyor.
- Karar stratejisi değiştirilmeden FSM zamanlaması çalışıyor.

## Faz A3 — Unity ve animasyon adaptörü

**Öğrenme hedefi:** Domain mantığını Unity görsellerine ince bir adaptörle bağlamak.

**Atakan'ın işleri**

- State değişikliklerini Unity tarafına olay/arayüz üzerinden bildirmek.
- Sektör, tepki süresi ve aktif blok penceresini dışarı sunmak.
- FSM'i animasyon klibi ve Animator ayrıntılarından bağımsız tutmak.
- Debug için mevcut state, sektör, saldırı kimliği ve kalan süreyi sağlamak.

**Dış bağımlılık**

- Animasyonları ve Animator parametrelerini **Yiğit/Latif oluşturur.**
- Blok/hasar kararını **Yiğit/Latif'in Combat Resolver sistemi verir.**
- Atakan yalnızca blok penceresinin durumunu üretir.

**Çıkış kapısı**

- Görsel animasyon çıkarılsa bile FSM testleri çalışıyor.
- Sekiz sektör komutu dış sisteme doğru sırada ulaşıyor.
- Animasyon ile aktif blok penceresi karşılaştırılabiliyor.

## Faz A4 — Oyuncu örüntüsü takibi

**Öğrenme hedefi:** Ham geçmiş yerine anlamlı ve sınırlı özellikler üretmek.

**Atakan'ın işleri**

- Yalnızca tamamlanmış ve benzersiz saldırıları saymak.
- Sekiz sektör için ağırlıklı histogram tutmak.
- Komşu sektörlere isteğe bağlı kısmi ağırlık vermek.
- Eski saldırıların etkisini azaltmak.
- Az örnekte aşırı çıkarımı önleyen profil güveni hesaplamak.
- Tur sıfırlamasında örüntü durumunu temizlemek.

**Dış bağımlılık**

- Saldırı sonucu dış dövüş sisteminden beklenir.
- Tur başlangıcı/bitişi Round Manager sahibinden beklenir.

**Çıkış kapısı**

- Belirli saldırı dizilerinde beklenen sektör dağılımı elde ediliyor.
- Yinelenen paket saldırı sayısını artırmıyor.
- Tur sıfırlanınca eski tur kararı etkilemiyor.

## Faz A5 — Adaptif savunma stratejisi

**Öğrenme hedefi:** Anlık kanıt ile geçmiş eğilimi adil biçimde birleştirmek.

**Atakan'ın işleri**

- Anlık saldırı açısını ana, oyuncu profilini ikincil sinyal yapmak.
- Profil güveni düşükken adaptasyon etkisini azaltmak.
- Hazırlıklı sektörde tepki süresini alt sınırı geçmeden düşürmek.
- Oyuncu yön değiştirdiğinde eski alışkanlığın zayıflamasını sağlamak.
- Temel ve adaptif stratejiyi aynı saldırı dizisinde karşılaştırmak.
- Ağırlıkları yapılandırılabilir tutmak.

**Dış bağımlılık:** Hasar/blok geri bildirimi dış sistemden beklenir; AI sonucu kendisi ilan etmez.

**Çıkış kapısı**

- Tekrarlanan yönde savunma başarısı artıyor.
- Oyuncu yön değiştirince düşman hâlâ vurulabiliyor.
- Adaptasyon kapatıldığında aynı FSM temel savunmayla çalışıyor.

## Faz A6 — Tur yaşam döngüsü ve entegrasyon

**Öğrenme hedefi:** Modülü başka sistemlerin yaşam döngüsüne güvenli bağlamak.

**Atakan'ın işleri**

- `RoundStarted`, `RoundEnded`, bağlantı kaybı ve yeniden başlatma davranışlarını belirlemek.
- Tur dışında yeni savunmayı engellemek.
- Tur başında FSM, saldırı kimliği ve örüntü takibini sıfırlamak.
- Dış olayların yanlış sırada gelmesine güvenli karşılık vermek.

**Dış bağımlılık**

- Tur olayları **Yiğit/Latif'in Round Manager'ından beklenir.**
- Bağlantı durumu **Enes'in bağlantı katmanından beklenir.**

**Çıkış kapısı**

- Arka arkaya üç turda durum sızıntısı bulunmuyor.
- Tur bittikten sonra gelen olay yok sayılıyor.
- Bağlantı kesilince FSM tanımlı güvenli duruma geçiyor.

## Faz A7 — Kalite, açıklanabilirlik ve teslim

**Öğrenme hedefi:** Kodu ölçülebilir, incelenebilir ve devredilebilir yapmak.

**Atakan'ın işleri**

- Kayıtlı saldırı dizilerini yeniden oynatan testler hazırlamak.
- Geçiş nedeni, karar puanları ve tepki süresini debug çıktısında göstermek.
- Parametrelerin başlangıç değerlerini ve güvenli aralıklarını belgelemek.
- Normal, sınır ve hata senaryolarını test etmek.
- Entegrasyon talimatını, ADR ve changelog kayıtlarını tamamlamak.

**Dış bağımlılık**

- Bir ekip üyesi gerçek sahnede kabul testini tekrarlar.
- Gerçek telefon kayıtları Enes/Alkan hattından sağlanır.

**Çıkış kapısı**

- Atakan girişten karara ve state geçişine kadar sistemi kod açmadan anlatabiliyor.
- Başka biri yazılı talimatla modülü sahneye bağlayabiliyor.
- Bilinen sınırlamalar belgelenmiş durumda.

## Dış bağımlılık özeti

| Beklenen | Kimden? | Atakan beklerken ne kullanacak? |
|---|---|---|
| Zaman damgalı hareket paketi | Alkan | Kaydedilmiş/sahte hareket |
| Kılıç yönü ve açısal hız | Yiğit | Sentetik yön dizileri ve Enes'in uygulamasıyla alınan kayıtlar |
| Canlı telefon bağlantısı | Enes | Otomatik testler / kayıt girdisi |
| Savunma animasyonları | Yiğit ve Latif | Debug sektör göstergesi |
| Blok/hasar sonucu | Yiğit ve Latif | Sahte `CombatResult` |
| Tur olayları | Yiğit ve Latif | Manuel test olayı |

Dış bağımlılıklar Atakan'ın başlamasını engellemez. Gerçek bileşen geldiğinde sahte
üretici çıkarılır ve aynı sözleşmenin gerçek uygulaması bağlanır.
