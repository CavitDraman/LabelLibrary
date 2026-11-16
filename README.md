# LabelLibrary

Etiket tasarımı ve yazdırma için VB.NET (.NET Framework 4.8, WinForms) kütüphanesi.

- Öğeler: metin, barkod, kutu (yuvarlak köşe, dolgu), elips, çizgi, resim; serbest açılı döndürme, z-sıra, grup, kilit
- Barkod: Code128, GS1-128, Code39, EAN-13, EAN-8, UPC-A, ITF, QR, DataMatrix, PDF417, Aztec
- Şablon: XML ve JSON okuma/yazma, biçim sürümü
- Veri: `DataTable` ile toplu baskı, sorgu çalıştırma, ifadeler ve değişkenler (sayaç, tarih, sayfa no),
  koşullu görünürlük, veri alanından resim, birleşik alanlar, veri biçimi, satır başına adet
- Düzen: tabaka üzerinde çoklu etiket (satır/sütun, boşluk, başlangıç pozisyonu)
- Çıktı: yazıcı, önizleme, resim (PNG/JPG/…), PDF, ZPL / EPL (termal yazıcıya doğrudan)
- Tasarım ekranı: mouse ile yerleştirme/taşıma/boyutlandırma, ızgara, cetvel, kılavuz çizgileri, hizalama,
  klavye kısayolları, geri al/ileri al

## Derleme ve test

.NET SDK yeterlidir (Visual Studio gerekmez):

```bash
dotnet build LabelLibrary/LabelLibrary.vbproj
dotnet test LabelLibrary.Tests/LabelLibrary.Tests.vbproj
dotnet pack LabelLibrary/LabelLibrary.vbproj -c Release
```

Çıktı: `LabelLibrary/bin/Debug/LabelLibrary.dll`. Her push'ta derleme ve test: `.github/workflows/build.yml`.

## Projeler

| Klasör | İçerik |
|---|---|
| `LabelLibrary` | Kütüphane |
| `LabelLibrary.Tests` | Birim testleri (MSTest) |
| `Label Lib Demo` | Örnek uygulama |
| `CreateLabelClass` | XML şablondan VB sınıfı üreten araç |

Kütüphane kaynakları:

| Dosya | İçerik |
|---|---|
| `LabelClass.vb` | `Label`: öğe koleksiyonu, özellikler, hata bildirimi |
| `Label.Baski.vb` | Yazdırma, baskı olayları, çoklu etiket düzeni, resim/PDF dışa aktarım |
| `Label.Veri.vb` | Veri satırının öğelere uygulanması, ifadeler, koşullu görünürlük, sorgu |
| `Label.Zpl.vb` | ZPL / EPL üretimi, ham yazıcı ve ağ gönderimi |
| `Label.Dosya.vb` | XML / JSON, kağıt ayarlarının kayıt defterinde saklanması |
| `Label.Tasarim.vb` | İnteraktif tasarım ekranı |
| `LabelItem.vb` | Tek öğe ve çizimi (metin, barkod, şekil, resim) |
| `UndoCommands.vb` | Geri al / ileri al komutları |

## Kısa örnek

```vb
Dim Etiket As New LabelProject.Label
Etiket.AddText("Ürün", 2, 2, 50, 6, ItemName:="Urun")
Etiket.AddBarcode("", 2, 10, 50, 15, LabelProject.LabelItem.BarcodeTypes.Code128, ItemName:="Barkod")
Etiket("Urun").DataField = "STOK_ADI"
Etiket("Barkod").DataField = "BARKOD"

Etiket.MyDataTable = Tablo          ' her satır bir etiket
Etiket.AdetAlani = "ADET"           ' isteğe bağlı: satır başına etiket adedi
Etiket.PrintAll(ShowDialog:=False)  ' diyalogsuz toplu baskı

Etiket.SaveImage("etiket.png", 300) ' ya da Etiket.ExportToPdf("etiket.pdf")
```

Koordinatlar ve boyutlar milimetredir.

## Veri

### İfadeler ve değişkenler

Öğenin `Ifade` özelliği doluysa, her etikette `Text` bu ifadeden üretilir. `Text` içindeki süslü parantezlere
dokunulmaz; ifade yalnızca `Ifade` özelliğinde çalışır.

```vb
Etiket("Urun").Ifade = "{STOK_ADI} - {RENK} ({KILO:N2} kg)"
Etiket("Seri").Ifade = "SN{SAYAC:000000}"          ' barkod öğesinde de kullanılabilir
Etiket("Alt").Ifade = "{TARIH:dd.MM.yyyy} {SAAT}  {ETIKETNO}/{TOPLAM}  s.{SAYFA}"
Etiket.SayacBaslangic = 1500 : Etiket.SayacArtis = 1
```

| Parça | Değer |
|---|---|
| `{ALAN}`, `{ALAN:biçim}` | Veri satırındaki kolon (boş değer boş metin olur) |
| `{TARIH}`, `{SAAT}` | Baskı anı; varsayılan `dd.MM.yyyy` ve `HH:mm` |
| `{SAYAC}` | n. etikette `SayacBaslangic + (n-1) × SayacArtis` |
| `{ETIKETNO}`, `{TOPLAM}`, `{SAYFA}` | Etiket sırası, işteki etiket sayısı, sayfa no |

Tanınmayan parça olduğu gibi basılır; tasarım ekranında veri yokken kolon adları `{STOK_ADI}` olarak görünür.
Sayaç etiket sırasından hesaplanır, önizleme ya da tekrar baskı onu ilerletmez. İş bitince kalıcı ilerletmek için:
`Etiket.SayacBaslangic += Etiket.SonBaskiAdedi * Etiket.SayacArtis`.

### Koşullu görünürlük

`GorunurlukKosulu`, geçerli veri satırında ADO.NET ifade sözdizimiyle (`DataTable.Select`) değerlendirilir;
sağlanmazsa öğe o etikette basılmaz. Boşluk içeren kolon adı köşeli paranteze alınır.

```vb
Etiket("Uyari").GorunurlukKosulu = "ADET > 1 AND [STOK ADI] LIKE 'A%'"
Etiket("Renk").GorunurlukKosulu = "RENK IS NOT NULL AND RENK <> ''"
```

Tasarım ekranında, veri satırı olmayan baskıda ve hatalı koşulda öğe görünür kalır.

### Veri alanından resim

Resim öğesinin `DataField`'i resim verisi (`Byte()`) ya da dosya yolu içeren kolonu gösterebilir. Satırda resim
yoksa ya da dosya bulunamazsa öğe boş basılır, baskı kesilmez. Sabit bir dosya için `ImageFile` (göreli yol
şablon klasörüne göre çözülür); `ImageSizeMode = Zoom` oranı koruyarak sığdırır.

### Sorgu

```vb
Etiket.SQLString = "SELECT STOK_ADI, BARKOD FROM STOK WHERE GRUP = @Grup"
Etiket.ParameterTable.Rows.Add("@Grup", "A")
Using Bag As New SqlClient.SqlConnection(BaglantiMetni)
    If Etiket.VeriYukle(Bag) Then Etiket.PrintAll(False)
End Using
```

`VeriYukle` herhangi bir `IDbConnection` ile çalışır; `ParameterTable` satırları gerçek komut parametresi olarak
bağlanır. İkinci parametreyle (`IDictionary(Of String, Object)`) değerler çağrı anında verilebilir. `DSNName`
yalnızca mantıksal bir addır; bağlantıyı çağıran açar.

### Baskı ilerlemesi ve iptal

```vb
AddHandler Etiket.EtiketBasiliyor, Sub(s, e)
                                       Ilerleme.Value = e.EtiketNo * 100 \ e.Toplam
                                       If IptalIstendi Then e.Cancel = True
                                   End Sub
AddHandler Etiket.BaskiTamamlandi, Sub(s, e) Durum.Text = e.BasilanEtiket & " etiket" & If(e.Iptal, " (iptal)", "")
```

Olaylar önizleme sayfaları üretilirken de tetiklenir. İptal işi o noktada keser; yazıcıya gönderilmiş sayfalar
geri alınmaz.

## Termal yazıcıya doğrudan çıktı (ZPL / EPL)

```vb
Dim Zpl As String = Etiket.ToZpl(203)                          ' tek etiket, 203 dpi
Etiket.PrintZpl("ZDesigner GK420t", 203, TumVeri:=True)        ' Windows'ta kurulu yazıcıya ham veri
Etiket.SendZpl("192.168.1.50", 9100, 300, TumVeri:=True)       ' ağ yazıcısı
LabelProject.Label.RawYazdir("Yazıcı adı", Etiket.ToEpl(203))  ' EPL2
```

| Mod | Ne gönderilir | Ne zaman |
|---|---|---|
| `ZplModu.Resim` (varsayılan) | Etiketin tamamı tek resim | Çıktı tasarımla birebir aynı olmalıysa |
| `ZplModu.Yerel` | Metin, kutu, çizgi, elips yazıcı komutu; barkod ve resim öğe başına resim | Veri küçük olsun, metin yazıcı fontuyla basılsın isteniyorsa |

Yerel modda metin yazıcının fontuyla (`^A0`) basılır: satır kırılımı ve yazı genişliği tasarımdan farklı
çıkabilir, üst üste binen öğeler birbirini örtmez. Serbest açılı, renkli zeminli, altı çizili ya da otomatik
küçültmeli öğeler bu modda da resim olarak gider. Barkodlar her iki modda kütüphanenin kendi çizimiyle
(tam sayı nokta genişliğinde modüller) gönderilir. Etiket boyutu kağıt boyutundan (kenar boşlukları hariç) alınır.

## Tasarım ekranı

```vb
Etiket.PBox = PictureBox1
Etiket.ShowRulers = True        ' mm cetveli; cetvelden sürükleyerek kılavuz çekilir
Etiket.AddGuide(Dikey:=True, KonumMM:=25)

Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
    If Etiket.HandleKey(keyData) Then Return True
    Return MyBase.ProcessCmdKey(msg, keyData)
End Function
```

| Tuş | İşlem |
|---|---|
| Oklar | Seçimi kaydır (ızgaraya yasla açıksa ızgara adımı, değilse 0,25 mm); Shift ile 10 katı |
| Ctrl + Oklar | Boyutlandır |
| Delete | Sil |
| Ctrl+Z / Ctrl+Y | Geri al / ileri al |
| Ctrl+A | Tümünü seç |
| Esc | Öğe yerleştirmeyi iptal et |

PictureBox klavye odağı almadığı için tuşları form iletir. Kılavuzlar şablona kaydedilir, baskıya çıkmaz;
cetvelin üstüne bırakılan kılavuz silinir. Taşıma ve boyutlandırma kenarları ızgaraya ve kılavuzlara yaslar.
PropertyGrid'de `DataField` veri tablosunun kolonlarını (ve `Label.AlanListesi`'ni), `BarkodVeriAlanı` metin
öğelerinin adlarını listeler.

## Notlar

- **Barkod boyutu:** çubuklar yazıcı çözünürlüğünde tam sayı piksel genişliğinde basılır ve alanın içinde
  ortalanır; bu yüzden barkod verilen genişlikten biraz dar çıkabilir, taşmaz. Dik olmayan açıyla döndürülmüş
  barkodda bu hizalama yapılamaz; barkodları 0/90/180/270° dışında döndürmeyin.
- **Barkod alt yazısı:** `BarcodeText = True` iken çubukların altına öğenin yazı tipiyle (`MyFont`) yazılır.
- **GS1-128:** veri `(01)12345678901231(10)ABC` biçiminde verilir; FNC1 ayraçları otomatik eklenir.
- **EAN / UPC:** kontrol hanesi verilmezse eklenir, verilirse doğrulanır (yanlışsa barkod yerine hata yazılır).
- **Döndürme:** `RotationDeg` 0-359 arası her açıyı kabul eder; öğe kendi merkezi etrafında döner.
- **Şablon sürümü:** dosyalar `<Etiket Surum="2">` ile yazılır. Sürümsüz eski dosyalar aynen okunur. Daha yeni
  bir sürümün dosyası uyarıyla yüklenir. Eski kütüphane sürümleri yeni dosyalardaki elipsi tanımaz (metin
  öğesi sanar), yeni özellikleri yok sayar.
- **Mesaj kutuları:** kütüphane bildirimleri `IUserNotifier` üzerinden yapar; servis/toplu iş kullanımında
  `SetNotifier` ile kendi bildirimcinizi verin.
- **PDF:** Windows'un "Microsoft Print to PDF" yazıcısı kullanılır.
