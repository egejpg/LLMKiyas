# 📗 Kullanım Kılavuzu

- [Ana ekran](#ana-ekran)
- [Arayüz dili (Türkçe / English)](#arayüz-dili-türkçe--english)
- [Panel (model) ayarları](#panel-model-ayarları)
- [Prompt ve parametreler](#prompt-ve-parametreler)
- [Gönderme, durdurma, tekrar deneme](#gönderme-durdurma-tekrar-deneme)
- [Ölçümler ve rozetler](#ölçümler-ve-rozetler)
- [Prompt şablonları](#prompt-şablonları)
- [Geçmiş](#geçmiş)
- [Dışa aktarma](#dışa-aktarma)
- [Ayarlar penceresi](#ayarlar-penceresi)
- [Klavye kısayolları](#klavye-kısayolları)
- [Karşılaştırma yaparken ipuçları](#karşılaştırma-yaparken-ipuçları)

---

## Ana ekran

![Ana ekran](images/ana-ekran-koyu.png)

| Bölge | İçerik |
|---|---|
| **Üst çubuk** | Geçmiş, Dışa aktar, Ayarlar, dil (🌐 TR/EN) ve tema (☀/🌙) düğmeleri |
| **Prompt alanı** | Şablon seçimi, sistem promptu, prompt kutusu, sıcaklık / maks. token / zaman aşımı, Gönder–Durdur–Temizle |
| **Üç panel** | Her biri ayrı bir sağlayıcı + model; canlı yanıt, durum, ölçümler ve düğmeler |
| **Durum çubuğu** | Son işlemin özeti, yanıt yazı boyutu, veri klasörünü açma düğmesi |

Pencere **1100 pikselden darsa** paneller otomatik olarak alt alta dizilir ve sayfa kaydırılabilir hâle gelir.
Bu davranışı Ayarlar → Genel → *Panel düzeni*'nden değiştirebilirsiniz (her zaman yan yana / alt alta).

---

## Arayüz dili (Türkçe / English)

Uygulama Türkçe ve İngilizce kullanılabilir.

- **İlk açılış:** Windows'unuzun dili Türkçe ise Türkçe, başka bir dil ise İngilizce açılır.
- **Değiştirme:** Üst çubuktaki **🌐 TR / EN** düğmesine basın ya da Ayarlar → Genel → *Dil / Language*'dan seçin.
  Değişiklik **anında** uygulanır, yeniden başlatma gerekmez; seçim kaydedilir.
- Dille birlikte değişenler:

| | Türkçe | English |
|---|---|---|
| Ondalık ayırıcı | `0,7` · `1,50 sn` | `0.7` · `1.50 s` |
| Tarih | `17.12.2026 18:50` | `2026-12-17 18:50` |
| CSV ayracı | `;` (Türkçe Excel) | `,` (İngilizce Excel) |
| Hazır şablonlar | Türkçe 12 şablon | İngilizce 12 şablon |
| Hata mesajları, raporlar (MD/HTML/CSV başlıkları) | Türkçe | English |

- Seçili hazır şablonu **değiştirmeden** dil değiştirirseniz prompt da diğer dildeki karşılığıyla yer değiştirir.
  Prompt'u düzenlediyseniz yazdıklarınıza dokunulmaz.
- Geçmişteki kayıtlar ve modellerin yanıtları çevrilmez (hangi dilde sorduysanız öyle kalır); başlıklar ve etiketler seçili dilde gösterilir.

---

## Panel (model) ayarları

Her panelin üst kısmında:

- **Aktif** kutusu — işareti kaldırılan panel karşılaştırmaya katılmaz (soluk görünür).
- **Sağlayıcı** listesi — Gemini, Groq, Ollama, OpenRouter, OpenAI, DeepSeek, Claude, LM Studio.
- **Model** kutusu — listeden seçebilir **veya istediğiniz model adını yazabilirsiniz**.
- **⟳ düğmesi** — sağlayıcının API'sinden güncel model listesini çeker ve listeye doldurur. Model adları zamanla değiştiği için yeni bir sağlayıcı seçtiğinizde bir kez basmanız önerilir.
- Altındaki gri satır sağlayıcı hakkında bilgi verir. Turuncu **⚠ API anahtarı girilmemiş** yazıyorsa Ayarlar'dan anahtar ekleyin.
- **Ollama (yerel)** seçiliyken panel Ollama'nın durumunu denetler ve gerekiyorsa sarı bir kutuda tek düğme gösterir:
  **Ollama'yı kur**, **Başlat** veya **Modeli indir**. Düğmeye basınca ne indirileceği ve boyutu sorulur; onaylarsanız
  işlem ilerleme çubuğuyla panelde yürür, **İptal** ile durdurulabilir. Model adını değiştirdiğinizde denetim yenilenir.

Panel seçimleri otomatik kaydedilir; uygulamayı tekrar açtığınızda aynı modellerle başlarsınız.

> Aynı sağlayıcıyı birden fazla panelde kullanabilirsiniz. Örneğin üç panel de Groq olup üç farklı açık kaynak modeli karşılaştırabilir
> veya aynı modeli farklı sıcaklık değerleriyle denemek için ardışık iki karşılaştırma yapabilirsiniz.

---

## Prompt ve parametreler

| Alan | Açıklama | Varsayılan |
|---|---|---|
| **Sistem promptu** | Modelin rolünü ve üslubunu belirler (ör. *"Sen bir matematik öğretmenisin, kısa cevap ver."*). Başlığa tıklayarak açılır. | Boş |
| **Prompt** | Modellere sorulan soru veya görev. | — |
| **Sıcaklık** | 0 = tutarlı ve kesin, 1 = dengeli, 2 = çok yaratıcı/rastgele. Claude 1'den büyük değerleri 1'e yuvarlar. Bazı akıl yürüten modeller sıcaklığı desteklemez; uygulama bunu fark edip sıcaklık olmadan otomatik tekrar dener. | 0,7 |
| **Maks. token** | Modelin üretebileceği en fazla token (yaklaşık kelime parçası). Düşünen modellerde düşük tutulursa yanıt hiç yazılamayabilir. | 4096 |
| **Zaman aşımı (sn)** | Bu sürede bitmeyen yanıt iptal edilir ve "Zaman aşımı" hatası verilir. Yerel modellerde artırın. | 120 |

---

## Gönderme, durdurma, tekrar deneme

- **Gönder** (`Ctrl + Enter`): Prompt aktif panellerin hepsine **aynı anda** gönderilir. Her panel kendi durumunu gösterir:
  *Yanıt bekleniyor… → Model düşünüyor… → Yazıyor… → Tamamlandı / Hata / Durduruldu*. Sağda geçen süre sayar.
- **Durdur** (■ düğmesi veya `Esc`): Tüm çalışan istekler iptal edilir; o ana kadar gelen metin panelde kalır ve geçmişe "Durduruldu" olarak kaydedilir.
- **Temizle** (✕ düğmesi): Prompt'u ve tüm yanıtları temizler.
- **Tekrar dene** (panel altında): Yalnızca o paneli aynı prompt ile yeniden çalıştırır. Hata veren bir modeli düzelttikten (ör. model adını değiştirdikten) sonra
  diğer iki yanıtı kaybetmeden tekrar denemek için idealdir. Geçmişteki kayıt güncellenir.
- **Kopyala**: Yanıtı panoya kopyalar (yanıt yoksa hata mesajını).

Bir modelin hata vermesi diğerlerini etkilemez. Hata mesajı panelin altında kırmızı kutuda, mümkünse çözüm önerisiyle gösterilir.

---

## Ölçümler ve rozetler

Her panelin altında beş ölçüm vardır:

| Ölçüm | Ne ölçer? | Nasıl yorumlanır? |
|---|---|---|
| **İlk token** | Gönderimden ilk görünür kelimenin gelişine kadar geçen süre | Kullanıcının "cevap gelmeye başladı" dediği an; sohbet uygulamaları için en önemli hız ölçüsü |
| **Toplam** | Gönderimden yanıtın bitişine kadar geçen süre | Uzun yanıtlarda üretim hızıyla birlikte değerlendirin |
| **Token (girdi → çıktı)** | Prompt'un ve yanıtın token sayısı | Maliyetin temelidir. `≈` işareti tahmini değer demektir |
| **Hız** | Saniyede üretilen çıktı token'ı (modelin ilk çıktısından itibaren; düşünen modellerde düşünme süresi dahil, çünkü çıktı token'ları düşünmeyi de içerir) | Donanım/servis hızını gösterir; yerel modellerde bilgisayarınıza bağlıdır |
| **Maliyet** | Fiyat tablosuna göre tahmini USD | "Fiyat yok" = Ayarlar → Fiyatlar'a bu model için fiyat girilmemiş |

Düşünen modellerin "düşünme" token'ları da çıktı token'ı olarak sayılır (sağlayıcılar böyle ücretlendirir).

**Rozetler** (en az iki model başarılı olduğunda):

- 🟢 **En hızlı** — yanıtı en kısa sürede tamamlayan
- 🟢 **İlk yanıt** — ilk kelimesi en erken gelen
- 🟢 **En ucuz** — tahmini maliyeti en düşük (en az iki modelin fiyatı biliniyorsa)

**Biçimli yanıtlar:** Modeller yanıtlarını çoğunlukla Markdown ile yazar (`**kalın**`, `## başlık`, `- madde`, tablolar, kod blokları).
Uygulama bunları gerçek biçimiyle gösterir: kalın/italik/üstü çizili metin, başlıklar, numaralı ve madde işaretli listeler,
görev listeleri (☑/☐), alıntılar, tablolar, kod blokları ve tıklanabilir bağlantılar (yalnızca `http`/`https`; tarayıcıda açılır).
Yanıt akarken de canlı biçimlenir. Metni fareyle seçip `Ctrl + C` ile kopyalayabilirsiniz; **Kopyala** düğmesi ise yanıtı
modelin yazdığı ham Markdown hâliyle kopyalar. Ham metni görmek isterseniz Ayarlar → Genel'den biçimlendirmeyi kapatın.

**Düşünme süreci:** Gemini, DeepSeek Reasoner, GPT-OSS, Qwen3 gibi modeller düşünme metnini ayrıca gönderirse, panelde
*Düşünme süreci* başlıklı katlanır bir bölüm belirir. Bu metin yanıta dahil edilmez.

---

## Prompt şablonları

Prompt alanının üstündeki **Şablon** listesinde 12 hazır test promptu bulunur (İngilizce arayüzde bunların İngilizce karşılıkları gösterilir):

| Kategori | Şablonlar | Neyi test eder? |
|---|---|---|
| Kodlama | Fonksiyon yazdır, Hata bul, SQL sorgusu | Kod üretme ve hata ayıklama |
| Mantık | Tavuk ve inek, Şaşırtmaca soru | Adım adım akıl yürütme, tuzak sorular |
| Dil | Çeviri, Özetleme, Resmî e-posta | Türkçe dil becerisi |
| Yaratıcılık | Kısa şiir | Yaratıcı yazım, kafiye |
| Açıklama | Basitçe anlat | Sistem promptuna uyum |
| Bilgi | Doğruluk testi | Halüsinasyon eğilimi |
| Veri | JSON çıkarma | Biçim talimatlarına uyum |

- Bir şablon seçmek prompt ve sistem promptu alanlarını doldurur; sonra dilediğiniz gibi düzenleyebilirsiniz.
- **💾 Kaydet** düğmesi mevcut prompt'u (ve sistem promptunu) *Kendi Şablonlarım* kategorisine ekler. Aynı isim varsa üzerine yazmak için onay ister.
- **🗑 Sil** düğmesi yalnızca kendi şablonlarınızı siler; hazır şablonlar silinemez.

---

## Geçmiş

![Geçmiş penceresi](images/gecmis.png)

Ayarlar → Genel'de *"Her karşılaştırmayı geçmişe otomatik kaydet"* açıksa (varsayılan) her karşılaştırma kaydedilir.
**Geçmiş** düğmesi (`Ctrl + H`) pencereyi açar:

- **Arama kutusu** — prompt, sistem promptu, sağlayıcı/model adı **ve yanıt metinlerinde** arar. Türkçe büyük/küçük harf duyarsızdır (`istanbul` → `İstanbul`).
- **Liste** — en yeniden eskiye; çift tıklama kaydı ana ekrana yükler.
- **Ana ekrana yükle** — prompt, parametreler, modeller ve yanıtlar ana ekranda gösterilir (tekrar çalıştırmadan).
- **Tekrar çalıştır** — aynı prompt ve modellerle yeni bir karşılaştırma başlatır (ör. modellerin tutarlılığını görmek için).
- **Dışa aktar** — seçili kaydı Markdown / HTML / CSV olarak kaydeder.
- **Listeyi dışa aktar** — listede görünen (aramaya uyan) *tüm* kayıtları tek dosyada dışa aktarır; ödev raporları için CSV kullanışlıdır.
- **Sil** (`Delete`) / **Tümünü sil** — onay ister; geri alınamaz.

---

## Dışa aktarma

Ana ekrandaki **Dışa aktar ▾** son karşılaştırmayı kaydeder. Kaydettikten sonra dosyayı hemen açmak isteyip istemediğiniz sorulur.

| Biçim | İçerik | Kullanım |
|---|---|---|
| **Markdown (.md)** | Başlık, parametreler, prompt, ölçüm tablosu ve tüm yanıtlar | GitHub, Notion, Obsidian, rapor taslağı |
| **HTML (.html)** | Tarayıcıda açılan, yanıtları yan yana ve Markdown biçimiyle (başlık, liste, tablo, kod) gösteren şık sayfa; sistemin koyu/açık temasına uyar | Sunum, paylaşım, PDF'e yazdırma (tarayıcıda `Ctrl + P`) |
| **CSV (.csv)** | Her model sonucu bir satır; UTF-8 BOM'lu. Türkçe arayüzde `;`, İngilizce arayüzde `,` ayraçlı | Excel'de açıp grafik/istatistik |

Raporların başlıkları ve sayı biçimleri arayüz diline göre üretilir. CSV dosyası, arayüz diliyle aynı dildeki Excel'de
çift tıklayınca doğru sütunlara ayrılır ve Türkçe karakterler bozulmaz.

---

## Ayarlar penceresi

| Sekme | İçerik |
|---|---|
| **API Anahtarları** | Her sağlayıcı için anahtar kutusu (gizli), **Göster**, **Test et** ve **Anahtar al ↗** (anahtar sayfasını tarayıcıda açar). |
| **Sunucu Adresleri** | Her sağlayıcının API adresi. Ollama/LM Studio başka bir bilgisayarda veya farklı portta ise ya da bir proxy kullanıyorsanız değiştirin. **Varsayılan** düğmesi sıfırlar, **Test et** bağlantıyı dener. Ollama satırındaki **Ollama'yı kur / model indir…** düğmesi sorduğu modeli hazır hâle getirir (gerekirse kurar ve başlatır). |
| **Fiyatlar** | Maliyet tahmini için model fiyatları (1 milyon token başına USD; girdi ve çıktı ayrı). **+ Fiyat ekle** ile satır ekleyin, sağlayıcıyı seçin, model adını ana ekrandakiyle **birebir aynı** yazın. Ondalık ayırıcı virgüldür (0,15). |
| **Genel** | Dil / Language, tema, panel düzeni, yanıt yazı boyutu, yanıtları biçimlendirme (Markdown) açık/kapalı, varsayılan zaman aşımı, geçmişe otomatik kaydetme, veri klasörü. |

**Kaydet** düğmesi doğrulama yapar (geçersiz adres, boş fiyat satırı vb. varsa uyarır), **İptal** hiçbir değişikliği kaydetmez.

---

## Klavye kısayolları

| Kısayol | İşlev |
|---|---|
| `Ctrl + Enter` | Gönder |
| `Esc` | Durdur (ana ekran) · Pencereyi kapat (Geçmiş) |
| `Ctrl + H` | Geçmiş |
| `Ctrl + ,` | Ayarlar |
| `Ctrl + +` / `Ctrl + -` | Yanıt yazı boyutunu değiştir |
| 🌐 düğmesi | Arayüz dilini Türkçe ↔ English değiştir |
| `Delete` | Seçili geçmiş kaydını sil (Geçmiş penceresinde) |
| `Enter` / `Esc` | Ayarlar'da Kaydet / İptal |

---

## Karşılaştırma yaparken ipuçları

- **Adil karşılaştırma için** aynı sıcaklığı kullanın; tutarlılığı ölçmek için sıcaklığı 0 yapın.
- **Hız ölçümleri** internet bağlantısına ve sağlayıcının o anki yoğunluğuna göre değişir. Birkaç kez **Tekrar çalıştır** yapıp ortalamaya bakın (CSV ile Excel'de kolayca hesaplanır).
- **Yerel modelleri** ilk çalıştırmada model belleğe yüklendiği için "İlk token" süresi uzun olur; ikinci denemede çok daha hızlıdır.
- **Halüsinasyon testi** için cevabını bildiğiniz sorular sorun (*Bilgi · Doğruluk testi* şablonu).
- **Talimata uyum testi** için *Veri · JSON çıkarma* şablonunu kullanın: hangi model yalnızca geçerli JSON döndürüyor?
- Raporunuz için: karşılaştırmaları **Geçmiş → Listeyi dışa aktar → HTML** ile tek sayfada toplayın.
