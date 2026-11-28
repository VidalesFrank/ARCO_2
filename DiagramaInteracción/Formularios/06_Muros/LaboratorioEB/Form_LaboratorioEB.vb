Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms
Imports ARCO.LaboratorioEB

' ════════════════════════════════════════════════════════════════════════════
'  Form_LaboratorioEB — Laboratorio de elementos de borde (EXPERIMENTAL)
'
'  Solo lectura: trabaja sobre el muro de referencia (docs/laboratorio-eb.md)
'  y NO toca el proyecto ni el diseño de muros. Todo el cálculo vive en
'  EvaluadorLabEB / LecturaLabEB; aquí solo se leen parámetros y se dibuja.
'
'  Nitidez: abrir con Form_LaboratorioEB.Abrir(owner). Crea la ventana en un
'  contexto DPI per-monitor v2 (el resto de ARCO sigue "unaware", ver
'  app.manifest) y toda la maqueta se escala con _esc. Las fuentes van en
'  píxeles ya escalados (DibujoLab.Fuente).
' ════════════════════════════════════════════════════════════════════════════
Public Class Form_LaboratorioEB
    Inherits Form

    Private ReadOnly _metodos As List(Of IMetodoEB) = CatalogoMetodosEB.Todos()
    Private ReadOnly _evaluador As EvaluadorLabEB
    Private ReadOnly _esc As Single
    Private _tema As TemaLab = TemaLab.Oscuro()
    Private _ev As EvaluacionLabEB
    Private _todos As Dictionary(Of String, EvaluacionLabEB)
    Private _p As ParametrosLabEB
    Private _nivelSel As Integer = 0
    Private _cargando As Boolean = True
    Private _verDetalle As Boolean = False
    Private _xPastilla As Single

    ' Controles
    Private _encabezado As Panel, _aviso As Label, _panelPar As Panel
    Private _cmbMetodo As ComboBox, _cmbBase As ComboBox, _cmbForma As ComboBox, _cmbModelo As ComboBox
    Private _numDelta As NumericUpDown, _numEps As NumericUpDown, _numLpLw As NumericUpDown
    Private _numFrac As NumericUpDown, _numDerMin As NumericUpDown, _numUmbral As NumericUpDown, _numPu As NumericUpDown
    Private _chkComparar As CheckBox, _btnTema As Button, _btnImagen As Button, _btnRestaurar As Button
    Private _btnLectura As Button, _btnDetalle As Button
    Private _kpis As LabEBKpis
    Private _diag As LabEBDiagramas
    Private _seccion As LabEBSeccion
    Private _texto As LabEBTexto
    Private _grid As DataGridView
    Private _split As SplitContainer
    Private ReadOnly _colores As New List(Of Control)     ' controles WinForms que se repintan al cambiar de tema

    ''' <summary>Abre el laboratorio nítido en pantallas escaladas (per-monitor v2 solo para esta ventana).</summary>
    Public Shared Sub Abrir(owner As IWin32Window)
        Dim anterior = DpiLab.Activar()
        Try
            Dim f As New Form_LaboratorioEB()
            f.Show(owner)
        Finally
            DpiLab.Restaurar(anterior)
        End Try
    End Sub

    Public Sub New()
        _esc = Math.Max(1.0F, DpiLab.EscalaActual())
        _evaluador = New EvaluadorLabEB(ReferenciaLabEB.Muro(), ReferenciaLabEB.Seccion())
        AutoScaleMode = AutoScaleMode.None
        Text = "ARCO · Laboratorio de elementos de borde — EXPERIMENTAL"
        StartPosition = FormStartPosition.Manual
        Dim wa = Screen.FromPoint(Cursor.Position).WorkingArea
        Size = New Size(CInt(Math.Min(S(1560), wa.Width * 0.96)), CInt(Math.Min(S(980), wa.Height * 0.96)))
        Location = New Point(wa.Left + (wa.Width - Width) \ 2, wa.Top + (wa.Height - Height) \ 2)
        MinimumSize = New Size(S(1150), S(720))
        Font = Fnt(9.0F)
        DoubleBuffered = True
        ConstruirInterfaz()
        AplicarTema()
        _cargando = False
        AddHandler Load, Sub()
                             ' Forzar ahora los HWND que se crearían tarde (fuera del contexto DPI de la ventana).
                             If _grid.ContextMenuStrip IsNot Nothing Then
                                 Dim h = _grid.ContextMenuStrip.Handle
                             End If
                         End Sub
        AddHandler Shown, Sub()
                              _split.SplitterDistance = CInt(_split.Height * 0.57)
                              Recalcular()
                          End Sub
    End Sub

    Private Function S(v As Single) As Integer
        Return CInt(Math.Round(v * _esc))
    End Function

    Private Function Fnt(pt As Single, Optional estilo As FontStyle = FontStyle.Regular) As Font
        Return DibujoLab.Fuente(pt, _esc, estilo)
    End Function

    ' ─────────────────────────────────────────────────────────────────────
    '  Construcción
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub ConstruirInterfaz()
        ' Encabezado
        _encabezado = New Panel With {.Dock = DockStyle.Top, .Height = S(58)}
        AddHandler _encabezado.Paint, AddressOf PintarEncabezado
        _cmbMetodo = New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .FlatStyle = FlatStyle.Flat, .Width = S(380), .Font = Fnt(10.0F)}
        For Each m In _metodos : _cmbMetodo.Items.Add($"{m.Id} — {m.Nombre}") : Next
        _cmbMetodo.SelectedIndex = 0
        AddHandler _cmbMetodo.SelectedIndexChanged, Sub() Recalcular(False)
        _chkComparar = New CheckBox With {.Appearance = Appearance.Button, .Text = "Comparar métodos", .FlatStyle = FlatStyle.Flat,
                                          .TextAlign = ContentAlignment.MiddleCenter, .Size = New Size(S(150), S(30)), .Font = Fnt(9.0F, FontStyle.Bold), .Cursor = Cursors.Hand}
        AddHandler _chkComparar.CheckedChanged, Sub()
                                                    _diag.Comparar = _chkComparar.Checked
                                                    AplicarTema()
                                                    _diag.Invalidate()
                                                End Sub
        _btnTema = BotonPlano("Tema claro", S(110))
        AddHandler _btnTema.Click, Sub()
                                       _tema = If(_tema.Nombre = "Oscuro", TemaLab.Claro(), TemaLab.Oscuro())
                                       _btnTema.Text = If(_tema.Nombre = "Oscuro", "Tema claro", "Tema oscuro")
                                       AplicarTema()
                                   End Sub
        _btnImagen = BotonPlano("Exportar imagen", S(130))
        AddHandler _btnImagen.Click, Sub() ExportarImagen()
        _encabezado.Controls.AddRange(New Control() {_cmbMetodo, _chkComparar, _btnTema, _btnImagen})
        AddHandler _encabezado.Resize, Sub() UbicarEncabezado()

        _aviso = New Label With {.Dock = DockStyle.Top, .Height = S(24), .TextAlign = ContentAlignment.MiddleCenter, .Font = Fnt(8.5F, FontStyle.Bold),
            .Text = "MODO EXPERIMENTAL  ·  herramienta de estudio, solo lectura  ·  no modifica el proyecto ni el diseño de muros  ·  muro de referencia (docs/laboratorio-eb.md)"}

        _kpis = New LabEBKpis With {.Dock = DockStyle.Top, .Height = S(86), .Escala = _esc}

        _panelPar = ConstruirParametros()

        _diag = New LabEBDiagramas With {.Dock = DockStyle.Fill, .Escala = _esc}
        AddHandler _diag.NivelClic, Sub(i) Seleccionar(i)
        AddHandler _diag.NivelHover, Sub(i)
                                         _seccion.Nivel = If(i >= 0, i, _nivelSel)
                                         _seccion.Invalidate()
                                     End Sub

        _split = New SplitContainer With {.Dock = DockStyle.Fill, .Orientation = Orientation.Horizontal, .SplitterWidth = S(6), .FixedPanel = FixedPanel.None}
        _split.Panel1.Controls.Add(_diag)

        Dim abajo As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 3, .RowCount = 1, .Padding = New Padding(0), .Margin = New Padding(0)}
        abajo.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 43))
        abajo.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 28))
        abajo.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 29))
        abajo.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        _grid = ConstruirGrid()
        Dim marcoGrid As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(S(8), S(4), S(4), S(8)), .Margin = New Padding(0)}
        marcoGrid.Controls.Add(_grid)
        _colores.Add(marcoGrid)
        _seccion = New LabEBSeccion With {.Dock = DockStyle.Fill, .Escala = _esc, .Margin = New Padding(0, 0, 0, S(4))}

        Dim panelTexto As New Panel With {.Dock = DockStyle.Fill, .Margin = New Padding(0, 0, S(4), S(4))}
        _texto = New LabEBTexto With {.Dock = DockStyle.Fill, .Escala = _esc}
        Dim barraTexto As New Panel With {.Dock = DockStyle.Top, .Height = S(34), .Padding = New Padding(S(6), S(6), S(6), 0)}
        _btnLectura = BotonPlano("Lectura", S(96))
        _btnDetalle = BotonPlano("Detalle del nivel", S(130))
        Dim btnCopiar = BotonPlano("Copiar", S(66))
        _btnLectura.Dock = DockStyle.Left : _btnDetalle.Dock = DockStyle.Left : btnCopiar.Dock = DockStyle.Right
        AddHandler _btnLectura.Click, Sub() CambiarTexto(False)
        AddHandler _btnDetalle.Click, Sub() CambiarTexto(True)
        AddHandler btnCopiar.Click, Sub()
                                        Try
                                            Clipboard.SetText(_texto.TextoPlano())
                                        Catch ex As Exception
                                            Logger.Warning("Form_LaboratorioEB.Copiar", ex.Message)
                                        End Try
                                    End Sub
        barraTexto.Controls.AddRange(New Control() {btnCopiar, _btnDetalle, _btnLectura})
        _colores.Add(barraTexto) : _colores.Add(panelTexto)
        panelTexto.Controls.Add(_texto)
        panelTexto.Controls.Add(barraTexto)

        abajo.Controls.Add(marcoGrid, 0, 0)
        abajo.Controls.Add(_seccion, 1, 0)
        abajo.Controls.Add(panelTexto, 2, 0)
        _colores.Add(abajo)
        _split.Panel2.Controls.Add(abajo)

        Controls.Add(_split)
        Controls.Add(_panelPar)
        Controls.Add(_kpis)
        Controls.Add(_aviso)
        Controls.Add(_encabezado)
        UbicarEncabezado()
    End Sub

    Private Function BotonPlano(texto As String, ancho As Integer) As Button
        Dim b As New Button With {.Text = texto, .FlatStyle = FlatStyle.Flat, .Size = New Size(ancho, S(30)), .Font = Fnt(8.8F), .Cursor = Cursors.Hand}
        b.FlatAppearance.BorderSize = 1
        _colores.Add(b)
        Return b
    End Function

    Private Sub UbicarEncabezado()
        If _encabezado Is Nothing Then Return
        Dim y = (_encabezado.Height - S(30)) \ 2
        _cmbMetodo.Location = New Point(S(330), y + S(2))
        _chkComparar.Location = New Point(_cmbMetodo.Right + S(14), y)
        _btnImagen.Location = New Point(_encabezado.Width - _btnImagen.Width - S(14), y)
        _btnTema.Location = New Point(_btnImagen.Left - _btnTema.Width - S(8), y)
    End Sub

    Private Sub PintarEncabezado(sender As Object, e As PaintEventArgs)
        Dim g = e.Graphics
        DibujoLab.Calidad(g)
        Dim r = _encabezado.ClientRectangle
        Dim c1 = If(_tema.Nombre = "Oscuro", Color.FromArgb(40, 40, 43), Color.FromArgb(87, 87, 87))
        Dim c2 = If(_tema.Nombre = "Oscuro", Color.FromArgb(28, 28, 30), Color.FromArgb(70, 70, 72))
        Using br As New LinearGradientBrush(r, c1, c2, LinearGradientMode.Vertical) : g.FillRectangle(br, r) : End Using
        Using pen As New Pen(_tema.Acento, S(2)) : g.DrawLine(pen, 0, r.Bottom - S(1), r.Width, r.Bottom - S(1)) : End Using
        ' logotipo
        Dim lg As New RectangleF(S(14), S(13), S(32), S(32))
        Using p = DibujoLab.Redondeado(lg, S(7)), br As New LinearGradientBrush(lg, _tema.Acento, DibujoLab.Mezcla(_tema.Acento, Color.Black, 0.35F), LinearGradientMode.ForwardDiagonal)
            g.FillPath(br, p)
        End Using
        Using pen As New Pen(Color.FromArgb(30, 30, 30), S(2.2F))
            g.DrawLine(pen, lg.X + S(9), lg.Bottom - S(7), lg.X + S(9), lg.Y + S(7))
            g.DrawLine(pen, lg.Right - S(9), lg.Bottom - S(7), lg.Right - S(9), lg.Y + S(7))
            g.DrawLine(pen, lg.X + S(9), lg.Bottom - S(7), lg.Right - S(9), lg.Bottom - S(7))
        End Using
        Using f1 = Fnt(13.0F, FontStyle.Bold), f2 = Fnt(8.0F), b1 As New SolidBrush(Color.White), b2 As New SolidBrush(Color.FromArgb(185, 185, 190))
            g.DrawString("LABORATORIO EB", f1, b1, S(54), S(9))
            _xPastilla = S(54) + g.MeasureString("LABORATORIO EB", f1).Width + S(8)
            g.DrawString("Elementos de borde · NSR-10 C.21.9.6", f2, b2, S(56), S(33))
        End Using
        Using f = Fnt(8.0F, FontStyle.Bold)
            DibujoLab.Pastilla(g, "EXPERIMENTAL", f, New PointF(_xPastilla, S(21)), _tema.Acento, Color.Black, _esc, StringAlignment.Near)
        End Using
        If _ev IsNot Nothing Then
            Dim cl = _ev.Metodo.Clase
            Dim txt = If(cl = ClaseMetodo.Normativo, "NORMATIVO", If(cl = ClaseMetodo.Comparativo, "COMPARATIVO", "INVESTIGACIÓN"))
            Using f = Fnt(8.0F, FontStyle.Bold)
                DibujoLab.Pastilla(g, txt, f, New PointF(_chkComparar.Right + S(14), S(29)), _tema.ColorClase(cl), Color.White, _esc, StringAlignment.Near)
            End Using
        End If
    End Sub

    Private Function ConstruirParametros() As Panel
        Dim p As New Panel With {.Dock = DockStyle.Right, .Width = S(276), .AutoScroll = True, .Padding = New Padding(S(14), S(10), S(10), S(10))}
        _colores.Add(p)
        Dim y = S(12)
        Dim xV = S(156), wV = S(84)
        Dim Seccion = Sub(t As String)
                          y += S(6)
                          Dim l As New Label With {.Text = t.ToUpperInvariant(), .Location = New Point(S(14), y), .AutoSize = True, .Font = Fnt(8.0F, FontStyle.Bold), .Tag = "sec"}
                          p.Controls.Add(l) : _colores.Add(l)
                          y += S(24)
                      End Sub
        Dim Num = Function(etiqueta As String, valor As Decimal, min As Decimal, max As Decimal, dec As Integer, paso As Decimal) As NumericUpDown
                      Dim l As New Label With {.Text = etiqueta, .Location = New Point(S(14), y + S(4)), .AutoSize = True, .Font = Fnt(8.8F)}
                      p.Controls.Add(l) : _colores.Add(l)
                      Dim n As New NumericUpDown With {.Location = New Point(xV, y), .Width = wV, .Minimum = min, .Maximum = max, .Font = Fnt(9.0F),
                                                       .DecimalPlaces = dec, .Increment = paso, .Value = valor, .TextAlign = HorizontalAlignment.Right, .BorderStyle = BorderStyle.FixedSingle}
                      AddHandler n.ValueChanged, Sub() Recalcular()
                      p.Controls.Add(n) : _colores.Add(n)
                      y += S(31)
                      Return n
                  End Function
        Dim Cmb = Function(etiqueta As String, items As String(), sel As Integer) As ComboBox
                      Dim l As New Label With {.Text = etiqueta, .Location = New Point(S(14), y), .AutoSize = True, .Font = Fnt(8.8F)}
                      p.Controls.Add(l) : _colores.Add(l)
                      y += S(20)
                      Dim c As New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .FlatStyle = FlatStyle.Flat, .Location = New Point(S(14), y), .Width = S(226), .Font = Fnt(9.0F)}
                      c.Items.AddRange(items) : c.SelectedIndex = sel
                      AddHandler c.SelectedIndexChanged, Sub() Recalcular()
                      p.Controls.Add(c) : _colores.Add(c)
                      y += S(34)
                      Return c
                  End Function

        Seccion("Demanda")
        _numDelta = Num("δ techo objetivo [m]", 0.285D, 0D, 2D, 4, 0.005D)
        _numPu = Num("Pu en la base [kN]", 3000D, 0D, 30000D, 0, 250D)
        Seccion("Criterios")
        _numEps = Num("εc,lim", 0.003D, 0.001D, 0.05D, 4, 0.0005D)
        _numDerMin = Num("δu/hw mínimo", 0.007D, 0D, 0.02D, 4, 0.0005D)
        _numUmbral = Num("Umbral de alerta", 0.9D, 0.5D, 1D, 2, 0.05D)
        Seccion("Curvaturas")
        _cmbBase = Cmb("Base (diferencias finitas)", {"Empotrada (θ0 = 0)", "Extrapolada", "No evaluable"}, 0)
        _numLpLw = Num("Lp / lw", 0.5D, 0.05D, 3D, 2, 0.05D)
        _numFrac = Num("Fracción plástica", 0.65D, 0D, 1D, 2, 0.05D)
        _cmbForma = Cmb("Distribución plástica", {"Triangular en Lp", "Uniforme en Lp"}, 0)
        Seccion("Sección")
        _cmbModelo = Cmb("Concreto para C demanda", {"Popovics sin confinar", "No confinado parabólico"}, 0)

        _btnRestaurar = BotonPlano("Restaurar referencia", S(226))
        _btnRestaurar.Location = New Point(S(14), y + S(6))
        AddHandler _btnRestaurar.Click, Sub() Restaurar()
        p.Controls.Add(_btnRestaurar)
        y += S(50)
        Dim nota As New Label With {.Location = New Point(S(14), y), .Size = New Size(S(226), S(210)), .Font = Fnt(8.0F), .Tag = "tenue",
            .Text = "Muro de referencia: 0.25 × 4.00 m, f'c 28 MPa, fy 420 MPa; bordes 3 pares #6, alma #4 @ 0.25 m en 2 cortinas. 10 pisos de 3 m." & vbCrLf & vbCrLf &
                    "La forma deformada es la del caso B del documento; δ objetivo la escala." & vbCrLf & vbCrLf &
                    "Pase el cursor por los diagramas: la sección de abajo muestra ese nivel. Clic para fijarlo."}
        p.Controls.Add(nota) : _colores.Add(nota)
        Return p
    End Function

    Private Sub Restaurar()
        _cargando = True
        _numDelta.Value = 0.285D : _numPu.Value = 3000D : _numEps.Value = 0.003D : _numDerMin.Value = 0.007D
        _numUmbral.Value = 0.9D : _cmbBase.SelectedIndex = 0 : _numLpLw.Value = 0.5D : _numFrac.Value = 0.65D
        _cmbForma.SelectedIndex = 0 : _cmbModelo.SelectedIndex = 0
        _cargando = False
        Recalcular()
    End Sub

    Private Function ConstruirGrid() As DataGridView
        Dim g As New DataGridView With {
            .Dock = DockStyle.Fill, .ReadOnly = True, .AllowUserToAddRows = False, .AllowUserToDeleteRows = False, .AllowUserToResizeRows = False,
            .RowHeadersVisible = False, .SelectionMode = DataGridViewSelectionMode.FullRowSelect, .MultiSelect = False,
            .BorderStyle = BorderStyle.None, .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            .EnableHeadersVisualStyles = False, .CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            .ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None, .ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            .ColumnHeadersHeight = S(30)}
        g.RowTemplate.Height = S(25)
        g.ColumnHeadersDefaultCellStyle.Font = Fnt(8.0F, FontStyle.Bold)
        g.DefaultCellStyle.Font = Fnt(8.1F)
        For Each col In {"Nivel", "z", "u mm", "Magnitud", "Cnom", "Cdem", "Clim", "C / Clim", "Estado", "εc ‰", "LEB,h"}
            Dim c = g.Columns(g.Columns.Add("c" & g.Columns.Count, col))
            c.SortMode = DataGridViewColumnSortMode.NotSortable
        Next
        Dim pesos = {78, 64, 78, 104, 86, 86, 86, 150, 112, 84, 72}
        For k = 0 To pesos.Length - 1 : g.Columns(k).FillWeight = pesos(k) : Next
        For Each c As DataGridViewColumn In g.Columns
            If c.Index > 0 AndAlso c.Index <> 7 AndAlso c.Index <> 8 Then c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        Next
        AddHandler g.CellPainting, AddressOf Grid_CellPainting
        AddHandler g.SelectionChanged, Sub()
                                           If _cargando OrElse g.CurrentRow Is Nothing OrElse _ev Is Nothing Then Return
                                           Dim i = CInt(g.CurrentRow.Tag)
                                           If i <> _nivelSel Then Seleccionar(i, False)
                                       End Sub
        Try
            GridCopiarPegar.Activar(g)
        Catch ex As Exception
            Logger.Warning("Form_LaboratorioEB.ConstruirGrid", ex.Message)
        End Try
        _colores.Add(g)
        Return g
    End Function

    ''' <summary>Columna C/Clim con barra y columna Estado con pastilla.</summary>
    Private Sub Grid_CellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse _ev Is Nothing OrElse (e.ColumnIndex <> 7 AndAlso e.ColumnIndex <> 8) Then Return
        Dim i = CInt(_grid.Rows(e.RowIndex).Tag)
        Dim rn = _ev.Metodo.Niveles(i)
        Dim g = e.Graphics
        e.PaintBackground(e.CellBounds, (e.State And DataGridViewElementStates.Selected) <> 0)
        DibujoLab.Calidad(g)
        Dim col = _tema.ColorEstado(rn.Estado)
        Dim r = e.CellBounds
        If e.ColumnIndex = 7 Then
            Dim txt = If(rn.Estado = EstadoEval.NoEvaluable, "—", DibujoLab.F(rn.Indice, 3))
            Using f = Fnt(8.6F, FontStyle.Bold), b As New SolidBrush(_tema.Texto)
                Dim tw = g.MeasureString("0.000 ", f).Width
                Dim bw = r.Width - tw - S(14)
                If rn.Estado <> EstadoEval.NoEvaluable AndAlso bw > S(10) Then
                    Dim t = CSng(If(Double.IsInfinity(rn.Indice), 1, Math.Min(1, rn.Indice / 2)))
                    Dim rb As New RectangleF(r.X + S(6), r.Y + r.Height / 2 - S(4), bw, S(8))
                    Using p = DibujoLab.Redondeado(rb, S(4)), bb As New SolidBrush(DibujoLab.ConAlfa(_tema.TextoTenue, 50)) : g.FillPath(bb, p) : End Using
                    Using p = DibujoLab.Redondeado(New RectangleF(rb.X, rb.Y, Math.Max(S(8), bw * t), rb.Height), S(4)), bb As New SolidBrush(col) : g.FillPath(bb, p) : End Using
                    Using pen As New Pen(_tema.Texto, S(1)) : g.DrawLine(pen, rb.X + bw / 2, rb.Y - S(3), rb.X + bw / 2, rb.Bottom + S(3)) : End Using
                End If
                Dim sz = g.MeasureString(txt, f)
                g.DrawString(txt, f, b, r.Right - sz.Width - S(4), r.Y + (r.Height - sz.Height) / 2)
            End Using
        Else
            Dim txt = If(rn.Estado = EstadoEval.NoEvaluable, "n/e", If(rn.Estado = EstadoEval.Excede AndAlso Double.IsInfinity(rn.Indice), "Aplasta", If(rn.Estado = EstadoEval.Cumple, "OK", rn.Estado.ToString())))
            If rn.EsSeccionCritica Then txt &= " ◆"
            Using f = Fnt(7.2F, FontStyle.Bold)
                Dim fondo = If(rn.Estado = EstadoEval.NoEvaluable, DibujoLab.ConAlfa(_tema.Gris, 70), col)
                DibujoLab.Pastilla(g, txt, f, New PointF(r.X + S(6), r.Y + r.Height / 2.0F), fondo, If(rn.Estado = EstadoEval.NoEvaluable, _tema.Texto, Color.White), _esc, StringAlignment.Near)
            End Using
        End If
        e.Handled = True
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Tema
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub AplicarTema()
        Dim t = _tema
        BackColor = t.Fondo
        _aviso.BackColor = If(t.Nombre = "Oscuro", Color.FromArgb(52, 42, 14), Color.FromArgb(255, 236, 179))
        _aviso.ForeColor = If(t.Nombre = "Oscuro", t.Acento, Color.FromArgb(120, 70, 0))
        _split.BackColor = t.Fondo
        _split.Panel1.BackColor = t.Fondo : _split.Panel2.BackColor = t.Fondo
        For Each c In {CType(_kpis, ControlLab), _seccion, _texto}
            c.Tema = t : c.Invalidate()
        Next
        _diag.Tema = t : _diag.Invalidate()
        _cmbMetodo.BackColor = Color.FromArgb(52, 52, 56) : _cmbMetodo.ForeColor = Color.White
        EstiloToggle(_chkComparar, _chkComparar.Checked, True)
        For Each c In _colores
            If TypeOf c Is Button Then
                Dim b = DirectCast(c, Button)
                Dim enEncabezado = (b.Parent Is _encabezado)
                Dim activo = (b Is _btnLectura AndAlso Not _verDetalle) OrElse (b Is _btnDetalle AndAlso _verDetalle)
                EstiloToggle(b, activo, enEncabezado)
            ElseIf TypeOf c Is Label Then
                Dim tg = CStr(c.Tag)
                c.ForeColor = If(tg = "sec", t.Acento, If(tg = "tenue", t.TextoTenue, t.TextoSec))
                c.BackColor = Color.Transparent
            ElseIf TypeOf c Is NumericUpDown OrElse TypeOf c Is ComboBox Then
                c.BackColor = t.PanelAlt : c.ForeColor = t.Texto
            ElseIf TypeOf c Is DataGridView Then
                EstiloGrid(DirectCast(c, DataGridView))
            ElseIf c Is _panelPar Then
                c.BackColor = t.Panel
            Else
                c.BackColor = t.Fondo
            End If
        Next
        _encabezado.Invalidate()
    End Sub

    Private Sub EstiloToggle(b As ButtonBase, activo As Boolean, enEncabezado As Boolean)
        Dim t = _tema
        Dim fondoBase = If(enEncabezado, Color.FromArgb(52, 52, 56), t.PanelAlt)
        Dim textoBase = If(enEncabezado, Color.FromArgb(230, 230, 232), t.Texto)
        b.BackColor = If(activo, t.Acento, fondoBase)
        b.ForeColor = If(activo, Color.Black, textoBase)
        b.FlatAppearance.BorderColor = If(activo, t.Acento, If(enEncabezado, Color.FromArgb(80, 80, 86), t.Borde))
        b.FlatAppearance.MouseOverBackColor = If(activo, DibujoLab.Mezcla(t.Acento, Color.White, 0.15F), DibujoLab.Mezcla(fondoBase, Color.White, 0.08F))
        b.FlatAppearance.CheckedBackColor = t.Acento
    End Sub

    Private Sub EstiloGrid(g As DataGridView)
        Dim t = _tema
        g.BackgroundColor = t.Panel
        g.GridColor = t.Rejilla
        g.DefaultCellStyle.BackColor = t.Panel
        g.DefaultCellStyle.ForeColor = t.Texto
        g.DefaultCellStyle.SelectionBackColor = DibujoLab.Mezcla(t.Panel, t.Acento, 0.22F)
        g.DefaultCellStyle.SelectionForeColor = t.Texto
        g.AlternatingRowsDefaultCellStyle.BackColor = DibujoLab.Mezcla(t.Panel, t.PanelAlt, 0.5F)
        g.AlternatingRowsDefaultCellStyle.SelectionBackColor = g.DefaultCellStyle.SelectionBackColor
        g.ColumnHeadersDefaultCellStyle.BackColor = t.PanelAlt
        g.ColumnHeadersDefaultCellStyle.ForeColor = t.TextoSec
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = t.PanelAlt
        g.Invalidate()
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Cálculo
    ' ─────────────────────────────────────────────────────────────────────
    Private Function Parametros() As ParametrosLabEB
        Return New ParametrosLabEB With {
            .DeltaObjetivo = CDbl(_numDelta.Value), .EpsLim = CDbl(_numEps.Value), .DerivaMinima = CDbl(_numDerMin.Value),
            .UmbralAlerta = CDbl(_numUmbral.Value), .FactorLpLw = CDbl(_numLpLw.Value), .FraccionPlastica = CDbl(_numFrac.Value),
            .Base = CType(_cmbBase.SelectedIndex, TratamientoBase)}
    End Function

    ''' <summary>Recalcula los seis métodos (cambian los parámetros) o solo cambia el activo.</summary>
    Private Sub Recalcular(Optional parametrosCambiaron As Boolean = True)
        If _cargando OrElse Not IsHandleCreated Then Return
        Try
            Cursor = Cursors.WaitCursor
            If parametrosCambiaron OrElse _todos Is Nothing Then
                _p = Parametros()
                ' El δ objetivo escala los desplazamientos de referencia (misma forma deformada).
                Dim esc = CDbl(_numDelta.Value) / ReferenciaLabEB.Desplazamientos.Last()
                For i = 0 To _evaluador.Muro.Niveles.Count - 1
                    _evaluador.Muro.Niveles(i).U = ReferenciaLabEB.Desplazamientos(i) * esc
                Next
                _evaluador.PuBase = CDbl(_numPu.Value)
                _evaluador.Modelo = If(_cmbModelo.SelectedIndex = 0, ModeloConcretoDemanda.PopovicsSinConfinar, ModeloConcretoDemanda.NoConfinadoParabolico)
                _evaluador.FormaPlastica = If(_cmbForma.SelectedIndex = 0, FormaCurvaturaPlastica.Triangular, FormaCurvaturaPlastica.Uniforme)
                _todos = _evaluador.EvaluarTodos(_p)
            End If
            _ev = _todos(_metodos(_cmbMetodo.SelectedIndex).Id)
            _diag.Evaluacion = _ev : _diag.Todos = _todos : _diag.Parametros = _p : _diag.NivelSeleccionado = _nivelSel
            _seccion.Evaluacion = _ev : _seccion.Seccion = _evaluador.Seccion : _seccion.Nivel = _nivelSel : _seccion.EpsLim = _p.EpsLim
            ActualizarKpis()
            LlenarTabla()
            LlenarTexto()
            _diag.Invalidate() : _seccion.Invalidate() : _encabezado.Invalidate()
        Catch ex As Exception
            Logger.Error(ex, "Form_LaboratorioEB.Recalcular")
            _texto.Limpiar()
            _texto.Agregar("Error en el cálculo: " & ex.Message, _tema.Rojo, True)
            _texto.Invalidate()
        Finally
            Cursor = Cursors.Default
        End Try
    End Sub

    Private Sub Seleccionar(i As Integer, Optional moverTabla As Boolean = True)
        If _ev Is Nothing OrElse i < 0 OrElse i >= _ev.Muro.Niveles.Count Then Return
        _nivelSel = i
        _diag.NivelSeleccionado = i : _diag.Invalidate()
        _seccion.Nivel = i : _seccion.Invalidate()
        If moverTabla Then
            _cargando = True
            For Each row As DataGridViewRow In _grid.Rows
                If CInt(row.Tag) = i Then _grid.CurrentCell = row.Cells(0) : Exit For
            Next
            _cargando = False
        End If
        If _verDetalle Then LlenarTexto()
    End Sub

    Private Sub ActualizarKpis()
        Dim t = _tema, m = _ev.Muro, r = _ev.Metodo
        Dim crit = _ev.Normativo.Niveles(0)
        _kpis.Items.Clear()
        _kpis.Items.Add(New KpiLab With {.Titulo = "NSR-10 (A) · SECCIÓN CRÍTICA", .Valor = DibujoLab.F(crit.Indice, 2),
            .Detalle = If(crit.Estado = EstadoEval.NoEvaluable, "no evaluable", If(_ev.RequiereNormativo, "REQUIERE elemento de borde", "no requiere por desplazamientos")),
            .Color = t.ColorEstado(crit.Estado), .Progreso = crit.Indice})
        Dim idx = r.IndiceMaximo()
        Dim nivMax = r.Niveles.Where(Function(x) Not Double.IsNaN(x.Indice)).OrderByDescending(Function(x) x.Indice).FirstOrDefault()
        _kpis.Items.Add(New KpiLab With {.Titulo = $"MÉTODO {r.Id} · ÍNDICE MÁXIMO", .Valor = If(Double.IsPositiveInfinity(idx), "∞", DibujoLab.F(idx, 2)),
            .Detalle = If(nivMax Is Nothing, "sin datos", $"en z = {nivMax.Z:F1} m · {r.Clase.ToString().ToLower()}"),
            .Color = If(nivMax Is Nothing, t.Gris, t.ColorEstado(nivMax.Estado)), .Progreso = If(Double.IsInfinity(idx), 1.5, idx)})
        _kpis.Items.Add(New KpiLab With {.Titulo = "EJE NEUTRO EN LA BASE", .Valor = DibujoLab.F(m.Niveles(0).Cnom, 3) & " m",
            .Detalle = $"Clim A = {DibujoLab.F(crit.Clim, 3)} m" & If(Double.IsNaN(m.Niveles(0).Cdemanda), "", $" · Cdem {m.Niveles(0).Cdemanda:F3}"), .Color = t.CNom})
        Dim eps = _ev.SeccionDem.Where(Function(s) s IsNot Nothing AndAlso s.Convergio).Select(Function(s) s.EpsConcreto).DefaultIfEmpty(Double.NaN).Max()
        _kpis.Items.Add(New KpiLab With {.Titulo = "εc MÁX. BAJO DEMANDA", .Valor = If(Double.IsNaN(eps), "—", $"{eps * 1000:F2}‰"),
            .Detalle = If(Double.IsNaN(eps), "solo métodos de curvatura (D·E·F)", $"εlim = {_p.EpsLim * 1000:F1}‰ · IDε {eps / _p.EpsLim:F2}"),
            .Color = If(Double.IsNaN(eps), t.Gris, If(eps > _p.EpsLim, t.Rojo, t.CDem)), .Progreso = If(Double.IsNaN(eps), Double.NaN, eps / _p.EpsLim)})
        Dim dTop = m.Niveles.Last().U
        _kpis.Items.Add(New KpiLab With {.Titulo = "DESPLAZAMIENTO DE TECHO", .Valor = $"{dTop * 1000:F0} mm",
            .Detalle = $"δ/hw = {dTop / m.H * 100:F2} % · H = {m.H:F1} m · lw = {m.Niveles(0).Lw:F2} m", .Color = t.Desplaz})
        _kpis.Items.Add(New KpiLab With {.Titulo = "DETALLADO NORMATIVO", .Valor = If(_ev.RequiereNormativo, $"{_ev.ExtensionVerticalNormativa:F2} m", "—"),
            .Detalle = If(_ev.RequiereNormativo, $"extensión vertical · LEB,h ≥ {_todos("A").LEBh(0):F2} m", "sin elemento de borde por desplazamientos"),
            .Color = If(_ev.RequiereNormativo, t.Rojo, t.Verde)})
        Dim nEx = r.Niveles.Where(Function(x) x.Estado = EstadoEval.Excede).Count()
        Dim nAl = r.Niveles.Where(Function(x) x.Estado = EstadoEval.Alerta).Count()
        Dim nNE = r.Niveles.Where(Function(x) x.Estado = EstadoEval.NoEvaluable).Count()
        _kpis.Items.Add(New KpiLab With {.Titulo = $"NIVELES · MÉTODO {r.Id}", .Valor = $"{nEx} / {r.Niveles.Count}",
            .Detalle = $"exceden · {nAl} en alerta · {nNE} no evaluables", .Color = If(nEx > 0, t.Rojo, If(nAl > 0, t.Ambar, t.Verde))})
        _kpis.Invalidate()
    End Sub

    Private Shared Function Fm(v As Double, fmt As String) As String
        If Double.IsNaN(v) Then Return "—"
        If Double.IsPositiveInfinity(v) Then Return "∞"
        Return v.ToString(fmt)
    End Function

    Private Sub LlenarTabla()
        _cargando = True
        _grid.Rows.Clear()
        Dim r = _ev.Metodo, m = _ev.Muro
        Dim mag = r.Niveles.FirstOrDefault(Function(x) x.NombreMagnitud <> "")
        _grid.Columns(3).HeaderText = If(mag Is Nothing, "Magnitud", mag.NombreMagnitud & If(mag.NombreMagnitud.StartsWith("φ"), " ‰/m", ""))
        For i = m.Niveles.Count - 1 To 0 Step -1
            Dim nv = m.Niveles(i), rn = r.Niveles(i)
            Dim dem = _ev.SeccionDem(i)
            Dim magTxt = If(rn.NombreMagnitud.StartsWith("φ"), Fm(rn.Magnitud * 1000, "F3"), Fm(rn.Magnitud, "F4"))
            Dim fila = _grid.Rows.Add(nv.Nombre, nv.Z.ToString("0.#"), Fm(nv.U * 1000, "F1"), magTxt,
                                      Fm(nv.Cnom, "F3"), Fm(nv.Cdemanda, "F3"), Fm(rn.Clim, If(rn.Clim >= 10, "F1", "F3")), "", "",
                                      If(dem Is Nothing OrElse Not dem.Convergio, "—", Fm(dem.EpsConcreto * 1000, "F2")), Fm(_ev.LEBh(i), "F2"))
            _grid.Rows(fila).Tag = i
            If rn.TipoC = TipoC.Demanda Then _grid.Rows(fila).Cells(5).Style.Font = Fnt(8.6F, FontStyle.Bold)
        Next
        _cargando = False
        Seleccionar(_nivelSel)
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Texto: lectura para decidir / detalle del nivel
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub CambiarTexto(detalle As Boolean)
        _verDetalle = detalle
        LlenarTexto()
        AplicarTema()
    End Sub

    Private Sub LlenarTexto()
        If _ev Is Nothing Then Return
        _texto.Limpiar()
        If _verDetalle Then LlenarDetalle() Else LlenarLectura()
        _texto.Invalidate()
    End Sub

    Private Sub LlenarLectura()
        Dim t = _tema
        _texto.Titulo = ""
        Dim lineas = LecturaLabEB.Generar(_todos, _p)
        For k = 0 To lineas.Count - 1
            Dim l = lineas(k)
            Dim col = t.TextoSec
            If k = 0 Then col = If(_ev.RequiereNormativo, t.Rojo, t.Verde)
            If l.Contains("ENCIMA") OrElse l.Contains("más exigente") Then col = t.Ambar
            If l.StartsWith("Los métodos B a F") Then
                _texto.Agregar("")
                _texto.Agregar(l, t.TextoTenue)
            Else
                _texto.Agregar(l, col, k = 0, True)
            End If
        Next
        _texto.Agregar("")
        _texto.Agregar($"Método activo: {_ev.Metodo.Id} — {_ev.Metodo.Nombre} ({_ev.Metodo.Clase})", t.TextoSec, True)
        For Each a In _ev.Metodo.Advertencias : _texto.Agregar("⚠ " & a, t.Ambar) : Next
    End Sub

    Private Sub LlenarDetalle()
        Dim t = _tema
        Dim r = _ev.Metodo, i = _nivelSel
        Dim rn = r.Niveles(i), nv = _ev.Muro.Niveles(i)
        _texto.Titulo = $"Nivel {nv.Nombre} · z = {nv.Z:F2} m · método {r.Id}"
        _texto.Agregar($"Pu = {_ev.Pu(i):F0} kN   u = {Fm(nv.U * 1000, "F2")} mm", t.TextoSec)
        If rn.Ecuacion <> "" Then _texto.Agregar(rn.Ecuacion, t.Texto, False, False, True)
        For Each kv In rn.Intermedios
            _texto.Agregar($"{kv.Key} = {Fm(kv.Value, If(Math.Abs(kv.Value) < 0.01 AndAlso kv.Value <> 0, "E4", "F4"))}", t.TextoSec, False, False, True)
        Next
        _texto.Agregar($"C usado {Fm(rn.C, "F4")} m ({rn.TipoC})  →  C/Clim = {rn.Grid_Indice()}  ·  {rn.Estado}", t.ColorEstado(rn.Estado), True)
        For Each a In rn.Advertencias : _texto.Agregar("⚠ " & a, t.Ambar) : Next
        _texto.Agregar("")
        Dim sn = _ev.SeccionNom(i)
        _texto.Agregar("Sección nominal (Whitney, εcu = 0.003)", t.CNom, True)
        _texto.Agregar(If(sn.Convergio, $"Cnom = {sn.C:F4} m   Mn = {sn.M:F0} kN·m   εs = {sn.EpsAceroTraccion:F4}", sn.Mensaje), t.TextoSec, False, False, True)
        Dim sd = _ev.SeccionDem(i)
        If sd IsNot Nothing Then
            _texto.Agregar("Sección bajo demanda (fibras)", t.CDem, True)
            _texto.Agregar($"φ = {Fm(rn.Magnitud, "E4")} 1/m   Cdem = {Fm(sd.C, "F4")} m   M = {Fm(sd.M, "F0")} kN·m", t.TextoSec, False, False, True)
            _texto.Agregar($"εc = φ·c = {Fm(sd.EpsConcreto, "F5")}   εs = {Fm(sd.EpsAceroTraccion, "F4")}", t.TextoSec, False, False, True)
            If sd.Convergio Then _texto.Agregar($"IDε = εc/εlim = {sd.EpsConcreto / _p.EpsLim:F3}  (= Cdem/Clim,φ)", t.TextoSec, False, False, True)
            If sd.Mensaje <> "" Then _texto.Agregar(sd.Mensaje, t.TextoTenue)
        End If
        If Not Double.IsNaN(_ev.LEBh(i)) Then _texto.Agregar($"LEB,h = max(c − 0.1·lw, c/2) = {_ev.LEBh(i):F3} m", t.Rojo, False, False, True)
        If i = 0 AndAlso _ev.RequiereNormativo Then
            _texto.Agregar($"Extensión vertical normativa = {_ev.ExtensionVerticalNormativa:F2} m  {_ev.AvisoExtension}", t.Rojo)
        End If
        _texto.Agregar("")
        _texto.Agregar("Hipótesis", t.TextoSec, True)
        For Each h In r.Hipotesis.Concat(_ev.Hipotesis) : _texto.Agregar(h, t.TextoTenue, False, True) : Next
        If r.Parametros.Count > 0 Then
            _texto.Agregar(String.Join("   ", r.Parametros.Select(Function(kv) $"{kv.Key} = {Fm(kv.Value, If(Math.Abs(kv.Value) < 0.01, "E3", "F3"))}")), t.TextoTenue, False, False, True)
        End If
        If r.Referencia <> "" Then _texto.Agregar("Referencia: " & r.Referencia, t.TextoTenue)
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Exportar
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub ExportarImagen()
        Using dlg As New SaveFileDialog With {.Filter = "Imagen PNG|*.png", .FileName = $"LaboratorioEB_{If(_ev Is Nothing, "", _ev.Metodo.Id)}_{Date.Now:yyyyMMdd_HHmm}.png"}
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                Using bmp = _diag.Renderizar(2.0F)
                    bmp.Save(dlg.FileName, Imaging.ImageFormat.Png)
                End Using
            Catch ex As Exception
                Logger.Error(ex, "Form_LaboratorioEB.ExportarImagen", dlg.FileName)
                MessageBox.Show(Me, "No se pudo guardar la imagen: " & ex.Message, "Laboratorio EB", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            End Try
        End Using
    End Sub

End Class

Namespace LaboratorioEB
    Public Module ResultadoNivelLabExt
        ''' <summary>Índice formateado para tabla y detalle.</summary>
        <System.Runtime.CompilerServices.Extension>
        Public Function Grid_Indice(rn As ResultadoNivelLab) As String
            If Double.IsPositiveInfinity(rn.Indice) Then Return "∞ (aplast.)"
            If Double.IsNaN(rn.Indice) Then Return "—"
            Return rn.Indice.ToString("F3")
        End Function
    End Module
End Namespace
