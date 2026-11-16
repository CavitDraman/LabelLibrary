Imports System.Xml
Imports System.Drawing.Printing
Imports System.Data
Imports System.ComponentModel
Imports System.IO
Imports System.Drawing
Imports System.Windows.Forms

' LabelItem: tek bir etiket öğesi (metin, barkod, kutu, çizgi, resim) ve çizimi.
Partial Public Class LabelProject

    Public Class LabelItem

        Public Enum ItemType As Byte
            Label
            Text
            Barcode
            Box
            Line
            Image
            ' Yeni tipler yalnızca sona eklenir (Byte değerleri ve eski şablonlar korunur).
            Ellipse
        End Enum

        Public Enum BarcodeTypes As Byte
            Code39
            Code128
            EAN_13
            QR
            DATA_MATRIX
            ' Yeni tipler yalnızca sona eklenir: derlenmiş kullanıcılar Byte değerlerini tutar.
            ITF
            EAN_8
            UPC_A
            PDF_417
            GS1_128
            AZTEC
        End Enum

        ''' <summary>Resmin alana yerleşimi. Stretch = alana gerilir (önceki davranış), Zoom = oran korunarak sığdırılır.</summary>
        Public Enum ImageSizeModes As Byte
            Stretch
            Zoom
        End Enum

#Region " Properties"
        Public ItemNumber As Integer

        <CategoryAttribute("Genel"), Description("Nesne Adı")>
        Public Property Name As String

        <CategoryAttribute("Genel"), Description("Nesne Tipi")>
        Public Property Type As ItemType = ItemType.Label

        <CategoryAttribute("Text"), Description("Nesne verisi")>
        Public Property Text As String = "New Item"

        <TypeConverter(GetType(DataFieldList)), CategoryAttribute("Data"),
         DescriptionAttribute("Nesne Data alanı. Resim öğesinde: resim verisi (Byte()) ya da dosya yolu içeren alan")>
        Public Property DataField As String = ""

        <CategoryAttribute("Data"),
         Description("Metin ifadesi: {ALAN}, {ALAN:biçim}, {TARIH:dd.MM.yyyy}, {SAAT}, {SAYAC:0000}, {SAYFA}, {ETIKETNO}, {TOPLAM}. Doluysa her etikette Text'i üretir")>
        Public Property Ifade As String = ""

        <CategoryAttribute("Data"),
         Description("Baskıda görünürlük koşulu (boş = her zaman). Örn: RENK <> ''  ya da  ADET > 1 AND [STOK ADI] LIKE 'A%'")>
        Public Property GorunurlukKosulu As String = ""

        <Category("Data"), Description("Birleştirilecek alanların listesi")>
        Public Property RefAlanListesi As String = ""

        <CategoryAttribute("Yer"), Description("Nesne Sol üst köşe X koordinatı")>
        Public Property x1 As Single = 10

        <CategoryAttribute("Yer"), Description("Nesne Sol üst köşe Y koordinatı")>
        Public Property y1 As Single = 10

        <CategoryAttribute("Boyut"), Description("Nesne genişliği")>
        Public Property Width As Single = 100

        <CategoryAttribute("Boyut"), Description("Nesne yüksekliği")>
        Public Property Height As Single = 10

        <CategoryAttribute("Barkod"), Description("Barkod için Prefix karakteri")>
        Public Property BarcodePrefixChar As String = ""

        <CategoryAttribute("Text"), Description("Nesne yazı fontu")>
        Public Property MyFont As Font = New Font("Arial", DefaultFontSize)

        <CategoryAttribute("Text"), Description("Yazı hizalama şekli")>
        Public Property TextAlign As ContentAlignment = ContentAlignment.TopLeft

        <CategoryAttribute("Text"), Description("Yazı rengi")>
        Public Property ForeColor As Color = Color.Black
        <CategoryAttribute("Text"), Description("Arka plan rengi")>
        Public Property BackColor As Color = Color.White
        <CategoryAttribute("Text"), Description("Altı çizili")>
        Public Property Underline As Boolean = False

        <CategoryAttribute("Text"), Description("Metin alan genişliğine sığmazsa alt satıra kaysın (False = tek satır)")>
        Public Property WordWrap As Boolean = True

        <CategoryAttribute("Text"), Description("Metin alana sığmazsa yazı boyutunu otomatik küçült (en az 4 punto)")>
        Public Property AutoShrink As Boolean = False

        <CategoryAttribute("Data"), Description("Veri biçimi: dd.MM.yyyy, N2 ya da {0:N2} kg gibi tam biçim metni")>
        Public Property DataFormat As String = ""

        <CategoryAttribute("Çizgi"), Description("Nesne çizgi rengi")>
        Public Property LineColor As Color = Color.Black
        <CategoryAttribute("Çizgi"), Description("Nesne çizgi kalınlığı")> Public Property LineWidth As Single = DefaultLineWidth
        <CategoryAttribute("Barkod"), Description("Barkod Tipi")> Public Property BarcodeType As BarcodeTypes

        <TypeConverter(GetType(VeriFieldList)), CategoryAttribute("Barkod"),
         DescriptionAttribute("Barkod verisini alacağı metin öğesinin adı")>
        Public Property BarkodVeriAlanı As String = ""

        <CategoryAttribute("Barkod"), Description("Barkod alt yazı")>
        Public Property BarcodeText As Boolean = True
        <CategoryAttribute("Resim"), Description("Resim")> Public Property Image As Image

        <CategoryAttribute("Resim"), Description("Resim dosyası yolu (doluysa gömülü resmin yerine dosyadan okunur; göreli yol şablon klasörüne göredir)")>
        Public Property ImageFile As String = ""

        <CategoryAttribute("Resim"), Description("Stretch = alana ger, Zoom = oranı koruyarak sığdır")>
        Public Property ImageSizeMode As ImageSizeModes = ImageSizeModes.Stretch

        <CategoryAttribute("Çizgi"), Description("Kutu / elips dolgu rengi (Transparent = dolgusuz)")>
        Public Property FillColor As Color = Color.Transparent

        <CategoryAttribute("Çizgi"), Description("Kutu köşe yuvarlama yarıçapı (mm, 0 = köşeli)")>
        Public Property CornerRadius As Single = 0

        Public Grf As Drawing.Graphics

        ' ---- Çalışma zamanı durumu: şablona kaydedilmez ----

        ''' <summary>Öğenin ait olduğu etiket (alan listeleri ve göreli resim yolları için).</summary>
        Friend Owner As Label

        ''' <summary>Veri satırından gelen resim. Image'a yazılmaz; yoksa şablona son satırın resmi gömülürdü.</summary>
        Friend VeriResmi As Image
        ''' <summary>Veri satırından gelen resim dosyası yolu.</summary>
        Friend VeriResimYolu As String
        ''' <summary>VeriResmi'nin üretildiği ham değer (aynı değer tekrar yüklenmesin diye).</summary>
        Friend VeriDegeri As Object
        ''' <summary>True: resim veri satırından beslenir; satırda resim yoksa öğe boş basılır.</summary>
        Friend VeriKaynakli As Boolean = False

        ''' <summary>GorunurlukKosulu sağlanmadığı için bu etikette basılmayacak.</summary>
        Friend Gizli As Boolean = False

        ' ---- İnteraktif tasarım desteği (Faz A) — additive, mevcut public API'yi değiştirmez ----

        <CategoryAttribute("Genel"), Description("Çizim sırası (z-order); küçük değer arkada çizilir")>
        Public Property Sıra As Integer = 0

        <CategoryAttribute("Genel"), Description("Aynı gruptaki öğeler birlikte taşınır/seçilir (0 = grupsuz)")>
        Public Property GroupId As Integer = 0

        <CategoryAttribute("Genel"), Description("Kilitliyken mouse ile taşınamaz/boyutlandırılamaz")>
        Public Property Locked As Boolean = False

        <CategoryAttribute("Genel"), Description("Kapalıysa öğe tasarımda ve baskıda çizilmez, tasarımda tıklanarak seçilemez (koşullu görünürlükten bağımsız)")>
        Public Property Gorunur As Boolean = True

        Private mOpaklik As Integer = 100
        <CategoryAttribute("Genel"), Description("Opaklık (0-100, 100 = tam opak). Metin, kutu, elips, çizgi ve resimde geçerlidir; barkodda yok sayılır (okunabilirlik). Termal (ZPL/EPL) çıktıda etkisizdir")>
        Public Property Opaklik As Integer
            Get
                Return mOpaklik
            End Get
            Set(value As Integer)
                mOpaklik = Math.Max(0, Math.Min(100, value))
            End Set
        End Property

        ''' <summary>Rengin alfa değerini Opaklık oranında azaltır. Opaklık = 100 ise renk aynen döner.</summary>
        Private Function Soluk(C As Color) As Color
            If mOpaklik >= 100 Then Return C
            Return Color.FromArgb(CInt(C.A * mOpaklik / 100.0), C)
        End Function

        <CategoryAttribute("Genel"), Description("Nesne mouse ile seçili mi")>
        Public Property Selected As Boolean
            Get
                Return mSelected
            End Get
            Set(value As Boolean)
                RaiseEvent ItemSelected(Name)
                mSelected = value
            End Set
        End Property

        Private mRotationDeg As Integer = 0
        <CategoryAttribute("Yer"), Description("Döndürme açısı (derece, saat yönünde, 0-359). Öğe kendi merkezi etrafında döner")>
        Public Property RotationDeg As Integer
            Get
                Return mRotationDeg
            End Get
            Set(value As Integer)
                Dim v As Integer = value Mod 360
                If v < 0 Then v += 360
                mRotationDeg = v
            End Set
        End Property

        ''' <summary>x1/y1/Width/Height'in (mm) printer-unit (1/100 inç) karşılığı — mouse/hit-test kodu
        ''' bu birimde çalışır (ekran/PBox piksel uzayıyla aynı). Set edilince x1/y1/Width/Height güncellenir.</summary>
        <CategoryAttribute("Yer"), Description("Konum ve boyut (printer-unit) — x1/y1/Width/Height'in bu birimdeki karşılığı")>
        Public Property Rect As Rectangle
            Get
                Return New Rectangle(CInt(x1 * mm), CInt(y1 * mm), CInt(Width * mm), CInt(Height * mm))
            End Get
            Set(value As Rectangle)
                x1 = value.X / mm
                y1 = value.Y / mm
                Width = value.Width / mm
                Height = value.Height / mm
            End Set
        End Property

        ''' <summary>Rect'in yuvarlamasız karşılığı (printer-unit). Tasarım ekranı bunu kullanır: taşıma ve
        ''' boyutlandırmada mm değerleri tam sayıya yuvarlanıp kaymaz.</summary>
        <Browsable(False)>
        Public Property RectF As RectangleF
            Get
                Return New RectangleF(x1 * mm, y1 * mm, Width * mm, Height * mm)
            End Get
            Set(value As RectangleF)
                x1 = value.X / mm
                y1 = value.Y / mm
                Width = value.Width / mm
                Height = value.Height / mm
            End Set
        End Property

        ''' <summary>Döndürülmüş öğenin ekranda kapladığı sınır dikdörtgeni (marquee seçimi için).</summary>
        Public ReadOnly Property EffectiveRect As Rectangle
            Get
                Dim R As Rectangle = Rect
                If mRotationDeg = 90 OrElse mRotationDeg = 270 Then
                    Dim cx As Integer = R.X + R.Width \ 2
                    Dim cy As Integer = R.Y + R.Height \ 2
                    Return New Rectangle(cx - R.Height \ 2, cy - R.Width \ 2, R.Height, R.Width)
                End If
                If mRotationDeg = 0 OrElse mRotationDeg = 180 Then Return R

                Dim Rad As Double = mRotationDeg * Math.PI / 180
                Dim W As Double = Math.Abs(R.Width * Math.Cos(Rad)) + Math.Abs(R.Height * Math.Sin(Rad))
                Dim H As Double = Math.Abs(R.Width * Math.Sin(Rad)) + Math.Abs(R.Height * Math.Cos(Rad))
                Return Rectangle.Round(New RectangleF(CSng(R.X + R.Width / 2.0 - W / 2), CSng(R.Y + R.Height / 2.0 - H / 2), CSng(W), CSng(H)))
            End Get
        End Property

        ''' <summary>Dönme merkezi (çizimde kullanılanla aynı: Rect'in merkezi).</summary>
        Friend Function Merkez() As PointF
            Dim R As Rectangle = Rect
            Return New PointF(R.X + R.Width / 2.0F, R.Y + R.Height / 2.0F)
        End Function

        ''' <summary>Vektörü saat yönünde Derece kadar döndürür.</summary>
        Friend Shared Function VektorDondur(v As PointF, Derece As Integer) As PointF
            Dim Rad As Double = Derece * Math.PI / 180
            Dim C As Double = Math.Cos(Rad)
            Dim S As Double = Math.Sin(Rad)
            Return New PointF(CSng(v.X * C - v.Y * S), CSng(v.X * S + v.Y * C))
        End Function

        ''' <summary>Öğe koordinatlarındaki (kenar boşluğu orijinli, printer-unit) noktayı öğenin döndürülmemiş
        ''' uzayına çevirir: döndürülmüş öğede tutamak ve isabet testleri bununla yapılır.</summary>
        Friend Function YerelNokta(p As PointF) As PointF
            If mRotationDeg = 0 Then Return p
            Dim M As PointF = Merkez()
            Dim V As PointF = VektorDondur(New PointF(p.X - M.X, p.Y - M.Y), -mRotationDeg)
            Return New PointF(M.X + V.X, M.Y + V.Y)
        End Function

        ''' <summary>Nokta (kenar boşluğu orijinli, printer-unit) öğenin üzerinde mi? Döndürmeyi hesaba katar;
        ''' çizgilerde çizgiye uzaklığa bakar (sıfır kalınlıklı dikdörtgen tıklanamaz).</summary>
        Public Function HitTest(p As PointF, Optional Tolerans As Single = 3) As Boolean
            If Not Gorunur Then Return False
            Dim L As PointF = YerelNokta(p)
            Dim R As RectangleF = RectF

            If Type = ItemType.Line Then
                Dim dx As Double = R.Width
                Dim dy As Double = R.Height
                Dim Uz2 As Double = dx * dx + dy * dy
                Dim t As Double = 0
                If Uz2 > 0 Then t = Math.Max(0, Math.Min(1, ((L.X - R.X) * dx + (L.Y - R.Y) * dy) / Uz2))
                Dim ex As Double = L.X - (R.X + t * dx)
                Dim ey As Double = L.Y - (R.Y + t * dy)
                Return Math.Sqrt(ex * ex + ey * ey) <= Math.Max(Tolerans, LineWidth / 2)
            End If

            If R.Width < Tolerans * 2 Then R = New RectangleF(R.X - Tolerans, R.Y, R.Width + Tolerans * 2, R.Height)
            If R.Height < Tolerans * 2 Then R = New RectangleF(R.X, R.Y - Tolerans, R.Width, R.Height + Tolerans * 2)
            Return R.Contains(L)
        End Function

#End Region

        Public Enum PosSizableRect
            UpMiddle
            LeftMiddle
            LeftBottom
            LeftUp
            RightUp
            RightMiddle
            RightBottom
            BottomMiddle
            None
        End Enum

        Private mSelected As Boolean
        Private sizeNodeRect As Integer = 6

        Public Event ItemSelected(Itemname As String)

        Public Sub New(Optional ItemType As ItemType = ItemType.Label, Optional Ad As String = vbNullString)
            ItemCount += 1
            ItemNumber = ItemCount
            Type = ItemType

            If Ad = vbNullString Then
                Select Case ItemType
                    Case ItemType.Label
                        Name = "Etiket Alanı " & ItemCount.ToString
                    Case LabelItem.ItemType.Text
                        Name = "Yazı Alanı" & ItemCount.ToString
                    Case LabelItem.ItemType.Barcode
                        Name = "Barkod Alanı " & ItemCount.ToString
                    Case LabelItem.ItemType.Box
                        Name = "Kutu " & ItemCount.ToString
                    Case LabelItem.ItemType.Line
                        Name = "Cizgi " & ItemCount.ToString
                    Case LabelItem.ItemType.Image
                        Name = "Resim " & ItemCount.ToString
                    Case LabelItem.ItemType.Ellipse
                        Name = "Elips " & ItemCount.ToString
                End Select
            Else
                Name = Ad
            End If

            ' Elipsi tanımayan eski sürümler öğeyi metin sanar; boş metin hiçbir şey basmaz.
            If ItemType = ItemType.Ellipse Then Text = ""

        End Sub

        Public Sub Yazdır(Grafics As Drawing.Graphics, X0 As Single, Y0 As Single)
            Yazdır(Grafics, X0, Y0, 0)
        End Sub

        ' 0 = Grafics'in kendi çözünürlüğü (baskı/bitmap). > 0 = önizleme: barkod, bu çözünürlükteki
        ' yazıcıda çıkacağı boyutta çizilir.
        Private mHedefDpi As Single = 0

        ''' <summary>HedefDpi: tasarım ekranı gibi düşük çözünürlüklü yüzeylerde barkodu, verilen yazıcı
        ''' çözünürlüğünde basılacağı boyutta göstermek için. 0 verilirse Grafics'in çözünürlüğü kullanılır.</summary>
        Public Sub Yazdır(Grafics As Drawing.Graphics, X0 As Single, Y0 As Single, HedefDpi As Single)

            If Gizli OrElse Not Gorunur Then Exit Sub

            mHedefDpi = HedefDpi
            Grf = Grafics

            ' Döndürme — RotationDeg=0 olan öğelerde bu blok no-op'tur.
            Dim RotationState As Drawing2D.GraphicsState = Nothing
            If mRotationDeg <> 0 Then
                Dim R As Rectangle = Rect
                Dim cx As Single = R.X + X0 + R.Width / 2.0F
                Dim cy As Single = R.Y + Y0 + R.Height / 2.0F
                RotationState = Grf.Save()
                Grf.TranslateTransform(cx, cy)
                Grf.RotateTransform(mRotationDeg)
                Grf.TranslateTransform(-cx, -cy)
            End If

            Select Case Type
                Case ItemType.Label
                    DrawText(X0, Y0)
                Case ItemType.Barcode
                    DrawBarcode(X0, Y0)
                Case ItemType.Text
                    DrawText(X0, Y0)
                Case ItemType.Box
                    DrawBox(X0, Y0)
                Case ItemType.Line
                    DrawLine(X0, Y0)
                Case ItemType.Image
                    DrawImage(X0, Y0)
                Case ItemType.Ellipse
                    DrawEllipse(X0, Y0)
            End Select

            If Not IsNothing(RotationState) Then Grf.Restore(RotationState)
        End Sub

        ''' <summary>Seçiliyken kırmızı boyutlandırma kolları çizer (Faz A) — Yazdır()'dan ayrı, additive.
        ''' Yalnızca interaktif tasarım ekranından (Label.PBox paint) çağrılır; PrintPage/PrintPreview
        ''' bunu hiç çağırmaz, dolayısıyla baskı çıktısı etkilenmez.</summary>
        Public Sub DrawSelectionHandles(g As Graphics, X0 As Integer, Y0 As Integer)
            ' Tutamaklar öğeyle birlikte döner.
            Dim Durum As Drawing2D.GraphicsState = Nothing
            If mRotationDeg <> 0 Then
                Dim M As PointF = Merkez()
                Durum = g.Save()
                g.TranslateTransform(M.X + X0, M.Y + Y0)
                g.RotateTransform(mRotationDeg)
                g.TranslateTransform(-(M.X + X0), -(M.Y + Y0))
            End If

            Using pen As New Pen(Color.Red)
                For Each pos As PosSizableRect In [Enum].GetValues(GetType(PosSizableRect))
                    g.DrawRectangle(pen, GetRect(pos, X0, Y0))
                Next
            End Using

            If Durum IsNot Nothing Then g.Restore(Durum)
        End Sub

        ''' <summary>Bir ekran noktasının hangi boyutlandırma kolunun üzerinde olduğunu döner (None = hiçbiri).</summary>
        Public Function GetNodeSelectable(p As Point, X0 As Integer, Y0 As Integer) As PosSizableRect
            Return GetNodeSelectable(New PointF(p.X, p.Y), X0, Y0)
        End Function

        ''' <summary>Yuvarlamasız sürüm; döndürülmüş öğede noktayı öğenin kendi uzayına çevirerek bakar.</summary>
        Public Function GetNodeSelectable(p As PointF, X0 As Integer, Y0 As Integer) As PosSizableRect
            Dim L As PointF = YerelNokta(New PointF(p.X - X0, p.Y - Y0))
            For Each r As PosSizableRect In [Enum].GetValues(GetType(PosSizableRect))
                If r <> PosSizableRect.None AndAlso RectangleF.Inflate(GetRect(r, 0, 0), 1, 1).Contains(L) Then
                    Return r
                End If
            Next
            Return PosSizableRect.None
        End Function

        Private Function CreateRectSizableNode(x As Integer, y As Integer) As Rectangle
            Return New Rectangle(x - sizeNodeRect \ 2, y - sizeNodeRect \ 2, sizeNodeRect, sizeNodeRect)
        End Function

        Private Function GetRect(p As PosSizableRect, X0 As Integer, Y0 As Integer) As Rectangle
            Dim R As Rectangle = Rect
            Select Case p
                Case PosSizableRect.LeftUp
                    Return CreateRectSizableNode(R.X + sizeNodeRect \ 2 + X0, R.Y + sizeNodeRect \ 2 + Y0)
                Case PosSizableRect.LeftMiddle
                    Return CreateRectSizableNode(R.X + sizeNodeRect \ 2 + X0, R.Y + R.Height \ 2 + Y0)
                Case PosSizableRect.LeftBottom
                    Return CreateRectSizableNode(R.X + sizeNodeRect \ 2 + X0, R.Y + R.Height - sizeNodeRect \ 2 + Y0)
                Case PosSizableRect.BottomMiddle
                    Return CreateRectSizableNode(R.X + R.Width \ 2 + X0, R.Y + R.Height - sizeNodeRect \ 2 + Y0)
                Case PosSizableRect.RightUp
                    Return CreateRectSizableNode(R.X + R.Width - sizeNodeRect \ 2 + X0, R.Y + sizeNodeRect \ 2 + Y0)
                Case PosSizableRect.RightBottom
                    Return CreateRectSizableNode(R.X + R.Width - sizeNodeRect \ 2 + X0, R.Y + R.Height - sizeNodeRect \ 2 + Y0)
                Case PosSizableRect.RightMiddle
                    Return CreateRectSizableNode(R.X + R.Width - sizeNodeRect \ 2 + X0, R.Y + R.Height \ 2 + Y0)
                Case PosSizableRect.UpMiddle
                    Return CreateRectSizableNode(R.X + R.Width \ 2 + X0, R.Y + sizeNodeRect \ 2 + Y0)
                Case Else
                    Return New Rectangle()
            End Select
        End Function

#Region "Drawing Items"
        Private Sub DrawText(X0 As Single, Y0 As Single)
            Using Sf As New StringFormat

                ' X hesapla
                Select Case TextAlign
                    Case ContentAlignment.BottomLeft, ContentAlignment.MiddleLeft, ContentAlignment.TopLeft
                        Sf.Alignment = StringAlignment.Near
                    Case ContentAlignment.BottomRight, ContentAlignment.MiddleRight, ContentAlignment.TopRight
                        Sf.Alignment = StringAlignment.Far
                    Case ContentAlignment.BottomCenter, ContentAlignment.MiddleCenter, ContentAlignment.TopCenter
                        Sf.Alignment = StringAlignment.Center
                End Select

                ' Y Hesapla
                Select Case TextAlign
                    Case ContentAlignment.BottomCenter, ContentAlignment.BottomLeft, ContentAlignment.BottomRight
                        Sf.LineAlignment = StringAlignment.Far
                    Case ContentAlignment.MiddleCenter, ContentAlignment.MiddleLeft, ContentAlignment.MiddleRight
                        Sf.LineAlignment = StringAlignment.Center
                    Case ContentAlignment.TopCenter, ContentAlignment.TopLeft, ContentAlignment.TopRight
                        Sf.LineAlignment = StringAlignment.Near
                End Select

                ' Varsayılan (WordWrap=True) önceki davranıştır: metin alan genişliğinde alt satıra kayar.
                If Not WordWrap Then Sf.FormatFlags = Sf.FormatFlags Or StringFormatFlags.NoWrap

                Dim Layout As New RectangleF(x1 * mm + X0, y1 * mm + Y0, Width * mm, Height * mm)

                ' Arka plan rengini çiz
                If BackColor <> Color.Transparent Then
                    Using BackBrush As New SolidBrush(Soluk(BackColor))
                        Grf.FillRectangle(BackBrush, Layout)
                    End Using
                End If

                Dim FStyle As FontStyle = MyFont.Style
                If Underline Then FStyle = FStyle Or FontStyle.Underline

                ' Otomatik küçültme yalnızca bu çizim için geçerlidir; MyFont (ve kayıtlı şablon) değişmez.
                Dim FSize As Single = MyFont.Size
                If AutoShrink Then FSize = SigacakPunto(Sf, Layout, FStyle)

                Using NewFont As New Font(MyFont.FontFamily, FSize, FStyle)
                    Using ForeBrush As New SolidBrush(Soluk(ForeColor))
                        Grf.DrawString(Text, NewFont, ForeBrush, Layout, Sf)
                    End Using
                End Using

            End Using
        End Sub

        ''' <summary>Metnin alana sığdığı en büyük punto (MyFont.Size'dan aşağı 0,5 adımla, en az 4).</summary>
        Private Function SigacakPunto(Sf As StringFormat, Layout As RectangleF, FStyle As FontStyle) As Single
            Const EnKucuk As Single = 4
            Dim Punto As Single = MyFont.Size
            If String.IsNullOrEmpty(Text) OrElse Layout.Width <= 0 OrElse Layout.Height <= 0 Then Return Punto

            Dim Sinir As New SizeF(If(WordWrap, Layout.Width, 100000.0F), 100000.0F)
            While Punto > EnKucuk
                Using F As New Font(MyFont.FontFamily, Punto, FStyle)
                    Dim Olcu As SizeF = Grf.MeasureString(Text, F, Sinir, Sf)
                    If Olcu.Width <= Layout.Width AndAlso Olcu.Height <= Layout.Height Then Return Punto
                End Using
                Punto -= 0.5F
            End While
            Return EnKucuk
        End Function

#Region "Barkod"

        ''' <summary>Code128 yazıcısının FNC1 olarak yorumladığı kaçış karakteri.</summary>
        Private Const Fnc1 As Char = ChrW(&HF1)

        ' Önceden tanımlı uzunluktaki AI önekleri — bunlardan sonra FNC1 ayracı gerekmez.
        Private Shared ReadOnly SabitUzunlukAI As String() = {"00", "01", "02", "03", "04", "11", "12", "13", "14", "15", "16", "17", "18", "19", "20", "31", "32", "33", "34", "35", "36", "41"}

        ''' <summary>GS1 mod-10 kontrol hanesi (EAN-13, EAN-8, UPC-A, ITF-14). Rakamlar: kontrol hanesi hariç veri.</summary>
        Public Shared Function Gs1KontrolHanesi(Rakamlar As String) As Char
            Dim Toplam As Integer = 0
            Dim Agirlik As Integer = 3
            For i As Integer = Rakamlar.Length - 1 To 0 Step -1
                Toplam += (AscW(Rakamlar(i)) - AscW("0"c)) * Agirlik
                Agirlik = If(Agirlik = 3, 1, 3)
            Next
            Return ChrW(AscW("0"c) + (10 - Toplam Mod 10) Mod 10)
        End Function

        ' Uzunluk: kontrol hanesi dahil toplam hane. Eksik kontrol hanesi eklenir, verilmişse doğrulanır.
        Private Shared Function SabitUzunlukluVeri(Veri As String, Uzunluk As Integer) As String
            If Not Veri.All(Function(c) c >= "0"c AndAlso c <= "9"c) Then
                Throw New ArgumentException("Veri sadece rakam içermelidir")
            End If
            If Veri.Length = Uzunluk - 1 Then Return Veri & Gs1KontrolHanesi(Veri)
            If Veri.Length = Uzunluk Then
                If Gs1KontrolHanesi(Veri.Substring(0, Uzunluk - 1)) <> Veri(Uzunluk - 1) Then
                    Throw New ArgumentException("Kontrol hanesi hatalı (olması gereken: " & Gs1KontrolHanesi(Veri.Substring(0, Uzunluk - 1)) & ")")
                End If
                Return Veri
            End If
            Throw New ArgumentException("Veri " & (Uzunluk - 1) & " veya " & Uzunluk & " rakam olmalı (mevcut: " & Veri.Length & ")")
        End Function

        ' "(01)12345678901231(10)ABC" → AI parantezleri atılır, değişken uzunluklu alanların arasına FNC1 konur.
        Private Shared Function Gs1Veri(Veri As String) As String
            If Not Veri.Contains("("c) Then Return Veri

            Dim Sb As New System.Text.StringBuilder
            Dim Parcalar As String() = Veri.Split({"("c}, StringSplitOptions.RemoveEmptyEntries)

            For i As Integer = 0 To Parcalar.Length - 1
                Dim Kapat As Integer = Parcalar(i).IndexOf(")"c)
                If Kapat < 2 Then Throw New ArgumentException("GS1 verisi (AI)değer biçiminde olmalı")

                Dim AI As String = Parcalar(i).Substring(0, Kapat)
                Sb.Append(AI).Append(Parcalar(i).Substring(Kapat + 1))

                If i < Parcalar.Length - 1 AndAlso Not SabitUzunlukAI.Contains(AI.Substring(0, 2)) Then Sb.Append(Fnc1)
            Next

            Return Sb.ToString
        End Function

        ''' <summary>Barkodu modül matrisi olarak üretir (modül başına 1 hücre, kenar boşluksuz).
        ''' OkunurMetin: 1D barkodlarda çubukların altına yazılacak metin; 2D'de Nothing.</summary>
        Private Function BarkodMatrisi(ByRef OkunurMetin As String) As ZXing.Common.BitMatrix
            Dim Veri As String = BarcodePrefixChar & If(Text, "").TrimEnd
            Dim Fmt As ZXing.BarcodeFormat
            OkunurMetin = Veri

            Select Case BarcodeType
                Case BarcodeTypes.Code128
                    Fmt = ZXing.BarcodeFormat.CODE_128
                Case BarcodeTypes.Code39
                    Fmt = ZXing.BarcodeFormat.CODE_39
                Case BarcodeTypes.EAN_13
                    Fmt = ZXing.BarcodeFormat.EAN_13
                    Veri = SabitUzunlukluVeri(Veri, 13)
                    OkunurMetin = Veri
                Case BarcodeTypes.EAN_8
                    Fmt = ZXing.BarcodeFormat.EAN_8
                    Veri = SabitUzunlukluVeri(Veri, 8)
                    OkunurMetin = Veri
                Case BarcodeTypes.UPC_A
                    Fmt = ZXing.BarcodeFormat.UPC_A
                    Veri = SabitUzunlukluVeri(Veri, 12)
                    OkunurMetin = Veri
                Case BarcodeTypes.ITF
                    Fmt = ZXing.BarcodeFormat.ITF
                    If Not Veri.All(Function(c) c >= "0"c AndAlso c <= "9"c) Then Throw New ArgumentException("Veri sadece rakam içermelidir")
                    If Veri.Length Mod 2 <> 0 Then Throw New ArgumentException("ITF çift sayıda rakam ister (mevcut: " & Veri.Length & ")")
                Case BarcodeTypes.GS1_128
                    Fmt = ZXing.BarcodeFormat.CODE_128
                    Veri = Fnc1 & Gs1Veri(Veri)
                Case BarcodeTypes.QR
                    Fmt = ZXing.BarcodeFormat.QR_CODE
                    OkunurMetin = Nothing
                Case BarcodeTypes.DATA_MATRIX
                    Fmt = ZXing.BarcodeFormat.DATA_MATRIX
                    OkunurMetin = Nothing
                Case BarcodeTypes.PDF_417
                    Fmt = ZXing.BarcodeFormat.PDF_417
                    OkunurMetin = Nothing
                Case BarcodeTypes.AZTEC
                    Fmt = ZXing.BarcodeFormat.AZTEC
                    OkunurMetin = Nothing
                Case Else
                    Throw New NotSupportedException("Desteklenmeyen barkod tipi")
            End Select

            Dim Ipuclari As New Dictionary(Of ZXing.EncodeHintType, Object) From {{ZXing.EncodeHintType.MARGIN, 0}}

            ' 2D barkodların varsayılan kodlaması ISO-8859-1'dir; Ş, İ, Ğ, ı gibi karakterler sessizce
            ' S, I, G, i'ye dönüşür. Yalnızca böyle bir karakter varsa UTF-8'e geçilir (mevcut kodlar değişmez).
            If Not BarkodTekBoyutlu AndAlso Veri.Any(Function(c) AscW(c) > 255) Then
                Ipuclari(ZXing.EncodeHintType.CHARACTER_SET) = "UTF-8"
            End If
            Return New ZXing.MultiFormatWriter().encode(Veri, Fmt, 0, 0, Ipuclari)
        End Function

        Private ReadOnly Property BarkodTekBoyutlu As Boolean
            Get
                Select Case BarcodeType
                    Case BarcodeTypes.QR, BarcodeTypes.DATA_MATRIX, BarcodeTypes.PDF_417, BarcodeTypes.AZTEC
                        Return False
                    Case Else
                        Return True
                End Select
            End Get
        End Property

        ''' <summary>1 çizim biriminin (1/100 inç) aygıtta kaç piksel ettiği (zoom ve yazıcı çözünürlüğü dahil).</summary>
        Private Function AygitOlcegi() As SizeF
            Dim P As PointF() = {New PointF(0, 0), New PointF(1, 0), New PointF(0, 1)}
            Grf.TransformPoints(Drawing2D.CoordinateSpace.Device, Drawing2D.CoordinateSpace.World, P)
            Return New SizeF(CSng(Math.Sqrt((P(1).X - P(0).X) ^ 2 + (P(1).Y - P(0).Y) ^ 2)),
                             CSng(Math.Sqrt((P(2).X - P(0).X) ^ 2 + (P(2).Y - P(0).Y) ^ 2)))
        End Function

        ' Noktayı aygıt piksel ızgarasına oturtur. Kenarlar piksel sınırının çeyrek piksel gerisine alınır;
        ' böylece hem raster (piksel merkezi kuralı) hem yazıcı (koordinat yuvarlama) yolunda
        ' kayan nokta hatası çubuk genişliğini 1 piksel oynatamaz.
        Private Function PikseleOturt(Nokta As PointF) As PointF
            Dim P As PointF() = {Nokta}
            Grf.TransformPoints(Drawing2D.CoordinateSpace.Device, Drawing2D.CoordinateSpace.World, P)
            P(0) = New PointF(CSng(Math.Round(P(0).X)) - 0.25F, CSng(Math.Round(P(0).Y)) - 0.25F)
            Grf.TransformPoints(Drawing2D.CoordinateSpace.World, Drawing2D.CoordinateSpace.Device, P)
            Return P(0)
        End Function

        ' Modül boyutunu (çizim birimi) ve başlangıç noktasını hesaplar.
        ' Modül, hedef çözünürlükte tam sayı piksele yuvarlanır (aşağı): termal yazıcıda çubuk genişlikleri
        ' bozulmaz. Barkod alanın içinde ortalanır; alandan dar çıkabilir, taşmaz.
        ' mHedefDpi > 0 ise (tasarım ekranı) yazıcıda çıkacak boyut ekranda aynen gösterilir.
        Private Sub ModulHesapla(Hedef As RectangleF, Sutun As Integer, Satir As Integer, Kare As Boolean,
                                 ByRef ModW As Single, ByRef ModH As Single, ByRef Bas As PointF)
            Dim Olcek As SizeF = AygitOlcegi()
            Dim Onizleme As Boolean = mHedefDpi > 0
            If Onizleme Then Olcek = New SizeF(mHedefDpi / 100.0F, mHedefDpi / 100.0F)

            Dim PxX As Double = Hedef.Width * Olcek.Width / Sutun
            Dim Px As Double = Math.Floor(If(Kare, Math.Min(PxX, Hedef.Height * Olcek.Height / Satir), PxX) + 0.001)

            If Px >= 1 AndAlso Olcek.Width > 0 AndAlso Olcek.Height > 0 Then
                ModW = CSng(Px / Olcek.Width)
                ModH = If(Kare, CSng(Math.Max(1.0, Math.Round(ModW * Olcek.Height)) / Olcek.Height), 0)
                Bas = New PointF(Hedef.X + (Hedef.Width - ModW * Sutun) / 2,
                                 If(Kare, Hedef.Y + (Hedef.Height - ModH * Satir) / 2, Hedef.Y))
                If Not Onizleme Then Bas = PikseleOturt(Bas)
            Else
                ' Alan, modül başına 1 pikselden dar: sığdır (okunabilirlik garanti değil).
                ModW = If(Kare, Math.Min(Hedef.Width / Sutun, Hedef.Height / Satir), Hedef.Width / Sutun)
                ModH = If(Kare, ModW, 0)
                Bas = New PointF(Hedef.X + (Hedef.Width - ModW * Sutun) / 2,
                                 If(Kare, Hedef.Y + (Hedef.Height - ModH * Satir) / 2, Hedef.Y))
            End If
        End Sub

        ' Bir matris satırındaki dolu modül dizilerini dikdörtgen olarak boyar.
        Private Sub SatirBoya(M As ZXing.Common.BitMatrix, Satir As Integer, X As Single, Y As Single, ModW As Single, Yukseklik As Single)
            Dim i As Integer = 0
            While i < M.Width
                If M(i, Satir) Then
                    Dim Ilk As Integer = i
                    While i < M.Width AndAlso M(i, Satir)
                        i += 1
                    End While
                    Grf.FillRectangle(Brushes.Black, X + Ilk * ModW, Y, (i - Ilk) * ModW, Yukseklik)
                Else
                    i += 1
                End If
            End While
        End Sub

        Private Sub Barkod1DCiz(M As ZXing.Common.BitMatrix, Hedef As RectangleF, Yazi As String)
            Dim ModW, ModH As Single
            Dim Bas As PointF
            ModulHesapla(Hedef, M.Width, 1, False, ModW, ModH, Bas)

            Dim CubukH As Single = Hedef.Height

            If Not String.IsNullOrEmpty(Yazi) Then
                ' Alt yazı MyFont ile yazılır; alan yüksekliğinin %40'ını aşarsa küçültülür.
                Dim Punto As Single = MyFont.Size
                Using Olcum As New Font(MyFont.FontFamily, Punto, MyFont.Style)
                    Dim Yuk As Single = Olcum.GetHeight(Grf)
                    If Yuk > Hedef.Height * 0.4F Then Punto = Punto * Hedef.Height * 0.4F / Yuk
                End Using

                Using F As New Font(MyFont.FontFamily, Math.Max(Punto, 1.0F), MyFont.Style)
                    Using Sf As New StringFormat With {.Alignment = StringAlignment.Center,
                                                       .LineAlignment = StringAlignment.Far,
                                                       .FormatFlags = StringFormatFlags.NoWrap}
                        Dim Yuk As Single = F.GetHeight(Grf)
                        CubukH = Hedef.Height - Yuk
                        Grf.DrawString(Yazi, F, Brushes.Black, New RectangleF(Hedef.X, Hedef.Y + CubukH, Hedef.Width, Yuk), Sf)
                    End Using
                End Using
            End If

            SatirBoya(M, 0, Bas.X, Bas.Y, ModW, CubukH)
        End Sub

        Private Sub Barkod2DCiz(M As ZXing.Common.BitMatrix, Hedef As RectangleF)
            Dim ModW, ModH As Single
            Dim Bas As PointF
            ModulHesapla(Hedef, M.Width, M.Height, True, ModW, ModH, Bas)

            For Satir As Integer = 0 To M.Height - 1
                SatirBoya(M, Satir, Bas.X, Bas.Y + Satir * ModH, ModW, ModH)
            Next
        End Sub

        Private Sub DrawBarcode(X0 As Single, Y0 As Single)
            Dim Hedef As New RectangleF(x1 * mm + X0, y1 * mm + Y0, Width * mm, Height * mm)
            Dim Matris As ZXing.Common.BitMatrix = Nothing
            Dim OkunurMetin As String = Nothing
            Dim BarcodeError As String = Nothing

            Try
                Matris = BarkodMatrisi(OkunurMetin)
            Catch ex As Exception
                BarcodeError = BarcodeType.ToString & " Hata: " & ex.Message
            End Try

            Try
                If Matris IsNot Nothing Then
                    ' Bitmap üretip germek yerine modüller doğrudan (vektör) çizilir: yazıcı çözünürlüğünde keskin kenar.
                    Dim OncekiMod As Drawing2D.SmoothingMode = Grf.SmoothingMode
                    Grf.SmoothingMode = Drawing2D.SmoothingMode.None
                    Try
                        If BarkodTekBoyutlu Then
                            Barkod1DCiz(Matris, Hedef, If(BarcodeText, OkunurMetin, Nothing))
                        Else
                            Barkod2DCiz(Matris, Hedef)
                        End If
                    Finally
                        Grf.SmoothingMode = OncekiMod
                    End Try
                ElseIf BarcodeError IsNot Nothing Then
                    ' Barkod üretilemediğinde çizim alanına kırmızı hata mesajı yaz
                    Using ErrFont As New Font("Arial", 7, FontStyle.Bold)
                        Using ErrBrush As New SolidBrush(Color.Red)
                            Grf.DrawString(BarcodeError, ErrFont, ErrBrush, Hedef)
                        End Using
                    End Using
                End If
            Catch ex As Exception
                ' Baskı döngüsünde modal kutu açılmaz (toplu baskıyı bloklar)
                Trace.TraceError("Barkod Yazdırma Hatası (" & Name & "): " & ex.Message)
            End Try

        End Sub

#End Region

        Friend ReadOnly Property DolguVar As Boolean
            Get
                Return FillColor.A > 0
            End Get
        End Property

        ' Köşeleri yuvarlatılmış dikdörtgen yolu. Yarıçap kısa kenarın yarısını aşamaz.
        Private Shared Function YuvarlakDikdortgen(R As RectangleF, Yaricap As Single) As Drawing2D.GraphicsPath
            Dim Cap As Single = Math.Min(Yaricap, Math.Min(R.Width, R.Height) / 2) * 2
            Dim P As New Drawing2D.GraphicsPath
            P.AddArc(R.X, R.Y, Cap, Cap, 180, 90)
            P.AddArc(R.Right - Cap, R.Y, Cap, Cap, 270, 90)
            P.AddArc(R.Right - Cap, R.Bottom - Cap, Cap, Cap, 0, 90)
            P.AddArc(R.X, R.Bottom - Cap, Cap, Cap, 90, 90)
            P.CloseFigure()
            Return P
        End Function

        Private Sub DrawBox(X0 As Single, Y0 As Single)
            Dim Yuvarlak As Boolean = CornerRadius > 0 AndAlso Width > 0 AndAlso Height > 0

            If Not Yuvarlak AndAlso Not DolguVar Then
                ' Dolgusuz, köşeli kutu: önceki sürümle birebir aynı çizim.
                Using LineBrush As New SolidBrush(Soluk(LineColor))
                    Using LinePen As New Pen(LineBrush, LineWidth)
                        Grf.DrawRectangle(LinePen, x1 * mm + X0, y1 * mm + Y0, Width * mm, Height * mm)
                    End Using
                End Using
                Exit Sub
            End If

            Dim R As New RectangleF(x1 * mm + X0, y1 * mm + Y0, Width * mm, Height * mm)
            Using LinePen As New Pen(Soluk(LineColor), LineWidth)
                If Yuvarlak Then
                    Dim Onceki As Drawing2D.SmoothingMode = Grf.SmoothingMode
                    Grf.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
                    Try
                        Using Yol As Drawing2D.GraphicsPath = YuvarlakDikdortgen(R, CornerRadius * mm)
                            If DolguVar Then
                                Using Dolgu As New SolidBrush(Soluk(FillColor))
                                    Grf.FillPath(Dolgu, Yol)
                                End Using
                            End If
                            If LineWidth > 0 Then Grf.DrawPath(LinePen, Yol)
                        End Using
                    Finally
                        Grf.SmoothingMode = Onceki
                    End Try
                Else
                    Using Dolgu As New SolidBrush(Soluk(FillColor))
                        Grf.FillRectangle(Dolgu, R)
                    End Using
                    If LineWidth > 0 Then Grf.DrawRectangle(LinePen, R.X, R.Y, R.Width, R.Height)
                End If
            End Using
        End Sub

        Private Sub DrawEllipse(X0 As Single, Y0 As Single)
            Dim R As New RectangleF(x1 * mm + X0, y1 * mm + Y0, Width * mm, Height * mm)
            If R.Width <= 0 OrElse R.Height <= 0 Then Exit Sub

            Dim Onceki As Drawing2D.SmoothingMode = Grf.SmoothingMode
            Grf.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
            Try
                If DolguVar Then
                    Using Dolgu As New SolidBrush(Soluk(FillColor))
                        Grf.FillEllipse(Dolgu, R)
                    End Using
                End If
                If LineWidth > 0 Then
                    Using LinePen As New Pen(Soluk(LineColor), LineWidth)
                        Grf.DrawEllipse(LinePen, R)
                    End Using
                End If
            Finally
                Grf.SmoothingMode = Onceki
            End Try
        End Sub

        Private Sub DrawLine(X0 As Single, Y0 As Single)
            Using LineBrush As New SolidBrush(Soluk(LineColor))
                Using LinePen As New Pen(LineBrush, LineWidth)
                    Grf.DrawLine(LinePen, x1 * mm + X0, y1 * mm + Y0, (x1 + Width) * mm + X0, (y1 + Height) * mm + Y0)
                End Using
            End Using
        End Sub

        ' ImageFile için tek girişlik önbellek (aynı dosya her etikette yeniden okunmaz).
        Private mDosyaResmi As Image
        Private mDosyaResmiAnahtar As String

        ''' <summary>Bayt dizisinden, kaynağa bağlı kalmayan resim üretir. Okunamazsa Nothing.</summary>
        Friend Shared Function ResimYukle(Bytes As Byte()) As Image
            If Bytes Is Nothing OrElse Bytes.Length = 0 Then Return Nothing
            Try
                Using MS As New MemoryStream(Bytes)
                    Using Gecici As Image = Image.FromStream(MS)
                        ' Akıştan bağımsız kopya: GDI+, akışı kapanan resmi çizemez.
                        Dim Kopya As New Bitmap(Gecici.Width, Gecici.Height, Imaging.PixelFormat.Format32bppArgb)
                        Using g As Graphics = Graphics.FromImage(Kopya)
                            g.DrawImage(Gecici, New Rectangle(0, 0, Gecici.Width, Gecici.Height))
                        End Using
                        Return Kopya
                    End Using
                End Using
            Catch ex As Exception
                Trace.TraceWarning("Resim okunamadı: " & ex.Message)
                Return Nothing
            End Try
        End Function

        ''' <summary>Dosya yolundan resim (göreli yol: şablon klasörü). Dosyayı kilitlemez (Image.FromFile açık tutar).
        ''' Dosya yoksa ya da okunamazsa Nothing döner; baskı kesilmez.</summary>
        Friend Function DosyadanResim(Yol As String) As Image
            If String.IsNullOrWhiteSpace(Yol) Then Return Nothing
            Try
                Dim Tam As String = Yol.Trim
                If Not Path.IsPathRooted(Tam) AndAlso Owner IsNot Nothing AndAlso Not String.IsNullOrEmpty(Owner.SablonKlasoru) Then
                    Tam = Path.Combine(Owner.SablonKlasoru, Tam)
                End If
                If Not File.Exists(Tam) Then Return Nothing

                Dim Anahtar As String = Tam.ToUpperInvariant & "|" & File.GetLastWriteTimeUtc(Tam).Ticks.ToString
                If Anahtar <> mDosyaResmiAnahtar Then
                    mDosyaResmi?.Dispose()
                    mDosyaResmi = ResimYukle(File.ReadAllBytes(Tam))
                    mDosyaResmiAnahtar = Anahtar
                End If
                Return mDosyaResmi
            Catch ex As Exception
                Trace.TraceWarning("Resim dosyası okunamadı (" & Name & "): " & ex.Message)
                Return Nothing
            End Try
        End Function

        ''' <summary>Çizilecek resim. Öncelik: veri satırından gelen, ImageFile, gömülü Image.</summary>
        Friend Function GecerliResim() As Image
            If VeriKaynakli Then Return If(VeriResmi, DosyadanResim(VeriResimYolu))
            Dim D As Image = DosyadanResim(ImageFile)
            If D IsNot Nothing Then Return D
            Return Me.Image
        End Function

        Private Sub DrawImage(X0 As Single, Y0 As Single)
            Dim Img As Image = GecerliResim()
            If IsNothing(Img) Then Exit Sub

            If ImageSizeMode = ImageSizeModes.Zoom AndAlso Img.Width > 0 AndAlso Img.Height > 0 AndAlso Width > 0 AndAlso Height > 0 Then
                Dim R As New RectangleF(x1 * mm + X0, y1 * mm + Y0, Width * mm, Height * mm)
                Dim Oran As Single = Math.Min(R.Width / Img.Width, R.Height / Img.Height)
                Dim W As Single = Img.Width * Oran
                Dim H As Single = Img.Height * Oran
                ResimCiz(Img, New RectangleF(R.X + (R.Width - W) / 2, R.Y + (R.Height - H) / 2, W, H))
            Else
                ResimCiz(Img, New RectangleF(x1 * mm + X0, y1 * mm + Y0, Width * mm, Height * mm))
            End If
        End Sub

        ' Opaklık 100'de önceki çizimle aynı (Grf.DrawImage); altında alfa renk matrisiyle çizilir.
        Private Sub ResimCiz(Img As Image, Hedef As RectangleF)
            If mOpaklik >= 100 Then
                Grf.DrawImage(Img, Hedef.X, Hedef.Y, Hedef.Width, Hedef.Height)
                Exit Sub
            End If

            Using Attr As New Imaging.ImageAttributes
                Dim M As New Imaging.ColorMatrix(New Single()() {
                    New Single() {1, 0, 0, 0, 0},
                    New Single() {0, 1, 0, 0, 0},
                    New Single() {0, 0, 1, 0, 0},
                    New Single() {0, 0, 0, mOpaklik / 100.0F, 0},
                    New Single() {0, 0, 0, 0, 1}})
                Attr.SetColorMatrix(M)
                Dim Noktalar As PointF() = {New PointF(Hedef.Left, Hedef.Top), New PointF(Hedef.Right, Hedef.Top), New PointF(Hedef.Left, Hedef.Bottom)}
                Grf.DrawImage(Img, Noktalar, New RectangleF(0, 0, Img.Width, Img.Height), GraphicsUnit.Pixel, Attr)
            End Using
        End Sub

        ''' <summary>Çizim yüzeyi referansını bırakır. Grf, PrintPage/Paint olayına aittir; Dispose edilmez.</summary>
        Public Sub CleanUp()
            Grf = Nothing
        End Sub

        ''' <summary>Veri/dosya kaynaklı geçici resimleri serbest bırakır (gömülü Image'a dokunmaz).</summary>
        Friend Sub GeciciResimleriBirak()
            VeriResmi?.Dispose()
            VeriResmi = Nothing
            VeriResimYolu = Nothing
            VeriDegeri = Nothing
            VeriKaynakli = False
            mDosyaResmi?.Dispose()
            mDosyaResmi = Nothing
            mDosyaResmiAnahtar = Nothing
        End Sub
#End Region

    End Class

    ''' <summary>PropertyGrid'de DataField için açılır liste: etiketin veri tablosundaki kolonlar ve
    ''' Label.AlanListesi. Liste dışı değer de yazılabilir.</summary>
    Public Class DataFieldList
        Inherits StringConverter

        Friend Shared Function Sahip(context As ITypeDescriptorContext) As Label
            If context Is Nothing Then Return Nothing
            Dim Itm As LabelItem = TryCast(context.Instance, LabelItem)
            If Itm Is Nothing Then
                ' Çoklu seçimde Instance bir dizidir.
                Dim Dizi As Array = TryCast(context.Instance, Array)
                If Dizi IsNot Nothing AndAlso Dizi.Length > 0 Then Itm = TryCast(Dizi.GetValue(0), LabelItem)
            End If
            Return Itm?.Owner
        End Function

        Public Overloads Overrides Function GetStandardValues(ByVal context As ITypeDescriptorContext) As TypeConverter.StandardValuesCollection
            Dim L As Label = Sahip(context)
            Return New StandardValuesCollection(If(L Is Nothing, New List(Of String), L.AlanAdlari()))
        End Function

        Public Overloads Overrides Function GetStandardValuesSupported(ByVal context As ITypeDescriptorContext) As Boolean
            Return True
        End Function

        Public Overloads Overrides Function GetStandardValuesExclusive(ByVal context As ITypeDescriptorContext) As Boolean
            Return False
        End Function
    End Class

    ''' <summary>PropertyGrid'de BarkodVeriAlanı için açılır liste: etiketteki metin öğelerinin adları.</summary>
    Public Class VeriFieldList
        Inherits StringConverter

        Public Overloads Overrides Function GetStandardValues(ByVal context As ITypeDescriptorContext) As TypeConverter.StandardValuesCollection
            Dim L As Label = DataFieldList.Sahip(context)
            Dim Adlar As New List(Of String) From {""}
            If L IsNot Nothing Then
                For Each Itm As LabelItem In L
                    If Itm.Type = LabelItem.ItemType.Text OrElse Itm.Type = LabelItem.ItemType.Label Then Adlar.Add(Itm.Name)
                Next
            End If
            Return New StandardValuesCollection(Adlar)
        End Function

        Public Overloads Overrides Function GetStandardValuesSupported(ByVal context As ITypeDescriptorContext) As Boolean
            Return True
        End Function

        Public Overloads Overrides Function GetStandardValuesExclusive(ByVal context As ITypeDescriptorContext) As Boolean
            Return False
        End Function

    End Class

End Class
