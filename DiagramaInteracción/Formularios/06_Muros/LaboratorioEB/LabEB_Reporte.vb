Imports System.Drawing
Imports System.IO
Imports ClosedXML.Excel

Namespace LaboratorioEB

    ''' <summary>Lo que el formulario entrega al reporte (todo ya calculado: el reporte no recalcula).</summary>
    Public Class DatosReporteLabEB
        Public Muro As String = ""
        Public FuenteDesplazamientos As String = ""
        Public OrigenPu As String = ""
        Public ModeloConcreto As String = ""
        Public FormaPlastica As String = ""
        Public MetodoActivo As String = ""
        Public Parametros As ParametrosLabEB
        Public Todos As Dictionary(Of String, EvaluacionLabEB)
        Public Lectura As New List(Of String)
        Public Avisos As New List(Of String)
        Public Imagen As Bitmap                 ' diagramas; opcional
        Public Fecha As Date = Date.Now
    End Class

    ''' <summary>
    ''' Reporte Excel del laboratorio de EB (ClosedXML). Herramienta de ESTUDIO: el reporte lo dice en
    ''' cada hoja y separa el método A (normativo) de los comparativos y de investigación.
    ''' Sin UI: ARCO.Tests/LaboratorioEBReporteTests.
    ''' </summary>
    Public NotInheritable Class ReporteLabEB
        Private Sub New()
        End Sub

        Public Const LEYENDA As String = "LABORATORIO EXPERIMENTAL — solo lectura. No es diseño ni reemplaza la verificación de NSR-10 C.21.9.6 (método A)."

        Private Shared ReadOnly XlCumple As XLColor = XLColor.FromHtml("#C6EFCE")
        Private Shared ReadOnly XlAlerta As XLColor = XLColor.FromHtml("#FFEB9C")
        Private Shared ReadOnly XlExcede As XLColor = XLColor.FromHtml("#FFC7CE")
        Private Shared ReadOnly XlGris As XLColor = XLColor.FromHtml("#EDEDED")

        Public Shared Function TextoIndice(v As Double) As String
            If Double.IsPositiveInfinity(v) Then Return "∞ (aplast.)"
            If Double.IsNaN(v) Then Return "—"
            Return v.ToString("0.000")
        End Function

        Public Shared Function TextoEstado(e As EstadoEval) As String
            Select Case e
                Case EstadoEval.Cumple : Return "No excede"
                Case EstadoEval.Alerta : Return "Alerta"
                Case EstadoEval.Excede : Return "Excede"
                Case Else : Return "No evaluable"
            End Select
        End Function

        Public Shared Function TextoClase(c As ClaseMetodo) As String
            Select Case c
                Case ClaseMetodo.Normativo : Return "Normativo"
                Case ClaseMetodo.Comparativo : Return "Comparativo"
                Case Else : Return "Investigación"
            End Select
        End Function

        Public Shared Function TextoTipoC(t As TipoC) As String
            Select Case t
                Case TipoC.Nominal : Return "Nominal"
                Case TipoC.Demanda : Return "Demanda"
                Case Else : Return "—"
            End Select
        End Function

        Private Shared Sub Pintar(c As IXLCell, e As EstadoEval)
            c.Style.Fill.BackgroundColor = If(e = EstadoEval.Excede, XlExcede, If(e = EstadoEval.Alerta, XlAlerta, If(e = EstadoEval.Cumple, XlCumple, XlGris)))
        End Sub

        Private Shared Sub Num(c As IXLCell, v As Double, Optional fmt As String = "0.000")
            If Double.IsNaN(v) Then
                c.Value = "—"
            ElseIf Double.IsInfinity(v) Then
                c.Value = If(v > 0, "∞", "−∞")
            Else
                c.Value = v : c.Style.NumberFormat.Format = fmt
            End If
        End Sub

        Private Shared Sub Encabezados(ws As IXLWorksheet, fila As Integer, enc As String())
            For i = 0 To enc.Length - 1
                With ws.Cell(fila, i + 1)
                    .Value = enc(i)
                    .Style.Fill.BackgroundColor = ReporteHelpers.XlEncabezado
                    .Style.Font.FontColor = XLColor.White
                    .Style.Font.Bold = True
                    .Style.Alignment.WrapText = True
                    .Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
                    .Style.Alignment.Vertical = XLAlignmentVerticalValues.Center
                End With
            Next
            ws.Row(fila).Height = 30
        End Sub

        Private Shared Sub Titulo(ws As IXLWorksheet, texto As String, nCols As Integer)
            ws.Cell(1, 1).Value = texto
            ws.Cell(1, 1).Style.Font.Bold = True : ws.Cell(1, 1).Style.Font.FontSize = 14
            ws.Range(2, 1, 2, nCols).Merge()
            ws.Cell(2, 1).Value = LEYENDA
            ws.Cell(2, 1).Style.Font.Bold = True
            ws.Cell(2, 1).Style.Font.FontColor = XLColor.FromHtml("#9C5700")
            ws.Cell(2, 1).Style.Fill.BackgroundColor = XlAlerta
        End Sub

        ''' <summary>Arma el libro. Lanza ArgumentException si no hay resultados.</summary>
        Public Shared Function Generar(d As DatosReporteLabEB) As XLWorkbook
            If d Is Nothing OrElse d.Todos Is Nothing OrElse d.Todos.Count = 0 Then Throw New ArgumentException("No hay resultados del laboratorio para exportar.")
            Dim wb As New XLWorkbook()
            HojaResumen(wb.Worksheets.Add("Resumen"), d)
            HojaPorNivel(wb.Worksheets.Add("Por nivel"), d)
            HojaPerfil(wb.Worksheets.Add("Perfil"), d)
            If d.Imagen IsNot Nothing Then HojaGraficas(wb.Worksheets.Add("Gráficas"), d)
            For Each ws In wb.Worksheets
                ws.Style.Font.FontName = "Arial"
                ws.ShowGridLines = False
            Next
            Return wb
        End Function

        Private Shared Sub HojaResumen(ws As IXLWorksheet, d As DatosReporteLabEB)
            Const NCOL As Integer = 10
            Titulo(ws, "Laboratorio de elementos de borde — " & d.Muro, NCOL)
            Dim p = If(d.Parametros, New ParametrosLabEB())
            Dim r = 4
            Dim datos As New List(Of (String, String)) From {
                ("Muro", d.Muro), ("Fecha", d.Fecha.ToString("yyyy-MM-dd HH:mm")),
                ("Desplazamientos", d.FuenteDesplazamientos), ("Pu", d.OrigenPu),
                ("δ objetivo (m)", If(Double.IsNaN(p.DeltaObjetivo), "u de la cubierta", p.DeltaObjetivo.ToString("0.0000"))),
                ("Deriva mínima δu/hw", p.DerivaMinima.ToString("0.0000")),
                ("εlim (referencia)", p.EpsLim.ToString("0.0000")),
                ("Lp/lw · fracción plástica", $"{p.FactorLpLw:0.00} · {p.FraccionPlastica:0.00}"),
                ("Umbral de alerta", p.UmbralAlerta.ToString("0.00")),
                ("Tratamiento de la base", p.Base.ToString()),
                ("Modelo de concreto (Cdemanda)", d.ModeloConcreto),
                ("Forma de la curvatura plástica", d.FormaPlastica),
                ("Método en pantalla", d.MetodoActivo)}
            For Each it In datos
                ws.Cell(r, 1).Value = it.Item1 : ws.Cell(r, 1).Style.Font.Bold = True
                ws.Range(r, 2, r, NCOL).Merge() : ws.Cell(r, 2).Value = If(it.Item2, "")
                r += 1
            Next

            r += 1
            ws.Cell(r, 1).Value = "Lectura para decidir" : ws.Cell(r, 1).Style.Font.Bold = True : ws.Cell(r, 1).Style.Font.FontSize = 12
            r += 1
            For Each l In d.Lectura
                ws.Range(r, 1, r, NCOL).Merge()
                ws.Cell(r, 1).Value = "• " & l
                ws.Cell(r, 1).Style.Alignment.WrapText = True
                ws.Row(r).Height = 30
                r += 1
            Next
            For Each a In d.Avisos
                ws.Range(r, 1, r, NCOL).Merge()
                ws.Cell(r, 1).Value = "⚠ " & a
                ws.Cell(r, 1).Style.Font.FontColor = XLColor.FromHtml("#9C5700")
                ws.Cell(r, 1).Style.Alignment.WrapText = True
                r += 1
            Next

            r += 1
            Encabezados(ws, r, {"Método", "Nombre", "Clase", "C/Clim base", "Estado base", "C base (m)", "Tipo de C", "Clim base (m)", "C/Clim máx", "Nivel del máx"})
            Dim r0 = r + 1
            r += 1
            For Each kv In d.Todos.OrderBy(Function(x) x.Key)
                Dim m = kv.Value.Metodo
                Dim b = If(m.Niveles.Count > 0, m.Niveles(0), New ResultadoNivelLab())
                Dim iMax = m.Niveles.Where(Function(n) Not Double.IsNaN(n.Indice)).OrderByDescending(Function(n) n.Indice).FirstOrDefault()
                ws.Cell(r, 1).Value = kv.Key
                ws.Cell(r, 2).Value = m.Nombre
                ws.Cell(r, 3).Value = TextoClase(m.Clase)
                ws.Cell(r, 4).Value = TextoIndice(b.Indice) : Pintar(ws.Cell(r, 4), b.Estado)
                ws.Cell(r, 5).Value = TextoEstado(b.Estado) : Pintar(ws.Cell(r, 5), b.Estado)
                Num(ws.Cell(r, 6), b.C)
                ws.Cell(r, 7).Value = TextoTipoC(b.TipoC)
                Num(ws.Cell(r, 8), b.Clim)
                ws.Cell(r, 9).Value = TextoIndice(If(iMax Is Nothing, Double.NaN, iMax.Indice))
                If iMax IsNot Nothing Then Pintar(ws.Cell(r, 9), iMax.Estado)
                ws.Cell(r, 10).Value = If(iMax Is Nothing, "—", iMax.Nivel)
                If m.Clase = ClaseMetodo.Normativo Then ws.Range(r, 1, r, 3).Style.Font.Bold = True
                r += 1
            Next
            ws.Range(r0 - 1, 1, r - 1, NCOL).Style.Border.OutsideBorder = XLBorderStyleValues.Thin
            ws.Range(r0, 1, r - 1, NCOL).Style.Border.InsideBorder = XLBorderStyleValues.Hair

            ' Hipótesis de cada método (lo que hay que calibrar antes de leer un número).
            r += 1
            ws.Cell(r, 1).Value = "Hipótesis por método" : ws.Cell(r, 1).Style.Font.Bold = True
            r += 1
            For Each kv In d.Todos.OrderBy(Function(x) x.Key)
                For Each h In kv.Value.Metodo.Hipotesis.Concat(kv.Value.Hipotesis).Distinct()
                    ws.Cell(r, 1).Value = kv.Key
                    ws.Range(r, 2, r, NCOL).Merge() : ws.Cell(r, 2).Value = h
                    ws.Cell(r, 2).Style.Alignment.WrapText = True
                    r += 1
                Next
            Next
            ws.Column(1).Width = 28
            ws.Column(2).Width = 34
            ws.Columns(3, NCOL).Width = 13
        End Sub

        Private Shared Sub HojaPorNivel(ws As IXLWorksheet, d As DatosReporteLabEB)
            Const NCOL As Integer = 12
            Titulo(ws, "Resultados por nivel — " & d.Muro, NCOL)
            Encabezados(ws, 4, {"Método", "Clase", "Nivel", "z (m)", "Magnitud", "Valor", "C (m)", "Tipo de C", "Clim (m)", "C/Clim", "Estado", "Advertencias"})
            Dim r = 5
            For Each kv In d.Todos.OrderBy(Function(x) x.Key)
                For Each n In kv.Value.Metodo.Niveles
                    ws.Cell(r, 1).Value = kv.Key
                    ws.Cell(r, 2).Value = TextoClase(kv.Value.Metodo.Clase)
                    ws.Cell(r, 3).Value = n.Nivel & If(n.EsSeccionCritica, " (crítica)", "")
                    Num(ws.Cell(r, 4), n.Z, "0.00")
                    ws.Cell(r, 5).Value = n.NombreMagnitud
                    Num(ws.Cell(r, 6), n.Magnitud, "0.00000")
                    Num(ws.Cell(r, 7), n.C)
                    ws.Cell(r, 8).Value = TextoTipoC(n.TipoC)
                    Num(ws.Cell(r, 9), n.Clim)
                    ws.Cell(r, 10).Value = TextoIndice(n.Indice) : Pintar(ws.Cell(r, 10), n.Estado)
                    ws.Cell(r, 11).Value = TextoEstado(n.Estado) : Pintar(ws.Cell(r, 11), n.Estado)
                    ws.Cell(r, 12).Value = String.Join(" ", n.Advertencias)
                    r += 1
                Next
            Next
            If r > 5 Then ws.Range(4, 1, r - 1, NCOL).SetAutoFilter()
            ws.SheetView.FreezeRows(4)
            ws.Columns(1, NCOL - 1).Width = 12
            ws.Column(12).Width = 60
        End Sub

        Private Shared Sub HojaPerfil(ws As IXLWorksheet, d As DatosReporteLabEB)
            Const NCOL As Integer = 8
            Titulo(ws, "Perfil del muro — " & d.Muro, NCOL)
            Encabezados(ws, 4, {"Nivel", "z (m)", "u (m)", "lw (m)", "Pu (kN)", "Cnom (m)", "Cdemanda (m)", "LEB,h NSR-10 (m)"})
            Dim a = If(d.Todos.ContainsKey("A"), d.Todos("A"), d.Todos.Values.First())
            ' Cdemanda: el primer método de curvatura que la tenga.
            Dim dem = d.Todos.Values.FirstOrDefault(Function(e) e.SeccionDem IsNot Nothing AndAlso e.SeccionDem.Any(Function(s) s IsNot Nothing AndAlso s.Convergio))
            Dim r = 5
            For i = 0 To a.Muro.Niveles.Count - 1
                Dim n = a.Muro.Niveles(i)
                ws.Cell(r, 1).Value = n.Nombre
                Num(ws.Cell(r, 2), n.Z, "0.00")
                Num(ws.Cell(r, 3), n.U, "0.00000")
                Num(ws.Cell(r, 4), n.Lw, "0.00")
                Num(ws.Cell(r, 5), If(a.Pu IsNot Nothing AndAlso i < a.Pu.Length, a.Pu(i), Double.NaN), "0.0")
                Num(ws.Cell(r, 6), n.Cnom)
                Dim cd = Double.NaN
                If dem IsNot Nothing AndAlso i < dem.SeccionDem.Length AndAlso dem.SeccionDem(i) IsNot Nothing AndAlso dem.SeccionDem(i).Convergio Then cd = dem.SeccionDem(i).C
                Num(ws.Cell(r, 7), cd)
                Num(ws.Cell(r, 8), If(a.LEBh IsNot Nothing AndAlso i < a.LEBh.Length, a.LEBh(i), Double.NaN))
                r += 1
            Next
            r += 1
            ws.Cell(r, 1).Value = "Extensión vertical NSR-10 (m)" : ws.Cell(r, 1).Style.Font.Bold = True
            Num(ws.Cell(r, 3), a.ExtensionVerticalNormativa, "0.00")
            If Not String.IsNullOrEmpty(a.AvisoExtension) Then ws.Cell(r, 4).Value = a.AvisoExtension
            ws.SheetView.FreezeRows(4)
            ws.Columns(1, NCOL).Width = 14
        End Sub

        Private Shared Sub HojaGraficas(ws As IXLWorksheet, d As DatosReporteLabEB)
            Titulo(ws, "Diagramas — " & d.Muro & If(String.IsNullOrEmpty(d.MetodoActivo), "", " · " & d.MetodoActivo), 12)
            Using ms As New MemoryStream()
                d.Imagen.Save(ms, Imaging.ImageFormat.Png)
                ms.Position = 0
                ws.AddPicture(ms).MoveTo(ws.Cell(4, 1))
            End Using
        End Sub
    End Class

End Namespace
