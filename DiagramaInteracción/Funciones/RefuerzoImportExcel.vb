Imports System.IO
Imports ClosedXML.Excel

''' <summary>
''' Exporta un <see cref="RefuerzoImportResultado"/> a un .xlsx con hojas
''' Resumen / Vigas / Columnas / No_Emparejados. Lo invocan los dos forms
''' de vista previa a través de su botón "Exportar informe…".
'''
''' Se escribe lo que se VE en la vista previa + la decisión por elemento,
''' no la revisión final (el ingeniero puede exportar antes y después de
''' aplicar para comparar). Usa ClosedXML (ya en el proyecto).
''' </summary>
Public NotInheritable Class RefuerzoImportExcelService

    Private Sub New()
    End Sub

    Public Shared Sub Exportar(resultado As RefuerzoImportResultado, rutaJsonFuente As String, rutaSalida As String)
        If resultado Is Nothing Then Throw New ArgumentNullException(NameOf(resultado))
        If String.IsNullOrWhiteSpace(rutaSalida) Then Throw New ArgumentNullException(NameOf(rutaSalida))

        Using wb As New XLWorkbook()
            EscribirResumen(wb, resultado, rutaJsonFuente)
            EscribirVigas(wb, resultado)
            EscribirColumnas(wb, resultado)
            EscribirNoEmparejados(wb, resultado)
            wb.SaveAs(rutaSalida)
        End Using
    End Sub

    Private Shared Sub EscribirResumen(wb As XLWorkbook, r As RefuerzoImportResultado, ruta As String)
        Dim ws = wb.Worksheets.Add("Resumen")
        Dim fila = 1
        ws.Cell(fila, 1).Value = "Informe de importación de refuerzo (arco-refuerzo/1.0)"
        ws.Cell(fila, 1).Style.Font.Bold = True
        ws.Cell(fila, 1).Style.Font.FontSize = 13
        fila += 2

        ws.Cell(fila, 1).Value = "Archivo fuente" : ws.Cell(fila, 2).Value = ruta : fila += 1
        If r.Dto IsNot Nothing Then
            ws.Cell(fila, 1).Value = "Estructura" : ws.Cell(fila, 2).Value = r.Dto.Estructura : fila += 1
            ws.Cell(fila, 1).Value = "Proyecto" : ws.Cell(fila, 2).Value = r.Dto.Proyecto : fila += 1
            ws.Cell(fila, 1).Value = "Fecha JSON" : ws.Cell(fila, 2).Value = r.Dto.Fecha : fila += 1
            If r.Dto.ModeloOrigen IsNot Nothing Then
                ws.Cell(fila, 1).Value = "Modelo ETABS" : ws.Cell(fila, 2).Value = r.Dto.ModeloOrigen.Etabs : fila += 1
            End If
        End If
        fila += 1

        ws.Cell(fila, 1).Value = "Vigas en el JSON" : ws.Cell(fila, 2).Value = r.Vigas.Count : fila += 1
        ws.Cell(fila, 1).Value = "Vigas emparejadas con ARCO" : ws.Cell(fila, 2).Value = r.Vigas.Where(Function(v) v.Frame IsNot Nothing).Count() : fila += 1
        ws.Cell(fila, 1).Value = "Vigas en ARCO sin JSON" : ws.Cell(fila, 2).Value = r.VigasEnARCOSinJSON.Count : fila += 1
        ws.Cell(fila, 1).Value = "Columnas en el JSON" : ws.Cell(fila, 2).Value = r.Columnas.Count : fila += 1
        ws.Cell(fila, 1).Value = "Columnas emparejadas con ARCO" : ws.Cell(fila, 2).Value = r.Columnas.Where(Function(c) c.Tramo IsNot Nothing).Count() : fila += 1
        ws.Cell(fila, 1).Value = "Columnas en ARCO sin JSON" : ws.Cell(fila, 2).Value = r.ColumnasEnARCOSinJSON.Count : fila += 1
        fila += 1

        ws.Cell(fila, 1).Value = "Por match_quality (vigas)" : ws.Cell(fila, 1).Style.Font.Bold = True : fila += 1
        For Each kv In r.Vigas.GroupBy(Function(v) If(v.Dto_MatchQuality, "").ToLowerInvariant()).OrderBy(Function(g) g.Key)
            ws.Cell(fila, 1).Value = If(kv.Key, "(vacío)") : ws.Cell(fila, 2).Value = kv.Count() : fila += 1
        Next
        fila += 1
        ws.Cell(fila, 1).Value = "Por match_quality (columnas)" : ws.Cell(fila, 1).Style.Font.Bold = True : fila += 1
        For Each kv In r.Columnas.GroupBy(Function(c) If(c.Dto_MatchQuality, "").ToLowerInvariant()).OrderBy(Function(g) g.Key)
            ws.Cell(fila, 1).Value = If(kv.Key, "(vacío)") : ws.Cell(fila, 2).Value = kv.Count() : fila += 1
        Next

        ws.Column(1).AdjustToContents()
        ws.Column(2).AdjustToContents()
    End Sub

    Private Shared Sub EscribirVigas(wb As XLWorkbook, r As RefuerzoImportResultado)
        Dim ws = wb.Worksheets.Add("Vigas")
        Dim encabezados = {"Story", "Label", "Match", "Confianza", "Acción", "Ref_Modificado", "Banderas", "Notas", "Motivo"}
        For i = 0 To encabezados.Length - 1
            ws.Cell(1, i + 1).Value = encabezados(i)
        Next
        ws.Row(1).Style.Font.Bold = True
        Dim fila As Integer = 2
        For Each v In r.Vigas
            ws.Cell(fila, 1).Value = If(v.Dto?.Story, "")
            ws.Cell(fila, 2).Value = If(v.Dto?.Label, "")
            ws.Cell(fila, 3).Value = If(v.Dto_MatchQuality, "")
            ws.Cell(fila, 4).Value = If(v.Dto_Confianza, "")
            ws.Cell(fila, 5).Value = v.Accion.ToString()
            ws.Cell(fila, 6).Value = If(v.Frame IsNot Nothing AndAlso v.Frame.Ref_Modificado, "sí", "no")
            ws.Cell(fila, 7).Value = If(v.Dto?.Banderas Is Nothing, "", String.Join(", ", v.Dto.Banderas))
            ws.Cell(fila, 8).Value = If(v.Dto?.Notas Is Nothing, "", String.Join(" | ", v.Dto.Notas))
            ws.Cell(fila, 9).Value = If(v.Motivo, "")
            fila += 1
        Next
        ws.Columns().AdjustToContents()
    End Sub

    Private Shared Sub EscribirColumnas(wb As XLWorkbook, r As RefuerzoImportResultado)
        Dim ws = wb.Worksheets.Add("Columnas")
        Dim encabezados = {"Story", "Label", "Match tipo", "Match", "Confianza", "Acción", "Ref_Modificado",
                           "B_Plano (ARCO)", "H_Plano (ARCO)", "Ramas largo (plano)", "Ramas corto (plano)",
                           "Ramas giradas", "Barras no importables", "Banderas", "Notas", "Motivo",
                           "Barras Bottom (plano)", "Barras Top (plano)", "Completado con tramo vecino"}
        For i = 0 To encabezados.Length - 1
            ws.Cell(1, i + 1).Value = encabezados(i)
        Next
        ws.Row(1).Style.Font.Bold = True
        Dim fila As Integer = 2
        For Each c In r.Columnas
            ws.Cell(fila, 1).Value = If(c.Dto?.Story, "")
            ws.Cell(fila, 2).Value = If(c.Dto?.Label, "")
            ws.Cell(fila, 3).Value = If(c.MatchTipo, "")
            ws.Cell(fila, 4).Value = If(c.Dto_MatchQuality, "")
            ws.Cell(fila, 5).Value = If(c.Dto_Confianza, "")
            ws.Cell(fila, 6).Value = c.Accion.ToString()
            ws.Cell(fila, 7).Value = If(c.Columna IsNot Nothing AndAlso c.Columna.Ref_Modificado, "sí", "no")
            If c.Tramo IsNot Nothing Then
                ws.Cell(fila, 8).Value = c.Tramo.B_Plano
                ws.Cell(fila, 9).Value = c.Tramo.H_Plano
            End If
            If c.Dto?.Estribos IsNot Nothing Then
                If c.Dto.Estribos.RamasLargo.HasValue Then ws.Cell(fila, 10).Value = c.Dto.Estribos.RamasLargo.Value
                If c.Dto.Estribos.RamasCorto.HasValue Then ws.Cell(fila, 11).Value = c.Dto.Estribos.RamasCorto.Value
            End If
            Dim requirioGiro = c.Tramo IsNot Nothing AndAlso c.Tramo.B_Plano > c.Tramo.H_Plano
            ws.Cell(fila, 12).Value = If(requirioGiro, "sí", "no")
            ws.Cell(fila, 13).Value = If(c.BarrasNoImportables, "sí", "no")
            ws.Cell(fila, 14).Value = If(c.Dto?.Banderas Is Nothing, "", String.Join(", ", c.Dto.Banderas))
            ws.Cell(fila, 15).Value = If(c.Dto?.Notas Is Nothing, "", String.Join(" | ", c.Dto.Notas))
            ws.Cell(fila, 16).Value = If(c.Motivo, "")
            ws.Cell(fila, 17).Value = RefuerzoImportService.TextoBarras(c.Dto?.Bottom?.Barras)
            ws.Cell(fila, 18).Value = RefuerzoImportService.TextoBarras(c.Dto?.Top?.Barras)
            ws.Cell(fila, 19).Value = If(c.OrigenCompletado, "")
            fila += 1
        Next
        ws.Columns().AdjustToContents()
    End Sub

    Private Shared Sub EscribirNoEmparejados(wb As XLWorkbook, r As RefuerzoImportResultado)
        Dim ws = wb.Worksheets.Add("No_Emparejados")
        ws.Cell(1, 1).Value = "Tipo"
        ws.Cell(1, 2).Value = "Clave (Story|Label)"
        ws.Row(1).Style.Font.Bold = True
        Dim fila As Integer = 2
        For Each k In r.VigasEnARCOSinJSON
            ws.Cell(fila, 1).Value = "viga en ARCO sin JSON"
            ws.Cell(fila, 2).Value = k
            fila += 1
        Next
        For Each k In r.ColumnasEnARCOSinJSON
            ws.Cell(fila, 1).Value = "columna en ARCO sin JSON"
            ws.Cell(fila, 2).Value = k
            fila += 1
        Next
        ws.Columns().AdjustToContents()
    End Sub

End Class
