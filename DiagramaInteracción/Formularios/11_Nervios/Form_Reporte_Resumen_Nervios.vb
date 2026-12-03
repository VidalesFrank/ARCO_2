Imports System.Drawing
Imports ClosedXML.Excel
Imports Svc = ARCO.NervioReporteService

' ═══════════════════════════════════════════════════════════════════════════════
'  Reporte de Revisión — Módulo 11 Nervios / Losas Nervadas
'  Flexión (C/D por zona) + Cortante (φVn vs Vu por extremo) + Resumen Completo
'  (una fila por nervio). Toda la decisión (qué entra, qué C/D, quién cumple)
'  vive en NervioReporteService; aquí solo se pinta.
' ═══════════════════════════════════════════════════════════════════════════════
Public Class Form_Reporte_Resumen_Nervios
    Inherits Form

    Public Property Nervios As cNervios

    Private ReadOnly ColorEncabezado As Color = ReporteGridHelpers.ColorEncabezado
    Private ReadOnly ColorFilaPar As Color = Color.FromArgb(248, 248, 248)

    ' ── Grids ─────────────────────────────────────────────────────────────────
    Private WithEvents DgvFlexion As New DataGridView()
    Private WithEvents DgvCortante As New DataGridView()
    Private WithEvents DgvCompleto As New DataGridView()
    Private WithEvents _chkSoloObs As New CheckBox()
    Private _lblResumenCompleto As Label
    Private _tabs As TabControl

    ' =========================================================================
    Public Sub New()

        Me.Text = "Reporte de Revisión — Nervios / Losas Nervadas"
        Me.Size = New Size(1450, 820)
        Me.MinimumSize = New Size(1000, 620)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.BackColor = Color.White
        Me.Font = New Font("Segoe UI", 10)

        _tabs = New TabControl()
        _tabs.Dock = DockStyle.Fill
        _tabs.Font = New Font("Segoe UI", 10, FontStyle.Bold)
        _tabs.Padding = New Point(16, 6)

        ' Tab 1: Revisión Flexión
        Dim tabFlex As New TabPage("  Revisión Flexión  ") With {
            .BackColor = Color.White, .UseVisualStyleBackColor = False}
        DgvFlexion.Dock = DockStyle.Fill
        EstilarGrid(DgvFlexion)
        tabFlex.Controls.Add(DgvFlexion)
        _tabs.TabPages.Add(tabFlex)

        ' Tab 2: Revisión Cortante
        Dim tabCor As New TabPage("  Revisión Cortante  ") With {
            .BackColor = Color.White, .UseVisualStyleBackColor = False}
        DgvCortante.Dock = DockStyle.Fill
        EstilarGrid(DgvCortante)
        tabCor.Controls.Add(DgvCortante)
        _tabs.TabPages.Add(tabCor)

        ' Tab 3: Resumen Completo (una fila por nervio)
        Dim tabComp As New TabPage("  Resumen Completo  ") With {
            .BackColor = Color.White, .UseVisualStyleBackColor = False}
        DgvCompleto.Dock = DockStyle.Fill
        EstilarGrid(DgvCompleto)
        tabComp.Controls.Add(DgvCompleto)
        Dim cabecera As New Panel() With {.Dock = DockStyle.Top, .Height = 36, .BackColor = Color.FromArgb(60, 60, 60)}
        _lblResumenCompleto = New Label() With {
            .Dock = DockStyle.Fill,
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 10, FontStyle.Bold),
            .TextAlign = ContentAlignment.MiddleLeft
        }
        cabecera.Controls.Add(_lblResumenCompleto)
        tabComp.Controls.Add(cabecera)
        _tabs.TabPages.Add(tabComp)

        Me.Controls.Add(_tabs)

        ' ── Barra inferior ────────────────────────────────────────────────────
        Dim barra As New Panel() With {
            .Dock = DockStyle.Bottom,
            .Height = 54,
            .BackColor = Color.FromArgb(245, 245, 245),
            .Padding = New Padding(10, 9, 10, 9)
        }

        _chkSoloObs.Text = "Solo elementos con observaciones (C/D < 0.90)"
        _chkSoloObs.AutoSize = True
        _chkSoloObs.Location = New Point(10, 16)
        _chkSoloObs.Font = New Font("Segoe UI", 10)
        barra.Controls.Add(_chkSoloObs)

        Dim btnActualizar As New Button() With {
            .Text = "Actualizar",
            .Size = New Size(120, 36),
            .Location = New Point(350, 9),
            .FlatStyle = FlatStyle.Flat,
            .BackColor = ColorEncabezado,
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 10, FontStyle.Bold),
            .Cursor = Cursors.Hand
        }
        btnActualizar.FlatAppearance.BorderSize = 0
        AddHandler btnActualizar.Click, Sub(s, ev) CargarTodo()
        barra.Controls.Add(btnActualizar)

        Dim btnExportar As New Button() With {
            .Text = "Exportar a Excel",
            .Size = New Size(160, 36),
            .Location = New Point(480, 9),
            .FlatStyle = FlatStyle.Flat,
            .BackColor = Color.FromArgb(21, 130, 70),
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 10, FontStyle.Bold),
            .Cursor = Cursors.Hand
        }
        btnExportar.FlatAppearance.BorderSize = 0
        AddHandler btnExportar.Click, AddressOf BtnExportar_Click
        barra.Controls.Add(btnExportar)

        Me.Controls.Add(barra)

        AddHandler Me.Load, AddressOf Form_Load
        AddHandler _chkSoloObs.CheckedChanged, Sub(s, ev) CargarTodo()

    End Sub

    ' =========================================================================
    ' CARGA
    ' =========================================================================

    Private Sub Form_Load(sender As Object, e As EventArgs)
        CargarTodo()
    End Sub

    Private Sub CargarTodo()
        If Nervios Is Nothing Then Return
        CargarFlexion()
        CargarCortante()
        CargarCompleto()
    End Sub

    ''' <summary>Tramos calculados, en orden: (nervio, tramo).</summary>
    Private Iterator Function TramosCalculados() As IEnumerable(Of Tuple(Of cNervio, cFrameNervio))
        If Nervios Is Nothing OrElse Nervios.Elementos Is Nothing Then Return
        For Each nerv In Nervios.Elementos
            For Each fn In nerv.Frames
                If Svc.TramoCalculado(fn) Then Yield Tuple.Create(nerv, fn)
            Next
        Next
    End Function

    ' ── REVISIÓN FLEXIÓN ──────────────────────────────────────────────────────

    Private Sub CargarFlexion()
        Dim dgv = DgvFlexion
        dgv.Columns.Clear()
        dgv.Rows.Clear()

        AgregarColumna(dgv, "Piso", "Piso", 70)
        AgregarColumna(dgv, "Nervio", "Nervio", 140)
        AgregarColumna(dgv, "Tramo", "Tramo", 88)
        AgregarColumna(dgv, "AcSupI", "As Col Sup I (cm²)", 130)
        AgregarColumna(dgv, "ArSupI", "As Req Sup I (cm²)", 130)
        AgregarColumna(dgv, "CdSupI", "C/D Sup I", 80)
        AgregarColumna(dgv, "AcInfC", "As Col Inf C (cm²)", 130)
        AgregarColumna(dgv, "ArInfC", "As Req Inf C (cm²)", 130)
        AgregarColumna(dgv, "CdInfC", "C/D Inf C", 80)
        AgregarColumna(dgv, "AcSupD", "As Col Sup D (cm²)", 130)
        AgregarColumna(dgv, "ArSupD", "As Req Sup D (cm²)", 130)
        AgregarColumna(dgv, "CdSupD", "C/D Sup D", 80)
        AgregarColumna(dgv, "Obs", "Observaciones", 280)

        Dim idx As Integer = 0
        For Each t In TramosCalculados()
            Dim nerv = t.Item1, fn = t.Item2
            If _chkSoloObs.Checked AndAlso Svc.CumpleFlexionTramo(fn) Then Continue For

            Dim row = dgv.Rows(dgv.Rows.Add())
            If idx Mod 2 = 1 Then row.DefaultCellStyle.BackColor = ColorFilaPar

            row.Cells("Piso").Value = nerv.Piso
            row.Cells("Nervio").Value = Svc.NombreNervio(nerv)
            row.Cells("Tramo").Value = Svc.TramoLabel(fn)

            row.Cells("AcSupI").Value = TextoArea(fn.As_Prov_Sup_I)
            row.Cells("ArSupI").Value = TextoArea(fn.As_Req_Sup_I)
            AsignarCD(row.Cells("CdSupI"), Svc.CDNegI(fn))
            row.Cells("AcInfC").Value = TextoArea(fn.As_Prov_Inf_C)
            row.Cells("ArInfC").Value = TextoArea(fn.As_Req_Inf_C)
            AsignarCD(row.Cells("CdInfC"), Svc.CDPosC(fn))
            row.Cells("AcSupD").Value = TextoArea(fn.As_Prov_Sup_D)
            row.Cells("ArSupD").Value = TextoArea(fn.As_Req_Sup_D)
            AsignarCD(row.Cells("CdSupD"), Svc.CDNegD(fn))

            row.Cells("Obs").Value = Svc.ObservacionFlexion(fn)
            row.Cells("Obs").Style.Alignment = DataGridViewContentAlignment.MiddleLeft
            idx += 1
        Next
    End Sub

    ' ── REVISIÓN CORTANTE ─────────────────────────────────────────────────────

    Private Sub CargarCortante()
        Dim dgv = DgvCortante
        dgv.Columns.Clear()
        dgv.Rows.Clear()

        AgregarColumna(dgv, "Piso", "Piso", 70)
        AgregarColumna(dgv, "Nervio", "Nervio", 140)
        AgregarColumna(dgv, "Tramo", "Tramo", 88)
        AgregarColumna(dgv, "VuI", "Vu I (kN)", 90)
        AgregarColumna(dgv, "VnI", "φVn I (kN)", 90)
        AgregarColumna(dgv, "CdI", "C/D I", 78)
        AgregarColumna(dgv, "VuD", "Vu D (kN)", 90)
        AgregarColumna(dgv, "VnD", "φVn D (kN)", 90)
        AgregarColumna(dgv, "CdD", "C/D D", 78)
        AgregarColumna(dgv, "Estado", "Estado", 85)

        Dim idx As Integer = 0
        For Each t In TramosCalculados()
            Dim nerv = t.Item1, fn = t.Item2
            If Not Svc.CortanteCalculado(fn) Then Continue For
            Dim cumple = Svc.CumpleCortanteTramo(fn)
            If _chkSoloObs.Checked AndAlso cumple Then Continue For

            Dim row = dgv.Rows(dgv.Rows.Add())
            If idx Mod 2 = 1 Then row.DefaultCellStyle.BackColor = ColorFilaPar

            row.Cells("Piso").Value = nerv.Piso
            row.Cells("Nervio").Value = Svc.NombreNervio(nerv)
            row.Cells("Tramo").Value = Svc.TramoLabel(fn)
            row.Cells("VuI").Value = Math.Round(fn.Vu_I, 2).ToString("F2")
            row.Cells("VnI").Value = If(fn.PhiVn_I > 0, Math.Round(fn.PhiVn_I, 2).ToString("F2"), "—")
            AsignarCD(row.Cells("CdI"), Svc.CDCorI(fn))
            row.Cells("VuD").Value = Math.Round(fn.Vu_D, 2).ToString("F2")
            row.Cells("VnD").Value = If(fn.PhiVn_D > 0, Math.Round(fn.PhiVn_D, 2).ToString("F2"), "—")
            AsignarCD(row.Cells("CdD"), Svc.CDCorD(fn))
            AsignarEstado(row.Cells("Estado"), If(cumple, Svc.EstadoRevision.OK, Svc.EstadoRevision.Revisar))
            idx += 1
        Next
    End Sub

    ' ── RESUMEN COMPLETO ──────────────────────────────────────────────────────

    Private Sub CargarCompleto()
        Dim dgv = DgvCompleto
        dgv.Columns.Clear()
        dgv.Rows.Clear()

        AgregarColumna(dgv, "Piso", "Piso", 70)
        AgregarColumna(dgv, "Nervio", "Nervio", 140)
        AgregarColumna(dgv, "Frames", "Frames ETABS", 180)
        AgregarColumna(dgv, "Tramos", "Tramos calc.", 90)
        AgregarColumna(dgv, "CdNeg", "C/D M- mín", 95)
        AgregarColumna(dgv, "CdPos", "C/D M+ mín", 95)
        AgregarColumna(dgv, "CdCor", "C/D V mín", 95)
        AgregarColumna(dgv, "Gobierna", "Gobierna", 200)
        AgregarColumna(dgv, "EstFlex", "Flexión", 85)
        AgregarColumna(dgv, "EstCor", "Cortante", 85)
        AgregarColumna(dgv, "Estado", "Estado", 90)

        Dim filas = Svc.ResumenCompleto(Nervios)
        Dim idx As Integer = 0
        For Each f In filas
            If _chkSoloObs.Checked AndAlso f.Estado = Svc.EstadoRevision.OK Then Continue For

            Dim row = dgv.Rows(dgv.Rows.Add())
            If idx Mod 2 = 1 Then row.DefaultCellStyle.BackColor = ColorFilaPar

            row.Cells("Piso").Value = f.Piso
            row.Cells("Nervio").Value = f.Nombre
            row.Cells("Frames").Value = f.FramesEtabs
            row.Cells("Tramos").Value = f.TramosTexto
            AsignarCD(row.Cells("CdNeg"), f.CDNegMin)
            AsignarCD(row.Cells("CdPos"), f.CDPosMin)
            AsignarCD(row.Cells("CdCor"), f.CDCortanteMin)
            row.Cells("Gobierna").Value = If(f.Gobierna = "", "—", f.Gobierna)
            row.Cells("Gobierna").Style.Alignment = DataGridViewContentAlignment.MiddleLeft
            AsignarEstado(row.Cells("EstFlex"), f.EstadoFlexion)
            AsignarEstado(row.Cells("EstCor"), f.EstadoCortante)
            AsignarEstado(row.Cells("Estado"), f.Estado)
            idx += 1
        Next

        Dim nOK = filas.Where(Function(f) f.Estado = Svc.EstadoRevision.OK).Count()
        Dim nRev = filas.Where(Function(f) f.Estado = Svc.EstadoRevision.Revisar).Count()
        Dim nPend = filas.Where(Function(f) f.Estado = Svc.EstadoRevision.Pendiente).Count()
        Dim nSinCalc = Nervios.Elementos.Count - filas.Count
        Dim txt = $"  {filas.Count} nervios revisados · OK: {nOK} · Revisar: {nRev} · Pendiente: {nPend}"
        If nSinCalc > 0 Then txt &= $" · Sin calcular (no listados): {nSinCalc}"
        _lblResumenCompleto.Text = txt
    End Sub

    ' =========================================================================
    ' EXPORTAR EXCEL — ClosedXML
    ' =========================================================================

    Private Sub BtnExportar_Click(sender As Object, e As EventArgs)
        If Nervios Is Nothing OrElse Nervios.Elementos.Count = 0 Then
            MessageBox.Show("No hay datos para exportar.", "Sin datos",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim dlg As New SaveFileDialog() With {
            .Filter = "Excel (*.xlsx)|*.xlsx",
            .FileName = $"ARCO_Nervios_Reporte_{DateTime.Now:yyyyMMdd}",
            .Title = "Exportar Reporte de Nervios"
        }
        If dlg.ShowDialog() <> DialogResult.OK Then Return

        Try
            Me.Cursor = Cursors.WaitCursor
            Using wb As New XLWorkbook()
                ExportarHojaFlexion(wb)
                ExportarHojaCortante(wb)
                ExportarHojaCompleto(wb)
                wb.SaveAs(dlg.FileName)
            End Using
            Me.Cursor = Cursors.Default
            MessageBox.Show("Reporte exportado correctamente." & vbCrLf & dlg.FileName,
                            "Exportar", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Catch ex As Exception
            Me.Cursor = Cursors.Default
            Logger.Error(ex, "Form_Reporte_Resumen_Nervios.Exportar", dlg.FileName)
            MessageBox.Show("Error al exportar: " & ex.Message, "Error",
                            MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    ' El Excel siempre lleva todo (no aplica el filtro "solo con observaciones"),
    ' igual que antes: es el registro de la revisión.

    Private Sub ExportarHojaFlexion(wb As XLWorkbook)
        Dim ws = wb.Worksheets.Add("Revisión Flexión")
        Dim enc = {"Piso", "Nervio", "Tramo",
                   "As Col Sup I (cm2)", "As Req Sup I (cm2)", "C/D Sup I",
                   "As Col Inf C (cm2)", "As Req Inf C (cm2)", "C/D Inf C",
                   "As Col Sup D (cm2)", "As Req Sup D (cm2)", "C/D Sup D",
                   "Observaciones"}
        ReporteHelpers.EscribirEncabezados(ws, 1, enc)
        Dim fila As Integer = 2

        For Each t In TramosCalculados()
            Dim nerv = t.Item1, fn = t.Item2
            ws.Cell(fila, 1).Value = nerv.Piso
            ws.Cell(fila, 2).Value = Svc.NombreNervio(nerv)
            ws.Cell(fila, 3).Value = Svc.TramoLabel(fn)
            EscribirArea(ws.Cell(fila, 4), fn.As_Prov_Sup_I)
            EscribirArea(ws.Cell(fila, 5), fn.As_Req_Sup_I)
            EscribirFactor(ws.Cell(fila, 6), Svc.CDNegI(fn))
            EscribirArea(ws.Cell(fila, 7), fn.As_Prov_Inf_C)
            EscribirArea(ws.Cell(fila, 8), fn.As_Req_Inf_C)
            EscribirFactor(ws.Cell(fila, 9), Svc.CDPosC(fn))
            EscribirArea(ws.Cell(fila, 10), fn.As_Prov_Sup_D)
            EscribirArea(ws.Cell(fila, 11), fn.As_Req_Sup_D)
            EscribirFactor(ws.Cell(fila, 12), Svc.CDNegD(fn))
            ws.Cell(fila, 13).Value = Svc.ObservacionFlexion(fn)
            ws.Cell(fila, 13).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left

            EstilarFilaDatos(ws, fila, enc.Length)
            fila += 1
        Next

        CerrarHoja(ws, fila, enc.Length)
    End Sub

    Private Sub ExportarHojaCortante(wb As XLWorkbook)
        Dim ws = wb.Worksheets.Add("Revisión Cortante")
        Dim enc = {"Piso", "Nervio", "Tramo",
                   "Vu I (kN)", "φVn I (kN)", "C/D I",
                   "Vu D (kN)", "φVn D (kN)", "C/D D",
                   "Estado"}
        ReporteHelpers.EscribirEncabezados(ws, 1, enc)
        Dim fila As Integer = 2

        For Each t In TramosCalculados()
            Dim nerv = t.Item1, fn = t.Item2
            If Not Svc.CortanteCalculado(fn) Then Continue For

            ws.Cell(fila, 1).Value = nerv.Piso
            ws.Cell(fila, 2).Value = Svc.NombreNervio(nerv)
            ws.Cell(fila, 3).Value = Svc.TramoLabel(fn)
            ws.Cell(fila, 4).Value = Math.Round(fn.Vu_I, 2)
            EscribirArea(ws.Cell(fila, 5), fn.PhiVn_I)
            EscribirFactor(ws.Cell(fila, 6), Svc.CDCorI(fn))
            ws.Cell(fila, 7).Value = Math.Round(fn.Vu_D, 2)
            EscribirArea(ws.Cell(fila, 8), fn.PhiVn_D)
            EscribirFactor(ws.Cell(fila, 9), Svc.CDCorD(fn))
            EscribirEstado(ws.Cell(fila, 10),
                           If(Svc.CumpleCortanteTramo(fn), Svc.EstadoRevision.OK, Svc.EstadoRevision.Revisar))

            EstilarFilaDatos(ws, fila, enc.Length)
            fila += 1
        Next

        CerrarHoja(ws, fila, enc.Length)
    End Sub

    Private Sub ExportarHojaCompleto(wb As XLWorkbook)
        Dim ws = wb.Worksheets.Add("Resumen Completo")
        Dim enc = {"Piso", "Nervio", "Frames ETABS", "Tramos calc.",
                   "C/D M- mín", "C/D M+ mín", "C/D V mín", "Gobierna",
                   "Flexión", "Cortante", "Estado"}
        ReporteHelpers.EscribirEncabezados(ws, 1, enc)
        Dim fila As Integer = 2

        For Each f In Svc.ResumenCompleto(Nervios)
            ws.Cell(fila, 1).Value = f.Piso
            ws.Cell(fila, 2).Value = f.Nombre
            ws.Cell(fila, 3).Value = f.FramesEtabs
            ws.Cell(fila, 4).Value = f.TramosTexto
            EscribirFactor(ws.Cell(fila, 5), f.CDNegMin)
            EscribirFactor(ws.Cell(fila, 6), f.CDPosMin)
            EscribirFactor(ws.Cell(fila, 7), f.CDCortanteMin)
            ws.Cell(fila, 8).Value = If(f.Gobierna = "", "-", f.Gobierna)
            EscribirEstado(ws.Cell(fila, 9), f.EstadoFlexion)
            EscribirEstado(ws.Cell(fila, 10), f.EstadoCortante)
            EscribirEstado(ws.Cell(fila, 11), f.Estado)

            EstilarFilaDatos(ws, fila, enc.Length)
            ws.Cell(fila, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left
            fila += 1
        Next

        CerrarHoja(ws, fila, enc.Length)
    End Sub

    ' =========================================================================
    ' HELPERS
    ' =========================================================================

    Private Shared Function TextoArea(v As Double) As Object
        Return If(v > 0, CObj(Math.Round(v, 2)), "—")
    End Function

    Private Sub EstilarGrid(dgv As DataGridView)
        ReporteGridHelpers.EstilarGrid(dgv)
    End Sub

    Private Sub AgregarColumna(dgv As DataGridView, nombre As String, header As String, ancho As Integer)
        ReporteGridHelpers.AgregarColumna(dgv, nombre, header, ancho)
    End Sub

    ''' <summary>NaN = no aplica ("—"); 0.00 se muestra en rojo (demanda sin refuerzo).</summary>
    Private Sub AsignarCD(cell As DataGridViewCell, cd As Double)
        ReporteGridHelpers.AsignarCD(cell, cd)
    End Sub

    Private Sub AsignarEstado(cell As DataGridViewCell, e As Svc.EstadoRevision)
        Dim fondo As Color, texto As Color
        Select Case e
            Case Svc.EstadoRevision.OK
                fondo = ReporteGridHelpers.ColorOK : texto = ReporteGridHelpers.ColorOKTexto
            Case Svc.EstadoRevision.Revisar
                fondo = ReporteGridHelpers.ColorMal : texto = ReporteGridHelpers.ColorMalTexto
            Case Else
                fondo = ReporteGridHelpers.ColorAlerta : texto = ReporteGridHelpers.ColorAlertaTexto
        End Select
        ReporteGridHelpers.AsignarEstado(cell, Svc.TextoEstado(e), fondo, texto)
        cell.Style.Font = New Font("Segoe UI", 10, FontStyle.Bold)
    End Sub

    ' ── ClosedXML ─────────────────────────────────────────────────────────────

    ' ClosedXML 0.100+: .Value es XLCellValue y no acepta Object; por eso
    ' número y guion van por ramas separadas.
    Private Shared Sub EscribirArea(cell As IXLCell, v As Double)
        If v > 0 Then cell.Value = Math.Round(v, 2) Else cell.Value = "-"
    End Sub

    Private Shared Sub EscribirFactor(cell As IXLCell, cd As Double)
        ' NaN → "-" (lo resuelve EscribirFactor); 0 se escribe y queda en rojo.
        ReporteHelpers.EscribirFactor(cell, cd)
    End Sub

    Private Shared Sub EscribirEstado(cell As IXLCell, e As Svc.EstadoRevision)
        Select Case e
            Case Svc.EstadoRevision.OK
                ReporteHelpers.EscribirEstado(cell, Svc.TextoEstado(e), ReporteHelpers.XlOKFondo, ReporteHelpers.XlOKTexto)
            Case Svc.EstadoRevision.Revisar
                ReporteHelpers.EscribirEstado(cell, Svc.TextoEstado(e), ReporteHelpers.XlMalFondo, ReporteHelpers.XlMalTexto)
            Case Else
                ReporteHelpers.EscribirEstado(cell, Svc.TextoEstado(e), ReporteHelpers.XlAlertaFondo, ReporteHelpers.XlAlertaTexto)
        End Select
    End Sub

    Private Shared Sub EstilarFilaDatos(ws As IXLWorksheet, fila As Integer, numCols As Integer)
        ReporteHelpers.EstilarFilaDatos(ws, fila, numCols, fila Mod 2 = 1, columnasIzquierda:=3)
    End Sub

    Private Shared Sub CerrarHoja(ws As IXLWorksheet, fila As Integer, numCols As Integer)
        ReporteHelpers.AjustarColumnas(ws, numCols, columnaAncha:=3, anchoMinimo:=20)
        ReporteHelpers.AgregarBordesTabla(ws, 1, fila - 1, numCols)
    End Sub

End Class
