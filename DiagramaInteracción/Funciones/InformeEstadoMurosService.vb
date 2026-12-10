Imports System.IO
Imports System.Drawing
Imports System.Text.RegularExpressions
Imports System.Windows.Forms
Imports System.Windows.Forms.DataVisualization.Charting
Imports DocumentFormat.OpenXml
Imports DocumentFormat.OpenXml.Packaging
Imports DocumentFormat.OpenXml.Wordprocessing
Imports A = DocumentFormat.OpenXml.Drawing
Imports PIC = DocumentFormat.OpenXml.Drawing.Pictures
Imports DW = DocumentFormat.OpenXml.Drawing.Wordprocessing
Imports ARCO.eNumeradores

''' <summary>Una fila editable de las tablas "Información recibida" / "Detalles de avance".
''' Serializable para persistir en cMuros vía BinaryFormatter.</summary>
<Serializable>
Public Class ItemChecklistInforme
    Public Property Detalle As String = ""
    Public Property Estado As String = ""
    Public Property Observaciones As String = ""

    Public Sub New()
    End Sub

    Public Sub New(detalle As String, estadoPorDefecto As String)
        Me.Detalle = detalle
        Me.Estado = estadoPorDefecto
    End Sub
End Class

''' <summary>
''' Opciones capturadas en <see cref="Form_InformeEstadoMuros"/>. Los campos Observacion* son
''' el texto final de cada sección: el formulario los llena con la redacción de ARCO
''' (<see cref="InformeEstadoMurosRedaccion"/>) y el ingeniero la edita. Vacío = la de ARCO.
''' </summary>
Public Class OpcionesInformeEstadoMuros
    Public Property Fecha As Date = Date.Today
    Public Property CodigoProyecto As String = ""
    Public Property NombreProyecto As String = ""
    Public Property Direccion As String = ""
    Public Property Propietario As String = ""
    Public Property SistemaEstructural As String = ""
    Public Property NPisos As String = ""
    Public Property AreaPlanta As String = ""
    Public Property ElaboradoPor As String = ""
    ''' <summary>Una persona por línea.</summary>
    Public Property RevisadoPor As String = ""
    ''' <summary>Imagen del proyecto para la portada (Info.Imagen). Nothing = celda vacía.</summary>
    Public Property ImagenProyecto As Image

    Public Property InfoRecibida As New List(Of ItemChecklistInforme) From {
        New ItemChecklistInforme("Planos Arquitectónicos", "Pendiente"),
        New ItemChecklistInforme("Planos Estructurales", "Pendiente"),
        New ItemChecklistInforme("Memorias de cálculo", "Pendiente"),
        New ItemChecklistInforme("Estudio de suelos", "Pendiente")
    }

    Public Property DetallesAvance As New List(Of ItemChecklistInforme) From {
        New ItemChecklistInforme("Modelo estructural", "Pendiente"),
        New ItemChecklistInforme("Análisis dinámico", "Pendiente"),
        New ItemChecklistInforme("Verificación de derivas", "Pendiente"),
        New ItemChecklistInforme("Verificación de diseño de elementos estructurales", "Pendiente")
    }

    Public Property ObservacionDensidad As String = ""
    Public Property ObservacionDerivas As String = ""
    Public Property ObservacionALR As String = ""
    Public Property ObservacionProtagonicos As String = ""
    Public Property ObservacionEspesores As String = ""
    Public Property ObservacionResumenALR As String = ""
    Public Property ObservacionFactorForma As String = ""

    ''' <summary>Una viñeta por línea. Vacío = las viñetas que propone ARCO.</summary>
    Public Property AnalisisPreliminarRecomendaciones As String = ""

    ''' <summary>
    ''' Perfil de derivas revisado en el diálogo (pestaña Derivas). Nothing = el que ARCO lee del
    ''' proyecto. Lo que se ve en el diálogo es lo que va al informe.
    ''' </summary>
    Public Property PerfilDerivas As PerfilDerivasInforme
End Class

''' <summary>
''' Genera el "Informe de Estado del Proyecto" (.docx) sobre la plantilla de la empresa
''' (My.Resources.PlantillaInformeEstadoMuros = Prueba_Reporte.docx sin el texto de ejemplo).
''' La plantilla pone el FORMATO (tablas con colores, casillas, celdas de gráficos, espacios);
''' ARCO pone el CONTENIDO: los textos de <see cref="InformeEstadoMurosRedaccion"/>, los gráficos
''' de <see cref="InformeEstadoMurosGraficos"/> y las plantas de MuroService.
'''
''' Marcadores: {Nombre} en cualquier párrafo (pueden estar partidos en varias corridas; se
''' respeta el formato de cada corrida). Un párrafo que solo contiene {Grafico_…} o
''' {Figura_Proyecto} se reemplaza por la imagen, ajustada al ancho de su celda. El párrafo
''' {Recomendaciones} se repite por viñeta. Ver docs/informe-estado-muros.md.
''' </summary>
Public Class InformeEstadoMurosService

    Private Const EMU_POR_CM As Double = 360000.0
    Private Const TWIPS_POR_CM As Double = 567.0
    Private Shared ReadOnly RxMarcador As New Regex("\{([A-Za-z0-9_]+)\}", RegexOptions.Compiled)

    Private _idDibujo As UInteger = 50000UI   ' lejos de los ids que trae la plantilla
    Private _anchoTextoCm As Double = 20.3

    Public Shared Function FechaLarga(fecha As Date) As String
        Dim meses() As String = {"enero", "febrero", "marzo", "abril", "mayo", "junio",
                                  "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"}
        Return fecha.Day & " de " & meses(fecha.Month - 1) & " de " & fecha.Year
    End Function

    Private Shared Function Elegir(editado As String, deArco As String) As String
        Return If(String.IsNullOrWhiteSpace(editado), deArco, editado.Trim())
    End Function

    ' =========================================================================
    '  Punto de entrada
    ' =========================================================================
    Public Shared Sub GenerarInforme(proyecto As Proyecto, opciones As OpcionesInformeEstadoMuros, rutaSalida As String)
        Dim servicio As New InformeEstadoMurosService()
        servicio.Generar(proyecto, opciones, rutaSalida)
    End Sub

    ''' <summary>Espacio duro entre el número y su unidad: Word no deja el "%" solo al comienzo de una línea.</summary>
    Public Shared Function UnidadJunta(s As String) As String
        If String.IsNullOrEmpty(s) Then Return s
        Return System.Text.RegularExpressions.Regex.Replace(s, "(?<=\d) (?=%|m²|m\b)", ChrW(160).ToString())
    End Function

    Private Sub Generar(proyecto As Proyecto, opciones As OpcionesInformeEstadoMuros, rutaSalida As String)
        Dim datos = InformeEstadoMurosDatos.Recopilar(proyecto)
        If opciones.PerfilDerivas IsNot Nothing Then opciones.PerfilDerivas.AplicarA(datos)

        Dim txt = Textos(opciones, datos).ToDictionary(Function(kv) kv.Key, Function(kv) UnidadJunta(kv.Value), StringComparer.OrdinalIgnoreCase)
        Dim imgs = Imagenes(proyecto, opciones, datos)
        Dim lista = Vinetas(opciones, datos).Select(Function(v) UnidadJunta(v)).ToList()

        ' En memoria: los clientes de sync (Dropbox, OneDrive) toman handle al archivo recién
        ' escrito y chocan con WordprocessingDocument.Open(path, True). Ver ReporteRevisionService.
        Dim plantilla = My.Resources.PlantillaInformeEstadoMuros
        Using ms As New MemoryStream()
            ms.Write(plantilla, 0, plantilla.Length)
            ms.Position = 0
            Using wordDoc As WordprocessingDocument = WordprocessingDocument.Open(ms, True)
                Dim main = wordDoc.MainDocumentPart
                Dim body = main.Document.Body
                _anchoTextoCm = AnchoTexto(body)

                RepetirVinetas(body, lista)
                ColocarImagenes(main, body, imgs)
                ReemplazarTextos(body, txt)
                ResaltarAdvertencias(body)
                RenombrarTituloARReporteInicial(wordDoc)

                main.Document.Save()
            End Using
            File.WriteAllBytes(rutaSalida, ms.ToArray())
        End Using
    End Sub

    ' =========================================================================
    '  Contenido: textos de cada marcador
    ' =========================================================================
    Public Shared Function Textos(op As OpcionesInformeEstadoMuros, d As DatosInformeEstado) As Dictionary(Of String, String)
        Dim t As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        t("Fecha_Informe") = FechaLarga(op.Fecha)
        t("Nombre_Proyecto") = op.NombreProyecto
        t("Nombre_Proyecto_Anexos") = op.NombreProyecto
        t("Direccion_Proyecto") = op.Direccion
        t("Propietario") = op.Propietario
        t("Sistema_Estructural") = op.SistemaEstructural
        t("N_Pisos") = If(String.IsNullOrWhiteSpace(op.NPisos), If(d.NPisos > 0, d.NPisos.ToString(), "—"), op.NPisos)
        t("Area_Planta") = If(String.IsNullOrWhiteSpace(op.AreaPlanta),
                              If(d.AreaPlanta > 0, InformeEstadoMurosRedaccion.N(d.AreaPlanta, 1), "—"), op.AreaPlanta)
        t("Responsable") = op.ElaboradoPor
        t("Revisado_Por") = If(op.RevisadoPor, "").Trim()

        LlenarChecklist(t, "Recibida", op.InfoRecibida, {"RECIBIDO", "COMPLETO"})
        LlenarChecklist(t, "Avance", op.DetallesAvance, {"COMPLETO", "RECIBIDO"})

        If d.AreaPlanta > 0 Then
            t("Densidad_X") = InformeEstadoMurosRedaccion.Pct(d.DensidadX)
            t("Densidad_Y") = InformeEstadoMurosRedaccion.Pct(d.DensidadY)
        Else
            t("Densidad_X") = "sin área" : t("Densidad_Y") = "sin área"
        End If
        t("Obs_Densidad") = Elegir(op.ObservacionDensidad, InformeEstadoMurosRedaccion.Densidad(d).Texto)
        t("Obs_Derivas") = Elegir(op.ObservacionDerivas, InformeEstadoMurosRedaccion.Derivas(d).Texto)
        t("Obs_ALR") = Elegir(op.ObservacionALR, InformeEstadoMurosRedaccion.ALR(d).Texto)
        t("Texto_Protagonicos") = Elegir(op.ObservacionProtagonicos, InformeEstadoMurosRedaccion.Protagonicos(d))
        t("Obs_Espesores") = Elegir(op.ObservacionEspesores, InformeEstadoMurosRedaccion.Espesores(d).Texto)
        t("Obs_ResumenALR") = Elegir(op.ObservacionResumenALR, InformeEstadoMurosRedaccion.ResumenALR(d).Texto)
        t("Obs_FactorForma") = Elegir(op.ObservacionFactorForma, InformeEstadoMurosRedaccion.FactorForma(d).Texto)
        t("Intro_Recomendaciones") = "De acuerdo con el análisis preliminar de la configuración estructural se ha determinado que:"
        Return t
    End Function

    ''' <summary>
    ''' Casilla: "P" en Wingdings 2 = ✓ (estado completo/recibido); vacía en otro caso. Si el
    ''' estado es intermedio (Parcial, En proceso) y no hay observación, la observación lo dice.
    ''' </summary>
    Private Shared Sub LlenarChecklist(t As Dictionary(Of String, String), prefijo As String,
                                       items As List(Of ItemChecklistInforme), completos As String())
        For k = 1 To 4
            Dim it = If(items IsNot Nothing AndAlso items.Count >= k, items(k - 1), Nothing)
            Dim estado = If(it?.Estado, "").Trim()
            t($"{prefijo}_Item{k}") = If(it?.Detalle, "")
            t($"{prefijo}_Chk{k}") = If(completos.Contains(estado.ToUpperInvariant()), "P", "")
            Dim obs = If(it?.Observaciones, "").Trim()
            If obs = "" AndAlso estado <> "" AndAlso Not completos.Contains(estado.ToUpperInvariant()) AndAlso
               Not estado.Equals("Pendiente", StringComparison.OrdinalIgnoreCase) Then obs = estado & "."
            t($"{prefijo}_Obs{k}") = obs
        Next
    End Sub

    Private Shared Function Vinetas(op As OpcionesInformeEstadoMuros, d As DatosInformeEstado) As List(Of String)
        Dim v As List(Of String)
        If String.IsNullOrWhiteSpace(op.AnalisisPreliminarRecomendaciones) Then
            v = InformeEstadoMurosRedaccion.Recomendaciones(d)
        Else
            v = op.AnalisisPreliminarRecomendaciones.Split({vbCrLf, vbLf}, StringSplitOptions.RemoveEmptyEntries).
                   Select(Function(l) l.Trim().TrimStart("•"c, "-"c, "➢"c).Trim()).Where(Function(l) l <> "").ToList()
        End If
        If v.Count = 0 Then v.Add("Pendiente de definir por el ingeniero revisor.")
        Return v
    End Function

    ' =========================================================================
    '  Contenido: imágenes de cada marcador (Nothing = no se pudo generar)
    ' =========================================================================
    Private Shared Function Imagenes(proyecto As Proyecto, op As OpcionesInformeEstadoMuros,
                                     d As DatosInformeEstado) As Dictionary(Of String, Byte())
        Dim im As New Dictionary(Of String, Byte())(StringComparer.OrdinalIgnoreCase)
        im("Figura_Proyecto") = BytesDeImagen(op.ImagenProyecto)
        im("Grafico_Derivas") = Grafico(Function() InformeEstadoMurosGraficos.Derivas(d, proyecto?.ParametrosSismicos), "Derivas")
        im("Grafico_ALR_Muros") = Grafico(Function() InformeEstadoMurosGraficos.ALRMuros(d), "ALRMuros")
        im("Grafico_EspesorMurosAltura") = Grafico(Function() InformeEstadoMurosGraficos.EspesorAltura(d), "EspesorAltura")
        im("Grafico_PorcentajeMurosEspesor") = Grafico(Function() InformeEstadoMurosGraficos.EspesoresPorcentaje(d), "EspesoresPct")
        im("Grafico_ALR_Grupos") = Grafico(Function() InformeEstadoMurosGraficos.ALRGrupos(d), "ALRGrupos")
        im("Grafico_FactorForma") = Grafico(Function() InformeEstadoMurosGraficos.FactorForma(d), "FactorForma")

        im("Grafico_ALR_Todos") = Grafico(Function() InformeEstadoMurosGraficos.ALRTodos(d), "ALRTodos")
        im("Grafico_MurosProtagonicosPlanta") = Grafico(Function() InformeEstadoMurosGraficos.PlantaProtagonicos(d), "PlantaProtagonicos")
        im("Grafico_EspesorMurosPlanta") = Grafico(Function() InformeEstadoMurosGraficos.PlantaEspesores(d), "PlantaEspesores")
        im("Grafico_SeleccionMurosProtagonicos") = Grafico(Function() InformeEstadoMurosGraficos.Protagonicos(d), "Protagonicos")
        Return im
    End Function

    Private Shared Function Grafico(f As Func(Of Byte()), nombre As String) As Byte()
        Try
            Return f()
        Catch ex As Exception
            Logger.Error(ex, "InformeEstadoMurosService.Grafico", nombre)
            Return Nothing
        End Try
    End Function

    Private Shared Function MensajeSinImagen(clave As String) As String
        Select Case clave.ToUpperInvariant()
            Case "FIGURA_PROYECTO" : Return ""
            Case "GRAFICO_DERIVAS" : Return "(Sin derivas cargadas en el proyecto)"
            Case "GRAFICO_ALR_MUROS", "GRAFICO_ALR_GRUPOS", "GRAFICO_ALR_TODOS" : Return "(Sin ALR calculado)"
            Case "GRAFICO_SELECCIONMUROSPROTAGONICOS" : Return "(Sin muros protagónicos clasificados en ambas direcciones)"
            Case Else : Return "(Figura no disponible)"
        End Select
    End Function

    ' =========================================================================
    '  Motor de la plantilla
    ' =========================================================================

    ''' <summary>Párrafos "hoja" (sin otros párrafos dentro: los cuadros de texto de las casillas
    ''' viven dentro del párrafo de su celda).</summary>
    Private Shared Function ParrafosHoja(raiz As OpenXmlElement) As List(Of Paragraph)
        Return raiz.Descendants(Of Paragraph)().Where(Function(p) Not p.Descendants(Of Paragraph)().Any()).ToList()
    End Function

    Private Shared Function TextoDe(p As Paragraph) As String
        Return String.Concat(p.Descendants(Of Text)().Select(Function(x) x.Text))
    End Function

    Private Shared Sub RepetirVinetas(body As Body, vinetas As List(Of String))
        Dim base = ParrafosHoja(body).FirstOrDefault(Function(p) TextoDe(p).Contains("{Recomendaciones}"))
        If base Is Nothing Then Return
        Dim anterior As OpenXmlElement = base
        For Each v In vinetas
            Dim copia = DirectCast(base.CloneNode(True), Paragraph)
            ReemplazarEnParrafo(copia, New Dictionary(Of String, String) From {{"Recomendaciones", v}})
            anterior.InsertAfterSelf(copia)
            anterior = copia
        Next
        base.Remove()
    End Sub

    Private Sub ColocarImagenes(main As MainDocumentPart, body As Body, imagenes As Dictionary(Of String, Byte()))
        For Each p In ParrafosHoja(body)
            Dim m = RxMarcador.Match(TextoDe(p).Trim())
            If Not m.Success OrElse m.Value <> TextoDe(p).Trim() Then Continue For
            Dim clave = m.Groups(1).Value
            If Not imagenes.ContainsKey(clave) Then Continue For

            Dim png = imagenes(clave)
            Dim rPr = p.Descendants(Of Run)().FirstOrDefault()?.RunProperties?.CloneNode(True)
            For Each r In p.Elements(Of Run)().ToList() : r.Remove() : Next
            For Each h In p.Elements(Of Hyperlink)().ToList() : h.Remove() : Next

            If png Is Nothing OrElse png.Length = 0 Then
                Dim msg = MensajeSinImagen(clave)
                If msg <> "" Then
                    Dim r As New Run()
                    If rPr IsNot Nothing Then r.Append(rPr)
                    r.Append(New Text(msg) With {.Space = SpaceProcessingModeValues.Preserve})
                    p.Append(r)
                End If
                Continue For
            End If

            Dim anchoMax = AnchoDisponibleCm(p)
            Dim altoMax = If(p.Ancestors(Of TableCell)().Any(), 11.0, 23.5)
            Dim ancho As Double, alto As Double
            Using bmp As New Bitmap(New MemoryStream(png))
                Dim ratio = bmp.Height / CDbl(bmp.Width)
                If bmp.HorizontalResolution >= 150 Then
                    ' Figuras de ARCO: dibujadas al tamaño final (200 ppp) → se insertan a ese tamaño.
                    ancho = bmp.Width / bmp.HorizontalResolution * 2.54
                    If ancho > anchoMax Then ancho = anchoMax
                Else
                    ancho = anchoMax                       ' imágenes externas (foto del proyecto)
                End If
                alto = ancho * ratio
                If alto > altoMax Then alto = altoMax : ancho = alto / ratio
            End Using
            p.Append(RunImagen(main, png, ancho, alto))
        Next
    End Sub

    Private Shared Sub ReemplazarTextos(body As Body, textos As Dictionary(Of String, String))
        For Each p In ParrafosHoja(body)
            If TextoDe(p).Contains("{") Then ReemplazarEnParrafo(p, textos)
        Next
    End Sub

    ''' <summary>
    ''' La plantilla trae horneado el encabezado "INFORME DE ESTADO DEL PROYECTO" (y la versión en
    ''' minúsculas en el título de la ventana). Lo reemplazamos al vuelo por "REPORTE INICIAL DE
    ''' MUROS" para no tener que regenerar el .docx. Si en el futuro se mete el marcador
    ''' {Titulo_Reporte} en la plantilla, esta función queda inerte.
    ''' </summary>
    Private Shared Sub RenombrarTituloARReporteInicial(doc As WordprocessingDocument)
        Dim pares As New List(Of KeyValuePair(Of String, String)) From {
            New KeyValuePair(Of String, String)("INFORME DE ESTADO DEL PROYECTO", "REPORTE INICIAL DE MUROS"),
            New KeyValuePair(Of String, String)("Informe de Estado del Proyecto", "Reporte Inicial de Muros"),
            New KeyValuePair(Of String, String)("Informe de estado del proyecto", "Reporte Inicial de Muros")
        }
        RenombrarEn(doc.MainDocumentPart.Document.Body, pares)
        For Each hp In doc.MainDocumentPart.HeaderParts
            RenombrarEn(hp.Header, pares)
        Next
        For Each fp In doc.MainDocumentPart.FooterParts
            RenombrarEn(fp.Footer, pares)
        Next
    End Sub

    ''' <summary>Reemplaza el texto literal dentro de cada párrafo, manejando el caso de que
    ''' quede partido en varias corridas (el header "INFORME DE ESTADO…" de la plantilla suele
    ''' estar en 2 o 3 Runs). El texto queda consolidado en la primera corrida con su formato.</summary>
    Private Shared Sub RenombrarEn(raiz As OpenXmlElement, pares As List(Of KeyValuePair(Of String, String)))
        If raiz Is Nothing Then Return
        For Each p In raiz.Descendants(Of Paragraph)().ToList()
            Dim nodos = p.Descendants(Of Text)().ToList()
            If nodos.Count = 0 Then Continue For
            Dim completo = String.Concat(nodos.Select(Function(x) x.Text))
            Dim reemplazado = completo
            For Each par In pares
                If reemplazado.IndexOf(par.Key, StringComparison.Ordinal) >= 0 Then
                    reemplazado = reemplazado.Replace(par.Key, par.Value)
                End If
            Next
            If reemplazado = completo Then Continue For
            ' Volcar el texto consolidado en la primera corrida; vaciar las demás.
            nodos(0).Text = reemplazado
            nodos(0).Space = SpaceProcessingModeValues.Preserve
            For k = 1 To nodos.Count - 1
                nodos(k).Text = ""
            Next
        Next
    End Sub

    ''' <summary>
    ''' Reemplaza los marcadores conocidos aunque estén partidos en varias corridas: el valor queda
    ''' en la corrida donde empieza el marcador (con su formato) y el resto del marcador se borra de
    ''' las siguientes, sin tocar el texto que las acompaña (p. ej. el "m²" en superíndice).
    ''' Los saltos de línea del valor se vuelven w:br.
    ''' </summary>
    Public Shared Sub ReemplazarEnParrafo(p As Paragraph, textos As Dictionary(Of String, String))
        Dim nodos = p.Descendants(Of Text)().ToList()
        If nodos.Count = 0 Then Return
        Dim completo = String.Concat(nodos.Select(Function(x) x.Text))
        Dim inicios As New List(Of Integer)
        Dim acc = 0
        For Each n In nodos : inicios.Add(acc) : acc += n.Text.Length : Next

        Dim coincidencias = RxMarcador.Matches(completo).Cast(Of Match)().
                            Where(Function(m) textos.ContainsKey(m.Groups(1).Value)).Reverse().ToList()
        If coincidencias.Count = 0 Then Return

        For Each m In coincidencias
            Dim valor = If(textos(m.Groups(1).Value), "")
            Dim ini = m.Index, fin = m.Index + m.Length
            Dim i = inicios.FindLastIndex(Function(s) s <= ini)
            Dim j = inicios.FindLastIndex(Function(s) s < fin)
            If i = j Then
                Dim tx = nodos(i).Text
                nodos(i).Text = tx.Substring(0, ini - inicios(i)) & valor & tx.Substring(fin - inicios(i))
            Else
                nodos(i).Text = nodos(i).Text.Substring(0, ini - inicios(i)) & valor
                For k = i + 1 To j - 1 : nodos(k).Text = "" : Next
                nodos(j).Text = nodos(j).Text.Substring(fin - inicios(j))
            End If
        Next

        For Each n In nodos
            n.Space = SpaceProcessingModeValues.Preserve
            If n.Text.Contains(vbLf) OrElse n.Text.Contains(vbCr) Then PartirEnLineas(n)
        Next
    End Sub

    ''' <summary>
    ''' Pone en negrita y rojo cada línea que empieza por "ADVERTENCIA:". La línea se separa en su propia
    ''' corrida para no cambiar el formato del resto del párrafo.
    ''' </summary>
    Public Shared Sub ResaltarAdvertencias(raiz As OpenXmlElement)
        For Each n In raiz.Descendants(Of Text)().
                           Where(Function(x) x.Text.StartsWith(InformeEstadoMurosRedaccion.PREFIJO_ADVERTENCIA, StringComparison.Ordinal)).ToList()
            Dim r = TryCast(n.Parent, Run)
            If r Is Nothing Then Continue For
            Dim despues = n.ElementsAfter().ToList()
            Dim propia As New Run()
            If r.RunProperties IsNot Nothing Then propia.Append(r.RunProperties.CloneNode(True))
            Dim pr = propia.RunProperties
            If pr Is Nothing Then
                pr = New RunProperties()
                propia.PrependChild(pr)
            End If
            pr.Bold = New Bold()
            pr.Color = New DocumentFormat.OpenXml.Wordprocessing.Color() With {.Val = "C00000"}
            n.Remove()
            propia.Append(n)
            r.InsertAfterSelf(propia)
            If despues.Count > 0 Then
                Dim resto As New Run()
                If r.RunProperties IsNot Nothing Then resto.Append(r.RunProperties.CloneNode(True))
                For Each el In despues
                    el.Remove()
                    resto.Append(el)
                Next
                propia.InsertAfterSelf(resto)
            End If
        Next
    End Sub

    Private Shared Sub PartirEnLineas(n As Text)
        Dim lineas = n.Text.Replace(vbCrLf, vbLf).Replace(vbCr, vbLf).Split(ChrW(10))
        n.Text = lineas(0)
        Dim anterior As OpenXmlElement = n
        For k = 1 To lineas.Length - 1
            Dim br As New Break()
            anterior.InsertAfterSelf(br)
            Dim t As New Text(lineas(k)) With {.Space = SpaceProcessingModeValues.Preserve}
            br.InsertAfterSelf(t)
            anterior = t
        Next
    End Sub

    ' ── Anchos ───────────────────────────────────────────────────────────────
    Private Shared Function AnchoTexto(body As Body) As Double
        Dim sp = body.Elements(Of SectionProperties)().LastOrDefault()
        Dim pg = sp?.GetFirstChild(Of PageSize)(), mg = sp?.GetFirstChild(Of PageMargin)()
        If pg Is Nothing OrElse mg Is Nothing OrElse pg.Width Is Nothing Then Return 20.3
        Return (CDbl(pg.Width.Value) - CDbl(mg.Left.Value) - CDbl(mg.Right.Value)) / TWIPS_POR_CM
    End Function

    ''' <summary>Ancho útil para una imagen en el párrafo: el de su celda (menos márgenes) o el
    ''' del texto, con un tope de 16 cm fuera de tablas para que no ocupe la página entera.</summary>
    Private Function AnchoDisponibleCm(p As Paragraph) As Double
        Dim celda = p.Ancestors(Of TableCell)().FirstOrDefault()
        If celda Is Nothing Then Return System.Math.Min(18.0, _anchoTextoCm)
        Dim tabla = celda.Ancestors(Of Table)().First()
        Dim anchoTabla = _anchoTextoCm
        Dim tw = tabla.GetFirstChild(Of TableProperties)()?.GetFirstChild(Of TableWidth)()
        If tw IsNot Nothing Then anchoTabla = Ancho(tw.Type, tw.Width, _anchoTextoCm)
        Dim cw = celda.TableCellProperties?.TableCellWidth
        Dim anchoCelda = If(cw IsNot Nothing, Ancho(cw.Type, cw.Width, anchoTabla), anchoTabla / 3)
        Return System.Math.Max(3.0, anchoCelda - 0.5)
    End Function

    Private Shared Function Ancho(tipo As EnumValue(Of TableWidthUnitValues), valor As StringValue, referenciaCm As Double) As Double
        If valor Is Nothing OrElse String.IsNullOrEmpty(valor.Value) Then Return referenciaCm
        Dim v = valor.Value.Trim()
        Dim num As Double
        If tipo IsNot Nothing AndAlso tipo.Value = TableWidthUnitValues.Pct Then
            If v.EndsWith("%") Then
                If Double.TryParse(v.TrimEnd("%"c), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, num) Then Return referenciaCm * num / 100
            ElseIf Double.TryParse(v, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, num) Then
                Return referenciaCm * num / 5000
            End If
        ElseIf tipo Is Nothing OrElse tipo.Value = TableWidthUnitValues.Dxa Then
            If Double.TryParse(v, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, num) AndAlso num > 0 Then Return num / TWIPS_POR_CM
        End If
        Return referenciaCm
    End Function

    ' ── Imagen en línea ──────────────────────────────────────────────────────
    Private Function RunImagen(main As MainDocumentPart, png As Byte(), anchoCm As Double, altoCm As Double) As Run
        Dim part = main.AddImagePart(ImagePartType.Png)
        Using ms As New MemoryStream(png)
            part.FeedData(ms)
        End Using
        Dim relId = main.GetIdOfPart(part)
        _idDibujo += 1UI
        Dim nombre = "ARCO_" & _idDibujo
        Dim cx = CLng(anchoCm * EMU_POR_CM), cy = CLng(altoCm * EMU_POR_CM)

        Dim grafico As New A.Graphic(
            New A.GraphicData(
                New PIC.Picture(
                    New PIC.NonVisualPictureProperties(
                        New PIC.NonVisualDrawingProperties() With {.Id = 0UI, .Name = nombre},
                        New PIC.NonVisualPictureDrawingProperties()),
                    New PIC.BlipFill(New A.Blip() With {.Embed = relId}, New A.Stretch(New A.FillRectangle())),
                    New PIC.ShapeProperties(
                        New A.Transform2D(New A.Offset() With {.X = 0L, .Y = 0L}, New A.Extents() With {.Cx = cx, .Cy = cy}),
                        New A.PresetGeometry(New A.AdjustValueList()) With {.Preset = A.ShapeTypeValues.Rectangle}))
            ) With {.Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture"})

        Dim inline As New DW.Inline(
            New DW.Extent() With {.Cx = cx, .Cy = cy},
            New DW.EffectExtent() With {.LeftEdge = 0L, .TopEdge = 0L, .RightEdge = 0L, .BottomEdge = 0L},
            New DW.DocProperties() With {.Id = _idDibujo, .Name = nombre},
            New DW.NonVisualGraphicFrameDrawingProperties(New A.GraphicFrameLocks() With {.NoChangeAspect = True}),
            grafico) With {.DistanceFromTop = 0UI, .DistanceFromBottom = 0UI, .DistanceFromLeft = 0UI, .DistanceFromRight = 0UI}
        Return New Run(New Drawing(inline))
    End Function

    Private Shared Function BytesDeChart(chart As Chart) As Byte()
        Using ms As New MemoryStream()
            chart.SaveImage(ms, ChartImageFormat.Png)
            Return ms.ToArray()
        End Using
    End Function

    Private Shared Function BytesDeImagen(imagen As Image) As Byte()
        If imagen Is Nothing Then Return Nothing
        Using ms As New MemoryStream()
            imagen.Save(ms, System.Drawing.Imaging.ImageFormat.Png)
            Return ms.ToArray()
        End Using
    End Function

End Class
