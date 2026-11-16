Imports System.Xml
Imports System.Drawing.Printing
Imports System.Data
Imports System.ComponentModel
Imports System.IO
Imports System.Drawing
Imports System.Windows.Forms

' Label: yazdırma, veri bağlama, çoklu etiket düzeni ve dışa aktarım.
Partial Public Class LabelProject
    Partial Public Class Label

        Public Interface IPrintDocument
            Sub Print()
            Function GetDefaultPageSettings() As PageSettings
        End Interface

        Public Class PrintDocumentWrapper
            Implements IPrintDocument

            Private ReadOnly _printDocument As PrintDocument

            Public Sub New(printDocument As PrintDocument)
                _printDocument = printDocument
            End Sub

            Public Sub Print() Implements IPrintDocument.Print
                _printDocument.Print()
            End Sub

            Public Function GetDefaultPageSettings() As PageSettings Implements IPrintDocument.GetDefaultPageSettings
                Return _printDocument.DefaultPageSettings
            End Function
        End Class

        Public Sub SetPrintDocument(printDocument As IPrintDocument)
            _printDocument = printDocument
        End Sub

#Region "Baskı olayları"

        ''' <summary>EtiketBasiliyor olayının verisi.</summary>
        Public Class EtiketBaskiEventArgs
            Inherits EventArgs

            ''' <summary>Basılmak üzere olan etiketin sırası (1 tabanlı, AdetAlani çoğaltması dahil).</summary>
            Public ReadOnly Property EtiketNo As Integer
            ''' <summary>İşteki toplam etiket sayısı.</summary>
            Public ReadOnly Property Toplam As Integer
            ''' <summary>Etiketin basıldığı sayfa (1 tabanlı).</summary>
            Public ReadOnly Property Sayfa As Integer
            ''' <summary>Etiketin veri satırı (tek etiket baskısında Nothing).</summary>
            Public ReadOnly Property Satir As DataRow
            ''' <summary>True yapılırsa iş bu etiket basılmadan kesilir.</summary>
            Public Property Cancel As Boolean = False

            Public Sub New(EtiketNo As Integer, Toplam As Integer, Sayfa As Integer, Satir As DataRow)
                Me.EtiketNo = EtiketNo
                Me.Toplam = Toplam
                Me.Sayfa = Sayfa
                Me.Satir = Satir
            End Sub
        End Class

        ''' <summary>BaskiTamamlandi olayının verisi.</summary>
        Public Class BaskiTamamlandiEventArgs
            Inherits EventArgs

            ''' <summary>İşte çizilen etiket sayısı.</summary>
            Public ReadOnly Property BasilanEtiket As Integer
            ''' <summary>İş iptal edildi mi (EtiketBasiliyor'da Cancel ya da yazıcı iptali).</summary>
            Public ReadOnly Property Iptal As Boolean

            Public Sub New(BasilanEtiket As Integer, Iptal As Boolean)
                Me.BasilanEtiket = BasilanEtiket
                Me.Iptal = Iptal
            End Sub
        End Class

        ''' <summary>Her etiket çizilmeden hemen önce tetiklenir: ilerleme göstermek ve işi kesmek için.
        ''' Önizleme de sayfaları aynı yoldan ürettiğinden orada da tetiklenir. İptal, işi o noktada keser;
        ''' yazıcıya daha önce gönderilmiş sayfalar geri alınmaz.</summary>
        Public Event EtiketBasiliyor As EventHandler(Of EtiketBaskiEventArgs)

        ''' <summary>Baskı işi (ya da önizleme üretimi) bittiğinde tetiklenir.</summary>
        Public Event BaskiTamamlandi As EventHandler(Of BaskiTamamlandiEventArgs)

        ''' <summary>Son işte çizilen etiket sayısı (ör. iş bitince SayacBaslangic'ı ilerletmek için).</summary>
        Public ReadOnly Property SonBaskiAdedi As Integer
            Get
                Return mSonBaskiAdedi
            End Get
        End Property

        Private mSonBaskiAdedi As Integer = 0
        Private mBasilan As Integer = 0
        Private mIptalEdildi As Boolean = False

        ' Olayı tetikler; dinleyici iptal ettiyse True döner.
        Private Function BaskiBildir(EtiketNo As Integer, Toplam As Integer, Sayfa As Integer, Satir As DataRow) As Boolean
            Dim A As New EtiketBaskiEventArgs(EtiketNo, Toplam, Sayfa, Satir)
            RaiseEvent EtiketBasiliyor(Me, A)
            If A.Cancel Then mIptalEdildi = True
            Return A.Cancel
        End Function

        Private Sub mPrintDoc_BeginPrint(sender As Object, e As PrintEventArgs) Handles mPrintDoc.BeginPrint
            ' Her iş (önizlemenin yeniden üretimi dahil) baştan başlar.
            PrintPageNum = 0
            PrintLabelNum = 0
            mPrintRows = Nothing
            mBasilan = 0
            mIptalEdildi = False
        End Sub

        Private Sub mPrintDoc_EndPrint(sender As Object, e As PrintEventArgs) Handles mPrintDoc.EndPrint
            mSonBaskiAdedi = mBasilan
            RaiseEvent BaskiTamamlandi(Me, New BaskiTamamlandiEventArgs(mBasilan, mIptalEdildi OrElse e.Cancel))
        End Sub

#End Region

        Public Sub PrintAll()
            PrintAll(True)
        End Sub

        ''' <summary>ShowDialog=False: yazıcı seçim diyaloğu açılmadan, mevcut yazıcı ayarlarıyla basar
        ''' (servis / toplu iş kullanımı için).</summary>
        Public Sub PrintAll(ShowDialog As Boolean)
            If Not ShowDialog OrElse PrintDlg.ShowDialog = DialogResult.OK Then
                PrintAllPage = True
                PrintPageNum = 0
                PrintLabelNum = 0

                Try
                    _printDocument.Print()
                Finally
                    PrintAllPage = False
                    PrintPageNum = 0
                    PrintLabelNum = 0
                End Try
            End If
        End Sub

        Public Sub PrintPreview()
            PrintPreviewDlg.ShowDialog()
        End Sub

        ''' <summary>TumVeri=True: önizleme, MyDataTable'daki tüm satırları (çoklu etiket düzeni, boşluklar,
        ''' başlangıç pozisyonu ve satır başına adet dahil) PrintAll gibi sayfalar. False: tek etiket.
        ''' EtiketBasiliyor olayı önizleme sayfaları üretilirken de tetiklenir.</summary>
        Public Sub PrintPreview(TumVeri As Boolean)
            If Not TumVeri Then
                PrintPreview()
                Exit Sub
            End If

            PrintAllPage = True
            Try
                PrintPreviewDlg.ShowDialog()
            Finally
                PrintAllPage = False
            End Try
        End Sub

        ''' <summary>Yazıcı seçim diyaloğuyla tek etiketi (kopya sayısı kadar) doğrudan yazdırır.</summary>
        Public Sub Print()
            Print(True)
        End Sub

        ''' <summary>ShowDialog=False: diyalog açılmadan, mevcut yazıcı ayarlarıyla basar.</summary>
        Public Sub Print(ShowDialog As Boolean)
            If Not ShowDialog OrElse PrintDlg.ShowDialog() = DialogResult.OK Then
                ' Sürücü kopyayı kendisi basabiliyorsa tek iş gönder (aksi halde kopya² basılır);
                ' basamıyorsa kopya sayısı kadar iş gönder.
                Dim PS As PrinterSettings = PrintDlg.PrinterSettings
                Dim copy As Integer = PS.Copies
                If copy > 1 AndAlso PS.MaximumCopies < copy Then
                    PS.Copies = 1
                    For i As Integer = 1 To copy
                        _printDocument.Print()
                    Next
                    PS.Copies = CShort(copy)
                Else
                    _printDocument.Print()
                End If
            End If
        End Sub

        ''' <summary>FieldName alanına ilk'ten son'a kadar ardışık sayılar yazan sahte bir veri tablosu
        ''' üretip PrintAll() ile bastırır (numaratör etiketleri için).</summary>
        Public Sub SıralıYazdır(FieldName As String, ilk As Integer, son As Integer)
            Dim NumItm As LabelItem = Nothing
            Try
                For Each Itm As LabelItem In List.Values
                    If Itm.Name = FieldName Then
                        NumItm = Itm
                        Exit For
                    End If
                Next
                If IsNothing(NumItm) Then Exit Sub

                MyDataTable = New DataTable
                MyDataTable.Columns.Add("SıralıVeri")
                NumItm.DataField = "SıralıVeri"

                For i = ilk To son
                    MyDataTable.Rows.Add(i.ToString)
                Next

                If MyDataTable.Rows.Count > 0 Then PrintAll()
            Catch ex As Exception
                HandleError(ex.Message, ex)
            End Try
        End Sub

        Public Sub SetBarkodText()
            For Each BarkodItem As LabelItem In Me
                For i = 0 To Me.List.Count - 1
                    Dim Itmx As LabelItem = CType(List(i), LabelItem)
                    If Itmx.Type = LabelItem.ItemType.Text AndAlso BarkodItem.BarkodVeriAlanı = Itmx.Name Then
                        BarkodItem.Text = Itmx.Text
                        Exit For
                    End If
                Next
            Next
        End Sub

        ''' <summary>RefAlanListesi'ni ";" veya "," ile parçalar; çift tırnak içindeki ayraçlar sabit metnin parçası sayılır.</summary>
        Private Shared Function SplitRefAlanlar(Liste As String) As List(Of String)
            Dim Sonuc As New List(Of String)
            Dim Parca As New System.Text.StringBuilder
            Dim TirnakIci As Boolean = False

            For Each c As Char In Liste
                If c = ControlChars.Quote Then TirnakIci = Not TirnakIci
                If (c = ";"c OrElse c = ","c) AndAlso Not TirnakIci Then
                    Sonuc.Add(Parca.ToString)
                    Parca.Clear()
                Else
                    Parca.Append(c)
                End If
            Next
            Sonuc.Add(Parca.ToString)

            ' Sabit metin (tırnaklı) aynen kalır; alan adlarının kenar boşlukları atılır.
            Return Sonuc.Select(Function(p) p.Trim).Where(Function(p) p.Length > 0).ToList()
        End Function

        Public Sub SetBirlesikAlanlar()
            For Each Itm As LabelItem In Me
                If Itm.Type = LabelItem.ItemType.Text AndAlso Not String.IsNullOrEmpty(Itm.RefAlanListesi) Then
                    Itm.Text = ""

                    For Each Rf As String In SplitRefAlanlar(Itm.RefAlanListesi)

                        ' çift tırnak kontrolü
                        If Rf.Length >= 2 AndAlso Rf.StartsWith(ControlChars.Quote) AndAlso Rf.EndsWith(ControlChars.Quote) Then
                            Itm.Text &= Rf.Replace(ControlChars.Quote, vbNullString)
                        Else
                            For i = 0 To Me.List.Count - 1
                                Dim Itmx As LabelItem = CType(List(i), LabelItem)
                                If Itmx.Name = Rf Then
                                    Itm.Text &= Itmx.Text
                                    Exit For
                                End If
                            Next
                        End If

                    Next
                End If
            Next
        End Sub

        ' Yazdırma işlemi sırasında kenar boşluklarını çizen metot.
        Private Sub DrawMarginsx(e As Printing.PrintPageEventArgs)
            If DrawMargins Then
                Using MarginPen As New Pen(Color.Blue) With {.DashStyle = Drawing2D.DashStyle.Dash}
                    e.Graphics.DrawRectangle(MarginPen, e.MarginBounds)
                End Using
            End If
        End Sub

        ''' <summary>Çoklu etiket hücre geometrisi. Baskı, baskı ayraçları ve tasarım ekranı ayraçları aynı hesabı kullanır.</summary>
        Private Structure HucreDuzeni
            ''' <summary>Hücre (tek etiket) genişliği / yüksekliği.</summary>
            Public W As Double
            Public H As Double
            ''' <summary>Hücre + boşluk (bir sonraki hücreye adım).</summary>
            Public AdimX As Double
            Public AdimY As Double
        End Structure

        Private Function HucreHesapla(Alan As Rectangle) As HucreDuzeni
            Dim Sut As Integer = Math.Max(1, EtiketSutunSayısı)
            Dim Sat As Integer = Math.Max(1, EtiketSatırSayısı)
            Dim BX As Double = Math.Max(0.0F, EtiketYatayBosluk) * mm
            Dim BY As Double = Math.Max(0.0F, EtiketDikeyBosluk) * mm

            Dim D As HucreDuzeni
            D.W = (Alan.Width - (Sut - 1) * BX) / Sut
            D.H = (Alan.Height - (Sat - 1) * BY) / Sat
            D.AdimX = D.W + BX
            D.AdimY = D.H + BY
            Return D
        End Function

        ''' <summary>Hücreler arası ayraç çizgileri. Boşluk varsa boşluğun iki kenarına birer çizgi çizilir.</summary>
        Private Sub AyracCiz(g As Graphics, Alan As Rectangle)
            Dim D As HucreDuzeni = HucreHesapla(Alan)

            Using MyPen As New Pen(Color.Black) With {.DashStyle = Drawing2D.DashStyle.DashDot}

                For i As Integer = 1 To Math.Max(1, EtiketSatırSayısı) - 1
                    Dim Alt As Single = CSng(Alan.Top + D.AdimY * i)
                    Dim Ust As Single = CSng(Alan.Top + D.AdimY * i - (D.AdimY - D.H))
                    g.DrawLine(MyPen, CSng(Alan.Left), Alt, CSng(Alan.Right), Alt)
                    If Alt - Ust > 0.5F Then g.DrawLine(MyPen, CSng(Alan.Left), Ust, CSng(Alan.Right), Ust)
                Next

                For i As Integer = 1 To Math.Max(1, EtiketSutunSayısı) - 1
                    Dim Sag As Single = CSng(Alan.Left + D.AdimX * i)
                    Dim Sol As Single = CSng(Alan.Left + D.AdimX * i - (D.AdimX - D.W))
                    g.DrawLine(MyPen, Sag, CSng(Alan.Top), Sag, CSng(Alan.Bottom))
                    If Sag - Sol > 0.5F Then g.DrawLine(MyPen, Sol, CSng(Alan.Top), Sol, CSng(Alan.Bottom))
                Next

            End Using
        End Sub

        ' Çoklu etiket yazdırma işlemi için ızgara çizgilerini çizen metot.
        Private Sub DrawGrid(e As Printing.PrintPageEventArgs)
            If CokluEtiket Then AyracCiz(e.Graphics, e.MarginBounds)
        End Sub

        ' Toplu baskı işinde basılacak satırlar (AdetAlani'na göre çoğaltılmış). İşin ilk sayfasında kurulur.
        Private mPrintRows As List(Of DataRow)

        Private Function BaskiSatirlari() As List(Of DataRow)
            Dim Liste As New List(Of DataRow)
            Dim AdetVar As Boolean = Not String.IsNullOrEmpty(AdetAlani) AndAlso MyDataTable.Columns.Contains(AdetAlani)

            For Each R As DataRow In MyDataTable.Rows
                Dim Adet As Integer = 1
                If AdetVar AndAlso Not IsDBNull(R(AdetAlani)) Then
                    Dim Deger As Double
                    If Double.TryParse(CStr(R(AdetAlani)), Deger) Then Adet = CInt(Math.Max(0, Math.Floor(Deger)))
                End If
                For i As Integer = 1 To Adet
                    Liste.Add(R)
                Next
            Next

            Return Liste
        End Function

        ' Etiketleri yazdıran metot.
        Private Sub PrintLabels(e As Printing.PrintPageEventArgs)
            Dim Sat As Integer = Math.Max(1, EtiketSatırSayısı)
            Dim Sut As Integer = Math.Max(1, EtiketSutunSayısı)
            Dim D As HucreDuzeni = HucreHesapla(e.MarginBounds)

            Dim IlkSayfa As Boolean = (PrintLabelNum = 0)
            If IlkSayfa OrElse mPrintRows Is Nothing Then mPrintRows = BaskiSatirlari()
            Dim Toplam As Integer = mPrintRows.Count

            ' Yarım kullanılmış tabaka: yalnızca ilk sayfada baştaki hücreler boş bırakılır.
            Dim Atla As Integer = If(IlkSayfa, Math.Max(0, BaslangicPozisyonu - 1) Mod (Sat * Sut), 0)
            Dim Hucre As Integer = 0

            ' Satır ve sütun döngüsü ile etiketleri yazdır.
            For Strx As Integer = 1 To Sat
                For Stn As Integer = 1 To Sut
                    Hucre += 1
                    If Hucre <= Atla Then Continue For

                    PrintLabelNum += 1

                    Dim Satir As DataRow = If(PrintLabelNum <= Toplam, mPrintRows(PrintLabelNum - 1), Nothing)

                    If BaskiBildir(PrintLabelNum, Math.Max(1, Toplam), PrintPageNum, Satir) Then
                        e.Cancel = True
                        e.HasMorePages = False
                        Exit Sub
                    End If

                    ' Veri, ifadeler, birleşik alanlar, barkod metinleri, görünürlük.
                    EtiketHazirla(Satir, PrintLabelNum, Math.Max(1, Toplam), PrintPageNum)

                    ' Etiket öğelerini yazdır (z-order: Sıra).
                    For Each Itm As LabelItem In List.Values.Cast(Of LabelItem)().OrderBy(Function(x) x.Sıra)
                        Itm.Yazdır(e.Graphics, CSng((Stn - 1) * D.AdimX + e.MarginBounds.Left), CSng((Strx - 1) * D.AdimY + e.MarginBounds.Top))
                    Next
                    mBasilan += 1

                    ' Tüm etiketler yazdırıldıysa çık.
                    If PrintLabelNum >= Toplam Then
                        e.HasMorePages = False
                        Exit Sub
                    End If
                Next
            Next

            ' Daha fazla sayfa olup olmadığını kontrol et.
            e.HasMorePages = PrintLabelNum < Toplam
        End Sub

#Region "Dışa Aktarım (Resim / PDF)"

        ''' <summary>Tek etiketin (çoklu düzende bir hücrenin) boyutu, 1/100 inç.</summary>
        Private Function EtiketBoyutu() As SizeF
            With mPrintDoc.DefaultPageSettings
                Dim Pw As Integer = .PaperSize.Width
                Dim Ph As Integer = .PaperSize.Height
                If .Landscape Then
                    Dim T As Integer = Pw
                    Pw = Ph
                    Ph = T
                End If
                Dim Alan As New Rectangle(0, 0,
                                          Math.Max(1, Pw - .Margins.Left - .Margins.Right),
                                          Math.Max(1, Ph - .Margins.Top - .Margins.Bottom))
                Dim D As HucreDuzeni = HucreHesapla(Alan)
                Return New SizeF(CSng(D.W), CSng(D.H))
            End With
        End Function

        ''' <summary>Etiketi (mevcut metinleriyle, kenar boşlukları hariç) verilen çözünürlükte bitmap'e çizer.
        ''' OnizlemeSatiri ayarlıysa etiket o satırın verisiyle (koşullu görünürlük dahil) çizilir.
        ''' Dönen Bitmap'i çağıran Dispose eder.</summary>
        Public Function ToBitmap(Optional Dpi As Integer = 300) As Bitmap
            EtiketHazirla(mOnizlemeSatiri, mOnizlemeNo, mOnizlemeToplam, 1)
            Return BitmapCiz(Dpi)
        End Function

        ' Etiketi, öğelerin o anki (hazırlanmış) içeriğiyle çizer.
        Private Function BitmapCiz(Dpi As Integer) As Bitmap
            If Dpi <= 0 Then Throw New ArgumentOutOfRangeException(NameOf(Dpi))

            Dim Boyut As SizeF = EtiketBoyutu()
            Dim Bmp As New Bitmap(Math.Max(1, CInt(Math.Ceiling(Boyut.Width * Dpi / 100.0F))),
                                  Math.Max(1, CInt(Math.Ceiling(Boyut.Height * Dpi / 100.0F))))
            Bmp.SetResolution(Dpi, Dpi)

            Using g As Graphics = Graphics.FromImage(Bmp)
                g.Clear(Color.White)
                ' Öğe koordinatları 1/100 inç; yazı tipleri (punto) çözünürlüğe göre doğru ölçeklenir.
                g.PageUnit = GraphicsUnit.Inch
                g.PageScale = 0.01F

                For Each Itm As LabelItem In List.Values.Cast(Of LabelItem)().OrderBy(Function(x) x.Sıra)
                    Itm.Yazdır(g, 0, 0)
                Next
            End Using

            Return Bmp
        End Function

        ''' <summary>Etiketi resim dosyasına kaydeder. Biçim uzantıdan seçilir (.png, .jpg, .bmp, .tif, .gif).</summary>
        Public Function SaveImage(File As String, Optional Dpi As Integer = 300) As Boolean
            Try
                Dim Bicim As Imaging.ImageFormat
                Select Case IO.Path.GetExtension(File).ToLowerInvariant
                    Case ".jpg", ".jpeg" : Bicim = Imaging.ImageFormat.Jpeg
                    Case ".bmp" : Bicim = Imaging.ImageFormat.Bmp
                    Case ".tif", ".tiff" : Bicim = Imaging.ImageFormat.Tiff
                    Case ".gif" : Bicim = Imaging.ImageFormat.Gif
                    Case Else : Bicim = Imaging.ImageFormat.Png
                End Select

                Using Bmp As Bitmap = ToBitmap(Dpi)
                    Bmp.Save(File, Bicim)
                End Using
                Return True
            Catch ex As Exception
                HandleError("Resim kaydedilemedi: " & ex.Message, ex)
                Return False
            End Try
        End Function

        ''' <summary>Etiketi Windows'un "Microsoft Print to PDF" yazıcısıyla PDF dosyasına basar (ek kütüphane gerekmez).
        ''' TumVeri=True ise MyDataTable'daki tüm satırlar (PrintAll gibi) basılır. Yazıcı ayarları iş bitince geri yüklenir.</summary>
        Public Function ExportToPdf(File As String, Optional TumVeri As Boolean = False) As Boolean
            Const PdfYazici As String = "Microsoft Print to PDF"

            If Not PrinterSettings.InstalledPrinters.Cast(Of String)().Contains(PdfYazici) Then
                HandleError("PDF dışa aktarım için """ & PdfYazici & """ yazıcısı kurulu olmalı.")
                Return False
            End If

            Dim PS As PrinterSettings = mPrintDoc.PrinterSettings
            Dim EskiYazici As String = PS.PrinterName
            Dim EskiDosyayaYaz As Boolean = PS.PrintToFile
            Dim EskiDosya As String = PS.PrintFileName
            Dim EskiKontrol As PrintController = mPrintDoc.PrintController
            ' Yazıcı değişince sayfa ayarı o yazıcının varsayılanına dönebilir; kağıt/kenar ayarını koru.
            Dim Sayfa As PageSettings = CType(mPrintDoc.DefaultPageSettings.Clone(), PageSettings)

            Try
                PS.PrinterName = PdfYazici
                PS.PrintToFile = True
                PS.PrintFileName = File
                mPrintDoc.DefaultPageSettings.PaperSize = Sayfa.PaperSize
                mPrintDoc.DefaultPageSettings.Margins = Sayfa.Margins
                mPrintDoc.DefaultPageSettings.Landscape = Sayfa.Landscape
                mPrintDoc.PrintController = New StandardPrintController ' ilerleme penceresi açılmasın

                PrintAllPage = TumVeri
                PrintPageNum = 0
                PrintLabelNum = 0
                mPrintDoc.Print()
                Return True
            Catch ex As Exception
                HandleError("PDF oluşturulamadı: " & ex.Message, ex)
                Return False
            Finally
                PrintAllPage = False
                PrintLabelNum = 0
                mPrintDoc.PrintController = EskiKontrol
                PS.PrinterName = EskiYazici
                PS.PrintToFile = EskiDosyayaYaz
                If Not String.IsNullOrEmpty(EskiDosya) Then PS.PrintFileName = EskiDosya ' Nothing atanamaz
                mPrintDoc.DefaultPageSettings.PaperSize = Sayfa.PaperSize
                mPrintDoc.DefaultPageSettings.Margins = Sayfa.Margins
                mPrintDoc.DefaultPageSettings.Landscape = Sayfa.Landscape
            End Try
        End Function

#End Region

        ' Yazdırma işlemini yöneten ana metot.
        Private Sub mPrintDoc_PrintPage(sender As Object, e As Printing.PrintPageEventArgs) Handles mPrintDoc.PrintPage
            PrintPageNum += 1

            ' Kenar boşluklarını çiz.
            DrawMarginsx(e)

            ' Izgara çizgilerini çiz.
            DrawGrid(e)

            ' Tüm sayfaları yazdır veya yalnızca seçili öğeleri yazdır.
            If PrintAllPage Then
                PrintLabels(e)
            Else
                If Not DesignMode AndAlso BaskiBildir(1, 1, PrintPageNum, Nothing) Then
                    e.Cancel = True
                    e.HasMorePages = False
                    Exit Sub
                End If

                EtiketHazirla(mOnizlemeSatiri, mOnizlemeNo, mOnizlemeToplam, PrintPageNum, Tasarim:=DesignMode)

                For Each Itm As LabelItem In List.Values.Cast(Of LabelItem)().OrderBy(Function(x) x.Sıra)
                    Itm.Yazdır(e.Graphics, e.MarginBounds.Left, e.MarginBounds.Top)
                    If DesignMode AndAlso Itm.Selected Then
                        Itm.DrawSelectionHandles(e.Graphics, e.MarginBounds.Left, e.MarginBounds.Top)
                    End If
                Next
                mBasilan += 1
            End If
        End Sub

        Public Function PageSetup() As PageSettings
            Dim PS As PageSettings = mPrintDoc.DefaultPageSettings

            With mPageSetupDialog
                .PageSettings = PS

                If .ShowDialog() = DialogResult.OK Then
                    PS = .PageSettings
                    mPrintDoc.DefaultPageSettings = PS
                End If

            End With

            Return PS

        End Function

        Public Function SetupDialog() As Boolean

            Using SD As New SetupDialog
                SD.PrintDoc = mPrintDoc
                SD.ShowDialog()
            End Using

            Return True
        End Function

    End Class
End Class
