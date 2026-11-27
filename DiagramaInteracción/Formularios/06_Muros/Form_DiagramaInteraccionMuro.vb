Imports System.Drawing
Imports System.Windows.Forms.DataVisualization.Charting
Imports ARCO.eNumeradores
Imports ARCO.Funciones_00_Varias

Public Class Form_DiagramaInteraccionMuro
    Inherits Form

    ' Si se pasa Muro, se arma un combo de pisos en la barra superior y Seccion
    ' refleja la sección del piso elegido. Si solo se pasa Seccion, el combo se
    ' oculta (modo legacy compatible con el llamador viejo).
    Public Property Muro As Muro
    Public Property Seccion As SeccionMuro
    Public Property NombreMuro As String = ""
    Public Property NombrePiso As String = ""
    Public Property ListaCombinacionesDesign As List(Of String)
    ' Combinaciones con sus fuerzas reales (M3, P) para graficar la demanda.
    ' Al cambiar de piso, se recomputa usando la sección elegida.
    Public Property Combinaciones As List(Of SeccionMuro.Fuerzas_Elementos)

    Private ReadOnly ColorEncabezado As Color = Color.FromArgb(87, 87, 87)
    Private ReadOnly ColorCapacidad As Color = Color.FromArgb(21, 96, 130)
    Private ReadOnly ColorDemanda As Color = Color.FromArgb(220, 50, 50)
    Private ReadOnly ColorCritico As Color = Color.FromArgb(230, 120, 0)
    Private ReadOnly ColorOK As Color = ColorTranslator.FromHtml("#006100")
    Private ReadOnly ColorMal As Color = ColorTranslator.FromHtml("#9C0006")
    Private ReadOnly ColorGobFondo As Color = Color.FromArgb(255, 235, 170)

    Private _chart As Chart
    Private _lblInfo As Label
    Private _radioTop As RadioButton
    Private _radioBot As RadioButton
    Private _lblCritica As Label
    Private _tablaCombos As DataGridView
    Private _lblTitTabla As Label
    Private _cmbPiso As ComboBox
    Private _lblPiso As Label

    Public Sub New()
        Me.Text = "Diagrama de Interacción P-M — Muro"
        Me.Size = New Size(1240, 720)
        Me.MinimumSize = New Size(900, 520)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.BackColor = Color.White
        Me.Font = New Font("Segoe UI", 10)

        ' ── Panel superior ────────────────────────────────────────────────────
        Dim panelTop As New Panel() With {
            .Dock = DockStyle.Top,
            .Height = 50,
            .BackColor = ColorEncabezado,
            .Padding = New Padding(10, 8, 10, 8)
        }

        _lblInfo = New Label() With {
            .AutoSize = True,
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 11, FontStyle.Bold),
            .Location = New Point(10, 12)
        }
        panelTop.Controls.Add(_lblInfo)

        _lblPiso = New Label() With {
            .Text = "Piso:",
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 10, FontStyle.Bold),
            .Location = New Point(260, 15),
            .AutoSize = True
        }
        _cmbPiso = New ComboBox() With {
            .Location = New Point(306, 12),
            .Size = New Size(170, 26),
            .DropDownStyle = ComboBoxStyle.DropDownList,
            .FlatStyle = FlatStyle.Flat,
            .BackColor = Color.FromArgb(224, 224, 224),
            .ForeColor = ColorEncabezado,
            .Font = New Font("Segoe UI", 10)
        }
        AddHandler _cmbPiso.SelectedIndexChanged, AddressOf Piso_Changed
        panelTop.Controls.Add(_lblPiso)
        panelTop.Controls.Add(_cmbPiso)

        _radioTop = New RadioButton() With {
            .Text = "Top",
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 10, FontStyle.Bold),
            .Checked = True,
            .Location = New Point(500, 14),
            .AutoSize = True
        }
        _radioBot = New RadioButton() With {
            .Text = "Bot",
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 10, FontStyle.Bold),
            .Location = New Point(560, 14),
            .AutoSize = True
        }
        AddHandler _radioTop.CheckedChanged, AddressOf Radio_Changed
        AddHandler _radioBot.CheckedChanged, AddressOf Radio_Changed
        panelTop.Controls.Add(_radioTop)
        panelTop.Controls.Add(_radioBot)
        Me.Controls.Add(panelTop)

        ' ── Panel inferior con etiqueta de combinación crítica ─────────────────
        Dim panelBot As New Panel() With {
            .Dock = DockStyle.Bottom,
            .Height = 36,
            .BackColor = Color.FromArgb(245, 245, 245)
        }
        _lblCritica = New Label() With {
            .AutoSize = False,
            .Dock = DockStyle.Fill,
            .TextAlign = ContentAlignment.MiddleLeft,
            .Font = New Font("Segoe UI", 10),
            .Padding = New Padding(10, 0, 0, 0)
        }
        panelBot.Controls.Add(_lblCritica)
        Me.Controls.Add(panelBot)

        ' ── Panel derecho con tabla C/D por combinación ──────────────────────
        Dim panelRight As New Panel() With {
            .Dock = DockStyle.Right,
            .Width = 360,
            .BackColor = Color.White,
            .Padding = New Padding(0)
        }
        _lblTitTabla = New Label() With {
            .Dock = DockStyle.Top,
            .Height = 30,
            .Text = "C/D por combinación de diseño",
            .TextAlign = ContentAlignment.MiddleCenter,
            .Font = New Font("Segoe UI", 10, FontStyle.Bold),
            .ForeColor = Color.White,
            .BackColor = ColorEncabezado
        }
        _tablaCombos = New DataGridView() With {
            .Dock = DockStyle.Fill,
            .BackgroundColor = Color.White,
            .BorderStyle = BorderStyle.None,
            .AllowUserToAddRows = False,
            .AllowUserToResizeRows = False,
            .AllowUserToOrderColumns = False,
            .RowHeadersVisible = False,
            .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            .MultiSelect = False,
            .ReadOnly = True,
            .ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize
        }
        _tablaCombos.ColumnHeadersDefaultCellStyle.Font = New Font("Segoe UI", 9, FontStyle.Bold)
        _tablaCombos.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
        _tablaCombos.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
        _tablaCombos.Columns.Add(New DataGridViewTextBoxColumn() With {
            .HeaderText = "Combinación", .Width = 150,
            .SortMode = DataGridViewColumnSortMode.Automatic
        })
        _tablaCombos.Columns.Add(New DataGridViewTextBoxColumn() With {
            .HeaderText = "Pu (kN)", .Width = 70,
            .SortMode = DataGridViewColumnSortMode.Automatic
        })
        _tablaCombos.Columns.Add(New DataGridViewTextBoxColumn() With {
            .HeaderText = "Mu (kN·m)", .Width = 75,
            .SortMode = DataGridViewColumnSortMode.Automatic
        })
        _tablaCombos.Columns.Add(New DataGridViewTextBoxColumn() With {
            .HeaderText = "C/D", .Width = 60,
            .SortMode = DataGridViewColumnSortMode.Automatic
        })
        ' Columna "Gob" vacía — en la fila gobernante se pinta un marcador.
        _tablaCombos.Columns(0).DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft
        AddHandler _tablaCombos.CellClick, AddressOf TablaCombos_CellClick
        panelRight.Controls.Add(_tablaCombos)
        panelRight.Controls.Add(_lblTitTabla)
        Me.Controls.Add(panelRight)

        ' ── Chart ─────────────────────────────────────────────────────────────
        _chart = New Chart() With {.Dock = DockStyle.Fill}
        _chart.ChartAreas.Add(New ChartArea("Principal"))

        With _chart.ChartAreas("Principal")
            .BackColor = Color.White
            .AxisX.Title = "Momento Mn  (kN·m)"
            .AxisX.TitleFont = New Font("Segoe UI", 10, FontStyle.Bold)
            .AxisX.LabelStyle.Font = New Font("Segoe UI", 9)
            .AxisX.MajorGrid.LineColor = Color.FromArgb(220, 220, 220)
            .AxisX.Minimum = 0
            .AxisY.Title = "Carga axial Pn  (kN)"
            .AxisY.TitleFont = New Font("Segoe UI", 10, FontStyle.Bold)
            .AxisY.LabelStyle.Font = New Font("Segoe UI", 9)
            .AxisY.MajorGrid.LineColor = Color.FromArgb(220, 220, 220)
            .InnerPlotPosition = New ElementPosition(8, 5, 87, 88)
        End With

        _chart.Legends.Add(New Legend("Leyenda") With {
            .Font = New Font("Segoe UI", 9),
            .BackColor = Color.FromArgb(245, 245, 245),
            .BorderColor = Color.FromArgb(200, 200, 200)
        })

        Me.Controls.Add(_chart)

        AddHandler Me.Load, AddressOf Form_Load

    End Sub

    Private Sub Form_Load(sender As Object, e As EventArgs)
        _lblInfo.Text = $"Muro: {NombreMuro}"

        ' Si viene el muro completo, poblar el combo de pisos; si no (modo
        ' legacy), ocultarlo y trabajar solo con la sección pasada.
        If Muro IsNot Nothing AndAlso Muro.Lista_Secciones IsNot Nothing AndAlso Muro.Lista_Secciones.Count > 0 Then
            _cmbPiso.Items.Clear()
            For Each sec In Muro.Lista_Secciones
                If sec IsNot Nothing Then _cmbPiso.Items.Add(sec.Piso)
            Next
            ' Seleccionar el piso con el que se abrió el form, o el primero.
            Dim idx = _cmbPiso.Items.IndexOf(NombrePiso)
            _cmbPiso.SelectedIndex = If(idx >= 0, idx, 0)
            ' SelectedIndexChanged llama a Piso_Changed → DibujarDiagrama.
        Else
            _lblPiso.Visible = False
            _cmbPiso.Visible = False
            _lblInfo.Text = $"Muro: {NombreMuro}   |   Piso: {NombrePiso}"
            DibujarDiagrama()
        End If
    End Sub

    Private Sub Radio_Changed(sender As Object, e As EventArgs)
        DibujarDiagrama()
    End Sub

    Private Sub Piso_Changed(sender As Object, e As EventArgs)
        If Muro Is Nothing OrElse _cmbPiso.SelectedItem Is Nothing Then Return
        Dim nombrePisoSel = _cmbPiso.SelectedItem.ToString()
        Dim secNueva = Muro.Lista_Secciones.FirstOrDefault(
            Function(s) s IsNot Nothing AndAlso s.Piso = nombrePisoSel)
        If secNueva Is Nothing Then Return

        Seccion = secNueva
        NombrePiso = nombrePisoSel
        Combinaciones = secNueva.Lista_Combinaciones
        DibujarDiagrama()
    End Sub

    Private Sub DibujarDiagrama()

        If Seccion Is Nothing Then Return

        _chart.Series.Clear()

        ' Recalcular con el motor único (MuroService.ActualizarDiagramaYFactor)
        ' en vez de dibujar las listas guardadas en el .esm: así este diagrama es
        ' idéntico al de "Ver Sección Muro" y al que usan las tablas, aunque el
        ' proyecto se haya calculado con una versión anterior del motor.
        If Seccion.ListaRefuerzoCompleto_Top IsNot Nothing AndAlso Seccion.ListaRefuerzoCompleto_Top.Count > 0 Then
            Try
                MuroService.ActualizarDiagramaYFactor(Seccion, Form_00_PaginaPrincipal.proyecto.Elementos.Muros.ListA_Combinaciones_Design)
                Seccion.F_Flexo_Top = CSng(Math.Round(MurosResumenService.FlexoExtremo(Seccion, True).FDef, 2))
                Seccion.F_Flexo_Bot = CSng(Math.Round(MurosResumenService.FlexoExtremo(Seccion, False).FDef, 2))
            Catch ex As Exception
                Logger.Error(ex, "Form_DiagramaInteraccionMuro.DibujarDiagrama", NombrePiso)
            End Try
        End If

        Dim esTop = _radioTop.Checked
        Dim listaMn = If(esTop, Seccion.Lista_Mn_Top, Seccion.Lista_Mn_Bot)
        Dim listaPn = If(esTop, Seccion.Lista_Pn_Top, Seccion.Lista_Pn_Bot)
        Dim listaM = If(esTop, Seccion.Lista_M_Top, Seccion.Lista_M_Bot)
        Dim listaP = If(esTop, Seccion.Lista_P_Top, Seccion.Lista_P_Bot)
        Dim factorDI = If(esTop, Seccion.Factor_Demanda_Flexo_Top, Seccion.Factor_Demanda_Flexo_Bot)
        Dim combCritica = If(esTop, Seccion.Combinacion_Demanda_Flexo_Top, Seccion.Combinacion_Demanda_Flexo_Bot)

        If listaMn Is Nothing OrElse listaMn.Count = 0 Then
            _lblCritica.Text = "Sin diagrama calculado. Aplique el refuerzo en la pestaña de Información."
            _lblCritica.ForeColor = Color.FromArgb(150, 0, 0)
            Return
        End If

        ' ── Serie 1: Envolvente de capacidad ──────────────────────────────────
        Dim sCapacidad As New Series("Envolvente de Capacidad") With {
            .ChartType = SeriesChartType.Line,
            .Color = ColorCapacidad,
            .BorderWidth = 3,
            .BorderDashStyle = ChartDashStyle.Solid,
            .LegendText = "Envolvente φMn-φPn"
        }
        sCapacidad.MarkerStyle = MarkerStyle.None

        For k = 0 To listaMn.Count - 1
            sCapacidad.Points.AddXY(listaMn(k), listaPn(k))
        Next
        _chart.Series.Add(sCapacidad)

        ' ── Serie 2: Puntos de demanda (M3, P de cada combinación de diseño) ──
        Dim sDemanda As New Series("Demanda") With {
            .ChartType = SeriesChartType.Point,
            .Color = ColorDemanda,
            .MarkerStyle = MarkerStyle.Circle,
            .MarkerSize = 8,
            .LegendText = "Demanda por combinación"
        }

        Dim sCritico As New Series("Crítico") With {
            .ChartType = SeriesChartType.Point,
            .Color = ColorCritico,
            .MarkerStyle = MarkerStyle.Diamond,
            .MarkerSize = 14,
            .LegendText = $"Caso crítico (F={Math.Round(factorDI, 2)})"
        }

        Dim combsDesign As New HashSet(Of String)(If(ListaCombinacionesDesign, New List(Of String)()))

        ' Filtrar combinaciones de diseño y evaluar C/D real contra la
        ' envolvente (no distancia euclidiana al origen).
        Dim combsFiltradas = If(Combinaciones IsNot Nothing,
                                Combinaciones.Where(Function(c) combsDesign.Count = 0 OrElse combsDesign.Contains(c.Name)).ToList(),
                                New List(Of SeccionMuro.Fuerzas_Elementos)())

        Dim filas As New List(Of (Nombre As String, Pu As Single, Mu As Single, CD As Single))
        Dim cdPeor As Single = 100
        Dim mCrit As Single = 0
        Dim pCrit As Single = 0
        Dim nomCrit As String = ""

        For Each comb In combsFiltradas
            ' Misma demanda que el C/D guardado (MuroService.DemandaPM): Pu con
            ' signo en la sección elegida; la tracción queda bajo el eje M.
            Dim dem = MuroService.DemandaPM(comb, esTop)
            Dim m = dem.Mu
            Dim p = dem.Pu
            sDemanda.Points.AddXY(m, p)
            sDemanda.Points(sDemanda.Points.Count - 1).ToolTip = comb.Name

            ' C/D = t tal que t·(m,p) toca la envolvente φMn-φPn.
            Dim cd As Single = 100
            If m > 0.0001F Then
                cd = MuroService.FactorInteraccionDireccion(m, p, listaMn, listaPn)
            End If
            filas.Add((comb.Name, p, CSng(comb.M3), cd))

            If cd < cdPeor Then
                cdPeor = cd
                mCrit = m
                pCrit = p
                nomCrit = comb.Name
            End If
        Next

        If nomCrit <> "" Then
            sCritico.Points.AddXY(mCrit, pCrit)
            sCritico.LegendText = $"Combo gobernante  C/D={Math.Round(cdPeor, 2)}"
        End If

        _chart.Series.Add(sDemanda)
        _chart.Series.Add(sCritico)

        ' Poblar la tabla de la derecha con el C/D de cada combinación.
        PoblarTablaCombos(filas, nomCrit)

        ' ── Ajustar escala ────────────────────────────────────────────────────
        Dim xMax = If(listaMn.Count > 0, listaMn.Max() * 1.15, 100)
        Dim yMin = If(listaPn.Count > 0, listaPn.Min() * 1.1, -1000)
        Dim yMax = If(listaPn.Count > 0, listaPn.Max() * 1.1, 10000)

        With _chart.ChartAreas("Principal")
            .AxisX.Maximum = xMax
            .AxisX.Minimum = 0
            .AxisY.Minimum = yMin
            .AxisY.Maximum = yMax
        End With

        ' ── Etiqueta estado ───────────────────────────────────────────────────
        ' Si hay combinaciones de diseño evaluadas, usar el C/D real del peor
        ' combo (cdPeor + nomCrit). Si no, caer al Factor_Demanda_Flexo guardado
        ' en la sección (misma convención que el resto del módulo).
        Dim cdMostrar = If(cdPeor < 100, cdPeor, factorDI)
        Dim comboMostrar = If(nomCrit <> "", nomCrit, combCritica)
        Dim cumple = cdMostrar >= UMBRAL_CD
        _lblCritica.Text = $"  Combo gobernante: {comboMostrar}   |   C/D: {Math.Round(cdMostrar, 2)}   |   " &
                           If(cumple, "✓ Cumple", "✗ No cumple")
        _lblCritica.ForeColor = If(cumple, ColorOK, ColorMal)
        _lblCritica.Font = New Font("Segoe UI", 10, FontStyle.Bold)

    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Tabla de combinaciones con su C/D individual y la gobernante
    '  resaltada. Ordenable por columna (clic en header).
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub PoblarTablaCombos(filas As List(Of (Nombre As String, Pu As Single, Mu As Single, CD As Single)),
                                   nomGobierna As String)
        _tablaCombos.Rows.Clear()
        If filas Is Nothing OrElse filas.Count = 0 Then
            _lblTitTabla.Text = "Sin combinaciones de diseño"
            Return
        End If

        _lblTitTabla.Text = $"C/D por combinación ({filas.Count})"

        For Each f In filas
            Dim r As Integer = _tablaCombos.Rows.Add()
            Dim row = _tablaCombos.Rows(r)
            row.Cells(0).Value = f.Nombre
            row.Cells(1).Value = Math.Round(f.Pu, 1)
            row.Cells(2).Value = Math.Round(f.Mu, 1)

            If f.CD < 100 Then
                row.Cells(3).Value = Math.Round(f.CD, 2)
                Dim cumple = f.CD >= UMBRAL_CD
                row.Cells(3).Style.BackColor = If(cumple, Color.FromArgb(198, 239, 206), Color.FromArgb(255, 199, 206))
                row.Cells(3).Style.ForeColor = If(cumple, ColorOK, ColorMal)
            Else
                row.Cells(3).Value = "—"
            End If

            If f.Nombre = nomGobierna Then
                row.DefaultCellStyle.BackColor = ColorGobFondo
                row.DefaultCellStyle.Font = New Font("Segoe UI", 9, FontStyle.Bold)
                ' Mantener el color del C/D en esa fila
                If f.CD < 100 Then
                    Dim cumple2 = f.CD >= UMBRAL_CD
                    row.Cells(3).Style.BackColor = If(cumple2, Color.FromArgb(180, 230, 190), Color.FromArgb(245, 190, 200))
                End If
            End If
        Next
    End Sub

    ' Al hacer clic en una fila, resaltar esa combinación en el gráfico con un
    ' diamante naranja (useful para localizar visualmente el combo).
    Private Sub TablaCombos_CellClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 OrElse Combinaciones Is Nothing Then Return
        Dim nombre = Convert.ToString(_tablaCombos.Rows(e.RowIndex).Cells(0).Value)
        Dim comb = Combinaciones.FirstOrDefault(Function(c) c IsNot Nothing AndAlso c.Name = nombre)
        If comb Is Nothing Then Return

        ' Eliminar el marcador anterior si existe.
        Dim sMarker = _chart.Series.FindByName("MarcadorClick")
        If sMarker IsNot Nothing Then _chart.Series.Remove(sMarker)

        sMarker = New Series("MarcadorClick") With {
            .ChartType = SeriesChartType.Point,
            .Color = Color.FromArgb(180, 20, 160),
            .MarkerStyle = MarkerStyle.Star5,
            .MarkerSize = 18,
            .IsVisibleInLegend = False
        }
        Dim demM = MuroService.DemandaPM(comb, _radioTop.Checked)
        sMarker.Points.AddXY(demM.Mu, demM.Pu)
        sMarker.Points(0).ToolTip = nombre
        _chart.Series.Add(sMarker)
    End Sub

End Class
