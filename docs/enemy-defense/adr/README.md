# Architecture Decision Records

ADR'ler, önemli teknik kararların bağlamını ve nedenini korur. Bu dosya aynı
zamanda kronolojik karar günlüğüdür.

## Durumlar

- **Proposed:** Tartışmaya açık taslak.
- **Accepted:** Uygulanacak karar.
- **Superseded:** Daha yeni bir ADR tarafından değiştirilmiş karar.
- **Deprecated:** Artık kullanılmayan fakat yerine tek bir karar konmamış kayıt.

## Karar günlüğü

| ADR | Tarih | Durum | Karar |
|---|---|---|---|
| [0001](0001-mvp-scope.md) | 2026-10-19 | Accepted | 60 saniyelik, savunma yapan düşmanlı MVP |
| [0002](0002-single-defense-fsm.md) | 2026-10-19 | Accepted | Tek savunma FSM'i ve karar stratejileri |
| [0003](0003-continuous-angle-eight-sectors.md) | 2026-10-19 | Accepted | Sürekli geliş açısı, sekiz geliş sektörü ve savunma eylemleri |
| [0004](0004-rule-based-adaptation.md) | 2026-10-19 | Accepted | Tur içi kural tabanlı adaptasyon |
| [0005](0005-combat-data-contracts.md) | 2026-10-19 | Accepted | Saldırı ve savunma veri sözleşmeleri |
| [0006](0006-input-source-independence.md) | 2026-10-19 | Accepted | Telefon ve test girdisinin ortak arayüzü |
| [0007](0007-enemy-defense-ownership-boundary.md) | 2026-10-19 | Accepted | Atakan'ın düşman savunma modülü sahiplik sınırı |
| [0008](0008-motion-attack-round-lifecycle.md) | 2026-10-19 | Accepted | Hareket koordinatı, saldırı kimliği ve tur otoritesi |
| [0009](0009-event-handling-and-timing.md) | 2026-10-21 | Accepted | Savunma olaylarının işlenmesi ve zaman kaynağı |
| [0010](0010-unity-host-project-and-package.md) | 2026-10-21 | Accepted | Unity 6000.6.6f1 host projesi ve yerel UPM paketi |
| [0011](0011-predictive-round-adaptation.md) | 2026-10-22 | Proposed | Tahmine dayalı tur içi adaptasyon: üç sayaç ve hazırlık duruşu |
| [0012](0012-attack-detector-ownership.md) | 2026-10-22 | Superseded (K7) | Attack Detector Atakan'a geçti (plan-v2 ile Yiğit'e döndü); Yiğit kılıç yönünü ve açısal hızı sağlar |

## Yeni ADR ekleme

1. Sonraki dört basamaklı numarayı seçin.
2. `0000-template.md` dosyasını kopyalayın.
3. Kararı başlangıçta `Proposed` olarak açın.
4. Ekip kararı verince durumu `Accepted` yapın.
5. Bu tabloya ve kök `CHANGELOG.md` dosyasına bağlantı ekleyin.
6. Eski bir kararı değiştiriyorsanız eski ADR'yi silmeyin; `Superseded by ADR-XXXX` olarak işaretleyin.

ADR; sınıf adı, küçük refactor veya kolayca geri alınabilir uygulama ayrıntısı için
kullanılmaz. Kapsam, bileşen sınırı, veri sözleşmesi, teknoloji seçimi ve ekipler
arası entegrasyon kararı için kullanılır.
