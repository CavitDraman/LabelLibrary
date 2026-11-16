Imports System.Data
Imports System.Drawing
Imports System.Runtime.InteropServices

' Label: termal yazıcılar için doğrudan çıktı — ZPL (Zebra), EPL (raster), ham yazıcı ve ağ gönderimi.
Partial Public Class LabelProject
    Partial Public Class Label

        ''' <summary>ZPL üretim biçimi.</summary>
        Public Enum ZplModu
            ''' <summary>Etiketin tamamı tek resim olarak gönderilir. Ekrandaki/kağıttaki çıktıyla birebir aynıdır.</summary>
            Resim
            ''' <summary>Metin, kutu, çizgi ve elips yazıcının kendi komutlarıyla; barkod, resim ve yerel karşılığı
            ''' olmayan öğeler (serbest açı, renkli zemin, altı çizili, otomatik küçültme) öğe başına resim olarak gönderilir.
            ''' Veri küçüktür ve metin yazıcı fontuyla basılır; bu yüzden satır kırılımı ve yazı genişliği tasarımdan farklı
            ''' çıkabilir, üst üste binen öğeler birbirini örtmez.</summary>
            Yerel
        End Enum

#Region "ZPL"

        ''' <summary>Etiketi (öğelerin o anki metinleriyle) ZPL komutlarına çevirir. Dpi yazıcının çözünürlüğüdür
        ''' (203, 300, 600). Adet: aynı etiketten kaç tane basılacağı (^PQ).</summary>
        Public Function ToZpl(Optional Dpi As Integer = 203, Optional Modu As ZplModu = ZplModu.Resim,
                              Optional Adet As Integer = 1) As String
            EtiketHazirla(mOnizlemeSatiri, mOnizlemeNo, mOnizlemeToplam, 1)
            Return ZplEtiket(Dpi, Modu, Adet)
        End Function

        ''' <summary>MyDataTable'daki tüm satırları (AdetAlani çoğaltmasıyla, PrintAll gibi) art arda ZPL etiketleri
        ''' olarak üretir. EtiketBasiliyor / BaskiTamamlandi olayları burada da tetiklenir.</summary>
        Public Function ToZplAll(Optional Dpi As Integer = 203, Optional Modu As ZplModu = ZplModu.Resim) As String
            Dim Satirlar As List(Of DataRow) = BaskiSatirlari()
            If Satirlar.Count = 0 Then Return ToZpl(Dpi, Modu)

            Dim Sb As New System.Text.StringBuilder
            Dim Basilan As Integer = 0
            Dim Iptal As Boolean = False

            For i As Integer = 0 To Satirlar.Count - 1
                Dim A As New EtiketBaskiEventArgs(i + 1, Satirlar.Count, 1, Satirlar(i))
                RaiseEvent EtiketBasiliyor(Me, A)
                If A.Cancel Then
                    Iptal = True
                    Exit For
                End If

                EtiketHazirla(Satirlar(i), i + 1, Satirlar.Count, 1)
                Sb.Append(ZplEtiket(Dpi, Modu, 1))
                Basilan += 1
            Next

            mSonBaskiAdedi = Basilan
            RaiseEvent BaskiTamamlandi(Me, New BaskiTamamlandiEventArgs(Basilan, Iptal))
            Return Sb.ToString
        End Function

        ' Hazırlanmış (EtiketHazirla çağrılmış) etiketi tek bir ^XA…^XZ bloğu olarak üretir.
        Private Function ZplEtiket(Dpi As Integer, Modu As ZplModu, Adet As Integer) As String
            If Dpi <= 0 Then Throw New ArgumentOutOfRangeException(NameOf(Dpi))

            Dim Boyut As SizeF = EtiketBoyutu()
            Dim Sb As New System.Text.StringBuilder
            Sb.Append("^XA").Append(vbLf)
            Sb.Append("^CI28").Append(vbLf)                                      ' alan verisi UTF-8
            Sb.Append("^PW").Append(Nokta(Boyut.Width, Dpi)).Append(vbLf)
            Sb.Append("^LL").Append(Nokta(Boyut.Height, Dpi)).Append(vbLf)
            Sb.Append("^LH0,0").Append(vbLf)

            If Modu = ZplModu.Resim Then
                Using Bmp As Bitmap = BitmapCiz(Dpi)
                    GrafikAlani(Sb, Bmp, 0, 0)
                End Using
            Else
                For Each Itm As LabelItem In List.Values.Cast(Of LabelItem)().OrderBy(Function(x) x.Sıra)
                    If Itm.Gizli OrElse Not Itm.Gorunur Then Continue For
                    If Not ZplYerel(Sb, Itm, Dpi) Then ZplOgeResmi(Sb, Itm, Dpi)
                Next
            End If

            If Adet > 1 Then Sb.Append("^PQ").Append(Adet).Append(vbLf)
            Sb.Append("^XZ").Append(vbLf)
            Return Sb.ToString
        End Function

        ' 1/100 inç → yazıcı noktası
        Private Shared Function Nokta(Birim As Single, Dpi As Integer) As Integer
            Return CInt(Math.Round(Birim * Dpi / 100.0))
        End Function

        Private Shared Function SiyahMi(C As Color) As Boolean
            Return C.A > 127 AndAlso (CInt(C.R) * 299 + CInt(C.G) * 587 + CInt(C.B) * 114) \ 1000 < 128
        End Function

        ' Zemin yok sayılabilir mi (saydam ya da beyaz)?
        Private Shared Function ZeminBos(C As Color) As Boolean
            Return C.A = 0 OrElse Not SiyahMi(C) AndAlso (CInt(C.R) + CInt(C.G) + CInt(C.B)) >= 750
        End Function

        ' ^FD verisi: ^FH_ ile, komut karakterleri ve ASCII dışı her bayt _XX (UTF-8) olarak yazılır.
        Private Shared Function ZplMetin(Metin As String) As String
            Dim Sb As New System.Text.StringBuilder
            For Each Satir As String In Metin.Replace(vbCrLf, vbLf).Replace(vbCr, vbLf).Split({vbLf}, StringSplitOptions.None)
                If Sb.Length > 0 Then Sb.Append("\&")                           ' ^FB satır sonu
                For Each B As Byte In System.Text.Encoding.UTF8.GetBytes(Satir)
                    If B < 32 OrElse B > 126 OrElse B = AscW("^"c) OrElse B = AscW("~"c) OrElse B = AscW("_"c) OrElse B = AscW("\"c) Then
                        Sb.Append("_"c).Append(B.ToString("X2"))
                    Else
                        Sb.Append(ChrW(B))
                    End If
                Next
            Next
            Return Sb.ToString
        End Function

        ' Öğeyi yazıcının kendi komutuyla yazar. Yerel karşılığı yoksa False döner (çağıran resim olarak gönderir).
        Private Function ZplYerel(Sb As System.Text.StringBuilder, Itm As LabelItem, Dpi As Integer) As Boolean
            Dim Aci As Integer = Itm.RotationDeg
            If Aci Mod 90 <> 0 Then Return False

            ' Döndürülmüş öğenin sayfadaki sınır kutusu (merkez etrafında döner).
            Dim R As RectangleF = Itm.RectF
            If Aci = 90 OrElse Aci = 270 Then
                R = New RectangleF(R.X + R.Width / 2 - R.Height / 2, R.Y + R.Height / 2 - R.Width / 2, R.Height, R.Width)
            End If
            Dim X As Integer = Nokta(R.X, Dpi)
            Dim Y As Integer = Nokta(R.Y, Dpi)
            Dim W As Integer = Nokta(R.Width, Dpi)
            Dim H As Integer = Nokta(R.Height, Dpi)
            Dim Kalinlik As Integer = Math.Max(1, Nokta(Itm.LineWidth, Dpi))

            Select Case Itm.Type
                Case LabelItem.ItemType.Text, LabelItem.ItemType.Label
                    If String.IsNullOrEmpty(Itm.Text) Then Return True
                    If Itm.Underline OrElse Itm.AutoShrink OrElse Not SiyahMi(Itm.ForeColor) OrElse Not ZeminBos(Itm.BackColor) Then Return False

                    Dim Punto As Integer = Math.Max(10, CInt(Math.Round(Itm.MyFont.SizeInPoints / 72.0 * Dpi)))
                    ' Metin, öğenin kendi (döndürülmemiş) genişliği boyunca akar.
                    Dim BlokW As Integer = Nokta(Itm.RectF.Width, Dpi)
                    Dim BlokH As Integer = Nokta(Itm.RectF.Height, Dpi)
                    Dim Satir As Integer = If(Itm.WordWrap, Math.Max(1, BlokH \ Punto), 1)
                    ' Döndürülmüş çok satırlı metinde başlangıç noktası satır sayısına bağlıdır; hesaplanamaz.
                    If Aci <> 0 AndAlso Satir > 1 Then Return False

                    Dim Hiza As Char = "L"c
                    Select Case Itm.TextAlign
                        Case ContentAlignment.TopCenter, ContentAlignment.MiddleCenter, ContentAlignment.BottomCenter : Hiza = "C"c
                        Case ContentAlignment.TopRight, ContentAlignment.MiddleRight, ContentAlignment.BottomRight : Hiza = "R"c
                    End Select

                    ' Dikey hiza yalnızca tek satırlık alanda bilinebilir (satır kırılımını yazıcı yapar).
                    Dim Bosluk As Integer = 0
                    If Satir = 1 Then
                        Select Case Itm.TextAlign
                            Case ContentAlignment.MiddleLeft, ContentAlignment.MiddleCenter, ContentAlignment.MiddleRight : Bosluk = Math.Max(0, (BlokH - Punto) \ 2)
                            Case ContentAlignment.BottomLeft, ContentAlignment.BottomCenter, ContentAlignment.BottomRight : Bosluk = Math.Max(0, BlokH - Punto)
                        End Select
                    End If

                    Dim Yon As Char = "N"c
                    Select Case Aci
                        Case 0 : Y += Bosluk
                        Case 90 : Yon = "R"c : X += Math.Max(0, W - Punto - Bosluk)
                        Case 180 : Yon = "I"c : Y += Math.Max(0, H - Punto - Bosluk)
                        Case 270 : Yon = "B"c : X += Bosluk
                    End Select

                    Sb.Append("^FO").Append(Math.Max(0, X)).Append(","c).Append(Math.Max(0, Y))
                    Sb.Append("^A0").Append(Yon).Append(","c).Append(Punto).Append(","c).Append(Punto)
                    ' ^FB, sığmayan metni son satırın üstüne yazar (üst üste basar). Sola dayalı tek satırda ^FB
                    ' kullanılmaz: uzun metin taşar (yazıcı etiket kenarında keser) ama bozulmaz.
                    If Not (Satir = 1 AndAlso Hiza = "L"c AndAlso Not Itm.Text.Contains(vbLf) AndAlso Not Itm.Text.Contains(vbCr)) Then
                        Sb.Append("^FB").Append(BlokW).Append(","c).Append(Satir).Append(",0,").Append(Hiza).Append(",0")
                    End If
                    Sb.Append("^FH_^FD").Append(ZplMetin(Itm.Text)).Append("^FS").Append(vbLf)
                    Return True

                Case LabelItem.ItemType.Box
                    Dim Dolu As Boolean = Itm.DolguVar
                    If Dolu AndAlso Not SiyahMi(Itm.FillColor) Then Return False
                    If Not SiyahMi(Itm.LineColor) AndAlso Not Dolu Then Return False

                    ' GDI kalemi kenarı ortalar; ^GB kalınlığı içe doğru verir.
                    X -= Kalinlik \ 2
                    Y -= Kalinlik \ 2
                    W += Kalinlik
                    H += Kalinlik
                    If Dolu Then Kalinlik = Math.Min(W, H)

                    Dim Yuvarlama As Integer = 0
                    If Itm.CornerRadius > 0 AndAlso Math.Min(W, H) > 0 Then
                        ' ^GB yuvarlama 0-8: yarıçap = (değer / 8) × (kısa kenar / 2)
                        Yuvarlama = CInt(Math.Max(0, Math.Min(8, Math.Round(8.0 * Nokta(Itm.CornerRadius * mm, Dpi) / (Math.Min(W, H) / 2.0)))))
                    End If

                    Sb.Append("^FO").Append(Math.Max(0, X)).Append(","c).Append(Math.Max(0, Y))
                    Sb.Append("^GB").Append(W).Append(","c).Append(H).Append(","c).Append(Kalinlik).Append(",B,").Append(Yuvarlama)
                    Sb.Append("^FS").Append(vbLf)
                    Return True

                Case LabelItem.ItemType.Ellipse
                    Dim Dolu As Boolean = Itm.DolguVar
                    If Dolu AndAlso Not SiyahMi(Itm.FillColor) Then Return False
                    If Not SiyahMi(Itm.LineColor) AndAlso Not Dolu Then Return False
                    If W <= 0 OrElse H <= 0 Then Return True

                    X -= Kalinlik \ 2
                    Y -= Kalinlik \ 2
                    W += Kalinlik
                    H += Kalinlik
                    If Dolu Then Kalinlik = Math.Min(W, H)

                    Sb.Append("^FO").Append(Math.Max(0, X)).Append(","c).Append(Math.Max(0, Y))
                    Sb.Append("^GE").Append(W).Append(","c).Append(H).Append(","c).Append(Kalinlik).Append(",B^FS").Append(vbLf)
                    Return True

                Case LabelItem.ItemType.Line
                    If Not SiyahMi(Itm.LineColor) Then Return False
                    If W <> 0 AndAlso H <> 0 Then Return False       ' eğik çizgi: resim olarak

                    ' Negatif uzunluk: çizgi ters yöne çizilmiş.
                    If W < 0 Then X += W : W = -W
                    If H < 0 Then Y += H : H = -H

                    If H = 0 Then
                        Sb.Append("^FO").Append(Math.Max(0, X)).Append(","c).Append(Math.Max(0, Y - Kalinlik \ 2))
                        Sb.Append("^GB").Append(Math.Max(1, W)).Append(","c).Append(Kalinlik).Append(","c).Append(Kalinlik)
                    Else
                        Sb.Append("^FO").Append(Math.Max(0, X - Kalinlik \ 2)).Append(","c).Append(Math.Max(0, Y))
                        Sb.Append("^GB").Append(Kalinlik).Append(","c).Append(Math.Max(1, H)).Append(","c).Append(Kalinlik)
                    End If
                    Sb.Append(",B,0^FS").Append(vbLf)
                    Return True
            End Select

            Return False
        End Function

        ' Tek öğeyi kendi sınır kutusu kadar bir resme çizip grafik alanı olarak ekler.
        ' Barkodlar buradan geçer: modüller GDI baskısındakiyle aynı tam sayı nokta genişliğinde çıkar.
        Private Sub ZplOgeResmi(Sb As System.Text.StringBuilder, Itm As LabelItem, Dpi As Integer)
            Dim Sinir As RectangleF = Itm.EffectiveRect
            Dim Pay As Single = Math.Max(1.0F, Itm.LineWidth)            ' kalem kenardan taşar
            Sinir.Inflate(Pay, Pay)

            Dim Ox As Integer = Math.Max(0, CInt(Math.Floor(Sinir.X * Dpi / 100.0)))
            Dim Oy As Integer = Math.Max(0, CInt(Math.Floor(Sinir.Y * Dpi / 100.0)))
            Dim W As Integer = CInt(Math.Ceiling(Sinir.Right * Dpi / 100.0)) - Ox
            Dim H As Integer = CInt(Math.Ceiling(Sinir.Bottom * Dpi / 100.0)) - Oy
            If W <= 0 OrElse H <= 0 Then Exit Sub

            Using Bmp As New Bitmap(W, H)
                Bmp.SetResolution(Dpi, Dpi)
                Using g As Graphics = Graphics.FromImage(Bmp)
                    g.Clear(Color.White)
                    g.PageUnit = GraphicsUnit.Inch
                    g.PageScale = 0.01F
                    ' Resmin sol üstü etiketin tam bir noktasına denk gelir: barkod modülleri nokta ızgarasında kalır.
                    Itm.Yazdır(g, -Ox * 100.0F / Dpi, -Oy * 100.0F / Dpi)
                End Using
                GrafikAlani(Sb, Bmp, Ox, Oy)
            End Using
        End Sub

        ''' <summary>Resmi 1 bit (1 = siyah nokta) satırlara çevirir. Parlaklığı %50'nin altındaki piksel siyahtır.</summary>
        Private Shared Function TekRenk(Bmp As Bitmap, ByRef SatirBayt As Integer) As Byte()
            Dim W As Integer = Bmp.Width
            Dim H As Integer = Bmp.Height
            SatirBayt = (W + 7) \ 8
            Dim Bitler(SatirBayt * H - 1) As Byte

            Dim Veri As Imaging.BitmapData = Bmp.LockBits(New Rectangle(0, 0, W, H), Imaging.ImageLockMode.ReadOnly, Imaging.PixelFormat.Format32bppArgb)
            Try
                Dim Satir(Veri.Stride - 1) As Byte
                For y As Integer = 0 To H - 1
                    Marshal.Copy(IntPtr.Add(Veri.Scan0, y * Veri.Stride), Satir, 0, Veri.Stride)
                    For x As Integer = 0 To W - 1
                        Dim i As Integer = x * 4                                  ' B, G, R, A
                        If Satir(i + 3) > 127 AndAlso (CInt(Satir(i + 2)) * 299 + CInt(Satir(i + 1)) * 587 + CInt(Satir(i)) * 114) \ 1000 < 128 Then
                            Bitler(y * SatirBayt + x \ 8) = Bitler(y * SatirBayt + x \ 8) Or CByte(&H80 >> (x Mod 8))
                        End If
                    Next
                Next
            Finally
                Bmp.UnlockBits(Veri)
            End Try

            Return Bitler
        End Function

        ' Resmi ^GFA (ASCII onaltılık) alanları olarak ekler. Alan başına bayt sayısı ZPL'in belgelenen
        ' sınırını (99999) aşmasın diye resim yatay şeritlere bölünür; tamamen boş şeritler gönderilmez.
        Private Shared Sub GrafikAlani(Sb As System.Text.StringBuilder, Bmp As Bitmap, X As Integer, Y As Integer)
            Dim SatirBayt As Integer
            Dim Bitler As Byte() = TekRenk(Bmp, SatirBayt)
            If SatirBayt = 0 Then Exit Sub

            Dim SeritSatir As Integer = Math.Max(1, 99999 \ SatirBayt)
            Dim Satir As Integer = 0

            While Satir < Bmp.Height
                Dim Adet As Integer = Math.Min(SeritSatir, Bmp.Height - Satir)
                Dim Hex As New System.Text.StringBuilder(Adet * SatirBayt)
                Dim Dolu As Boolean = False

                For s As Integer = Satir To Satir + Adet - 1
                    ' Satır sonundaki boş baytlar yazılmaz: virgül satırın kalanını 00 ile doldurur.
                    Dim Son As Integer = SatirBayt - 1
                    While Son >= 0 AndAlso Bitler(s * SatirBayt + Son) = 0
                        Son -= 1
                    End While
                    For b As Integer = 0 To Son
                        Hex.Append(Bitler(s * SatirBayt + b).ToString("X2"))
                    Next
                    If Son < SatirBayt - 1 Then Hex.Append(","c)
                    If Son >= 0 Then Dolu = True
                Next

                If Dolu Then
                    Dim Toplam As Integer = Adet * SatirBayt
                    Sb.Append("^FO").Append(X).Append(","c).Append(Y + Satir)
                    Sb.Append("^GFA,").Append(Toplam).Append(","c).Append(Toplam).Append(","c).Append(SatirBayt).Append(","c)
                    Sb.Append(Hex).Append("^FS").Append(vbLf)
                End If
                Satir += Adet
            End While
        End Sub

#End Region

#Region "EPL"

        ''' <summary>Etiketi EPL2 komutlarına çevirir (etiketin tamamı tek resim, GW komutu). Çıktı ikili veridir;
        ''' RawYazdir ya da AgaGonder ile gönderilir. SiyahBit: yazıcının siyah nokta için beklediği bit değeri
        ''' (EPL2'de 0); çıktı ters basılırsa True verin.</summary>
        Public Function ToEpl(Optional Dpi As Integer = 203, Optional Adet As Integer = 1, Optional SiyahBit As Boolean = False) As Byte()
            EtiketHazirla(mOnizlemeSatiri, mOnizlemeNo, mOnizlemeToplam, 1)

            Using Bmp As Bitmap = BitmapCiz(Dpi)
                Dim SatirBayt As Integer
                Dim Bitler As Byte() = TekRenk(Bmp, SatirBayt)

                If Not SiyahBit Then
                    ' Satır sonundaki dolgu bitleri de beyaz (1) olur.
                    For i As Integer = 0 To Bitler.Length - 1
                        Bitler(i) = Not Bitler(i)
                    Next
                End If

                Using MS As New IO.MemoryStream
                    Dim Bas As Byte() = System.Text.Encoding.ASCII.GetBytes(vbCrLf & "N" & vbCrLf & "GW0,0," & SatirBayt & "," & Bmp.Height & ",")
                    Dim Son As Byte() = System.Text.Encoding.ASCII.GetBytes(vbCrLf & "P" & Math.Max(1, Adet) & vbCrLf)
                    MS.Write(Bas, 0, Bas.Length)
                    MS.Write(Bitler, 0, Bitler.Length)
                    MS.Write(Son, 0, Son.Length)
                    Return MS.ToArray
                End Using
            End Using
        End Function

#End Region

#Region "Gönderim"

        ''' <summary>Etiketi ZPL olarak, Windows'ta kurulu yazıcıya sürücüyü atlayarak (ham veri) gönderir.
        ''' TumVeri=True: MyDataTable'daki tüm satırlar.</summary>
        Public Function PrintZpl(YaziciAdi As String, Optional Dpi As Integer = 203, Optional Modu As ZplModu = ZplModu.Resim,
                                 Optional TumVeri As Boolean = False) As Boolean
            Try
                Dim Zpl As String = If(TumVeri, ToZplAll(Dpi, Modu), ToZpl(Dpi, Modu))
                RawYazdir(YaziciAdi, System.Text.Encoding.UTF8.GetBytes(Zpl), If(String.IsNullOrEmpty(Açıklama), "Etiket", Açıklama))
                Return True
            Catch ex As Exception
                HandleError("ZPL yazdırılamadı: " & ex.Message, ex)
                Return False
            End Try
        End Function

        ''' <summary>Etiketi ZPL olarak ağ yazıcısına (varsayılan port 9100) gönderir.</summary>
        Public Function SendZpl(Host As String, Optional Port As Integer = 9100, Optional Dpi As Integer = 203,
                                Optional Modu As ZplModu = ZplModu.Resim, Optional TumVeri As Boolean = False) As Boolean
            Try
                Dim Zpl As String = If(TumVeri, ToZplAll(Dpi, Modu), ToZpl(Dpi, Modu))
                AgaGonder(Host, Port, System.Text.Encoding.UTF8.GetBytes(Zpl))
                Return True
            Catch ex As Exception
                HandleError("ZPL gönderilemedi: " & ex.Message, ex)
                Return False
            End Try
        End Function

        ''' <summary>Veriyi TCP ile gönderir (ağ etiket yazıcıları: port 9100). Hata durumunda istisna fırlatır.</summary>
        Public Shared Sub AgaGonder(Host As String, Port As Integer, Veri As Byte(), Optional ZamanAsimiMs As Integer = 5000)
            Using Istemci As New Net.Sockets.TcpClient
                Dim Baglanti As IAsyncResult = Istemci.BeginConnect(Host, Port, Nothing, Nothing)
                If Not Baglanti.AsyncWaitHandle.WaitOne(ZamanAsimiMs) Then
                    Throw New TimeoutException(Host & ":" & Port & " adresine bağlanılamadı.")
                End If
                Istemci.EndConnect(Baglanti)
                Istemci.SendTimeout = ZamanAsimiMs

                Using Akis As Net.Sockets.NetworkStream = Istemci.GetStream()
                    Akis.Write(Veri, 0, Veri.Length)
                    Akis.Flush()
                End Using
            End Using
        End Sub

        <StructLayout(LayoutKind.Sequential, CharSet:=CharSet.Unicode)>
        Private Class DOCINFOW
            <MarshalAs(UnmanagedType.LPWStr)> Public pDocName As String
            <MarshalAs(UnmanagedType.LPWStr)> Public pOutputFile As String
            <MarshalAs(UnmanagedType.LPWStr)> Public pDataType As String
        End Class

        <DllImport("winspool.drv", EntryPoint:="OpenPrinterW", SetLastError:=True, CharSet:=CharSet.Unicode, ExactSpelling:=True)>
        Private Shared Function OpenPrinter(szPrinter As String, ByRef hPrinter As IntPtr, pDefault As IntPtr) As Boolean
        End Function

        <DllImport("winspool.drv", SetLastError:=True, ExactSpelling:=True)>
        Private Shared Function ClosePrinter(hPrinter As IntPtr) As Boolean
        End Function

        <DllImport("winspool.drv", EntryPoint:="StartDocPrinterW", SetLastError:=True, CharSet:=CharSet.Unicode, ExactSpelling:=True)>
        Private Shared Function StartDocPrinter(hPrinter As IntPtr, Level As Integer, <[In], MarshalAs(UnmanagedType.LPStruct)> pDocInfo As DOCINFOW) As Integer
        End Function

        <DllImport("winspool.drv", SetLastError:=True, ExactSpelling:=True)>
        Private Shared Function EndDocPrinter(hPrinter As IntPtr) As Boolean
        End Function

        <DllImport("winspool.drv", SetLastError:=True, ExactSpelling:=True)>
        Private Shared Function StartPagePrinter(hPrinter As IntPtr) As Boolean
        End Function

        <DllImport("winspool.drv", SetLastError:=True, ExactSpelling:=True)>
        Private Shared Function EndPagePrinter(hPrinter As IntPtr) As Boolean
        End Function

        <DllImport("winspool.drv", SetLastError:=True, ExactSpelling:=True)>
        Private Shared Function WritePrinter(hPrinter As IntPtr, pBytes As Byte(), dwCount As Integer, ByRef dwWritten As Integer) As Boolean
        End Function

        ''' <summary>Veriyi Windows yazıcı kuyruğuna sürücüden geçirmeden (RAW) gönderir: ZPL/EPL gibi yazıcı dili
        ''' komutları için. Hata durumunda istisna fırlatır.</summary>
        Public Shared Sub RawYazdir(YaziciAdi As String, Veri As Byte(), Optional BelgeAdi As String = "Etiket")
            If Veri Is Nothing OrElse Veri.Length = 0 Then Exit Sub

            Dim hYazici As IntPtr
            If Not OpenPrinter(YaziciAdi, hYazici, IntPtr.Zero) Then
                Throw New ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "Yazıcı açılamadı: " & YaziciAdi)
            End If

            Try
                Dim Bilgi As New DOCINFOW With {.pDocName = BelgeAdi, .pDataType = "RAW"}
                If StartDocPrinter(hYazici, 1, Bilgi) = 0 Then Throw New ComponentModel.Win32Exception(Marshal.GetLastWin32Error())
                Try
                    If Not StartPagePrinter(hYazici) Then Throw New ComponentModel.Win32Exception(Marshal.GetLastWin32Error())
                    Try
                        Dim Yazilan As Integer = 0
                        If Not WritePrinter(hYazici, Veri, Veri.Length, Yazilan) Then Throw New ComponentModel.Win32Exception(Marshal.GetLastWin32Error())
                        If Yazilan <> Veri.Length Then Throw New IO.IOException("Yazıcıya verinin tamamı yazılamadı.")
                    Finally
                        EndPagePrinter(hYazici)
                    End Try
                Finally
                    EndDocPrinter(hYazici)
                End Try
            Finally
                ClosePrinter(hYazici)
            End Try
        End Sub

#End Region

    End Class
End Class
