# ADR-0002: Tek savunma FSM'i ve karar stratejileri

- Tarih: 2026-10-19
- Durum: Accepted
- Karar sahipleri: Atakan, Yiğit, Latif

## Bağlam

Normal savunma, tahmine dayalı savunma ve ileride eklenebilecek davranışların ayrı
FSM'ler olarak kurulması durum, animasyon ve toparlanma kodunu tekrarlar. Aynı anda
iki FSM'in düşmanı yönetmesi çelişkili geçişlere neden olabilir.

## Karar

Düşmanın hareket yaşam döngüsü tek bir FSM ile yönetilecektir:
`Inactive`, `Observing`, `Reacting`, `Guarding`, `Dodging`, `Recovering`,
`KnockedOut`.

Behavior veya strategy bileşenleri yalnızca bu FSM'e verilecek savunma yönünü ve
tepki parametrelerini seçer. Yeni behavior yeni bir FSM anlamına gelmez.

## Alternatifler

- Her davranış için ayrı FSM.
- Behavior tree.
- Animator Controller'ı doğrudan karar sistemi olarak kullanmak.

## Sonuçlar

### Olumlu

- Hareket kuralları ve animasyon zamanlaması tek yerde kalır.
- Karar stratejileri birbirinden bağımsız denenebilir.
- Durum geçişlerini debug etmek kolaylaşır.

### Olumsuz ve riskler

- FSM ile karar stratejisi arasındaki arayüz açıkça korunmalıdır.
- Yeni özellikler eklendikçe tek FSM'in gereksiz büyümesi engellenmelidir.

## Doğrulama

Sabit, rastgele ve adaptif karar stratejileri aynı FSM'i değiştirmeden çalışabilmeli
ve aynı saldırı için aynı zamanlama kurallarını kullanmalıdır.
