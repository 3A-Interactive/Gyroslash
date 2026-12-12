# ADR-0006: Giriş kaynağından bağımsız dövüş çekirdeği

- Tarih: 2026-10-19
- Durum: Accepted
- Karar sahipleri: 3A Interactive
- Revizyon: 2026-10-22 — klavye/Inspector üreticisi kaldırıldı; oyuncu yalnızca telefon
  hareketiyle oynar, test kaynağı otomatik testlerdeki sahte saldırı üreticisidir.

## Bağlam

Unity dövüşü, mobil uygulama ve ağ bağlantısı farklı ekip üyeleri tarafından paralel
geliştirilecektir. Unity'nin yalnızca canlı telefondan veri geldiğinde çalışması
entegrasyon beklemelerine ve hataların kaynağını ayırma zorluğuna neden olur.

## Karar

Dövüş çekirdeği ortak bir saldırı kaynağı arayüzüne bağlanacaktır. En az iki üretici olacaktır:

- Otomatik testlerde kullanılan sahte saldırı üreticisi (`FakeAttackSource`).
- Canlı telefon hareketini PC'de yorumlayan `Attack Detector` adaptörü.

Oyunun tek oyuncu girdisi telefon hareketidir; klavye veya Inspector ile saldırı üretilmez.
Her ikisi de AI sınırında aynı `AttackEvent` sözleşmesini kullanacaktır. Telefonun
kendisinin `AttackEvent` ürettiği anlamına gelmez; bu ayrım ADR-0008'de
netleştirilmiştir. Kayıt oynatma kaynağı ileride aynı arayüze eklenebilir.

## Alternatifler

- Yalnızca canlı telefonla geliştirme.
- Mobil veriyi Unity kodunda doğrudan global değişkenlere yazmak.
- Klavye/Inspector ile canlı test saldırısı üretmek. Oyun telefonla oynandığı ve otomatik
  testler aynı ihtiyacı karşıladığı için 2026-10-22'de kaldırıldı.
- Unity ve mobil hat için ayrı dövüş uygulamaları.

## Sonuçlar

### Olumlu

- Mobil ve Unity ekipleri paralel çalışabilir.
- Tekrarlanabilir saldırı dizileriyle AI ve hasar test edilebilir.
- Bağlantı hataları ile dövüş hataları birbirinden ayrılır.

### Olumsuz ve riskler

- Test kaynağının gerçek telefon davranışından fazla temiz olması yanıltıcı olabilir.
- Ortak arayüz ve olay sırası disiplinle korunmalıdır.

## Doğrulama

Aynı saldırı dizisi test kaynağından ve kaydedilmiş telefon verisinden çalıştırıldığında
dövüş çekirdeği aynı olay sırasını ve sonuç sınıflarını üretmelidir.
