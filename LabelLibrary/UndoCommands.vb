Imports System.Xml
Imports System.Drawing.Printing
Imports System.Data
Imports System.ComponentModel
Imports System.IO
Imports System.Drawing
Imports System.Windows.Forms

' Tasarım ekranı geri al / ileri al komutları.
Partial Public Class LabelProject

#Region "Undo/Redo Komutları (Faz A)"

    ''' <summary>Tasarım ekranındaki geri al/ileri al altyapısı. Her komut kendi Execute/Undo mantığını bilir;
    ''' Label yalnızca bir Stack(Of IUndoableCommand) tutar.</summary>
    Public Interface IUndoableCommand
        Sub Execute()
        Sub Undo()
    End Interface

    ''' <summary>Birden çok komutu tek bir Undo/Redo adımı gibi gruplar (örn. çoklu silme).</summary>
    Public Class CompositeCommand
        Implements IUndoableCommand

        Private ReadOnly Commands As IUndoableCommand()

        Public Sub New(Commands As IUndoableCommand())
            Me.Commands = Commands
        End Sub

        Public Sub Execute() Implements IUndoableCommand.Execute
            For Each Cmd In Commands
                Cmd.Execute()
            Next
        End Sub

        Public Sub Undo() Implements IUndoableCommand.Undo
            For i = Commands.Length - 1 To 0 Step -1
                Commands(i).Undo()
            Next
        End Sub
    End Class

    ''' <summary>Yeni öğe ekleme. İlk Execute() gerçek Add() (isim ekleme sırasında zaten Ad verilmiş olur);
    ''' sonraki Redo'larda ReinsertItem kullanılır (isim tekrar üretilmez).</summary>
    Public Class AddItemCommand
        Implements IUndoableCommand

        Private ReadOnly Target As Label
        Private ReadOnly Item As LabelItem
        Private ReadOnly TargetRect As Rectangle?
        Private HasRunOnce As Boolean = False

        ''' <summary>Yuvarlamasız hedef konum (verilmişse TargetRect yerine kullanılır).</summary>
        Public Property TargetRectF As RectangleF?

        Public Sub New(Target As Label, Item As LabelItem, Optional TargetRect As Rectangle? = Nothing)
            Me.Target = Target
            Me.Item = Item
            Me.TargetRect = TargetRect
        End Sub

        Public Sub Execute() Implements IUndoableCommand.Execute
            If Not HasRunOnce Then
                Target.Add(Item)
                If TargetRectF.HasValue Then
                    Item.RectF = TargetRectF.Value
                ElseIf TargetRect.HasValue Then
                    Item.Rect = TargetRect.Value
                End If
                HasRunOnce = True
            Else
                Target.ReinsertItem(Item)
            End If
        End Sub

        Public Sub Undo() Implements IUndoableCommand.Undo
            Target.Remove(Item.Name)
        End Sub
    End Class

    ''' <summary>Öğe silme. Undo'da orijinal Sıra (z-order) değeriyle geri eklenir.</summary>
    Public Class RemoveItemCommand
        Implements IUndoableCommand

        Private ReadOnly Target As Label
        Private ReadOnly Item As LabelItem
        Private ReadOnly OriginalSira As Integer

        Public Sub New(Target As Label, Item As LabelItem)
            Me.Target = Target
            Me.Item = Item
            Me.OriginalSira = Item.Sıra
        End Sub

        Public Sub Execute() Implements IUndoableCommand.Execute
            Target.Remove(Item.Name)
        End Sub

        Public Sub Undo() Implements IUndoableCommand.Undo
            Target.ReinsertItem(Item)
            Item.Sıra = OriginalSira
        End Sub
    End Class

    ''' <summary>Bir veya birden çok öğenin Rect'ini (taşıma/boyutlandırma/hizalama/dağıtma) değiştirir.</summary>
    Public Class TransformCommand
        Implements IUndoableCommand

        Private ReadOnly Target As Label
        Private ReadOnly Items As LabelItem()
        Private ReadOnly Before As RectangleF()
        Private ReadOnly After As RectangleF()

        Public Sub New(Target As Label, Items As LabelItem(), Before As Rectangle(), After As Rectangle())
            Me.New(Target, Items,
                   Before.Select(Function(r) CType(r, RectangleF)).ToArray(),
                   After.Select(Function(r) CType(r, RectangleF)).ToArray())
        End Sub

        ''' <summary>Yuvarlamasız sürüm: geri al, öğeyi tam olarak eski mm değerlerine döndürür.</summary>
        Public Sub New(Target As Label, Items As LabelItem(), Before As RectangleF(), After As RectangleF())
            Me.Target = Target
            Me.Items = Items
            Me.Before = Before
            Me.After = After
        End Sub

        Public Sub Execute() Implements IUndoableCommand.Execute
            For i = 0 To Items.Length - 1
                Items(i).RectF = After(i)
            Next
            Target.RefResh()
        End Sub

        Public Sub Undo() Implements IUndoableCommand.Undo
            For i = 0 To Items.Length - 1
                Items(i).RectF = Before(i)
            Next
            Target.RefResh()
        End Sub
    End Class

    ''' <summary>Yapıştırma: birden çok öğeyi belirli hedef Rect'lerle ekler.</summary>
    Public Class PasteCommand
        Implements IUndoableCommand

        Private ReadOnly Target As Label
        Private ReadOnly Items As LabelItem()
        Private ReadOnly Rects As RectangleF()
        Private HasRunOnce As Boolean = False

        Public Sub New(Target As Label, Items As LabelItem(), Rects As Rectangle())
            Me.New(Target, Items, Rects.Select(Function(r) CType(r, RectangleF)).ToArray())
        End Sub

        Public Sub New(Target As Label, Items As LabelItem(), Rects As RectangleF())
            Me.Target = Target
            Me.Items = Items
            Me.Rects = Rects
        End Sub

        Public Sub Execute() Implements IUndoableCommand.Execute
            For i = 0 To Items.Length - 1
                If HasRunOnce Then
                    Target.ReinsertItem(Items(i))
                    Items(i).RectF = Rects(i)
                Else
                    Target.Add(Items(i))
                    Items(i).RectF = Rects(i)
                End If
            Next
            HasRunOnce = True
            Target.RefResh()
        End Sub

        Public Sub Undo() Implements IUndoableCommand.Undo
            For Each It In Items
                Target.Remove(It.Name)
            Next
            Target.RefResh()
        End Sub
    End Class

    ''' <summary>PropertyGrid üzerinden yapılan tek-özellik değişikliğini (tek veya çoklu seçim) geri alınabilir yapar.</summary>
    Public Class PropertyChangeCommand
        Implements IUndoableCommand

        Private ReadOnly Target As Label
        Private ReadOnly Objects As Object()
        Private ReadOnly PropName As String
        Private ReadOnly OldValue As Object
        Private ReadOnly NewValues As Object()

        Public Sub New(Target As Label, Objects As Object(), PropName As String, OldValue As Object, NewValues As Object())
            Me.Target = Target
            Me.Objects = Objects
            Me.PropName = PropName
            Me.OldValue = OldValue
            Me.NewValues = NewValues
        End Sub

        Public Sub Execute() Implements IUndoableCommand.Execute
            For i = 0 To Objects.Length - 1
                Objects(i).GetType().GetProperty(PropName).SetValue(Objects(i), NewValues(i))
            Next
            Target.RefResh()
        End Sub

        Public Sub Undo() Implements IUndoableCommand.Undo
            For Each Obj In Objects
                Obj.GetType().GetProperty(PropName).SetValue(Obj, OldValue)
            Next
            Target.RefResh()
        End Sub
    End Class

    ''' <summary>Öğeyi yeniden adlandırır; diğer öğelerdeki başvuruları birlikte günceller ve geri alır.</summary>
    Public Class RenameCommand
        Implements IUndoableCommand

        Private ReadOnly Target As Label
        Private ReadOnly Item As LabelItem
        Private ReadOnly OldName As String
        Private ReadOnly NewName As String
        Private Degisen As List(Of Tuple(Of LabelItem, String, String))

        Public Sub New(Target As Label, Item As LabelItem, NewName As String)
            Me.Target = Target
            Me.Item = Item
            Me.OldName = Item.Name
            Me.NewName = NewName
        End Sub

        Public Sub Execute() Implements IUndoableCommand.Execute
            Degisen = Target.RenameCore(Item, OldName, NewName)
        End Sub

        Public Sub Undo() Implements IUndoableCommand.Undo
            Target.RenameGeriAl(Item, OldName, NewName, If(Degisen, New List(Of Tuple(Of LabelItem, String, String))))
        End Sub
    End Class

#End Region

End Class
