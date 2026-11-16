Imports System.Drawing
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports LabelLibrary.LabelProject
Imports ZXing

''' <summary>Barkodlar gözle değil, çizilen görüntü ZXing okuyucusuyla geri okunarak doğrulanır
''' (203 ve 300 dpi: yaygın termal yazıcı çözünürlükleri).</summary>
<TestClass>
Public Class BarkodTestleri
    Inherits TestTabani

    Private Const X0 As Single = 10 ' mm — barkodun solunda/üstünde sessiz bölge kalsın
    Private Const Y0 As Single = 10

    Private Function Ciz(Tip As LabelItem.BarcodeTypes, Veri As String, Dpi As Integer,
                         Optional W As Single = 60, Optional H As Single = 15, Optional AltYazi As Boolean = False) As Bitmap
        Using L = YeniEtiket(400, 300)
            L.AddBarcode(Veri, X0, Y0, W, H, Tip, "", "B")
            L("B").BarcodeText = AltYazi
            Return L.ToBitmap(Dpi)
        End Using
    End Function

    Private Shared Function Oku(Bmp As Bitmap, Bicim As BarcodeFormat, Optional Gs1 As Boolean = False) As String
        Dim R As New BarcodeReader
        R.Options.PossibleFormats = New List(Of BarcodeFormat) From {Bicim}
        R.Options.TryHarder = True
        R.Options.AssumeGS1 = Gs1
        Dim Sonuc = R.Decode(Bmp)
        If Sonuc Is Nothing Then
            ' ZXing'in DataMatrix/Aztec konum bulucusu geniş boş alanlı görüntüde zayıf;
            ' "saf barkod" kipi modülleri doğrudan örnekler (geometri yine doğrulanır).
            R.Options.PureBarcode = True
            Sonuc = R.Decode(Bmp)
        End If
        If Sonuc Is Nothing Then
            ' Aztec bulucusu hedef desenini görüntünün merkezinde arar: barkodu kırpıp ortala.
            R.Options.PureBarcode = False
            Using Kirpik = SiyahAlaniKirp(Bmp, 20)
                If Kirpik IsNot Nothing Then Sonuc = R.Decode(Kirpik)
            End Using
        End If
        Return If(Sonuc Is Nothing, Nothing, Sonuc.Text)
    End Function

    Private Shared Function SiyahAlaniKirp(Bmp As Bitmap, Pay As Integer) As Bitmap
        Dim MinX = Integer.MaxValue, MinY = Integer.MaxValue, MaxX = -1, MaxY = -1
        For y = 0 To Bmp.Height - 1
            For x = 0 To Bmp.Width - 1
                If Bmp.GetPixel(x, y).R < 128 Then
                    MinX = Math.Min(MinX, x) : MaxX = Math.Max(MaxX, x)
                    MinY = Math.Min(MinY, y) : MaxY = Math.Max(MaxY, y)
                End If
            Next
        Next
        If MaxX < 0 Then Return Nothing

        Dim Sonuc As New Bitmap(MaxX - MinX + 1 + 2 * Pay, MaxY - MinY + 1 + 2 * Pay)
        Using G = Graphics.FromImage(Sonuc)
            G.Clear(Color.White)
            G.DrawImage(Bmp, New Rectangle(Pay, Pay, MaxX - MinX + 1, MaxY - MinY + 1),
                        New Rectangle(MinX, MinY, MaxX - MinX + 1, MaxY - MinY + 1), GraphicsUnit.Pixel)
        End Using
        Return Sonuc
    End Function

    Private Sub OkunurMu(Tip As LabelItem.BarcodeTypes, Bicim As BarcodeFormat, Veri As String, Beklenen As String,
                         Optional W As Single = 60, Optional H As Single = 15)
        For Each Dpi In {203, 300}
            Using B = Ciz(Tip, Veri, Dpi, W, H)
                Assert.AreEqual(Beklenen, Oku(B, Bicim), Tip.ToString & " @ " & Dpi & " dpi")
            End Using
        Next
    End Sub

    <TestMethod>
    Public Sub Code128()
        OkunurMu(LabelItem.BarcodeTypes.Code128, BarcodeFormat.CODE_128, "ABC-123456", "ABC-123456")
    End Sub

    <TestMethod>
    Public Sub Code39()
        OkunurMu(LabelItem.BarcodeTypes.Code39, BarcodeFormat.CODE_39, "CODE39", "CODE39")
    End Sub

    <TestMethod>
    Public Sub Ean13_KontrolHanesiEklenir()
        OkunurMu(LabelItem.BarcodeTypes.EAN_13, BarcodeFormat.EAN_13, "400638133393", "4006381333931")
    End Sub

    <TestMethod>
    Public Sub Ean13_DogruKontrolHanesiyleVerilenVeri()
        OkunurMu(LabelItem.BarcodeTypes.EAN_13, BarcodeFormat.EAN_13, "4006381333931", "4006381333931")
    End Sub

    <TestMethod>
    Public Sub Ean13_YanlisKontrolHanesiBarkodBasmaz()
        Using B = Ciz(LabelItem.BarcodeTypes.EAN_13, "4006381333935", 300)
            Assert.IsNull(Oku(B, BarcodeFormat.EAN_13))
        End Using
    End Sub

    <TestMethod>
    Public Sub Ean8()
        OkunurMu(LabelItem.BarcodeTypes.EAN_8, BarcodeFormat.EAN_8, "9638507", "96385074", 40)
    End Sub

    <TestMethod>
    Public Sub UpcA()
        OkunurMu(LabelItem.BarcodeTypes.UPC_A, BarcodeFormat.UPC_A, "03600029145", "036000291452")
    End Sub

    <TestMethod>
    Public Sub Itf14()
        OkunurMu(LabelItem.BarcodeTypes.ITF, BarcodeFormat.ITF, "12345678901231", "12345678901231")
    End Sub

    <TestMethod>
    Public Sub Gs1_128_BastaVeDegiskenAlanAralarindaFnc1()
        Dim Beklenen = "]C1" & "0112345678901231" & "10ABC" & ChrW(29) & "21XYZ"
        For Each Dpi In {203, 300}
            Using B = Ciz(LabelItem.BarcodeTypes.GS1_128, "(01)12345678901231(10)ABC(21)XYZ", Dpi, 80)
                Assert.AreEqual(Beklenen, Oku(B, BarcodeFormat.CODE_128, Gs1:=True), Dpi & " dpi")
            End Using
        Next
    End Sub

    <TestMethod>
    Public Sub Qr()
        OkunurMu(LabelItem.BarcodeTypes.QR, BarcodeFormat.QR_CODE, "https://example.com/etiket?id=42", "https://example.com/etiket?id=42", 25, 25)
    End Sub

    <TestMethod>
    Public Sub DataMatrix()
        OkunurMu(LabelItem.BarcodeTypes.DATA_MATRIX, BarcodeFormat.DATA_MATRIX, "DM-12345", "DM-12345", 20, 20)
    End Sub

    <TestMethod>
    Public Sub Pdf417()
        OkunurMu(LabelItem.BarcodeTypes.PDF_417, BarcodeFormat.PDF_417, "PDF417 veri 123", "PDF417 veri 123", 70, 25)
    End Sub

    <TestMethod>
    Public Sub Aztec()
        OkunurMu(LabelItem.BarcodeTypes.AZTEC, BarcodeFormat.AZTEC, "AZTEC-9", "AZTEC-9", 25, 25)
    End Sub

    ''' <summary>Barkodun ortasından geçen piksel satırındaki siyah/beyaz dizilerin uzunlukları.</summary>
    Private Shared Function Diziler(B As Bitmap, Dpi As Integer, H As Single) As List(Of Integer)
        Dim Y = CInt((Y0 + H / 4) * 3.937 * Dpi / 100)
        Dim Siyah = Function(x As Integer) B.GetPixel(x, Y).R < 128
        Dim Ilk = Enumerable.Range(0, B.Width).First(Siyah)
        Dim Son = Enumerable.Range(0, B.Width).Last(Siyah)

        Dim Sonuc As New List(Of Integer)
        Dim Bas = Ilk
        For x = Ilk + 1 To Son + 1
            If x > Son OrElse Siyah(x) <> Siyah(x - 1) Then
                Sonuc.Add(x - Bas)
                Bas = x
            End If
        Next
        Return Sonuc
    End Function

    <TestMethod>
    Public Sub CubukGenislikleri_TamSayiPikselModulunKatlaridir()
        For Each Dpi In {203, 300, 600}
            Using B = Ciz(LabelItem.BarcodeTypes.Code128, "ABC-123456", Dpi)
                Dim D = Diziler(B, Dpi, 15)
                Dim Modul = D.Min
                Assert.IsTrue(Modul >= 2, Dpi & " dpi: modül " & Modul & " px")
                Assert.IsTrue(D.All(Function(n) n Mod Modul = 0), Dpi & " dpi: " & String.Join(",", D))
                ' Barkod alanına sığar (60 mm), taşmaz.
                Assert.IsTrue(D.Sum <= Math.Ceiling(60 * 3.937 * Dpi / 100), Dpi & " dpi: genişlik " & D.Sum)
            End Using
        Next
    End Sub

    <TestMethod>
    Public Sub AltYazi_AcikkenCizilirVeBarkodYineOkunur()
        Using Yazisiz = Ciz(LabelItem.BarcodeTypes.Code128, "ABC-123456", 300, AltYazi:=False),
              Yazili = Ciz(LabelItem.BarcodeTypes.Code128, "ABC-123456", 300, AltYazi:=True)
            Assert.IsFalse(Ayni(Yazisiz, Yazili))
            Assert.AreEqual("ABC-123456", Oku(Yazili, BarcodeFormat.CODE_128))
        End Using
    End Sub

    <TestMethod>
    Public Sub DarAlan_HataVermedenSigdirir()
        Using B = Ciz(LabelItem.BarcodeTypes.Code128, "ABC-123456", 100, 5)
            Dim Y = CInt((Y0 + 4) * 3.937)
            Assert.IsTrue(Enumerable.Range(0, B.Width).Any(Function(x) B.GetPixel(x, Y).R < 128))
        End Using
    End Sub

    <TestMethod>
    Public Sub BosVeri_HataMesajiCizerIstisnaFirlatmaz()
        Using B = Ciz(LabelItem.BarcodeTypes.Code128, "", 200)
            Assert.IsNull(Oku(B, BarcodeFormat.CODE_128))
        End Using
        Assert.AreEqual(0, Bildirimci.Mesajlar.Count)
    End Sub

    <TestMethod>
    Public Sub Onizleme_BarkoduYazicidaCikacakGenislikteGosterir()
        ' 1 piksel = 1 birim (1/100 inç) olan ekran benzeri yüzey; hedef yazıcı 203 dpi.
        Dim Baskida As Integer
        Using B = Ciz(LabelItem.BarcodeTypes.Code128, "ABC-123456", 203)
            Baskida = Diziler(B, 203, 15).Sum ' piksel @203 dpi
        End Using

        Using L = YeniEtiket(), Ekran As New Bitmap(400, 300), G = Graphics.FromImage(Ekran)
            G.Clear(Color.White)
            L.AddBarcode("ABC-123456", X0, Y0, 60, 15, LabelItem.BarcodeTypes.Code128, "", "B")
            L("B").BarcodeText = False
            L("B").Yazdır(G, 0, 0, 203)

            Dim EkrandakiGenislik = Diziler(Ekran, 100, 15).Sum
            Assert.AreEqual(Baskida * 100.0 / 203, EkrandakiGenislik, 2.0)
        End Using
    End Sub

    <TestMethod>
    Public Sub KontrolHanesi()
        Assert.AreEqual("1"c, LabelItem.Gs1KontrolHanesi("400638133393"))
        Assert.AreEqual("4"c, LabelItem.Gs1KontrolHanesi("9638507"))
        Assert.AreEqual("2"c, LabelItem.Gs1KontrolHanesi("03600029145"))
    End Sub
End Class

''' <summary>Barkodun ToBitmap dışındaki iki gerçek çizim yolu: yazıcı Graphics'i ve tasarım ekranı.</summary>
<TestClass>
Public Class BarkodCizimYoluTestleri
    Inherits TestTabani

    Private Shared Function Oku(Bmp As Bitmap, Bicim As BarcodeFormat) As String
        Dim R As New BarcodeReader
        R.Options.PossibleFormats = New List(Of BarcodeFormat) From {Bicim}
        R.Options.TryHarder = True
        Dim Sonuc = R.Decode(Bmp)
        Return If(Sonuc Is Nothing, Nothing, Sonuc.Text)
    End Function

    <TestMethod>
    Public Sub BaskiYolu_OnizlemeSayfasindakiBarkodlarOkunur()
        Dim Log = GeciciDosya(".log")
        Using L = YeniEtiket(400, 300)
            L.LogFilePath = Log
            L.AddBarcode("ABC-123456", 10, 10, 60, 15, LabelItem.BarcodeTypes.Code128, "", "B1")
            L.AddBarcode("QR verisi 42", 10, 35, 25, 25, LabelItem.BarcodeTypes.QR, "", "B2")

            Dim Onizleme As New Printing.PreviewPrintController
            L.PrintDoc.PrintController = Onizleme
            L.Print(False)

            Dim Sayfalar = Onizleme.GetPreviewPageInfo()
            Assert.AreEqual(1, Sayfalar.Length)

            ' Sayfa görüntüsünü (metafile) 300 dpi'ye rasterleştir.
            Dim Boyut = Sayfalar(0).PhysicalSize ' 1/100 inç
            Using Bmp As New Bitmap(Boyut.Width * 3, Boyut.Height * 3), G = Graphics.FromImage(Bmp)
                G.Clear(Color.White)
                G.DrawImage(Sayfalar(0).Image, 0, 0, Bmp.Width, Bmp.Height)
                Assert.AreEqual("ABC-123456", Oku(Bmp, BarcodeFormat.CODE_128))
                Assert.AreEqual("QR verisi 42", Oku(Bmp, BarcodeFormat.QR_CODE))
            End Using
        End Using
        Assert.IsFalse(IO.File.Exists(Log), "Baskı sırasında hata loglandı")
    End Sub

    <TestMethod>
    Public Sub TasarimEkrani_BarkodVeAyraclarHatasizCizilir()
        Dim Log = GeciciDosya(".log")
        Using L = YeniEtiket(400, 300), Kutu As New Windows.Forms.PictureBox
            L.LogFilePath = Log
            L.CokluEtiket = True : L.EtiketSatırSayısı = 1 : L.EtiketSutunSayısı = 2
            L.EtiketYatayBosluk = 5
            L.AddBarcode("QR verisi 42", 5, 5, 25, 25, LabelItem.BarcodeTypes.QR, "", "B")
            L.PBox = Kutu
            L.ZoomFactor = 4

            Assert.AreEqual(New Size(1600, 1200), Kutu.Size)
            Using Bmp As New Bitmap(Kutu.Width, Kutu.Height)
                Using G = Graphics.FromImage(Bmp)
                    G.Clear(Color.White)
                End Using
                Kutu.DrawToBitmap(Bmp, New Rectangle(Point.Empty, Kutu.Size))
                Assert.AreEqual("QR verisi 42", Oku(Bmp, BarcodeFormat.QR_CODE))

                ' Boşluklu iki sütun: boşluğun iki kenarında birer ayraç çizgisi olmalı.
                Dim Y = Bmp.Height - 40
                Dim Koyu = Enumerable.Range(0, Bmp.Width).Where(Function(x) Bmp.GetPixel(x, Y).GetBrightness < 0.5F).ToList
                Assert.IsTrue(Koyu.Count > 0 AndAlso Koyu.Max - Koyu.Min > 5 * 3.937 * 4 - 8, "Ayraçlar: " & String.Join(",", Koyu))
            End Using
        End Using
        Assert.IsFalse(IO.File.Exists(Log), "Tasarım ekranı çiziminde hata loglandı")
    End Sub

    <TestMethod>
    Public Sub Qr_TurkceKarakterlerKorunur()
        Const Veri As String = "ŞİĞÜÇÖ ığüşöç"
        Using L = YeniEtiket(400, 300)
            L.AddBarcode(Veri, 10, 10, 30, 30, LabelItem.BarcodeTypes.QR, "", "B")
            Using Bmp = L.ToBitmap(300)
                Assert.AreEqual(Veri, Oku(Bmp, BarcodeFormat.QR_CODE))
            End Using
        End Using
    End Sub
End Class
