Imports System.ComponentModel
Imports System.Data
Imports System.Drawing
Imports System.Drawing.Printing
Imports System.IO
Imports System.Reflection
Imports WF = System.Windows.Forms
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports LabelLibrary.LabelProject
Imports ZXing

''' <summary>Önizleme denetleyicisiyle (kağıt harcamadan) baskı ve ortak yardımcılar.</summary>
Public MustInherit Class BaskiTabani
    Inherits TestTabani

    ''' <summary>Toplu baskıyı çalıştırır; her sayfa çizildikten sonra SayfaSonu çağrılır.</summary>
    Protected Shared Function TopluBas(L As Label, Optional SayfaSonu As Action = Nothing) As Integer
        Dim Sayfa = 0
        L.PrintDoc.PrintController = New PreviewPrintController
        AddHandler L.PrintDoc.PrintPage, Sub(s, e)
                                             Sayfa += 1
                                             If SayfaSonu IsNot Nothing Then SayfaSonu()
                                         End Sub
        L.PrintAll(False)
        Return Sayfa
    End Function

    Protected Shared Function Koyu(B As Bitmap, X As Integer, Y As Integer) As Boolean
        Return B.GetPixel(X, Y).GetBrightness < 0.5F
    End Function

    Protected Shared Function KoyuSayisi(B As Bitmap, Alan As Rectangle) As Integer
        Dim N = 0
        For y = Alan.Top To Alan.Bottom - 1
            For x = Alan.Left To Alan.Right - 1
                If Koyu(B, x, y) Then N += 1
            Next
        Next
        Return N
    End Function

    Protected Shared Function PngBayt(W As Integer, H As Integer, Renk As Color) As Byte()
        Using B As New Bitmap(W, H), g = Graphics.FromImage(B), MS As New MemoryStream
            g.Clear(Renk)
            B.Save(MS, Imaging.ImageFormat.Png)
            Return MS.ToArray
        End Using
    End Function
End Class

<TestClass>
Public Class IfadeTestleri
    Inherits BaskiTabani

    Private Shared Function Stok() As DataTable
        Dim T As New DataTable
        T.Columns.Add("STOK", GetType(String))
        T.Columns.Add("RENK", GetType(String))
        T.Columns.Add("KILO", GetType(Decimal))
        T.Columns.Add("ADET", GetType(Integer))
        T.Rows.Add("Fermuar", "Siyah", 1.5D, 1)
        T.Rows.Add("Kursör", DBNull.Value, 2D, 3)
        T.Rows.Add("Stoper", "Beyaz", 0.25D, 2)
        Return T
    End Function

    <TestMethod>
    Public Sub Ifade_KolonlarBicimVeEtiketSayaclari()
        Using L = YeniEtiket()
            Yazi(L, "A", "x") : L("A").Ifade = "{STOK} - {RENK} ({KILO:N2} kg)"
            Yazi(L, "N", "x") : L("N").Ifade = "{ETIKETNO}/{TOPLAM}"
            L.MyDataTable = Stok()

            Dim Gorulen As New List(Of String)
            Assert.AreEqual(3, TopluBas(L, Sub() Gorulen.Add(L("A").Text & "|" & L("N").Text)))

            Assert.AreEqual("Fermuar - Siyah (1,50 kg)|1/3", Gorulen(0))
            Assert.AreEqual("Kursör -  (2,00 kg)|2/3", Gorulen(1), "DBNull boş metin olmalı")
            Assert.AreEqual("Stoper - Beyaz (0,25 kg)|3/3", Gorulen(2))
            Assert.AreEqual("{STOK} - {RENK} ({KILO:N2} kg)", L("A").Ifade, "İfade baskıdan sonra da durmalı")
        End Using
    End Sub

    <TestMethod>
    Public Sub Ifade_VeriYokkenKolonParcasiOlduguGibiKalir()
        Using L = YeniEtiket()
            Yazi(L, "A", "x") : L("A").Ifade = "{STOK} {TARIH:yyyy} {BILINMEYEN}"
            Using B = L.ToBitmap(100)
            End Using
            Assert.AreEqual("{STOK} " & Date.Now.Year & " {BILINMEYEN}", L("A").Text)
        End Using
    End Sub

    <TestMethod>
    Public Sub Ifade_OlmayanOgeninMetniDegismez()
        Using L = YeniEtiket()
            Yazi(L, "A", "Fiyat {0} {STOK}")      ' Ifade boş: Text içindeki süslü parantezlere dokunulmaz
            L.MyDataTable = Stok()
            TopluBas(L)
            Assert.AreEqual("Fiyat {0} {STOK}", L("A").Text)
        End Using
    End Sub

    <TestMethod>
    Public Sub Ifade_GecersizBicimBaskiyiKesmez()
        Using L = YeniEtiket()
            Yazi(L, "A", "x") : L("A").Ifade = "{ETIKETNO:Q9}-{STOK}"
            L.MyDataTable = Stok()
            Assert.AreEqual(3, TopluBas(L))
            StringAssert.EndsWith(L("A").Text, "-Stoper")
        End Using
    End Sub

    <TestMethod>
    Public Sub Sayac_EtiketSirasindanHesaplanirTekrarBaskidaKaymaz()
        Using L = YeniEtiket()
            Yazi(L, "S", "x") : L("S").Ifade = "SN{SAYAC:0000}"
            L.SayacBaslangic = 100
            L.SayacArtis = 5
            L.MyDataTable = Stok()

            For Tur = 1 To 2
                Dim Gorulen As New List(Of String)
                L.PrintDoc.PrintController = New PreviewPrintController
                Dim Isleyici As PrintPageEventHandler = Sub(s, e) Gorulen.Add(L("S").Text)
                AddHandler L.PrintDoc.PrintPage, Isleyici
                L.PrintAll(False)
                RemoveHandler L.PrintDoc.PrintPage, Isleyici
                CollectionAssert.AreEqual({"SN0100", "SN0105", "SN0110"}, Gorulen.ToArray, "Tur " & Tur)
            Next
            Assert.AreEqual(3, L.SonBaskiAdedi)
        End Using
    End Sub

    <TestMethod>
    Public Sub Sayac_BarkodaDaUygulanir()
        Using L = YeniEtiket()
            L.AddBarcode("", 5, 5, 60, 15, LabelItem.BarcodeTypes.Code128, "", "B")
            L("B").Ifade = "LOT{SAYAC:000}"
            L.SayacBaslangic = 7
            Using B = L.ToBitmap(300)
                Dim Okuyucu As New BarcodeReader
                Okuyucu.Options.TryHarder = True
                Assert.AreEqual("LOT007", Okuyucu.Decode(B)?.Text)
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub SayfaNo_CokluDuzendeSayfaIleArtar()
        Using L = YeniEtiket()
            Yazi(L, "P", "x") : L("P").Ifade = "{SAYFA}"
            L.CokluEtiket = True
            L.EtiketSatırSayısı = 2
            L.EtiketSutunSayısı = 1
            L.MyDataTable = Stok()

            Dim Gorulen As New List(Of String)
            Assert.AreEqual(2, TopluBas(L, Sub() Gorulen.Add(L("P").Text)))
            CollectionAssert.AreEqual({"1", "2"}, Gorulen.ToArray)
        End Using
    End Sub

    <TestMethod>
    Public Sub Gorunurluk_KosulSaglanmayanSatirdaOgeBasilmaz()
        Using L = YeniEtiket()
            Yazi(L, "G", "COKLU") : L("G").GorunurlukKosulu = "ADET > 1 AND RENK IS NOT NULL"
            Yazi(L, "H", "HEP", 1, 10)
            L.MyDataTable = Stok()

            Dim Etiketler = L.ToZplAll(203, Label.ZplModu.Yerel).Split({"^XZ"}, StringSplitOptions.RemoveEmptyEntries).
                              Where(Function(e) e.Contains("^XA")).ToArray
            Assert.AreEqual(3, Etiketler.Length)
            Assert.IsFalse(Etiketler(0).Contains("COKLU"), "ADET = 1")
            Assert.IsFalse(Etiketler(1).Contains("COKLU"), "RENK boş")
            Assert.IsTrue(Etiketler(2).Contains("COKLU"))
            Assert.IsTrue(Etiketler.All(Function(e) e.Contains("HEP")))
        End Using
    End Sub

    <TestMethod>
    Public Sub Gorunurluk_HataliKosulVeVerisizCizimdeOgeGorunur()
        Using L = YeniEtiket()
            Yazi(L, "G", "BOZUK") : L("G").GorunurlukKosulu = "bu geçerli bir koşul değil (("
            L.MyDataTable = Stok()
            Assert.IsTrue(L.ToZplAll(203, Label.ZplModu.Yerel).Contains("BOZUK"))

            L("G").GorunurlukKosulu = "ADET > 100"
            Assert.IsFalse(L.ToZplAll(203, Label.ZplModu.Yerel).Contains("BOZUK"))
            Assert.IsTrue(L.ToZpl(203, Label.ZplModu.Yerel).Contains("BOZUK"), "Veri satırı yokken koşul uygulanmaz")
        End Using
    End Sub

    <TestMethod>
    Public Sub Olaylar_IlerlemeBildirilirVeIptalIsiKeser()
        Using L = YeniEtiket()
            Yazi(L, "A", "x") : L("A").DataField = "STOK"
            L.MyDataTable = Stok()

            Dim Gorulen As New List(Of String)
            Dim Bitis As Label.BaskiTamamlandiEventArgs = Nothing
            AddHandler L.EtiketBasiliyor, Sub(s, e)
                                              Gorulen.Add(e.EtiketNo & "/" & e.Toplam & ":" & CStr(e.Satir("STOK")))
                                              If e.EtiketNo = 3 Then e.Cancel = True
                                          End Sub
            AddHandler L.BaskiTamamlandi, Sub(s, e) Bitis = e

            TopluBas(L)

            CollectionAssert.AreEqual({"1/3:Fermuar", "2/3:Kursör", "3/3:Stoper"}, Gorulen.ToArray)
            Assert.IsNotNull(Bitis)
            Assert.IsTrue(Bitis.Iptal)
            Assert.AreEqual(2, Bitis.BasilanEtiket)
            Assert.AreEqual(2, L.SonBaskiAdedi)
            Assert.AreEqual("Kursör", L("A").Text, "İptal edilen etiketin verisi uygulanmamalı")
        End Using
    End Sub
End Class

<TestClass>
Public Class ResimVeriTestleri
    Inherits BaskiTabani

    ' Resim alanı: etiketin sol üstünde 20x20 mm; 100 dpi'de yaklaşık 79x79 piksel.
    Private Shared ReadOnly Alan As New Rectangle(10, 10, 55, 55)

    Private Function ResimliEtiket() As Label
        Dim L = YeniEtiket()
        L.AddImage(Nothing, 0, 0, 20, 20, False, "R")
        L("R").DataField = "Resim"
        Return L
    End Function

    <TestMethod>
    Public Sub VeriAlanindakiBaytlarBasilirSablonaGomulmez()
        Using L = ResimliEtiket()
            Dim T As New DataTable
            T.Columns.Add("Resim", GetType(Byte()))
            T.Rows.Add(New Object() {PngBayt(8, 8, Color.Black)})
            L.MyDataTable = T
            TopluBas(L)

            Using B = L.ToBitmap(100)
                Assert.IsTrue(KoyuSayisi(B, Alan) > Alan.Width * Alan.Height * 0.9)
            End Using
            Assert.IsNull(L("R").Image, "Satırın resmi şablona gömülü resmin yerine yazılmamalı")
            Assert.IsFalse(L.WriteXMLToString().Contains("<Resim"))
        End Using
    End Sub

    <TestMethod>
    Public Sub BosSatirOncekiSatirinResminiBasmaz()
        Using L = ResimliEtiket()
            Dim T As New DataTable
            T.Columns.Add("Resim", GetType(Byte()))
            T.Rows.Add(New Object() {PngBayt(8, 8, Color.Black)})
            T.Rows.Add(New Object() {DBNull.Value})
            L.MyDataTable = T
            TopluBas(L)

            Using B = L.ToBitmap(100)
                Assert.AreEqual(0, KoyuSayisi(B, Alan))
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub DosyaYoluAlaniBasilirDosyaKilitlenmezEksikDosyaBaskiyiKesmez()
        Dim Dosya = GeciciDosya(".png")
        File.WriteAllBytes(Dosya, PngBayt(8, 8, Color.Black))
        Try
            Using L = ResimliEtiket()
                Dim T As New DataTable
                T.Columns.Add("Resim", GetType(String))
                T.Rows.Add("C:\yok\boyle\dosya.png")
                T.Rows.Add(Dosya)
                L.MyDataTable = T

                Assert.AreEqual(2, TopluBas(L))
                Using B = L.ToBitmap(100)
                    Assert.IsTrue(KoyuSayisi(B, Alan) > 0)
                End Using

                File.Delete(Dosya)      ' kilitliyse burada istisna fırlar
                Assert.IsFalse(File.Exists(Dosya))
            End Using
        Finally
            If File.Exists(Dosya) Then File.Delete(Dosya)
        End Try
    End Sub

    <TestMethod>
    Public Sub ImageFile_GoreliYolSablonKlasorundenOkunurZoomOraniKorur()
        Dim Klasor = Path.Combine(Path.GetTempPath, "LabelLibrary.Tests." & Guid.NewGuid.ToString("N"))
        Directory.CreateDirectory(Klasor)
        Try
            File.WriteAllBytes(Path.Combine(Klasor, "logo.png"), PngBayt(100, 10, Color.Black))
            Using L = YeniEtiket()
                L.AddImage(Nothing, 0, 0, 20, 20, False, "R")
                L("R").ImageFile = "logo.png"
                L("R").ImageSizeMode = LabelItem.ImageSizeModes.Zoom
                L.WriteXML(Path.Combine(Klasor, "sablon.xml"))

                Using L2 = YeniEtiket()
                    L2.ReadXML(Path.Combine(Klasor, "sablon.xml"))
                    Assert.AreEqual("logo.png", L2("R").ImageFile)
                    Assert.AreEqual(LabelItem.ImageSizeModes.Zoom, L2("R").ImageSizeMode)

                    Using B = L2.ToBitmap(100)
                        Assert.IsTrue(Koyu(B, 39, 39), "Resim alanın ortasında olmalı")
                        Assert.IsFalse(Koyu(B, 39, 10), "10:1 resim kare alanı doldurmamalı")
                    End Using

                    L2("R").ImageSizeMode = LabelItem.ImageSizeModes.Stretch
                    Using B = L2.ToBitmap(100)
                        Assert.IsTrue(Koyu(B, 39, 10), "Stretch alanı doldurur")
                    End Using
                End Using
            End Using
        Finally
            Directory.Delete(Klasor, True)
        End Try
    End Sub
End Class

''' <summary>Veritabanı olmadan sorgu yolunu sınayan sahte bağlantı: komut, verilen tabloyu okuyucu olarak döner.</summary>
Public Class SahteBaglanti
    Implements IDbConnection

    Public Sonuc As New DataTable
    ''' <summary>Sonuc'a (kısıt yüzünden) eklenemeyen, anahtarı tekrar eden ek satırlar.</summary>
    Public AnahtarsizSatirlar As Object()() = New Object()() {}
    Public SonKomut As SahteKomut
    Public AcilmaSayisi As Integer
    Public KapanmaSayisi As Integer
    Private mDurum As ConnectionState = ConnectionState.Closed

    Public Property ConnectionString As String Implements IDbConnection.ConnectionString
    Public ReadOnly Property ConnectionTimeout As Integer Implements IDbConnection.ConnectionTimeout
        Get
            Return 0
        End Get
    End Property
    Public ReadOnly Property Database As String Implements IDbConnection.Database
        Get
            Return "sahte"
        End Get
    End Property
    Public ReadOnly Property State As ConnectionState Implements IDbConnection.State
        Get
            Return mDurum
        End Get
    End Property

    Public Sub Open() Implements IDbConnection.Open
        mDurum = ConnectionState.Open
        AcilmaSayisi += 1
    End Sub
    Public Sub Close() Implements IDbConnection.Close
        mDurum = ConnectionState.Closed
        KapanmaSayisi += 1
    End Sub
    Public Function CreateCommand() As IDbCommand Implements IDbConnection.CreateCommand
        SonKomut = New SahteKomut(Me)
        Return SonKomut
    End Function
    Public Function BeginTransaction() As IDbTransaction Implements IDbConnection.BeginTransaction
        Throw New NotSupportedException
    End Function
    Public Function BeginTransaction(il As IsolationLevel) As IDbTransaction Implements IDbConnection.BeginTransaction
        Throw New NotSupportedException
    End Function
    Public Sub ChangeDatabase(databaseName As String) Implements IDbConnection.ChangeDatabase
    End Sub
    Public Sub Dispose() Implements IDisposable.Dispose
    End Sub
End Class

Public Class SahteKomut
    Implements IDbCommand

    Private ReadOnly Sahip As SahteBaglanti
    Private ReadOnly Gercek As New SqlClient.SqlCommand      ' yalnızca parametre koleksiyonu için
    Public Hata As Exception

    Public Sub New(Sahip As SahteBaglanti)
        Me.Sahip = Sahip
    End Sub

    Public Property CommandText As String Implements IDbCommand.CommandText
    Public Property CommandTimeout As Integer Implements IDbCommand.CommandTimeout
    Public Property CommandType As CommandType Implements IDbCommand.CommandType
    Public Property Connection As IDbConnection Implements IDbCommand.Connection
    Public Property Transaction As IDbTransaction Implements IDbCommand.Transaction
    Public Property UpdatedRowSource As UpdateRowSource Implements IDbCommand.UpdatedRowSource
    Public ReadOnly Property Parameters As IDataParameterCollection Implements IDbCommand.Parameters
        Get
            Return Gercek.Parameters
        End Get
    End Property

    Public Function CreateParameter() As IDbDataParameter Implements IDbCommand.CreateParameter
        Return New SqlClient.SqlParameter
    End Function
    Public Function ExecuteReader() As IDataReader Implements IDbCommand.ExecuteReader
        If Sahip.State <> ConnectionState.Open Then Throw New InvalidOperationException("Bağlantı kapalı")
        If CommandText.Contains("HATA") Then Throw New InvalidOperationException("sorgu hatası")
        ' Okuyucu şeması Sonuc'tan (anahtar, MaxLength dahil), satırlar Sonuc + ek satırlardan gelir.
        Dim Kopya As DataTable = Sahip.Sonuc.Copy()
        Kopya.Constraints.Clear()
        For Each Satir In Sahip.AnahtarsizSatirlar
            Kopya.Rows.Add(Satir)
        Next
        Return New SemaliOkuyucu(Sahip.Sonuc, Kopya.CreateDataReader())
    End Function
    Public Function ExecuteReader(behavior As CommandBehavior) As IDataReader Implements IDbCommand.ExecuteReader
        Return ExecuteReader()
    End Function
    Public Function ExecuteNonQuery() As Integer Implements IDbCommand.ExecuteNonQuery
        Throw New NotSupportedException
    End Function
    Public Function ExecuteScalar() As Object Implements IDbCommand.ExecuteScalar
        Throw New NotSupportedException
    End Function
    Public Sub Cancel() Implements IDbCommand.Cancel
    End Sub
    Public Sub Prepare() Implements IDbCommand.Prepare
    End Sub
    Public Sub Dispose() Implements IDisposable.Dispose
    End Sub
End Class

<TestClass>
Public Class SorguTestleri
    Inherits BaskiTabani

    <TestMethod>
    Public Sub VeriYukle_ParametreleriBaglarTabloyuDoldururBaglantiyiKapatir()
        Using L = YeniEtiket()
            L.SQLString = "SELECT AD FROM T WHERE KOD = @Kod AND TIP = @Tip"
            L.ParameterTable.Rows.Add("@Kod", "A1")
            L.ParameterTable.Rows.Add("@Tip", "#TIP")

            Dim B As New SahteBaglanti
            B.Sonuc.Columns.Add("AD")
            B.Sonuc.Rows.Add("Bir")
            B.Sonuc.Rows.Add("İki")

            Assert.IsTrue(L.VeriYukle(B, New Dictionary(Of String, Object) From {{"@Tip", 7}}), String.Join(" | ", Bildirimci.Mesajlar))

            Assert.AreEqual(2, L.MyDataTable.Rows.Count)
            Assert.AreEqual("İki", CStr(L.MyDataTable.Rows(1)("AD")))
            Assert.AreEqual(L.SQLString, B.SonKomut.CommandText)

            Dim P = B.SonKomut.Parameters
            Assert.AreEqual(2, P.Count)
            Assert.AreEqual("A1", CType(P("@Kod"), IDataParameter).Value, "Şablondaki değer")
            Assert.AreEqual(7, CType(P("@Tip"), IDataParameter).Value, "Çağıranın verdiği değer şablondakinin yerine geçer")

            Assert.AreEqual(1, B.AcilmaSayisi)
            Assert.AreEqual(1, B.KapanmaSayisi, "Kapalı verilen bağlantı kapatılmalı")
        End Using
    End Sub

    <TestMethod>
    Public Sub VeriYukle_AyniAnahtarliSatirlarKorunurKisitTasinmaz()
        Using L = YeniEtiket()
            L.SQLString = "SELECT KOD, AD FROM T JOIN U ON 1=1"
            Dim B As New SahteBaglanti
            ' Okuyucunun şeması KOD'u anahtar gösterir; kayıtlar ise tekrar eder (birleştirmeli sorgu).
            B.Sonuc.Columns.Add("KOD", GetType(String))
            B.Sonuc.Columns.Add("AD", GetType(String))
            B.Sonuc.Columns("KOD").MaxLength = 3
            B.Sonuc.Columns("KOD").AllowDBNull = False
            B.Sonuc.PrimaryKey = {B.Sonuc.Columns("KOD")}
            B.Sonuc.Rows.Add("A", "bir")
            B.AnahtarsizSatirlar = {New Object() {"A", "iki"}, New Object() {"A", "üç"}}

            Assert.IsTrue(L.VeriYukle(B), String.Join(" | ", Bildirimci.Mesajlar))
            Assert.AreEqual(3, L.MyDataTable.Rows.Count, "Aynı anahtarlı satırlar birleşmemeli")
            Assert.AreEqual(0, L.MyDataTable.Constraints.Count)
            Assert.AreEqual(0, L.MyDataTable.PrimaryKey.Length)
            Assert.IsTrue(L.MyDataTable.Columns("KOD").AllowDBNull)
            Assert.AreEqual(-1, L.MyDataTable.Columns("KOD").MaxLength)
        End Using
    End Sub

    <TestMethod>
    Public Sub VeriYukle_AcikBaglantiAcikKalirHataFalseDoner()
        Using L = YeniEtiket()
            Dim B As New SahteBaglanti
            B.Sonuc.Columns.Add("AD")
            B.Open()

            L.SQLString = "SELECT 1"
            Assert.IsTrue(L.VeriYukle(B))
            Assert.AreEqual(0, B.KapanmaSayisi)

            Dim Onceki = L.MyDataTable
            L.SQLString = "HATA"
            Assert.IsFalse(L.VeriYukle(B))
            Assert.AreSame(Onceki, L.MyDataTable, "Hata olursa eski veri durur")
            Assert.IsTrue(Bildirimci.Mesajlar.Any(Function(m) m.Contains("sorgu hatası")))

            L.SQLString = ""
            Assert.IsFalse(L.VeriYukle(B))
        End Using
    End Sub

    <TestMethod>
    Public Sub VeriYukle_SonucuTopluBaskidaKullanilir()
        Using L = YeniEtiket()
            Yazi(L, "A", "x") : L("A").DataField = "AD"
            L.SQLString = "SELECT AD FROM T"
            Dim B As New SahteBaglanti
            B.Sonuc.Columns.Add("AD")
            B.Sonuc.Rows.Add("Bir")
            B.Sonuc.Rows.Add("İki")
            B.Sonuc.Rows.Add("Üç")

            Assert.IsTrue(L.VeriYukle(B))
            Assert.AreEqual(3, TopluBas(L))
            Assert.AreEqual("Üç", L("A").Text)
        End Using
    End Sub
End Class

<TestClass>
Public Class SekilTestleri
    Inherits BaskiTabani

    ' 100 dpi: 1 mm ≈ 3,94 piksel. Şekil 5..25 mm → 20..98 piksel; merkez 59.
    <TestMethod>
    Public Sub Elips_CerceveVeDolgu()
        Using L = YeniEtiket()
            L.AddEllipse(5, 5, 20, 20, Color.Black, 2, Nothing, "E")
            Using B = L.ToBitmap(100)
                Assert.IsFalse(Koyu(B, 59, 59), "Dolgusuz elipsin ortası boş")
                Assert.IsTrue(KoyuSayisi(B, New Rectangle(17, 55, 8, 8)) > 0, "Sol kenarda çerçeve")
                Assert.IsFalse(Koyu(B, 22, 22), "Köşe elipsin dışında")
            End Using

            L("E").FillColor = Color.Black
            Using B = L.ToBitmap(100)
                Assert.IsTrue(Koyu(B, 59, 59))
                Assert.IsFalse(Koyu(B, 22, 22))
            End Using
            Assert.AreEqual(LabelItem.ItemType.Ellipse, L("E").Type)
        End Using
    End Sub

    <TestMethod>
    Public Sub Kutu_VarsayilanDolgusuzDolguVeYuvarlakKose()
        Using L = YeniEtiket()
            L.AddBox(5, 5, 20, 20, Color.Black, 2, "K")
            Assert.AreEqual(Color.Transparent, L("K").FillColor)
            Using B = L.ToBitmap(100)
                Assert.IsFalse(Koyu(B, 59, 59), "Eski kutular dolgusuz kalmalı")
                Assert.IsTrue(Koyu(B, 20, 20), "Köşeli kutunun köşesi çizilir")
            End Using

            L("K").FillColor = Color.Black
            L("K").CornerRadius = 6
            Using B = L.ToBitmap(100)
                Assert.IsTrue(Koyu(B, 59, 59))
                Assert.IsFalse(Koyu(B, 20, 20), "Yuvarlak köşede köşe noktası boş kalır")
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub AddRoundedBox_OzellikleriAtar()
        Using L = YeniEtiket()
            L.AddRoundedBox(1, 2, 30, 10, Color.Blue, 3, 1.5F, Color.Yellow, "RB")
            Assert.AreEqual(LabelItem.ItemType.Box, L("RB").Type)
            Assert.AreEqual(3.0F, L("RB").CornerRadius)
            Assert.AreEqual(Color.Yellow.ToArgb, L("RB").FillColor.ToArgb)
            Assert.AreEqual(1.5F, L("RB").LineWidth)
        End Using
    End Sub

    <TestMethod>
    Public Sub Dondurme_SerbestAciKabulEdilirVeCizimiDegistirir()
        Using L = YeniEtiket()
            L.AddBox(20, 20, 30, 4, Color.Black, 1, "K")
            L("K").FillColor = Color.Black

            L("K").RotationDeg = 45 : Assert.AreEqual(45, L("K").RotationDeg)
            L("K").RotationDeg = 450 : Assert.AreEqual(90, L("K").RotationDeg)
            L("K").RotationDeg = -90 : Assert.AreEqual(270, L("K").RotationDeg)

            L("K").RotationDeg = 0
            Using B0 = L.ToBitmap(100)
                ' Yatay çubuk: merkez (35 mm, 22 mm) → (138, 87); sağ ucu koyu, merkezin altı boş.
                Assert.IsTrue(Koyu(B0, 190, 87))
                Assert.IsFalse(Koyu(B0, 138, 120))

                L("K").RotationDeg = 45
                Using B45 = L.ToBitmap(100)
                    Assert.IsFalse(Ayni(B0, B45))
                    Assert.IsTrue(Koyu(B45, 138, 87), "Merkez sabit kalır")
                    Assert.IsFalse(Koyu(B45, 190, 87), "Yatay uç artık boş")
                    Assert.IsTrue(Koyu(B45, 138 + 30, 87 + 30), "Çubuk sağ alta uzanır (saat yönü)")
                End Using
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub HitTest_DondurulmusOgeVeCizgi()
        Using L = YeniEtiket()
            L.AddBox(20, 20, 30, 4, Color.Black, 1, "K")
            Dim K = L("K")
            Dim M As New PointF(35 * 3.937F, 22 * 3.937F)

            Assert.IsTrue(K.HitTest(New PointF(M.X + 50, M.Y)))
            K.RotationDeg = 90
            Assert.IsFalse(K.HitTest(New PointF(M.X + 50, M.Y)), "Dik dönünce yatay uç boşalır")
            Assert.IsTrue(K.HitTest(New PointF(M.X, M.Y + 50)))
            K.RotationDeg = 45
            Assert.IsTrue(K.HitTest(New PointF(M.X + 35, M.Y + 35)))
            Assert.IsFalse(K.HitTest(New PointF(M.X + 35, M.Y - 35)))

            L.AddLine(0, 40, 50, 0, Color.Black, 1, "C")
            Assert.IsTrue(L("C").HitTest(New PointF(100, 40 * 3.937F + 2)), "Sıfır kalınlıklı çizgi yakınından tıklanabilmeli")
            Assert.IsFalse(L("C").HitTest(New PointF(100, 40 * 3.937F + 10)))
        End Using
    End Sub
End Class

<TestClass>
Public Class SablonSurumTestleri
    Inherits BaskiTabani

    Private Function Ornek() As Label
        Dim L = YeniEtiket()
        Yazi(L, "T", "x")
        L("T").Ifade = "{STOK} <&> ""{SAYAC:000}"""
        L("T").GorunurlukKosulu = "ADET > 1 AND AD <> ''"
        L("T").RotationDeg = 33
        L.AddEllipse(5, 5, 10, 8, Color.Red, 0.5F, Color.FromArgb(128, 10, 20, 30), "E")
        L.AddRoundedBox(1, 1, 30, 10, Color.Black, 2.5F, 1, Nothing, "K")
        L.AddImage(Nothing, 0, 0, 5, 5, False, "R")
        L("R").ImageFile = "resimler\logo.png"
        L("R").ImageSizeMode = LabelItem.ImageSizeModes.Zoom
        L.SayacBaslangic = 1000
        L.SayacArtis = -2
        L.AddGuide(True, 12.5F)
        L.AddGuide(False, 30)
        Return L
    End Function

    Private Shared Sub Dogrula(G As Label)
        Assert.AreEqual("{STOK} <&> ""{SAYAC:000}""", G("T").Ifade)
        Assert.AreEqual("ADET > 1 AND AD <> ''", G("T").GorunurlukKosulu)
        Assert.AreEqual(33, G("T").RotationDeg)
        Assert.AreEqual(LabelItem.ItemType.Ellipse, G("E").Type)
        Assert.AreEqual(Color.FromArgb(128, 10, 20, 30).ToArgb, G("E").FillColor.ToArgb)
        Assert.AreEqual(2.5F, G("K").CornerRadius)
        Assert.AreEqual(Color.Transparent.ToArgb, G("K").FillColor.ToArgb)
        Assert.AreEqual("resimler\logo.png", G("R").ImageFile)
        Assert.AreEqual(LabelItem.ImageSizeModes.Zoom, G("R").ImageSizeMode)
        Assert.AreEqual(1000L, G.SayacBaslangic)
        Assert.AreEqual(-2L, G.SayacArtis)
        CollectionAssert.AreEqual({12.5F}, G.VerticalGuides.ToArray)
        CollectionAssert.AreEqual({30.0F}, G.HorizontalGuides.ToArray)
        Assert.AreEqual(Label.SablonSurumu, G.OkunanSablonSurumu)
    End Sub

    <TestMethod>
    Public Sub Xml_YeniOzelliklerGidisDonus()
        Using L = Ornek(), L2 = YeniEtiket()
            Dim Xml = L.WriteXMLToString()
            StringAssert.Contains(Xml, "<Etiket Surum=""" & Label.SablonSurumu & """")
            L2.ReadXMLFromStr(Xml)
            Dogrula(L2)
        End Using
    End Sub

    <TestMethod>
    Public Sub Json_YeniOzelliklerGidisDonus()
        Dim Dosya = GeciciDosya(".json")
        Try
            Using L = Ornek(), L2 = YeniEtiket()
                L.WriteJSON(Dosya)
                L2.ReadJSON(Dosya)
                Dogrula(L2)
            End Using
        Finally
            File.Delete(Dosya)
        End Try
    End Sub

    <TestMethod>
    Public Sub SurumsuzEskiDosya_Surum1VeVarsayilanlar()
        Using L = YeniEtiket()
            L.ReadXMLFromStr("<Etiket><LabelElements><Item Name=""A"" Type=""Box"" x1=""1"" y1=""1"" Width=""5"" Height=""5"" RotationDeg=""90"" /></LabelElements></Etiket>")
            Assert.AreEqual(1, L.OkunanSablonSurumu)
            Assert.AreEqual(Color.Transparent, L("A").FillColor)
            Assert.AreEqual(0.0F, L("A").CornerRadius)
            Assert.AreEqual("", L("A").Ifade)
            Assert.AreEqual(90, L("A").RotationDeg)
            Assert.AreEqual(0, Bildirimci.Mesajlar.Count, String.Join(" | ", Bildirimci.Mesajlar))
        End Using
    End Sub

    <TestMethod>
    Public Sub YeniSablondanEskiyeGecince_AyarlarVarsayilanaDoner()
        Using L = Ornek(), Hedef = YeniEtiket()
            L.CokluEtiket = True
            L.EtiketSatırSayısı = 3
            L.EtiketSutunSayısı = 2
            L.EtiketYatayBosluk = 4
            L.EtiketDikeyBosluk = 5
            L.AdetAlani = "ADET"
            Hedef.ReadXMLFromStr(L.WriteXMLToString())
            Assert.AreEqual(1000L, Hedef.SayacBaslangic)
            Assert.AreEqual(4.0F, Hedef.EtiketYatayBosluk)
            Assert.AreEqual(1, Hedef.VerticalGuides.Count)

            Hedef.ReadXMLFromStr("<Etiket><LabelElements><Item Name=""A"" Type=""Box"" x1=""1"" y1=""1"" Width=""5"" Height=""5"" /></LabelElements></Etiket>")

            Assert.AreEqual(1L, Hedef.SayacBaslangic)
            Assert.AreEqual(1L, Hedef.SayacArtis)
            Assert.AreEqual(0.0F, Hedef.EtiketYatayBosluk)
            Assert.AreEqual(0.0F, Hedef.EtiketDikeyBosluk)
            Assert.AreEqual("", Hedef.AdetAlani)
            Assert.IsFalse(Hedef.CokluEtiket)
            Assert.AreEqual(1, Hedef.EtiketSatırSayısı)
            Assert.AreEqual(1, Hedef.EtiketSutunSayısı)
            Assert.AreEqual(0, Hedef.VerticalGuides.Count)
            Assert.AreEqual(0, Hedef.ParameterTable.Rows.Count)
        End Using
    End Sub

    <TestMethod>
    Public Sub DahaYeniSurum_UyarirAmaYukler()
        Using L = YeniEtiket()
            L.ReadXMLFromStr("<Etiket Surum=""99""><LabelElements><Item Name=""A"" Type=""GelecekTip"" Yeni=""1"" x1=""3"" /></LabelElements></Etiket>")
            Assert.AreEqual(99, L.OkunanSablonSurumu)
            Assert.AreEqual(1, L.Count)
            Assert.AreEqual(3.0F, L("A").x1)
            Assert.IsTrue(Bildirimci.Mesajlar.Any(Function(m) m.Contains("daha yeni")), String.Join(" | ", Bildirimci.Mesajlar))
        End Using
    End Sub

    <TestMethod>
    Public Sub ParametreTablosu_IkinciOkumadaBirikmez()
        Using L = YeniEtiket()
            L.ParameterTable.Rows.Add("@A", "1")
            Dim Xml = L.WriteXMLToString()
            L.ReadXMLFromStr(Xml)
            L.ReadXMLFromStr(Xml)
            Assert.AreEqual(1, L.ParameterTable.Rows.Count)
        End Using
    End Sub
End Class

<TestClass>
Public Class TasarimTestleri
    Inherits BaskiTabani

    Private Const B As Single = 3.937F      ' 1 mm kaç birim

    Private Shared Sub Fare(P As WF.PictureBox, Olay As String, X As Integer, Y As Integer, Optional Tus As WF.MouseButtons = WF.MouseButtons.Left)
        GetType(WF.Control).GetMethod(Olay, BindingFlags.Instance Or BindingFlags.NonPublic).Invoke(P, New Object() {New WF.MouseEventArgs(Tus, 1, X, Y, 0)})
    End Sub

    Private Shared Sub Tikla(P As WF.PictureBox, X As Integer, Y As Integer)
        Fare(P, "OnMouseDown", X, Y)
        Fare(P, "OnMouseUp", X, Y)
    End Sub

    Private Shared Sub Surukle(P As WF.PictureBox, X1 As Integer, Y1 As Integer, X2 As Integer, Y2 As Integer)
        Fare(P, "OnMouseDown", X1, Y1)
        Fare(P, "OnMouseMove", (X1 + X2) \ 2, (Y1 + Y2) \ 2)
        Fare(P, "OnMouseMove", X2, Y2)
        Fare(P, "OnMouseUp", X2, Y2)
    End Sub

    ''' <summary>Tasarım kanvası bağlı etiket; (10,10) mm konumunda 20x10 mm "K" kutusu.</summary>
    Private Function Tasarim(ByRef P As WF.PictureBox) As Label
        Dim L = YeniEtiket()
        P = New WF.PictureBox
        L.PBox = P
        L.AddBox(10, 10, 20, 10, Color.Black, 1, "K")
        Return L
    End Function

    <TestMethod>
    Public Sub Tasima_BoyutYuvarlanipKaymaz()
        Dim P As WF.PictureBox = Nothing
        Using L = Tasarim(P)
            For i = 1 To 10
                Surukle(P, 60 + (i - 1) * 7, 50, 60 + i * 7, 50)
            Next
            Dim K = L("K")
            Assert.AreEqual(20.0F, K.Width, 0.0005F, "Genişlik taşımayla değişmemeli")
            Assert.AreEqual(10.0F, K.Height, 0.0005F)
            Assert.AreEqual(10 + 70 / B, K.x1, 0.001F)
            Assert.AreEqual(10.0F, K.y1, 0.0005F)
        End Using
        P.Dispose()
    End Sub

    <TestMethod>
    Public Sub Tasima_YakinlastirilmisEkrandaKucukHareketKaybolmaz()
        Dim P As WF.PictureBox = Nothing
        Using L = Tasarim(P)
            L.ZoomFactor = 4
            ' 4x: kutu ekranda (157,157)-(472,315). 30 piksellik hareket 7,5 birim = 1,905 mm.
            Surukle(P, 300, 200, 330, 200)
            Assert.AreEqual(10 + 7.5F / B, L("K").x1, 0.001F)
        End Using
        P.Dispose()
    End Sub

    <TestMethod>
    Public Sub Boyutlandirma_SagTutamakYalnizGenisligiDegistirir()
        Dim P As WF.PictureBox = Nothing
        Using L = Tasarim(P)
            Tikla(P, 60, 50)
            Assert.AreSame(L("K"), L.SelectedItem)

            ' Sağ orta tutamak: Rect = (39,39,79,39) → merkez (115, 58)
            Surukle(P, 115, 58, 135, 58)
            Assert.AreEqual(20 + 20 / B, L("K").Width, 0.001F)
            Assert.AreEqual(10.0F, L("K").x1, 0.0005F)
            Assert.AreEqual(10.0F, L("K").Height, 0.0005F)

            Assert.IsTrue(L.CanUndo)
            L.Undo()
            Assert.AreEqual(20.0F, L("K").Width, 0.0005F, "Geri al tam eski değere döner")
        End Using
        P.Dispose()
    End Sub

    <TestMethod>
    Public Sub Boyutlandirma_TersDonmez()
        Dim P As WF.PictureBox = Nothing
        Using L = Tasarim(P)
            Tikla(P, 60, 50)
            Surukle(P, 115, 58, 5, 58)        ' sağ kenarı sol kenarın ötesine sürükle
            Assert.IsTrue(L("K").Width > 0 AndAlso L("K").Width < 1)
            Assert.AreEqual(10.0F, L("K").x1, 0.0005F)
        End Using
        P.Dispose()
    End Sub

    <TestMethod>
    Public Sub CokluSecim_SeciliOgedenSurukleyinceHepsiTasinir()
        Dim P As WF.PictureBox = Nothing
        Using L = Tasarim(P)
            L.AddBox(40, 40, 10, 10, Color.Black, 1, "K2")
            L.AddBox(60, 10, 10, 10, Color.Black, 1, "Kilitli")
            L("Kilitli").Locked = True
            L.SelectAll()

            Surukle(P, 60, 50, 60, 90)

            Assert.AreEqual(10 + 40 / B, L("K").y1, 0.001F)
            Assert.AreEqual(40 + 40 / B, L("K2").y1, 0.001F)
            Assert.AreEqual(10.0F, L("Kilitli").y1, "Kilitli öğe taşınmaz")

            L.Undo()
            Assert.AreEqual(10.0F, L("K").y1, 0.0005F)
            Assert.AreEqual(40.0F, L("K2").y1, 0.0005F)
        End Using
        P.Dispose()
    End Sub

    <TestMethod>
    Public Sub Cizgi_TiklanarakSecilir()
        Dim P As WF.PictureBox = Nothing
        Using L = Tasarim(P)
            L.AddLine(0, 50, 60, 0, Color.Black, 1, "C")
            Tikla(P, 120, CInt(50 * B) + 2)
            Assert.AreSame(L("C"), L.SelectedItem)
            Assert.IsTrue(L("C").Selected)
        End Using
        P.Dispose()
    End Sub

    <TestMethod>
    Public Sub Kilavuz_KenarYakinsaYaslarCetveldenCekilir()
        Dim P As WF.PictureBox = Nothing
        Using L = Tasarim(P)
            L.AddGuide(True, 30)
            ' Sol kenar 39,37 → +77 = 116,37; kılavuz 118,11'de (4 piksel içinde) → 30 mm'ye oturur.
            Surukle(P, 60, 50, 137, 50)
            Assert.AreEqual(30.0F, L("K").x1, 0.0005F)

            L.ShowGuides = False
            Surukle(P, 137, 50, 139, 50)
            Assert.AreNotEqual(30.0F, L("K").x1, "Kılavuzlar kapalıyken yaslama olmaz")

            ' Sol cetvelden dikey kılavuz çek, sonra cetvele geri bırakıp sil.
            L.ShowGuides = True
            L.ShowRulers = True
            L.ClearGuides()
            Surukle(P, 5, 200, 250, 200)
            Assert.AreEqual(1, L.VerticalGuides.Count)
            Assert.AreEqual(250 / B, L.VerticalGuides(0), 0.001F)
            Assert.AreEqual(0, L.HorizontalGuides.Count)

            Surukle(P, 250, 200, 5, 200)
            Assert.AreEqual(0, L.VerticalGuides.Count)

            Surukle(P, 200, 5, 200, 150)
            Assert.AreEqual(1, L.HorizontalGuides.Count)
        End Using
        P.Dispose()
    End Sub

    <TestMethod>
    Public Sub Izgara_TasimadaKenariAdimaOturtur()
        Dim P As WF.PictureBox = Nothing
        Using L = Tasarim(P)
            L.SnapToGrid = True
            L.GridSizeMM = 5
            Surukle(P, 60, 50, 73, 57)        ' ~3,3 mm sağa, ~1,8 mm aşağı
            Assert.AreEqual(15.0F, L("K").x1, 0.0005F)
            Assert.AreEqual(10.0F, L("K").y1, 0.0005F)
        End Using
        P.Dispose()
    End Sub

    <TestMethod>
    Public Sub Klavye_KaydirBoyutlandirSilGeriAl()
        Dim P As WF.PictureBox = Nothing
        Using L = Tasarim(P)
            Assert.IsFalse(L.HandleKey(WF.Keys.Right), "Seçim yokken ok tuşu işlenmez")

            Tikla(P, 60, 50)
            For i = 1 To 40
                Assert.IsTrue(L.HandleKey(WF.Keys.Right))
            Next
            Assert.AreEqual(20.0F, L("K").x1, 0.001F, "40 × 0,25 mm")
            Assert.AreEqual(20.0F, L("K").Width, 0.0005F)

            Assert.IsTrue(L.HandleKey(WF.Keys.Shift Or WF.Keys.Down))
            Assert.AreEqual(12.5F, L("K").y1, 0.001F)

            Assert.IsTrue(L.HandleKey(WF.Keys.Control Or WF.Keys.Right))
            Assert.AreEqual(20.25F, L("K").Width, 0.001F)

            Assert.IsTrue(L.HandleKey(WF.Keys.Control Or WF.Keys.Z))
            Assert.AreEqual(20.0F, L("K").Width, 0.0005F)

            Assert.IsTrue(L.HandleKey(WF.Keys.Delete))
            Assert.AreEqual(0, L.Count)
            Assert.IsTrue(L.HandleKey(WF.Keys.Control Or WF.Keys.Z))
            Assert.AreEqual(1, L.Count)

            Assert.IsFalse(L.HandleKey(WF.Keys.Q))
            Assert.IsTrue(L.HandleKey(WF.Keys.Control Or WF.Keys.A))
            Assert.AreEqual(1, L.SelectedItems.Length)
        End Using
        P.Dispose()
    End Sub

    <TestMethod>
    Public Sub Cetvel_YalnizTasarimEkraninaCizilir()
        Dim P As WF.PictureBox = Nothing
        Using L = Tasarim(P)
            P.BackColor = Color.White
            L.AddGuide(False, 40)

            Using Kapali As New Bitmap(P.Width, P.Height), Acik As New Bitmap(P.Width, P.Height)
                L.ShowGuides = False
                P.DrawToBitmap(Kapali, New Rectangle(Point.Empty, P.Size))
                L.ShowGuides = True
                L.ShowRulers = True
                P.DrawToBitmap(Acik, New Rectangle(Point.Empty, P.Size))

                Dim Serit As New Rectangle(30, 0, 300, 17)
                Assert.AreEqual(0, KoyuSayisi(Kapali, Serit))
                Assert.IsTrue(KoyuSayisi(Acik, Serit) > 20, "Cetvel çentikleri ve yazıları")
                Assert.AreNotEqual(Kapali.GetPixel(300, CInt(40 * B)).ToArgb, Acik.GetPixel(300, CInt(40 * B)).ToArgb, "Kılavuz çizgisi")
            End Using

            ' Baskı çıktısına cetvel/kılavuz girmez.
            Using Bmp = L.ToBitmap(100)
                Assert.AreEqual(0, KoyuSayisi(Bmp, New Rectangle(30, 0, 300, 17)))
            End Using
        End Using
        P.Dispose()
    End Sub

    Private Class SahteBaglam
        Implements ITypeDescriptorContext

        Public Sub New(Ornek As Object)
            Instance = Ornek
        End Sub

        Public ReadOnly Property Instance As Object Implements ITypeDescriptorContext.Instance
        Public ReadOnly Property Container As IContainer Implements ITypeDescriptorContext.Container
        Public ReadOnly Property PropertyDescriptor As PropertyDescriptor Implements ITypeDescriptorContext.PropertyDescriptor

        Public Sub OnComponentChanged() Implements ITypeDescriptorContext.OnComponentChanged
        End Sub
        Public Function OnComponentChanging() As Boolean Implements ITypeDescriptorContext.OnComponentChanging
            Return True
        End Function
        Public Function GetService(serviceType As Type) As Object Implements IServiceProvider.GetService
            Return Nothing
        End Function
    End Class

    <TestMethod>
    Public Sub OnizlemeSatiri_TasarimEkraniIfadeVeBicimiDoldurur()
        Dim P As WF.PictureBox = Nothing
        Using L = Tasarim(P)
            Yazi(L, "A", "x") : L("A").Ifade = "{AD} #{ETIKETNO}/{TOPLAM}"
            Yazi(L, "B", "y") : L("B").DataField = "KILO" : L("B").DataFormat = "{0:N1} kg"
            Yazi(L, "C", "z") : L("C").GorunurlukKosulu = "KILO > 100"

            Dim T As New DataTable
            T.Columns.Add("AD", GetType(String))
            T.Columns.Add("KILO", GetType(Decimal))
            T.Rows.Add("Fermuar", 2.5D)
            L.OnizlemeSatiriAyarla(T.Rows(0), 4, 9)

            Using Bmp As New Bitmap(P.Width, P.Height)
                P.DrawToBitmap(Bmp, New Rectangle(Point.Empty, P.Size))
            End Using

            Assert.AreEqual("Fermuar #4/9", L("A").Text)
            Assert.AreEqual("2,5 kg", L("B").Text)
            Assert.IsNotNull(L.OnizlemeSatiri)

            L.OnizlemeSatiriAyarla(Nothing)
            Assert.IsNull(L.OnizlemeSatiri)
        End Using
        P.Dispose()
    End Sub

    <TestMethod>
    Public Sub OnizlemeSatiri_TekEtiketCiktilariDaKullanirKosulluGorunurlukUygulanir()
        Using L = YeniEtiket()
            Yazi(L, "A", "x") : L("A").Ifade = "{AD}!"
            Yazi(L, "C", "GIZLENECEK", 1, 10) : L("C").GorunurlukKosulu = "KILO > 100"
            Dim T As New DataTable
            T.Columns.Add("AD", GetType(String))
            T.Columns.Add("KILO", GetType(Decimal))
            T.Rows.Add("Fermuar", 2.5D)
            L.OnizlemeSatiriAyarla(T.Rows(0))

            Dim Zpl = L.ToZpl(203, Label.ZplModu.Yerel)
            StringAssert.Contains(Zpl, "Fermuar!")
            Assert.IsFalse(Zpl.Contains("GIZLENECEK"), "Dışa aktarımda koşul uygulanır")

            Using B = L.ToBitmap(100)
                Assert.IsTrue(KoyuSayisi(B, New Rectangle(0, 0, 100, 25)) > 0)
                Assert.AreEqual(0, KoyuSayisi(B, New Rectangle(0, 35, 200, 25)), "Gizli öğe çizilmemeli")
            End Using

            L.OnizlemeSatiriAyarla(Nothing)
            StringAssert.Contains(L.ToZpl(203, Label.ZplModu.Yerel), "GIZLENECEK")
        End Using
    End Sub

    <TestMethod>
    Public Sub OzellikIzgarasi_AlanListeleriDolar()
        Using L = YeniEtiket()
            Yazi(L, "Metin1", "x")
            L.AddBarcode("1", 0, 0, 10, 10, LabelItem.BarcodeTypes.Code128, "", "B")
            L.MyDataTable.Columns.Add("STOK_ADI")
            L.AlanListesi.Add("ELLE")

            Dim Ozellikler = TypeDescriptor.GetProperties(L("B"))
            Dim Alan = Ozellikler("DataField").Converter
            Assert.IsTrue(Alan.GetStandardValuesSupported(New SahteBaglam(L("B"))))
            Assert.IsFalse(Alan.GetStandardValuesExclusive(New SahteBaglam(L("B"))), "Listede olmayan alan da yazılabilmeli")

            Dim Degerler = Alan.GetStandardValues(New SahteBaglam(L("B"))).Cast(Of String)().ToList
            CollectionAssert.Contains(Degerler, "STOK_ADI")
            CollectionAssert.Contains(Degerler, "ELLE")

            ' Çoklu seçimde örnek bir dizidir.
            Degerler = Alan.GetStandardValues(New SahteBaglam(New Object() {L("B"), L("Metin1")})).Cast(Of String)().ToList
            CollectionAssert.Contains(Degerler, "STOK_ADI")

            Dim Metinler = Ozellikler("BarkodVeriAlanı").Converter.GetStandardValues(New SahteBaglam(L("B"))).Cast(Of String)().ToList
            CollectionAssert.Contains(Metinler, "Metin1")
            CollectionAssert.DoesNotContain(Metinler, "B")
        End Using
    End Sub
End Class

<TestClass>
Public Class ZplTestleri
    Inherits BaskiTabani

    ''' <summary>ZPL'deki ^GFA alanlarını (virgül kısaltması dahil) çözüp etiket boyutunda resme çizer.</summary>
    Private Shared Function ZplResmi(Zpl As String) As Bitmap
        Dim W = CInt(System.Text.RegularExpressions.Regex.Match(Zpl, "\^PW(\d+)").Groups(1).Value)
        Dim H = CInt(System.Text.RegularExpressions.Regex.Match(Zpl, "\^LL(\d+)").Groups(1).Value)
        Dim Bmp As New Bitmap(W, H)
        Using g = Graphics.FromImage(Bmp)
            g.Clear(Color.White)
        End Using

        For Each M As System.Text.RegularExpressions.Match In System.Text.RegularExpressions.Regex.Matches(Zpl, "\^FO(\d+),(\d+)\^GFA,(\d+),(\d+),(\d+),([0-9A-F,]*)\^FS")
            Dim X0 = CInt(M.Groups(1).Value)
            Dim Y0 = CInt(M.Groups(2).Value)
            Dim Toplam = CInt(M.Groups(4).Value)
            Dim SatirBayt = CInt(M.Groups(5).Value)
            Assert.AreEqual(M.Groups(3).Value, M.Groups(4).Value, "ASCII aktarımda iki sayaç eşit olmalı")
            Assert.IsTrue(Toplam <= 99999, "Alan başına bayt sınırı")
            Assert.AreEqual(0, Toplam Mod SatirBayt)

            Dim Veri = M.Groups(6).Value
            Dim Satir = 0
            Dim Sutun = 0
            Dim i = 0
            While i < Veri.Length
                If Veri(i) = ","c Then
                    Satir += 1
                    Sutun = 0
                    i += 1
                Else
                    Dim Bayt = Convert.ToByte(Veri.Substring(i, 2), 16)
                    For Bit = 0 To 7
                        If (Bayt And (&H80 >> Bit)) <> 0 Then
                            Dim Px = X0 + Sutun * 8 + Bit
                            Dim Py = Y0 + Satir
                            If Px < W AndAlso Py < H Then Bmp.SetPixel(Px, Py, Color.Black)
                        End If
                    Next
                    i += 2
                    Sutun += 1
                    If Sutun = SatirBayt Then
                        Satir += 1
                        Sutun = 0
                    End If
                End If
            End While
            Assert.AreEqual(Toplam \ SatirBayt, Satir, "Satır sayısı başlıktakiyle tutmalı")
        Next
        Return Bmp
    End Function

    Private Shared Function Oku(Bmp As Bitmap, Bicim As BarcodeFormat) As String
        Dim Okuyucu As New BarcodeReader
        Okuyucu.Options.TryHarder = True
        Okuyucu.Options.PossibleFormats = New List(Of BarcodeFormat) From {Bicim}
        Return Okuyucu.Decode(Bmp)?.Text
    End Function

    Private Function Ornek() As Label
        Dim L = YeniEtiket()
        Yazi(L, "T", "Şişli İĞÜ", 2, 2, 60, 6)
        L("T").BackColor = Color.Transparent
        L.AddBarcode("ZPL-12345", 5, 15, 70, 15, LabelItem.BarcodeTypes.Code128, "", "B")
        L.AddBox(2, 40, 30, 10, Color.Black, 1, "K")
        L.AddEllipse(40, 40, 20, 10, Color.Black, 1, Nothing, "E")
        L.AddLine(2, 60, 80, 0, Color.Black, 1, "C")
        Return L
    End Function

    <TestMethod>
    Public Sub Resim_EtiketBoyutuVeBarkodGeriOkunur()
        Using L = Ornek()
            For Each Dpi In {203, 300}
                Dim Zpl = L.ToZpl(Dpi)
                StringAssert.StartsWith(Zpl, "^XA")
                StringAssert.Contains(Zpl, "^PW" & CInt(Math.Round(400 * Dpi / 100.0)))
                StringAssert.Contains(Zpl, "^LL" & CInt(Math.Round(300 * Dpi / 100.0)))
                StringAssert.EndsWith(Zpl.TrimEnd, "^XZ")
                Assert.IsFalse(Zpl.Contains("^A0"), "Resim modunda yerel metin komutu olmaz")

                Using Bmp = ZplResmi(Zpl)
                    Assert.AreEqual("ZPL-12345", Oku(Bmp, BarcodeFormat.CODE_128), Dpi & " dpi")
                End Using
            Next
        End Using
    End Sub

    <TestMethod>
    Public Sub Resim_GdiCiktisiylaAyniNoktalar()
        Using L = Ornek()
            Using Zpl = ZplResmi(L.ToZpl(203)), Gdi = L.ToBitmap(203)
                Assert.AreEqual(Gdi.Size, Zpl.Size)
                For y = 0 To Gdi.Height - 1 Step 3
                    For x = 0 To Gdi.Width - 1 Step 3
                        If Koyu(Gdi, x, y) <> Koyu(Zpl, x, y) Then Assert.Fail("Fark: " & x & "," & y)
                    Next
                Next
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub Resim_BuyukEtiketSeritlereBolunur()
        Using L = YeniEtiket(400, 600)      ' 4x6 inç, 300 dpi: 1200x1800 nokta = 270.000 bayt
            L.AddBox(1, 1, 99, 150, Color.Black, 3, "K")
            L("K").FillColor = Color.Black
            Dim Zpl = L.ToZpl(300)
            Assert.IsTrue(System.Text.RegularExpressions.Regex.Matches(Zpl, "\^GFA,").Count >= 3)
            Using Bmp = ZplResmi(Zpl)       ' sınır ve satır sayısı doğrulamaları ZplResmi içinde
                Assert.IsTrue(Koyu(Bmp, 600, 900))
                Assert.IsTrue(Koyu(Bmp, 600, 1700))
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub Yerel_MetinSekilKomutlariVeBarkodResmi()
        Using L = Ornek()
            Dim Zpl = L.ToZpl(203, Label.ZplModu.Yerel)

            StringAssert.Contains(Zpl, "^CI28")
            StringAssert.Contains(Zpl, "^A0N,")
            StringAssert.Contains(Zpl, "^FH_^FD_C5_9Ei_C5_9Fli _C4_B0_C4_9E_C3_9C^FS", "Türkçe karakterler UTF-8 onaltılık kaçışla")
            Assert.AreEqual(2, System.Text.RegularExpressions.Regex.Matches(Zpl, "\^GB").Count, "Kutu ve çizgi")
            StringAssert.Contains(Zpl, "^GE")
            Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(Zpl, "\^GFA,").Count, "Yalnız barkod resim olarak gider")

            Using Bmp = ZplResmi(Zpl)
                Assert.AreEqual("ZPL-12345", Oku(Bmp, BarcodeFormat.CODE_128))
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub Yerel_SolaDayaliTekSatirdaFbYokDigerHizalardaVar()
        Using L = YeniEtiket()
            Yazi(L, "Sol", "SOL", 2, 2, 60, 5) : L("Sol").BackColor = Color.Transparent
            Yazi(L, "Orta", "ORTA", 2, 10, 60, 5) : L("Orta").BackColor = Color.Transparent : L("Orta").TextAlign = ContentAlignment.MiddleCenter
            Dim Satirlar = L.ToZpl(203, Label.ZplModu.Yerel).Split({vbLf}, StringSplitOptions.None)
            Dim Sol = Satirlar.First(Function(x) x.Contains("SOL"))
            Dim Orta = Satirlar.First(Function(x) x.Contains("ORTA"))
            Assert.IsFalse(Sol.Contains("^FB"), Sol)
            StringAssert.Contains(Orta, "^FB")
        End Using
    End Sub

    <TestMethod>
    Public Sub Yerel_DondurulmusCokSatirliMetinResimOlurTekSatirYerelKalir()
        Using L = YeniEtiket()
            Yazi(L, "Tek", "TEKSATIR", 2, 2, 30, 4) : L("Tek").RotationDeg = 90 : L("Tek").BackColor = Color.Transparent
            Yazi(L, "Cok", "COKSATIR", 40, 2, 30, 20) : L("Cok").RotationDeg = 90 : L("Cok").BackColor = Color.Transparent
            Dim Zpl = L.ToZpl(203, Label.ZplModu.Yerel)
            StringAssert.Contains(Zpl, "TEKSATIR")
            Assert.IsFalse(Zpl.Contains("COKSATIR"))
            StringAssert.Contains(Zpl, "^GFA,")
        End Using
    End Sub

    <TestMethod>
    Public Sub Yerel_KomutKarakterleriKacislanirSatirSonuBlokSatiriOlur()
        Using L = YeniEtiket()
            Yazi(L, "T", "A^B~C_D\E" & vbCrLf & "2", 2, 2, 60, 20)
            L("T").BackColor = Color.Transparent
            StringAssert.Contains(L.ToZpl(203, Label.ZplModu.Yerel), "^FDA_5EB_7EC_5FD_5CE\&2^FS")
        End Using
    End Sub

    <TestMethod>
    Public Sub Yerel_KarsiligiOlmayanOgeResimOlarakGider()
        Using L = YeniEtiket()
            Yazi(L, "Egik", "EGIK", 10, 10, 40, 6) : L("Egik").RotationDeg = 30 : L("Egik").BackColor = Color.Transparent
            Yazi(L, "Dik", "DIK", 60, 10, 30, 6) : L("Dik").RotationDeg = 90 : L("Dik").BackColor = Color.Transparent
            Yazi(L, "Zemin", "ZEMIN", 10, 40, 30, 6) : L("Zemin").BackColor = Color.Black : L("Zemin").ForeColor = Color.White

            Dim Zpl = L.ToZpl(203, Label.ZplModu.Yerel)
            Assert.IsFalse(Zpl.Contains("EGIK"))
            Assert.IsFalse(Zpl.Contains("ZEMIN"))
            StringAssert.Contains(Zpl, "^A0R,")
            StringAssert.Contains(Zpl, "DIK")
            Assert.AreEqual(2, System.Text.RegularExpressions.Regex.Matches(Zpl, "\^FO\d+,\d+\^GFA,").Cast(Of System.Text.RegularExpressions.Match)().Select(Function(m) m.Value).Distinct.Count)
        End Using
    End Sub

    <TestMethod>
    Public Sub TumVeri_SatirBasinaBirEtiketAdetIlePQ()
        Using L = YeniEtiket()
            Yazi(L, "T", "x") : L("T").DataField = "AD" : L("T").BackColor = Color.Transparent
            L.MyDataTable.Columns.Add("AD")
            L.MyDataTable.Rows.Add("BIR")
            L.MyDataTable.Rows.Add("IKI")

            Dim Olay = 0
            AddHandler L.EtiketBasiliyor, Sub(s, e) Olay += 1

            Dim Zpl = L.ToZplAll(203, Label.ZplModu.Yerel)
            Assert.AreEqual(2, System.Text.RegularExpressions.Regex.Matches(Zpl, "\^XA").Count)
            Assert.IsTrue(Zpl.IndexOf("BIR") < Zpl.IndexOf("IKI"))
            Assert.AreEqual(2, Olay)
            Assert.AreEqual(2, L.SonBaskiAdedi)

            StringAssert.Contains(L.ToZpl(203, Label.ZplModu.Yerel, 5), "^PQ5")
            Assert.IsFalse(L.ToZpl(203, Label.ZplModu.Yerel).Contains("^PQ"))
        End Using
    End Sub

    <TestMethod>
    Public Sub Epl_BaslikVeVeriUzunlugu()
        Using L = Ornek()
            Dim Veri = L.ToEpl(203, 2)
            Dim Bas = vbCrLf & "N" & vbCrLf & "GW0,0,102,609,"       ' 812 nokta = 102 bayt, 609 satır
            Assert.AreEqual(Bas, System.Text.Encoding.ASCII.GetString(Veri, 0, Bas.Length))
            Dim Son = vbCrLf & "P2" & vbCrLf
            Assert.AreEqual(Son, System.Text.Encoding.ASCII.GetString(Veri, Veri.Length - Son.Length, Son.Length))
            Assert.AreEqual(Bas.Length + 102 * 609 + Son.Length, Veri.Length)

            ' Boş (beyaz) sol üst köşe: EPL'de beyaz = 1 bit.
            Assert.AreEqual(CByte(&HFF), Veri(Bas.Length))
            Assert.AreEqual(CByte(0), L.ToEpl(203, 1, SiyahBit:=True)(Bas.Length))
        End Using
    End Sub

    <TestMethod>
    Public Sub SendZpl_AgUzerindenAyniVeriyiGonderir()
        Dim Dinleyici As New Net.Sockets.TcpListener(Net.IPAddress.Loopback, 0)
        Dinleyici.Start()
        Try
            Dim Port = CType(Dinleyici.LocalEndpoint, Net.IPEndPoint).Port
            Dim Alinan = Threading.Tasks.Task.Run(
                Function() As String
                    Using Istemci = Dinleyici.AcceptTcpClient(), Akis = Istemci.GetStream(), MS As New MemoryStream
                        Akis.CopyTo(MS)
                        Return System.Text.Encoding.UTF8.GetString(MS.ToArray)
                    End Using
                End Function)

            Using L = Ornek()
                Assert.IsTrue(L.SendZpl("127.0.0.1", Port, 203, Label.ZplModu.Yerel), String.Join(" | ", Bildirimci.Mesajlar))
                Assert.IsTrue(Alinan.Wait(5000))
                Assert.AreEqual(L.ToZpl(203, Label.ZplModu.Yerel), Alinan.Result)
            End Using
        Finally
            Dinleyici.Stop()
        End Try
    End Sub

    <TestMethod>
    Public Sub SendZpl_UlasilamayanAdresFalseDonerIstisnaFirlatmaz()
        Dim Dinleyici As New Net.Sockets.TcpListener(Net.IPAddress.Loopback, 0)
        Dinleyici.Start()
        Dim Port = CType(Dinleyici.LocalEndpoint, Net.IPEndPoint).Port
        Dinleyici.Stop()                      ' artık kimsenin dinlemediği bir port

        Using L = Ornek()
            Assert.IsFalse(L.SendZpl("127.0.0.1", Port))
            Assert.IsTrue(Bildirimci.Mesajlar.Any(Function(m) m.StartsWith("ZPL gönderilemedi")))
        End Using
    End Sub
End Class

''' <summary>Satırları bir tablodan, şema bilgisini (anahtar/kısıt) başka bir tablodan veren okuyucu: gerçek
''' sağlayıcıların GetSchemaTable ile anahtar bildirmesini taklit eder.</summary>
Public Class SemaliOkuyucu
    Inherits Common.DbDataReader

    Private ReadOnly Sema As DataTable
    Private ReadOnly Ic As DataTableReader

    Public Sub New(SemaKaynagi As DataTable, Satirlar As DataTableReader)
        Sema = SemaKaynagi.CreateDataReader().GetSchemaTable()
        Ic = Satirlar
    End Sub

    Public Overrides Function GetSchemaTable() As DataTable
        Return Sema
    End Function
    Public Overrides ReadOnly Property Depth As Integer = 0
    Public Overrides ReadOnly Property FieldCount As Integer
        Get
            Return Ic.FieldCount
        End Get
    End Property
    Public Overrides ReadOnly Property HasRows As Boolean
        Get
            Return Ic.HasRows
        End Get
    End Property
    Public Overrides ReadOnly Property IsClosed As Boolean
        Get
            Return Ic.IsClosed
        End Get
    End Property
    Public Overrides ReadOnly Property RecordsAffected As Integer = -1
    Default Public Overrides ReadOnly Property Item(ordinal As Integer) As Object
        Get
            Return Ic(ordinal)
        End Get
    End Property
    Default Public Overrides ReadOnly Property Item(name As String) As Object
        Get
            Return Ic(name)
        End Get
    End Property
    Public Overrides Function GetBoolean(ordinal As Integer) As Boolean
        Return Ic.GetBoolean(ordinal)
    End Function
    Public Overrides Function GetByte(ordinal As Integer) As Byte
        Return Ic.GetByte(ordinal)
    End Function
    Public Overrides Function GetBytes(ordinal As Integer, dataOffset As Long, buffer() As Byte, bufferOffset As Integer, length As Integer) As Long
        Return Ic.GetBytes(ordinal, dataOffset, buffer, bufferOffset, length)
    End Function
    Public Overrides Function GetChar(ordinal As Integer) As Char
        Return Ic.GetChar(ordinal)
    End Function
    Public Overrides Function GetChars(ordinal As Integer, dataOffset As Long, buffer() As Char, bufferOffset As Integer, length As Integer) As Long
        Return Ic.GetChars(ordinal, dataOffset, buffer, bufferOffset, length)
    End Function
    Public Overrides Function GetDataTypeName(ordinal As Integer) As String
        Return Ic.GetDataTypeName(ordinal)
    End Function
    Public Overrides Function GetDateTime(ordinal As Integer) As Date
        Return Ic.GetDateTime(ordinal)
    End Function
    Public Overrides Function GetDecimal(ordinal As Integer) As Decimal
        Return Ic.GetDecimal(ordinal)
    End Function
    Public Overrides Function GetDouble(ordinal As Integer) As Double
        Return Ic.GetDouble(ordinal)
    End Function
    Public Overrides Function GetEnumerator() As IEnumerator
        Return Ic.GetEnumerator()
    End Function
    Public Overrides Function GetFieldType(ordinal As Integer) As Type
        Return Ic.GetFieldType(ordinal)
    End Function
    Public Overrides Function GetFloat(ordinal As Integer) As Single
        Return Ic.GetFloat(ordinal)
    End Function
    Public Overrides Function GetGuid(ordinal As Integer) As Guid
        Return Ic.GetGuid(ordinal)
    End Function
    Public Overrides Function GetInt16(ordinal As Integer) As Short
        Return Ic.GetInt16(ordinal)
    End Function
    Public Overrides Function GetInt32(ordinal As Integer) As Integer
        Return Ic.GetInt32(ordinal)
    End Function
    Public Overrides Function GetInt64(ordinal As Integer) As Long
        Return Ic.GetInt64(ordinal)
    End Function
    Public Overrides Function GetName(ordinal As Integer) As String
        Return Ic.GetName(ordinal)
    End Function
    Public Overrides Function GetOrdinal(name As String) As Integer
        Return Ic.GetOrdinal(name)
    End Function
    Public Overrides Function GetString(ordinal As Integer) As String
        Return Ic.GetString(ordinal)
    End Function
    Public Overrides Function GetValue(ordinal As Integer) As Object
        Return Ic.GetValue(ordinal)
    End Function
    Public Overrides Function GetValues(values() As Object) As Integer
        Return Ic.GetValues(values)
    End Function
    Public Overrides Function IsDBNull(ordinal As Integer) As Boolean
        Return Ic.IsDBNull(ordinal)
    End Function
    Public Overrides Function NextResult() As Boolean
        Return Ic.NextResult()
    End Function
    Public Overrides Function Read() As Boolean
        Return Ic.Read()
    End Function
End Class
