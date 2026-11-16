Imports System.Data
Imports System.Drawing
Imports System.Text.RegularExpressions

' Label: veri bağlama — veri satırının öğelere uygulanması, ifadeler/değişkenler, koşullu görünürlük,
' sorgu çalıştırma.
Partial Public Class LabelProject
    Partial Public Class Label

#Region "Etiket hazırlığı"

        Private mOnizlemeSatiri As DataRow
        Private mOnizlemeNo As Integer = 1
        Private mOnizlemeToplam As Integer = 1

        ''' <summary>Tasarım ekranında gösterilen örnek veri satırı (Nothing = veri yok). Verilirse tasarım ekranı
        ''' öğeleri baskıdaki gibi doldurur: DataField, DataFormat, ifadeler, birleşik alanlar, veri alanından resim.
        ''' Koşullu görünürlük tasarımda uygulanmaz (öğe hep görünür). Satırdaki değerler öğelerin Text'ine yazılır.
        ''' Tek etiket çıktıları (Print, PrintPreview, ToBitmap, ToZpl, ToEpl) da bu satırı kullanır; yalnızca
        ''' tasarım ekranı koşullu görünürlüğü uygulamaz.</summary>
        Public ReadOnly Property OnizlemeSatiri As DataRow
            Get
                Return mOnizlemeSatiri
            End Get
        End Property

        ''' <summary>Tasarım ekranı için örnek satırı ayarlar ve ekranı yeniler. EtiketNo / Toplam, {ETIKETNO}, {TOPLAM}
        ''' ve {SAYAC} değişkenleri içindir.</summary>
        Public Sub OnizlemeSatiriAyarla(Row As DataRow, Optional EtiketNo As Integer = 1, Optional Toplam As Integer = 1)
            mOnizlemeSatiri = Row
            mOnizlemeNo = Math.Max(1, EtiketNo)
            mOnizlemeToplam = Math.Max(1, Toplam)
            If Not IsNothing(mPBox) Then mPBox.Invalidate()
        End Sub

        ''' <summary>Bir etiketi çizime hazırlar. Yazıcı, önizleme, resim, ZPL ve tasarım ekranı aynı adımı kullanır.
        ''' Sıra önemlidir: önce veri, sonra ifadeler, sonra birleşik alanlar; barkodlar metinlerden kopyaladığı
        ''' için en son. Tasarim=True iken görünürlük koşulları uygulanmaz (öğe tasarımda hep görünür).</summary>
        Private Sub EtiketHazirla(Row As DataRow, EtiketNo As Integer, Toplam As Integer, Sayfa As Integer,
                                  Optional Tasarim As Boolean = False)
            If Row IsNot Nothing Then VeriUygula(Row)
            IfadeleriUygula(Row, EtiketNo, Toplam, Sayfa)
            SetBirlesikAlanlar()
            SetBarkodText()
            GorunurlukUygula(Row, Tasarim)
        End Sub

        ''' <summary>Veri değerini öğenin DataFormat'ına göre metne çevirir. Biçim boşsa ya da geçersizse
        ''' varsayılan dönüşüm kullanılır (hatalı biçim baskıyı kesmez).</summary>
        Private Shared Function BicimliMetin(Deger As Object, Bicim As String) As String
            If String.IsNullOrEmpty(Bicim) Then Return CStr(Deger)
            Try
                If Bicim.Contains("{0") Then Return String.Format(Bicim, Deger)
                Dim F As IFormattable = TryCast(Deger, IFormattable)
                If F IsNot Nothing Then Return F.ToString(Bicim, Globalization.CultureInfo.CurrentCulture)
            Catch ex As FormatException
            End Try
            Return CStr(Deger)
        End Function

        ' Bir veri satırını DataField'i olan Text/Barcode/Image öğelerine uygular.
        Private Sub VeriUygula(Row As DataRow)
            Dim Kolonlar As DataColumnCollection = Row.Table.Columns

            For Each Itm As LabelItem In List.Values
                ' Tabloda olmayan alan baskıyı yarıda kesmesin: öğe mevcut içeriğiyle basılır.
                If String.IsNullOrEmpty(Itm.DataField) OrElse Not Kolonlar.Contains(Itm.DataField) Then Continue For

                Select Case Itm.Type
                    Case LabelItem.ItemType.Text, LabelItem.ItemType.Barcode
                        If IsDBNull(Row(Itm.DataField)) Then
                            Itm.Text = ""
                        Else
                            Itm.Text = BicimliMetin(Row(Itm.DataField), Itm.DataFormat)
                        End If

                    Case LabelItem.ItemType.Image
                        ResimVerisiUygula(Itm, Row(Itm.DataField))
                End Select
            Next
        End Sub

        ' Resim alanı: Byte() = resim verisi, metin = dosya yolu. Boş ya da okunamayan değer öğeyi boş bırakır
        ' (önceki satırın resmi basılmaz). Itm.Image'a dokunulmaz; o şablona gömülü resimdir.
        Private Shared Sub ResimVerisiUygula(Itm As LabelItem, Deger As Object)
            ' Aynı değer (aynı bayt dizisi / aynı yol): yeniden yükleme.
            If Itm.VeriKaynakli AndAlso (Object.ReferenceEquals(Itm.VeriDegeri, Deger) OrElse
                                         (TypeOf Deger Is String AndAlso Deger.Equals(Itm.VeriDegeri))) Then Exit Sub
            Itm.VeriDegeri = Deger
            Itm.VeriResmi?.Dispose()
            Itm.VeriResmi = Nothing
            Itm.VeriResimYolu = Nothing
            Itm.VeriKaynakli = True

            Dim Bytes As Byte() = TryCast(Deger, Byte())
            If Bytes IsNot Nothing Then
                Itm.VeriResmi = LabelItem.ResimYukle(Bytes)
            ElseIf Not IsDBNull(Deger) AndAlso Deger IsNot Nothing Then
                Itm.VeriResimYolu = CStr(Deger)
            End If
        End Sub

#End Region

#Region "İfadeler ve değişkenler"

        ' {AD} ya da {AD:biçim}
        Private Shared ReadOnly IfadeDeseni As New Regex("\{([^{}:]+)(?::([^{}]*))?\}", RegexOptions.Compiled)

        Private Sub IfadeleriUygula(Row As DataRow, EtiketNo As Integer, Toplam As Integer, Sayfa As Integer)
            For Each Itm As LabelItem In List.Values
                If String.IsNullOrEmpty(Itm.Ifade) Then Continue For
                If Itm.Type = LabelItem.ItemType.Text OrElse Itm.Type = LabelItem.ItemType.Label OrElse Itm.Type = LabelItem.ItemType.Barcode Then
                    Itm.Text = IfadeCoz(Itm.Ifade, Row, EtiketNo, Toplam, Sayfa)
                End If
            Next
        End Sub

        ''' <summary>İfadedeki {…} parçalarını çözer. Öncelik veri satırındaki kolondadır; sonra yerleşik değişkenler:
        ''' TARIH, SAAT, SAYAC, SAYFA, ETIKETNO, TOPLAM. Tanınmayan parça (ör. veri yokken kolon adı) olduğu gibi kalır.</summary>
        Public Function IfadeCoz(Ifade As String, Optional Row As DataRow = Nothing,
                                 Optional EtiketNo As Integer = 1, Optional Toplam As Integer = 1,
                                 Optional Sayfa As Integer = 1) As String
            If String.IsNullOrEmpty(Ifade) Then Return ""

            Return IfadeDeseni.Replace(Ifade,
                Function(m As Match) As String
                    Dim Ad As String = m.Groups(1).Value.Trim
                    Dim Bicim As String = If(m.Groups(2).Success, m.Groups(2).Value, "")
                    Try
                        If Row IsNot Nothing AndAlso Row.Table.Columns.Contains(Ad) Then
                            If IsDBNull(Row(Ad)) Then Return ""
                            Return BicimliMetin(Row(Ad), Bicim)
                        End If

                        Select Case Ad.ToUpperInvariant.Replace("İ"c, "I"c)
                            Case "TARIH"
                                Return Date.Now.ToString(If(Bicim = "", "dd.MM.yyyy", Bicim))
                            Case "SAAT"
                                Return Date.Now.ToString(If(Bicim = "", "HH:mm", Bicim))
                            Case "SAYAC"
                                Return (SayacBaslangic + CLng(EtiketNo - 1) * SayacArtis).ToString(Bicim)
                            Case "SAYFA"
                                Return Sayfa.ToString(Bicim)
                            Case "ETIKETNO"
                                Return EtiketNo.ToString(Bicim)
                            Case "TOPLAM"
                                Return Toplam.ToString(Bicim)
                        End Select
                    Catch ex As FormatException
                        ' Geçersiz biçim: parça olduğu gibi basılır, baskı kesilmez.
                    End Try
                    Return m.Value
                End Function)
        End Function

#End Region

#Region "Koşullu görünürlük"

        ' Koşulların değerlendirildiği tek satırlık tablo; kaynak tablo değişene kadar şeması yeniden kullanılır.
        Private mKosulKaynak As DataTable
        Private mKosulTablo As DataTable

        ' GorunurlukKosulu, ADO.NET ifade sözdizimiyle (DataTable.Select) geçerli satır üzerinde değerlendirilir.
        ' Veri satırı yokken (tek etiket, tasarım) ve hatalı koşulda öğe görünür kalır.
        Private Sub GorunurlukUygula(Row As DataRow, Tasarim As Boolean)
            Dim SatirHazir As Boolean = False

            For Each Itm As LabelItem In List.Values
                Itm.Gizli = False
                If Tasarim OrElse Row Is Nothing OrElse String.IsNullOrWhiteSpace(Itm.GorunurlukKosulu) Then Continue For

                Try
                    If Not SatirHazir Then
                        If mKosulKaynak IsNot Row.Table OrElse mKosulTablo Is Nothing OrElse
                           mKosulTablo.Columns.Count <> Row.Table.Columns.Count Then
                            mKosulKaynak = Row.Table
                            mKosulTablo = Row.Table.Clone()
                            mKosulTablo.Constraints.Clear()
                            mKosulTablo.PrimaryKey = Nothing
                        End If
                        mKosulTablo.Rows.Clear()
                        mKosulTablo.ImportRow(Row)
                        SatirHazir = True
                    End If
                    Itm.Gizli = mKosulTablo.Select(Itm.GorunurlukKosulu).Length = 0
                Catch ex As Exception
                    Trace.TraceWarning("Görünürlük koşulu değerlendirilemedi (" & Itm.Name & "): " & ex.Message)
                End Try
            Next
        End Sub

#End Region

#Region "Sorgu"

        ''' <summary>SQLString sorgusunu verilen bağlantıda çalıştırıp sonucu MyDataTable'a yükler.
        ''' ParameterTable'daki her satır gerçek bir komut parametresi olur (ad = PName, değer = PValue);
        ''' ParametreDegerleri verilirse aynı adlı parametrenin değeri oradan alınır.
        ''' Bağlantı kapalıysa açılır ve iş bitince kapatılır; açık verilmişse açık bırakılır.
        ''' Sağlayıcı konumsal işaret (ODBC "?") kullanıyorsa parametreler tablodaki sırayla eklenir.</summary>
        Public Function VeriYukle(Baglanti As IDbConnection,
                                  Optional ParametreDegerleri As IDictionary(Of String, Object) = Nothing) As Boolean
            If Baglanti Is Nothing Then Throw New ArgumentNullException(NameOf(Baglanti))
            If String.IsNullOrWhiteSpace(SQLString) Then
                HandleError("Veri yüklenemedi: SQLString boş.")
                Return False
            End If

            Dim BizActik As Boolean = False
            Try
                If Baglanti.State <> ConnectionState.Open Then
                    Baglanti.Open()
                    BizActik = True
                End If

                Using Komut As IDbCommand = Baglanti.CreateCommand()
                    Komut.CommandText = SQLString

                    For Each R As DataRow In ParameterTable.Rows
                        Dim Ad As String = CStr(R("PName"))
                        Dim Deger As Object = If(IsDBNull(R("PValue")), Nothing, R("PValue"))
                        If ParametreDegerleri IsNot Nothing AndAlso ParametreDegerleri.ContainsKey(Ad) Then Deger = ParametreDegerleri(Ad)

                        Dim P As IDbDataParameter = Komut.CreateParameter()
                        P.ParameterName = Ad
                        P.Value = If(Deger, DBNull.Value)
                        Komut.Parameters.Add(P)
                    Next

                    ' DataTable.Load, okuyucunun şemasındaki anahtar/benzersizlik kısıtlarını tabloya taşıyabilir;
                    ' birleştirmeli sorgularda aynı anahtarlı satırlar kaybolur ya da hata verir. Kısıtsız elle doldurulur.
                    Dim Tablo As New DataTable
                    Using Okuyucu As IDataReader = Komut.ExecuteReader()
                        Dim Sayi As Integer = Okuyucu.FieldCount
                        For i As Integer = 0 To Sayi - 1
                            Dim Ad As String = Okuyucu.GetName(i)
                            If String.IsNullOrEmpty(Ad) Then Ad = "Kolon" & (i + 1)
                            If Tablo.Columns.Contains(Ad) Then Ad &= "_" & (i + 1)
                            Tablo.Columns.Add(Ad, If(Okuyucu.GetFieldType(i), GetType(Object)))
                        Next

                        Dim Degerler(Sayi - 1) As Object
                        Tablo.BeginLoadData()
                        While Okuyucu.Read()
                            Okuyucu.GetValues(Degerler)
                            Tablo.Rows.Add(Degerler)
                        End While
                        Tablo.EndLoadData()
                    End Using
                    MyDataTable = Tablo
                End Using
                Return True
            Catch ex As Exception
                HandleError("Veri yüklenemedi: " & ex.Message, ex)
                Return False
            Finally
                If BizActik Then
                    Try
                        Baglanti.Close()
                    Catch
                    End Try
                End If
            End Try
        End Function

#End Region

    End Class
End Class
