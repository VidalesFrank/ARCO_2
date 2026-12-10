''' <summary>
''' Dashboard premium del módulo de Muros — Flexo-compresión, Cortante, ALR
''' y Elementos de Borde. Mismo look y toggle Dark/Light que los demás
''' módulos. Reutiliza <see cref="MurosResumenService.CalcularFila"/> para
''' no duplicar la agregación "peor sección de toda la altura".
''' </summary>
Public Class Form_Graficos_Muros
    Inherits Form

    ''' <summary>Límites de ALR del proyecto (Parámetros de diseño → Condiciones del proyecto).</summary>
    Private Shared ReadOnly Property LimALR As MurosFichaService.LimitesALR
        Get
            Return MurosFichaService.LimitesALR.De(Form_00_PaginaPrincipal.proyecto?.Elementos?.Muros)
        End Get
    End Property
    Private Shared ReadOnly Property LIMITE_ALR As Double
        Get
            Return LimALR.Limite
        End Get
    End Property

    Private _tema As DashboardTheme = DashboardTheme.Actual
    Private _vista As Vista = Vista.Ficha
    Private _filas As List(Of FilaMuro)

    Private Enum Vista
        Flexo
        Cortante
        ALR
        Borde
        Ficha       ' indicadores globales del edificio (MurosFichaService)
        Mapa        ' ALR vs v/raíz(f'c) por muro (MurosFichaService)
        Altura      ' mapa de calor muro × piso (MurosAlturaService)
        Derivas     ' derivas por piso desde los desplazamientos de ETABS
    End Enum

    Public Sub New()
        Me.Text = "ARCO · Gráficas Resumen — Muros"
        Me.Size = New Size(1480, 920)
        Me.MinimumSize = New Size(1240, 680)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.Font = New Font("Segoe UI", 9.5F)
        Me.BackColor = _tema.Fondo

        AddHandler Me.Shown, Sub() Reconstruir()
        AddHandler DashboardTheme.TemaCambiado, AddressOf OnTemaCambiado
        AddHandler Me.FormClosed, Sub() RemoveHandler DashboardTheme.TemaCambiado, AddressOf OnTemaCambiado
    End Sub

    Private Sub OnTemaCambiado(sender As Object, e As EventArgs)
        _tema = DashboardTheme.Actual
        Me.BackColor = _tema.Fondo
        Reconstruir()
    End Sub

    Private Sub Reconstruir()
        Me.SuspendLayout()
        Me.Controls.Clear()
        CargarFilas()

        Dim cuerpo = ArmarCuerpo()
        Dim barraBotones = ArmarBarraBotones()
        Dim header = ScottDashboardHelpers.CrearEncabezado(
            "DASHBOARD DE MUROS",
            "Ficha del edificio · Mapa ALR–cortante · Índices en altura · Derivas · Flexo-compresión · Cortante · ALR · Elementos de Borde",
            _tema)

        Me.Controls.Add(cuerpo)
        Me.Controls.Add(barraBotones)
        Me.Controls.Add(header)

        Me.ResumeLayout()
    End Sub

    Private Sub CargarFilas()
        _filas = New List(Of FilaMuro)
        Try
            Dim p = Form_06_PagMuros.proyecto
            If p Is Nothing OrElse p.Elementos Is Nothing OrElse p.Elementos.Muros Is Nothing Then Return
            For Each m In p.Elementos.Muros.Lista_Muros
                If m Is Nothing Then Continue For
                _filas.Add(MurosResumenService.CalcularFila(m))
            Next
        Catch ex As Exception
            Logger.Error(ex, "Form_Graficos_Muros.CargarFilas")
        End Try
    End Sub

    Private Function ArmarBarraBotones() As FlowLayoutPanel
        Dim f As New FlowLayoutPanel() With {
            .Dock = DockStyle.Top, .Height = 48, .BackColor = _tema.Fondo,
            .Padding = New Padding(14, 8, 14, 4), .WrapContents = False}
        f.Controls.Add(BotonVista("Ficha del edificio", Vista.Ficha))
        f.Controls.Add(BotonVista("Mapa ALR–cortante", Vista.Mapa))
        f.Controls.Add(BotonVista("Índices en altura", Vista.Altura))
        f.Controls.Add(BotonVista("Derivas", Vista.Derivas))
        f.Controls.Add(BotonVista("Flexo-compresión", Vista.Flexo))
        f.Controls.Add(BotonVista("Cortante", Vista.Cortante))
        f.Controls.Add(BotonVista("ALR", Vista.ALR))
        f.Controls.Add(BotonVista("Elem. de Borde", Vista.Borde))
        Return f
    End Function

    Private Function BotonVista(txt As String, v As Vista) As Button
        Dim activa = (v = _vista)
        Dim b As New Button() With {
            .Text = txt, .FlatStyle = FlatStyle.Flat,
            .Font = New Font("Segoe UI Semibold", 9.0F),
            .ForeColor = If(activa, Color.White, _tema.Texto),
            .BackColor = If(activa, _tema.Acento, _tema.Panel),
            .Size = New Size(136, 32), .Cursor = Cursors.Hand,
            .Margin = New Padding(0, 2, 8, 0), .Tag = v}
        b.FlatAppearance.BorderColor = If(activa, _tema.Acento, _tema.Separador)
        b.FlatAppearance.BorderSize = 1
        AddHandler b.Click, Sub()
                                _vista = CType(b.Tag, Vista)
                                Reconstruir()
                            End Sub
        Return b
    End Function

    Private Function ArmarCuerpo() As TableLayoutPanel
        Dim g As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill, .BackColor = _tema.Fondo,
            .ColumnCount = 4, .RowCount = 3, .Padding = New Padding(14)}
        For i = 0 To 3 : g.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 25)) : Next
        g.RowStyles.Add(New RowStyle(SizeType.Absolute, 124))   ' 108 cortaba el texto inferior de las tarjetas KPI
        g.RowStyles.Add(New RowStyle(SizeType.Percent, 60))
        g.RowStyles.Add(New RowStyle(SizeType.Percent, 40))

        If _vista = Vista.Borde Then
            ArmarVistaBorde(g)
        ElseIf _vista = Vista.Ficha Then
            ArmarVistaFicha(g)
        ElseIf _vista = Vista.Mapa Then
            ArmarVistaMapa(g)
        ElseIf _vista = Vista.Altura Then
            ArmarVistaAltura(g)
        ElseIf _vista = Vista.Derivas Then
            ArmarVistaDerivas(g)
        Else
            ArmarVistaNumerica(g)
        End If
        Return g
    End Function

    Private Sub ArmarVistaNumerica(g As TableLayoutPanel)
        Dim items = DatosParaVista(_vista)
        Dim validos = items.Where(Function(i) i.Valor >= 0).ToList()
        Dim conValor = validos.Where(Function(i) i.Valor > 0).ToList()
        Dim sinCalc = items.Count - validos.Count

        Dim esAlr = (_vista = Vista.ALR)
        Dim cumplen As Integer
        Dim noCumplen As Integer
        Dim prom As Double
        Dim peor As Double
        Dim labelPeor As String
        If esAlr Then
            cumplen = conValor.Where(Function(i) i.Valor <= LIMITE_ALR).Count()
            noCumplen = conValor.Count - cumplen
            prom = If(conValor.Count = 0, 0.0, conValor.Average(Function(i) i.Valor))
            peor = If(conValor.Count = 0, 0.0, conValor.Max(Function(i) i.Valor))
            labelPeor = "máx: " & peor.ToString("F3")
        Else
            cumplen = conValor.Where(Function(i) i.Valor >= DashboardTheme.UMBRAL_CD).Count()
            noCumplen = conValor.Count - cumplen
            prom = If(conValor.Count = 0, 0.0, conValor.Average(Function(i) i.Valor))
            peor = If(conValor.Count = 0, 0.0, conValor.Min(Function(i) i.Valor))
            labelPeor = "peor: " & peor.ToString("F2")
        End If

        Dim txtCumple = If(esAlr, "ALR ≤ " & LIMITE_ALR.ToString("F2"),
                                  "C/D ≥ " & DashboardTheme.UMBRAL_CD.ToString("F2"))
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("TOTAL MUROS", items.Count.ToString(), _tema.Acento, "evaluados", _tema), 0, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("CUMPLEN", cumplen.ToString(), _tema.Verde, txtCumple, _tema), 1, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("NO CUMPLEN", noCumplen.ToString(), _tema.Rojo, "requieren revisión", _tema), 2, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi(If(esAlr, "ALR PROMEDIO", "C/D PROMEDIO"),
                                                        prom.ToString(If(esAlr, "F3", "F2")),
                                                        If(esAlr, If(prom <= LIMITE_ALR, _tema.Verde, _tema.Ambar),
                                                                  If(prom >= DashboardTheme.UMBRAL_CD, _tema.Verde, _tema.Ambar)),
                                                        labelPeor, _tema), 3, 0)

        Dim principal As ScottPlot.FormsPlot
        If esAlr Then
            principal = ScottDashboardHelpers.BarrasLimiteSuperior(conValor, LIMITE_ALR, _tema, "ALR")
        Else
            principal = ScottDashboardHelpers.BarrasCDVertical(conValor, _tema, "C/D")
        End If
        Dim panelBarras = ScottDashboardHelpers.PanelConTitulo(TituloVista(_vista), principal, _tema)
        g.Controls.Add(panelBarras, 0, 1)
        g.SetColumnSpan(panelBarras, 3)

        Dim panelDonut = ScottDashboardHelpers.PanelConTitulo("Distribución de cumplimiento",
                                                               ScottDashboardHelpers.DonutCumplimiento(cumplen, noCumplen, sinCalc, _tema),
                                                               _tema)
        g.Controls.Add(panelDonut, 3, 1)

        Dim topPlot As ScottPlot.FormsPlot
        If esAlr Then
            topPlot = ScottDashboardHelpers.TopPeores(conValor, 10, _tema, menorEsMejor:=True, umbral:=LIMITE_ALR, formato:="F3")
        Else
            topPlot = ScottDashboardHelpers.TopPeores(conValor, 10, _tema)
        End If
        Dim panelTop = ScottDashboardHelpers.PanelConTitulo("Top 10 peores", topPlot, _tema)
        g.Controls.Add(panelTop, 0, 2)
        g.SetColumnSpan(panelTop, 2)

        Dim panelResumen = ScottDashboardHelpers.PanelConTitulo("Resumen por revisión",
                                                                 ScottDashboardHelpers.BarrasCategorias(CategoriasResumen(), _tema, "promedio"),
                                                                 _tema)
        g.Controls.Add(panelResumen, 2, 2)
        g.SetColumnSpan(panelResumen, 2)
    End Sub

    Private Sub ArmarVistaBorde(g As TableLayoutPanel)
        Dim catConteo = ConteoElemBorde()
        Dim totalEb = catConteo.Sum(Function(c) c.Conteo)
        Dim especial = catConteo.FirstOrDefault(Function(c) c.Etiqueta.Contains("Especial"))?.Conteo
        Dim noReq = catConteo.FirstOrDefault(Function(c) c.Etiqueta.Contains("No Requiere"))?.Conteo

        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("TOTAL MUROS", _filas.Count.ToString(), _tema.Acento, "evaluados", _tema), 0, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("ELEMENTOS BORDE TOTAL", totalEb.ToString(), _tema.Acento, "Izq + Der", _tema), 1, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("ESPECIALIZADO", If(especial.HasValue, especial.Value, 0).ToString(), _tema.Rojo, "mayor confinamiento", _tema), 2, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("NO REQUIERE", If(noReq.HasValue, noReq.Value, 0).ToString(), _tema.Verde, "sin demanda", _tema), 3, 0)

        Dim panelCat = ScottDashboardHelpers.PanelConTitulo("Elementos de Borde — distribución",
                                                              ScottDashboardHelpers.BarrasCategorias(catConteo, _tema, "cantidad"),
                                                              _tema)
        g.Controls.Add(panelCat, 0, 1)
        g.SetColumnSpan(panelCat, 4)
        g.SetRowSpan(panelCat, 2)
    End Sub

    ' ─── Ficha del edificio ───────────────────────────────────────────────
    Private Function Muros() As cMuros
        Dim p = Form_06_PagMuros.proyecto
        If p Is Nothing OrElse p.Elementos Is Nothing Then Return Nothing
        Return p.Elementos.Muros
    End Function

    Private Shared Function Pct(v As Double, Optional dec As Integer = 2) As String
        If Double.IsNaN(v) Then Return "—"
        Return (v * 100).ToString("F" & dec) & " %"
    End Function

    Private Shared Function Num(v As Double, fmt As String) As String
        Return If(Double.IsNaN(v), "—", v.ToString(fmt))
    End Function

    Private Shared Function Parte(n As Integer, total As Integer) As String
        If total <= 0 Then Return "—"
        Return $"{n}  ({CDbl(n) / total * 100:F0} %)"
    End Function

    Private Sub ArmarVistaFicha(g As TableLayoutPanel)
        Dim ficha As MurosFichaService.FichaEdificio
        Try
            ficha = MurosFichaService.CalcularFicha(Muros())
        Catch ex As Exception
            Logger.Error(ex, "Form_Graficos_Muros.ArmarVistaFicha")
            ficha = New MurosFichaService.FichaEdificio()
        End Try
        Dim x = ficha.X, y = ficha.Y

        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("MUROS", ficha.NMuros.ToString(), _tema.Acento,
                                                        $"X: {x.NMuros}  ·  Y: {y.NMuros}", _tema), 0, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("PISOS CON MUROS", ficha.NPisos.ToString(), _tema.Acento,
                                                        "altura máx " & Num(ficha.AlturaMax, "F1") & " m", _tema), 1, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("DENSIDAD DE MUROS",
                                                        Num(x.Densidad * 100, "F2") & " · " & Num(y.Densidad * 100, "F2"),
                                                        _tema.Acento, "% del área de planta  ·  X · Y", _tema), 2, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("ÍNDICE DE MUROS IM",
                                                        Num(x.IM * 100, "F3") & " · " & Num(y.IM * 100, "F3"),
                                                        _tema.Acento, "% por piso  ·  X · Y", _tema), 3, 0)

        Dim dgv As New DataGridView() With {
            .ReadOnly = True, .AllowUserToAddRows = False, .AllowUserToResizeRows = False,
            .RowHeadersVisible = False, .BorderStyle = BorderStyle.None,
            .BackgroundColor = _tema.Panel, .GridColor = _tema.Separador,
            .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            .EnableHeadersVisualStyles = False, .ColumnHeadersHeight = 34,
            .CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal}
        dgv.DefaultCellStyle.BackColor = _tema.Panel
        dgv.DefaultCellStyle.ForeColor = _tema.Texto
        dgv.DefaultCellStyle.SelectionBackColor = _tema.PanelAlt
        dgv.DefaultCellStyle.SelectionForeColor = _tema.Texto
        dgv.DefaultCellStyle.Font = New Font("Segoe UI", 10.5F)
        dgv.RowTemplate.Height = 30
        dgv.ColumnHeadersDefaultCellStyle.BackColor = _tema.PanelAlt
        dgv.ColumnHeadersDefaultCellStyle.ForeColor = _tema.Texto
        dgv.ColumnHeadersDefaultCellStyle.Font = New Font("Segoe UI Semibold", 10.0F)
        dgv.Columns.Add("ind", "Indicador")
        dgv.Columns.Add("x", "Dirección X")
        dgv.Columns.Add("y", "Dirección Y")
        dgv.Columns(0).FillWeight = 200

        dgv.Rows.Add("Muros", x.NMuros, y.NMuros)
        dgv.Rows.Add("Muros protagónicos", x.NProtagonicos, y.NProtagonicos)
        dgv.Rows.Add("Cortante sísmico tomado por los protagónicos", Pct(x.PctVProtagonicos, 0), Pct(y.PctVProtagonicos, 0))
        dgv.Rows.Add("Densidad de muros (ΣAg / área de planta)", Pct(x.Densidad), Pct(y.Densidad))
        dgv.Rows.Add("Índice de muros IM (densidad / pisos)", Pct(x.IM, 3), Pct(y.IM, 3))
        dgv.Rows.Add("ALR máximo  ·  límite " & LIMITE_ALR.ToString("F2"), Num(x.ALRMax, "F3"), Num(y.ALRMax, "F3"))
        dgv.Rows.Add("ALR promedio", Num(x.ALRProm, "F3"), Num(y.ALRProm, "F3"))
        dgv.Rows.Add("Cortante normalizado máximo v/√f'c (MPa^0.5)", Num(x.VNormMax, "F3"), Num(y.VNormMax, "F3"))
        dgv.Rows.Add("Muros que requieren elemento de borde", Parte(x.NConEB, x.NMuros), Parte(y.NConEB, y.NMuros))
        dgv.Rows.Add("Muros sin observaciones (flexo, cortante, EB)", Parte(x.NCumplen, x.NMuros), Parte(y.NCumplen, y.NMuros))
        dgv.Rows.Add("f'c en la base (MPa)", Num(ficha.FcMin, "F0") & " – " & Num(ficha.FcMax, "F0"), "")

        ' Semáforo en lo que tiene límite.
        PintarSiSupera(dgv.Rows(5).Cells(1), x.ALRMax, LIMITE_ALR)
        PintarSiSupera(dgv.Rows(5).Cells(2), y.ALRMax, LIMITE_ALR)
        PintarSiSupera(dgv.Rows(7).Cells(1), x.VNormMax, MurosFichaService.VNORM_TOPE)
        PintarSiSupera(dgv.Rows(7).Cells(2), y.VNormMax, MurosFichaService.VNORM_TOPE)
        dgv.ClearSelection()

        Dim panel = ScottDashboardHelpers.PanelConTitulo(
            "Indicadores del edificio por dirección  ·  sección de base de cada muro", dgv, _tema)
        g.Controls.Add(panel, 0, 1)
        g.SetColumnSpan(panel, 4)
        g.SetRowSpan(panel, 2)
    End Sub

    Private Sub PintarSiSupera(c As DataGridViewCell, v As Double, limite As Double)
        If Double.IsNaN(v) Then Return
        c.Style.ForeColor = If(v > limite, _tema.Rojo, _tema.Verde)
        c.Style.Font = New Font("Segoe UI Semibold", 10.5F)
    End Sub

    ' ─── Mapa ALR vs v/√f'c ───────────────────────────────────────────────
    Private Sub ArmarVistaMapa(g As TableLayoutPanel)
        Dim pts As List(Of MurosFichaService.PuntoMapa)
        Dim total As Integer = 0
        Try
            Dim ms = Muros()
            total = If(ms?.Lista_Muros?.Count, 0)
            pts = MurosFichaService.PuntosMapa(If(ms?.Lista_Muros, New List(Of Muro)))
        Catch ex As Exception
            Logger.Error(ex, "Form_Graficos_Muros.ArmarVistaMapa")
            pts = New List(Of MurosFichaService.PuntoMapa)
        End Try

        Dim nAlr = pts.Where(Function(p) p.ALR > LIMITE_ALR).Count()
        Dim nAlfa = pts.Where(Function(p) p.VNorm > MurosFichaService.VNORM_ALFA_C).Count()
        Dim nTope = pts.Where(Function(p) p.VNorm > MurosFichaService.VNORM_TOPE).Count()
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("MUROS EN EL MAPA", pts.Count.ToString(), _tema.Acento,
                                                        $"sin dato: {total - pts.Count}", _tema), 0, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("ALR > " & LIMITE_ALR.ToString("F2"), nAlr.ToString(),
                                                        If(nAlr > 0, _tema.Rojo, _tema.Verde), "carga axial alta", _tema), 1, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("v/√f'c > " & MurosFichaService.VNORM_ALFA_C.ToString("F2"), nAlfa.ToString(),
                                                        If(nAlfa > 0, _tema.Ambar, _tema.Verde), "supera αc de muro esbelto", _tema), 2, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("v/√f'c > " & MurosFichaService.VNORM_TOPE.ToString("F2"), nTope.ToString(),
                                                        If(nTope > 0, _tema.Rojo, _tema.Verde), "tope φ·0.83√f'c (C.21.9.4.4)", _tema), 3, 0)

        Dim panel = ScottDashboardHelpers.PanelConTitulo(
            "Cada punto es un muro en su sección de base  ·  color = esbeltez hw/lw  ·  ● dirección X   ■ dirección Y",
            PlotMapa(pts), _tema)
        g.Controls.Add(panel, 0, 1)
        g.SetColumnSpan(panel, 4)
        g.SetRowSpan(panel, 2)
    End Sub

    Private Function PlotMapa(pts As List(Of MurosFichaService.PuntoMapa)) As ScottPlot.FormsPlot
        Dim fp As New ScottPlot.FormsPlot()
        ScottDashboardHelpers.EstilizarPlot(fp, _tema)
        If pts.Count = 0 Then
            fp.Plot.Title("Sin muros con ALR y cortante calculados: corre los macroparámetros", color:=_tema.TextoTenue, size:=12)
            fp.Refresh()
            Return fp
        End If

        Dim colEsbelto = _tema.Acento
        Dim colInter = Color.FromArgb(147, 112, 219)
        Dim colBajo = Color.FromArgb(20, 160, 140)

        ' Referencias primero, para que los puntos queden encima.
        Dim refsV = {fp.Plot.AddVerticalLine(LimALR.Moderado, _tema.Ambar, 1.5F, ScottPlot.LineStyle.Dot, "ALR " & LimALR.Moderado.ToString("0.00")),
                     fp.Plot.AddVerticalLine(LIMITE_ALR, _tema.Rojo, 2.0F, ScottPlot.LineStyle.Dash, "ALR " & LIMITE_ALR.ToString("0.00"))}
        Dim refsH = {fp.Plot.AddHorizontalLine(MurosFichaService.VNORM_CUANTIA_MIN, _tema.TextoTenue, 1.5F, ScottPlot.LineStyle.Dot, "0.083"),
                     fp.Plot.AddHorizontalLine(MurosFichaService.VNORM_ALFA_C, _tema.Ambar, 1.5F, ScottPlot.LineStyle.Dash, "0.17"),
                     fp.Plot.AddHorizontalLine(MurosFichaService.VNORM_TOPE, _tema.Rojo, 2.0F, ScottPlot.LineStyle.Dash, "0.62")}
        For Each ln In refsV
            ln.PositionLabel = True : ln.PositionLabelBackground = ln.Color : ln.PositionLabelFont.Color = Color.White
            ln.PositionFormatter = Function(v) v.ToString("0.00")
        Next
        For Each ln In refsH
            ln.PositionLabel = True : ln.PositionLabelBackground = ln.Color : ln.PositionLabelFont.Color = Color.White
            ln.PositionFormatter = Function(v) v.ToString("0.000")
        Next

        Dim grupos = {(MurosFichaService.eEsbeltez.Esbelto, "Esbelto hw/lw ≥ 2", colEsbelto),
                      (MurosFichaService.eEsbeltez.Intermedio, "Intermedio 1.5–2", colInter),
                      (MurosFichaService.eEsbeltez.Bajo, "Bajo hw/lw ≤ 1.5", colBajo)}
        Dim dirs = {(eNumeradores.eDireccion.X, ScottPlot.MarkerShape.filledCircle, "X"),
                    (eNumeradores.eDireccion.Y, ScottPlot.MarkerShape.filledSquare, "Y")}
        For Each grupo In grupos
            For Each dirInfo In dirs
                Dim esb = grupo.Item1, dirSel = dirInfo.Item1
                Dim subPts = pts.Where(Function(p) p.Esbeltez = esb AndAlso p.Direccion = dirSel).ToList()
                If subPts.Count = 0 Then Continue For
                fp.Plot.AddScatterPoints(subPts.Select(Function(p) p.ALR).ToArray(),
                                         subPts.Select(Function(p) p.VNorm).ToArray(),
                                         grupo.Item3, 11, dirInfo.Item2, $"{grupo.Item2} · {dirInfo.Item3}")
            Next
        Next

        ' Nombres: todos si son pocos; si no, solo protagónicos y los que pasan un límite.
        Dim etiquetar = If(pts.Count <= 25, pts,
                           pts.Where(Function(p) p.Protagonico OrElse p.ALR > LIMITE_ALR OrElse
                                                 p.VNorm > MurosFichaService.VNORM_ALFA_C).ToList())
        For Each p In etiquetar
            Dim t = fp.Plot.AddText(p.Label, p.ALR, p.VNorm, size:=11, color:=_tema.Texto)
            t.Alignment = ScottPlot.Alignment.LowerLeft
            t.PixelOffsetX = 6 : t.PixelOffsetY = -4
        Next

        fp.Plot.XAxis.Label("ALR = Pu / (f'c·Ag)", color:=_tema.TextoTenue, size:=15)
        fp.Plot.YAxis.Label("v / √f'c = Vu / (Acv·√f'c)   [MPa^0.5]", color:=_tema.TextoTenue, size:=15)
        fp.Plot.XAxis.TickLabelStyle(fontSize:=13.0F)
        fp.Plot.YAxis.TickLabelStyle(fontSize:=13.0F)
        fp.Plot.SetAxisLimits(0, Math.Max(0.45, pts.Max(Function(p) p.ALR) * 1.15),
                              0, Math.Max(0.7, pts.Max(Function(p) p.VNorm) * 1.15))
        Dim leg = fp.Plot.Legend(enable:=True, location:=ScottPlot.Alignment.UpperRight)
        leg.FillColor = _tema.Panel : leg.FontColor = _tema.Texto : leg.OutlineColor = _tema.Separador
        fp.Refresh()
        Return fp
    End Function


    ' =====================================================================
    '  Índices en altura: mapa de calor muro × piso (MurosAlturaService)
    ' =====================================================================
    Private _indiceAltura As MurosAlturaService.eIndice = MurosAlturaService.eIndice.Peor

    Private Sub ArmarVistaAltura(g As TableLayoutPanel)
        Dim mz As MurosAlturaService.MatrizAltura
        Try
            mz = MurosAlturaService.Matriz(If(Muros()?.Lista_Muros, New List(Of Muro)), _indiceAltura)
        Catch ex As Exception
            Logger.Error(ex, "Form_Graficos_Muros.ArmarVistaAltura")
            mz = New MurosAlturaService.MatrizAltura With {.Indice = _indiceAltura}
        End Try

        Dim nNo = mz.Contar(Function(c) c.NoCumple)
        Dim nVal = mz.Contar(Function(c) c.Valido)
        Dim nBaja = mz.Contar(Function(c) c.Salto < 0)
        Dim nMurosNo = 0
        For i = 0 To mz.Muros.Count - 1
            For j = 0 To mz.Pisos.Count - 1
                If mz.Celdas(i, j).NoCumple Then nMurosNo += 1 : Exit For
            Next
        Next
        Dim pisoCrit = "—", nCrit = 0
        For j = 0 To mz.Pisos.Count - 1
            Dim n = 0
            For i = 0 To mz.Muros.Count - 1
                If mz.Celdas(i, j).NoCumple Then n += 1
            Next
            If n > nCrit Then nCrit = n : pisoCrit = mz.Pisos(j).Nombre
        Next

        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("PISOS QUE NO CUMPLEN", nNo.ToString(), If(nNo > 0, _tema.Rojo, _tema.Verde),
                                                        $"de {nVal} muro·piso con dato", _tema), 0, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("MUROS AFECTADOS", nMurosNo.ToString(), If(nMurosNo > 0, _tema.Rojo, _tema.Verde),
                                                        $"de {mz.Muros.Count} con algún piso < {Funciones_00_Varias.UMBRAL_CD:0.00}", _tema), 1, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("PISO CRÍTICO", pisoCrit, If(nCrit > 0, _tema.Ambar, _tema.Verde),
                                                        If(nCrit > 0, $"{nCrit} muro(s) no cumplen ahí", "ningún piso con fallas"), _tema), 2, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("CAÍDAS BRUSCAS ▼", nBaja.ToString(), If(nBaja > 0, _tema.Ambar, _tema.Verde),
                                                        $"baja ≥ {MurosAlturaService.SALTO_RELATIVO * 100:0} % vs. el piso de abajo", _tema), 3, 0)

        Dim cont As New Panel With {.Dock = DockStyle.Fill, .BackColor = _tema.Panel}
        Dim barra As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 38, .BackColor = _tema.Panel,
                                               .Padding = New Padding(8, 4, 8, 0), .WrapContents = False}
        barra.Controls.Add(New Label With {.Text = "Índice:", .AutoSize = True, .ForeColor = _tema.TextoTenue,
                                           .Margin = New Padding(0, 8, 6, 0), .Font = New Font("Segoe UI", 9.5F)})
        For Each op In {(MurosAlturaService.eIndice.Peor, "Peor (flexo, cortante)"), (MurosAlturaService.eIndice.Flexo, "Flexo definitivo"),
                        (MurosAlturaService.eIndice.Cortante, "Cortante"), (MurosAlturaService.eIndice.EB, "EB (Ash)")}
            Dim activa = (op.Item1 = _indiceAltura)
            Dim b As New Button With {.Text = op.Item2, .FlatStyle = FlatStyle.Flat, .AutoSize = True, .Height = 28,
                                      .Font = New Font("Segoe UI Semibold", 9.0F), .Cursor = Cursors.Hand, .Tag = op.Item1,
                                      .ForeColor = If(activa, Color.White, _tema.Texto),
                                      .BackColor = If(activa, _tema.Acento, _tema.PanelAlt), .Margin = New Padding(0, 0, 6, 0)}
            b.FlatAppearance.BorderColor = If(activa, _tema.Acento, _tema.Separador)
            AddHandler b.Click, Sub(s, ev)
                                    _indiceAltura = CType(CType(s, Button).Tag, MurosAlturaService.eIndice)
                                    Reconstruir()
                                End Sub
            barra.Controls.Add(b)
        Next
        cont.Controls.Add(New MapaCalorAltura(mz, _tema) With {.Dock = DockStyle.Fill})
        cont.Controls.Add(barra)

        Dim panel = ScottDashboardHelpers.PanelConTitulo(
            "Cada celda es un muro en un piso  ·  color = C/D  ·  ▲▼ cambio ≥ 30 % respecto al piso de abajo del mismo muro  ·  pase el mouse para ver el detalle",
            cont, _tema)
        g.Controls.Add(panel, 0, 1)
        g.SetColumnSpan(panel, 4)
        g.SetRowSpan(panel, 2)
    End Sub

    ''' <summary>Mapa de calor muro × piso dibujado en GDI+ (columnas = muros X y luego Y; filas = pisos, arriba el último).</summary>
    Private Class MapaCalorAltura
        Inherits Panel

        Private ReadOnly _m As MurosAlturaService.MatrizAltura
        Private ReadOnly _t As DashboardTheme
        Private ReadOnly _tip As New ToolTip With {.InitialDelay = 150, .ReshowDelay = 50}
        Private _hover As New Point(-1, -1)
        Private _cw As Single = 40, _ch As Single = 22
        Private Const IZQ As Integer = 78, SUP As Integer = 92, PIE As Integer = 40
        Private Const MIN_W As Integer = 40, MAX_W As Integer = 96, MIN_H As Integer = 20, MAX_H As Integer = 42

        Public Sub New(m As MurosAlturaService.MatrizAltura, t As DashboardTheme)
            _m = m : _t = t
            DoubleBuffered = True : ResizeRedraw = True : AutoScroll = True
            BackColor = t.Panel
        End Sub

        Private ReadOnly Property NM As Integer
            Get
                Return _m.Muros.Count
            End Get
        End Property
        Private ReadOnly Property NP As Integer
            Get
                Return _m.Pisos.Count
            End Get
        End Property

        Protected Overrides Sub OnSizeChanged(e As EventArgs)
            MyBase.OnSizeChanged(e)
            If NM = 0 OrElse NP = 0 Then Return
            _cw = CSng(Math.Max(MIN_W, Math.Min(MAX_W, (Width - IZQ - 30) / NM)))
            _ch = CSng(Math.Max(MIN_H, Math.Min(MAX_H, (Height - SUP - PIE - 20) / NP)))
            Dim minSz As New Size(CInt(IZQ + _cw * NM + 12), CInt(SUP + _ch * NP + PIE))
            If minSz <> AutoScrollMinSize Then AutoScrollMinSize = minSz
            Invalidate()
        End Sub

        Private Function ColorCelda(c As MurosAlturaService.Celda) As Color
            If Math.Round(c.Valor, 2) < Funciones_00_Varias.UMBRAL_CD Then Return _t.Rojo
            If c.Valor < 1.15 Then Return _t.Ambar
            Return _t.Verde
        End Function

        Private Function RectCelda(i As Integer, j As Integer) As RectangleF
            Return New RectangleF(IZQ + i * _cw, SUP + (NP - 1 - j) * _ch, _cw, _ch)
        End Function

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            Dim gr = e.Graphics
            gr.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
            gr.TextRenderingHint = Drawing.Text.TextRenderingHint.ClearTypeGridFit
            If NM = 0 OrElse NP = 0 Then
                Using f As New Font("Segoe UI", 11, FontStyle.Italic), br As New SolidBrush(_t.TextoTenue)
                    gr.DrawString("Sin muros con secciones calculadas.", f, br, 20, 20)
                End Using
                Return
            End If
            gr.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y)

            Using fPiso As New Font("Segoe UI Semibold", 8.5F),
                  fMuro As New Font("Segoe UI Semibold", 8.5F),
                  fGrupo As New Font("Segoe UI", 8.5F, FontStyle.Bold),
                  fVal As New Font("Segoe UI", If(_cw >= 52, 8.5F, 7.5F)),
                  fPie As New Font("Segoe UI", 8.5F, FontStyle.Italic),
                  brTxt As New SolidBrush(_t.Texto), brTenue As New SolidBrush(_t.TextoTenue),
                  brBlanco As New SolidBrush(Color.White), brAlt As New SolidBrush(_t.PanelAlt),
                  brMarca As New SolidBrush(Color.FromArgb(235, 255, 255, 255)),
                  brMarcaBorde As New Pen(Color.FromArgb(160, 0, 0, 0), 1.0F),
                  penCelda As New Pen(_t.Panel, 1.5F), penGrupo As New Pen(_t.TextoTenue, 2.0F),
                  penHover As New Pen(_t.Texto, 2.0F)

                ' Nombres de piso (izquierda).
                For j = 0 To NP - 1
                    Dim r = RectCelda(0, j)
                    Dim sz = gr.MeasureString(_m.Pisos(j).Nombre, fPiso)
                    gr.DrawString(_m.Pisos(j).Nombre, fPiso, brTxt, IZQ - sz.Width - 6, r.Y + (_ch - sz.Height) / 2)
                Next

                ' Encabezados de muro (rotados si no caben) y grupos por dirección.
                Dim iniGrupo = 0
                For i = 0 To NM
                    Dim fin = (i = NM) OrElse (i > 0 AndAlso _m.Muros(i).Direccion <> _m.Muros(i - 1).Direccion)
                    If fin AndAlso i > iniGrupo Then
                        Dim x0 = IZQ + iniGrupo * _cw, x1 = IZQ + i * _cw
                        Dim txt = "Dirección " & _m.Muros(iniGrupo).Direccion.ToString()
                        gr.DrawLine(penGrupo, x0 + 2, 18.0F, x1 - 2, 18.0F)
                        Dim sz = gr.MeasureString(txt, fGrupo)
                        gr.DrawString(txt, fGrupo, brTenue, x0 + (x1 - x0 - sz.Width) / 2, 1)
                        If iniGrupo > 0 Then gr.DrawLine(penGrupo, x0, 20.0F, x0, SUP + NP * _ch)
                        iniGrupo = i
                    End If
                    If i = NM Then Exit For
                    Dim lbl = If(_m.Muros(i).Label, _m.Muros(i).Name)
                    Dim szL = gr.MeasureString(lbl, fMuro)
                    Dim xc = IZQ + i * _cw + _cw / 2
                    If szL.Width <= _cw - 4 Then
                        gr.DrawString(lbl, fMuro, brTxt, xc - szL.Width / 2, SUP - szL.Height - 4)
                    Else
                        Dim st = gr.Save()
                        gr.TranslateTransform(xc - szL.Height / 2, SUP - 4)
                        gr.RotateTransform(-60)
                        gr.DrawString(lbl, fMuro, brTxt, 0, 0)
                        gr.Restore(st)
                    End If
                Next

                ' Celdas.
                For i = 0 To NM - 1
                    For j = 0 To NP - 1
                        Dim c = _m.Celdas(i, j)
                        Dim r = RectCelda(i, j)
                        If Not c.HaySeccion Then Continue For
                        Dim txt As String, brT As Brush
                        If c.Valido Then
                            Using b As New SolidBrush(ColorCelda(c))
                                gr.FillRectangle(b, r)
                            End Using
                            txt = If(c.Valor > MurosAlturaService.ESCALA_MAX_CD * 5, ">" & (MurosAlturaService.ESCALA_MAX_CD * 5).ToString("0"), c.Valor.ToString("0.00"))
                            brT = brBlanco
                        Else
                            gr.FillRectangle(brAlt, r)
                            txt = If(c.NoRequiere, "n.r.", "—")
                            brT = brTenue
                        End If
                        gr.DrawRectangle(penCelda, r.X, r.Y, r.Width, r.Height)
                        If _ch >= 16 Then
                            Dim sz = gr.MeasureString(txt, fVal)
                            If sz.Width <= _cw - 2 Then gr.DrawString(txt, fVal, brT, r.X + (_cw - sz.Width) / 2 - If(c.Salto <> 0, 4, 0), r.Y + (_ch - sz.Height) / 2)
                        End If
                        If c.Salto <> 0 Then
                            Dim h = Math.Min(9.0F, _ch * 0.42F), tx = r.Right - h - 3, ty = r.Y + (_ch - h) / 2
                            Dim pts = If(c.Salto > 0,
                                {New PointF(tx, ty + h), New PointF(tx + h, ty + h), New PointF(tx + h / 2, ty)},
                                {New PointF(tx, ty), New PointF(tx + h, ty), New PointF(tx + h / 2, ty + h)})
                            gr.FillPolygon(brMarca, pts)
                            gr.DrawPolygon(brMarcaBorde, pts)
                        End If
                    Next
                Next
                If _hover.X >= 0 Then
                    Dim r = RectCelda(_hover.X, _hover.Y)
                    gr.DrawRectangle(penHover, r.X, r.Y, r.Width, r.Height)
                End If

                ' Leyenda.
                Dim yPie = SUP + NP * _ch + 12
                Dim xL As Single = IZQ
                For Each it In {(_t.Rojo, $"< {Funciones_00_Varias.UMBRAL_CD:0.00} no cumple"), (_t.Ambar, $"{Funciones_00_Varias.UMBRAL_CD:0.00}–1.15"),
                                (_t.Verde, "≥ 1.15"), (_t.PanelAlt, "— sin dato · n.r. no requiere EB")}
                    Using b As New SolidBrush(it.Item1)
                        gr.FillRectangle(b, xL, yPie + 2, 14, 12)
                    End Using
                    gr.DrawString(it.Item2, fPie, brTenue, xL + 18, yPie)
                    xL += 22 + gr.MeasureString(it.Item2, fPie).Width + 12
                Next
                gr.DrawString($"▲▼ cambio ≥ {MurosAlturaService.SALTO_RELATIVO * 100:0} % vs. piso de abajo", fPie, brTenue, xL, yPie)
            End Using
        End Sub

        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim x = e.X - AutoScrollPosition.X, y = e.Y - AutoScrollPosition.Y
            Dim i = CInt(Math.Floor((x - IZQ) / _cw)), fila = CInt(Math.Floor((y - SUP) / _ch))
            Dim j = NP - 1 - fila
            Dim nuevo = If(i >= 0 AndAlso i < NM AndAlso fila >= 0 AndAlso fila < NP AndAlso _m.Celdas(i, j).HaySeccion, New Point(i, j), New Point(-1, -1))
            If nuevo = _hover Then Return
            _hover = nuevo
            Invalidate()
            If _hover.X < 0 Then _tip.SetToolTip(Me, "") : Return
            Dim c = _m.Celdas(i, j)
            Dim m = _m.Muros(i)
            Dim t = $"{If(m.Label, m.Name)} · {_m.Pisos(j).Nombre}{vbCrLf}"
            If c.NoRequiere Then
                t &= "No requiere elemento de borde"
            ElseIf Not c.Valido Then
                t &= "Sin dato"
            Else
                t &= $"C/D = {c.Valor:0.00}  ({If(c.NoCumple, "no cumple", "cumple")})"
                If j > 0 Then
                    For k = j - 1 To 0 Step -1
                        If _m.Celdas(i, k).Valido Then t &= $"{vbCrLf}piso de abajo ({_m.Pisos(k).Nombre}): {_m.Celdas(i, k).Valor:0.00}" : Exit For
                    Next
                End If
                If c.Salto > 0 Then t &= vbCrLf & "▲ sube bruscamente"
                If c.Salto < 0 Then t &= vbCrLf & "▼ cae bruscamente"
            End If
            _tip.SetToolTip(Me, t)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            If _hover.X >= 0 Then _hover = New Point(-1, -1) : Invalidate()
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _tip.Dispose()
            MyBase.Dispose(disposing)
        End Sub
    End Class

    ' =====================================================================
    '  Derivas por piso calculadas de los desplazamientos de ETABS
    ' =====================================================================
    Private _casoDeriva As String = Nothing     ' Nothing = envolvente de todos los casos

    Private Sub ArmarVistaDerivas(g As TableLayoutPanel)
        Dim proy = Form_06_PagMuros.proyecto
        Dim tabla As LaboratorioEB.TablaDesplazLab = Nothing
        Dim pisos As New List(Of MurosAlturaService.PisoAltura)
        Dim dx As New List(Of MurosAlturaService.DerivaPiso), dy As New List(Of MurosAlturaService.DerivaPiso)
        Try
            Dim tablas = LaboratorioEB.DesplazamientosLab.DesdeProyecto(proy)
            tabla = If(LaboratorioEB.DesplazamientosLab.Preferida(tablas), tablas.FirstOrDefault())
            pisos = MurosAlturaService.Pisos(Muros()?.Lista_Muros)
            If tabla IsNot Nothing Then
                If _casoDeriva IsNot Nothing AndAlso Not tabla.Casos("X").Concat(tabla.Casos("Y")).Contains(_casoDeriva) Then _casoDeriva = Nothing
                dx = MurosAlturaService.Derivas(tabla, "X", pisos, _casoDeriva)
                dy = MurosAlturaService.Derivas(tabla, "Y", pisos, _casoDeriva)
            End If
        Catch ex As Exception
            Logger.Error(ex, "Form_Graficos_Muros.ArmarVistaDerivas")
        End Try

        Dim lim = MurosAlturaService.LimitesDeriva.De(Form_00_PaginaPrincipal.proyecto?.Elementos?.Muros).Elastico
        Dim mx = dx.OrderByDescending(Function(d) d.Deriva).FirstOrDefault()
        Dim my = dy.OrderByDescending(Function(d) d.Deriva).FirstOrDefault()
        Dim nSup = dx.Concat(dy).Where(Function(d) d.Deriva > lim).Select(Function(d) d.Piso).Distinct().Count()
        Dim kpi = Function(d As MurosAlturaService.DerivaPiso) As String
                      Return If(d Is Nothing, "—", (d.Deriva * 100).ToString("0.00") & " %")
                  End Function
        Dim hint = Function(d As MurosAlturaService.DerivaPiso) As String
                       Return If(d Is Nothing, "sin dato", $"{d.Piso} · {d.Caso}")
                   End Function
        Dim colorD = Function(d As MurosAlturaService.DerivaPiso) As Color
                         Return If(d Is Nothing, _tema.TextoTenue, If(d.Deriva > lim, _tema.Rojo, If(d.Deriva > 0.8 * lim, _tema.Ambar, _tema.Verde)))
                     End Function
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("DERIVA MÁXIMA X", kpi(mx), colorD(mx), hint(mx), _tema), 0, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("DERIVA MÁXIMA Y", kpi(my), colorD(my), hint(my), _tema), 1, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi($"PISOS > {lim * 100:0.0} %", nSup.ToString(), If(nSup > 0, _tema.Rojo, _tema.Verde),
                                                        "límite NSR-10 A.6.4.1 (concreto)", _tema), 2, 0)
        g.Controls.Add(ScottDashboardHelpers.TarjetaKpi("FUENTE", If(tabla Is Nothing, "sin tabla",
                                                        If(tabla.Magnitud = LaboratorioEB.MagnitudTablaDesplaz.Desplazamiento, "desplaz.", "Story Drifts")),
                                                        If(tabla Is Nothing, _tema.Rojo, If(tabla.Magnitud = LaboratorioEB.MagnitudTablaDesplaz.Desplazamiento, _tema.Acento, _tema.Ambar)),
                                                        If(tabla Is Nothing, "cargue la hoja de ETABS", tabla.Hoja), _tema), 3, 0)

        Dim cont As New Panel With {.Dock = DockStyle.Fill, .BackColor = _tema.Panel}
        Dim barra As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 38, .BackColor = _tema.Panel,
                                               .Padding = New Padding(8, 5, 8, 0), .WrapContents = False}
        If tabla IsNot Nothing Then
            barra.Controls.Add(New Label With {.Text = "Caso:", .AutoSize = True, .ForeColor = _tema.TextoTenue,
                                               .Margin = New Padding(0, 6, 6, 0), .Font = New Font("Segoe UI", 9.5F)})
            Dim cmb As New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .Width = 360, .FlatStyle = FlatStyle.Flat,
                                          .BackColor = _tema.PanelAlt, .ForeColor = _tema.Texto, .Font = New Font("Segoe UI", 9.5F)}
            cmb.Items.Add("Envolvente de todos los casos")
            For Each c In tabla.Casos("X").Concat(tabla.Casos("Y")).Distinct(StringComparer.OrdinalIgnoreCase)
                cmb.Items.Add(c)
            Next
            cmb.SelectedIndex = If(_casoDeriva Is Nothing, 0, Math.Max(0, cmb.Items.IndexOf(_casoDeriva)))
            AddHandler cmb.SelectionChangeCommitted, Sub()
                                                         _casoDeriva = If(cmb.SelectedIndex <= 0, Nothing, cmb.SelectedItem.ToString())
                                                         Reconstruir()
                                                     End Sub
            barra.Controls.Add(cmb)
        End If
        Dim btn As New Button With {.Text = If(tabla Is Nothing OrElse tabla.Magnitud <> LaboratorioEB.MagnitudTablaDesplaz.Desplazamiento,
                                               "Cargar desplazamientos ETABS…", "Reemplazar desplazamientos…"),
                                    .FlatStyle = FlatStyle.Flat, .AutoSize = True, .Height = 28, .Cursor = Cursors.Hand,
                                    .Font = New Font("Segoe UI Semibold", 9.0F), .ForeColor = _tema.Texto, .BackColor = _tema.PanelAlt,
                                    .Margin = New Padding(12, 0, 0, 0)}
        btn.FlatAppearance.BorderColor = _tema.Separador
        AddHandler btn.Click, Sub() CargarDesplazamientos(proy)
        barra.Controls.Add(btn)

        cont.Controls.Add(PlotDerivas(tabla, dx, dy, pisos))
        cont.Controls.Add(barra)
        Dim panel = ScottDashboardHelpers.PanelConTitulo(
            "Deriva de cada piso = Δ desplazamiento / altura del piso (cotas de los muros)  ·  valores de ETABS tal como se exportaron, sin amplificar",
            cont, _tema)
        g.Controls.Add(panel, 0, 1)
        g.SetColumnSpan(panel, 4)
        g.SetRowSpan(panel, 2)
    End Sub

    Private Sub CargarDesplazamientos(proy As Proyecto)
        If proy Is Nothing Then Return
        Using dlg As New OpenFileDialog With {.Title = "Excel de ETABS con Story Max Over Avg Displacements",
                                              .Filter = "Excel|*.xlsx;*.xls;*.xlsm"}
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                Cursor = Cursors.WaitCursor
                Dim hoja = LaboratorioEB.DesplazamientosLab.CargarEnProyecto(dlg.FileName, proy)
                Cursor = Cursors.Default
                If hoja Is Nothing Then
                    MessageBox.Show(Me, "El archivo no trae una hoja de desplazamientos de piso reconocible" & vbCrLf &
                                    "(Story Max Over Avg Displacements o Diaphragm Center Of Mass Displacements).",
                                    "Desplazamientos", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                    Return
                End If
                Logger.Info("Form_Graficos_Muros", "Desplazamientos de piso cargados: " & hoja)
                _casoDeriva = Nothing
                Reconstruir()
            Catch ex As Exception
                Cursor = Cursors.Default
                Logger.Error(ex, "Form_Graficos_Muros.CargarDesplazamientos", dlg.FileName)
                MessageBox.Show(Me, "No se pudo leer el archivo: " & ex.Message, "Desplazamientos", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Function PlotDerivas(tabla As LaboratorioEB.TablaDesplazLab,
                                 dx As List(Of MurosAlturaService.DerivaPiso), dy As List(Of MurosAlturaService.DerivaPiso),
                                 pisos As List(Of MurosAlturaService.PisoAltura)) As ScottPlot.FormsPlot
        Dim fp As New ScottPlot.FormsPlot With {.Dock = DockStyle.Fill}
        ScottDashboardHelpers.EstilizarPlot(fp, _tema)
        If tabla Is Nothing OrElse (dx.Count = 0 AndAlso dy.Count = 0) Then
            fp.Plot.Title(If(tabla Is Nothing, "El proyecto no tiene desplazamientos de piso: use «Cargar desplazamientos ETABS…»",
                                               "Los pisos de la tabla no coinciden con los de los muros"), color:=_tema.TextoTenue, size:=12)
            fp.Refresh()
            Return fp
        End If

        Dim lim = MurosAlturaService.LimitesDeriva.De(Form_00_PaginaPrincipal.proyecto?.Elementos?.Muros).Elastico * 100
        Dim lnLim = fp.Plot.AddVerticalLine(lim, _tema.Rojo, 2.0F, ScottPlot.LineStyle.Dash, $"límite {lim:0.0#} %")
        lnLim.PositionLabel = True : lnLim.PositionLabelBackground = _tema.Rojo : lnLim.PositionLabelFont.Color = Color.White
        lnLim.PositionFormatter = Function(v) v.ToString("0.0#") & " %"

        ' Escalones: la deriva es constante en la altura del piso.
        Dim zBase = If(pisos.Count > 0, pisos.Min(Function(p) p.ZBot), 0)
        For Each serie In {(dx, _tema.Acento, "X"), (dy, Color.FromArgb(147, 112, 219), "Y")}
            If serie.Item1.Count = 0 Then Continue For
            Dim xs As New List(Of Double), ys As New List(Of Double)
            For Each d In serie.Item1.OrderBy(Function(q) q.ZTop)
                xs.Add(d.Deriva * 100) : ys.Add(d.ZTop - d.Altura - zBase)
                xs.Add(d.Deriva * 100) : ys.Add(d.ZTop - zBase)
            Next
            Dim sc = fp.Plot.AddScatter(xs.ToArray(), ys.ToArray(), serie.Item2, 2.5F, 0, label:="Dirección " & serie.Item3)
            Dim pmx = serie.Item1.OrderByDescending(Function(q) q.Deriva).First()
            Dim t = fp.Plot.AddText($"{pmx.Deriva * 100:0.00} % · {pmx.Piso}", pmx.Deriva * 100, pmx.ZTop - pmx.Altura / 2 - zBase, size:=11, color:=serie.Item2)
            t.Alignment = ScottPlot.Alignment.MiddleLeft : t.PixelOffsetX = 6
        Next

        ' Ticks del eje Y con los nombres de piso en su cota superior.
        If pisos.Count > 0 AndAlso pisos.Count <= 40 Then
            fp.Plot.YAxis.ManualTickPositions(pisos.Select(Function(p) p.ZTop - zBase).ToArray(), pisos.Select(Function(p) p.Nombre).ToArray())
        End If
        Dim dMax = dx.Concat(dy).Max(Function(d) d.Deriva) * 100
        fp.Plot.SetAxisLimits(0, Math.Max(lim * 1.25, dMax * 1.2), 0, pisos.Max(Function(p) p.ZTop) - zBase + 0.5)
        fp.Plot.XAxis.Label("Deriva de piso  [% de la altura del piso]", color:=_tema.TextoTenue, size:=15)
        fp.Plot.YAxis.Label("Piso (en su cota superior)", color:=_tema.TextoTenue, size:=15)
        fp.Plot.XAxis.TickLabelStyle(fontSize:=13.0F)
        fp.Plot.YAxis.TickLabelStyle(fontSize:=12.0F)
        Dim leg = fp.Plot.Legend(enable:=True, location:=ScottPlot.Alignment.LowerRight)
        leg.FillColor = _tema.Panel : leg.FontColor = _tema.Texto : leg.OutlineColor = _tema.Separador
        fp.Refresh()
        Return fp
    End Function

    Private Function TituloVista(v As Vista) As String
        Select Case v
            Case Vista.Flexo : Return "Flexo-compresión (C/D)  ·  peor sección de la altura"
            Case Vista.Cortante : Return "Cortante (C/D)  ·  peor sección de la altura"
            Case Vista.ALR : Return "ALR (máx G, D)  ·  límite " & LIMITE_ALR.ToString("F2")
            Case Else : Return "Elementos de Borde"
        End Select
    End Function

    Private Function DatosParaVista(v As Vista) As List(Of ItemCD)
        Dim res As New List(Of ItemCD)
        For Each f In _filas
            Dim etiq = f.Label & "  (" & f.Direccion & ")"
            Select Case v
                Case Vista.Flexo
                    res.Add(New ItemCD(etiq, If(f.FFlexMin > 0, CDbl(f.FFlexMin), -1.0)))
                Case Vista.Cortante
                    res.Add(New ItemCD(etiq, If(f.FCortMin > 0, CDbl(f.FCortMin), -1.0)))
                Case Vista.ALR
                    Dim alr = Math.Max(f.ALR_G, f.ALR_D)
                    res.Add(New ItemCD(etiq, If(alr > 0, CDbl(alr), -1.0)))
            End Select
        Next
        Return res
    End Function

    Private Function ConteoElemBorde() As List(Of CategoriaConteo)
        Dim esp As Integer, no As Integer, noReq As Integer
        For Each f In _filas
            For Each eb In {f.EBIzq, f.EBDer}
                If String.IsNullOrWhiteSpace(eb) Then Continue For
                If eb.Contains("Especial") Then
                    esp += 1
                ElseIf eb.Contains("No Requiere") OrElse eb.Contains("No requiere") Then
                    noReq += 1
                Else
                    no += 1
                End If
            Next
        Next
        Dim res As New List(Of CategoriaConteo) From {
            New CategoriaConteo("Especializado", esp, _tema.Rojo),
            New CategoriaConteo("No Especial", no, _tema.Ambar),
            New CategoriaConteo("No Requiere", noReq, _tema.Verde)}
        Return res
    End Function

    Private Function CategoriasResumen() As List(Of CategoriaConteo)
        Dim nombres = {"Flexo", "Cort.", "ALR"}
        Dim vistas = {Vista.Flexo, Vista.Cortante, Vista.ALR}
        Dim res As New List(Of CategoriaConteo)
        For i = 0 To 2
            Dim items = DatosParaVista(vistas(i))
            Dim pos = items.Where(Function(x) x.Valor > 0).Select(Function(x) x.Valor).ToList()
            Dim prom = If(pos.Count = 0, 0.0, pos.Average())
            If vistas(i) = Vista.ALR Then
                Dim col = If(prom <= LIMITE_ALR, _tema.Verde, If(prom <= LIMITE_ALR * 1.1, _tema.Ambar, _tema.Rojo))
                res.Add(New CategoriaConteo(nombres(i), CInt(prom * 1000) / 10, col))
            Else
                res.Add(New CategoriaConteo(nombres(i), CInt(prom * 100), _tema.ColorPorCD(prom)))
            End If
        Next
        Return res
    End Function

End Class
