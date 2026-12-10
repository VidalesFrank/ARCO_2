Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports ARCO.eNumeradores

' ═══════════════════════════════════════════════════════════════════════════════
'  Form_Muros_Protagonicos — elegir los muros protagónicos viéndolos en planta.
'
'  Planta (PlantaCanvas, como la de Resultados) + gráfica %Vb / acumulado por
'  dirección. Un clic en un muro (planta o barra) lo mete o lo saca del grupo; los
'  umbrales se mueven y todo se redibuja al momento. Trabaja sobre un borrador
'  (SeleccionProtagonicos): el proyecto solo cambia con "Aplicar".
' ═══════════════════════════════════════════════════════════════════════════════
Public Class Form_Muros_Protagonicos
    Inherits Form

    ''' <summary>Se guardó otra selección: quien muestre protagónicos debe refrescarse.</summary>
    Public Shared Event ProtagonicosCambiaron()

    Private ReadOnly _proy As Proyecto
    Private _sel As SeleccionProtagonicos
    Private _rects As New Dictionary(Of SeleccionProtagonicos.Fila, RectangleF)
    Private _zoom As Double = 50
    Private _resaltado As SeleccionProtagonicos.Fila
    Private _cargando As Boolean = True

    Private _canvas As PlantaCanvas
    Private _numMin As NumericUpDown
    Private _numMax As NumericUpDown
    Private _numSalto As NumericUpDown
    Private _btnAjustes As Button
    Private _btnAplicar As Button
    Private _grafX As GraficaVb
    Private _grafY As GraficaVb

    Private Shared ReadOnly GrisARCO As Color = Color.FromArgb(87, 87, 87)
    Private Shared ReadOnly GrisClaro As Color = Color.FromArgb(224, 224, 224)
    Private Shared ReadOnly ColDemas As Color = Color.FromArgb(190, 190, 190)
    Private Shared ReadOnly ColIncluido As Color = Color.FromArgb(27, 145, 90)
    Private Shared ReadOnly ColRetirado As Color = Color.FromArgb(200, 55, 55)
    Private Shared ReadOnly ColAviso As Color = Color.FromArgb(230, 150, 0)

    Private Shared Function ColorDir(dirr As eDireccion) As Color
        Return If(dirr = eDireccion.X, InformeEstadoMurosGraficos.ColX, InformeEstadoMurosGraficos.ColY)
    End Function

    ''' <summary>Abre el selector. True si se guardó una selección.</summary>
    Public Shared Function Abrir(owner As IWin32Window, proy As Proyecto) As Boolean
        Dim cm = proy?.Elementos?.Muros
        If cm?.Lista_Muros Is Nothing OrElse Not cm.Lista_Muros.Any(Function(m) m IsNot Nothing AndAlso m.Porc_Vs > 0) Then
            MessageBox.Show(owner, "Primero calcule los muros (macroparámetros): los protagónicos se eligen por su porcentaje del cortante sísmico.",
                            "Muros protagónicos", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return False
        End If
        Using f As New Form_Muros_Protagonicos(proy)
            Return f.ShowDialog(owner) = DialogResult.OK
        End Using
    End Function

    ''' <summary>Avisa a las vistas abiertas (lo usa también Parámetros de diseño al cambiar los umbrales).</summary>
    Public Shared Sub NotificarCambio()
        RaiseEvent ProtagonicosCambiaron()
    End Sub

    Public Sub New()
        Me.New(Form_00_PaginaPrincipal.proyecto)
    End Sub

    Public Sub New(proy As Proyecto)
        _proy = proy
        _sel = New SeleccionProtagonicos(proy?.Elementos?.Muros)
        ConstruirUI()
        _numMin.Value = AControl(_sel.Criterio.Minimo, _numMin)
        _numMax.Value = AControl(_sel.Criterio.Maximo, _numMax)
        _numSalto.Value = AControl(_sel.Criterio.Salto, _numSalto)
        _cargando = False
        Actualizar()
    End Sub

    Private Shared Function AControl(fraccion As Double, num As NumericUpDown) As Decimal
        Return Math.Min(num.Maximum, Math.Max(num.Minimum, CDec(Math.Round(fraccion * 100, 1))))
    End Function

    ' =====================================================================
    '  UI
    ' =====================================================================
    Private Sub ConstruirUI()
        Me.Text = "Muros protagónicos — selección en planta"
        Dim area = Screen.PrimaryScreen.WorkingArea
        Me.Size = New Size(Math.Min(1400, area.Width - 40), Math.Min(840, area.Height - 40))
        Me.MinimumSize = New Size(960, 560)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.Font = New Font("Segoe UI", 9)
        Me.BackColor = Color.White
        Me.ShowInTaskbar = False
        Try
            Me.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
        Catch
        End Try

        ' ── Criterio (arriba) ────────────────────────────────────────
        Dim arriba As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 50, .BackColor = GrisARCO, .WrapContents = False,
                                                .Padding = New Padding(10, 10, 10, 0)}
        Dim tip As New ToolTip()
        Dim campo = Function(texto As String, ayuda As String, minimo As Decimal, maximo As Decimal) As NumericUpDown
                        Dim lbl As New Label With {.Text = texto, .AutoSize = True, .ForeColor = Color.White, .Margin = New Padding(6, 6, 4, 0),
                                                   .Font = New Font("Segoe UI", 9.5F)}
                        Dim num As New NumericUpDown With {.Minimum = minimo, .Maximum = maximo, .DecimalPlaces = 1, .Increment = 5D, .Width = 66,
                                                           .Font = New Font("Segoe UI", 10), .TextAlign = HorizontalAlignment.Right, .Margin = New Padding(0, 2, 12, 0)}
                        tip.SetToolTip(num, ayuda)
                        tip.SetToolTip(lbl, ayuda)
                        AddHandler num.ValueChanged, AddressOf CriterioCambio
                        arriba.Controls.Add(lbl)
                        arriba.Controls.Add(num)
                        Return num
                    End Function
        _numMin = campo("Acumular al menos (%Vb)", "Se agregan muros, de mayor a menor %Vb, hasta acumular este porcentaje del cortante de la dirección", 1D, 100D)
        _numMax = campo("Parar al llegar a (%Vb)", "Tope: alcanzado este acumulado no se agregan más muros", 1D, 100D)
        _numSalto = campo("Cortar en el salto (% del anterior)", "Pasado el mínimo, se corta cuando un muro toma este porcentaje o menos de lo que toma el anterior", 1D, 99D)
        arriba.Controls.Add(Boton("Valores de la empresa", 160, "40 % / 80 % / 75 %",
                                  Sub()
                                      Dim emp As New MurosMacroService.CriterioProtagonicos()
                                      _cargando = True
                                      _numMin.Value = AControl(emp.Minimo, _numMin)
                                      _numMax.Value = AControl(emp.Maximo, _numMax)
                                      _numSalto.Value = AControl(emp.Salto, _numSalto)
                                      _cargando = False
                                      CriterioCambio(Nothing, EventArgs.Empty)
                                  End Sub, tip))

        ' ── Botones (abajo) ──────────────────────────────────────────
        Dim abajo As New FlowLayoutPanel With {.Dock = DockStyle.Bottom, .Height = 48, .BackColor = Color.FromArgb(240, 240, 240),
                                               .FlowDirection = FlowDirection.RightToLeft, .WrapContents = False, .Padding = New Padding(8, 7, 8, 0)}
        _btnAplicar = Boton("Aplicar", 110, "Guarda el criterio y la selección en el proyecto", AddressOf Aplicar, tip)
        _btnAplicar.BackColor = GrisARCO
        _btnAplicar.ForeColor = Color.White
        Dim btnCancelar = Boton("Cancelar", 100, "Cierra sin cambiar el proyecto", Sub() Me.DialogResult = DialogResult.Cancel, tip)
        _btnAjustes = Boton("", 250, "Vuelve a lo que dice la regla en todos los muros",
                            Sub()
                                _sel.QuitarAjustes()
                                Actualizar()
                            End Sub, tip)
        abajo.Controls.AddRange({_btnAplicar, btnCancelar, _btnAjustes})
        Me.CancelButton = btnCancelar

        ' ── Gráficas (derecha) ───────────────────────────────────────
        Dim derecha As New TableLayoutPanel With {.Dock = DockStyle.Right, .Width = 500, .ColumnCount = 1, .RowCount = 2, .BackColor = GrisClaro,
                                                  .Padding = New Padding(1, 0, 0, 0)}
        derecha.RowStyles.Add(New RowStyle(SizeType.Percent, 50))
        derecha.RowStyles.Add(New RowStyle(SizeType.Percent, 50))
        _grafX = New GraficaVb(eDireccion.X) With {.Dock = DockStyle.Fill, .Margin = New Padding(0, 0, 0, 1)}
        _grafY = New GraficaVb(eDireccion.Y) With {.Dock = DockStyle.Fill, .Margin = New Padding(0)}
        For Each gr In {_grafX, _grafY}
            AddHandler gr.FilaClic, Sub(f) Alternar(f)
            AddHandler gr.FilaHover, Sub(f)
                                         _resaltado = f
                                         _canvas.Refrescar()
                                     End Sub
        Next
        derecha.Controls.Add(_grafX, 0, 0)
        derecha.Controls.Add(_grafY, 0, 1)

        ' ── Planta ───────────────────────────────────────────────────
        _canvas = New PlantaCanvas With {.Dock = DockStyle.Fill, .TituloVacio = "Sin muros para dibujar",
                                         .TextoAyuda = "Clic en un muro: lo incluye o lo saca de los protagónicos. Rueda: zoom · arrastrar: mover."}
        _canvas.OnResolverBounds = AddressOf Limites
        _canvas.OnDrawElementos = AddressOf DibujarMuros
        _canvas.OnHitTest = AddressOf MuroEn
        _canvas.OnBuildFicha = AddressOf Ficha
        _canvas.OnBuildLeyenda = AddressOf Leyenda
        AddHandler _canvas.ElementoSeleccionado, Sub(el) Alternar(TryCast(el, SeleccionProtagonicos.Fila))

        AddHandler Me.Shown, Sub()
                                 CargarGeometria()
                                 _canvas.GridLines = _proy?.Elementos?.Grids?.GridLines
                                 _canvas.AjustarVista()
                             End Sub

        Me.Controls.Add(_canvas)
        Me.Controls.Add(New Splitter With {.Dock = DockStyle.Right, .Width = 5, .BackColor = GrisClaro, .MinExtra = 350, .MinSize = 320})
        Me.Controls.Add(derecha)
        Me.Controls.Add(arriba)
        Me.Controls.Add(abajo)
    End Sub

    Private Shared Function Boton(texto As String, ancho As Integer, ayuda As String, accion As Action, tip As ToolTip) As Button
        Dim b As New Button With {.Text = texto, .Width = ancho, .Height = 30, .FlatStyle = FlatStyle.Flat, .BackColor = GrisClaro, .ForeColor = GrisARCO,
                                  .Font = New Font("Segoe UI", 9, FontStyle.Bold), .Cursor = Cursors.Hand, .Margin = New Padding(6, 0, 0, 0)}
        b.FlatAppearance.BorderSize = 0
        tip.SetToolTip(b, ayuda)
        AddHandler b.Click, Sub() accion()
        Return b
    End Function

    ' =====================================================================
    '  Acciones
    ' =====================================================================
    Private Sub CriterioCambio(sender As Object, e As EventArgs)
        If _cargando Then Return
        ' El tope no puede quedar por debajo del mínimo: el que se movió empuja al otro.
        If _numMax.Value < _numMin.Value Then
            _cargando = True
            If sender Is _numMax Then _numMin.Value = _numMax.Value Else _numMax.Value = _numMin.Value
            _cargando = False
        End If
        _sel.Criterio.Minimo = CDbl(_numMin.Value / 100D)
        _sel.Criterio.Maximo = CDbl(_numMax.Value / 100D)
        _sel.Criterio.Salto = CDbl(_numSalto.Value / 100D)
        _sel.Recalcular()
        Actualizar()
    End Sub

    Private Sub Alternar(f As SeleccionProtagonicos.Fila)
        If f Is Nothing Then Return
        _sel.Alternar(f)
        _canvas.SelectedElement = Nothing
        Actualizar()
    End Sub

    Private Sub Actualizar()
        Dim n = _sel.NumeroAjustes
        _btnAjustes.Text = If(n = 0, "Sin ajustes a mano", $"Quitar {n} {If(n = 1, "ajuste", "ajustes")} a mano")
        _btnAjustes.Enabled = n > 0
        _btnAplicar.Enabled = _sel.HayCortante
        _grafX.Mostrar(_sel)
        _grafY.Mostrar(_sel)
        _canvas.Refrescar()
    End Sub

    Private Sub Aplicar()
        _sel.Guardar(_proy.Elementos.Muros)
        Me.DialogResult = DialogResult.OK
        NotificarCambio()
    End Sub

    ' =====================================================================
    '  Planta
    ' =====================================================================
    Private Iterator Function TodasLasFilas() As IEnumerable(Of SeleccionProtagonicos.Fila)
        For Each dirr In {eDireccion.X, eDireccion.Y}
            For Each f In _sel.Filas(dirr)
                Yield f
            Next
        Next
    End Function

    Private Sub CargarGeometria()
        If _proy Is Nothing Then Return
        Try
            GeometriaPlantasService.ResolverYValidar(_proy)
        Catch ex As Exception
            Logger.Error(ex, "Form_Muros_Protagonicos.CargarGeometria")
        End Try
        _rects.Clear()
        Dim sinCoord = 0
        For Each f In TodasLasFilas()
            Dim m = f.Muro
            Dim b = MurosFichaService.SeccionBase(m)
            Dim lw = If(m.Lw > 0, m.Lw, If(b Is Nothing, 0.0F, b.Lw_Planos))
            Dim tw = If(m.tw > 0, m.tw, If(b Is Nothing, 0.0F, b.tw_Planos))
            If lw <= 0 OrElse (m.Coor_X = 0 AndAlso m.Coor_Y = 0) Then
                sinCoord += 1
                Continue For
            End If
            Dim w = If(m.Direccion = eDireccion.X, lw, tw), h = If(m.Direccion = eDireccion.X, tw, lw)
            _rects(f) = New RectangleF(m.Coor_X - w / 2, m.Coor_Y - h / 2, w, h)
        Next
        If sinCoord > 0 AndAlso _rects.Count > 0 Then
            _canvas.MostrarAviso($"{sinCoord} {If(sinCoord = 1, "muro no tiene", "muros no tienen")} coordenadas y no se dibuja{If(sinCoord = 1, "", "n")}: use las barras de la derecha.")
        ElseIf _rects.Count = 0 Then
            _canvas.MensajeVacio = "Los muros no tienen coordenadas en planta. Se pueden elegir en las barras de la derecha."
        End If
    End Sub

    Private Function Limites() As RectangleF
        If _rects.Count = 0 Then Return RectangleF.Empty
        Dim r = _rects.Values.First()
        For Each x In _rects.Values
            r = RectangleF.Union(r, x)
        Next
        Return r
    End Function

    ''' <summary>El muro más cercano al cursor, con 6 px de tolerancia (los muros son muy delgados).</summary>
    Private Function MuroEn(wx As Double, wy As Double) As Object
        Dim mejor As SeleccionProtagonicos.Fila = Nothing
        Dim dMejor = 6.0 / _zoom
        For Each par In _rects
            Dim r = par.Value
            Dim dx = Math.Max(0, Math.Max(r.Left - wx, wx - r.Right)), dy = Math.Max(0, Math.Max(r.Top - wy, wy - r.Bottom))
            Dim dist = Math.Sqrt(dx * dx + dy * dy)
            If dist <= dMejor Then
                dMejor = dist
                mejor = par.Key
            End If
        Next
        Return mejor
    End Function

    Private Sub DibujarMuros(g As Graphics, t As PlantaTransform)
        _zoom = t.Zoom
        Dim encima = If(_resaltado, TryCast(_canvas.HoverElement, SeleccionProtagonicos.Fila))
        Dim cajas As New List(Of RectangleF)
        ' Protagónicos encima de los demás.
        For Each par In _rects.OrderBy(Function(p) If(p.Key.Protagonico, 1, 0))
            Dim r = t.W2SRect(par.Value.Left + par.Value.Width / 2, par.Value.Top + par.Value.Height / 2, par.Value.Width, par.Value.Height)
            If r.Width < 4 Then r = New RectangleF(r.X + r.Width / 2 - 2, r.Y, 4, r.Height)
            If r.Height < 4 Then r = New RectangleF(r.X, r.Y + r.Height / 2 - 2, r.Width, 4)
            cajas.Add(r)
            Using br As New SolidBrush(If(par.Key.Protagonico, ColorDir(par.Key.Muro.Direccion), ColDemas))
                g.FillRectangle(br, r)
            End Using
            If par.Key.Ajuste <> 0 Then
                Using pen As New Pen(If(par.Key.Ajuste > 0, ColIncluido, ColRetirado), 2.0F)
                    If par.Key.Ajuste < 0 Then pen.DashStyle = DashStyle.Dash
                    g.DrawRectangle(pen, r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6)
                End Using
            End If
            If par.Key Is encima Then
                Using pen As New Pen(Color.Black, 2.0F)
                    g.DrawRectangle(pen, r.X - 5, r.Y - 5, r.Width + 10, r.Height + 10)
                End Using
            End If
        Next

        ' Rótulos: primero los protagónicos; los demás solo con zoom o si caben.
        Using fb As New Font("Segoe UI", 8, FontStyle.Bold), fn As New Font("Segoe UI", 7.5F), brN As New SolidBrush(Color.FromArgb(120, 120, 120))
            For Each par In _rects.OrderByDescending(Function(p) If(p.Key Is encima, 2, If(p.Key.Protagonico OrElse p.Key.Ajuste <> 0, 1, 0))).ThenBy(Function(p) p.Key.Orden)
                Dim fuente = If(par.Key.Protagonico, fb, fn)
                Dim texto = par.Key.Nombre
                Dim sz = g.MeasureString(texto, fuente)
                Dim c = t.W2S(par.Value.Left + par.Value.Width / 2, par.Value.Top + par.Value.Height / 2)
                Dim ancho = Math.Max(4.0F, CSng(par.Value.Width * t.Zoom)), alto = Math.Max(4.0F, CSng(par.Value.Height * t.Zoom))
                Dim opciones = {New RectangleF(c.X - sz.Width / 2, c.Y - alto / 2 - sz.Height - 1, sz.Width, sz.Height),
                                New RectangleF(c.X - sz.Width / 2, c.Y + alto / 2 + 1, sz.Width, sz.Height),
                                New RectangleF(c.X + ancho / 2 + 2, c.Y - sz.Height / 2, sz.Width, sz.Height),
                                New RectangleF(c.X - ancho / 2 - 2 - sz.Width, c.Y - sz.Height / 2, sz.Width, sz.Height)}
                Dim libre = opciones.Where(Function(o) Not cajas.Any(Function(k) k.IntersectsWith(o))).ToList()
                If libre.Count = 0 Then
                    If par.Key IsNot encima AndAlso par.Key.Ajuste = 0 Then Continue For
                    libre.Add(opciones(0))
                End If
                cajas.Add(libre(0))
                Using br As New SolidBrush(If(par.Key.Protagonico, ColorDir(par.Key.Muro.Direccion), brN.Color))
                    g.DrawString(texto, fuente, br, libre(0).Location)
                End Using
            Next
        End Using
    End Sub

    Private Function Ficha(el As Object) As IList(Of String)
        Dim f = TryCast(el, SeleccionProtagonicos.Fila)
        If f Is Nothing Then Return New List(Of String)()
        Dim m = f.Muro
        Return New List(Of String) From {
            $"{f.Nombre}   (dirección {m.Direccion})",
            $"%Vb = {f.Porc * 100:0.0} %   ·   puesto {f.Orden + 1} de {_sel.Filas(m.Direccion).Count}",
            $"Acumulado hasta este muro = {f.Acumulado * 100:0.0} %",
            $"Lw = {m.Lw:0.00} m   tw = {m.tw:0.00} m   ALR = {m.ALR_D * 100:0.0} %",
            Estado(f),
            If(f.Protagonico, "Clic: sacarlo del grupo", "Clic: incluirlo en el grupo")}
    End Function

    Private Shared Function Estado(f As SeleccionProtagonicos.Fila) As String
        Select Case f.Ajuste
            Case 1 : Return "Protagónico (incluido a mano)"
            Case -1 : Return "No protagónico (retirado a mano)"
            Case Else : Return If(f.Protagonico, "Protagónico (por la regla)", "No protagónico (por la regla)")
        End Select
    End Function

    Private Function Leyenda() As IList(Of PlantaLeyendaItem)
        Dim filas = TodasLasFilas().ToList()
        Return New List(Of PlantaLeyendaItem) From {
            New PlantaLeyendaItem(ColorDir(eDireccion.X), "Protagónicos X", _sel.Resumen(eDireccion.X).Item1),
            New PlantaLeyendaItem(ColorDir(eDireccion.Y), "Protagónicos Y", _sel.Resumen(eDireccion.Y).Item1),
            New PlantaLeyendaItem(ColDemas, "Demás muros", filas.Where(Function(f) Not f.Protagonico).Count()),
            New PlantaLeyendaItem(ColIncluido, "Incluidos a mano", filas.Where(Function(f) f.Ajuste > 0).Count()),
            New PlantaLeyendaItem(ColRetirado, "Retirados a mano", filas.Where(Function(f) f.Ajuste < 0).Count())}
    End Function

    ' =====================================================================
    '  Gráfica %Vb (barras) + acumulado (línea) de una dirección
    ' =====================================================================
    Private Class GraficaVb
        Inherits Control

        Public Event FilaClic(f As SeleccionProtagonicos.Fila)
        Public Event FilaHover(f As SeleccionProtagonicos.Fila)

        Private ReadOnly _dirr As eDireccion
        Private _sel As SeleccionProtagonicos
        Private _filas As New List(Of SeleccionProtagonicos.Fila)
        Private _hover As Integer = -1

        Private Const IZQ As Integer = 14, DER As Integer = 50, SUP As Integer = 70, INF As Integer = 52

        Public Sub New(dirr As eDireccion)
            _dirr = dirr
            Me.BackColor = Color.White
            Me.Cursor = Cursors.Hand
            Me.SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        End Sub

        Public Sub Mostrar(sel As SeleccionProtagonicos)
            _sel = sel
            _filas = sel.Filas(_dirr)
            Invalidate()
        End Sub

        Private Function Zona() As RectangleF
            Return New RectangleF(IZQ, SUP, Math.Max(10, Me.Width - IZQ - DER), Math.Max(10, Me.Height - SUP - INF))
        End Function

        Private Function IndiceEn(p As Point) As Integer
            Dim z = Zona()
            If _filas.Count = 0 OrElse p.X < z.Left OrElse p.X >= z.Right OrElse p.Y < z.Top Then Return -1
            Return Math.Min(_filas.Count - 1, CInt(Math.Floor((p.X - z.Left) / (z.Width / _filas.Count))))
        End Function

        Protected Overrides Sub OnMouseMove(ev As MouseEventArgs)
            MyBase.OnMouseMove(ev)
            Dim i = IndiceEn(ev.Location)
            If i = _hover Then Return
            _hover = i
            Invalidate()
            RaiseEvent FilaHover(If(i < 0, Nothing, _filas(i)))
        End Sub

        Protected Overrides Sub OnMouseLeave(ev As EventArgs)
            MyBase.OnMouseLeave(ev)
            If _hover < 0 Then Return
            _hover = -1
            Invalidate()
            RaiseEvent FilaHover(Nothing)
        End Sub

        Protected Overrides Sub OnMouseClick(ev As MouseEventArgs)
            MyBase.OnMouseClick(ev)
            Dim i = IndiceEn(ev.Location)
            If ev.Button = MouseButtons.Left AndAlso i >= 0 Then RaiseEvent FilaClic(_filas(i))
        End Sub

        Private Function TextoCorte() As String
            Dim l = _filas
            Dim ultimo = l.FindLastIndex(Function(f) f.Auto)
            Select Case _sel.Corte(_dirr)
                Case MurosMacroService.eCorteProtagonicos.Salto
                    Return $"La regla corta por salto: {l(ultimo + 1).Nombre} toma el {l(ultimo + 1).Porc / l(ultimo).Porc * 100:0} % de {l(ultimo).Nombre}"
                Case MurosMacroService.eCorteProtagonicos.Tope
                    Return $"La regla corta en {l(ultimo).Nombre}: se alcanzó el tope"
                Case MurosMacroService.eCorteProtagonicos.Todos
                    Return "La regla no encuentra corte: entran todos los muros"
                Case Else
                    Return "Sin cortante sísmico en esta dirección"
            End Select
        End Function

        Protected Overrides Sub OnPaint(ev As PaintEventArgs)
            MyBase.OnPaint(ev)
            If _sel Is Nothing Then Return
            Dim g = ev.Graphics
            g.SmoothingMode = SmoothingMode.AntiAlias
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit
            Dim col = ColorDir(_dirr)
            Dim res = _sel.Resumen(_dirr), emp = _sel.ResumenEmpresa(_dirr)

            Using ft As New Font("Segoe UI Semibold", 11.5F, FontStyle.Bold), fs As New Font("Segoe UI", 8.5F), fe As New Font("Segoe UI", 7.5F),
                  brT As New SolidBrush(col), brG As New SolidBrush(GrisARCO), brTenue As New SolidBrush(Color.FromArgb(130, 130, 130))
                g.DrawString($"Dirección {_dirr}:  {res.Item1} de {_filas.Count} muros  ·  {res.Item2 * 100:0} % del cortante", ft, brT, 10, 6)
                g.DrawString(TextoCorte(), fs, brG, 12, 29)
                Dim distinto = emp.Item1 <> res.Item1 OrElse Math.Abs(emp.Item2 - res.Item2) > 0.0005
                If distinto Then g.DrawString($"Con los valores de la empresa, sin ajustes: {emp.Item1} muros · {emp.Item2 * 100:0} %", fs, brTenue, 12, 45)
                If _filas.Count = 0 OrElse Not _filas(0).Porc > 0 Then Return

                Dim z = Zona()
                Dim paso = z.Width / _filas.Count
                Dim aY = Function(frac As Double) CSng(z.Bottom - Math.Min(1.0, frac) * z.Height)
                ' Las barras usan su propia escala (la mayor llega al 60 % del alto); el eje es el del acumulado.
                Dim escBarra = 0.6 / _filas(0).Porc

                Using penR As New Pen(Color.FromArgb(232, 232, 232)), penE As New Pen(Color.FromArgb(160, 160, 160))
                    For k = 0 To 5
                        Dim yy = aY(k / 5.0)
                        g.DrawLine(If(k = 0, penE, penR), z.Left, yy, z.Right, yy)
                        g.DrawString($"{k * 20} %", fe, brTenue, z.Right + 4, yy - 7)
                    Next
                End Using

                For i = 0 To _filas.Count - 1
                    Dim f = _filas(i)
                    Dim x = z.Left + i * paso
                    If i = _hover Then
                        Using br As New SolidBrush(Color.FromArgb(28, 0, 0, 0))
                            g.FillRectangle(br, x, z.Top, paso, z.Height)
                        End Using
                    End If
                    Dim margen = If(paso > 6, paso * 0.12F, 0.5F)
                    Dim yb = aY(f.Porc * escBarra)
                    Dim r As New RectangleF(x + margen, yb, Math.Max(1, paso - 2 * margen), Math.Max(1, z.Bottom - yb))
                    Using br As New SolidBrush(If(f.Protagonico, col, ColDemas))
                        g.FillRectangle(br, r)
                    End Using
                    If f.Ajuste <> 0 Then
                        Using pen As New Pen(If(f.Ajuste > 0, ColIncluido, ColRetirado), 2)
                            If f.Ajuste < 0 Then pen.DashStyle = DashStyle.Dash
                            g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height)
                        End Using
                    End If
                    If paso >= 12 Then
                        Dim st = g.Save()
                        g.TranslateTransform(x + paso / 2 - 6, z.Bottom + INF - 4)
                        g.RotateTransform(-90)
                        Using sf As New StringFormat With {.Alignment = StringAlignment.Far, .Trimming = StringTrimming.EllipsisCharacter, .FormatFlags = StringFormatFlags.NoWrap}
                            g.DrawString(f.Nombre, fe, If(f.Protagonico, brT, brTenue), New RectangleF(0, 0, INF - 6, 13), sf)
                        End Using
                        g.Restore(st)
                    End If
                Next

                ' Umbrales sobre el eje del acumulado
                For Each u In {Tuple.Create(_sel.Criterio.Minimo, "mín.", ColAviso), Tuple.Create(_sel.Criterio.Maximo, "tope", ColRetirado)}
                    Using pen As New Pen(u.Item3, 1.5F) With {.DashStyle = DashStyle.Dash}, br As New SolidBrush(u.Item3), fu As New Font("Segoe UI", 7.5F, FontStyle.Bold)
                        Dim yy = aY(u.Item1)
                        g.DrawLine(pen, z.Left, yy, z.Right, yy)
                        ' A la derecha y con fondo: a la izquierda lo tapan las barras más altas.
                        Dim rot = $"{u.Item2} {u.Item1 * 100:0.#} %"
                        Dim szR = g.MeasureString(rot, fu)
                        Using fondo As New SolidBrush(Color.FromArgb(225, 255, 255, 255))
                            g.FillRectangle(fondo, z.Right - szR.Width - 2, yy - szR.Height - 1, szR.Width, szR.Height)
                        End Using
                        g.DrawString(rot, fu, br, z.Right - szR.Width - 2, yy - szR.Height - 1)
                    End Using
                Next

                Dim pts As New List(Of PointF) From {New PointF(z.Left, z.Bottom)}
                For i = 0 To _filas.Count - 1
                    pts.Add(New PointF(z.Left + (i + 0.5F) * paso, aY(_filas(i).Acumulado)))
                Next
                Using pen As New Pen(GrisARCO, 2)
                    g.DrawLines(pen, pts.ToArray())
                End Using

                If _hover >= 0 AndAlso _hover < _filas.Count Then
                    Dim f = _filas(_hover)
                    Dim pt = pts(_hover + 1)
                    Using br As New SolidBrush(GrisARCO)
                        g.FillEllipse(br, pt.X - 4, pt.Y - 4, 8, 8)
                    End Using
                    Dim lineas = {f.Nombre, $"%Vb {f.Porc * 100:0.0} %  ·  acumulado {f.Acumulado * 100:0.0} %", Estado(f),
                                  If(f.Protagonico, "Clic: sacarlo del grupo", "Clic: incluirlo en el grupo")}
                    Dim w = lineas.Max(Function(s) g.MeasureString(s, fs).Width) + 14, h = lineas.Length * 16 + 8
                    Dim cx = Math.Max(4, Math.Min(Me.Width - w - 4, pt.X + 14))
                    Dim cy = Math.Max(SUP + 2, Math.Min(Me.Height - h - 4, z.Bottom - h - 10))
                    Using br As New SolidBrush(Color.FromArgb(242, 50, 50, 50))
                        g.FillRectangle(br, cx, cy, w, h)
                    End Using
                    For k = 0 To lineas.Length - 1
                        g.DrawString(lineas(k), fs, Brushes.White, cx + 6, cy + 4 + k * 16)
                    Next
                End If
            End Using
        End Sub
    End Class

End Class
