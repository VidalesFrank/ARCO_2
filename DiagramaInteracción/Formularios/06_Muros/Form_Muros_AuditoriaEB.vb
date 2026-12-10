Imports System.Drawing
Imports System.Windows.Forms
Imports ClosedXML.Excel

' ════════════════════════════════════════════════════════════════════════════
'  Form_Muros_AuditoriaEB — vista de auditoría del cálculo de EB
'
'  Para el muro seleccionado, muestra piso × combinación con los valores de
'  C (eje neutro) y Lh (longitud horizontal del EB) y marca cuál gobernó.
'  Al pie, el resumen vertical a nivel muro: LV_Req_Def, LV_Req_Esf, LV_Col.
'  Export a Excel reproducible para incluir en el informe de revisión.
'
'  Entrada: proyecto global (Form_00_PaginaPrincipal.proyecto).
'  Opcional: MuroPreseleccionado para abrir directo en un muro específico
'            (usado por el botón "Auditar EB" de Form_06_01_ResultadosMuros).
' ════════════════════════════════════════════════════════════════════════════
Public Class Form_Muros_AuditoriaEB
    Inherits Form

    Public Property MuroPreseleccionado As String = ""

    Private ReadOnly proyecto As Proyecto = Form_00_PaginaPrincipal.proyecto
    Private ReadOnly ColorEncabezado As Color = Color.FromArgb(87, 87, 87)
    Private ReadOnly ColorGobernante As Color = Color.FromArgb(255, 235, 170)       ' gobernante c
    Private ReadOnly ColorGobernanteLV As Color = Color.FromArgb(195, 220, 245)     ' gobernante LV_prescr
    Private ReadOnly ColorAmbosGob As Color = Color.FromArgb(220, 230, 180)         ' gobierna c y LV
    Private _chkMostrarTop As CheckBox
    Private _muroActual As Muro
    Private ReadOnly ColorCumple As Color = ColorTranslator.FromHtml("#006100")
    Private ReadOnly ColorMal As Color = ColorTranslator.FromHtml("#9C0006")

    Private _cbMuro As ComboBox
    Private _lblParams As Label
    Private _grid As DataGridView
    Private _panelResumen As TableLayoutPanel

    Private _lblLV_I_ReqDef As Label, _lblLV_D_ReqDef As Label
    Private _lblLV_I_ReqEsf As Label, _lblLV_D_ReqEsf As Label
    Private _lblLV_I_ReqTot As Label, _lblLV_D_ReqTot As Label
    Private _lblLV_I_ColEsp As Label, _lblLV_D_ColEsp As Label
    Private _lblLV_I_ColNoEsp As Label, _lblLV_D_ColNoEsp As Label
    Private _lblVeredicto_I As Label, _lblVeredicto_D As Label

    Public Sub New()
        Me.Text = "Auditoría del cálculo de elementos de borde"
        Me.Size = New Size(1200, 760)
        Me.MinimumSize = New Size(960, 600)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.BackColor = Color.White
        Me.Font = New Font("Segoe UI", 9.5)

        ' ── Encabezado ────────────────────────────────────────────────────────
        Dim panelTop As New Panel() With {.Dock = DockStyle.Top, .Height = 68, .BackColor = ColorEncabezado}

        Dim lblTit As New Label() With {
            .Text = "Auditoría C / Lh / LV — Muros",
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 13, FontStyle.Bold),
            .Location = New Point(14, 8),
            .AutoSize = True
        }
        panelTop.Controls.Add(lblTit)

        Dim lblMuro As New Label() With {
            .Text = "Muro:",
            .ForeColor = Color.White,
            .Location = New Point(14, 40),
            .AutoSize = True
        }
        panelTop.Controls.Add(lblMuro)

        _cbMuro = New ComboBox() With {
            .Location = New Point(70, 37),
            .Width = 180,
            .DropDownStyle = ComboBoxStyle.DropDownList
        }
        AddHandler _cbMuro.SelectedIndexChanged, AddressOf OnMuroChanged
        panelTop.Controls.Add(_cbMuro)

        _lblParams = New Label() With {
            .Location = New Point(280, 40),
            .AutoSize = True,
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 9, FontStyle.Italic)
        }
        panelTop.Controls.Add(_lblParams)

        _chkMostrarTop = New CheckBox() With {
            .Text = "Mostrar Top además de Bot",
            .ForeColor = Color.White,
            .Location = New Point(720, 38),
            .AutoSize = True,
            .Checked = False
        }
        AddHandler _chkMostrarTop.CheckedChanged, Sub(s, ev)
                                                      If _muroActual IsNot Nothing Then LlenarGridYResumen(_muroActual)
                                                  End Sub
        panelTop.Controls.Add(_chkMostrarTop)

        Me.Controls.Add(panelTop)

        ' ── Botones (bottom) ──────────────────────────────────────────────────
        Dim panelBot As New Panel() With {.Dock = DockStyle.Bottom, .Height = 46, .BackColor = Color.FromArgb(248, 248, 248)}
        Dim btnExport As New Button() With {
            .Text = "Exportar a Excel",
            .Size = New Size(140, 30),
            .Location = New Point(14, 8),
            .BackColor = Color.FromArgb(21, 96, 130),
            .ForeColor = Color.White,
            .FlatStyle = FlatStyle.Flat,
            .Font = New Font("Segoe UI", 9.5, FontStyle.Bold)
        }
        AddHandler btnExport.Click, AddressOf OnExport
        panelBot.Controls.Add(btnExport)

        Dim btnDump As New Button() With {
            .Text = "Dump combinaciones (CSV)",
            .Size = New Size(180, 30),
            .Location = New Point(160, 8),
            .FlatStyle = FlatStyle.Flat
        }
        AddHandler btnDump.Click, AddressOf OnDumpCombinaciones
        panelBot.Controls.Add(btnDump)

        Dim btnCerrar As New Button() With {
            .Text = "Cerrar",
            .Size = New Size(100, 30),
            .Location = New Point(350, 8),
            .FlatStyle = FlatStyle.Flat
        }
        AddHandler btnCerrar.Click, Sub(s, ev) Me.Close()
        panelBot.Controls.Add(btnCerrar)
        Me.Controls.Add(panelBot)

        ' ── Resumen (right panel) ────────────────────────────────────────────
        _panelResumen = New TableLayoutPanel() With {
            .Dock = DockStyle.Right,
            .Width = 300,
            .BackColor = Color.FromArgb(245, 245, 245),
            .Padding = New Padding(10, 10, 10, 10),
            .ColumnCount = 3,
            .RowCount = 8
        }
        _panelResumen.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50))
        _panelResumen.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 25))
        _panelResumen.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 25))
        For k = 0 To 7 : _panelResumen.RowStyles.Add(New RowStyle(SizeType.AutoSize)) : Next

        Dim headerFont = New Font("Segoe UI", 10, FontStyle.Bold)
        _panelResumen.Controls.Add(New Label() With {.Text = "Resumen vertical del muro", .Font = New Font("Segoe UI", 11, FontStyle.Bold), .AutoSize = True, .ForeColor = ColorEncabezado}, 0, 0)
        _panelResumen.SetColumnSpan(_panelResumen.Controls(0), 3)

        _panelResumen.Controls.Add(New Label() With {.Text = "", .AutoSize = True}, 0, 1)
        _panelResumen.Controls.Add(New Label() With {.Text = "I (m)", .Font = headerFont, .AutoSize = True, .TextAlign = ContentAlignment.MiddleCenter}, 1, 1)
        _panelResumen.Controls.Add(New Label() With {.Text = "D (m)", .Font = headerFont, .AutoSize = True, .TextAlign = ContentAlignment.MiddleCenter}, 2, 1)

        _lblLV_I_ReqDef = New Label() With {.AutoSize = True} : _lblLV_D_ReqDef = New Label() With {.AutoSize = True}
        _lblLV_I_ReqEsf = New Label() With {.AutoSize = True} : _lblLV_D_ReqEsf = New Label() With {.AutoSize = True}
        _lblLV_I_ReqTot = New Label() With {.AutoSize = True, .Font = New Font("Segoe UI", 9.5, FontStyle.Bold)}
        _lblLV_D_ReqTot = New Label() With {.AutoSize = True, .Font = New Font("Segoe UI", 9.5, FontStyle.Bold)}
        _lblLV_I_ColEsp = New Label() With {.AutoSize = True} : _lblLV_D_ColEsp = New Label() With {.AutoSize = True}
        _lblLV_I_ColNoEsp = New Label() With {.AutoSize = True} : _lblLV_D_ColNoEsp = New Label() With {.AutoSize = True}
        _lblVeredicto_I = New Label() With {.AutoSize = True, .Font = New Font("Segoe UI", 10, FontStyle.Bold)}
        _lblVeredicto_D = New Label() With {.AutoSize = True, .Font = New Font("Segoe UI", 10, FontStyle.Bold)}

        AgregarFilaResumen(2, "LV Req Def", _lblLV_I_ReqDef, _lblLV_D_ReqDef)
        AgregarFilaResumen(3, "LV Req Esf", _lblLV_I_ReqEsf, _lblLV_D_ReqEsf)
        AgregarFilaResumen(4, "LV Req Total", _lblLV_I_ReqTot, _lblLV_D_ReqTot)
        AgregarFilaResumen(5, "LV Col Esp", _lblLV_I_ColEsp, _lblLV_D_ColEsp)
        AgregarFilaResumen(6, "LV Col NoEsp", _lblLV_I_ColNoEsp, _lblLV_D_ColNoEsp)
        AgregarFilaResumen(7, "Veredicto", _lblVeredicto_I, _lblVeredicto_D)

        Me.Controls.Add(_panelResumen)

        ' ── Grid principal ───────────────────────────────────────────────────
        _grid = New DataGridView() With {
            .Dock = DockStyle.Fill,
            .ReadOnly = True,
            .AllowUserToAddRows = False,
            .AllowUserToDeleteRows = False,
            .RowHeadersVisible = False,
            .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            .BackgroundColor = Color.White,
            .BorderStyle = BorderStyle.None,
            .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            .AlternatingRowsDefaultCellStyle = New DataGridViewCellStyle With {.BackColor = Color.FromArgb(248, 248, 248)}
        }
        _grid.Columns.Add("Piso", "Piso")
        _grid.Columns.Add("Section", "Sec.")
        _grid.Columns.Add("Combo", "Combinación")
        _grid.Columns.Add("Pu", "Pu (kN)")
        _grid.Columns.Add("Mu", "Mu (kN·m)")
        _grid.Columns.Add("Vu", "Vu (kN)")
        _grid.Columns.Add("c", "c (m)")
        _grid.Columns.Add("c_lim", "c_lim (m)")
        _grid.Columns.Add("Lh", "Lh (m)")
        _grid.Columns.Add("Lw", "Lw (m)")
        _grid.Columns.Add("Mu4Vu", "Mu/(4·Vu) (m)")
        _grid.Columns.Add("LvPrescr", "LV = max(Lw, Mu/4Vu)")
        _grid.Columns.Add("SigmaI", "σ_I (MPa)")
        _grid.Columns.Add("SigmaD", "σ_D (MPa)")
        _grid.Columns.Add("Gob", "Gobierna")
        For Each col As DataGridViewColumn In _grid.Columns
            col.SortMode = DataGridViewColumnSortMode.NotSortable
            col.HeaderCell.Style.Font = New Font("Segoe UI", 9.5, FontStyle.Bold)
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
        Next
        _grid.Columns("Combo").DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft

        Me.Controls.Add(_grid)
        _grid.BringToFront()

        AddHandler Me.Load, AddressOf OnFormLoad
    End Sub

    Private Sub AgregarFilaResumen(fila As Integer, etiqueta As String, lblI As Label, lblD As Label)
        _panelResumen.Controls.Add(New Label() With {.Text = etiqueta, .AutoSize = True}, 0, fila)
        _panelResumen.Controls.Add(lblI, 1, fila)
        _panelResumen.Controls.Add(lblD, 2, fila)
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Carga inicial
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub OnFormLoad(sender As Object, e As EventArgs)
        If proyecto.Elementos.Muros.Lista_Muros Is Nothing OrElse proyecto.Elementos.Muros.Lista_Muros.Count = 0 Then
            MessageBox.Show("No hay muros cargados.", "Auditoría EB",
                             MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        For Each m In proyecto.Elementos.Muros.Lista_Muros
            _cbMuro.Items.Add(m.Name)
        Next

        Dim idx As Integer = IndiceDe(MuroPreseleccionado)
        If idx < 0 Then idx = 0
        _cbMuro.SelectedIndex = idx

        ActualizarParams()
    End Sub

    ''' <summary>Índice en el combo del muro por Name o, si no, por Label (Resultados usa Label). −1 si no está.</summary>
    Private Function IndiceDe(nombreOEtiqueta As String) As Integer
        If String.IsNullOrEmpty(nombreOEtiqueta) Then Return -1
        Dim idx = _cbMuro.Items.IndexOf(nombreOEtiqueta)
        If idx >= 0 Then Return idx
        Dim m = proyecto?.Elementos?.Muros?.Lista_Muros?.FirstOrDefault(Function(x) x IsNot Nothing AndAlso x.Label = nombreOEtiqueta)
        Return If(m Is Nothing, -1, _cbMuro.Items.IndexOf(m.Name))
    End Function

    ''' <summary>Muestra otro muro sin cerrar la ventana (la auditoría es no modal y sigue a Resultados).</summary>
    Public Sub MostrarMuro(nombreOEtiqueta As String)
        MuroPreseleccionado = nombreOEtiqueta
        If _cbMuro Is Nothing OrElse _cbMuro.Items.Count = 0 Then Return
        Dim idx = IndiceDe(nombreOEtiqueta)
        If idx >= 0 AndAlso idx <> _cbMuro.SelectedIndex Then _cbMuro.SelectedIndex = idx
    End Sub

    Private Sub ActualizarParams()
        Dim muros = proyecto.Elementos.Muros
        Dim met = muros.Opt_Metodo_EB.ToString()
        Dim fuente = muros.Opt_Fuente_C_Chequeo.ToString()
        _lblParams.Text = $"Método: {met}   |   Fuente c: {fuente}   |   φ c_lim: {muros.Opt_Factor_CLim:0.00}"
    End Sub

    Private Sub OnMuroChanged(sender As Object, e As EventArgs)
        Dim name = CStr(_cbMuro.SelectedItem)
        Dim muro = proyecto.Elementos.Muros.Lista_Muros.FirstOrDefault(Function(m) m.Name = name)
        If muro Is Nothing Then Return
        LlenarGridYResumen(muro)
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Núcleo: llenar grid + resumen
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub LlenarGridYResumen(muro As Muro)
        _muroActual = muro
        _grid.Rows.Clear()

        Dim muros = proyecto.Elementos.Muros
        Dim secs = muro.Lista_Secciones.OrderBy(Function(s) s.Coor_Z_Bot).ToList()
        Dim incluirTop = _chkMostrarTop IsNot Nothing AndAlso _chkMostrarTop.Checked

        For Each sec In secs
            Dim detBot = MuroCService.DetalleAuditoria(
                sec, muros, MuroService.RefuerzoParaDI(sec, False), esTop:=False)
            VolcarGrupo(sec, "Bot", detBot)
            If incluirTop Then
                Dim detTop = MuroCService.DetalleAuditoria(
                    sec, muros, MuroService.RefuerzoParaDI(sec, True), esTop:=True)
                VolcarGrupo(sec, "Top", detTop)
            End If
        Next

        LlenarResumen(muro)
    End Sub

    Private Sub VolcarGrupo(sec As SeccionMuro, etiqueta As String, det As List(Of MuroCService.DetalleCombinacion))
        If det Is Nothing OrElse det.Count = 0 Then
            Dim idxSinDatos = _grid.Rows.Add(sec.Piso, etiqueta, "(sin cálculo)",
                                              "", "", "", "", "", "", "", "", "", "", "", "")
            _grid.Rows(idxSinDatos).DefaultCellStyle.ForeColor = Color.FromArgb(150, 150, 150)
            Return
        End If

        For Each d In det
            Dim marca As String = ""
            If d.EsGobernanteC AndAlso d.EsGobernanteLV Then
                marca = "c + LV"
            ElseIf d.EsGobernanteC Then
                marca = "c"
            ElseIf d.EsGobernanteLV Then
                marca = "LV"
            End If
            ' Fuera de c: no es sismo en la dirección del muro (C.21.9.6.2);
            ' su c se muestra pero no gobierna. Sí cuenta para σ.
            If Not d.EntraEnC Then marca = If(marca = "", "", marca & " · ") & "no entra a c"

            ' Mu se muestra CON signo (campo MomentoConSigno) para que puedas
            ' verificar visualmente qué combinación y qué signo entró al cálculo.
            ' Positivo → comprime D. Negativo → comprime I.
            Dim muDisplay As String = If(d.MomentoConSigno <> 0,
                                          d.MomentoConSigno.ToString("+#,##0;-#,##0"),
                                          d.Mu.ToString("#,##0"))
            Dim idx = _grid.Rows.Add(
                sec.Piso,
                etiqueta,
                d.Combo,
                d.Pu.ToString("#,##0"),
                muDisplay,
                d.Vu.ToString("#,##0"),
                d.c.ToString("0.000"),
                sec.C_Limite.ToString("0.000"),
                d.Lh.ToString("0.000"),
                d.Lw.ToString("0.000"),
                If(d.MuSobre4Vu > 0, d.MuSobre4Vu.ToString("0.00"), "—"),
                d.LvPrescr.ToString("0.00"),
                d.Sigma_I.ToString("0.00"),
                d.Sigma_D.ToString("0.00"),
                marca
            )

            If d.EsGobernanteC AndAlso d.EsGobernanteLV Then
                _grid.Rows(idx).DefaultCellStyle.BackColor = ColorAmbosGob
                _grid.Rows(idx).DefaultCellStyle.Font = New Font("Segoe UI", 9.5, FontStyle.Bold)
            ElseIf d.EsGobernanteC Then
                _grid.Rows(idx).DefaultCellStyle.BackColor = ColorGobernante
                _grid.Rows(idx).DefaultCellStyle.Font = New Font("Segoe UI", 9.5, FontStyle.Bold)
            ElseIf d.EsGobernanteLV Then
                _grid.Rows(idx).DefaultCellStyle.BackColor = ColorGobernanteLV
                _grid.Rows(idx).DefaultCellStyle.Font = New Font("Segoe UI", 9.5, FontStyle.Bold)
            End If
        Next
    End Sub

    Private Shared Function EtiquetaLvDef(porDemanda As Boolean) As String
        Return If(porDemanda, "LV Req Def (Mu/4Vu)", "LV Req Def")
    End Function

    ''' <summary>Vuelve a leer los parámetros y el muro a la vista.</summary>
    Public Sub Refrescar()
        ActualizarParams()
        If _muroActual IsNot Nothing Then LlenarGridYResumen(_muroActual)
    End Sub

    Private Sub LlenarResumen(muro As Muro)
        Dim dem = proyecto.Elementos.Muros.LvReportePorDemanda()
        _panelResumen.GetControlFromPosition(0, 2).Text = EtiquetaLvDef(dem)
        _lblLV_I_ReqDef.Text = MuroCService.LvReqDeformaciones(muro, True, dem).ToString("0.00")
        _lblLV_D_ReqDef.Text = MuroCService.LvReqDeformaciones(muro, False, dem).ToString("0.00")
        _lblLV_I_ReqEsf.Text = MuroCService.LvReqEsfuerzos(muro, True, dem).ToString("0.00")
        _lblLV_D_ReqEsf.Text = MuroCService.LvReqEsfuerzos(muro, False, dem).ToString("0.00")
        _lblLV_I_ReqTot.Text = MuroCService.LvRequerido(muro, True, dem).ToString("0.00")
        _lblLV_D_ReqTot.Text = MuroCService.LvRequerido(muro, False, dem).ToString("0.00")

        _lblLV_I_ColEsp.Text = muro.LV_EB_I_Col_Esp.ToString("0.00")
        _lblLV_D_ColEsp.Text = muro.LV_EB_D_Col_Esp.ToString("0.00")
        _lblLV_I_ColNoEsp.Text = muro.LV_EB_I_Col_NoEsp.ToString("0.00")
        _lblLV_D_ColNoEsp.Text = muro.LV_EB_D_Col_NoEsp.ToString("0.00")

        Dim cumpleI = MuroCService.CumpleLv(muro, True, dem)
        Dim cumpleD = MuroCService.CumpleLv(muro, False, dem)
        _lblVeredicto_I.Text = If(cumpleI, "✓ Cumple", "✗ No cumple")
        _lblVeredicto_D.Text = If(cumpleD, "✓ Cumple", "✗ No cumple")
        _lblVeredicto_I.ForeColor = If(cumpleI, ColorCumple, ColorMal)
        _lblVeredicto_D.ForeColor = If(cumpleD, ColorCumple, ColorMal)
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Dump de Seccion.Lista_Combinaciones (CSV) para el muro actual.
    '  Lee directamente del modelo en memoria, SIN pasar por MuroCService.
    '  Sirve para confirmar si el problema está en el transporte de los
    '  campos _Top/_Bot al modelo o en el cálculo posterior.
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub OnDumpCombinaciones(sender As Object, e As EventArgs)
        If _muroActual Is Nothing Then Return
        Dim csv As New System.Text.StringBuilder()
        csv.AppendLine("Muro;Piso;Coor_Z_Bot;Coor_Z_Top;Combinacion;TieneFuerzasConSigno;" &
                        "P_Top;P_Bot;M3_Top;M3_Bot;V2_Top;V2_Bot;" &
                        "P_legacy;M3_legacy;V2_legacy")
        Dim secs = _muroActual.Lista_Secciones.OrderBy(Function(s) s.Coor_Z_Bot).ToList()
        For Each sec In secs
            If sec.Lista_Combinaciones Is Nothing Then Continue For
            For Each c In sec.Lista_Combinaciones
                csv.AppendLine(String.Join(";", {
                    _muroActual.Name, sec.Piso,
                    sec.Coor_Z_Bot.ToString("0.000"),
                    sec.Coor_Z_Top.ToString("0.000"),
                    c.Name,
                    If(c.TieneFuerzasConSigno, "SI", "NO"),
                    c.P_Top.ToString("0.00"),
                    c.P_Bot.ToString("0.00"),
                    c.M3_Top.ToString("0.00"),
                    c.M3_Bot.ToString("0.00"),
                    c.V2_Top.ToString("0.00"),
                    c.V2_Bot.ToString("0.00"),
                    c.P.ToString("0.00"),
                    c.M3.ToString("0.00"),
                    c.V2.ToString("0.00")
                }))
            Next
        Next

        Using sfd As New SaveFileDialog() With {
            .Filter = "CSV (*.csv)|*.csv",
            .FileName = $"DumpCombinaciones_{_muroActual.Name}_{DateTime.Now:yyyyMMdd_HHmmss}.csv",
            .Title = "Guardar dump de combinaciones"
        }
            If sfd.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                System.IO.File.WriteAllText(sfd.FileName, csv.ToString(), System.Text.Encoding.UTF8)
                Dim res = MessageBox.Show("Guardado: " & sfd.FileName & vbCrLf & vbCrLf & "¿Abrir ahora?",
                                           "Dump", MessageBoxButtons.YesNo, MessageBoxIcon.Information)
                If res = DialogResult.Yes Then
                    Process.Start(New ProcessStartInfo(sfd.FileName) With {.UseShellExecute = True})
                End If
            Catch ex As Exception
                MessageBox.Show("Error: " & ex.Message, "Dump", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Export Excel (ClosedXML)
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub OnExport(sender As Object, e As EventArgs)
        If _cbMuro.SelectedItem Is Nothing Then Return
        Dim name = CStr(_cbMuro.SelectedItem)
        Dim muro = proyecto.Elementos.Muros.Lista_Muros.FirstOrDefault(Function(m) m.Name = name)
        If muro Is Nothing Then Return

        Using sfd As New SaveFileDialog() With {
            .Filter = "Excel (*.xlsx)|*.xlsx",
            .FileName = $"AuditoriaEB_{name}.xlsx",
            .Title = "Guardar auditoría de elementos de borde"
        }
            If sfd.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                Using wb As New XLWorkbook()
                    Dim ws = wb.Worksheets.Add("Auditoría EB")
                    EscribirHojaAuditoria(ws, muro)
                    wb.SaveAs(sfd.FileName)
                End Using
                MessageBox.Show("Exportado: " & sfd.FileName, "Auditoría EB",
                                 MessageBoxButtons.OK, MessageBoxIcon.Information)
            Catch ex As Exception
                Logger.Error(ex, "Form_Muros_AuditoriaEB.OnExport", name)
                MessageBox.Show("No se pudo exportar: " & ex.Message, "Error",
                                 MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Sub EscribirHojaAuditoria(ws As IXLWorksheet, muro As Muro)
        Dim r As Integer = 1
        ws.Cell(r, 1).Value = $"Auditoría EB — Muro {muro.Name}"
        ws.Cell(r, 1).Style.Font.Bold = True
        ws.Cell(r, 1).Style.Font.FontSize = 14
        ws.Range(r, 1, r, 15).Merge()
        r += 1
        ws.Cell(r, 1).Value = _lblParams.Text
        ws.Cell(r, 1).Style.Font.Italic = True
        ws.Range(r, 1, r, 15).Merge()
        r += 2

        Dim headers = {"Piso", "Sec.", "Combinación", "Pu (kN)", "Mu (kN·m)", "Vu (kN)",
                        "c (m)", "c_lim (m)", "Lh (m)", "Lw (m)", "Mu/(4Vu) (m)",
                        "LV = max(Lw, Mu/4Vu)", "σ_I (MPa)", "σ_D (MPa)", "Gobierna"}
        For i = 0 To headers.Length - 1
            ws.Cell(r, i + 1).Value = headers(i)
        Next
        Dim headerRange = ws.Range(r, 1, r, headers.Length)
        headerRange.Style.Font.Bold = True
        headerRange.Style.Fill.BackgroundColor = XLColor.FromArgb(87, 87, 87)
        headerRange.Style.Font.FontColor = XLColor.White
        headerRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
        r += 1

        Dim muros = proyecto.Elementos.Muros
        Dim secs = muro.Lista_Secciones.OrderBy(Function(s) s.Coor_Z_Bot).ToList()

        Dim incluirTop = _chkMostrarTop IsNot Nothing AndAlso _chkMostrarTop.Checked
        For Each sec In secs
            VolcarGrupoExcel(ws, r, sec, "Bot",
                              MuroCService.DetalleAuditoria(sec, muros, MuroService.RefuerzoParaDI(sec, False), esTop:=False))
            If incluirTop Then
                VolcarGrupoExcel(ws, r, sec, "Top",
                                  MuroCService.DetalleAuditoria(sec, muros, MuroService.RefuerzoParaDI(sec, True), esTop:=True))
            End If
        Next

        r += 2
        ws.Cell(r, 1).Value = "Resumen vertical"
        ws.Cell(r, 1).Style.Font.Bold = True
        ws.Cell(r, 1).Style.Fill.BackgroundColor = XLColor.FromArgb(220, 220, 220)
        ws.Range(r, 1, r, 15).Merge()
        r += 1

        Dim dem = muros.LvReportePorDemanda()
        Dim resumen = {
            {"", "I (m)", "D (m)"},
            {EtiquetaLvDef(dem), MuroCService.LvReqDeformaciones(muro, True, dem).ToString("0.00"), MuroCService.LvReqDeformaciones(muro, False, dem).ToString("0.00")},
            {"LV Req Esf", MuroCService.LvReqEsfuerzos(muro, True, dem).ToString("0.00"), MuroCService.LvReqEsfuerzos(muro, False, dem).ToString("0.00")},
            {"LV Req Total", MuroCService.LvRequerido(muro, True, dem).ToString("0.00"), MuroCService.LvRequerido(muro, False, dem).ToString("0.00")},
            {"LV Col Esp", muro.LV_EB_I_Col_Esp.ToString("0.00"), muro.LV_EB_D_Col_Esp.ToString("0.00")},
            {"LV Col NoEsp", muro.LV_EB_I_Col_NoEsp.ToString("0.00"), muro.LV_EB_D_Col_NoEsp.ToString("0.00")}
        }
        For i = 0 To resumen.GetLength(0) - 1
            For j = 0 To 2
                ws.Cell(r + i, j + 1).Value = resumen(i, j)
                If i = 0 Then ws.Cell(r + i, j + 1).Style.Font.Bold = True
                If resumen(i, 0).ToString() = "LV Req Total" Then ws.Cell(r + i, j + 1).Style.Font.Bold = True
            Next
        Next
        ws.Columns().AdjustToContents()
        If dem Then
            ws.Cell(r + resumen.GetLength(0) + 1, 1).Value = MuroCService.NOTA_LV_DEMANDA
            ws.Cell(r + resumen.GetLength(0) + 1, 1).Style.Font.Italic = True
        End If
    End Sub

    Private Sub VolcarGrupoExcel(ws As IXLWorksheet, ByRef r As Integer, sec As SeccionMuro,
                                  etiqueta As String, det As List(Of MuroCService.DetalleCombinacion))
        If det Is Nothing OrElse det.Count = 0 Then
            ws.Cell(r, 1).Value = sec.Piso
            ws.Cell(r, 2).Value = etiqueta
            ws.Cell(r, 3).Value = "(sin cálculo)"
            r += 1
            Return
        End If

        For Each d In det
            Dim marca As String = ""
            If d.EsGobernanteC AndAlso d.EsGobernanteLV Then
                marca = "c + LV"
            ElseIf d.EsGobernanteC Then
                marca = "c"
            ElseIf d.EsGobernanteLV Then
                marca = "LV"
            End If
            ' Fuera de c: no es sismo en la dirección del muro (C.21.9.6.2);
            ' su c se muestra pero no gobierna. Sí cuenta para σ.
            If Not d.EntraEnC Then marca = If(marca = "", "", marca & " · ") & "no entra a c"

            ws.Cell(r, 1).Value = sec.Piso
            ws.Cell(r, 2).Value = etiqueta
            ws.Cell(r, 3).Value = d.Combo
            ws.Cell(r, 4).Value = Math.Round(d.Pu, 0)
            ws.Cell(r, 5).Value = Math.Round(d.Mu, 0)
            ws.Cell(r, 6).Value = Math.Round(d.Vu, 0)
            ws.Cell(r, 7).Value = Math.Round(d.c, 3)
            ws.Cell(r, 8).Value = Math.Round(sec.C_Limite, 3)
            ws.Cell(r, 9).Value = Math.Round(d.Lh, 3)
            ws.Cell(r, 10).Value = Math.Round(d.Lw, 3)
            If d.MuSobre4Vu > 0 Then ws.Cell(r, 11).Value = Math.Round(d.MuSobre4Vu, 2) Else ws.Cell(r, 11).Value = "-"
            ws.Cell(r, 12).Value = Math.Round(d.LvPrescr, 2)
            ws.Cell(r, 13).Value = Math.Round(d.Sigma_I, 2)
            ws.Cell(r, 14).Value = Math.Round(d.Sigma_D, 2)
            ws.Cell(r, 15).Value = marca

            If d.EsGobernanteC AndAlso d.EsGobernanteLV Then
                ws.Range(r, 1, r, 15).Style.Fill.BackgroundColor = XLColor.FromArgb(220, 230, 180)
                ws.Range(r, 1, r, 15).Style.Font.Bold = True
            ElseIf d.EsGobernanteC Then
                ws.Range(r, 1, r, 15).Style.Fill.BackgroundColor = XLColor.FromArgb(255, 235, 170)
                ws.Range(r, 1, r, 15).Style.Font.Bold = True
            ElseIf d.EsGobernanteLV Then
                ws.Range(r, 1, r, 15).Style.Fill.BackgroundColor = XLColor.FromArgb(195, 220, 245)
                ws.Range(r, 1, r, 15).Style.Font.Bold = True
            End If
            r += 1
        Next
    End Sub

End Class
