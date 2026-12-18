Imports System.Xml
Imports System.Drawing.Printing
Imports System.Data
Imports System.ComponentModel
Imports System.IO
Imports System.Drawing
Imports System.Windows.Forms

Partial Public Class LabelProject
    Private Shared ItemCount As Integer = 0

    ''' <summary>1 mm = 3.937 printer units (1/100 inch). Tüm mm-printer unit dönüşümlerinde kullanılır.</summary>
    Friend Const mm As Single = 3.937
    Friend Const DefaultFontSize As Integer = 10
    Friend Const DefaultMargin As Integer = 39
    Friend Const DefaultLineWidth As Single = 1

    Partial Public Class Label
        Implements IEnumerable, IEnumerator, IDisposable

        ' Yalnızca kendi oluşturduğumuz nesneler Dispose edilir; dışarıdan verilen PrintDoc/PBox çağırana aittir.
        Private mOwnsPrintDoc As Boolean = True
        Private mOwnsPBox As Boolean = True

        Public Sub Dispose() Implements IDisposable.Dispose
            PrintDlg?.Dispose()
            PrintPreviewDlg?.Dispose()
            mPageSetupDialog?.Dispose()
            If mOwnsPrintDoc Then mPrintDoc?.Dispose()
            If mOwnsPBox Then mPBox?.Dispose()
            For Each Itm As LabelItem In List.Values
                Itm.GeciciResimleriBirak()
            Next
        End Sub

        ' Label sınıfı, etiket yazdırma işlemleri için temel işlevselliği sağlar.
        ' Bu sınıf, etiket öğelerini yönetir ve yazdırma işlemlerini gerçekleştirir.

        ' Etiket öğelerini tutan bir sözlük.
        Private List As New System.Collections.Specialized.OrderedDictionary

        ' Yazdırma işlemi sırasında kullanılan pozisyon.
        Private Position As Integer = -1


        ' Yazdırma belgesi ve sayfa ayarları için kullanılan nesneler.
        Private WithEvents mPrintDoc As New Printing.PrintDocument
        Private WithEvents mPageSetupDialog As New PageSetupDialog With {.Document = mPrintDoc, .EnableMetric = True}

        Private _printDocument As IPrintDocument = New PrintDocumentWrapper(mPrintDoc)

        ' Çoklu etiket yazdırma işlemi için kullanılan bayraklar ve sayaçlar.
        Private PrintAllPage As Boolean = False
        Private PrintPageNum As Integer = 0
        Private PrintLabelNum As Integer = 0


        ' Seçili etiket öğesi.
        Private mSelectedItm As LabelItem

        ' Log dosyasının konumu. Varsayılan olarak uygulama ile aynı klasörde.
        Private _logFilePath As String = IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ErrorLog.txt")

        ' ---- İnteraktif tasarım desteği (Faz A) — additive, mevcut public API'yi değiştirmez ----
        Private WithEvents mPBox As New PictureBox
        Private mZoomFactor As Single = 1

        Private mIsClick As Boolean = False
        Private mMove As Boolean = False
        Private nodeSelected As LabelItem.PosSizableRect = LabelItem.PosSizableRect.None

        Private MarginRect As New Rectangle
        Private mSelItems() As LabelItem
        Private mMousePositionObject As Object

        ' Mouse ile yeni öğe yerleştirme (sürükleyerek oluşturma)
        Private mPlacementType As LabelItem.ItemType?
        Private mPlacementVertical As Boolean = False
        Private mPlacementDragging As Boolean = False
        Private mPlacementStart As PointF
        Private mPlacementRect As RectangleF

        ' Marquee (dikdörtgen sürükleyerek) çoklu seçim
        Private mMarqueeActive As Boolean = False
        Private mMarqueeStart As PointF
        Private mMarqueeRect As RectangleF

        ' Sürükleme başlangıcında alınan konum anlık görüntüsü. Taşıma/boyutlandırma her adımda bu
        ' başlangıç değerlerinden hesaplanır (adım adım yuvarlama birikmez); Undo da bunu kullanır.
        Private mDragItems As LabelItem() = Nothing
        Private mDragBeforeRects As RectangleF() = Nothing
        Private mDragStart As PointF

        ' Undo/Redo komut yığınları
        Private UndoStack As New Stack(Of IUndoableCommand)
        Private RedoStack As New Stack(Of IUndoableCommand)

        ' Izgara / Yasla (yalnızca tasarım ekranı — DrawGrid(e) print-time çoklu-etiket ızgarasından ayrı)
        Private mShowDesignGrid As Boolean = False
        Private mSnapToGrid As Boolean = False
        Private mGridSizeMM As Single = 2

        ' Grup sayaçları
        Private mNextGroupId As Integer = 1

        ' Kullanıcıya JSON veya XML formatında okuma/yazma seçeneği sunmak için bir özellik.
        Public Enum FileFormat
            XML
            JSON
        End Enum
        Public Property PreferredFileFormat As FileFormat = FileFormat.XML

#Region "Properties"

        Public Property Açıklama As String
        ''' <summary>Kullanıcının verdiği tasarım sürümü (ör. "1.2"). Şablon biçim sürümünden (SablonSurumu) bağımsızdır.</summary>
        Public Property TasarimSurumu As String = ""
        ''' <summary>Veri kaynağının mantıksal adı. Bağlantıyı çağıran çözer; kütüphane bu adla bağlantı açmaz.</summary>
        Public Property DSNName As String
        ''' <summary>VeriYukle ile çalıştırılan sorgu.</summary>
        Public Property SQLString As String

        ''' <summary>Arama (kayıt bulma) sorgusunun veri kaynağı adı. Boşsa uygulamanın varsayılan araması (iş emri) kullanılır.</summary>
        Public Property AramaDSN As String = ""
        ''' <summary>Arama sorgusu; parametreleri @GirdiAdı biçimindedir ve AramaGirdileri'nden beslenir.</summary>
        Public Property AramaSQL As String = ""
        ''' <summary>Şablonun kullanıcıdan isteyeceği arama girdileri (ör. İş Emri No, Lot No).</summary>
        Public ReadOnly Property AramaGirdileri As New List(Of AramaGirdisi)

        ''' <summary>PropertyGrid'de DataField listesine eklenecek alan adları (veri tablosu henüz yokken).</summary>
        Public Property AlanListesi As New List(Of String)

        ''' <summary>Son okunan/yazılan şablon dosyasının klasörü: göreli resim yolları buna göre çözülür.</summary>
        Public Property SablonKlasoru As String = ""

        ''' <summary>{SAYAC} değişkeninin ilk etiketteki değeri. n. etikette: SayacBaslangic + (n-1) * SayacArtis.</summary>
        Public Property SayacBaslangic As Long = 1
        ''' <summary>{SAYAC} değişkeninin etiket başına artışı.</summary>
        Public Property SayacArtis As Long = 1

        Public Property PrintDlg As New PrintDialog With {.Document = mPrintDoc}
        Public Property PrintPreviewDlg As New PrintPreviewDialog With {.Document = mPrintDoc}
        Public Property MyDataTable As New DataTable

        Public Property CokluEtiket As Boolean = False
        Public Property EtiketSatırSayısı As Integer = 1
        Public Property EtiketSutunSayısı As Integer = 1
        ''' <summary>Çoklu etikette sütunlar arası boşluk (mm). 0 = bitişik (önceki davranış).</summary>
        Public Property EtiketYatayBosluk As Single = 0
        ''' <summary>Çoklu etikette satırlar arası boşluk (mm). 0 = bitişik (önceki davranış).</summary>
        Public Property EtiketDikeyBosluk As Single = 0
        ''' <summary>Toplu baskıda ilk sayfada kaçıncı hücreden başlanacağı (1 = ilk hücre).
        ''' Yarım kullanılmış tabakalar içindir; dosyaya kaydedilmez.</summary>
        Public Property BaslangicPozisyonu As Integer = 1
        ''' <summary>Toplu baskıda her veri satırından kaç etiket basılacağını veren kolonun adı (boş = birer adet).</summary>
        Public Property AdetAlani As String = ""
        ''' <summary>True iken PrintPage'de seçili öğe etrafına kırmızı seçim çerçevesi çizilir (PrintPreviewControl tasarım modu için).</summary>
        Public Property DesignMode As Boolean = False

        Public Property SelectedItem As LabelItem
            Set(value As LabelItem)
                mSelectedItm = value
                If Not IsNothing(value) Then
                    value.Selected = True
                    ' Shift basılı değilse tasarım ekranındaki diğer seçimler de temizlenir
                    ' (interaktif tasarım için additive davranış — eski tüketiciler .Selected'ı hiç okumadığından etkilenmez).
                    If Not Shift Then
                        For Each R As LabelItem In List.Values
                            If R IsNot value Then R.Selected = False
                        Next
                    End If
                End If
            End Set
            Get
                Return mSelectedItm
            End Get
        End Property

        Public Property PrintDoc As Printing.PrintDocument
            Get
                Return mPrintDoc
            End Get
            Set(value As Printing.PrintDocument)
                If value Is Nothing Then Throw New ArgumentNullException(NameOf(value))
                Dim WasDefault As Boolean = TypeOf _printDocument Is PrintDocumentWrapper
                If value IsNot mPrintDoc Then
                    If mOwnsPrintDoc Then mPrintDoc.Dispose()
                    mOwnsPrintDoc = False
                End If
                mPrintDoc = value
                ' Diyaloglar ve sarmalayıcı eski belgede kalmasın
                PrintDlg.Document = value
                PrintPreviewDlg.Document = value
                mPageSetupDialog.Document = value
                If WasDefault Then _printDocument = New PrintDocumentWrapper(value)
            End Set
        End Property

        Default Public ReadOnly Property Item(ByVal Index As Integer) As LabelItem
            Get
                Return CType(List(Index), LabelItem)
            End Get
        End Property

        Default Public ReadOnly Property Item(ByVal Key As String) As LabelItem
            Get
                Return CType(List(Key), LabelItem)
            End Get
        End Property

        Public ReadOnly Property Count() As Integer
            Get
                Return List.Count
            End Get
        End Property

        Public ReadOnly Property Current() As Object Implements System.Collections.IEnumerator.Current

            Get
                If List.Count > 0 Then
                    If Position >= 0 AndAlso Position < List.Count Then
                        Return CType(List(Position), LabelItem)
                    Else
                        Return Nothing
                    End If
                Else
                    Return Nothing
                End If
            End Get

        End Property

        Public Property ParameterTable As New ParameterTableClass

        Public Event ErrorEvent(Hata As String)
        Public Property DrawMargins As Boolean = False

        ' ---- İnteraktif tasarım desteği (Faz A) ----

        ''' <summary>Sayfa ayarları — mPrintDoc.DefaultPageSettings için kısayol; set edilince PBox yeniden boyutlanır.</summary>
        Public Property PageSettings As Printing.PageSettings
            Get
                Return mPrintDoc.DefaultPageSettings
            End Get
            Set(value As Printing.PageSettings)
                mPrintDoc.DefaultPageSettings = value
                ResizePBoxToPage()
            End Set
        End Property

        ''' <summary>Tasarım ekranı (interaktif mouse düzenleme) için kanvas. Set edilince mouse olayları bağlanır.</summary>
        Public Property PBox As PictureBox
            Get
                Return mPBox
            End Get
            Set(value As PictureBox)
                If mPBox IsNot Nothing Then
                    RemoveHandler mPBox.MouseDown, AddressOf DesignerMouseDown
                    RemoveHandler mPBox.MouseUp, AddressOf DesignerMouseUp
                    RemoveHandler mPBox.MouseMove, AddressOf DesignerMouseMove
                    RemoveHandler mPBox.MouseDoubleClick, AddressOf DesignerDoubleClick
                    If mOwnsPBox AndAlso value IsNot mPBox Then mPBox.Dispose()
                End If
                If value IsNot mPBox Then mOwnsPBox = False
                mPBox = value
                AddHandler PBox.MouseDown, AddressOf DesignerMouseDown
                AddHandler PBox.MouseUp, AddressOf DesignerMouseUp
                AddHandler PBox.MouseMove, AddressOf DesignerMouseMove
                ' Not: Control.DoubleClick olayı düz EventArgs taşır (tıklama konumu yok).
                ' MouseDoubleClick, gerçek MouseEventArgs (X/Y) sağlayan doğru olay.
                AddHandler PBox.MouseDoubleClick, AddressOf DesignerDoubleClick
                ResizePBoxToPage()
            End Set
        End Property

        Public WriteOnly Property MousePositionObject As Object
            Set(value As Object)
                mMousePositionObject = value
            End Set
        End Property

        Public Property Shift As Boolean

        ''' <summary>Çoklu seçim — tek öğelik mevcut SelectedItem'ın yanında, additive. Set edilince SelectedItem de güncellenir.</summary>
        Public Property SelectedItems As LabelItem()
            Get
                Dim selCount As Integer = 0
                For Each Itm As LabelItem In List.Values
                    If Itm.Selected Then selCount += 1
                Next

                ReDim mSelItems(selCount - 1)

                Dim Count As Integer = 0
                For Each Itm As LabelItem In List.Values
                    If Itm.Selected Then
                        mSelItems(Count) = Itm
                        Count += 1
                    End If
                Next

                Return mSelItems
            End Get
            Set(value As LabelItem())
                If value.Length > 0 Then mSelectedItm = value(0)
            End Set
        End Property

        ''' <summary>Kanvas büyütme/küçültme. Öğe koordinatları her zaman gerçek (1x) birimde kalır;
        ''' yalnızca ekran çizimi ve mouse->mantık dönüşümü ölçeklenir.</summary>
        Public Property ZoomFactor As Single
            Get
                Return mZoomFactor
            End Get
            Set(value As Single)
                mZoomFactor = Math.Max(0.25F, Math.Min(value, 4.0F))
                ResizePBoxToPage()
                If Not IsNothing(mPBox) Then mPBox.Invalidate()
            End Set
        End Property

        ''' <summary>Tasarım ekranında ızgara çizgilerini göster (baskıdaki çoklu-etiket ızgarasından ayrı).</summary>
        Public Property ShowDesignGrid As Boolean
            Get
                Return mShowDesignGrid
            End Get
            Set(value As Boolean)
                mShowDesignGrid = value
                If Not IsNothing(mPBox) Then mPBox.Invalidate()
            End Set
        End Property

        ''' <summary>Taşıma/boyutlandırma sırasında en yakın ızgara adımına yasla.</summary>
        Public Property SnapToGrid As Boolean
            Get
                Return mSnapToGrid
            End Get
            Set(value As Boolean)
                mSnapToGrid = value
            End Set
        End Property

        ''' <summary>Izgara adımı (mm).</summary>
        Public Property GridSizeMM As Single
            Get
                Return mGridSizeMM
            End Get
            Set(value As Single)
                If value > 0 Then mGridSizeMM = value
                If Not IsNothing(mPBox) Then mPBox.Invalidate()
            End Set
        End Property

        Public ReadOnly Property CanUndo As Boolean
            Get
                Return UndoStack.Count > 0
            End Get
        End Property

        Public ReadOnly Property CanRedo As Boolean
            Get
                Return RedoStack.Count > 0
            End Get
        End Property

        Public Event SelectedItemChanged(Item As LabelItem)
        Public Event ItemAdded(Item As LabelItem)
        Public Event RequestInlineEdit(Item As LabelItem, ScreenRect As Rectangle)
        Public Event MouseClickPoint(ClickPoint As Point)

#End Region

        Public Sub New()
        End Sub

        ''' <summary>DataField için seçilebilir alan adları: veri tablosunun kolonları + AlanListesi.</summary>
        Public Function AlanAdlari() As List(Of String)
            Dim Adlar As New List(Of String) From {""}
            If MyDataTable IsNot Nothing Then
                For Each C As DataColumn In MyDataTable.Columns
                    Adlar.Add(C.ColumnName)
                Next
            End If
            If AlanListesi IsNot Nothing Then
                For Each A As String In AlanListesi
                    If Not Adlar.Contains(A) Then Adlar.Add(A)
                Next
            End If
            Return Adlar
        End Function

        Public Sub Add(ByVal Value As LabelItem)
            Try
                EnsureUniqueName(Value)
                List.Add(Value.Name, Value)
                Value.Owner = Me

                ' Sıra (z-order) hiç atanmamışsa (yeni oluşturulan öğe, ya da eski/Sıra'sız XML)
                ' öğeyi en üste (en son eklenen = en önde) yerleştir. XML'den zaten bir Sıra
                ' değeri okunmuşsa (0'dan farklı) dokunulmaz.
                If Value.Sıra = 0 Then Value.Sıra = List.Count
            Catch ex As Exception
                RaiseEvent ErrorEvent(ex.Message)
            End Try
        End Sub

        ''' <summary>Aynı adda öğe varsa (ör. Shared sayaç başka bir Label tarafından sıfırlandıysa)
        ''' öğenin sessizce düşmemesi için ada sonek ekler.</summary>
        Private Sub EnsureUniqueName(item As LabelItem)
            If Not List.Contains(item.Name) Then Exit Sub
            Dim n As Integer = 2
            While List.Contains(item.Name & "_" & n.ToString)
                n += 1
            End While
            item.Name = item.Name & "_" & n.ToString
        End Sub

        Private Sub AddItemToList(item As LabelItem)
            Try
                EnsureUniqueName(item)
                List.Add(item.Name, item)
                item.Owner = Me
            Catch ex As Exception
                HandleError("Error adding item to list.", ex)
            End Try
        End Sub

        Public Sub AddText(Txt As String,
                           x As Single, y As Single,
                           W As Single, H As Single,
                           Optional FSize As Integer = DefaultFontSize,
                           Optional FBold As Boolean = True,
                           Optional FItalik As Boolean = False,
                           Optional Box As Boolean = False,
                           Optional Hiza As ContentAlignment = ContentAlignment.MiddleLeft,
                           Optional ItemName As String = vbNullString)

            Dim NewItm As New LabelItem(LabelItem.ItemType.Text, ItemName)

            With NewItm
                .Text = Txt
                .x1 = x
                .y1 = y
                .Width = W
                .Height = H

                Dim FStyle As FontStyle = 0
                If FBold Then FStyle = FStyle Or FontStyle.Bold
                If FItalik Then FStyle = FStyle Or FontStyle.Italic

                .MyFont = New Font(FontFamily.GenericSansSerif, FSize, FStyle)
                .TextAlign = Hiza
            End With

            AddItemToList(NewItm)

            If Box Then AddBox(x, y, W, H, Color.Black, DefaultLineWidth)
        End Sub

        Public Sub AddBox(x As Single, y As Single,
                           W As Single, H As Single,
                           Renk As Color,
                           Optional LineW As Single = DefaultLineWidth,
                          Optional ItemName As String = vbNullString)

            Dim NewItm As New LabelItem(LabelItem.ItemType.Box, ItemName)
            With NewItm
                .LineWidth = LineW
                .LineColor = Renk
                .x1 = x
                .y1 = y
                .Width = W
                .Height = H
            End With

            AddItemToList(NewItm)
        End Sub

        ''' <summary>Köşeleri yuvarlatılmış ve/veya dolgulu kutu. Yaricap mm; Dolgu verilmezse dolgusuz.</summary>
        Public Sub AddRoundedBox(x As Single, y As Single,
                                 W As Single, H As Single,
                                 Renk As Color,
                                 Yaricap As Single,
                                 Optional LineW As Single = DefaultLineWidth,
                                 Optional Dolgu As Color? = Nothing,
                                 Optional ItemName As String = vbNullString)

            Dim NewItm As New LabelItem(LabelItem.ItemType.Box, ItemName)
            With NewItm
                .LineWidth = LineW
                .LineColor = Renk
                .CornerRadius = Yaricap
                If Dolgu.HasValue Then .FillColor = Dolgu.Value
                .x1 = x
                .y1 = y
                .Width = W
                .Height = H
            End With

            AddItemToList(NewItm)
        End Sub

        ''' <summary>Elips (W = H ise daire). Dolgu verilmezse dolgusuz.</summary>
        Public Sub AddEllipse(x As Single, y As Single,
                              W As Single, H As Single,
                              Renk As Color,
                              Optional LineW As Single = DefaultLineWidth,
                              Optional Dolgu As Color? = Nothing,
                              Optional ItemName As String = vbNullString)

            Dim NewItm As New LabelItem(LabelItem.ItemType.Ellipse, ItemName)
            With NewItm
                .LineWidth = LineW
                .LineColor = Renk
                If Dolgu.HasValue Then .FillColor = Dolgu.Value
                .x1 = x
                .y1 = y
                .Width = W
                .Height = H
            End With

            AddItemToList(NewItm)
        End Sub

        Public Sub AddLine(x As Single, y As Single,
                           W As Single, H As Single,
                           Renk As Color,
                           Optional LineW As Single = DefaultLineWidth,
                           Optional ItemName As String = vbNullString)

            Dim NewItm As New LabelItem(LabelItem.ItemType.Line, ItemName)
            With NewItm
                .LineWidth = LineW
                .LineColor = Renk
                .x1 = x
                .y1 = y
                .Width = W
                .Height = H
            End With

            AddItemToList(NewItm)
        End Sub

        Public Sub AddImage(Img As Image,
                           x As Single, y As Single,
                           W As Single, H As Single, Optional Box As Boolean = False,
                            Optional ItemName As String = vbNullString)

            Dim NewItm As New LabelItem(LabelItem.ItemType.Image, ItemName)
            With NewItm
                .Image = Img
                .x1 = x
                .y1 = y
                .Width = W
                .Height = H
            End With

            AddItemToList(NewItm)

            If Box Then AddBox(x, y, W, H, Color.Black, DefaultLineWidth)
        End Sub

        Public Sub AddBarcode(Txt As String,
                              x As Single, y As Single,
                              W As Single, H As Single,
                              Barcodetype As LabelItem.BarcodeTypes,
                              Optional PrfxChar As String = vbNullString,
                              Optional ItemName As String = vbNullString)

            Dim NewItm As New LabelItem(LabelItem.ItemType.Barcode, ItemName)
            With NewItm
                .Text = Txt
                .BarcodePrefixChar = PrfxChar
                .x1 = x
                .y1 = y
                .BarcodeType = Barcodetype
                .Width = W
                .Height = H
            End With

            AddItemToList(NewItm)
        End Sub

        Public Sub Remove(ByVal Key As String)
            Try
                If List.Contains(Key) Then
                    List.Remove(Key)
                End If
            Catch ex As Exception
                HandleError("Silme Hatası: " & ex.Message, ex)
            End Try
        End Sub

        Public Sub Remove(ByVal Index As Integer)
            ' Dictionary'de RemoveAt metodu olmadığından, Index'e karşılık gelen anahtarı bulup Remove metodunu kullanıyoruz.
            If Index >= 0 AndAlso Index < List.Count Then
                List.RemoveAt(Index)
            Else
                Throw New ArgumentOutOfRangeException("Index", "Index is out of range.")
            End If
        End Sub

        Public Sub Clear()
            For Each Itm As LabelItem In List.Values
                Itm.GeciciResimleriBirak()
            Next
            List.Clear()
            mDikeyKilavuzlar.Clear()
            mYatayKilavuzlar.Clear()
            ItemCount = 0
            mSelectedItm = Nothing
            UndoStack.Clear()
            RedoStack.Clear()
            mNextGroupId = 1
            TasarimSurumu = ""
        End Sub

        Public Function MoveNext() As Boolean Implements System.Collections.IEnumerator.MoveNext
            Position += 1
            Return Position < List.Count
        End Function

        Public Function MoveFirst() As Boolean
            Position = 0
            Return Position < List.Count
        End Function

        Public Sub Reset() Implements System.Collections.IEnumerator.Reset
            Position = -1
        End Sub

        Public Function GetEnumerator() As System.Collections.IEnumerator Implements System.Collections.IEnumerable.GetEnumerator
            ' Anlık kopya üzerinden bağımsız enumerator: iç içe For Each ve döngü içinde Add/Remove güvenli.
            Return New ArrayList(List.Values).GetEnumerator()
        End Function

        Public Interface IUserNotifier
            Sub Notify(message As String, title As String, icon As MessageBoxIcon)
        End Interface

        Public Class UserNotifier
            Implements IUserNotifier

            Public Sub Notify(message As String, title As String, icon As MessageBoxIcon) Implements IUserNotifier.Notify
                MessageBox.Show(message, title, MessageBoxButtons.OK, icon)
            End Sub
        End Class

        Private _notifier As IUserNotifier = New UserNotifier()

        Public Sub SetNotifier(notifier As IUserNotifier)
            _notifier = notifier
        End Sub

        ' Log dosyasının konumunu ayarlamak için bir özellik.
        Public Property LogFilePath As String
            Get
                Return _logFilePath
            End Get
            Set(value As String)
                If Not String.IsNullOrWhiteSpace(value) Then
                    _logFilePath = value
                End If
            End Set
        End Property

        Private Sub LogError(message As String, Optional ex As Exception = Nothing)
            Dim logMessage As String = $"[{DateTime.Now}] {message}"
            If ex IsNot Nothing Then
                logMessage &= $" - Exception: {ex.Message}"
            End If

            Try
                IO.File.AppendAllText(_logFilePath, logMessage & Environment.NewLine)
            Catch ioEx As Exception
                ' Log yazılamıyorsa (ör. salt okunur klasör) asıl hatayı bildirmeyi engelleme.
                Trace.TraceError("Error logging failed: " & ioEx.Message)
            End Try
        End Sub

        Private Sub HandleError(message As String, Optional ex As Exception = Nothing)
            LogError(message, ex)
            _notifier.Notify(message, "Error", MessageBoxIcon.Error)
        End Sub

        ''' <summary>Şablon aramasında kullanıcıdan istenen tek bir değer.</summary>
        Public Class AramaGirdisi
            ''' <summary>SQL parametre adı (@ işareti olmadan), örn. "LotNo".</summary>
            Public Property Ad As String = ""
            ''' <summary>Ekranda gösterilen başlık.</summary>
            Public Property Etiket As String = ""
            ''' <summary>Metin | Sayi | Tarih</summary>
            Public Property Tip As String = "Metin"
            Public Property Zorunlu As Boolean = True
        End Class

        Public Class ParameterTableClass
            Inherits DataTable

            Public Sub New()
                With Me.Columns
                    .Add("PName")
                    .Add("PValue")
                End With
            End Sub
        End Class
    End Class

    'https://learn.microsoft.com/en-us/dotnet/api/system.drawing.printing.papersize.rawkind?view=net-8.0
End Class
