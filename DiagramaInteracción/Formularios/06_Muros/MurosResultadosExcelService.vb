Imports ClosedXML.Excel

''' <summary>
''' Los dos Excel de Resultados de muros, con ClosedXML (antes Excel Interop: lento, exigía
''' Excel instalado y dejaba procesos colgados). Sin UI: ARCO.Tests/MurosResultadosExcelServiceTests.
''' Reglas (2026-11-28):
'''  · flexión: decide el factor DEFINITIVO (MurosResumenService); ρcol/ρreq y C/D del DI se muestran;
'''  · LV se revisa contra LV (antes el "Chequeo LV" comparaba el LH);
'''  · la sección de base es la de menor Coor_Z_Bot (antes, la de menor Altura de piso);
'''  · solo muros con refuerzo guardado (MurosResumenService.MurosCalculados).
''' </summary>
Public NotInheritable Class MurosResultadosExcelService
    Private Sub New()
    End Sub

    Private Shared ReadOnly XlGrupo As XLColor = XLColor.FromHtml("#C8C8C8")

    ' ── Lecturas compartidas ─────────────────────────────────────────────

    ''' <summary>Sección de base: la de menor cota inferior.</summary>
    Public Shared Function SeccionBase(m As Muro) As SeccionMuro
        Return m?.Lista_Secciones?.Where(Function(s) s IsNot Nothing).OrderBy(Function(s) s.Coor_Z_Bot).FirstOrDefault()
    End Function

    ''' <summary>"No requiere" / "Requiere por ambos" / "… por esfuerzos" / "… por deformaciones" (lógica original del reporte).</summary>
    Public Shared Function TextoChequeoEB(t As SeccionMuro) As String
        If t Is Nothing Then Return "-"
        Dim nr = "No requiere", rq = "Requiere"
        If t.Chequeo_EB_I_Top_Esf = nr AndAlso t.Chequeo_EB_D_Top_Esf = nr AndAlso t.Chequeo_EB_I_Bot_Esf = nr AndAlso t.Chequeo_EB_D_Bot_Esf = nr AndAlso
           t.Chequeo_EB_I_Top_Def = nr AndAlso t.Chequeo_EB_I_Bot_Def = nr AndAlso t.Chequeo_EB_D_Top_Def = nr AndAlso t.Chequeo_EB_D_Bot_Def = nr Then Return nr
        If (t.Chequeo_EB_I_Bot_Esf = rq AndAlso t.Chequeo_EB_I_Bot_Def = rq) OrElse (t.Chequeo_EB_D_Bot_Esf = rq AndAlso t.Chequeo_EB_D_Bot_Def = rq) Then Return "Requiere por ambos"
        If (t.Chequeo_EB_I_Bot_Esf = rq AndAlso t.Chequeo_EB_I_Bot_Def = nr) OrElse (t.Chequeo_EB_D_Bot_Esf = rq AndAlso t.Chequeo_EB_D_Bot_Def = nr) Then Return "Requiere por esfuerzos"
        If (t.Chequeo_EB_I_Bot_Esf = nr AndAlso t.Chequeo_EB_I_Bot_Def = rq) OrElse (t.Chequeo_EB_D_Bot_Esf = nr AndAlso t.Chequeo_EB_D_Bot_Def = rq) Then Return "Requiere por deformaciones"
        Return "-"
    End Function

    ''' <summary>Colocado / requerido; NaN si no hay requerido.</summary>
    Public Shared Function Relacion(col As Double, req As Double) As Double
        If req <= 0 OrElse Double.IsNaN(req) OrElse Double.IsNaN(col) Then Return Double.NaN
        Return col / req
    End Function

    Private Shared Function MinConDato(a As Double, b As Double) As Double
        If Double.IsNaN(a) Then Return b
        If Double.IsNaN(b) Then Return a
        Return Math.Min(a, b)
    End Function

    Private Shared Function CDCortante(sec As SeccionMuro) As Double
        Return If(sec.F_Cortante > 0 AndAlso sec.F_Cortante < 99, CDbl(sec.F_Cortante), Double.NaN)
    End Function

    ' ── Encabezado de dos filas con grupos ───────────────────────────────

    Private Shared Sub Encabezado(ws As IXLWorksheet, grupos As IList(Of (Titulo As String, Columnas As String())))
        Dim c = 1
        For Each gr In grupos
            Dim c0 = c
            For Each h In gr.Columnas
                ws.Cell(2, c).Value = h
                c += 1
            Next
            If gr.Columnas.Length = 1 AndAlso String.IsNullOrEmpty(gr.Titulo) Then
                ws.Range(1, c0, 2, c0).Merge()
                ws.Cell(1, c0).Value = gr.Columnas(0)
            Else
                ws.Range(1, c0, 1, c - 1).Merge()
                ws.Cell(1, c0).Value = gr.Titulo
            End If
        Next
        With ws.Range(1, 1, 2, c - 1).Style
            .Fill.BackgroundColor = ReporteHelpers.XlEncabezado
            .Font.FontColor = XLColor.White
            .Font.Bold = True
            .Alignment.Horizontal = XLAlignmentHorizontalValues.Center
            .Alignment.Vertical = XLAlignmentVerticalValues.Center
            .Alignment.WrapText = True
            .Border.OutsideBorder = XLBorderStyleValues.Thin
            .Border.InsideBorder = XLBorderStyleValues.Thin
            .Border.OutsideBorderColor = XLColor.White
            .Border.InsideBorderColor = XLColor.White
        End With
        ws.Row(2).Height = 32
    End Sub

    Private Shared Sub Terminar(ws As IXLWorksheet, nCols As Integer, ultimaFila As Integer)
        ws.Style.Font.FontName = "Arial"
        ws.Style.Font.FontSize = 10
        If ultimaFila >= 3 Then
            ws.Range(3, 1, ultimaFila, nCols).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
            ws.Range(3, 1, ultimaFila, nCols).Style.Border.OutsideBorder = XLBorderStyleValues.Thin
            ws.Range(3, 1, ultimaFila, nCols).Style.Border.InsideBorder = XLBorderStyleValues.Hair
            ws.Range(2, 1, ultimaFila, nCols).SetAutoFilter()
        End If
        ws.Columns(1, nCols).Width = 13
        ws.SheetView.FreezeRows(2)
        ws.SheetView.FreezeColumns(2)
        ws.ShowGridLines = False
    End Sub

    Public Const NOTA_LV_DEMANDA As String =
        "LV requerido calculado por demanda: máx(Lw, Mu/(4·Vu)) en la base del muro (NSR-10 C.21.9.6.2), solo donde se requiere elemento de borde por deformaciones. " &
        "No es la suma de las alturas de los pisos que lo requieren."

    ''' <summary>
    ''' LV requerido de un extremo. Por defecto, el mayor entre deformaciones y esfuerzos (alturas de
    ''' los pisos que requieren). Con <paramref name="porDemanda"/>, máx(Lw, Mu/4Vu) de la base
    ''' (MuroCService.LvPorDemanda) si ese extremo requiere EB por deformaciones, y 0 si no.
    ''' </summary>
    Public Shared Function LvRequerido(m As Muro, izquierdo As Boolean, porDemanda As Boolean) As Single
        Dim reqDef = If(izquierdo, m.LV_EB_I_Req_Def, m.LV_EB_D_Req_Def)
        If porDemanda Then Return If(reqDef > 0, MuroCService.LvPorDemanda(m), 0.0F)
        Return Math.Max(reqDef, If(izquierdo, m.LV_EB_I_Req_Esf, m.LV_EB_D_Req_Esf))
    End Function

    ' ── Resumen: una fila por muro ───────────────────────────────────────

    ''' <param name="lvPorDemanda">cMuros.LvReportePorDemanda(): LV requerido = máx(Lw, Mu/4Vu).</param>
    Public Shared Function ResumenPorMuro(muros As IEnumerable(Of Muro), Optional lvPorDemanda As Boolean = False) As XLWorkbook
        Dim wb As New XLWorkbook()
        Dim ws = wb.Worksheets.Add("Revisión de Capacidad")
        Encabezado(ws, {
            ("", {"Muro - REV"}), ("", {"Muro - DIS"}), ("", {"Lw (m)"}), ("", {"tw (m)"}),
            ("Flexo-compresión (piso que gobierna)", {"Piso", "ρ req (%)", "ρ col (%)", "ρcol/ρreq", "C/D diagrama", "C/D definitivo"}),
            ("Cortante (piso que gobierna)", {"Piso", "Av req (mm²/m)", "Av col (mm²/m)", "Av col/req", "C/D φVn/Vu"}),
            ("Elementos de borde (sección de base)", {"Chequeo", "LH req (m)", "LH col (m)", "LH col/req", If(lvPorDemanda, "LV req = máx(Lw, Mu/4Vu) (m)", "LV req (m)"), "LV col (m)", "LV col/req",
                                                      "Ash req (mm²)", "Ash col (mm²)", "Ash col/req"})})
        Const N As Integer = 25
        Dim r = 3
        For Each m In MurosResumenService.MurosCalculados(If(muros, Enumerable.Empty(Of Muro)()))
            Dim secs = m.Lista_Secciones.Where(Function(s) s IsNot Nothing).ToList()
            If secs.Count = 0 Then Continue For
            ws.Cell(r, 1).Value = If(m.Name, "")
            ws.Cell(r, 2).Value = If(m.Label, "")
            ReporteHelpers.EscribirValor(ws.Cell(r, 3), m.Lw)
            ReporteHelpers.EscribirValor(ws.Cell(r, 4), m.tw)

            ' Flexo: la sección y el extremo con menor factor definitivo.
            Dim gobF As SeccionMuro = Nothing, extF As FlexoFactores = Nothing, esTopF = True, fMin = Double.NaN
            For Each s In secs
                For Each top In {True, False}
                    Dim ff = MurosResumenService.FlexoExtremo(s, top)
                    If Not Double.IsNaN(ff.FDef) AndAlso (Double.IsNaN(fMin) OrElse ff.FDef < fMin) Then fMin = ff.FDef : gobF = s : extF = ff : esTopF = top
                Next
            Next
            If gobF IsNot Nothing Then
                ws.Cell(r, 5).Value = gobF.Piso & If(esTopF, " (Top)", " (Bot)")
                ReporteHelpers.EscribirValor(ws.Cell(r, 6), If(esTopF, gobF.Cuantia_Top_Req, gobF.Cuantia_Bot_Req), "0.000")
                ReporteHelpers.EscribirValor(ws.Cell(r, 7), If(esTopF, gobF.Cuantia_Top_Col, gobF.Cuantia_Bot_Col), "0.000")
                ReporteHelpers.EscribirValor(ws.Cell(r, 8), extF.FCuantia)
                ReporteHelpers.EscribirValor(ws.Cell(r, 9), extF.FDI)
                ReporteHelpers.EscribirFactor(ws.Cell(r, 10), extF.FDef)
            Else
                ws.Cell(r, 5).Value = "-"
                For c = 6 To 10 : ReporteHelpers.EscribirFactor(ws.Cell(r, c), Double.NaN) : Next
            End If

            ' Cortante: la sección con menor Av col/req (como antes); también su C/D por resistencia.
            Dim gobV = secs.OrderBy(Function(s)
                                        Dim f = Relacion(s.AsH_Col, s.AsH_Req_Top)
                                        Return If(Double.IsNaN(f), Double.MaxValue, f)
                                    End Function).First()
            ws.Cell(r, 11).Value = gobV.Piso
            ReporteHelpers.EscribirValor(ws.Cell(r, 12), gobV.AsH_Req_Top)
            ReporteHelpers.EscribirValor(ws.Cell(r, 13), gobV.AsH_Col)
            ReporteHelpers.EscribirFactor(ws.Cell(r, 14), Relacion(gobV.AsH_Col, gobV.AsH_Req_Top))
            ReporteHelpers.EscribirFactor(ws.Cell(r, 15), CDCortante(gobV))

            ' EB en la base: peor extremo de cada revisión.
            Dim b = SeccionBase(m)
            ws.Cell(r, 16).Value = TextoChequeoEB(b)
            Dim lhI = Relacion(b.EB_I_Bot.L_EB, b.EB_I_Bot.L_EB_Req), lhD = Relacion(b.EB_D_Bot.L_EB, b.EB_D_Bot.L_EB_Req)
            Dim usaD = Not Double.IsNaN(lhD) AndAlso (Double.IsNaN(lhI) OrElse lhD < lhI)
            Dim ebLH = If(usaD, b.EB_D_Bot, b.EB_I_Bot)
            ReporteHelpers.EscribirValor(ws.Cell(r, 17), ebLH.L_EB_Req)
            ReporteHelpers.EscribirValor(ws.Cell(r, 18), If(Double.IsNaN(MinConDato(lhI, lhD)), Math.Max(b.EB_I_Bot.L_EB, b.EB_D_Bot.L_EB), ebLH.L_EB))
            ReporteHelpers.EscribirFactor(ws.Cell(r, 19), MinConDato(lhI, lhD))

            Dim lvReqI = LvRequerido(m, True, lvPorDemanda), lvReqD = LvRequerido(m, False, lvPorDemanda)
            Dim lvI = Relacion(m.LV_EB_I_Col_Esp, lvReqI), lvD = Relacion(m.LV_EB_D_Col_Esp, lvReqD)
            Dim lvUsaD = Not Double.IsNaN(lvD) AndAlso (Double.IsNaN(lvI) OrElse lvD < lvI)
            ReporteHelpers.EscribirValor(ws.Cell(r, 20), If(lvUsaD, lvReqD, lvReqI))
            ReporteHelpers.EscribirValor(ws.Cell(r, 21), If(lvUsaD, m.LV_EB_D_Col_Esp, m.LV_EB_I_Col_Esp))
            ReporteHelpers.EscribirFactor(ws.Cell(r, 22), MinConDato(lvI, lvD))

            Dim ashI = Relacion(b.EB_I_Bot.RefH.Acero_T, b.EB_I_Bot.RefH_Req), ashD = Relacion(b.EB_D_Bot.RefH.Acero_T, b.EB_D_Bot.RefH_Req)
            Dim ashUsaD = Not Double.IsNaN(ashD) AndAlso (Double.IsNaN(ashI) OrElse ashD < ashI)
            Dim ebAsh = If(ashUsaD, b.EB_D_Bot, b.EB_I_Bot)
            ReporteHelpers.EscribirValor(ws.Cell(r, 23), ebAsh.RefH_Req)
            ReporteHelpers.EscribirValor(ws.Cell(r, 24), ebAsh.RefH.Acero_T)
            ReporteHelpers.EscribirFactor(ws.Cell(r, 25), MinConDato(ashI, ashD))
            r += 1
        Next
        Terminar(ws, N, r - 1)
        If lvPorDemanda Then
            ws.Row(2).Height = 45
            ws.Cell(r + 1, 1).Value = NOTA_LV_DEMANDA
            ws.Cell(r + 1, 1).Style.Font.Italic = True
        End If
        Return wb
    End Function

    ' ── Completo: una fila por muro × piso ───────────────────────────────

    Public Shared Function CompletoPorSeccion(muros As IEnumerable(Of Muro)) As XLWorkbook
        Dim wb As New XLWorkbook()
        Dim ws = wb.Worksheets.Add("Revisión de Capacidad")
        Encabezado(ws, {
            ("", {"Muro - REV"}), ("", {"Muro - DIS"}), ("", {"Piso"}),
            ("Flexo-compresión (extremo que gobierna)", {"As col (mm²)", "ρ col (%)", "As req (mm²)", "ρ req (%)", "ρcol/ρreq", "C/D diagrama", "C/D definitivo"}),
            ("Cortante", {"Av req (mm²/m)", "Av col (mm²/m)", "Av col/req", "C/D φVn/Vu"}),
            ("Elementos de borde (extremo inferior de la sección)", {"Chequeo", "LH I col (m)", "LH I req (m)", "Chequeo LH I", "LH D col (m)", "LH D req (m)", "Chequeo LH D",
                                                                     "Tipo req I", "Tipo col I", "Ash req I (mm²)", "Ash col I (mm²)", "Chequeo Ash I",
                                                                     "Tipo req D", "Tipo col D", "Ash req D (mm²)", "Ash col D (mm²)", "Chequeo Ash D"})})
        Const N As Integer = 31
        Dim u = Funciones_00_Varias.UMBRAL_CD
        Dim r = 3
        For Each m In MurosResumenService.MurosCalculados(If(muros, Enumerable.Empty(Of Muro)()))
            For Each t In m.Lista_Secciones
                If t Is Nothing Then Continue For
                ws.Cell(r, 1).Value = If(m.Name, "")
                ws.Cell(r, 2).Value = If(m.Label, "")
                ws.Cell(r, 3).Value = If(t.Piso, "")

                ' Extremo con menor factor definitivo; As con el área con que se calculó ρ.
                Dim fT = MurosResumenService.FlexoExtremo(t, True), fB = MurosResumenService.FlexoExtremo(t, False)
                Dim usaB = Not Double.IsNaN(fB.FDef) AndAlso (Double.IsNaN(fT.FDef) OrElse fB.FDef < fT.FDef)
                Dim ff = If(usaB, fB, fT)
                Dim area = MurosResumenService.AreaBruta(t)
                Dim rhoC As Double = If(usaB, t.Cuantia_Bot_Col, t.Cuantia_Top_Col), rhoR As Double = If(usaB, t.Cuantia_Bot_Req, t.Cuantia_Top_Req)
                ReporteHelpers.EscribirValor(ws.Cell(r, 4), rhoC / 100.0 * area * 1000000.0)
                ReporteHelpers.EscribirValor(ws.Cell(r, 5), rhoC, "0.000")
                ReporteHelpers.EscribirValor(ws.Cell(r, 6), rhoR / 100.0 * area * 1000000.0)
                ReporteHelpers.EscribirValor(ws.Cell(r, 7), rhoR, "0.000")
                ReporteHelpers.EscribirValor(ws.Cell(r, 8), ff.FCuantia)
                ReporteHelpers.EscribirValor(ws.Cell(r, 9), ff.FDI)
                ReporteHelpers.EscribirFactor(ws.Cell(r, 10), ff.FDef)

                ReporteHelpers.EscribirValor(ws.Cell(r, 11), t.AsH_Req_Top)
                ReporteHelpers.EscribirValor(ws.Cell(r, 12), t.AsH_Col)
                ReporteHelpers.EscribirFactor(ws.Cell(r, 13), Relacion(t.AsH_Col, t.AsH_Req_Top))
                ReporteHelpers.EscribirFactor(ws.Cell(r, 14), CDCortante(t))

                ws.Cell(r, 15).Value = TextoChequeoEB(t)
                Dim c = 16
                For Each eb In {t.EB_I_Bot, t.EB_D_Bot}
                    ReporteHelpers.EscribirValor(ws.Cell(r, c), eb.L_EB)
                    ReporteHelpers.EscribirValor(ws.Cell(r, c + 1), eb.L_EB_Req)
                    ReporteHelpers.EscribirEstado(ws.Cell(r, c + 2), eb.L_EB >= u * eb.L_EB_Req, "Cumple", "No cumple")
                    c += 3
                Next
                For Each eb In {t.EB_I_Bot, t.EB_D_Bot}
                    ws.Cell(r, c).Value = If(eb.Tipo_EB_Req, "")
                    ws.Cell(r, c + 1).Value = If(eb.Tipo_EB_Col, "")
                    ReporteHelpers.EscribirValor(ws.Cell(r, c + 2), eb.RefH_Req)
                    ReporteHelpers.EscribirValor(ws.Cell(r, c + 3), eb.RefH.Acero_T)
                    ReporteHelpers.EscribirEstado(ws.Cell(r, c + 4), eb.RefH_Req * u <= eb.RefH.Acero_T, "Cumple", "No cumple")
                    c += 5
                Next
                r += 1
            Next
        Next
        Terminar(ws, N, r - 1)
        Return wb
    End Function
End Class
