# Atakan — Planlar (Yiğit'in planı öncelikli)

Yiğit'in demoya ulaşması için senden tek ihtiyacı: **paket derlensin, `AttackEvent` → `OnAttackEvent`, temas → sonuç**. Bu yüzden önce Plan 1 (Yiğit'i açan işler), sonra adaptif AI.

## Plan 1 — Yiğit'i açan minimum (ÖNCELİK)
- [x] Temas → sonuç: `DefenseCoordinator.OnContact(attackId)` → Blocked / Missed / Hit (+ testler)
- [ ] Testlerin hepsi yeşil (171 + yeni 9)
- [ ] Faz AD / ADR-0012'yi `Superseded (K7)` işaretle; README + PHASE_GUIDE'dan detector'ı çıkar
- [ ] Yiğit'e entegrasyon notu (1 sayfa): paketi UPM ekleme, `OnAttackEvent`, `OnContact`, `StartRound/EndRound`, her karede `Tick()`, `Transitioned` olayı ve `ActiveCommand`/`IsBlockWindowOpen` ile durum okuma
- [ ] `03-KARARLAR.md`'ye K11 (1-3 satır): temas→sonuç kuralı bizde

**Bitti kriteri:** Yiğit sahnesinde kılıç düşmana değince Latif'e Hit/Blocked/Missed gidiyor.

## Plan 2 — Demo için ayar
- [ ] `DefenseMapping.MvpDefault` gözden geçir (şu an yalnızca South → Dodge): 8 sektörün dağılımı demoda mantıklı mı
- [ ] Süreler/eşikler config'te (Inspector'dan ayarlanacak şekilde Yiğit/Latif'in tarafına açık)
- [ ] KO (`OnKnockedOut`) kimin tetiklediği Latif'le netleşsin (can/hasar onda)

## Plan 3 — Adaptif AI (kritik özellik)
- [ ] `AdaptationConfig`: pencere (son N saldırı), blok üst sınırı (%70-80), kısa/uzun tepki gecikmesi
- [ ] Sektör sıklık sayacı + son 2-3 sıra; yalnızca tamamlanmış/benzersiz saldırılar
- [ ] Tahmin: sonraki sektör
- [ ] `AdaptiveDefenseStrategy : IDefenseStrategy`: tahmin tutarsa kısa gecikme, tutmazsa normal
- [ ] Raunt sıfırlanınca profil temizlenir (`StartRound/EndRound`)
- [ ] Testler: tekrar → gecikme kısalır; yön değişimi → vurulabilir; üst sınır aşılmaz; adaptasyon kapalıyken = `DirectDefenseStrategy`

## Plan 4 — Sunum
- [ ] Debug göstergesi: tahmin edilen sektör, güven, seçilen gecikme, state
- [ ] Gerçek telefon girdisiyle parametre ayarı (Yiğit ile)
- [ ] CHANGELOG / README plan-v2'ye hizalama, `TestResults_*.xml` temizliği

## Sıra
Plan 1 → (Yiğit bağlayana kadar) Plan 3 → Plan 2 ve 4 entegrasyonla paralel.
