Imports System.Xml
Imports System.Drawing.Printing
Imports System.Data
Imports System.ComponentModel
Imports System.IO
Imports System.Drawing
Imports System.Windows.Forms

' Label: XML / JSON şablon okuma-yazma ve kağıt ayarlarının kayıt defterinde saklanması.
Partial Public Class LabelProject
    Partial Public Class Label

#Region " XML / JSON Oku - Yaz"

        ''' <summary>Bu sürümün yazdığı şablon biçimi. 1 = sürüm özniteliği olmayan eski dosyalar.
        ''' Biçime, eski sürümlerin yanlış yorumlayacağı bir şey eklendiğinde artırılır.</summary>
        Public Const SablonSurumu As Integer = 3

        ''' <summary>Yazılacak biçim sürümü. 3 yalnızca sürüm 2'ye kadar bilen kütüphanelerin yanlış yorumlayacağı bir şey
        ''' varsa yazılır (gizlenmiş öğe: eski sürüm basardı; opaklık: eski sürüm tam opak çizerdi). Aksi halde 2:
        ''' eski kütüphaneler yeni dosyaları uyarısız okumaya devam eder.</summary>
        Private Function GerekenSurum() As Integer
            For Each Itm As LabelItem In List.Values
                If Not Itm.Gorunur OrElse Itm.Opaklik < 100 Then Return 3
            Next
            Return 2
        End Function

        ''' <summary>Son okunan şablonun biçim sürümü.</summary>
        Public ReadOnly Property OkunanSablonSurumu As Integer
            Get
                Return mOkunanSurum
            End Get
        End Property

        Private mOkunanSurum As Integer = SablonSurumu

        Private Sub KlasoruHatirla(File As String)
            Try
                SablonKlasoru = IO.Path.GetDirectoryName(IO.Path.GetFullPath(File))
            Catch ex As Exception
                SablonKlasoru = ""
            End Try
        End Sub

        Public Sub WriteXML(File As String)
            Dim settings As New XmlWriterSettings()
            settings.Indent = True
            KlasoruHatirla(File)
            Try
                Using XmlWrt As XmlWriter = XmlWriter.Create(File, settings)
                    XMLWrite(XmlWrt)
                End Using
                _notifier.Notify(File & " XML Dosyası Kaydedildi", "Dosya Kayıt", MessageBoxIcon.Information)
            Catch ex As Exception
                HandleError("XML Write Error: " & ex.Message, ex)
            End Try
        End Sub

        ''' <summary>Geriye dönük uyumluluk: XML içeriğini String olarak döndürür.</summary>
        Public Function WriteXMLToString() As String
            Dim STR As String = vbNullString
            Dim settings As New XmlWriterSettings()
            settings.Indent = True
            Try
                Dim StrWriter As New System.Text.StringBuilder
                Using XmlWrt As XmlWriter = XmlWriter.Create(StrWriter, settings)
                    XMLWrite(XmlWrt)
                    STR = StrWriter.ToString
                End Using
            Catch ex As Exception
                HandleError("XML Write Error", ex)
            End Try
            Return STR
        End Function

        Private Sub XMLWrite(XmlWrt As XmlWriter)
            Dim ColorConv As New ColorConverter
            With XmlWrt
                .WriteStartDocument()
                .WriteComment(Açıklama)

                .WriteStartElement("Etiket")
                .WriteAttributeString("Surum", GerekenSurum().ToString(Inv))

                ' Açıklama/sürüm kesin değerleriyle (yorum satırı "--" içeren metni bozabilir); eski dosyalar yorumdan okunur.
                .WriteStartElement("Bilgi")
                .WriteAttributeString("Aciklama", If(Açıklama, ""))
                .WriteAttributeString("TasarimSurumu", If(TasarimSurumu, ""))
                .WriteEndElement() 'Bilgi

                .WriteStartElement("PageSettings")
                With PrintDoc.DefaultPageSettings
                    XmlWrt.WriteAttributeString("PaperName", .PaperSize.PaperName)
                    XmlWrt.WriteAttributeString("PaperKind", .PaperSize.Kind.ToString)
                    XmlWrt.WriteAttributeString("PaperHeight", .PaperSize.Height.ToString)
                    XmlWrt.WriteAttributeString("PaperWidth", .PaperSize.Width.ToString)
                    XmlWrt.WriteAttributeString("PaperRawKind", .PaperSize.RawKind.ToString)
                    XmlWrt.WriteAttributeString("TopMargin", .Margins.Top.ToString)
                    XmlWrt.WriteAttributeString("BottomMargin", .Margins.Bottom.ToString)
                    XmlWrt.WriteAttributeString("LeftMargin", .Margins.Left.ToString)
                    XmlWrt.WriteAttributeString("RightMargin", .Margins.Right.ToString)
                    XmlWrt.WriteAttributeString("Landscape", .Landscape.ToString)
                End With
                .WriteEndElement() 'PageSettings

                .WriteStartElement("Data")
                .WriteAttributeString("DSN", DSNName)
                .WriteAttributeString("SQL", SQLString)
                .WriteEndElement()  'Data

                .WriteStartElement("Parametre")
                For Each Rw As DataRow In ParameterTable.Rows
                    .WriteStartElement("ParametreItem")
                    .WriteAttributeString("P_Name", CStr(Rw("PName")))
                    .WriteAttributeString("P_Value", CStr(Rw("PValue")))
                    .WriteEndElement() 'ParametreItem
                Next
                .WriteEndElement()  'Parametre

                If AramaGirdileri.Count > 0 OrElse Not String.IsNullOrWhiteSpace(AramaSQL) Then
                    .WriteStartElement("Arama")
                    .WriteAttributeString("DSN", If(AramaDSN, ""))
                    .WriteAttributeString("SQL", If(AramaSQL, ""))
                    For Each G As AramaGirdisi In AramaGirdileri
                        .WriteStartElement("Girdi")
                        .WriteAttributeString("Ad", G.Ad)
                        .WriteAttributeString("Etiket", G.Etiket)
                        .WriteAttributeString("Tip", G.Tip)
                        .WriteAttributeString("Zorunlu", G.Zorunlu.ToString)
                        .WriteEndElement()  'Girdi
                    Next
                    .WriteEndElement()  'Arama
                End If

                .WriteStartElement("EtiketYerleşim")
                .WriteAttributeString("ÇokluEtiket", CokluEtiket.ToString)
                .WriteAttributeString("SatırSayısı", CStr(EtiketSatırSayısı))
                .WriteAttributeString("SutunSayısı", CStr(EtiketSutunSayısı))
                .WriteAttributeString("YatayBosluk", EtiketYatayBosluk.ToString(Inv))
                .WriteAttributeString("DikeyBosluk", EtiketDikeyBosluk.ToString(Inv))
                .WriteAttributeString("AdetAlanı", AdetAlani)
                .WriteEndElement() 'EtiketYerleşim

                .WriteStartElement("Degiskenler")
                .WriteAttributeString("SayacBaslangic", SayacBaslangic.ToString(Inv))
                .WriteAttributeString("SayacArtis", SayacArtis.ToString(Inv))
                .WriteEndElement() 'Degiskenler

                If mDikeyKilavuzlar.Count + mYatayKilavuzlar.Count > 0 Then
                    .WriteStartElement("Kilavuzlar")
                    For Each K As Single In mDikeyKilavuzlar
                        .WriteStartElement("Kilavuz")
                        .WriteAttributeString("Dikey", "True")
                        .WriteAttributeString("Konum", K.ToString(Inv))
                        .WriteEndElement()
                    Next
                    For Each K As Single In mYatayKilavuzlar
                        .WriteStartElement("Kilavuz")
                        .WriteAttributeString("Dikey", "False")
                        .WriteAttributeString("Konum", K.ToString(Inv))
                        .WriteEndElement()
                    Next
                    .WriteEndElement() 'Kilavuzlar
                End If

                .WriteStartElement("LabelElements")
                For Each Itm As LabelItem In List.Values
                    .WriteStartElement("Item")

                    .WriteAttributeString("Name", Itm.Name)
                    .WriteAttributeString("Text", Itm.Text)
                    .WriteAttributeString("Type", Itm.Type.ToString)
                    ' Ondalıklar InvariantCulture ile yazılır; dosya farklı bölge ayarlı makinede de doğru okunur.
                    .WriteAttributeString("x1", Itm.x1.ToString(Inv))
                    .WriteAttributeString("y1", Itm.y1.ToString(Inv))
                    .WriteAttributeString("Width", Itm.Width.ToString(Inv))
                    .WriteAttributeString("Height", Itm.Height.ToString(Inv))
                    .WriteAttributeString("BarcodePrefix", Itm.BarcodePrefixChar)
                    .WriteAttributeString("BarcodeType", Itm.BarcodeType.ToString)
                    .WriteAttributeString("BarcodeText", Itm.BarcodeText.ToString)
                    .WriteAttributeString("TextAlign", Itm.TextAlign.ToString)
                    .WriteAttributeString("LineColor", ColorConv.ConvertToString(Itm.LineColor))
                    .WriteAttributeString("LineWidth", Itm.LineWidth.ToString(Inv))
                    .WriteAttributeString("DataField", Itm.DataField)
                    .WriteAttributeString("BarkodVeriAlanı", Itm.BarkodVeriAlanı)
                    .WriteAttributeString("RefAlanListesi", Itm.RefAlanListesi)
                    .WriteAttributeString("Sıra", Itm.Sıra.ToString)
                    .WriteAttributeString("GroupId", Itm.GroupId.ToString)
                    .WriteAttributeString("Locked", Itm.Locked.ToString)
                    .WriteAttributeString("Gorunur", Itm.Gorunur.ToString)
                    .WriteAttributeString("Opacity", Itm.Opaklik.ToString(Inv))
                    .WriteAttributeString("RotationDeg", Itm.RotationDeg.ToString)
                    .WriteAttributeString("WordWrap", Itm.WordWrap.ToString)
                    .WriteAttributeString("AutoShrink", Itm.AutoShrink.ToString)
                    .WriteAttributeString("DataFormat", Itm.DataFormat)
                    .WriteAttributeString("Ifade", Itm.Ifade)
                    .WriteAttributeString("GorunurlukKosulu", Itm.GorunurlukKosulu)
                    .WriteAttributeString("FillColor", ColorConv.ConvertToInvariantString(Itm.FillColor))
                    .WriteAttributeString("CornerRadius", Itm.CornerRadius.ToString(Inv))
                    .WriteAttributeString("ImageFile", Itm.ImageFile)
                    .WriteAttributeString("ImageSizeMode", Itm.ImageSizeMode.ToString)

                    .WriteStartElement("Font")
                    .WriteAttributeString("FontName", Itm.MyFont.Name)
                    .WriteAttributeString("Size", Itm.MyFont.Size.ToString(Inv))
                    .WriteAttributeString("Bold", Itm.MyFont.Bold.ToString)
                    .WriteAttributeString("Italic", Itm.MyFont.Italic.ToString)
                    .WriteAttributeString("ForeColor", ColorConv.ConvertToString(Itm.ForeColor))
                    .WriteAttributeString("BackColor", ColorConv.ConvertToString(Itm.BackColor))
                    .WriteAttributeString("Underline", Itm.Underline.ToString())
                    .WriteEndElement() 'Font

                    '********** resim kaydet
                    If Not IsNothing(Itm.Image) Then
                        Dim bmp As Image = Itm.Image
                        Using MS As New MemoryStream
                            ' PNG kayıpsızdır ve BMP'ye göre çok daha küçük dosya üretir; okuma tarafı biçimden bağımsızdır.
                            bmp.Save(MS, Drawing.Imaging.ImageFormat.Png)
                            Dim Bytes() As Byte = MS.ToArray
                            .WriteStartElement("Resim")
                            .WriteBase64(Bytes, 0, Bytes.Length)
                            .WriteEndElement()  'Resim
                        End Using
                    End If

                    .WriteEndElement() 'Item
                Next

                .WriteEndElement() 'LabelElements

                .WriteEndElement() 'Etiket

                .WriteEndDocument()
                .Flush()
                .Close()
            End With
        End Sub

        Public Sub ReadXML(File As String)
            Dim XR As XmlTextReader = Nothing
            Try
                If (IO.File.Exists(File)) Then
                    XR = New XmlTextReader(File)
                    Me.Clear()
                    KlasoruHatirla(File)
                    XMLTextRead(XR)
                Else
                    _notifier.Notify("The filename you selected was not found.", "XML Read Error", MessageBoxIcon.Warning)
                End If
            Catch ex As Exception
                HandleError("XML Read Error: " & ex.Message & " - " & If(XR IsNot Nothing, XR.Name, ""), ex)
                Me.Clear()
            Finally
                ' Okuyucu kapatılmazsa dosya kilitli kalır
                If XR IsNot Nothing Then XR.Close()
            End Try
        End Sub

        ''' <summary>Geriye dönük uyumluluk: XML içeriğini String'den okur.</summary>
        Public Sub ReadXMLFromStr(XMLStr As String)
            Me.Clear()
            SablonKlasoru = ""      ' dize bir dosyadan gelmiyor: göreli resim yolları çalışma klasörüne göre çözülür
            Try
                Using XR As New XmlTextReader(New StringReader(XMLStr))
                    XMLTextRead(XR)
                End Using
            Catch ex As Exception
                HandleError("XML Read Error", ex)
                Me.Clear()
            End Try
        End Sub

        Private Sub XMLTextRead(XR As XmlTextReader)
            Dim LblItm As LabelItem = Nothing

            ' Önceki şablondan kalan durum yenisine karışmasın: dosyada bulunmayan ayarlar varsayılana döner.
            ParameterTable.Rows.Clear()
            AramaDSN = ""
            AramaSQL = ""
            AramaGirdileri.Clear()
            mOkunanSurum = 1
            CokluEtiket = False
            EtiketSatırSayısı = 1
            EtiketSutunSayısı = 1
            EtiketYatayBosluk = 0
            EtiketDikeyBosluk = 0
            AdetAlani = ""
            SayacBaslangic = 1
            SayacArtis = 1
            mOnizlemeSatiri = Nothing

            While XR.Read()
                Select Case XR.NodeType
                    Case XmlNodeType.XmlDeclaration
                    Case XmlNodeType.Whitespace

                    Case XmlNodeType.Comment
                        Açıklama = XR.Value

                    Case XmlNodeType.Element

                        Select Case XR.Name
                            Case "Etiket"
                                Dim SurumStr As String = XR.GetAttribute("Surum")
                                Dim SurumNo As Integer
                                If SurumStr IsNot Nothing AndAlso Integer.TryParse(SurumStr, SurumNo) AndAlso SurumNo > 0 Then mOkunanSurum = SurumNo
                                If mOkunanSurum > SablonSurumu Then
                                    _notifier.Notify("Şablon daha yeni bir kütüphane sürümüyle kaydedilmiş (biçim " & mOkunanSurum &
                                                     ", bu sürüm " & SablonSurumu & "). Tanınmayan özellikler yok sayılır.",
                                                     "Şablon Sürümü", MessageBoxIcon.Warning)
                                End If

                            Case "Bilgi"
                                If XR.HasAttributes Then
                                    Dim Ac As String = XR.GetAttribute("Aciklama")
                                    If Ac IsNot Nothing Then Açıklama = Ac
                                    TasarimSurumu = If(XR.GetAttribute("TasarimSurumu"), "")
                                End If

                            Case "PageSettings"
                                ReadPaperInfo(XR)

                            Case "Data"
                                If XR.HasAttributes Then
                                    While XR.MoveToNextAttribute
                                        Select Case XR.Name
                                            Case "DSN"
                                                DSNName = XR.Value
                                            Case "SQL"
                                                SQLString = XR.Value
                                        End Select
                                    End While
                                End If

                            Case "Arama"
                                AramaDSN = If(XR.GetAttribute("DSN"), "")
                                AramaSQL = If(XR.GetAttribute("SQL"), "")

                            Case "Girdi"
                                Dim G As New AramaGirdisi With {
                                    .Ad = If(XR.GetAttribute("Ad"), ""),
                                    .Etiket = If(XR.GetAttribute("Etiket"), ""),
                                    .Tip = If(XR.GetAttribute("Tip"), "Metin")
                                }
                                Dim Z As Boolean = True
                                If Boolean.TryParse(XR.GetAttribute("Zorunlu"), Z) Then G.Zorunlu = Z
                                If G.Ad <> "" Then
                                    If G.Etiket = "" Then G.Etiket = G.Ad
                                    AramaGirdileri.Add(G)
                                End If

                            Case "ParametreItem"
                                If XR.HasAttributes Then
                                    Dim PN As String = ""
                                    Dim PV As String = ""
                                    While XR.MoveToNextAttribute
                                        Select Case XR.Name
                                            Case "P_Name"
                                                PN = XR.Value
                                            Case "P_Value"
                                                PV = XR.Value
                                        End Select
                                    End While
                                    ParameterTable.Rows.Add(PN, PV)
                                End If

                            Case "EtiketYerleşim"
                                If XR.HasAttributes Then
                                    While XR.MoveToNextAttribute
                                        Select Case XR.Name
                                            Case "ÇokluEtiket"
                                                Boolean.TryParse(XR.Value, CokluEtiket)
                                            Case "SatırSayısı"
                                                Integer.TryParse(XR.Value, EtiketSatırSayısı)
                                            Case "SutunSayısı"
                                                Integer.TryParse(XR.Value, EtiketSutunSayısı)
                                            Case "YatayBosluk"
                                                Dim V As Single
                                                If TryParseSingle(XR.Value, V) Then EtiketYatayBosluk = V
                                            Case "DikeyBosluk"
                                                Dim V As Single
                                                If TryParseSingle(XR.Value, V) Then EtiketDikeyBosluk = V
                                            Case "AdetAlanı"
                                                AdetAlani = XR.Value
                                        End Select
                                    End While
                                End If

                            Case "Degiskenler"
                                Dim Sayi As Long
                                If Long.TryParse(XR.GetAttribute("SayacBaslangic"), Globalization.NumberStyles.Integer, Inv, Sayi) Then SayacBaslangic = Sayi
                                If Long.TryParse(XR.GetAttribute("SayacArtis"), Globalization.NumberStyles.Integer, Inv, Sayi) Then SayacArtis = Sayi

                            Case "Kilavuz"
                                Dim Konum As Single
                                Dim Dikey As Boolean
                                If TryParseSingle(XR.GetAttribute("Konum"), Konum) AndAlso Boolean.TryParse(XR.GetAttribute("Dikey"), Dikey) Then
                                    If Dikey Then mDikeyKilavuzlar.Add(Konum) Else mYatayKilavuzlar.Add(Konum)
                                End If

                            Case "LabelElements"

                            Case "Item"
                                LblItm = ReadLabelItmFromXml(XR)
                                LblItm.Owner = Me
                                List.Add(LblItm.Name, LblItm)

                            Case "Font"
                                If Not IsNothing(LblItm) Then
                                    LblItm.MyFont = ReadFontXml(XR)
                                    LblItm.ForeColor = ReadColorXml(XR, "ForeColor", Color.Black)
                                    LblItm.BackColor = ReadColorXml(XR, "BackColor", Color.Transparent)
                                    LblItm.Underline = ReadBooleanXml(XR, "Underline")
                                End If

                            Case "Resim"
                                If Not IsNothing(LblItm) Then
                                    LblItm.Image = ReadImageFromXml(XR)
                                End If
                        End Select
                End Select
            End While
        End Sub

        ' JSON yazma metodu.
        ' Label nesnesi (diyaloglar, PictureBox, private liste) doğrudan serileştirilemez;
        ' JSON, XML gösteriminin birebir dönüşümüdür — böylece iki format aynı alanları taşır.
        Public Sub WriteJSON(File As String)
            Try
                Dim Doc As New XmlDocument
                Using SW As New StringWriter
                    Using XmlWrt As XmlWriter = XmlWriter.Create(SW)
                        XMLWrite(XmlWrt)
                    End Using
                    Doc.LoadXml(SW.ToString)
                End Using
                Dim json As String = Newtonsoft.Json.JsonConvert.SerializeXmlNode(Doc, Newtonsoft.Json.Formatting.Indented)
                IO.File.WriteAllText(File, json)
                KlasoruHatirla(File)
                _notifier.Notify(File & " JSON Dosyası Kaydedildi", "Dosya Kayıt", MessageBoxIcon.Information)
            Catch ex As Exception
                HandleError("JSON Write Error: " & ex.Message, ex)
            End Try
        End Sub

        ' JSON okuma metodu.
        Public Sub ReadJSON(File As String)
            Try
                If IO.File.Exists(File) Then
                    Dim json As String = IO.File.ReadAllText(File)
                    Dim Doc As XmlDocument = Newtonsoft.Json.JsonConvert.DeserializeXmlNode(json)
                    Me.Clear()
                    KlasoruHatirla(File)
                    Using XR As New XmlTextReader(New StringReader(Doc.OuterXml))
                        XMLTextRead(XR)
                    End Using
                Else
                    _notifier.Notify("The filename you selected was not found.", "JSON Read Error", MessageBoxIcon.Warning)
                End If
            Catch ex As Exception
                HandleError("JSON Read Error: " & ex.Message, ex)
                Me.Clear()
            End Try
        End Sub

        ' Format seçimine göre yazma işlemi.
        Public Sub WriteToFile(File As String)
            Select Case PreferredFileFormat
                Case FileFormat.XML
                    WriteXML(File)
                Case FileFormat.JSON
                    WriteJSON(File)
            End Select
        End Sub

        ' Format seçimine göre okuma işlemi.
        Public Sub ReadFromFile(File As String)
            Select Case PreferredFileFormat
                Case FileFormat.XML
                    ReadXML(File)
                Case FileFormat.JSON
                    ReadJSON(File)
            End Select
        End Sub

        Private Shared ReadOnly Inv As Globalization.CultureInfo = Globalization.CultureInfo.InvariantCulture

        ''' <summary>Ondalık ayracı "." (yeni dosyalar) veya "," (tr-TR ile yazılmış eski dosyalar) olan sayıyı okur.</summary>
        Private Shared Function TryParseSingle(Deger As String, ByRef Sonuc As Single) As Boolean
            If Deger Is Nothing Then Return False
            Return Single.TryParse(Deger.Replace(","c, "."c), Globalization.NumberStyles.Float, Inv, Sonuc)
        End Function

        Private Function ReadFontXml(FontXml As XmlReader) As Font
            Dim FontName As String = "Arial"
            Dim FontSize As Single = DefaultFontSize
            Dim Bold As Boolean = False
            Dim Italik As Boolean = False

            If FontXml.HasAttributes Then
                While FontXml.MoveToNextAttribute
                    Select Case FontXml.Name
                        Case "FontName"
                            FontName = FontXml.Value
                        Case "Size"
                            Dim SizeVal As Single
                            If TryParseSingle(FontXml.Value, SizeVal) AndAlso SizeVal > 0 Then FontSize = SizeVal
                        Case "Bold"
                            Boolean.TryParse(FontXml.Value, Bold)
                        Case "Italic"
                            Boolean.TryParse(FontXml.Value, Italik)
                    End Select
                End While
            End If

            Dim FStyle As FontStyle = 0

            If Bold Then FStyle = FStyle Or FontStyle.Bold
            If Italik Then FStyle = FStyle Or FontStyle.Italic

            Return New Font(FontName, FontSize, FStyle)
        End Function

        Private Function ReadLabelItmFromXml(LblXml As XmlReader) As LabelItem
            Dim Itm As New LabelItem

            If LblXml.HasAttributes Then
                While LblXml.MoveToNextAttribute
                    Select Case LblXml.Name
                        Case "Name"
                            Itm.Name = LblXml.Value
                        Case "Text"
                            Itm.Text = LblXml.Value
                        Case "Type"
                            Dim parsedType As LabelItem.ItemType
                            If [Enum].TryParse(LblXml.Value, parsedType) Then
                                Itm.Type = parsedType
                            End If
                        Case "x1"
                            Dim V As Single
                            If TryParseSingle(LblXml.Value, V) Then Itm.x1 = V
                        Case "y1"
                            Dim V As Single
                            If TryParseSingle(LblXml.Value, V) Then Itm.y1 = V
                        Case "Width"
                            Dim V As Single
                            If TryParseSingle(LblXml.Value, V) Then Itm.Width = V
                        Case "Height"
                            Dim V As Single
                            If TryParseSingle(LblXml.Value, V) Then Itm.Height = V
                        Case "BarcodePrefix"
                            Itm.BarcodePrefixChar = LblXml.Value
                        Case "BarcodeType"
                            Dim parsedBarcode As LabelItem.BarcodeTypes
                            If [Enum].TryParse(LblXml.Value, parsedBarcode) Then
                                Itm.BarcodeType = parsedBarcode
                            End If

                        Case "BarcodeText"
                            Boolean.TryParse(LblXml.Value, Itm.BarcodeText)

                        Case "TextAlign"
                            Dim parsedAlign As ContentAlignment
                            If [Enum].TryParse(LblXml.Value, parsedAlign) Then
                                Itm.TextAlign = parsedAlign
                            Else
                                Itm.TextAlign = ContentAlignment.TopLeft
                            End If
                        Case "LineColor"
                            Dim ColorConv As New ColorConverter
                            Itm.LineColor = CType(ColorConv.ConvertFromString(LblXml.Value), Color)
                        Case "LineWidth"
                            Dim V As Single
                            If TryParseSingle(LblXml.Value, V) Then Itm.LineWidth = V
                        Case "DataField"
                            Itm.DataField = LblXml.Value
                        Case "BarkodVeriAlanı"
                            Itm.BarkodVeriAlanı = LblXml.Value
                        Case "RefAlanListesi"
                            Itm.RefAlanListesi = LblXml.Value
                        Case "Sıra"
                            Dim SiraVal As Integer
                            If Integer.TryParse(LblXml.Value, SiraVal) Then Itm.Sıra = SiraVal
                        Case "GroupId"
                            Dim GroupIdVal As Integer
                            If Integer.TryParse(LblXml.Value, GroupIdVal) Then Itm.GroupId = GroupIdVal
                        Case "Locked"
                            Dim LockedVal As Boolean
                            If Boolean.TryParse(LblXml.Value, LockedVal) Then Itm.Locked = LockedVal
                        Case "Gorunur"
                            Dim GorunurVal As Boolean
                            If Boolean.TryParse(LblXml.Value, GorunurVal) Then Itm.Gorunur = GorunurVal
                        Case "Opacity"
                            Dim OpaklikVal As Integer
                            If Integer.TryParse(LblXml.Value, Globalization.NumberStyles.Integer, Inv, OpaklikVal) Then Itm.Opaklik = OpaklikVal
                        Case "RotationDeg"
                            Dim RotVal As Integer
                            If Integer.TryParse(LblXml.Value, RotVal) Then Itm.RotationDeg = RotVal
                        Case "WordWrap"
                            ' Öznitelik yoksa (eski dosya) varsayılan True kalır = önceki davranış
                            Dim WrapVal As Boolean
                            If Boolean.TryParse(LblXml.Value, WrapVal) Then Itm.WordWrap = WrapVal
                        Case "AutoShrink"
                            Dim ShrinkVal As Boolean
                            If Boolean.TryParse(LblXml.Value, ShrinkVal) Then Itm.AutoShrink = ShrinkVal
                        Case "DataFormat"
                            Itm.DataFormat = LblXml.Value
                        Case "Ifade"
                            Itm.Ifade = LblXml.Value
                        Case "GorunurlukKosulu"
                            Itm.GorunurlukKosulu = LblXml.Value
                        Case "FillColor"
                            Try
                                If LblXml.Value.Length > 0 Then Itm.FillColor = CType(New ColorConverter().ConvertFromInvariantString(LblXml.Value), Color)
                            Catch ex As Exception
                                ' Tanınmayan renk: dolgusuz kalır.
                            End Try
                        Case "CornerRadius"
                            Dim V As Single
                            If TryParseSingle(LblXml.Value, V) Then Itm.CornerRadius = V
                        Case "ImageFile"
                            Itm.ImageFile = LblXml.Value
                        Case "ImageSizeMode"
                            Dim Yerlesim As LabelItem.ImageSizeModes
                            If [Enum].TryParse(LblXml.Value, Yerlesim) Then Itm.ImageSizeMode = Yerlesim
                    End Select
                End While
            End If

            Return Itm
        End Function

        Private Function ReadColorXml(FontXml As XmlReader, attributeName As String, DefaultColor As Color) As Color
            Dim ColorConv As New ColorConverter
            Dim colorString As String = ""

            If FontXml.HasAttributes Then
                If FontXml.MoveToAttribute(attributeName) Then
                    If Not String.IsNullOrEmpty(FontXml.Value) Then
                        colorString = FontXml.Value
                    End If
                End If
            End If

            If String.IsNullOrEmpty(colorString) Then
                Return DefaultColor
            Else
                Return CType(ColorConv.ConvertFromString(colorString), Color)
            End If
        End Function

        Private Function ReadBooleanXml(FontXml As XmlReader, attributeName As String) As Boolean
            Dim boolValue As Boolean = False

            If FontXml.HasAttributes Then
                If FontXml.MoveToAttribute(attributeName) Then
                    If Not String.IsNullOrEmpty(FontXml.Value) Then
                        Boolean.TryParse(FontXml.Value, boolValue)
                    End If
                End If
            End If

            Return boolValue
        End Function

        Private Sub ReadPaperInfo(Xr As XmlReader)
            Dim PgSettings As New Printing.PageSettings

            Dim name As String = ""
            Dim kind As String = ""
            Dim height As Integer = 0
            Dim width As Integer = 0
            Dim rawkind As Integer = 0
            Dim top As Integer = 0
            Dim bottom As Integer = 0
            Dim left As Integer = 0
            Dim right As Integer = 0
            Dim landscape As Boolean = False

            If Xr.HasAttributes Then
                While Xr.MoveToNextAttribute

                    Select Case Xr.Name
                        Case "PaperName"
                            name = Xr.Value
                        Case "PaperKind"
                            kind = Xr.Value
                        Case "PaperHeight"
                            If IsNumeric(Xr.Value) Then height = CInt(Xr.Value)
                        Case "PaperWidth"
                            If IsNumeric(Xr.Value) Then width = CInt(Xr.Value)
                        Case "PaperRawKind"
                            If IsNumeric(Xr.Value) Then rawkind = CInt(Xr.Value)
                        Case "TopMargin"
                            If IsNumeric(Xr.Value) Then top = CInt(Xr.Value)
                        Case "BottomMargin"
                            If IsNumeric(Xr.Value) Then bottom = CInt(Xr.Value)
                        Case "LeftMargin"
                            If IsNumeric(Xr.Value) Then left = CInt(Xr.Value)
                        Case "RightMargin"
                            If IsNumeric(Xr.Value) Then right = CInt(Xr.Value)
                        Case "Landscape"
                            landscape = (Xr.Value = "True")
                    End Select
                End While
            End If

            Try
                With PgSettings

                    If kind = "Custom" Then 'Printing.PaperKind.Custom 
                        Dim PS As New PaperSize
                        With PS
                            .PaperName = name
                            .Height = height
                            .Width = width
                            .RawKind = rawkind
                        End With

                        .PaperSize = PS

                    Else
                        For Each Paper As PaperSize In PrintDoc.PrinterSettings.PaperSizes 'PaperKindList
                            If Paper.PaperName = name Then
                                .PaperSize = Paper
                                Exit For
                            End If
                        Next
                    End If

                    With .Margins
                        .Top = top
                        .Bottom = bottom
                        .Left = left
                        .Right = right
                    End With

                    .Landscape = landscape
                End With

                PrintDoc.DefaultPageSettings = PgSettings

            Catch ex As Exception
                HandleError("Kağıt ayarı okunamadı: " & ex.Message, ex)
            End Try

        End Sub

        Private Function ReadImageFromXml(ImgXml As XmlReader) As Image
            Dim img As Image = Nothing
            Dim Bytes() As Byte = Nothing

            If ImgXml.Read Then
                Bytes = Convert.FromBase64String(ImgXml.Value)
                img = Image.FromStream(New MemoryStream(Bytes))
            End If

            Return img
        End Function

#End Region

#Region "Read-Write PaperSettings to Registry"
        Public Sub WritePaperSettingToReg(AppName As String, Optional Section As String = "PaperSettings")
            With PrintDoc.DefaultPageSettings
                SaveSetting(AppName, Section, "PaperName", .PaperSize.PaperName)
                SaveSetting(AppName, Section, "PaperKind", .PaperSize.Kind.ToString)
                SaveSetting(AppName, Section, "PaperHeight", .PaperSize.Height.ToString)
                SaveSetting(AppName, Section, "PaperWidth", .PaperSize.Width.ToString)
                SaveSetting(AppName, Section, "PaperRawKind", .PaperSize.RawKind.ToString)
                SaveSetting(AppName, Section, "TopMargin", .Margins.Top.ToString)
                SaveSetting(AppName, Section, "BottomMargin", .Margins.Bottom.ToString)
                SaveSetting(AppName, Section, "LeftMargin", .Margins.Left.ToString)
                SaveSetting(AppName, Section, "RightMargin", .Margins.Right.ToString)
                SaveSetting(AppName, Section, "Landscape", .Landscape.ToString)
            End With
        End Sub

        Public Sub ReadPaperSettingFromReg(AppName As String,
                                           Optional Section As String = "PaperSettings",
                                           Optional DefPS As PageSettings = Nothing)

            If DefPS Is Nothing Then
                DefPS = New PageSettings With
                    {.PaperSize = New PaperSize With {.PaperName = "A4", .RawKind = 9},
                    .Landscape = False,
                    .Margins = New Margins With {.Top = DefaultMargin, .Bottom = DefaultMargin, .Left = DefaultMargin, .Right = DefaultMargin}
                }
            End If

            Dim PgSettings As New Printing.PageSettings

            Dim name As String = GetSetting(AppName, Section, "PaperName", DefPS.PaperSize.PaperName)
            Dim kind As String = GetSetting(AppName, Section, "PaperKind", CStr(CInt(DefPS.PaperSize.Kind)))
            Dim height As Integer = CInt(GetSetting(AppName, Section, "PaperHeight", CStr(DefPS.PaperSize.Height)))
            Dim width As Integer = CInt(GetSetting(AppName, Section, "PaperWidth", CStr(DefPS.PaperSize.Width)))
            Dim rawkind As Integer = CInt(GetSetting(AppName, Section, "PaperRawKind", CStr(DefPS.PaperSize.RawKind)))
            Dim top As Integer = CInt(GetSetting(AppName, Section, "TopMargin", CStr(DefPS.Margins.Top)))
            Dim bottom As Integer = CInt(GetSetting(AppName, Section, "BottomMargin", CStr(DefPS.Margins.Bottom)))
            Dim left As Integer = CInt(GetSetting(AppName, Section, "LeftMargin", CStr(DefPS.Margins.Left)))
            Dim right As Integer = CInt(GetSetting(AppName, Section, "RightMargin", CStr(DefPS.Margins.Right)))
            Dim landscape As Boolean = CBool(GetSetting(AppName, Section, "Landscape", CStr(DefPS.Landscape)))

            Try
                With PgSettings

                    If kind = "Custom" Then 'Printing.PaperKind.Custom 
                        Dim PS As New PaperSize
                        With PS
                            .PaperName = name
                            .Height = height
                            .Width = width
                            .RawKind = rawkind
                        End With

                        .PaperSize = PS

                    Else
                        For Each Paper As PaperSize In PrintDoc.PrinterSettings.PaperSizes 'PaperKindList
                            If Paper.PaperName = name Then
                                .PaperSize = Paper
                                Exit For
                            End If
                        Next
                    End If

                    With .Margins
                        .Top = top
                        .Bottom = bottom
                        .Left = left
                        .Right = right
                    End With

                    .Landscape = landscape
                End With

                PrintDoc.DefaultPageSettings = PgSettings

            Catch ex As Exception
                HandleError("Kağıt ayarı okunamadı: " & ex.Message, ex)
            End Try

        End Sub


#End Region

    End Class
End Class
