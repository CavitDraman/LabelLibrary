Imports System.Xml
Imports System.Drawing.Printing
Imports System.Data
Imports System.ComponentModel
Imports System.IO
Imports System.Drawing
Imports System.Windows.Forms

' Label: interaktif tasarım ekranı (seçim, hizalama, gruplama, undo/redo, mouse ve çizim).
Partial Public Class LabelProject
    Partial Public Class Label

#Region "İnteraktif Tasarım (Faz A)"

        ''' <summary>Undo (Redo) için: Add() gibi isim üretmeden, öğeyi olduğu gibi listeye geri koyar.</summary>
        Public Sub ReinsertItem(Value As LabelItem)
            List.Add(Value.Name, Value)
            Value.Owner = Me
        End Sub

        Public Sub RefResh()
            If Not IsNothing(mPBox) Then mPBox.Refresh()
        End Sub

        ''' <summary>Bir öğe tipinin tasarım ekranında sürükleyerek/tıklayarak oluşturma varsayılan boyutu (printer-unit).
        ''' Yatay/Dikey Çizgi ayrımı burada (aynı ItemType.Line, farklı varsayılan W/H) yapılır.</summary>
        Public Function DefaultRectFor(Typ As LabelItem.ItemType, Optional Vertical As Boolean = False) As Rectangle
            Select Case Typ
                Case LabelItem.ItemType.Box, LabelItem.ItemType.Ellipse
                    Return New Rectangle(10, 10, 100, 100)
                Case LabelItem.ItemType.Barcode
                    Return New Rectangle(10, 10, 200, 50)
                Case LabelItem.ItemType.Image
                    Return New Rectangle(10, 10, 200, 200)
                Case LabelItem.ItemType.Label, LabelItem.ItemType.Text
                    Return New Rectangle(10, 10, 200, 50)
                Case LabelItem.ItemType.Line
                    If Vertical Then Return New Rectangle(10, 10, 0, 100) Else Return New Rectangle(10, 10, 100, 0)
                Case Else
                    Return New Rectangle(10, 10, 100, 50)
            End Select
        End Function

        ''' <summary>Araç çubuğundan bir öğe tipi seçildiğinde çağrılır; sonraki mouse sürüklemesi/tıklaması
        ''' o tipte yeni öğe oluşturur. Dikey çizgi için Vertical:=True verilir.</summary>
        Public Sub BeginPlacement(Type As LabelItem.ItemType, Optional Vertical As Boolean = False)
            mPlacementType = Type
            mPlacementVertical = Vertical
            mMarqueeActive = False
            If Not IsNothing(mPBox) Then mPBox.Cursor = Cursors.Cross
        End Sub

        Public Sub CancelPlacement()
            mPlacementType = Nothing
            mPlacementDragging = False
            mPlacementRect = Rectangle.Empty
            If Not IsNothing(mPBox) Then mPBox.Cursor = Cursors.Default
        End Sub

#Region "Undo / Redo"

        Public Sub ExecuteCommand(Cmd As IUndoableCommand)
            Cmd.Execute()
            UndoStack.Push(Cmd)
            RedoStack.Clear()
        End Sub

        Public Sub PushUndo(Cmd As IUndoableCommand)
            UndoStack.Push(Cmd)
            RedoStack.Clear()
        End Sub

        Public Sub Undo()
            If UndoStack.Count = 0 Then Exit Sub
            Dim Cmd = UndoStack.Pop()
            Cmd.Undo()
            RedoStack.Push(Cmd)
            If Not IsNothing(mPBox) Then mPBox.Invalidate()
        End Sub

        Public Sub Redo()
            If RedoStack.Count = 0 Then Exit Sub
            Dim Cmd = RedoStack.Pop()
            Cmd.Execute()
            UndoStack.Push(Cmd)
            If Not IsNothing(mPBox) Then mPBox.Invalidate()
        End Sub

#End Region

#Region "Yeniden adlandırma"

        ''' <summary>Öğeyi yeniden adlandırır; geri alınabilir. Ad boşsa ya da başka bir öğede kullanılıyorsa
        ''' (büyük/küçük harf duyarsız) False döner. Öğe adı sözlük anahtarı olduğundan sıra korunarak yeniden anahtarlanır;
        ''' diğer öğelerin BarkodVeriAlanı ve RefAlanListesi içindeki bu ada yapılan başvurular da güncellenir.</summary>
        Public Function RenameItem(Item As LabelItem, NewName As String) As Boolean
            If IsNothing(Item) OrElse IsNothing(NewName) Then Return False
            NewName = NewName.Trim()
            If NewName.Length = 0 Then Return False
            If String.Equals(NewName, Item.Name, StringComparison.Ordinal) Then Return True
            For Each Other As LabelItem In List.Values
                If Not Object.ReferenceEquals(Other, Item) AndAlso String.Equals(Other.Name, NewName, StringComparison.OrdinalIgnoreCase) Then Return False
            Next
            ExecuteCommand(New RenameCommand(Me, Item, NewName))
            Return True
        End Function

        ''' <summary>RenameCommand'ın kullandığı çekirdek: yeniden anahtarlar ve başvuruları günceller.
        ''' Değiştirilen başvuruları (öğe, eski BarkodVeriAlanı, eski RefAlanListesi) döndürür.</summary>
        Friend Function RenameCore(Item As LabelItem, OldName As String, NewName As String) As List(Of Tuple(Of LabelItem, String, String))
            Dim Degisen As New List(Of Tuple(Of LabelItem, String, String))

            Dim Girdiler As New List(Of KeyValuePair(Of String, LabelItem))
            For Each De As DictionaryEntry In List
                Girdiler.Add(New KeyValuePair(Of String, LabelItem)(CStr(De.Key), CType(De.Value, LabelItem)))
            Next
            List.Clear()
            For Each G In Girdiler
                If Object.ReferenceEquals(G.Value, Item) Then
                    Item.Name = NewName
                    List.Add(NewName, Item)
                Else
                    List.Add(G.Key, G.Value)
                End If
            Next

            For Each Itm As LabelItem In List.Values
                Dim EskiBarkod As String = Itm.BarkodVeriAlanı
                Dim EskiRef As String = Itm.RefAlanListesi
                Dim Yeni As Boolean = False
                If EskiBarkod = OldName Then
                    Itm.BarkodVeriAlanı = NewName
                    Yeni = True
                End If
                If Not String.IsNullOrEmpty(EskiRef) Then
                    Dim Parcalar = SplitRefAlanlar(EskiRef)
                    If Parcalar.Contains(OldName) Then
                        Itm.RefAlanListesi = String.Join(";", Parcalar.Select(Function(p) If(p = OldName, NewName, p)))
                        Yeni = True
                    End If
                End If
                If Yeni Then Degisen.Add(Tuple.Create(Itm, EskiBarkod, EskiRef))
            Next
            Return Degisen
        End Function

        Friend Sub RenameGeriAl(Item As LabelItem, OldName As String, NewName As String, Degisen As List(Of Tuple(Of LabelItem, String, String)))
            Dim Girdiler As New List(Of KeyValuePair(Of String, LabelItem))
            For Each De As DictionaryEntry In List
                Girdiler.Add(New KeyValuePair(Of String, LabelItem)(CStr(De.Key), CType(De.Value, LabelItem)))
            Next
            List.Clear()
            For Each G In Girdiler
                If Object.ReferenceEquals(G.Value, Item) Then
                    Item.Name = OldName
                    List.Add(OldName, Item)
                Else
                    List.Add(G.Key, G.Value)
                End If
            Next
            For Each T In Degisen
                T.Item1.BarkodVeriAlanı = T.Item2
                T.Item1.RefAlanListesi = T.Item3
            Next
        End Sub

#End Region

#Region "Hizala / Dağıt"

        ' Seçili öğelere yeni konum hesaplayıp tek bir geri alınabilir adım olarak uygular.
        Private Sub Donustur(Items As LabelItem(), Yeni As Func(Of RectangleF, RectangleF))
            Dim Before = Items.Select(Function(i) i.RectF).ToArray()
            Dim After = Before.Select(Yeni).ToArray()
            ExecuteCommand(New TransformCommand(Me, Items, Before, After))
        End Sub

        Public Sub AlignLeft()
            Dim Items = SelectedItems
            If Items.Length < 2 Then Exit Sub
            Dim MinX = Items.Min(Function(i) i.RectF.X)
            Donustur(Items, Function(r) New RectangleF(MinX, r.Y, r.Width, r.Height))
        End Sub

        Public Sub AlignRight()
            Dim Items = SelectedItems
            If Items.Length < 2 Then Exit Sub
            Dim MaxRight = Items.Max(Function(i) i.RectF.Right)
            Donustur(Items, Function(r) New RectangleF(MaxRight - r.Width, r.Y, r.Width, r.Height))
        End Sub

        Public Sub AlignTop()
            Dim Items = SelectedItems
            If Items.Length < 2 Then Exit Sub
            Dim MinY = Items.Min(Function(i) i.RectF.Y)
            Donustur(Items, Function(r) New RectangleF(r.X, MinY, r.Width, r.Height))
        End Sub

        Public Sub AlignBottom()
            Dim Items = SelectedItems
            If Items.Length < 2 Then Exit Sub
            Dim MaxBottom = Items.Max(Function(i) i.RectF.Bottom)
            Donustur(Items, Function(r) New RectangleF(r.X, MaxBottom - r.Height, r.Width, r.Height))
        End Sub

        Public Sub AlignCenterHorizontal()
            Dim Items = SelectedItems
            If Items.Length < 2 Then Exit Sub
            Dim CenterX = Items.Average(Function(i) i.RectF.X + i.RectF.Width / 2.0F)
            Donustur(Items, Function(r) New RectangleF(CenterX - r.Width / 2.0F, r.Y, r.Width, r.Height))
        End Sub

        Public Sub AlignCenterVertical()
            Dim Items = SelectedItems
            If Items.Length < 2 Then Exit Sub
            Dim CenterY = Items.Average(Function(i) i.RectF.Y + i.RectF.Height / 2.0F)
            Donustur(Items, Function(r) New RectangleF(r.X, CenterY - r.Height / 2.0F, r.Width, r.Height))
        End Sub

        Public Sub DistributeHorizontal()
            Dim Items = SelectedItems.OrderBy(Function(i) i.RectF.X).ToArray()
            If Items.Length < 3 Then Exit Sub
            Dim Before = Items.Select(Function(i) i.RectF).ToArray()

            ' Bitiş noktası: en sağa uzanan öğenin sağ kenarı (son öğe en geniş/en sağda olmayabilir).
            Dim Gap As Single = (Before.Max(Function(r) r.Right) - Before.First().X - Before.Sum(Function(r) r.Width)) / (Items.Length - 1)

            Dim After(Items.Length - 1) As RectangleF
            Dim CurX As Single = Before.First().X
            For i = 0 To Items.Length - 1
                After(i) = New RectangleF(CurX, Before(i).Y, Before(i).Width, Before(i).Height)
                CurX += Before(i).Width + Gap
            Next

            ExecuteCommand(New TransformCommand(Me, Items, Before, After))
        End Sub

        Public Sub DistributeVertical()
            Dim Items = SelectedItems.OrderBy(Function(i) i.RectF.Y).ToArray()
            If Items.Length < 3 Then Exit Sub
            Dim Before = Items.Select(Function(i) i.RectF).ToArray()

            ' Bitiş noktası: en alta uzanan öğenin alt kenarı.
            Dim Gap As Single = (Before.Max(Function(r) r.Bottom) - Before.First().Y - Before.Sum(Function(r) r.Height)) / (Items.Length - 1)

            Dim After(Items.Length - 1) As RectangleF
            Dim CurY As Single = Before.First().Y
            For i = 0 To Items.Length - 1
                After(i) = New RectangleF(Before(i).X, CurY, Before(i).Width, Before(i).Height)
                CurY += Before(i).Height + Gap
            Next

            ExecuteCommand(New TransformCommand(Me, Items, Before, After))
        End Sub

        ''' <summary>Seçili öğeleri soldan sağa sıralar; ilk öğe yerinde kalır, aralarındaki yatay boşluğu
        ''' GapMM (mm) yapar. En az 2 öğe gerekir; geri alınabilir.</summary>
        Public Sub SpaceHorizontal(GapMM As Single)
            Dim Items = SelectedItems.OrderBy(Function(i) i.RectF.X).ToArray()
            If Items.Length < 2 Then Exit Sub
            Dim Before = Items.Select(Function(i) i.RectF).ToArray()

            Dim After(Items.Length - 1) As RectangleF
            Dim CurX As Single = Before.First().X
            For i = 0 To Items.Length - 1
                After(i) = New RectangleF(CurX, Before(i).Y, Before(i).Width, Before(i).Height)
                CurX += Before(i).Width + GapMM * mm
            Next

            ExecuteCommand(New TransformCommand(Me, Items, Before, After))
        End Sub

        ''' <summary>Seçili öğeleri yukarıdan aşağı sıralar; ilk öğe yerinde kalır, aralarındaki dikey boşluğu
        ''' GapMM (mm) yapar. En az 2 öğe gerekir; geri alınabilir.</summary>
        Public Sub SpaceVertical(GapMM As Single)
            Dim Items = SelectedItems.OrderBy(Function(i) i.RectF.Y).ToArray()
            If Items.Length < 2 Then Exit Sub
            Dim Before = Items.Select(Function(i) i.RectF).ToArray()

            Dim After(Items.Length - 1) As RectangleF
            Dim CurY As Single = Before.First().Y
            For i = 0 To Items.Length - 1
                After(i) = New RectangleF(Before(i).X, CurY, Before(i).Width, Before(i).Height)
                CurY += Before(i).Height + GapMM * mm
            Next

            ExecuteCommand(New TransformCommand(Me, Items, Before, After))
        End Sub

        ' Boyut eşitleme referansı: en son seçilen öğe (SelectedItem) seçimdeyse o, değilse ilk seçili öğe.
        Private Function BoyutReferansi(Items As LabelItem()) As LabelItem
            If Not IsNothing(mSelectedItm) AndAlso Items.Contains(mSelectedItm) Then Return mSelectedItm
            Return Items(0)
        End Function

        ''' <summary>Seçili (kilitli olmayan) öğelerin genişliğini referans öğenin (son seçilen) genişliğine eşitler; geri alınabilir.</summary>
        Public Sub MatchWidth()
            Dim Sel = SelectedItems
            If Sel.Length < 2 Then Exit Sub
            Dim W As Single = BoyutReferansi(Sel).RectF.Width
            Dim Items = Sel.Where(Function(i) Not i.Locked).ToArray()
            If Items.Length = 0 Then Exit Sub
            Donustur(Items, Function(r) New RectangleF(r.X, r.Y, W, r.Height))
        End Sub

        ''' <summary>Seçili (kilitli olmayan) öğelerin yüksekliğini referans öğenin (son seçilen) yüksekliğine eşitler; geri alınabilir.</summary>
        Public Sub MatchHeight()
            Dim Sel = SelectedItems
            If Sel.Length < 2 Then Exit Sub
            Dim H As Single = BoyutReferansi(Sel).RectF.Height
            Dim Items = Sel.Where(Function(i) Not i.Locked).ToArray()
            If Items.Length = 0 Then Exit Sub
            Donustur(Items, Function(r) New RectangleF(r.X, r.Y, r.Width, H))
        End Sub

        ''' <summary>Seçili (kilitli olmayan) öğelerin genişlik ve yüksekliğini referans öğeye eşitler; tek geri alma adımıdır.</summary>
        Public Sub MatchSize()
            Dim Sel = SelectedItems
            If Sel.Length < 2 Then Exit Sub
            Dim Ref = BoyutReferansi(Sel).RectF
            Dim Items = Sel.Where(Function(i) Not i.Locked).ToArray()
            If Items.Length = 0 Then Exit Sub
            Donustur(Items, Function(r) New RectangleF(r.X, r.Y, Ref.Width, Ref.Height))
        End Sub

#End Region

#Region "Grup / Kilit / Döndür / Z-Sıra"

        Public Sub GroupSelected()
            Dim Items = SelectedItems
            If Items.Length < 2 Then Exit Sub
            Dim Gid As Integer = mNextGroupId
            mNextGroupId += 1
            For Each It As LabelItem In Items
                It.GroupId = Gid
            Next
            If Not IsNothing(mPBox) Then mPBox.Invalidate()
        End Sub

        Public Sub UngroupSelected()
            For Each It As LabelItem In SelectedItems
                It.GroupId = 0
            Next
            If Not IsNothing(mPBox) Then mPBox.Invalidate()
        End Sub

        Public Sub LockSelected()
            For Each It As LabelItem In SelectedItems
                It.Locked = True
            Next
            If Not IsNothing(mPBox) Then mPBox.Invalidate()
        End Sub

        Public Sub UnlockSelected()
            For Each It As LabelItem In SelectedItems
                It.Locked = False
            Next
            If Not IsNothing(mPBox) Then mPBox.Invalidate()
        End Sub

        ''' <summary>Seçili öğeleri 90° kademelerle döndürür. Serbest açı için RotationDeg ya da RotateSelectedBy kullanın.</summary>
        Public Sub RotateSelected(Optional Clockwise As Boolean = True)
            Dim Items = SelectedItems
            If Items.Length = 0 Then Exit Sub
            For Each It As LabelItem In Items
                Dim Delta As Integer = If(Clockwise, 90, -90)
                It.RotationDeg = It.RotationDeg + Delta
            Next
            If Not IsNothing(mPBox) Then mPBox.Invalidate()
        End Sub

        ''' <summary>Seçili öğeleri verilen açı kadar (derece, saat yönü artı) döndürür.</summary>
        Public Sub RotateSelectedBy(Derece As Integer)
            For Each It As LabelItem In SelectedItems
                It.RotationDeg = It.RotationDeg + Derece
            Next
            If Not IsNothing(mPBox) Then mPBox.Invalidate()
        End Sub

        ''' <summary>Geçerli Sıra sıralamasını (değerler 0 tabanlı/boşluklu/tekrarlı olsa bile) döner.</summary>
        Private Function SortedBySira() As List(Of LabelItem)
            Return List.Values.Cast(Of LabelItem)().OrderBy(Function(x) x.Sıra).ToList()
        End Function

        ''' <summary>Sıralı listeye 1..N dizisini yeniden yazar — boşluk/tekrar/sıfır tabanlı değerleri temizler.</summary>
        Private Sub RenumberSira(Ordered As List(Of LabelItem))
            For i = 0 To Ordered.Count - 1
                Ordered(i).Sıra = i + 1
            Next
        End Sub

        Public Sub BringToFront()
            If IsNothing(mSelectedItm) Then Exit Sub
            Dim Sorted = SortedBySira()
            RenumberSira(Sorted)
            Dim Idx = Sorted.IndexOf(mSelectedItm)
            If Idx >= 0 AndAlso Idx < Sorted.Count - 1 Then
                Dim TmpSira = Sorted(Idx).Sıra
                Sorted(Idx).Sıra = Sorted(Idx + 1).Sıra
                Sorted(Idx + 1).Sıra = TmpSira
            End If
        End Sub

        Public Sub SendToBack()
            If IsNothing(mSelectedItm) Then Exit Sub
            Dim Sorted = SortedBySira()
            RenumberSira(Sorted)
            Dim Idx = Sorted.IndexOf(mSelectedItm)
            If Idx > 0 Then
                Dim TmpSira = Sorted(Idx).Sıra
                Sorted(Idx).Sıra = Sorted(Idx - 1).Sıra
                Sorted(Idx - 1).Sıra = TmpSira
            End If
        End Sub

        Public Sub EnOneGetir()
            If IsNothing(mSelectedItm) Then Exit Sub
            Dim Sorted = SortedBySira()
            Sorted.Remove(mSelectedItm)
            Sorted.Add(mSelectedItm)
            RenumberSira(Sorted)
        End Sub

        Public Sub EnArkaGotur()
            If IsNothing(mSelectedItm) Then Exit Sub
            Dim Sorted = SortedBySira()
            Sorted.Remove(mSelectedItm)
            Sorted.Insert(0, mSelectedItm)
            RenumberSira(Sorted)
        End Sub

#End Region

#End Region

#Region "Cetvel / Kılavuz / Klavye"

        ' Kılavuz konumları: mm, kenar boşluğu orijinine göre (öğe koordinatlarıyla aynı uzay).
        Private ReadOnly mDikeyKilavuzlar As New List(Of Single)
        Private ReadOnly mYatayKilavuzlar As New List(Of Single)

        Private mShowRulers As Boolean = False
        Private mShowGuides As Boolean = True

        ''' <summary>Cetvel şeridinin kalınlığı (ekran pikseli).</summary>
        Private Const CetvelPx As Integer = 18
        ''' <summary>Kılavuza / tutamağa yakalanma mesafesi (ekran pikseli).</summary>
        Private Const YakalamaPx As Single = 4

        ' Sürüklenen kılavuz. Index = -1: cetvelden çekilen yeni kılavuz.
        Private mKilavuzSuruk As Boolean = False
        Private mKilavuzDikey As Boolean
        Private mKilavuzIndex As Integer = -1
        Private mKilavuzKonum As Single

        Private mMouseEkran As Point = New Point(-1, -1)

        ''' <summary>Tasarım ekranının üst ve sol kenarında mm cetveli göster. Cetvel yalnızca ekrana çizilir;
        ''' cetvelden sürükleyerek kılavuz çekilir (üstten yatay, soldan dikey).</summary>
        Public Property ShowRulers As Boolean
            Get
                Return mShowRulers
            End Get
            Set(value As Boolean)
                mShowRulers = value
                If Not IsNothing(mPBox) Then mPBox.Invalidate()
            End Set
        End Property

        ''' <summary>Kılavuz çizgilerini göster ve taşıma/boyutlandırmada kenarları kılavuza yasla.</summary>
        Public Property ShowGuides As Boolean
            Get
                Return mShowGuides
            End Get
            Set(value As Boolean)
                mShowGuides = value
                If Not IsNothing(mPBox) Then mPBox.Invalidate()
            End Set
        End Property

        ''' <summary>Dikey kılavuzların X konumları (mm, kenar boşluğundan).</summary>
        Public ReadOnly Property VerticalGuides As IList(Of Single)
            Get
                Return mDikeyKilavuzlar.AsReadOnly()
            End Get
        End Property

        ''' <summary>Yatay kılavuzların Y konumları (mm, kenar boşluğundan).</summary>
        Public ReadOnly Property HorizontalGuides As IList(Of Single)
            Get
                Return mYatayKilavuzlar.AsReadOnly()
            End Get
        End Property

        ''' <summary>Kılavuz ekler. Dikey=True: X konumunda dikey çizgi; False: Y konumunda yatay çizgi (mm).</summary>
        Public Sub AddGuide(Dikey As Boolean, KonumMM As Single)
            If Dikey Then mDikeyKilavuzlar.Add(KonumMM) Else mYatayKilavuzlar.Add(KonumMM)
            If Not IsNothing(mPBox) Then mPBox.Invalidate()
        End Sub

        Public Sub ClearGuides()
            mDikeyKilavuzlar.Clear()
            mYatayKilavuzlar.Clear()
            If Not IsNothing(mPBox) Then mPBox.Invalidate()
        End Sub

        ''' <summary>Seçili (kilitli olmayan) öğeleri mm cinsinden kaydırır; geri alınabilir.</summary>
        Public Sub NudgeSelected(dxMM As Single, dyMM As Single)
            Dim Items = SelectedItems.Where(Function(i) Not i.Locked).ToArray()
            If Items.Length = 0 Then Exit Sub
            Donustur(Items, Function(r) New RectangleF(r.X + dxMM * mm, r.Y + dyMM * mm, r.Width, r.Height))
        End Sub

        ''' <summary>Seçili (kilitli olmayan) öğelerin boyutunu mm cinsinden değiştirir; geri alınabilir.</summary>
        Public Sub ResizeSelected(dwMM As Single, dhMM As Single)
            Dim Items = SelectedItems.Where(Function(i) Not i.Locked).ToArray()
            If Items.Length = 0 Then Exit Sub
            Donustur(Items, Function(r) New RectangleF(r.X, r.Y, Math.Max(0, r.Width + dwMM * mm), Math.Max(0, r.Height + dhMM * mm)))
        End Sub

        ''' <summary>Seçili öğeleri siler; tek geri alma adımıdır.</summary>
        Public Sub DeleteSelected()
            Dim Items = SelectedItems
            If Items.Length = 0 Then Exit Sub
            ExecuteCommand(New CompositeCommand(Items.Select(Function(i) CType(New RemoveItemCommand(Me, i), IUndoableCommand)).ToArray()))
            For Each It As LabelItem In Items
                It.Selected = False
            Next
            mSelectedItm = Nothing
            If Not IsNothing(mPBox) Then mPBox.Invalidate()
        End Sub

        Public Sub SelectAll()
            For Each It As LabelItem In List.Values
                It.Selected = True
                mSelectedItm = It
            Next
            If Not IsNothing(mPBox) Then mPBox.Invalidate()
        End Sub

        ''' <summary>Tasarım ekranı klavye kısayolları. PictureBox klavye odağı almadığından form çağırır
        ''' (ör. ProcessCmdKey içinde: If Etiket.HandleKey(keyData) Then Return True).
        ''' Oklar: kaydır (ızgaraya yasla açıksa ızgara adımı, değilse 0,25 mm; Shift ile 10 katı).
        ''' Ctrl+Oklar: boyutlandır. Delete: sil. Ctrl+Z / Ctrl+Y: geri al / ileri al. Ctrl+A: tümünü seç.
        ''' Esc: öğe yerleştirmeyi iptal et. İşlenen tuş için True döner.</summary>
        Public Function HandleKey(KeyData As Keys) As Boolean
            Dim Tus As Keys = KeyData And Keys.KeyCode
            Dim Ctrl As Boolean = (KeyData And Keys.Control) = Keys.Control
            Dim Buyuk As Boolean = (KeyData And Keys.Shift) = Keys.Shift

            Select Case Tus
                Case Keys.Left, Keys.Right, Keys.Up, Keys.Down
                    If SelectedItems.Length = 0 Then Return False
                    Dim Adim As Single = If(mSnapToGrid, mGridSizeMM, 0.25F) * If(Buyuk, 10, 1)
                    Dim dx As Single = If(Tus = Keys.Left, -Adim, If(Tus = Keys.Right, Adim, 0))
                    Dim dy As Single = If(Tus = Keys.Up, -Adim, If(Tus = Keys.Down, Adim, 0))
                    If Ctrl Then ResizeSelected(dx, dy) Else NudgeSelected(dx, dy)
                    Return True

                Case Keys.Delete
                    If SelectedItems.Length = 0 Then Return False
                    DeleteSelected()
                    Return True

                Case Keys.Z
                    If Not Ctrl Then Return False
                    Undo()
                    Return True

                Case Keys.Y
                    If Not Ctrl Then Return False
                    Redo()
                    Return True

                Case Keys.A
                    If Not Ctrl Then Return False
                    SelectAll()
                    Return True

                Case Keys.Escape
                    If Not mPlacementType.HasValue Then Return False
                    CancelPlacement()
                    If Not IsNothing(mPBox) Then mPBox.Invalidate()
                    Return True
            End Select

            Return False
        End Function

#End Region

#Region "Tasarım Ekranı: Mouse ve Çizim"

        ''' <summary>Tasarım ekranının gerçek çizim ölçeği: ZoomFactor × ekran DPI / 100.
        ''' Koordinatlar yazıcı biriminde (1/100 inç) tutulur; ekranda 1 birim = 1 piksel çizilirse (96 DPI'da
        ''' 1/96 inç) kutular baskıdan ~%4 büyük, yazı (punto) ise gerçek boyutta kalır. Bu ölçekle ZoomFactor = 1
        ''' baskıdaki gerçek boyuta karşılık gelir (cetvel mm'leri de doğru olur).</summary>
        Private ReadOnly Property EkranOlcegi As Single
            Get
                Dim Dpi As Single = 96
                Try
                    If Not IsNothing(mPBox) AndAlso mPBox.DeviceDpi > 0 Then Dpi = mPBox.DeviceDpi
                Catch ex As Exception
                    Dpi = 96
                End Try
                Return mZoomFactor * Dpi / 100.0F
            End Get
        End Property

        Private mTasanlariIsaretle As Boolean = True
        ''' <summary>True iken etiket alanından taşan öğelerin etrafına tasarım ekranında kırmızı kesik çerçeve çizilir.</summary>
        Public Property TasanlariIsaretle As Boolean
            Get
                Return mTasanlariIsaretle
            End Get
            Set(value As Boolean)
                mTasanlariIsaretle = value
                If Not IsNothing(mPBox) Then mPBox.Invalidate()
            End Set
        End Property

        ''' <summary>Öğe koordinat uzayında (kenar boşluğu orijinli, printer-unit) kullanılabilir etiket alanı.
        ''' Çoklu etiket açıkken tek hücrenin boyutudur. Tasarım ekranının çizdiği kenar boşluğu dikdörtgeniyle aynı hesap.</summary>
        Public Function IcerikAlani() As RectangleF
            Dim W, H As Single
            With mPrintDoc.DefaultPageSettings
                If .Landscape Then
                    W = .PaperSize.Height - (.Margins.Top + .Margins.Bottom)
                    H = .PaperSize.Width - (.Margins.Left + .Margins.Right)
                Else
                    W = .PaperSize.Width - (.Margins.Left + .Margins.Right)
                    H = .PaperSize.Height - (.Margins.Top + .Margins.Bottom)
                End If
            End With
            If CokluEtiket Then
                Dim D As HucreDuzeni = HucreHesapla(New Rectangle(0, 0, CInt(W), CInt(H)))
                W = CSng(D.W)
                H = CSng(D.H)
            End If
            Return New RectangleF(0, 0, W, H)
        End Function

        ''' <summary>Öğenin kapladığı sınır dikdörtgeni (printer-unit, öğe koordinat uzayı). Çizgilerde uç noktaların
        ''' sınırı; döndürülmüş öğelerde döndürülmüş sınır.</summary>
        Public Function OgeSiniri(Item As LabelItem) As RectangleF
            Dim R As RectangleF = Item.RectF
            If Item.Type = LabelItem.ItemType.Line Then
                R = RectangleF.FromLTRB(Math.Min(R.Left, R.Right), Math.Min(R.Top, R.Bottom), Math.Max(R.Left, R.Right), Math.Max(R.Top, R.Bottom))
                If Item.RotationDeg = 0 Then Return R
            ElseIf Item.RotationDeg = 0 Then
                Return RectangleF.FromLTRB(Math.Min(R.Left, R.Right), Math.Min(R.Top, R.Bottom), Math.Max(R.Left, R.Right), Math.Max(R.Top, R.Bottom))
            End If
            Dim E As Rectangle = Item.EffectiveRect
            Return New RectangleF(E.X, E.Y, E.Width, E.Height)
        End Function

        ''' <summary>Öğe etiket alanının (kenar boşluğu içi / çoklu etiket hücresi) dışına taşıyor mu? 1 birim (~0,25 mm) tolerans.</summary>
        Public Function SinirDisiMi(Item As LabelItem) As Boolean
            Dim A As RectangleF = RectangleF.Inflate(IcerikAlani(), 1.0F, 1.0F)
            Dim B As RectangleF = OgeSiniri(Item)
            Return B.Left < A.Left OrElse B.Top < A.Top OrElse B.Right > A.Right OrElse B.Bottom > A.Bottom
        End Function

        ''' <summary>mPBox'ı sayfa boyutu × zoom oranına göre yeniden boyutlandırır.</summary>
        Private Sub ResizePBoxToPage()
            If IsNothing(mPBox) Then Exit Sub
            With mPBox
                If mPrintDoc.DefaultPageSettings.Landscape Then
                    .Width = CInt(mPrintDoc.DefaultPageSettings.PaperSize.Height * EkranOlcegi)
                    .Height = CInt(mPrintDoc.DefaultPageSettings.PaperSize.Width * EkranOlcegi)
                Else
                    .Width = CInt(mPrintDoc.DefaultPageSettings.PaperSize.Width * EkranOlcegi)
                    .Height = CInt(mPrintDoc.DefaultPageSettings.PaperSize.Height * EkranOlcegi)
                End If
                .Visible = True
            End With
        End Sub

        ''' <summary>Ekran (zoom uygulanmış PBox piksel) noktasını mantıksal (1x, printer-unit) noktaya çevirir.
        ''' Yuvarlama yapılmaz: yakınlaştırılmış ekranda fare hareketi tam sayıya yuvarlanıp kaybolmaz.</summary>
        Private Function ToLogical(p As Point) As PointF
            Return New PointF(p.X / EkranOlcegi, p.Y / EkranOlcegi)
        End Function

        ''' <summary>Öğe koordinatlarının orijini (sol/üst kenar boşluğu), printer-unit.</summary>
        Private Function TasarimOrijini() As Point
            Return New Point(mPrintDoc.DefaultPageSettings.Margins.Left, mPrintDoc.DefaultPageSettings.Margins.Top)
        End Function

        ''' <summary>Tasarım ekranında kenar boşluğu/çoklu-etiket kılavuzlarını çizer (baskıdaki DrawMarginsx'ten ayrı — o PrintPageEventArgs alır, bu Graphics alır).</summary>
        Private Sub DrawDesignMargins(e As Graphics, ByRef SaA As Single, ByRef SuA As Single, Optional MarginsVisible As Boolean = True, Optional SeparatorVisible As Boolean = True)
            With mPrintDoc.DefaultPageSettings
                If .Landscape Then
                    MarginRect.X = .Margins.Top
                    MarginRect.Y = .Margins.Left
                    MarginRect.Width = .PaperSize.Height - (.Margins.Top + .Margins.Bottom)
                    MarginRect.Height = .PaperSize.Width - (.Margins.Left + .Margins.Right)
                Else
                    MarginRect.X = .Margins.Left
                    MarginRect.Y = .Margins.Top
                    MarginRect.Height = .PaperSize.Height - (.Margins.Top + .Margins.Bottom)
                    MarginRect.Width = .PaperSize.Width - (.Margins.Left + .Margins.Right)
                End If
                If MarginsVisible Then
                    Using MarginPen As New Pen(Color.Blue) With {.DashStyle = Drawing2D.DashStyle.Dash}
                        e.DrawRectangle(MarginPen, MarginRect)
                    End Using
                End If
            End With

            If CokluEtiket Then
                If SeparatorVisible Then AyracCiz(e, MarginRect)

                Dim D As HucreDuzeni = HucreHesapla(MarginRect)
                If EtiketSatırSayısı > 1 Then SaA = CSng(D.AdimY)
                If EtiketSutunSayısı > 1 Then SuA = CSng(D.AdimX)
            End If
        End Sub

        ' Tasarım ekranında barkodların yazıcıda çıkacak boyutta görünmesi için yazıcı çözünürlüğü.
        ' Sürücü sorgusu yavaş olabildiğinden yazıcı adı değişene kadar önbellekte tutulur. 0 = bilinmiyor.
        Private mDpiYazici As String = Nothing
        Private mDpi As Single = 0

        Private Function YaziciDpi() As Single
            Try
                Dim Ad As String = mPrintDoc.PrinterSettings.PrinterName
                If Ad <> mDpiYazici Then
                    mDpiYazici = Ad
                    mDpi = Math.Max(0, mPrintDoc.DefaultPageSettings.PrinterResolution.X)
                End If
            Catch ex As Exception
                mDpi = 0
            End Try
            Return mDpi
        End Function

        Private Sub DrawDesignGrid(g As Graphics)
            Dim GridPx As Single = mGridSizeMM * mm
            If GridPx <= 1 Then Exit Sub

            Using GridPen As New Pen(Color.FromArgb(60, Color.Gray))
                Dim gx As Single = MarginRect.Left
                While gx < MarginRect.Right
                    g.DrawLine(GridPen, gx, MarginRect.Top, gx, MarginRect.Bottom)
                    gx += GridPx
                End While
                Dim gy As Single = MarginRect.Top
                While gy < MarginRect.Bottom
                    g.DrawLine(GridPen, MarginRect.Left, gy, MarginRect.Right, gy)
                    gy += GridPx
                End While
            End Using
        End Sub

        ' Kılavuz çizgileri (ekran pikseli uzayında; zoom dönüşümü dışında çizilir, çizgi hep 1 piksel kalır).
        Private Sub KilavuzlariCiz(g As Graphics)
            Dim O As Point = TasarimOrijini()
            Using Kalem As New Pen(Color.FromArgb(0, 160, 220))
                For i As Integer = 0 To mDikeyKilavuzlar.Count - 1
                    If mKilavuzSuruk AndAlso mKilavuzDikey AndAlso i = mKilavuzIndex Then Continue For
                    Dim X As Single = (O.X + mDikeyKilavuzlar(i) * mm) * EkranOlcegi
                    g.DrawLine(Kalem, X, 0, X, mPBox.Height)
                Next
                For i As Integer = 0 To mYatayKilavuzlar.Count - 1
                    If mKilavuzSuruk AndAlso Not mKilavuzDikey AndAlso i = mKilavuzIndex Then Continue For
                    Dim Y As Single = (O.Y + mYatayKilavuzlar(i) * mm) * EkranOlcegi
                    g.DrawLine(Kalem, 0, Y, mPBox.Width, Y)
                Next

                If mKilavuzSuruk Then
                    Kalem.DashStyle = Drawing2D.DashStyle.Dash
                    If mKilavuzDikey Then
                        Dim X As Single = (O.X + mKilavuzKonum * mm) * EkranOlcegi
                        g.DrawLine(Kalem, X, 0, X, mPBox.Height)
                    Else
                        Dim Y As Single = (O.Y + mKilavuzKonum * mm) * EkranOlcegi
                        g.DrawLine(Kalem, 0, Y, mPBox.Width, Y)
                    End If
                End If
            End Using
        End Sub

        ' Cetvelde çentik ve yazı aralığı (mm): çentikler en az 4, yazılar en az 30 piksel aralıklı olur.
        Private Shared Sub CetvelAdimlari(PxMm As Single, ByRef Centik As Integer, ByRef Yazi As Integer)
            Centik = 1
            For Each A As Integer In {1, 2, 5, 10, 20, 50, 100}
                Centik = A
                If A * PxMm >= 4 Then Exit For
            Next
            Yazi = 10
            For Each A As Integer In {5, 10, 20, 50, 100, 200, 500}
                Yazi = A
                If A * PxMm >= 30 AndAlso A Mod Centik = 0 Then Exit For
            Next
        End Sub

        ' Üst ve sol kenara mm cetveli (ekran pikseli uzayında). 0 noktası kenar boşluğudur.
        Private Sub CetvelCiz(g As Graphics)
            Dim O As Point = TasarimOrijini()
            Dim PxMm As Single = mm * EkranOlcegi
            If PxMm <= 0 Then Exit Sub

            Dim Centik, Yazi As Integer
            CetvelAdimlari(PxMm, Centik, Yazi)

            Dim W As Integer = mPBox.Width
            Dim H As Integer = mPBox.Height
            Dim X0 As Single = O.X * EkranOlcegi
            Dim Y0 As Single = O.Y * EkranOlcegi

            Using Zemin As New SolidBrush(Color.FromArgb(235, 244, 244, 244)),
                  Kalem As New Pen(Color.DimGray),
                  YaziFirca As New SolidBrush(Color.DimGray),
                  F As New Font("Arial", 6.5F)

                g.FillRectangle(Zemin, 0, 0, W, CetvelPx)
                g.FillRectangle(Zemin, 0, 0, CetvelPx, H)
                g.DrawLine(Kalem, 0, CetvelPx, W, CetvelPx)
                g.DrawLine(Kalem, CetvelPx, 0, CetvelPx, H)

                ' Yatay cetvel
                Dim Ilk As Integer = CInt(Math.Ceiling((CetvelPx - X0) / PxMm / Centik)) * Centik
                Dim V As Integer = Ilk
                While X0 + V * PxMm <= W
                    Dim X As Single = X0 + V * PxMm
                    If V Mod Yazi = 0 Then
                        g.DrawLine(Kalem, X, 0, X, CetvelPx)
                        g.DrawString(V.ToString, F, YaziFirca, X + 1, 0)
                    ElseIf (V * 2) Mod Yazi = 0 Then
                        g.DrawLine(Kalem, X, CetvelPx - 8, X, CetvelPx)
                    Else
                        g.DrawLine(Kalem, X, CetvelPx - 4, X, CetvelPx)
                    End If
                    V += Centik
                End While

                ' Dikey cetvel
                Ilk = CInt(Math.Ceiling((CetvelPx - Y0) / PxMm / Centik)) * Centik
                V = Ilk
                While Y0 + V * PxMm <= H
                    Dim Y As Single = Y0 + V * PxMm
                    If V Mod Yazi = 0 Then
                        g.DrawLine(Kalem, 0, Y, CetvelPx, Y)
                        g.DrawString(V.ToString, F, YaziFirca, 0, Y + 1)
                    ElseIf (V * 2) Mod Yazi = 0 Then
                        g.DrawLine(Kalem, CetvelPx - 8, Y, CetvelPx, Y)
                    Else
                        g.DrawLine(Kalem, CetvelPx - 4, Y, CetvelPx, Y)
                    End If
                    V += Centik
                End While

                ' Köşe ve fare konumu işaretleri
                g.FillRectangle(Zemin, 0, 0, CetvelPx, CetvelPx)
                If mMouseEkran.X >= CetvelPx Then g.DrawLine(Pens.Red, mMouseEkran.X, 0, mMouseEkran.X, CetvelPx)
                If mMouseEkran.Y >= CetvelPx Then g.DrawLine(Pens.Red, 0, mMouseEkran.Y, CetvelPx, mMouseEkran.Y)
            End Using
        End Sub

        Private Sub mPBox_Paint(sender As Object, e As PaintEventArgs) Handles mPBox.Paint

            Dim ZoomState As Drawing2D.GraphicsState = e.Graphics.Save()
            ' Dünya birimi = 1/100 inç (baskı/önizleme ile aynı). Yalnızca ScaleTransform ile ölçeklemek
            ' kutuları büyütür ama punto cinsindeki yazıyı 96/100 oranında küçük bırakır; sonuç baskıdan farklı
            ' satır sığması olur. PageUnit=Inch + PageScale=0.01 yazıyı da baskıdaki oranla çizer.
            ' Piksel/birim = DPI × 0.01 × zoom = EkranOlcegi (boyutlandırma ve fare hesaplarıyla tutarlı).
            e.Graphics.PageUnit = GraphicsUnit.Inch
            e.Graphics.PageScale = 0.01F
            e.Graphics.ScaleTransform(mZoomFactor, mZoomFactor)

            Dim SaTmp, SuTmp As Single
            DrawDesignMargins(e.Graphics, SaTmp, SuTmp, True, True)
            If mShowDesignGrid Then DrawDesignGrid(e.Graphics)

            Try
                ' Tasarımda koşullu öğeler de görünür; veri yokken {ALAN} parçaları olduğu gibi kalır.
                EtiketHazirla(mOnizlemeSatiri, mOnizlemeNo, mOnizlemeToplam, 1, Tasarim:=True)

                Dim O As Point = TasarimOrijini()
                Dim SortedList = From x In List.Values.Cast(Of LabelItem)() Order By x.Sıra
                Dim Dpi As Single = YaziciDpi()
                For Each Itm As LabelItem In SortedList
                    Itm.Yazdır(e.Graphics, O.X, O.Y, Dpi)
                    If Itm.Selected Then Itm.DrawSelectionHandles(e.Graphics, O.X, O.Y)
                Next

                ' Etiket alanından taşan öğeler kırmızı kesik çerçeveyle işaretlenir (yalnızca ekran yardımcısı;
                ' baskı/önizleme/dışa aktarma bunu hiç çizmez).
                If mTasanlariIsaretle Then
                    ' Düz (kesiksiz) kalem: çok uzağa taşan öğelerde kesik çizgi, GDI+'ta saniyelerce sürüyordu.
                    ' Koordinatlar da makul bir aralığa kırpılır (görünür alanın çok ötesi çizilmez).
                    Const Sinir As Single = 20000.0F
                    Using TasmaKalem As New Pen(Color.Red, 1)
                        For Each Itm As LabelItem In SortedList
                            If SinirDisiMi(Itm) Then
                                Dim B As RectangleF = OgeSiniri(Itm)
                                B.Offset(O.X, O.Y)
                                B = RectangleF.Intersect(B, New RectangleF(-Sinir, -Sinir, 2 * Sinir, 2 * Sinir))
                                If B.Width > 0 AndAlso B.Height > 0 Then e.Graphics.DrawRectangle(TasmaKalem, B.X, B.Y, B.Width, B.Height)
                            End If
                        Next
                    End Using
                End If
            Catch ex As Exception
                ' Paint içinde modal kutu açılmaz (tekrar paint tetikler); yalnızca logla.
                LogError("Tasarım ekranı çizim hatası", ex)
            End Try

            If mPlacementDragging AndAlso mPlacementRect.Width > 0 AndAlso mPlacementRect.Height > 0 Then
                Using DashPen As New Pen(Color.DarkGreen) With {.DashStyle = Drawing2D.DashStyle.Dash}
                    e.Graphics.DrawRectangle(DashPen, mPlacementRect.X, mPlacementRect.Y, mPlacementRect.Width, mPlacementRect.Height)
                End Using
            End If

            If mMarqueeActive AndAlso mMarqueeRect.Width > 0 AndAlso mMarqueeRect.Height > 0 Then
                Using FillBrush As New SolidBrush(Color.FromArgb(60, 0, 120, 215))
                    e.Graphics.FillRectangle(FillBrush, mMarqueeRect)
                End Using
                Using BorderPen As New Pen(Color.FromArgb(0, 120, 215))
                    e.Graphics.DrawRectangle(BorderPen, mMarqueeRect.X, mMarqueeRect.Y, mMarqueeRect.Width, mMarqueeRect.Height)
                End Using
            End If

            e.Graphics.Restore(ZoomState)

            ' Kılavuz ve cetvel yalnızca ekran yardımcısıdır; PrintPage bunları hiç çizmez.
            If mShowGuides OrElse mKilavuzSuruk Then KilavuzlariCiz(e.Graphics)
            If mShowRulers Then CetvelCiz(e.Graphics)
        End Sub

        ' Noktaya (öğe uzayı, printer-unit) yakın kılavuzu bulur.
        Private Function KilavuzBul(P As PointF, Tolerans As Single, ByRef Dikey As Boolean, ByRef Index As Integer) As Boolean
            For i As Integer = 0 To mDikeyKilavuzlar.Count - 1
                If Math.Abs(mDikeyKilavuzlar(i) * mm - P.X) <= Tolerans Then
                    Dikey = True
                    Index = i
                    Return True
                End If
            Next
            For i As Integer = 0 To mYatayKilavuzlar.Count - 1
                If Math.Abs(mYatayKilavuzlar(i) * mm - P.Y) <= Tolerans Then
                    Dikey = False
                    Index = i
                    Return True
                End If
            Next
            Return False
        End Function

        ' Değeri (printer-unit) ızgaraya yaslar.
        Private Function IzgarayaYasla(Deger As Single) As Single
            Dim GridPx As Single = mGridSizeMM * mm
            If Not mSnapToGrid OrElse GridPx <= 1 Then Return Deger
            Return CSng(Math.Round(Deger / GridPx) * GridPx)
        End Function

        ' Aday kenarlardan biri bir kılavuza yakınsa, o kenarı kılavuza oturtacak kaydırmayı döner (yoksa 0).
        Private Function KilavuzKaydirmasi(Kilavuzlar As List(Of Single), ParamArray Kenarlar As Single()) As Single
            If Not mShowGuides Then Return 0
            Dim Tolerans As Single = YakalamaPx / EkranOlcegi
            Dim EnIyi As Single = 0
            Dim EnIyiUzaklik As Single = Single.MaxValue
            For Each K As Single In Kilavuzlar
                For Each Kenar As Single In Kenarlar
                    Dim Fark As Single = K * mm - Kenar
                    If Math.Abs(Fark) <= Tolerans AndAlso Math.Abs(Fark) < EnIyiUzaklik Then
                        EnIyi = Fark
                        EnIyiUzaklik = Math.Abs(Fark)
                    End If
                Next
            Next
            Return EnIyi
        End Function

        Private Sub DesignerMouseDown(sender As Object, e As MouseEventArgs)
            Dim O As Point = TasarimOrijini()
            Dim Loc As PointF = ToLogical(e.Location)
            Dim P As New PointF(Loc.X - O.X, Loc.Y - O.Y)
            Dim Tolerans As Single = YakalamaPx / EkranOlcegi
            Dim Sol As Boolean = (e.Button = MouseButtons.Left)

            If mPlacementType.HasValue Then
                mPlacementDragging = True
                mPlacementStart = Loc
                mPlacementRect = New RectangleF(Loc, SizeF.Empty)
                Exit Sub
            End If

            ' Cetvelden yeni kılavuz çek: üst cetvel yatay, sol cetvel dikey kılavuz verir.
            If Sol AndAlso mShowRulers AndAlso (e.X < CetvelPx OrElse e.Y < CetvelPx) Then
                mKilavuzSuruk = True
                mKilavuzIndex = -1
                mKilavuzDikey = (e.X < CetvelPx AndAlso e.Y >= CetvelPx)
                mKilavuzKonum = If(mKilavuzDikey, P.X, P.Y) / mm
                Exit Sub
            End If

            ' Önce seçili öğenin tutamağı: üstünde başka öğe olsa da boyutlandırma başlar.
            Dim Tutamak As LabelItem.PosSizableRect = LabelItem.PosSizableRect.None
            If Sol AndAlso Not IsNothing(mSelectedItm) AndAlso mSelectedItm.Selected AndAlso Not mSelectedItm.Locked Then
                Tutamak = mSelectedItm.GetNodeSelectable(Loc, O.X, O.Y)
            End If

            Dim Tiklanan As LabelItem = Nothing
            If Sol AndAlso Tutamak = LabelItem.PosSizableRect.None Then
                For Each Itm As LabelItem In From x In List.Values.Cast(Of LabelItem)() Order By x.Sıra Descending
                    If Itm.HitTest(P, Tolerans) Then
                        Tiklanan = Itm
                        Exit For
                    End If
                Next
            End If

            If Tiklanan IsNot Nothing Then
                ' Zaten seçili bir öğeye tıklamak çoklu seçimi bozmaz (birlikte sürüklenebilsin).
                If Not Shift AndAlso Not Tiklanan.Selected Then
                    For Each Other As LabelItem In List.Values
                        If Not Object.ReferenceEquals(Other, Tiklanan) Then Other.Selected = False
                    Next
                End If

                mSelectedItm = Tiklanan
                Tiklanan.Selected = True

                ' Aynı gruptaki kardeşler de birlikte seçilir
                If Tiklanan.GroupId <> 0 Then
                    For Each Sib As LabelItem In List.Values
                        If Sib.GroupId = Tiklanan.GroupId Then Sib.Selected = True
                    Next
                End If

                RaiseEvent SelectedItemChanged(mSelectedItm)
            End If

            If Tutamak <> LabelItem.PosSizableRect.None OrElse Tiklanan IsNot Nothing Then
                mIsClick = True
                nodeSelected = Tutamak
                mMove = (Tutamak = LabelItem.PosSizableRect.None)
                mDragStart = Loc

                ' Boyutlandırma yalnızca tutamağı tutulan öğeyi, taşıma kilitli olmayan tüm seçimi etkiler.
                If mMove Then
                    mDragItems = SelectedItems.Where(Function(i) Not i.Locked).ToArray()
                Else
                    mDragItems = {mSelectedItm}
                End If
                mDragBeforeRects = mDragItems.Select(Function(i) i.RectF).ToArray()
                mPBox.Refresh()

            ElseIf Sol Then
                ' Boş alan: kılavuz tutulduysa onu sürükle, değilse dikdörtgen seçim başlat.
                Dim KDikey As Boolean
                Dim KIndex As Integer
                If mShowGuides AndAlso KilavuzBul(P, Tolerans, KDikey, KIndex) Then
                    mKilavuzSuruk = True
                    mKilavuzDikey = KDikey
                    mKilavuzIndex = KIndex
                    mKilavuzKonum = If(KDikey, mDikeyKilavuzlar(KIndex), mYatayKilavuzlar(KIndex))
                    Exit Sub
                End If

                If Not Shift Then
                    For Each It As LabelItem In List.Values
                        It.Selected = False
                    Next
                End If
                mMarqueeActive = True
                mMarqueeStart = Loc
                mMarqueeRect = New RectangleF(Loc, SizeF.Empty)
            End If

            RaiseEvent MouseClickPoint(Point.Round(Loc))
        End Sub

        Private Sub DesignerMouseUp(sender As Object, e As MouseEventArgs)
            Dim O As Point = TasarimOrijini()

            If mKilavuzSuruk Then
                ' Cetvelin üstüne ya da ekranın dışına bırakılan kılavuz silinir.
                Dim Disarida As Boolean = Not mPBox.ClientRectangle.Contains(e.Location) OrElse
                                          (mShowRulers AndAlso If(mKilavuzDikey, e.X < CetvelPx, e.Y < CetvelPx))
                Dim Liste As List(Of Single) = If(mKilavuzDikey, mDikeyKilavuzlar, mYatayKilavuzlar)

                If mKilavuzIndex >= 0 AndAlso mKilavuzIndex < Liste.Count Then
                    If Disarida Then Liste.RemoveAt(mKilavuzIndex) Else Liste(mKilavuzIndex) = mKilavuzKonum
                ElseIf Not Disarida Then
                    Liste.Add(mKilavuzKonum)
                End If

                mKilavuzSuruk = False
                mKilavuzIndex = -1
                mPBox.Invalidate()
                Exit Sub
            End If

            If mPlacementType.HasValue Then
                Dim NewItm As New LabelItem(mPlacementType.Value)
                Dim FinalRect As RectangleF

                If mPlacementRect.Width >= 5 AndAlso mPlacementRect.Height >= 5 Then
                    FinalRect = New RectangleF(mPlacementRect.X - O.X, mPlacementRect.Y - O.Y, mPlacementRect.Width, mPlacementRect.Height)
                Else
                    Dim Def = DefaultRectFor(mPlacementType.Value, mPlacementVertical)
                    FinalRect = New RectangleF(mPlacementStart.X - O.X, mPlacementStart.Y - O.Y, Def.Width, Def.Height)
                End If

                ExecuteCommand(New AddItemCommand(Me, NewItm) With {.TargetRectF = FinalRect})

                For Each It As LabelItem In List.Values
                    It.Selected = Object.ReferenceEquals(It, NewItm)
                Next
                mSelectedItm = NewItm

                CancelPlacement()

                RaiseEvent ItemAdded(NewItm)
                mPBox.Invalidate()
                mIsClick = False
                mMove = False
                Exit Sub
            End If

            If mMarqueeActive Then
                Dim LogicalMarquee As New RectangleF(mMarqueeRect.X - O.X, mMarqueeRect.Y - O.Y, mMarqueeRect.Width, mMarqueeRect.Height)

                If LogicalMarquee.Width > 0 AndAlso LogicalMarquee.Height > 0 Then
                    For Each It As LabelItem In List.Values
                        If Not It.Gorunur Then Continue For ' gizli öğe kutu seçimine girmez
                        ' Sıfır kalınlıklı çizgiler de yakalansın.
                        Dim Sinir As RectangleF = RectangleF.Inflate(It.EffectiveRect, 0.5F, 0.5F)
                        If LogicalMarquee.IntersectsWith(Sinir) Then
                            It.Selected = Not It.Selected
                            If It.Selected Then mSelectedItm = It
                        End If
                    Next
                End If

                mMarqueeActive = False
                mMarqueeRect = RectangleF.Empty

                If Not IsNothing(mSelectedItm) Then RaiseEvent SelectedItemChanged(mSelectedItm)
                mPBox.Invalidate()
            End If

            ' Sürükleme (taşıma/boyutlandırma) tamamlandıysa Undo yığınına kaydet
            If Not IsNothing(mDragItems) AndAlso mDragItems.Length > 0 Then
                Dim AfterRects = mDragItems.Select(Function(i) i.RectF).ToArray()
                Dim Changed As Boolean = False
                For i = 0 To mDragItems.Length - 1
                    If AfterRects(i) <> mDragBeforeRects(i) Then
                        Changed = True
                        Exit For
                    End If
                Next
                If Changed Then PushUndo(New TransformCommand(Me, mDragItems, mDragBeforeRects, AfterRects))
            End If
            mDragItems = Nothing
            mDragBeforeRects = Nothing

            mIsClick = False
            mMove = False
            nodeSelected = LabelItem.PosSizableRect.None
        End Sub

        ' Taşıma: tüm öğeler sürükleme başındaki konumlarından aynı miktarda kayar. Yaslama, tıklanan öğeye
        ' göre hesaplanır; diğerleri onunla aynı kaydırmayı alır (aralarındaki mesafe bozulmaz).
        Private Sub TasimaUygula(d As PointF)
            Dim Ana As Integer = Math.Max(0, Array.IndexOf(mDragItems, mSelectedItm))
            Dim R0 As RectangleF = mDragBeforeRects(Ana)

            Dim Nx As Single = IzgarayaYasla(R0.X + d.X)
            Dim Ny As Single = IzgarayaYasla(R0.Y + d.Y)

            If mDragItems(Ana).RotationDeg = 0 Then
                Nx += KilavuzKaydirmasi(mDikeyKilavuzlar, Nx, Nx + R0.Width, Nx + R0.Width / 2)
                Ny += KilavuzKaydirmasi(mYatayKilavuzlar, Ny, Ny + R0.Height, Ny + R0.Height / 2)
            End If

            Dim dx As Single = Nx - R0.X
            Dim dy As Single = Ny - R0.Y
            For i As Integer = 0 To mDragItems.Length - 1
                Dim B As RectangleF = mDragBeforeRects(i)
                mDragItems(i).RectF = New RectangleF(B.X + dx, B.Y + dy, B.Width, B.Height)
            Next
        End Sub

        ' Boyutlandırma: tutulan kenar(lar) sürükleme başındaki dikdörtgenden hesaplanır.
        ' Döndürülmüş öğede fare hareketi öğenin kendi eksenlerine çevrilir.
        Private Sub BoyutlandirUygula(d As PointF)
            Dim Itm As LabelItem = mDragItems(0)
            Dim R0 As RectangleF = mDragBeforeRects(0)
            Dim Aci As Integer = Itm.RotationDeg
            Dim dl As PointF = If(Aci = 0, d, LabelItem.VektorDondur(d, -Aci))

            Dim L As Single = R0.Left
            Dim T As Single = R0.Top
            Dim R As Single = R0.Right
            Dim B As Single = R0.Bottom

            Dim SolK, SagK, UstK, AltK As Boolean
            Select Case nodeSelected
                Case LabelItem.PosSizableRect.LeftUp : SolK = True : UstK = True
                Case LabelItem.PosSizableRect.LeftMiddle : SolK = True
                Case LabelItem.PosSizableRect.LeftBottom : SolK = True : AltK = True
                Case LabelItem.PosSizableRect.BottomMiddle : AltK = True
                Case LabelItem.PosSizableRect.RightUp : SagK = True : UstK = True
                Case LabelItem.PosSizableRect.RightBottom : SagK = True : AltK = True
                Case LabelItem.PosSizableRect.RightMiddle : SagK = True
                Case LabelItem.PosSizableRect.UpMiddle : UstK = True
            End Select

            ' Yaslama yalnızca döndürülmemiş öğede anlamlıdır (kenarlar sayfa eksenlerine paralel).
            Dim Yasla As Boolean = (Aci = 0)
            If SolK Then
                L += dl.X
                If Yasla Then L = IzgarayaYasla(L) : L += KilavuzKaydirmasi(mDikeyKilavuzlar, L)
            End If
            If SagK Then
                R += dl.X
                If Yasla Then R = IzgarayaYasla(R) : R += KilavuzKaydirmasi(mDikeyKilavuzlar, R)
            End If
            If UstK Then
                T += dl.Y
                If Yasla Then T = IzgarayaYasla(T) : T += KilavuzKaydirmasi(mYatayKilavuzlar, T)
            End If
            If AltK Then
                B += dl.Y
                If Yasla Then B = IzgarayaYasla(B) : B += KilavuzKaydirmasi(mYatayKilavuzlar, B)
            End If

            ' Ters dönmeyi önle. Çizgi sıfır kalınlıklı olabilir; diğer öğeler en az 2 birim kalır.
            Dim EnAz As Single = If(Itm.Type = LabelItem.ItemType.Line, 0, 2)
            If SolK Then L = Math.Min(L, R - EnAz)
            If SagK Then R = Math.Max(R, L + EnAz)
            If UstK Then T = Math.Min(T, B - EnAz)
            If AltK Then B = Math.Max(B, T + EnAz)

            Dim Yeni As New RectangleF(L, T, R - L, B - T)

            If Aci <> 0 Then
                ' Öğe merkezi etrafında döndüğü için, boyut değişince karşı kenar ekranda kaymasın diye
                ' merkez kayması sayfa eksenlerine çevrilir.
                Dim Kayma As PointF = LabelItem.VektorDondur(
                    New PointF((Yeni.X + Yeni.Width / 2) - (R0.X + R0.Width / 2), (Yeni.Y + Yeni.Height / 2) - (R0.Y + R0.Height / 2)), Aci)
                Dim Cx As Single = R0.X + R0.Width / 2 + Kayma.X
                Dim Cy As Single = R0.Y + R0.Height / 2 + Kayma.Y
                Yeni = New RectangleF(Cx - Yeni.Width / 2, Cy - Yeni.Height / 2, Yeni.Width, Yeni.Height)
            End If

            Itm.RectF = Yeni
        End Sub

        Private Sub DesignerMouseMove(sender As Object, e As MouseEventArgs)

            Dim O As Point = TasarimOrijini()
            Dim Loc As PointF = ToLogical(e.Location)

            If mShowRulers Then
                ' Cetveldeki konum işaretleri için yalnızca şeritler yeniden çizilir.
                mMouseEkran = e.Location
                mPBox.Invalidate(New Rectangle(0, 0, mPBox.Width, CetvelPx + 1))
                mPBox.Invalidate(New Rectangle(0, 0, CetvelPx + 1, mPBox.Height))
            End If

            If mKilavuzSuruk Then
                mKilavuzKonum = If(mKilavuzDikey, Loc.X - O.X, Loc.Y - O.Y) / mm
                mPBox.Invalidate()
                UpdateMousePositionLabel(e)
                Exit Sub
            End If

            If mPlacementType.HasValue AndAlso mPlacementDragging Then
                mPlacementRect = New RectangleF(Math.Min(mPlacementStart.X, Loc.X), Math.Min(mPlacementStart.Y, Loc.Y),
                                                Math.Abs(Loc.X - mPlacementStart.X), Math.Abs(Loc.Y - mPlacementStart.Y))
                mPBox.Invalidate()
                UpdateMousePositionLabel(e)
                Exit Sub
            End If

            If mMarqueeActive Then
                mMarqueeRect = New RectangleF(Math.Min(mMarqueeStart.X, Loc.X), Math.Min(mMarqueeStart.Y, Loc.Y),
                                              Math.Abs(Loc.X - mMarqueeStart.X), Math.Abs(Loc.Y - mMarqueeStart.Y))
                mPBox.Invalidate()
                UpdateMousePositionLabel(e)
                Exit Sub
            End If

            If e.Button = MouseButtons.Left AndAlso mIsClick AndAlso Not IsNothing(mDragItems) AndAlso mDragItems.Length > 0 Then
                Dim d As New PointF(Loc.X - mDragStart.X, Loc.Y - mDragStart.Y)
                If nodeSelected <> LabelItem.PosSizableRect.None Then
                    BoyutlandirUygula(d)
                ElseIf mMove Then
                    TasimaUygula(d)
                End If
                mPBox.Invalidate()
            ElseIf e.Button = MouseButtons.None Then
                ImlecGuncelle(Loc, e.Location)
            End If

            UpdateMousePositionLabel(e)
        End Sub

        Private Sub UpdateMousePositionLabel(e As MouseEventArgs)
            Try
                CallByName(mMousePositionObject, "Text", CallType.Set, "X:" & e.X & " - Y:" & e.Y) ' geç bağlama: Label, ToolStripStatusLabel vb.
            Catch ex As Exception
            End Try
        End Sub

        Private Sub DesignerDoubleClick(sender As Object, e As MouseEventArgs)
            Dim Loc As PointF = ToLogical(e.Location)
            Dim O As Point = TasarimOrijini()
            Dim SortedList = From x In List.Values.Cast(Of LabelItem)() Order By x.Sıra Descending

            For Each Itm As LabelItem In SortedList
                If Itm.HitTest(New PointF(Loc.X - O.X, Loc.Y - O.Y), YakalamaPx / EkranOlcegi) Then
                    mSelectedItm = Itm
                    Itm.Selected = True

                    RaiseEvent SelectedItemChanged(mSelectedItm)

                    Dim ScreenRect As New Rectangle(
                        CInt((Itm.Rect.X + O.X) * EkranOlcegi),
                        CInt((Itm.Rect.Y + O.Y) * EkranOlcegi),
                        CInt(Itm.Rect.Width * EkranOlcegi),
                        CInt(Itm.Rect.Height * EkranOlcegi))
                    RaiseEvent RequestInlineEdit(Itm, ScreenRect)

                    mPBox.Refresh()
                    Exit For
                End If
            Next
        End Sub

        ' Fare boştayken (tuş basılı değil) imleci altındaki şeye göre ayarlar.
        Private Sub ImlecGuncelle(Loc As PointF, Ekran As Point)
            If mPlacementType.HasValue Then Exit Sub   ' yerleştirme imleci (artı) korunur
            Dim O As Point = TasarimOrijini()

            If Not IsNothing(mSelectedItm) AndAlso mSelectedItm.Selected AndAlso Not mSelectedItm.Locked Then
                Dim Tutamak = mSelectedItm.GetNodeSelectable(Loc, O.X, O.Y)
                If Tutamak <> LabelItem.PosSizableRect.None Then
                    mPBox.Cursor = GetCursor(Tutamak)
                    Exit Sub
                End If
            End If

            Dim KDikey As Boolean
            Dim KIndex As Integer
            If mShowGuides AndAlso Not (mShowRulers AndAlso (Ekran.X < CetvelPx OrElse Ekran.Y < CetvelPx)) AndAlso
               KilavuzBul(New PointF(Loc.X - O.X, Loc.Y - O.Y), YakalamaPx / EkranOlcegi, KDikey, KIndex) Then
                mPBox.Cursor = If(KDikey, Cursors.VSplit, Cursors.HSplit)
            Else
                mPBox.Cursor = Cursors.Default
            End If
        End Sub

        Private Function GetCursor(p As LabelItem.PosSizableRect) As Cursor
            Select Case p
                Case LabelItem.PosSizableRect.LeftUp
                    Return Cursors.SizeNWSE
                Case LabelItem.PosSizableRect.LeftMiddle
                    Return Cursors.SizeWE
                Case LabelItem.PosSizableRect.LeftBottom
                    Return Cursors.SizeNESW
                Case LabelItem.PosSizableRect.BottomMiddle
                    Return Cursors.SizeNS
                Case LabelItem.PosSizableRect.RightUp
                    Return Cursors.SizeNESW
                Case LabelItem.PosSizableRect.RightBottom
                    Return Cursors.SizeNWSE
                Case LabelItem.PosSizableRect.RightMiddle
                    Return Cursors.SizeWE
                Case LabelItem.PosSizableRect.UpMiddle
                    Return Cursors.SizeNS
                Case Else
                    Return Cursors.[Default]
            End Select
        End Function

#End Region

    End Class
End Class
