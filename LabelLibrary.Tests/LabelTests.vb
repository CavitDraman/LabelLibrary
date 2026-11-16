Imports System.Data
Imports System.Drawing
Imports System.Drawing.Printing
Imports System.Globalization
Imports System.IO
Imports System.Threading
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports LabelLibrary.LabelProject

''' <summary>Mesaj kutusu açmadan bildirimleri toplayan test bildirimcisi.</summary>
Public Class SessizBildirimci
    Implements Label.IUserNotifier

    Public ReadOnly Mesajlar As New List(Of String)

    Public Sub Notify(message As String, title As String, icon As Windows.Forms.MessageBoxIcon) Implements Label.IUserNotifier.Notify
        Mesajlar.Add(message)
    End Sub
End Class

Public MustInherit Class TestTabani

    Protected Bildirimci As SessizBildirimci
    Protected Shared ReadOnly Inv As CultureInfo = CultureInfo.InvariantCulture
    Protected Const Sol As ContentAlignment = ContentAlignment.MiddleLeft

    <TestInitialize>
    Public Sub Hazirla()
        ' Kütüphane Türkçe bölge ayarında (ondalık virgül) çalışırken doğru davranmalı.
        Thread.CurrentThread.CurrentCulture = New CultureInfo("tr-TR")
        Bildirimci = New SessizBildirimci
    End Sub

    ''' <summary>Kenar boşluksuz, verilen boyutta (1/100 inç) özel kağıtlı etiket.</summary>
    Protected Function YeniEtiket(Optional W As Integer = 400, Optional H As Integer = 300) As Label
        Dim L As New Label
        L.SetNotifier(Bildirimci)
        L.LogFilePath = Path.Combine(Path.GetTempPath, "LabelLibrary.Tests.log")

        Dim PS As New PageSettings
        PS.PaperSize = New PaperSize("Custom", W, H)
        PS.Margins = New Margins(0, 0, 0, 0)
        PS.Landscape = False
        L.PageSettings = PS
        Return L
    End Function

    Protected Shared Sub Yazi(L As Label, Ad As String, Metin As String, Optional X As Single = 1, Optional Y As Single = 1, Optional W As Single = 40, Optional H As Single = 5)
        L.AddText(Metin, X, Y, W, H, 10, True, False, False, Sol, Ad)
    End Sub

    Protected Shared Function GeciciDosya(Uzanti As String) As String
        Return Path.Combine(Path.GetTempPath, "LabelLibrary.Tests." & Guid.NewGuid.ToString("N") & Uzanti)
    End Function

    Protected Shared Function Ayni(A As Bitmap, B As Bitmap) As Boolean
        If A.Size <> B.Size Then Return False
        For y = 0 To A.Height - 1
            For x = 0 To A.Width - 1
                If A.GetPixel(x, y).ToArgb <> B.GetPixel(x, y).ToArgb Then Return False
            Next
        Next
        Return True
    End Function
End Class

<TestClass>
Public Class KoleksiyonTestleri
    Inherits TestTabani

    <TestMethod>
    Public Sub BirlesikAlan_NoktaliVirgulVeTirnakliSabitMetin()
        Using L = YeniEtiket()
            Yazi(L, "F1", "AAA")
            Yazi(L, "F2", "BBB")
            Yazi(L, "C", "")
            L("C").RefAlanListesi = "F1;""-, x"";F2"

            L.SetBirlesikAlanlar()

            Assert.AreEqual("AAA-, xBBB", L("C").Text)
        End Using
    End Sub

    <TestMethod>
    Public Sub BirlesikAlan_GercekSablonBicimi()
        Using L = YeniEtiket()
            Yazi(L, "BATCH NO", "B7")
            Yazi(L, "PARCEL NO", "12")
            Yazi(L, "ADVICE NOTE", "")
            L("ADVICE NOTE").RefAlanListesi = "BATCH NO;""-"";PARCEL NO"

            L.SetBirlesikAlanlar()

            Assert.AreEqual("B7-12", L("ADVICE NOTE").Text)
        End Using
    End Sub

    <TestMethod>
    Public Sub AddBarcode_GenislikUygulanir()
        Using L = YeniEtiket()
            L.AddBarcode("123456", 5, 20, 40, 12, LabelItem.BarcodeTypes.Code128, "", "B1")
            Assert.AreEqual(40.0F, L("B1").Width)
            Assert.AreEqual(12.0F, L("B1").Height)
        End Using
    End Sub

    <TestMethod>
    Public Sub IcIceForEach_TumCiftleriDolasir()
        Using L = YeniEtiket()
            Yazi(L, "A", "a") : Yazi(L, "B", "b") : Yazi(L, "C", "c")
            Dim N = 0
            For Each X As LabelItem In L
                For Each Y As LabelItem In L
                    N += 1
                Next
            Next
            Assert.AreEqual(9, N)
        End Using
    End Sub

    <TestMethod>
    Public Sub ForEachIcindeSilme_HataVermez()
        Using L = YeniEtiket()
            Yazi(L, "A", "a") : Yazi(L, "B", "b")
            For Each X As LabelItem In L
                L.Remove(X.Name)
            Next
            Assert.AreEqual(0, L.Count)
        End Using
    End Sub

    <TestMethod>
    Public Sub AyniAd_DusmezSonekAlir()
        Using L = YeniEtiket()
            Yazi(L, "F1", "ilk")
            Yazi(L, "F1", "ikinci")

            Assert.AreEqual(2, L.Count)
            Assert.AreEqual("ikinci", L("F1_2").Text)
            Assert.AreEqual(0, Bildirimci.Mesajlar.Count)
        End Using
    End Sub

    <TestMethod>
    Public Sub IkinciEtiketinClearCagrisi_IlkineOgeEklemeyiBozmaz()
        Using A = YeniEtiket(), B = YeniEtiket()
            A.AddBox(1, 1, 5, 5, Color.Black)
            B.Clear() ' paylaşılan ad sayacını sıfırlar
            A.AddBox(1, 1, 5, 5, Color.Black)
            Assert.AreEqual(2, A.Count)
        End Using
    End Sub

    <TestMethod>
    Public Sub CleanUp_SahibiOlmadigiGraphicsiDisposeEtmez()
        Using L = YeniEtiket(), Bmp As New Bitmap(200, 100), G = Graphics.FromImage(Bmp)
            Yazi(L, "A", "a")
            L("A").Yazdır(G, 0, 0)
            L("A").CleanUp()
            G.Clear(Color.White) ' dispose edilmişse ArgumentException fırlatır
        End Using
    End Sub

    <TestMethod>
    Public Sub SetupDialog_KaynaklariYuklenir()
        Using D As New SetupDialog
            Assert.IsNotNull(D)
        End Using
    End Sub
End Class

<TestClass>
Public Class DosyaTestleri
    Inherits TestTabani

    Private Function OrnekEtiket() As Label
        Dim L = YeniEtiket()
        Yazi(L, "F1", "AAA", 12.5F, 3.25F)
        Yazi(L, "C", "")
        L("C").RefAlanListesi = "F1;""-, x"";F1"
        L("F1").WordWrap = False
        L("F1").AutoShrink = True
        L("F1").DataFormat = "{0:N2} kg"
        L.AddBarcode("123456", 5, 20, 40, 12, LabelItem.BarcodeTypes.GS1_128, "", "B1")
        L.AddLine(0, 40, 50, 0, Color.Red, 0.5F, "Cizgi")
        L.CokluEtiket = True
        L.EtiketSatırSayısı = 3
        L.EtiketSutunSayısı = 2
        L.EtiketYatayBosluk = 2.5F
        L.EtiketDikeyBosluk = 1.5F
        L.AdetAlani = "Adet"
        Return L
    End Function

    Private Shared Sub AyniIcerik(Beklenen As Label, Gercek As Label)
        Assert.AreEqual(Beklenen.Count, Gercek.Count)
        Assert.AreEqual(12.5F, Gercek("F1").x1)
        Assert.AreEqual(3.25F, Gercek("F1").y1)
        Assert.IsTrue(Gercek("F1").MyFont.Bold)
        Assert.IsFalse(Gercek("F1").WordWrap)
        Assert.IsTrue(Gercek("F1").AutoShrink)
        Assert.AreEqual("{0:N2} kg", Gercek("F1").DataFormat)
        Assert.IsTrue(Gercek("C").WordWrap)
        Assert.AreEqual("F1;""-, x"";F1", Gercek("C").RefAlanListesi)
        Assert.AreEqual(LabelItem.BarcodeTypes.GS1_128, Gercek("B1").BarcodeType)
        Assert.AreEqual(0.5F, Gercek("Cizgi").LineWidth)
        Assert.IsTrue(Gercek.CokluEtiket)
        Assert.AreEqual(3, Gercek.EtiketSatırSayısı)
        Assert.AreEqual(2, Gercek.EtiketSutunSayısı)
        Assert.AreEqual(2.5F, Gercek.EtiketYatayBosluk)
        Assert.AreEqual(1.5F, Gercek.EtiketDikeyBosluk)
        Assert.AreEqual("Adet", Gercek.AdetAlani)
    End Sub

    <TestMethod>
    Public Sub Xml_OndaliklarBolgedenBagimsizYazilir()
        Using L = OrnekEtiket()
            Dim Xml = L.WriteXMLToString()
            StringAssert.Contains(Xml, "x1=""12.5""")
            StringAssert.Contains(Xml, "y1=""3.25""")
        End Using
    End Sub

    <TestMethod>
    Public Sub Xml_GidisDonus()
        Using L = OrnekEtiket(), L2 = YeniEtiket()
            L2.ReadXMLFromStr(L.WriteXMLToString())
            AyniIcerik(L, L2)
        End Using
    End Sub

    <TestMethod>
    Public Sub Xml_VirgulluEskiDosyaOkunur()
        Using L = OrnekEtiket(), L2 = YeniEtiket()
            Dim Eski = L.WriteXMLToString().Replace("x1=""12.5""", "x1=""12,5""").Replace("y1=""3.25""", "y1=""3,25""")
            L2.ReadXMLFromStr(Eski)
            Assert.AreEqual(12.5F, L2("F1").x1)
            Assert.AreEqual(3.25F, L2("F1").y1)
        End Using
    End Sub

    <TestMethod>
    Public Sub Xml_YeniOznitelikleriOlmayanEskiDosya_VarsayilanlarKorunur()
        Const Eski As String = "<?xml version=""1.0""?><Etiket><EtiketYerleşim ÇokluEtiket=""False"" SatırSayısı=""1"" SutunSayısı=""1"" />" &
                               "<LabelElements><Item Name=""A"" Text=""x"" Type=""Text"" x1=""1"" y1=""1"" Width=""10"" Height=""5"" /></LabelElements></Etiket>"
        Using L = YeniEtiket()
            L.ReadXMLFromStr(Eski)
            Assert.AreEqual(1, L.Count)
            Assert.IsTrue(L("A").WordWrap, "Eski dosyada metin kaydırma açık kalmalı")
            Assert.IsFalse(L("A").AutoShrink)
            Assert.AreEqual("", L("A").DataFormat)
            Assert.AreEqual(0.0F, L.EtiketYatayBosluk)
            Assert.AreEqual("", L.AdetAlani)
        End Using
    End Sub

    <TestMethod>
    Public Sub Xml_EskiSurumunYazdigiGercekSablonYuklenirVeCizilir()
        Dim Dosya = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestData", "KoliEtiketi.xml")
        Dim Beklenen = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Dosya), "<Item\b").Count

        Using L = YeniEtiket()
            L.ReadXML(Dosya)
            Assert.AreEqual(Beklenen, L.Count)
            Assert.AreEqual(0, Bildirimci.Mesajlar.Count, String.Join(" | ", Bildirimci.Mesajlar))
            Using Bmp = L.ToBitmap(150)
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub ReadXml_DosyayiKilitliBirakmaz()
        Dim Dosya = GeciciDosya(".xml")
        Try
            Using L = OrnekEtiket(), L2 = YeniEtiket()
                L.WriteXML(Dosya)
                L2.ReadXML(Dosya)
                Assert.AreEqual(L.Count, L2.Count)
                Using F = File.Open(Dosya, FileMode.Open, FileAccess.ReadWrite, FileShare.None)
                End Using
            End Using
        Finally
            File.Delete(Dosya)
        End Try
    End Sub

    <TestMethod>
    Public Sub Json_GidisDonus()
        Dim Dosya = GeciciDosya(".json")
        Try
            Using L = OrnekEtiket(), L2 = YeniEtiket()
                L.WriteJSON(Dosya)
                L2.ReadJSON(Dosya)
                AyniIcerik(L, L2)
            End Using
        Finally
            File.Delete(Dosya)
        End Try
    End Sub

    <TestMethod>
    Public Sub Json_TekOgeliEtiket()
        Dim Dosya = GeciciDosya(".json")
        Try
            Using L = YeniEtiket(), L2 = YeniEtiket()
                Yazi(L, "tek", "x")
                L.WriteJSON(Dosya)
                L2.ReadJSON(Dosya)
                Assert.AreEqual(1, L2.Count)
            End Using
        Finally
            File.Delete(Dosya)
        End Try
    End Sub

    <TestMethod>
    Public Sub Resim_XmlIcindeGidisDonus()
        Using L = YeniEtiket(), L2 = YeniEtiket(), Img As New Bitmap(8, 6)
            Img.SetPixel(3, 2, Color.Red)
            L.AddImage(Img, 1, 1, 10, 10, False, "R")
            L2.ReadXMLFromStr(L.WriteXMLToString())
            Dim Okunan = DirectCast(L2("R").Image, Bitmap)
            Assert.AreEqual(New Size(8, 6), Okunan.Size)
            Assert.AreEqual(Color.Red.ToArgb, Okunan.GetPixel(3, 2).ToArgb)
        End Using
    End Sub
End Class

<TestClass>
Public Class BaskiTestleri
    Inherits TestTabani

    ''' <summary>Kağıt harcamadan (önizleme denetleyicisiyle) toplu baskıyı çalıştırır; basılan sayfa sayısını döner.</summary>
    Private Shared Function TopluBas(L As Label) As Integer
        Dim Sayfa = 0
        L.PrintDoc.PrintController = New PreviewPrintController
        AddHandler L.PrintDoc.PrintPage, Sub(s, e) Sayfa += 1
        L.PrintAll(False)
        Return Sayfa
    End Function

    Private Shared Function Tablo() As DataTable
        Dim T As New DataTable
        T.Columns.Add("Tarih", GetType(Date))
        T.Columns.Add("Bos", GetType(String))
        T.Columns.Add("Kilo", GetType(Decimal))
        T.Columns.Add("Adet", GetType(Integer))
        Return T
    End Function

    <TestMethod>
    Public Sub VeriAlanlari_SonSatirinDegerleriniAlir()
        Using L = YeniEtiket()
            Yazi(L, "D", "x") : L("D").DataField = "Tarih"
            Yazi(L, "N", "x") : L("N").DataField = "Bos"
            Yazi(L, "M", "kalır") : L("M").DataField = "YokBoyleKolon"
            Dim T = Tablo()
            T.Rows.Add(#3/5/2026#, DBNull.Value, 1D, 1)
            T.Rows.Add(#3/6/2026#, "dolu", 1D, 1)
            L.MyDataTable = T

            Assert.AreEqual(2, TopluBas(L))

            Assert.AreEqual("06.03.2026", L("D").Text, "Gece yarısı tarih saat eki almamalı")
            Assert.AreEqual("dolu", L("N").Text)
            Assert.AreEqual("kalır", L("M").Text, "Tabloda olmayan alan baskıyı kesmemeli")
        End Using
    End Sub

    <TestMethod>
    Public Sub DbNull_BosMetinOlur()
        Using L = YeniEtiket()
            Yazi(L, "N", "x") : L("N").DataField = "Bos"
            Dim T = Tablo()
            T.Rows.Add(#3/5/2026#, DBNull.Value, 1D, 1)
            L.MyDataTable = T
            TopluBas(L)
            Assert.AreEqual("", L("N").Text)
        End Using
    End Sub

    <TestMethod>
    Public Sub DataFormat_KisaVeTamBicim()
        Using L = YeniEtiket()
            Yazi(L, "D", "x") : L("D").DataField = "Tarih" : L("D").DataFormat = "yyyy-MM-dd"
            Yazi(L, "K", "x") : L("K").DataField = "Kilo" : L("K").DataFormat = "{0:N2} kg"
            Dim T = Tablo()
            T.Rows.Add(#3/5/2026#, "a", 1234.5D, 1)
            L.MyDataTable = T
            TopluBas(L)
            Assert.AreEqual("2026-03-05", L("D").Text)
            Assert.AreEqual("1.234,50 kg", L("K").Text)
        End Using
    End Sub

    <TestMethod>
    Public Sub DataFormat_GecersizBicimBaskiyiKesmez()
        Using L = YeniEtiket()
            Yazi(L, "K", "x") : L("K").DataField = "Kilo" : L("K").DataFormat = "{0:N2"
            Dim T = Tablo()
            T.Rows.Add(#3/5/2026#, "a", 2.5D, 1)
            L.MyDataTable = T
            Assert.AreEqual(1, TopluBas(L))
            Assert.AreEqual("2,5", L("K").Text)
        End Using
    End Sub

    <TestMethod>
    Public Sub CokluEtiket_SayfaBasinaHucreSayisiKadarBasar()
        Using L = YeniEtiket()
            Yazi(L, "N", "x") : L("N").DataField = "Bos"
            L.CokluEtiket = True : L.EtiketSatırSayısı = 2 : L.EtiketSutunSayısı = 2
            Dim T = Tablo()
            For i = 1 To 6
                T.Rows.Add(#3/5/2026#, "s" & i, 1D, 1)
            Next
            L.MyDataTable = T
            Assert.AreEqual(2, TopluBas(L)) ' 4 + 2
        End Using
    End Sub

    <TestMethod>
    Public Sub BaslangicPozisyonu_YalnizIlkSayfadaHucreAtlar()
        Using L = YeniEtiket()
            Yazi(L, "N", "x") : L("N").DataField = "Bos"
            L.CokluEtiket = True : L.EtiketSatırSayısı = 2 : L.EtiketSutunSayısı = 2
            L.BaslangicPozisyonu = 4
            Dim T = Tablo()
            For i = 1 To 6
                T.Rows.Add(#3/5/2026#, "s" & i, 1D, 1)
            Next
            L.MyDataTable = T
            Assert.AreEqual(3, TopluBas(L)) ' 1 + 4 + 1
            Assert.AreEqual("s6", L("N").Text)
        End Using
    End Sub

    <TestMethod>
    Public Sub AdetAlani_SatiriCogaltirSifiriAtlar()
        Using L = YeniEtiket()
            Yazi(L, "N", "x") : L("N").DataField = "Bos"
            L.AdetAlani = "Adet"
            Dim T = Tablo()
            T.Rows.Add(#3/5/2026#, "a", 1D, 2)
            T.Rows.Add(#3/5/2026#, "b", 1D, 0)
            T.Rows.Add(#3/5/2026#, "c", 1D, 3)
            L.MyDataTable = T
            Assert.AreEqual(5, TopluBas(L)) ' sayfa başına 1 etiket
        End Using
    End Sub

    <TestMethod>
    Public Sub AdetAlani_TablodaYoksaBirerAdet()
        Using L = YeniEtiket()
            Yazi(L, "N", "x") : L("N").DataField = "Bos"
            L.AdetAlani = "YokBoyleKolon"
            Dim T = Tablo()
            T.Rows.Add(#3/5/2026#, "a", 1D, 9)
            T.Rows.Add(#3/5/2026#, "b", 1D, 9)
            L.MyDataTable = T
            Assert.AreEqual(2, TopluBas(L))
        End Using
    End Sub

    <TestMethod>
    Public Sub ArdArdaIkiToplBaski_IkincisiDeBastanBaslar()
        Using L = YeniEtiket()
            Yazi(L, "N", "x") : L("N").DataField = "Bos"
            Dim T = Tablo()
            T.Rows.Add(#3/5/2026#, "a", 1D, 1)
            T.Rows.Add(#3/5/2026#, "b", 1D, 1)
            L.MyDataTable = T
            L.PrintDoc.PrintController = New PreviewPrintController
            Dim Sayfa = 0
            AddHandler L.PrintDoc.PrintPage, Sub(s, e) Sayfa += 1
            L.PrintAll(False)
            L.PrintAll(False)
            Assert.AreEqual(4, Sayfa)
        End Using
    End Sub
End Class

<TestClass>
Public Class CizimTestleri
    Inherits TestTabani

    Private Const UzunMetin As String = "Bu metin alanına tek satırda sığmayacak kadar uzun bir açıklamadır"

    <TestMethod>
    Public Sub ToBitmap_BoyutCozunurlukleOrantili()
        Using L = YeniEtiket(400, 300)
            Using B = L.ToBitmap(300)
                Assert.AreEqual(New Size(1200, 900), B.Size)
            End Using
            Using B = L.ToBitmap(203)
                Assert.AreEqual(New Size(812, 609), B.Size)
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub ToBitmap_CokluDuzendeBoslukHucreyiDaraltir()
        Using L = YeniEtiket(400, 300)
            L.CokluEtiket = True : L.EtiketSutunSayısı = 2 : L.EtiketSatırSayısı = 3
            Using B = L.ToBitmap(100)
                Assert.AreEqual(New Size(200, 100), B.Size)
            End Using

            L.EtiketYatayBosluk = 10 ' mm → 39,37 birim
            L.EtiketDikeyBosluk = 5
            Using B = L.ToBitmap(100)
                Assert.AreEqual(CInt(Math.Ceiling((400 - 10 * 3.937) / 2)), B.Width)
                Assert.AreEqual(CInt(Math.Ceiling((300 - 2 * 5 * 3.937) / 3)), B.Height)
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub WordWrap_VarsayilanAcik_KapatincaCizimDegisir()
        Using L = YeniEtiket()
            Yazi(L, "A", UzunMetin, 1, 1, 30, 20)
            Assert.IsTrue(L("A").WordWrap)
            Using Acik = L.ToBitmap(150)
                L("A").WordWrap = False
                Using Kapali = L.ToBitmap(150)
                    Assert.IsFalse(Ayni(Acik, Kapali))
                End Using
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub AutoShrink_CizimiDegistirirAmaFontuDegistirmez()
        Using L = YeniEtiket()
            Yazi(L, "A", UzunMetin, 1, 1, 30, 5)
            L("A").WordWrap = False
            Dim Punto = L("A").MyFont.Size
            Using Normal = L.ToBitmap(150)
                L("A").AutoShrink = True
                Using Kucuk = L.ToBitmap(150)
                    Assert.IsFalse(Ayni(Normal, Kucuk))
                End Using
            End Using
            Assert.AreEqual(Punto, L("A").MyFont.Size, "Otomatik küçültme şablondaki yazı boyutunu değiştirmemeli")
        End Using
    End Sub

    <TestMethod>
    Public Sub AutoShrink_SiganMetneDokunmaz()
        Using L = YeniEtiket()
            Yazi(L, "A", "kısa", 1, 1, 60, 10)
            Using Normal = L.ToBitmap(150)
                L("A").AutoShrink = True
                Using Kucuk = L.ToBitmap(150)
                    Assert.IsTrue(Ayni(Normal, Kucuk))
                End Using
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub SaveImage_PngYazar()
        Dim Dosya = GeciciDosya(".png")
        Try
            Using L = YeniEtiket()
                Yazi(L, "A", "x")
                Assert.IsTrue(L.SaveImage(Dosya, 200))
            End Using
            Using Img = Image.FromFile(Dosya)
                Assert.AreEqual(Imaging.ImageFormat.Png.Guid, Img.RawFormat.Guid)
                Assert.AreEqual(New Size(800, 600), Img.Size)
            End Using
        Finally
            File.Delete(Dosya)
        End Try
    End Sub

    <TestMethod>
    Public Sub ExportToPdf_DosyaUretirVeYaziciAyariniGeriYukler()
        Const PdfYazici As String = "Microsoft Print to PDF"
        If Not PrinterSettings.InstalledPrinters.Cast(Of String)().Contains(PdfYazici) Then
            Assert.Inconclusive("Bu makinede """ & PdfYazici & """ yazıcısı yok.")
        End If

        Dim Dosya = GeciciDosya(".pdf")
        Try
            Using L = YeniEtiket()
                Yazi(L, "A", "PDF testi")
                Dim OncekiYazici = L.PrintDoc.PrinterSettings.PrinterName

                Assert.IsTrue(L.ExportToPdf(Dosya), String.Join(" | ", Bildirimci.Mesajlar))

                Assert.AreEqual(OncekiYazici, L.PrintDoc.PrinterSettings.PrinterName)
                Assert.IsFalse(L.PrintDoc.PrinterSettings.PrintToFile)
                Assert.AreEqual(400, L.PrintDoc.DefaultPageSettings.PaperSize.Width)
            End Using
            Dim Bas = File.ReadAllBytes(Dosya).Take(4).ToArray
            Assert.AreEqual("%PDF", System.Text.Encoding.ASCII.GetString(Bas))
        Finally
            File.Delete(Dosya)
        End Try
    End Sub
End Class
