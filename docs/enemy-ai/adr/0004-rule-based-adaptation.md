# ADR-0004: Tur içi kural tabanlı adaptasyon

- Tarih: 2026-10-19
- Durum: Accepted
- Karar sahipleri: Atakan
- Genişletme: [ADR-0011](0011-predictive-round-adaptation.md) sıra ve hasar
  sayaçlarını, hazırlık duruşunu ve yanlış tahmin cezasını ekler.

## Bağlam

Proje planı düşmanın oyuncunun saldırı alışkanlıklarına adapte olmasını ister. PPO,
MLP veya LSTM eğitimi; eğitim sahnesi, ödül tasarımı, model dağıtımı ve ek doğrulama
gerektirir. Bu maliyet, remote-controller odaklı MVP için orantısızdır.

## Karar

Adaptasyon, mevcut turdaki tamamlanmış saldırıların sekiz sektörlü ağırlıklı
dağılımıyla yapılacaktır. Güncel saldırı yönü savunma kararının ana sinyali olmaya
devam edecek; geçmiş yalnızca hazırlık yönünü ve sınırlı tepki avantajını etkileyecektir.
Adaptasyon verisi her 60 saniyelik turun başında sıfırlanacaktır.

## Alternatifler

- Sabit veya tamamen rastgele savunma.
- PPO ile eğitilmiş MLP politikası.
- LSTM tabanlı geçmiş modeli.
- Oyuncu profilini oturumlar arasında saklamak.

## Sonuçlar

### Olumlu

- Eğitim verisi veya Python çalışma ortamı gerektirmez.
- Davranış açıklanabilir ve kolayca ayarlanabilir.
- Tekrarlayan oyuncu cezalandırılırken yön değiştiren oyuncuya fırsat kalır.

### Olumsuz ve riskler

- Karmaşık komboları veya uzun vadeli örüntüleri öğrenmez.
- Aşırı ağırlık verilirse düşman haksız veya tahmin edilebilir hissedilebilir.

## Doğrulama

Tekrarlanan bir saldırı dizisinde turun son bölümündeki savunma başarısı ilk
bölümden yüksek olmalı; oyuncu farklı sektöre geçtiğinde hasar verebilmelidir.
