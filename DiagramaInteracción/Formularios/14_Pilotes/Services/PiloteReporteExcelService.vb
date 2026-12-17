Imports ClosedXML.Excel

''' <summary>
''' Exportación del módulo de Pilotes a Excel. Siete hojas:
'''
'''   1. Resumen          · KPIs del proyecto + Top-20 críticos (orden por C/D mín).
'''   2. Apoyos           · Un renglón por Dado: coord, origen, dado asignado,
'''                         Pu max/min, C/D geot./estr./lateral/flexión/cortante/
'''                         punz. pilote con semáforo, combo gobernante, veredicto.
'''   3. STM              · Chequeo puntal-tensor NSR-10 C.23 por apoyo:
'''                         C/D puntal, tensor X/Y, nodo + demandas y refuerzo.
'''   4. Punz. por pilote · C.15.5.4 — una fila por pilote: b0, d, φVc, C/D,
'''                         veredicto; nota cuando el pilote está cubierto por STM.
'''   5. Catálogo Pilotes · Un renglón por TipoPilote: geometría, capacidades
'''                         admisibles, refuerzo, cuantía, φPn, φTn.
'''   6. Catálogo Dados   · Un renglón por TipoDado: espesor, pilotes, dimensiones
'''                         del polígono, parámetros STM, refuerzo inferior.
'''   7. Combinaciones    · Combos seleccionados de diseño vs. todas las del modelo.
'''
''' Reutiliza ReporteHelpers compartido (EscribirEncabezados, EscribirFactor,
''' EscribirValor, EstilarFilaDatos, AjustarColumnas, AgregarBordesTabla) para que
''' el estilo coincida con el resto de reportes del programa.
'''
''' Patrón ARCO: servicio puro, sin UI. El caller (ViewModel) abre SaveFileDialog,
''' nos pasa la ruta y nosotros devolvemos True/False + mensaje de error.
''' </summary>
Public Module PiloteReporteExcelService

    Public Class ResultadoExportacion
        Public Property Exito As Boolean
        Public Property Mensaje As String = ""
        Public Property NumHojas As Integer
        Public Property Ruta As String = ""
    End Class

    ''' <summary>
    ''' Genera el Excel completo. Si el modelo está vacío (sin apoyos, sin tipos),
    ''' igual se crea el archivo con las hojas y un mensaje "sin datos" en cada
    ''' una, para que el caller no tenga que validar antes.
    ''' </summary>
    Public Function Exportar(contenedor As cPilotes,
                             proyecto As Proyecto,
                             rutaDestino As String) As ResultadoExportacion
        Dim r As New ResultadoExportacion With {.Ruta = rutaDestino}
        If contenedor Is Nothing Then
            r.Mensaje = "No hay datos de pilotes en el proyecto."
            Return r
        End If
        If String.IsNullOrEmpty(rutaDestino) Then
            r.Mensaje = "Ruta de destino vacía."
            Return r
        End If

        Try
            Using wb As New XLWorkbook()
                ExportarResumen(wb, contenedor, proyecto)
                ExportarApoyos(wb, contenedor)
                ExportarPilas(wb, contenedor)
                ExportarSTM(wb, contenedor)
                ExportarPunzPilotes(wb, contenedor)
                ExportarCatalogoPilotes(wb, contenedor)
                ExportarCatalogoDados(wb, contenedor)
                ExportarCombinaciones(wb, contenedor)
                r.NumHojas = wb.Worksheets.Count
                wb.SaveAs(rutaDestino)
            End Using
            r.Exito = True
            r.Mensaje = $"Reporte generado correctamente ({r.NumHojas} hojas)."
        Catch ex As Exception
            Logger.Error(ex, "PiloteReporteExcelService.Exportar", rutaDestino)
            r.Mensaje = ex.Message
        End Try
        Return r
    End Function

    ' ══════════════════════════════════════════════════════════════════════
    ' Hoja 1 — Resumen
    ' ══════════════════════════════════════════════════════════════════════
    Private Sub ExportarResumen(wb As XLWorkbook, c As cPilotes, p As Proyecto)
        Dim ws = wb.Worksheets.Add("Resumen")

        ' Encabezado del proyecto
        ws.Cell(1, 1).Value = "REPORTE DE PILOTES — ARCO"
        ws.Range(1, 1, 1, 6).Merge()
        ws.Cell(1, 1).Style.Font.Bold = True
        ws.Cell(1, 1).Style.Font.FontSize = 16
        ws.Cell(1, 1).Style.Fill.BackgroundColor = ReporteHelpers.XlEncabezado
        ws.Cell(1, 1).Style.Font.FontColor = XLColor.White
        ws.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
        ws.Row(1).Height = 28

        Dim nombreProy As String = ""
        If p IsNot Nothing Then
            If p.Info IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(p.Info.Nombre) Then
                nombreProy = p.Info.Nombre
            ElseIf Not String.IsNullOrWhiteSpace(p.Ruta) Then
                nombreProy = IO.Path.GetFileNameWithoutExtension(p.Ruta)
            End If
        End If
        ws.Cell(2, 1).Value = "Proyecto:"
        ws.Cell(2, 1).Style.Font.Bold = True
        ws.Cell(2, 2).Value = If(String.IsNullOrEmpty(nombreProy), "—", nombreProy)
        ws.Cell(3, 1).Value = "Fecha:"
        ws.Cell(3, 1).Style.Font.Bold = True
        ws.Cell(3, 2).Value = DateTime.Now.ToString("yyyy-MM-dd HH:mm")

        ' KPIs — tabla de 2 columnas
        Dim filaKPI As Integer = 5
        ws.Cell(filaKPI, 1).Value = "INDICADORES"
        ws.Range(filaKPI, 1, filaKPI, 2).Merge()
        ws.Cell(filaKPI, 1).Style.Font.Bold = True
        ws.Cell(filaKPI, 1).Style.Fill.BackgroundColor = ReporteHelpers.XlEncabezado
        ws.Cell(filaKPI, 1).Style.Font.FontColor = XLColor.White
        ws.Cell(filaKPI, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
        ws.Row(filaKPI).Height = 22

        Dim total = c.Dados.Count
        Dim sinTipo = c.Dados.Where(Function(d) Not d.TieneCimentacion()).Count()
        Dim pendientes = c.Dados.Where(Function(d) PiloteVeredictoService.Pendiente(d)).Count()
        Dim umbral = PiloteService.UMBRAL_CD
        Dim cumplen = c.Dados.Where(Function(d) EsCumplimientoOk(d, umbral)).Count()
        Dim noCumplen = c.Dados.Where(Function(d) NoCumpleAlguno(d, umbral)).Count()
        Dim nTiposPilote = c.TiposPilote.Count
        Dim nTiposDado = c.TiposDado.Count
        Dim nCombosSel = If(c.ListA_Combinaciones_Design IsNot Nothing,
                             c.ListA_Combinaciones_Design.Count, 0)

        EscribirKPI(ws, filaKPI + 1, "Total apoyos", total)
        EscribirKPI(ws, filaKPI + 2, "Apoyos que cumplen", cumplen)
        EscribirKPI(ws, filaKPI + 3, "Apoyos que no cumplen (C/D < 0.90)", noCumplen)
        EscribirKPI(ws, filaKPI + 4, "Apoyos sin cimentación asignada", sinTipo)
        EscribirKPI(ws, filaKPI + 5, "Tipos de pilote en catálogo", nTiposPilote)
        EscribirKPI(ws, filaKPI + 6, "Tipos de dado en catálogo", nTiposDado)
        EscribirKPI(ws, filaKPI + 7, "Combinaciones seleccionadas", nCombosSel)
        EscribirKPI(ws, filaKPI + 8, "Apoyos pendientes (falta información)", pendientes)
        If Not c.TieneFamilias() AndAlso nCombosSel > 0 Then
            ws.Cell(filaKPI + 9, 1).Value = "Combinaciones sin clasificar en servicio y diseño: todos los chequeos usan las mismas."
            ws.Cell(filaKPI + 9, 1).Style.Font.Italic = True
        End If

        ' Top-20 críticos por C/D mínimo (ignora los que no se calcularon)
        Dim filaTop As Integer = filaKPI + 11
        ws.Cell(filaTop, 1).Value = "TOP 20 APOYOS MÁS CRÍTICOS"
        ws.Range(filaTop, 1, filaTop, 10).Merge()
        ws.Cell(filaTop, 1).Style.Font.Bold = True
        ws.Cell(filaTop, 1).Style.Fill.BackgroundColor = ReporteHelpers.XlEncabezado
        ws.Cell(filaTop, 1).Style.Font.FontColor = XLColor.White
        ws.Cell(filaTop, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
        ws.Row(filaTop).Height = 22

        Dim enc = {"Joint/Pier", "Origen", "Cimentación", "Pu max [kN]",
                   "C/D geot. comp.", "C/D geot. trac.",
                   "C/D estr. comp.", "C/D estr. trac.",
                   "C/D mínimo (todos)", "Gobierna"}
        ReporteHelpers.EscribirEncabezados(ws, filaTop + 1, enc)

        Dim fila = filaTop + 2
        Dim criticos = c.Dados.
            Where(Function(d) PeorCD(d) > 0).
            OrderBy(Function(d) PeorCD(d)).
            Take(20).ToList()

        If criticos.Count = 0 Then
            ws.Cell(fila, 1).Value = "Sin datos calculados — importa apoyos y asigna tipos de dado."
            ws.Range(fila, 1, fila, enc.Length).Merge()
            ws.Cell(fila, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
            ws.Cell(fila, 1).Style.Font.Italic = True
        Else
            For Each d In criticos
                ws.Cell(fila, 1).Value = d.EtiquetaApoyos()
                ws.Cell(fila, 2).Value = If(String.IsNullOrEmpty(d.SourceType), "—", d.SourceType)
                ws.Cell(fila, 3).Value = If(d.TieneCimentacion(), d.EtiquetaCimentacion(), "—")
                ReporteHelpers.EscribirValor(ws.Cell(fila, 4), d.Pu_Pilote_Max, "0")
                ReporteHelpers.EscribirFactor(ws.Cell(fila, 5), d.CD_Compresion, ReporteHelpers.SinDato.CeroOMenor)
                ReporteHelpers.EscribirFactor(ws.Cell(fila, 6), d.CD_Traccion, ReporteHelpers.SinDato.CeroOMenor)
                ReporteHelpers.EscribirFactor(ws.Cell(fila, 7), d.CD_Compresion_Estructural, ReporteHelpers.SinDato.CeroOMenor)
                ReporteHelpers.EscribirFactor(ws.Cell(fila, 8), d.CD_Traccion_Estructural, ReporteHelpers.SinDato.CeroOMenor)
                ReporteHelpers.EscribirFactor(ws.Cell(fila, 9), PeorCD(d), ReporteHelpers.SinDato.CeroOMenor)
                ws.Cell(fila, 10).Value = PiloteVeredictoService.Gobernante(d)
                ReporteHelpers.EstilarFilaDatos(ws, fila, enc.Length, fila Mod 2 = 1, columnasIzquierda:=3)
                fila += 1
            Next
            ReporteHelpers.AgregarBordesTabla(ws, filaTop + 1, fila - 1, enc.Length)
        End If

        ReporteHelpers.AjustarColumnas(ws, 10, anchoMinimo:=14)
    End Sub

    Private Sub EscribirKPI(ws As IXLWorksheet, fila As Integer, label As String, valor As Integer)
        ws.Cell(fila, 1).Value = label
        ws.Cell(fila, 2).Value = valor
        ws.Cell(fila, 2).Style.Font.Bold = True
        ws.Cell(fila, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
        ws.Cell(fila, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left
    End Sub

    ' ══════════════════════════════════════════════════════════════════════
    ' Hoja 2 — Apoyos (un renglón por Dado)
    ' ══════════════════════════════════════════════════════════════════════
    Private Sub ExportarApoyos(wb As XLWorkbook, c As cPilotes)
        Dim ws = wb.Worksheets.Add("Apoyos")
        Dim enc = {"Joint/Pier", "Origen", "X global [m]", "Y global [m]",
                   "Z base [m]", "Ángulo planta [°]", "Cimentación",
                   "Pu max comp [kN]", "Pu min trac [kN]",
                   "C/D geot. comp.", "C/D geot. trac.",
                   "C/D estr. comp.", "C/D estr. trac.",
                   "Combo gob. comp.", "Combo gob. trac.",
                   "Veredicto", "Ángulo columna [°]",
                   "Posición del dado", "X centro dado [m]", "Y centro dado [m]",
                   "V por pilote [kN]", "C/D lateral geot.", "C/D cortante pilote",
                   "C/D flexión X", "C/D flexión Y",
                   "C/D cortante X", "C/D cortante Y",
                   "C/D punz. pilote", "Pilote crítico punz.",
                   "C/D mínimo (todos)", "No cumplen",
                   "Ps max servicio [kN]", "Combo gob. servicio", "C/D flexo-compresión", "Combo gob. flexo",
                   "Pila: esfuerzos", "Pila: suelo", "Pila: cortante", "Pila: flexo", "Falta"}
        ReporteHelpers.EscribirEncabezados(ws, 1, enc)

        If c.Dados.Count = 0 Then
            ws.Cell(2, 1).Value = "Sin apoyos. Importa desde ETABS en la vista 'Apoyos'."
            ws.Range(2, 1, 2, enc.Length).Merge()
            ws.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
            ws.Cell(2, 1).Style.Font.Italic = True
            ReporteHelpers.AjustarColumnas(ws, enc.Length)
            Return
        End If

        Dim umbral = PiloteService.UMBRAL_CD
        Dim fila = 2
        For Each d In c.Dados.OrderBy(Function(x) x.JointLabel)
            ws.Cell(fila, 1).Value = d.EtiquetaApoyos()
            ws.Cell(fila, 2).Value = If(String.IsNullOrEmpty(d.SourceType), "—", d.SourceType)
            ReporteHelpers.EscribirValor(ws.Cell(fila, 3), d.X_Global, "0.000")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 4), d.Y_Global, "0.000")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 5), d.Z_Base, "0.000")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 6), d.AnguloPlanta, "0.0")
            ws.Cell(fila, 7).Value = If(d.TieneCimentacion(), d.EtiquetaCimentacion(), "—")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 8), d.Pu_Pilote_Max, "0")
            ' Pu min negativo = tracción. resaltarNegativo=True pinta en ámbar
            ' para que el ingeniero lo vea de un vistazo.
            ReporteHelpers.EscribirValor(ws.Cell(fila, 9), d.Pu_Pilote_Min, "0", resaltarNegativo:=True)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 10), d.CD_Compresion, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 11), d.CD_Traccion, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 12), d.CD_Compresion_Estructural, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 13), d.CD_Traccion_Estructural, ReporteHelpers.SinDato.CeroOMenor)
            ws.Cell(fila, 14).Value = If(String.IsNullOrEmpty(d.Combo_Gob_Compresion), "—", d.Combo_Gob_Compresion)
            ws.Cell(fila, 15).Value = If(String.IsNullOrEmpty(d.Combo_Gob_Traccion), "—", d.Combo_Gob_Traccion)

            ' Veredicto consolidado: OK si todos los C/D activos ≥ umbral; Revisar en caso contrario.
            ' Pendiente = falta información y nada falla.
            If PiloteVeredictoService.Pendiente(d) OrElse Not d.TieneCimentacion() Then
                ReporteHelpers.EscribirEstado(ws.Cell(fila, 16), PiloteVeredictoService.Estado(d),
                                              ReporteHelpers.XlAlertaFondo, ReporteHelpers.XlAlertaTexto)
            Else
                ReporteHelpers.EscribirEstado(ws.Cell(fila, 16), EsCumplimientoOk(d, umbral))
            End If
            ReporteHelpers.EscribirValor(ws.Cell(fila, 17), d.AnguloColumna, "0.0")
            ' Posición del dado: modo y dónde queda su centroide de pilotes.
            ws.Cell(fila, 18).Value = If(d.ModoInsercion = eInsercionDado.CentradoEnApoyos, "Centrado en apoyos",
                                      If(d.ModoInsercion = eInsercionDado.Manual, "Manual", "Según tipo"))
            Dim tdPos = c.BuscarTipoDado(d.NombreTipoDado)
            If tdPos IsNot Nothing Then
                Dim gd = DadoCombinadoService.CentroDadoGlobal(d, tdPos)
                ReporteHelpers.EscribirValor(ws.Cell(fila, 19), gd.X, "0.000")
                ReporteHelpers.EscribirValor(ws.Cell(fila, 20), gd.Y, "0.000")
            End If
            ReporteHelpers.EscribirValor(ws.Cell(fila, 21), d.Vu_Pilote_Max, "0.0")
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 22), d.CD_Lateral, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 23), d.CD_Cortante_Pilote, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 24), d.CD_Flexion_X, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 25), d.CD_Flexion_Y, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 26), d.CD_Cortante_X, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 27), d.CD_Cortante_Y, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 28), d.CD_Punz_Pilote, ReporteHelpers.SinDato.CeroOMenor)
            ws.Cell(fila, 29).Value = If(d.Pilote_Critico_Punz > 0, $"P{d.Pilote_Critico_Punz}", "—")
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 30), PeorCD(d), ReporteHelpers.SinDato.CeroOMenor)
            ws.Cell(fila, 31).Value = PiloteVeredictoService.TextoNoCumplen(d)
            ReporteHelpers.EscribirValor(ws.Cell(fila, 32), d.Ps_Pilote_Max, "0")
            ws.Cell(fila, 33).Value = If(String.IsNullOrEmpty(d.Combo_Gob_Servicio), "—", d.Combo_Gob_Servicio)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 34), d.CD_FlexoCompresion, ReporteHelpers.SinDato.CeroOMenor)
            ws.Cell(fila, 35).Value = If(String.IsNullOrEmpty(d.Combo_Gob_Flexo), "—", d.Combo_Gob_Flexo)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 36), d.CD_Pila_Esfuerzos, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 37), d.CD_Pila_Suelo, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 38), d.CD_Pila_Cortante, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 39), d.CD_Pila_Flexo, ReporteHelpers.SinDato.CeroOMenor)
            ws.Cell(fila, 40).Value = If(d.MotivoPendiente, "")

            ReporteHelpers.EstilarFilaDatos(ws, fila, enc.Length, fila Mod 2 = 1, columnasIzquierda:=2)
            fila += 1
        Next

        ReporteHelpers.AgregarBordesTabla(ws, 1, fila - 1, enc.Length)
        ReporteHelpers.AjustarColumnas(ws, enc.Length, anchoMinimo:=12)
    End Sub

    ' ══════════════════════════════════════════════════════════════════════
    ' Hoja 3 — Catálogo de pilotes (un renglón por TipoPilote)
    ' ══════════════════════════════════════════════════════════════════════
    Private Sub ExportarCatalogoPilotes(wb As XLWorkbook, c As cPilotes)
        Dim ws = wb.Worksheets.Add("Catálogo Pilotes")
        Dim enc = {"Nombre", "Tipo", "Diámetro [m]", "Longitud [m]",
                   "Qc adm [kN]", "Qt adm [kN]",
                   "fc [MPa]", "fy [MPa]",
                   "Nº barras", "Ø barra", "Recubrim. [m]",
                   "Ag [mm²]", "Ast [mm²]", "Cuantía [%]",
                   "φPn [kN]", "φTn [kN]", "Advertencias NSR-10", "Qlat adm [kN]",
                   "Transversal", "Separación [m]", "Tipo transversal", "φVs [kN]",
                   "Ø campana [m]", "σ punta est. [kN/m²]", "σ punta din. [kN/m²]", "Fricción [kN/m²]"}
        ReporteHelpers.EscribirEncabezados(ws, 1, enc)

        If c.TiposPilote.Count = 0 Then
            ws.Cell(2, 1).Value = "Sin tipos de pilote en el catálogo."
            ws.Range(2, 1, 2, enc.Length).Merge()
            ws.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
            ws.Cell(2, 1).Style.Font.Italic = True
            ReporteHelpers.AjustarColumnas(ws, enc.Length)
            Return
        End If

        Dim fila = 2
        For Each tp In c.TiposPilote
            ws.Cell(fila, 1).Value = tp.Nombre
            ws.Cell(fila, 2).Value = tp.Tipo.ToString()
            ReporteHelpers.EscribirValor(ws.Cell(fila, 3), tp.Diametro, "0.000")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 4), tp.Longitud, "0.00")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 5), tp.Qc_Admisible, "0")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 6), tp.Qt_Admisible, "0")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 7), tp.Fc, "0")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 8), tp.Fy, "0")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 9), tp.NumBarras_Long, "0")
            ws.Cell(fila, 10).Value = If(String.IsNullOrEmpty(tp.Diametro_Barra_Long), "—", tp.Diametro_Barra_Long)
            ws.Cell(fila, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
            ReporteHelpers.EscribirValor(ws.Cell(fila, 11), tp.Recubrimiento, "0.000")

            ' Recalcular en vivo el chequeo estructural para capturar las
            ' advertencias y mostrarlas en la columna final. No dependemos de
            ' estado precalculado en el Dado — este es el reporte del catálogo.
            Dim rEstr = PiloteService.EvaluarEstructuralPilote(tp, 1.0, 0.0)
            ReporteHelpers.EscribirValor(ws.Cell(fila, 12), rEstr.Ag_mm2, "0")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 13), rEstr.Ast_mm2, "0")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 14), rEstr.CuantiaPct, "0.00")
            If tp.RefuerzoPorDefinir Then
                ' Los datos que hay son supuestos: no se publica una resistencia.
                For col = 13 To 16
                    ws.Cell(fila, col).Value = "—"
                Next
                rEstr.Advertencias.Clear()
                rEstr.Advertencias.Add("Refuerzo por definir")
            Else
                ReporteHelpers.EscribirValor(ws.Cell(fila, 15), rEstr.PhiPn_kN, "0")
                ReporteHelpers.EscribirValor(ws.Cell(fila, 16), rEstr.PhiTn_kN, "0")
                ws.Cell(fila, 19).Value = If(tp.Separacion_Transversal > 0, tp.Barra_Transversal, "—")
                ReporteHelpers.EscribirValor(ws.Cell(fila, 20), tp.Separacion_Transversal, "0.00")
                ws.Cell(fila, 21).Value = If(tp.EsEspiral, "Espiral", "Estribos")
                ReporteHelpers.EscribirValor(ws.Cell(fila, 22), PiloteService.PhiVsPilote(tp), "0")
            End If
            If tp.EsPila() Then
                ReporteHelpers.EscribirValor(ws.Cell(fila, 23), tp.DiametroCampana, "0.00")
                ReporteHelpers.EscribirValor(ws.Cell(fila, 24), tp.EsfAdm_Estatico, "0.0")
                ReporteHelpers.EscribirValor(ws.Cell(fila, 25), tp.EsfAdm_Dinamico, "0.0")
                ReporteHelpers.EscribirValor(ws.Cell(fila, 26), tp.Esf_Friccion, "0.0")
            End If

            Dim adv = If(rEstr.Advertencias.Count = 0, "OK", String.Join(" · ", rEstr.Advertencias))
            ws.Cell(fila, 17).Value = adv
            ws.Cell(fila, 17).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left
            If rEstr.Advertencias.Count > 0 Then
                ws.Cell(fila, 17).Style.Fill.BackgroundColor = ReporteHelpers.XlAlertaFondo
                ws.Cell(fila, 17).Style.Font.FontColor = ReporteHelpers.XlAlertaTexto
                ws.Cell(fila, 17).Style.Font.Bold = True
            End If
            ReporteHelpers.EscribirValor(ws.Cell(fila, 18), tp.Qlat_Admisible, "0")

            ReporteHelpers.EstilarFilaDatos(ws, fila, enc.Length, fila Mod 2 = 1, columnasIzquierda:=2)
            fila += 1
        Next

        ReporteHelpers.AgregarBordesTabla(ws, 1, fila - 1, enc.Length)
        ReporteHelpers.AjustarColumnas(ws, enc.Length, anchoMinimo:=10)
    End Sub

    ' ══════════════════════════════════════════════════════════════════════
    ' Hoja 4 — Catálogo de dados
    ' ══════════════════════════════════════════════════════════════════════
    Private Sub EscribirRefuerzo(ws As IXLWorksheet, fila As Integer, col As Integer,
                                 td As TipoDado, superior As Boolean, lado As String)
        Dim t = td.TextoRefuerzo(superior, lado)
        ws.Cell(fila, col).Value = If(t = "", "—", t)
        ws.Cell(fila, col).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
        ReporteHelpers.EscribirValor(ws.Cell(fila, col + 1), td.AsTotal(superior, lado), "0.0")
    End Sub

    Private Sub ExportarCatalogoDados(wb As XLWorkbook, c As cPilotes)
        Dim ws = wb.Worksheets.Add("Catálogo Dados")
        Dim enc = {"Nombre", "Descripción", "Nº pilotes",
                   "Espesor [m]", "Recubr. [m]", "Área polígono [m²]",
                   "Ancho [m]", "Largo [m]",
                   "fc [MPa]", "fy [MPa]",
                   "Col. X [m]", "Col. Y [m]", "βs",
                   "Ref. inferior X", "As inf. X [cm²]", "Ref. inferior Y", "As inf. Y [cm²]",
                   "Apoyos que lo usan", "Columna en x' [m]", "Columna en y' [m]",
                   "Ref. superior X", "As sup. X [cm²]", "Ref. superior Y", "As sup. Y [cm²]"}
        ReporteHelpers.EscribirEncabezados(ws, 1, enc)

        If c.TiposDado.Count = 0 Then
            ws.Cell(2, 1).Value = "Sin tipos de dado en el catálogo."
            ws.Range(2, 1, 2, enc.Length).Merge()
            ws.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
            ws.Cell(2, 1).Style.Font.Italic = True
            ReporteHelpers.AjustarColumnas(ws, enc.Length)
            Return
        End If

        Dim fila = 2
        For Each td In c.TiposDado
            Dim bbox = BoundingBoxPoligono(td.Poligono)
            Dim usos = c.Dados.Where(Function(d) String.Equals(d.NombreTipoDado,
                                                               td.Nombre,
                                                               StringComparison.OrdinalIgnoreCase)).Count()

            ws.Cell(fila, 1).Value = td.Nombre
            ws.Cell(fila, 2).Value = If(String.IsNullOrEmpty(td.Descripcion), "—", td.Descripcion)
            ws.Cell(fila, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left
            ReporteHelpers.EscribirValor(ws.Cell(fila, 3), td.Pilotes.Count, "0")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 4), td.Espesor, "0.00")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 5), td.Recub_Inf, "0.000")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 6), DadoGeometria.AreaPoligono(td.Poligono), "0.00")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 7), bbox.Item1, "0.00")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 8), bbox.Item2, "0.00")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 9), td.Fc, "0")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 10), td.Fy, "0")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 11), td.LadoColumna_X, "0.00")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 12), td.LadoColumna_Y, "0.00")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 13), td.Beta_Puntal, "0.00")
            ' Base + adicional. X/Y = lado a lo largo del cual se reparten las barras.
            EscribirRefuerzo(ws, fila, 14, td, False, "X")
            EscribirRefuerzo(ws, fila, 16, td, False, "Y")
            EscribirRefuerzo(ws, fila, 21, td, True, "X")
            EscribirRefuerzo(ws, fila, 23, td, True, "Y")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 18), usos, "0")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 19), td.ColumnaX, "0.00")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 20), td.ColumnaY, "0.00")

            ReporteHelpers.EstilarFilaDatos(ws, fila, enc.Length, fila Mod 2 = 1, columnasIzquierda:=2)
            fila += 1
        Next

        ReporteHelpers.AgregarBordesTabla(ws, 1, fila - 1, enc.Length)
        ReporteHelpers.AjustarColumnas(ws, enc.Length, anchoMinimo:=10)
    End Sub

    ' ══════════════════════════════════════════════════════════════════════
    ' Hoja STM — chequeo puntal-tensor NSR-10 C.23 por apoyo
    ' ══════════════════════════════════════════════════════════════════════
    Private Sub ExportarSTM(wb As XLWorkbook, c As cPilotes)
        Dim ws = wb.Worksheets.Add("STM")
        Dim enc = {"Joint/Pier", "Tipo dado", "Espesor [m]", "L/h",
                   "C/D Puntal", "C/D Nodo",
                   "As req X [cm²]", "As prov X [cm²]", "Refuerzo X", "C/D Tensor X",
                   "As req Y [cm²]", "As prov Y [cm²]", "Refuerzo Y", "C/D Tensor Y",
                   "Veredicto", "C/D Flexión dado combinado", "C/D Cortante dado combinado",
                   "Nodo sup.: solo columna", "Nodo sup.: confinado", "Criterio usado nodo sup."}
        ReporteHelpers.EscribirEncabezados(ws, 1, enc)

        If c.Dados.Count = 0 Then
            ws.Cell(2, 1).Value = "Sin apoyos. Importa desde ETABS en la vista 'Apoyos'."
            ws.Range(2, 1, 2, enc.Length).Merge()
            ws.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
            ws.Cell(2, 1).Style.Font.Italic = True
            ReporteHelpers.AjustarColumnas(ws, enc.Length)
            Return
        End If

        Dim umbral = PiloteService.UMBRAL_CD
        Dim fila = 2
        ' La pila directa no tiene dado que revisar.
        For Each d In c.Dados.Where(Function(x) Not x.EsApoyoDirecto()).OrderBy(Function(x) x.JointLabel)
            Dim td = c.BuscarTipoDado(d.NombreTipoDado)
            Dim relLH As Double = 0
            Dim refX = "—", refY = "—"
            Dim espesor As Double = 0
            If td IsNot Nothing Then
                espesor = td.Espesor
                ' El tensor X lo resisten las barras paralelas a X = las repartidas en Y,
                ' igual que en STMService (hasta 2026-12-17 aquí salían cruzadas).
                Dim tx = td.TextoRefuerzo(False, "Y"), ty = td.TextoRefuerzo(False, "X")
                If tx <> "" Then refX = tx
                If ty <> "" Then refY = ty
            End If

            ws.Cell(fila, 1).Value = d.EtiquetaApoyos()
            ws.Cell(fila, 2).Value = If(String.IsNullOrEmpty(d.NombreTipoDado), "—", d.NombreTipoDado)
            ReporteHelpers.EscribirValor(ws.Cell(fila, 3), espesor, "0.00")

            ' L/h se recalcula en vivo (barato — una pasada por los pilotes).
            If td IsNot Nothing AndAlso td.Pilotes.Count >= 2 AndAlso td.Espesor > 0 Then
                Dim claroMax As Double = 0
                For i = 0 To td.Pilotes.Count - 1
                    For j = i + 1 To td.Pilotes.Count - 1
                        Dim pi = td.Pilotes(i), pj = td.Pilotes(j)
                        Dim dd = Math.Sqrt((pi.X_Local - pj.X_Local) ^ 2 + (pi.Y_Local - pj.Y_Local) ^ 2)
                        If dd > claroMax Then claroMax = dd
                    Next
                Next
                relLH = claroMax / td.Espesor
            End If
            ReporteHelpers.EscribirValor(ws.Cell(fila, 4), relLH, "0.00")

            ReporteHelpers.EscribirFactor(ws.Cell(fila, 5), d.CD_STM_Puntal, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 6), d.CD_STM_Nodo, ReporteHelpers.SinDato.CeroOMenor)

            ReporteHelpers.EscribirValor(ws.Cell(fila, 7), d.As_STM_X_cm2, "0.0")
            Dim provX As Double = 0, provY As Double = 0
            If td IsNot Nothing Then
                provX = td.AsTotal(False, "Y")
                provY = td.AsTotal(False, "X")
            End If
            ReporteHelpers.EscribirValor(ws.Cell(fila, 8), provX, "0.0")
            ws.Cell(fila, 9).Value = refX
            ws.Cell(fila, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 10), d.CD_STM_Tensor_X, ReporteHelpers.SinDato.CeroOMenor)

            ReporteHelpers.EscribirValor(ws.Cell(fila, 11), d.As_STM_Y_cm2, "0.0")
            ReporteHelpers.EscribirValor(ws.Cell(fila, 12), provY, "0.0")
            ws.Cell(fila, 13).Value = refY
            ws.Cell(fila, 13).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 14), d.CD_STM_Tensor_Y, ReporteHelpers.SinDato.CeroOMenor)

            ' Dado combinado: la viga entre columnas entra al veredicto del dado.
            Dim okComb = {d.CD_Flexion_Combinado, d.CD_Cortante_Combinado}.
                         Where(Function(v) v > 0).All(Function(v) v >= umbral)
            Dim okSTM = CumpleSTM(d, umbral) AndAlso okComb AndAlso Not String.IsNullOrEmpty(d.NombreTipoDado)
            ReporteHelpers.EscribirEstado(ws.Cell(fila, 15), okSTM)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 16), d.CD_Flexion_Combinado, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 17), d.CD_Cortante_Combinado, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 18), d.CD_NodoSup_SinConfinar, ReporteHelpers.SinDato.CeroOMenor)
            ReporteHelpers.EscribirFactor(ws.Cell(fila, 19), d.CD_NodoSup_Confinado, ReporteHelpers.SinDato.CeroOMenor)
            ws.Cell(fila, 20).Value = If(c.NodoSuperiorSinConfinar, "Solo columna", "Confinado √(A2/A1)")

            ReporteHelpers.EstilarFilaDatos(ws, fila, enc.Length, fila Mod 2 = 1, columnasIzquierda:=2)
            fila += 1
        Next

        ReporteHelpers.AgregarBordesTabla(ws, 1, fila - 1, enc.Length)
        ReporteHelpers.AjustarColumnas(ws, enc.Length, anchoMinimo:=10)
    End Sub

    ''' <summary>
    ''' Hoja — Pilas: los chequeos del módulo de Pilas, una fila por pila y chequeo
    ''' (pila directa y cada pila de un dado).
    ''' </summary>
    Private Sub ExportarPilas(wb As XLWorkbook, c As cPilotes)
        Dim ws = wb.Worksheets.Add("Pilas")
        Dim enc = {"Joint/Pier", "Cimentación", "Pila", "Chequeo", "Combinaciones", "Demanda", "Unidad", "C/D", "Estado"}
        ReporteHelpers.EscribirEncabezados(ws, 1, enc)
        Dim fila = 2
        For Each d In c.Dados.OrderBy(Function(x) x.JointLabel)
            For Each f In FilaChequeoPila.De(d)
                ws.Cell(fila, 1).Value = d.EtiquetaApoyos()
                ws.Cell(fila, 2).Value = d.EtiquetaCimentacion()
                ws.Cell(fila, 3).Value = f.Pila
                ws.Cell(fila, 4).Value = f.Chequeo
                ws.Cell(fila, 5).Value = f.Combinaciones
                ReporteHelpers.EscribirValor(ws.Cell(fila, 6), f.Demanda, "0.0")
                ws.Cell(fila, 7).Value = f.Unidad
                ReporteHelpers.EscribirFactor(ws.Cell(fila, 8), f.CD, ReporteHelpers.SinDato.CeroOMenor)
                If f.CD > 0 Then
                    ReporteHelpers.EscribirEstado(ws.Cell(fila, 9), f.CD >= PiloteService.UMBRAL_CD)
                Else
                    ws.Cell(fila, 9).Value = "No aplica"
                End If
                ReporteHelpers.EstilarFilaDatos(ws, fila, enc.Length, fila Mod 2 = 1, columnasIzquierda:=5)
                fila += 1
            Next
        Next
        If fila = 2 Then
            ws.Cell(2, 1).Value = "Sin pilas revisadas en este proyecto."
            ws.Range(2, 1, 2, enc.Length).Merge()
            ws.Cell(2, 1).Style.Font.Italic = True
        Else
            ReporteHelpers.AgregarBordesTabla(ws, 1, fila - 1, enc.Length)
        End If
        ReporteHelpers.AjustarColumnas(ws, enc.Length, anchoMinimo:=12)
    End Sub

    ''' <summary>
    ''' Un apoyo cumple STM si todos los C/D activos (&gt; 0) están ≥ umbral.
    ''' C/D = 0 es sentinela "no aplica" y no participa. Si todos los chequeos
    ''' son 0 (no se evaluó), devuelve False — no podemos afirmar que cumple.
    ''' </summary>
    Private Function CumpleSTM(d As Dado, umbral As Double) As Boolean
        Dim cds = {d.CD_STM_Puntal, d.CD_STM_Nodo, d.CD_STM_Tensor_X, d.CD_STM_Tensor_Y}.
                  Where(Function(v) v > 0).ToList()
        If cds.Count = 0 Then Return False
        Return cds.All(Function(v) v >= umbral)
    End Function

    ' ══════════════════════════════════════════════════════════════════════
    ' Hoja — Punzonamiento por pilote (una fila por pilote de cada dado)
    ' ══════════════════════════════════════════════════════════════════════
    Private Sub ExportarPunzPilotes(wb As XLWorkbook, c As cPilotes)
        Dim ws = wb.Worksheets.Add("Punz. por pilote")
        Dim enc = {"Joint/Pier", "Tipo dado", "Pilote",
                   "X local [m]", "Y local [m]", "Ø pilote [m]",
                   "Pu max [kN]", "Combo", "b0 [m]", "d [m]",
                   "φVc [kN]", "C/D", "Veredicto", "Nota"}
        ReporteHelpers.EscribirEncabezados(ws, 1, enc)

        If c.Dados.Count = 0 Then
            ws.Cell(2, 1).Value = "Sin apoyos."
            ws.Range(2, 1, 2, enc.Length).Merge()
            ws.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
            ws.Cell(2, 1).Style.Font.Italic = True
            ReporteHelpers.AjustarColumnas(ws, enc.Length)
            Return
        End If

        Dim fila = 2
        For Each d In c.Dados.OrderBy(Function(x) x.JointLabel)
            Dim td = c.BuscarTipoDado(d.NombreTipoDado)
            If td Is Nothing OrElse td.Pilotes.Count = 0 Then Continue For
            Dim tpDef = c.BuscarTipoPilote(td.Pilotes.First().NombreTipoPilote)
            If tpDef Is Nothing Then Continue For
            Dim rGeot = PiloteService.EvaluarDado(d, td, tpDef, c)
            Dim rPunz = DadoChequeosService.EvaluarPunzonamientoPorPilote(d, td, rGeot, c)
            For Each pr In rPunz.PorPilote
                ws.Cell(fila, 1).Value = d.EtiquetaApoyos()
                ws.Cell(fila, 2).Value = If(String.IsNullOrEmpty(d.NombreTipoDado), "—", d.NombreTipoDado)
                ws.Cell(fila, 3).Value = $"P{pr.Numero}"
                ReporteHelpers.EscribirValor(ws.Cell(fila, 4), pr.X_Local, "0.000")
                ReporteHelpers.EscribirValor(ws.Cell(fila, 5), pr.Y_Local, "0.000")
                ReporteHelpers.EscribirValor(ws.Cell(fila, 6), pr.Diametro_m, "0.000")
                ReporteHelpers.EscribirValor(ws.Cell(fila, 7), pr.Pu_Max_kN, "0")
                ws.Cell(fila, 8).Value = If(String.IsNullOrEmpty(pr.Combo_Max), "—", pr.Combo_Max)
                ReporteHelpers.EscribirValor(ws.Cell(fila, 9), pr.b0_m, "0.00")
                ReporteHelpers.EscribirValor(ws.Cell(fila, 10), pr.d_m, "0.000")
                ReporteHelpers.EscribirValor(ws.Cell(fila, 11), pr.PhiVc_kN, "0")
                ReporteHelpers.EscribirFactor(ws.Cell(fila, 12), pr.CD, ReporteHelpers.SinDato.CeroOMenor)
                If pr.CD <= 0 Then
                    ws.Cell(fila, 13).Value = "N/A"
                    ws.Cell(fila, 13).Style.Font.Italic = True
                Else
                    ReporteHelpers.EscribirEstado(ws.Cell(fila, 13), pr.CD >= PiloteService.UMBRAL_CD)
                End If
                ws.Cell(fila, 14).Value = If(String.IsNullOrEmpty(pr.Advertencia), "", pr.Advertencia)
                ReporteHelpers.EstilarFilaDatos(ws, fila, enc.Length, fila Mod 2 = 1, columnasIzquierda:=3)
                fila += 1
            Next
        Next

        If fila = 2 Then
            ws.Cell(2, 1).Value = "Sin pilotes evaluables."
            ws.Range(2, 1, 2, enc.Length).Merge()
            ws.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
            ws.Cell(2, 1).Style.Font.Italic = True
        Else
            ReporteHelpers.AgregarBordesTabla(ws, 1, fila - 1, enc.Length)
        End If
        ReporteHelpers.AjustarColumnas(ws, enc.Length, anchoMinimo:=12)
    End Sub

    ''' <summary>Ancho y largo del rectángulo que envuelve el polígono.</summary>
    Private Function BoundingBoxPoligono(poligono As List(Of Punto2D)) As Tuple(Of Double, Double)
        If poligono Is Nothing OrElse poligono.Count = 0 Then
            Return Tuple.Create(0.0, 0.0)
        End If
        Dim minX = poligono.Min(Function(v) v.X)
        Dim maxX = poligono.Max(Function(v) v.X)
        Dim minY = poligono.Min(Function(v) v.Y)
        Dim maxY = poligono.Max(Function(v) v.Y)
        Return Tuple.Create(maxX - minX, maxY - minY)
    End Function

    ' ══════════════════════════════════════════════════════════════════════
    ' Hoja 5 — Combinaciones
    ' ══════════════════════════════════════════════════════════════════════
    Private Sub ExportarCombinaciones(wb As XLWorkbook, c As cPilotes)
        Dim ws = wb.Worksheets.Add("Combinaciones")
        Dim titulos As New List(Of String) From {"Nombre combinación", "¿En diseño?"}
        For Each fam In FamiliasCombinaciones.Todas
            titulos.Add(FamiliasCombinaciones.Titulo(fam))
        Next
        Dim enc = titulos.ToArray()
        ReporteHelpers.EscribirEncabezados(ws, 1, enc)

        Dim seleccion As HashSet(Of String) = Nothing
        If c.ListA_Combinaciones_Design IsNot Nothing Then
            seleccion = New HashSet(Of String)(c.ListA_Combinaciones_Design,
                                               StringComparer.OrdinalIgnoreCase)
        End If

        If c.Lista_Combinaciones Is Nothing OrElse c.Lista_Combinaciones.Count = 0 Then
            ws.Cell(2, 1).Value = "Sin combinaciones. Importa desde ETABS para poblar la lista."
            ws.Range(2, 1, 2, enc.Length).Merge()
            ws.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
            ws.Cell(2, 1).Style.Font.Italic = True
            ReporteHelpers.AjustarColumnas(ws, enc.Length)
            Return
        End If

        Dim fila = 2
        For Each nom In c.Lista_Combinaciones
            ws.Cell(fila, 1).Value = nom
            Dim enDiseno = seleccion IsNot Nothing AndAlso seleccion.Contains(nom)
            ReporteHelpers.EscribirEstado(ws.Cell(fila, 2),
                                          If(enDiseno, "Sí", "No"),
                                          If(enDiseno, ReporteHelpers.XlOKFondo, ReporteHelpers.XlFilaPar),
                                          If(enDiseno, ReporteHelpers.XlOKTexto, XLColor.Black))
            If c.TieneFamilias() Then
                Dim col = 3
                For Each fam In FamiliasCombinaciones.Todas
                    If c.Familias.De(fam).Contains(nom, StringComparer.OrdinalIgnoreCase) Then ws.Cell(fila, col).Value = "Sí"
                    col += 1
                Next
            End If
            ReporteHelpers.EstilarFilaDatos(ws, fila, enc.Length, fila Mod 2 = 1, columnasIzquierda:=1)
            fila += 1
        Next

        ReporteHelpers.AgregarBordesTabla(ws, 1, fila - 1, enc.Length)
        ReporteHelpers.AjustarColumnas(ws, enc.Length, anchoMinimo:=12)
    End Sub

    ' ══════════════════════════════════════════════════════════════════════
    ' Helpers locales
    ' ══════════════════════════════════════════════════════════════════════

    ''' <summary>Peor C/D activo entre los 4 chequeos. 0 si ninguno aplica.</summary>
    ' Veredicto: la definición vive en PiloteVeredictoService (pilotes + dado).
    ' Antes estas tres funciones solo miraban los 4 C/D de los pilotes.
    Private Function PeorCD(d As Dado) As Double
        Return PiloteVeredictoService.PeorCD(d)
    End Function

    Private Function EsCumplimientoOk(d As Dado, umbral As Double) As Boolean
        Return PiloteVeredictoService.Cumple(d)
    End Function

    Private Function NoCumpleAlguno(d As Dado, umbral As Double) As Boolean
        Return PiloteVeredictoService.NoCumple(d)
    End Function

End Module
