Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports ARCO.eNumeradores

' ═══════════════════════════════════════════════════════════════════════════════
'  Form_Planta_Muros — vista en planta por piso. Cada muro es un rectángulo
'  tw×Lw escalado y orientado por Direccion_Muro (X u Y según la convención
'  del módulo: X = corre a lo largo del eje global X; Y = corre en Y).
'
'  Dos modos de color:
'    Estado      cumple C/D ≥ 0.90 (verde) / no cumple (rojo) / sin cálculo (gris).
'    Factor C/D  rampa 3 bandas, igual criterio que los reportes.
'
'  C/D compuesto por sección = min(peor flexo-compresión, cortante):
'    Flex   factor DEFINITIVO (cuantías + DI): MurosResumenService.FlexoDefinitivoSeccion
'    Cort   F_Cortante                                                [C/D]
'  Misma convención que MurosResumenService: valores > 0 y < 99 = calculado;
'  fuera de ese rango = sin cálculo (NO = no cumple).
'
'  Limitación conocida: Direccion_Muro es un enum X/Y (no un ángulo real),
'  así que un muro oblicuo se dibuja alineado al eje más cercano. Si en el
'  futuro se parsea el ángulo real del E2K, cambia solo el helper DimOrientadas.
' ═══════════════════════════════════════════════════════════════════════════════
Public Class Form_Planta_Muros
    Inherits Form

    Public Property Proyecto As Proyecto
    Public Property GridLines As List(Of cGridLine)
    Public Property Seleccionado As Muro
        Get
            Return TryCast(_canvas.SelectedElement, Muro)
        End Get
        Set(value As Muro)
            _canvas.SelectedElement = value
        End Set
    End Property

    Public Event MuroSeleccionado(m As Muro)

    Private _canvas As PlantaCanvas
    Private _cmbPiso As ComboBox
    Private _lblPiso As Label
    Private _cmbChequeo As ComboBox
    Private _lblChequeo As Label
    Private _chkSoloNoCumple As CheckBox
    Private _chkEB As CheckBox
    Private _btnLab As Button
    Private _reporte As GeometriaPlantasService.ReporteFaltantes

    ' Panel derecho con el alzado del muro seleccionado — muestra todas las
    ' secciones apiladas en Z, cada una coloreada por el chequeo activo. Da
    ' lectura rápida de cómo varía el comportamiento del muro en altura.
    Private _pnlAlzado As Panel
    Private _lblMuroSel As Label
    Private _canvasAlzado As DoubleBufferedPanel
    Private _tooltipAlzado As ToolTip
    ' Hit-test del alzado: rects del último dibujo, con la sección asociada.
    ' Se recomputa en cada Paint y se consulta en MouseMove.
    Private _rectsAlzado As New List(Of (Rect As RectangleF, Sec As SeccionMuro))
    Private _seccionHoverAlzado As SeccionMuro

    ' Panel con double-buffering habilitado (la propiedad es Protected).
    ' Evita el flicker del alzado al redibujarlo al seleccionar muro.
    Private Class DoubleBufferedPanel
        Inherits Panel
        Public Sub New()
            Me.DoubleBuffered = True
            Me.ResizeRedraw = True
        End Sub
    End Class

    Private Enum ModoColor
        Estado = 0
        FactorCD = 1
    End Enum

    ' Chequeo que gobierna el coloreado. "Todos" = peor C/D entre flexo y
    ' cortante (modo histórico); los demás muestran el chequeo aislado.
    Private Enum TipoChequeo
        Todos = 0
        Flexo = 1
        Cortante = 2
        EB = 3
    End Enum

    ' ── Paleta ────────────────────────────────────────────────
    Private Shared ReadOnly ColorCumple As Color = Color.FromArgb(180, 27, 175, 122)
    Private Shared ReadOnly ColorNoCumple As Color = Color.FromArgb(190, 227, 73, 72)
    Private Shared ReadOnly ColorAmbar As Color = Color.FromArgb(200, 237, 161, 0)
    Private Shared ReadOnly ColorSinCalcular As Color = Color.FromArgb(90, 150, 150, 150)
    Private Shared ReadOnly GrisARCO As Color = Color.FromArgb(87, 87, 87)
    Private Shared ReadOnly ColorBoton As Color = Color.FromArgb(224, 224, 224)

    ' =====================================================================
    Public Sub New()

        Me.Text = "Planta de Muros"
        Me.Size = New Size(1200, 820)
        Me.MinimumSize = New Size(700, 480)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.BackColor = GrisARCO
        Me.Font = New Font("Segoe UI", 9)

        Try
            Me.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
        Catch
        End Try

        ' ── Panel superior con selector de piso, chequeo y filtro ────
        Dim pnlPiso As New Panel With {
            .Dock = DockStyle.Top,
            .Height = 50,
            .BackColor = GrisARCO,
            .Padding = New Padding(12, 8, 12, 8)
        }

        _lblPiso = New Label With {
            .Location = New Point(14, 13),
            .Size = New Size(50, 22),
            .Text = "Piso:",
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 10, FontStyle.Bold),
            .TextAlign = ContentAlignment.MiddleLeft
        }

        _cmbPiso = New ComboBox With {
            .Location = New Point(60, 10),
            .Size = New Size(180, 28),
            .DropDownStyle = ComboBoxStyle.DropDownList,
            .FlatStyle = FlatStyle.Flat,
            .BackColor = ColorBoton,
            .ForeColor = GrisARCO,
            .Font = New Font("Segoe UI", 10)
        }
        AddHandler _cmbPiso.SelectedIndexChanged, Sub()
                                                      _canvas.Refrescar()
                                                      _canvasAlzado?.Invalidate()
                                                  End Sub

        _lblChequeo = New Label With {
            .Location = New Point(260, 13),
            .Size = New Size(75, 22),
            .Text = "Chequeo:",
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 10, FontStyle.Bold),
            .TextAlign = ContentAlignment.MiddleLeft
        }

        _cmbChequeo = New ComboBox With {
            .Location = New Point(338, 10),
            .Size = New Size(220, 28),
            .DropDownStyle = ComboBoxStyle.DropDownList,
            .FlatStyle = FlatStyle.Flat,
            .BackColor = ColorBoton,
            .ForeColor = GrisARCO,
            .Font = New Font("Segoe UI", 10)
        }
        _cmbChequeo.Items.AddRange(New Object() {
            "Peor C/D (flexo + cortante)",
            "Flexo-compresión",
            "Cortante",
            "Elementos de borde"
        })
        _cmbChequeo.SelectedIndex = 0
        AddHandler _cmbChequeo.SelectedIndexChanged, Sub() _canvas.Refrescar()

        _chkSoloNoCumple = New CheckBox With {
            .Location = New Point(580, 12),
            .Size = New Size(180, 24),
            .Text = "Solo no cumplen",
            .ForeColor = Color.White,
            .BackColor = GrisARCO,
            .Font = New Font("Segoe UI", 10)
        }
        AddHandler _chkSoloNoCumple.CheckedChanged, Sub()
                                                        _canvas.Refrescar()
                                                        _canvasAlzado?.Invalidate()
                                                    End Sub

        pnlPiso.Controls.Add(_lblPiso)
        pnlPiso.Controls.Add(_cmbPiso)
        pnlPiso.Controls.Add(_lblChequeo)
        pnlPiso.Controls.Add(_cmbChequeo)
        pnlPiso.Controls.Add(_chkSoloNoCumple)

        _chkEB = New CheckBox With {
            .Location = New Point(740, 12), .Size = New Size(170, 24), .Checked = True,
            .Text = "Elementos de borde", .ForeColor = Color.White, .BackColor = GrisARCO,
            .Font = New Font("Segoe UI", 10)
        }
        AddHandler _chkEB.CheckedChanged, Sub() _canvas.Refrescar()
        pnlPiso.Controls.Add(_chkEB)

        _btnLab = New Button With {
            .Location = New Point(920, 9), .Size = New Size(170, 30), .Text = "Laboratorio EB…",
            .FlatStyle = FlatStyle.Flat, .BackColor = ColorBoton, .ForeColor = GrisARCO,
            .Font = New Font("Segoe UI", 9.5F, FontStyle.Bold), .Enabled = False, .Cursor = Cursors.Hand
        }
        _btnLab.FlatAppearance.BorderColor = Color.FromArgb(255, 213, 79)
        AddHandler _btnLab.Click, Sub()
                                      If Seleccionado IsNot Nothing Then Form_LaboratorioEB.Abrir(Me, Proyecto, Seleccionado.Label)
                                  End Sub
        Dim tipLab As New ToolTip()
        tipLab.SetToolTip(_btnLab, "Abre el laboratorio de elementos de borde (experimental, solo lectura) con el muro seleccionado")
        pnlPiso.Controls.Add(_btnLab)

        ' Al cambiar el chequeo, repintar también el alzado (que lee Chequeo).
        AddHandler _cmbChequeo.SelectedIndexChanged, Sub() _canvasAlzado?.Invalidate()

        ' ── Panel derecho: alzado del muro seleccionado ──────────────
        _pnlAlzado = New Panel With {
            .Dock = DockStyle.Right,
            .Width = 520,
            .BackColor = GrisARCO,
            .Padding = New Padding(0)
        }
        _lblMuroSel = New Label With {
            .Dock = DockStyle.Top,
            .Height = 44,
            .TextAlign = ContentAlignment.MiddleCenter,
            .Font = New Font("Segoe UI", 11, FontStyle.Bold),
            .ForeColor = Color.White,
            .BackColor = GrisARCO,
            .Text = "Alzado e índices por piso"
        }
        _canvasAlzado = New DoubleBufferedPanel With {
            .Dock = DockStyle.Fill,
            .BackColor = Color.FromArgb(55, 55, 55)
        }
        AddHandler _canvasAlzado.Paint, AddressOf DibujarAlzado
        AddHandler _canvasAlzado.MouseMove, AddressOf AlzadoMouseMove
        ' Clic en un piso del alzado → la planta muestra ese piso.
        AddHandler _canvasAlzado.MouseClick, Sub(s2, ev2)
                                                 For Each item In _rectsAlzado
                                                     If item.Rect.Contains(ev2.Location) AndAlso _cmbPiso.Items.Contains(item.Sec.Piso) Then
                                                         _cmbPiso.SelectedItem = item.Sec.Piso
                                                         _canvasAlzado.Invalidate()
                                                         Exit For
                                                     End If
                                                 Next
                                             End Sub
        _canvasAlzado.Cursor = Cursors.Hand
        AddHandler _canvasAlzado.MouseLeave, Sub(s, ev)
                                                 _seccionHoverAlzado = Nothing
                                                 _tooltipAlzado?.Hide(_canvasAlzado)
                                             End Sub
        _tooltipAlzado = New ToolTip() With {
            .AutoPopDelay = 20000,
            .InitialDelay = 300,
            .ReshowDelay = 100,
            .UseFading = False,
            .UseAnimation = False,
            .IsBalloon = False
        }
        _pnlAlzado.Controls.Add(_canvasAlzado)
        _pnlAlzado.Controls.Add(_lblMuroSel)

        ' ── Canvas ─────────────────────────────────────────────────
        _canvas = New PlantaCanvas With {
            .Dock = DockStyle.Fill,
            .TituloVacio = "Sin muros para dibujar en este piso",
            .TextoAyuda = "Pasa el cursor sobre un muro para ver sus resultados; haz clic para seleccionarlo.",
            .Modos = New List(Of String) From {
                "Color: estado",
                "Color: factor C/D"
            }
        }

        _canvas.OnResolverBounds = AddressOf ResolverBounds
        _canvas.OnDrawElementos = AddressOf DibujarMuros
        _canvas.OnHitTest = AddressOf HitMuro
        _canvas.OnBuildFicha = AddressOf BuildFicha
        _canvas.OnBuildLeyenda = AddressOf BuildLeyenda

        AddHandler _canvas.ElementoSeleccionado, AddressOf OnCanvasSeleccion
        AddHandler _canvas.ModoCambio, Sub(idx) _canvas.Refrescar()
        AddHandler Me.Shown,
            Sub()
                ResolverGeometria()
                PoblarComboPiso()
                If _cmbPiso.Items.Count > 0 Then _cmbPiso.SelectedIndex = 0
                _canvas.GridLines = GridLines
                _canvas.AjustarVista()
            End Sub

        ' Orden de agregado = inverso al orden de procesamiento del docking.
        ' Fill primero (Z-order bajo → procesado al final, se queda con lo que
        ' queda); luego Right (alzado); por último Top (barra superior).
        Me.Controls.Add(_canvas)
        ' Divisor para ensanchar o angostar el alzado con sus barras.
        Me.Controls.Add(New Splitter With {.Dock = DockStyle.Right, .Width = 5, .BackColor = Color.FromArgb(70, 70, 70), .MinExtra = 300, .MinSize = 300})
        Me.Controls.Add(_pnlAlzado)
        Me.Controls.Add(pnlPiso)
    End Sub

    ' =====================================================================
    ' Resolución y data externa
    ' =====================================================================
    Private Sub ResolverGeometria()
        If Proyecto Is Nothing Then
            _canvas.MensajeVacio = "Primero importá los muros y calculá verificaciones."
            Return
        End If

        _reporte = GeometriaPlantasService.ResolverYValidar(Proyecto)

        If Not _reporte.PlantaMurosListaParaDibujar Then
            Dim msg = _reporte.MensajePara("muros")
            _canvas.MensajeVacio = If(String.IsNullOrEmpty(msg),
                                      "No hay muros con coordenadas para dibujar.",
                                      msg)
        End If
    End Sub

    Private Sub PoblarComboPiso()
        _cmbPiso.Items.Clear()
        If Proyecto Is Nothing OrElse Proyecto.Elementos Is Nothing OrElse
           Proyecto.Elementos.Muros Is Nothing OrElse
           Proyecto.Elementos.Muros.Lista_Muros Is Nothing Then
            Return
        End If

        Dim pisos = Proyecto.Elementos.Muros.Lista_Muros.
                    Where(Function(m) m IsNot Nothing AndAlso m.Lista_Secciones IsNot Nothing).
                    SelectMany(Function(m) m.Lista_Secciones.Select(Function(s) s.Piso)).
                    Where(Function(p) Not String.IsNullOrWhiteSpace(p)).
                    Distinct().
                    ToList()

        For Each p In pisos
            _cmbPiso.Items.Add(p)
        Next
    End Sub

    Private ReadOnly Property PisoSeleccionado As String
        Get
            If _cmbPiso Is Nothing OrElse _cmbPiso.SelectedItem Is Nothing Then Return ""
            Return _cmbPiso.SelectedItem.ToString()
        End Get
    End Property

    Private Function MurosDibujables() As List(Of Muro)
        If Proyecto Is Nothing OrElse Proyecto.Elementos Is Nothing OrElse
           Proyecto.Elementos.Muros Is Nothing OrElse
           Proyecto.Elementos.Muros.Lista_Muros Is Nothing Then
            Return New List(Of Muro)
        End If
        ' TieneCoordenadas efectiva: Coor_X/Y seteados y Lw > 0.
        Return Proyecto.Elementos.Muros.Lista_Muros.Where(
            Function(m) m IsNot Nothing AndAlso
                        Not (m.Coor_X = 0 AndAlso m.Coor_Y = 0) AndAlso
                        m.Lw > 0).ToList()
    End Function

    ''' <summary>
    ''' Devuelve el ancho y alto en el sistema global del rectángulo que
    ''' representa al muro, según su dirección. Direccion.X = corre en X,
    ''' entonces el ancho (en X) es Lw y el alto (en Y) es tw. En Y, al revés.
    ''' </summary>
    Private Shared Sub DimOrientadas(sec As SeccionMuro,
                                     ByRef anchoW As Single, ByRef altoW As Single)
        If sec.Direccion_Muro = eDireccion.X Then
            anchoW = sec.Lw_Planos
            altoW = sec.tw_Planos
        Else
            anchoW = sec.tw_Planos
            altoW = sec.Lw_Planos
        End If
    End Sub

    ' =====================================================================
    ' Callbacks al canvas
    ' =====================================================================
    Private ReadOnly Property Modo As ModoColor
        Get
            Return CType(_canvas.ModoActualIndex, ModoColor)
        End Get
    End Property

    Private ReadOnly Property Chequeo As TipoChequeo
        Get
            If _cmbChequeo Is Nothing OrElse _cmbChequeo.SelectedIndex < 0 Then Return TipoChequeo.Todos
            Return CType(_cmbChequeo.SelectedIndex, TipoChequeo)
        End Get
    End Property

    Private Function ResolverBounds() As RectangleF
        Dim pisoSel = PisoSeleccionado
        If String.IsNullOrEmpty(pisoSel) Then Return RectangleF.Empty

        Dim minX = Single.MaxValue, minY = Single.MaxValue
        Dim maxX = Single.MinValue, maxY = Single.MinValue
        Dim encontrado As Boolean = False

        For Each m In MurosDibujables()
            Dim sec = SeccionDelPiso(m, pisoSel)
            If sec Is Nothing OrElse sec.Lw_Planos <= 0 Then Continue For

            Dim anchoW As Single, altoW As Single
            DimOrientadas(sec, anchoW, altoW)
            Dim x1 = m.Coor_X - anchoW / 2
            Dim x2 = m.Coor_X + anchoW / 2
            Dim y1 = m.Coor_Y - altoW / 2
            Dim y2 = m.Coor_Y + altoW / 2

            If x1 < minX Then minX = x1
            If x2 > maxX Then maxX = x2
            If y1 < minY Then minY = y1
            If y2 > maxY Then maxY = y2
            encontrado = True
        Next

        If Not encontrado Then Return RectangleF.Empty

        Return New RectangleF(minX, minY,
                              Math.Max(maxX - minX, 0.1F),
                              Math.Max(maxY - minY, 0.1F))
    End Function

    Private Function HitMuro(wx As Double, wy As Double) As Object
        Dim pisoSel = PisoSeleccionado
        If String.IsNullOrEmpty(pisoSel) Then Return Nothing

        For Each m In MurosDibujables()
            Dim sec = SeccionDelPiso(m, pisoSel)
            If sec Is Nothing Then Continue For

            Dim anchoW As Single, altoW As Single
            DimOrientadas(sec, anchoW, altoW)
            If Math.Abs(wx - m.Coor_X) <= anchoW / 2 AndAlso
               Math.Abs(wy - m.Coor_Y) <= altoW / 2 Then
                Return m
            End If
        Next
        Return Nothing
    End Function

    Private Function BuildFicha(el As Object) As IList(Of String)
        Dim m = TryCast(el, Muro)
        If m Is Nothing Then Return New List(Of String)()

        Dim pisoSel = PisoSeleccionado
        Dim sec = SeccionDelPiso(m, pisoSel)

        Dim lineas As New List(Of String) From {
            $"{m.Label}   (piso {pisoSel})"
        }

        If sec Is Nothing Then
            lineas.Add("Sin sección en este piso")
            Return lineas
        End If

        lineas.Add($"Dirección: {sec.Direccion_Muro}   tw = {sec.tw_Planos:F2} m   Lw = {sec.Lw_Planos:F2} m")
        lineas.Add($"fc = {sec.fc:F0} MPa   Vu = {sec.Vu:F1} kN")

        Dim flexDef = MurosResumenService.FlexoDefinitivoSeccion(sec)
        If Not Double.IsNaN(flexDef) Then
            Dim fT = MurosResumenService.FlexoExtremo(sec, True).FDef
            Dim fB = MurosResumenService.FlexoExtremo(sec, False).FDef
            lineas.Add($"Flexo-compresión  C/D def. = {flexDef:F2}   (Top {If(Double.IsNaN(fT), "—", fT.ToString("F2"))} / Bot {If(Double.IsNaN(fB), "—", fB.ToString("F2"))})")
        Else
            lineas.Add("Flexo-compresión  sin cálculo")
        End If

        If sec.F_Cortante > 0 AndAlso sec.F_Cortante < 99 Then
            lineas.Add($"Cortante  C/D = {sec.F_Cortante:F2}")
        Else
            lineas.Add("Cortante  sin cálculo")
        End If

        ' EB — por extremo: tipo, largo requerido vs. colocado y Ash.
        lineas.Add(LineaEB("I", MurosEBPlantaService.Extremo(sec, True)))
        lineas.Add(LineaEB("D", MurosEBPlantaService.Extremo(sec, False)))
        If Double.IsNaN(m.AxisAngle) Then lineas.Add("(I/D ubicados suponiendo 0°/90°: reimporte para tomar el ángulo de ETABS)")
        If MurosAlturaService.RequiereEB(sec) Then
            Dim fEB = FactorEB(sec)
            lineas.Add(If(fEB < 0, "Elementos de borde  sin dato de Ash ni de largo",
                          $"Elementos de borde  C/D = {fEB:F2} (mín de Ash y largo)   ({If(Math.Round(fEB, 2) >= Funciones_00_Varias.UMBRAL_CD, "cumple", "no cumple")})"))
        End If

        Dim factorActivo = FactorCD(sec, Chequeo)
        If factorActivo > 0 Then
            Dim veredicto = If(factorActivo >= Funciones_00_Varias.UMBRAL_CD, "cumple", "no cumple")
            Dim etiqueta = NombreChequeo(Chequeo)
            lineas.Add($"{etiqueta} (gobierna el color)  {factorActivo:F2}   ({veredicto})")
        End If

        Return lineas
    End Function

    Private Shared Function NombreChequeo(t As TipoChequeo) As String
        Select Case t
            Case TipoChequeo.Flexo : Return "Flexo-compresión"
            Case TipoChequeo.Cortante : Return "Cortante"
            Case TipoChequeo.EB : Return "Elementos de borde"
            Case Else : Return "Peor C/D"
        End Select
    End Function

    Private Function BuildLeyenda() As IList(Of PlantaLeyendaItem)
        Dim items As New List(Of PlantaLeyendaItem)
        Dim pisoSel = PisoSeleccionado
        Dim lista = MurosDibujables()
        Dim tipo = Chequeo
        Dim etiqueta = NombreChequeo(tipo)

        Select Case Modo
            Case ModoColor.Estado
                Dim nOk As Integer = 0, nMal As Integer = 0, nSinCalc As Integer = 0
                For Each m In lista
                    Dim sec = SeccionDelPiso(m, pisoSel)
                    If sec Is Nothing Then Continue For
                    Dim p = FactorCD(sec, tipo)
                    If p < 0 Then
                        nSinCalc += 1
                    ElseIf p >= Funciones_00_Varias.UMBRAL_CD Then
                        nOk += 1
                    Else
                        nMal += 1
                    End If
                Next
                items.Add(New PlantaLeyendaItem(ColorCumple, $"{etiqueta}: cumple", nOk))
                items.Add(New PlantaLeyendaItem(ColorNoCumple, $"{etiqueta}: no cumple", nMal))
                items.Add(New PlantaLeyendaItem(ColorSinCalcular, "Sin calcular", nSinCalc))

            Case Else
                items.Add(New PlantaLeyendaItem(ColorCumple, $"{etiqueta}  C/D ≥ 1.15"))
                items.Add(New PlantaLeyendaItem(ColorAmbar, $"{etiqueta}  C/D {Funciones_00_Varias.UMBRAL_CD:F2} a 1.15"))
                items.Add(New PlantaLeyendaItem(ColorNoCumple, $"{etiqueta}  C/D < {Funciones_00_Varias.UMBRAL_CD:F2}"))
                items.Add(New PlantaLeyendaItem(ColorSinCalcular, "Sin calcular"))
        End Select
        If MostrarEB Then
            items.Add(New PlantaLeyendaItem(Color.FromArgb(25, 25, 25), "EB especial colocado (relleno)"))
            items.Add(New PlantaLeyendaItem(Color.FromArgb(110, 110, 110), "EB no especial colocado (rayado)"))
            items.Add(New PlantaLeyendaItem(ColorEstadoEB(MurosEBPlantaService.eEstadoEB.Cumple), "EB: borde verde = cumple"))
            items.Add(New PlantaLeyendaItem(ColorEstadoEB(MurosEBPlantaService.eEstadoEB.AshInsuficiente), "EB: borde ámbar = Ash insuficiente"))
            items.Add(New PlantaLeyendaItem(ColorEstadoEB(MurosEBPlantaService.eEstadoEB.Corto), "EB: rojo = corto o sin colocar (- - requerido)"))
        End If
        Return items
    End Function

    ' =====================================================================
    ' Elementos de borde en planta (MurosEBPlantaService)
    '   · relleno oscuro = EB especial colocado; rayado = no especial;
    '   · borde del color del estado (verde cumple, ámbar Ash insuficiente, rojo corto o sin EB);
    '   · contorno discontinuo hasta el largo REQUERIDO si es mayor que el colocado;
    '   · letras I / D en los extremos cuando el muro se ve suficientemente grande.
    ' =====================================================================
    Private ReadOnly Property MostrarEB As Boolean
        Get
            Return _chkEB IsNot Nothing AndAlso _chkEB.Checked
        End Get
    End Property

    Private Shared Function ColorEstadoEB(e As MurosEBPlantaService.eEstadoEB) As Color
        Select Case e
            Case MurosEBPlantaService.eEstadoEB.Cumple : Return Color.FromArgb(40, 210, 140)
            Case MurosEBPlantaService.eEstadoEB.AshInsuficiente : Return Color.FromArgb(255, 176, 0)
            Case Else : Return Color.FromArgb(255, 60, 60)
        End Select
    End Function

    Private Sub DibujarEBMuro(g As Graphics, m As Muro, sec As SeccionMuro, rect As RectangleF)
        Dim lw = sec.Lw_Planos
        If lw <= 0 Then Return
        Dim enX = (sec.Direccion_Muro = eDireccion.X)
        Dim largoPx = If(enX, rect.Width, rect.Height)
        If largoPx < 6 Then Return
        Dim iMenor = MurosEBPlantaService.IEnCoordenadaMenor(m)

        ' Rectángulo de un extremo con largo lenPx (en Y la pantalla está invertida: la cota menor es abajo).
        Dim tramo = Function(enMenor As Boolean, lenPx As Single) As RectangleF
                        lenPx = Math.Min(Math.Max(lenPx, 2.0F), largoPx)
                        If enX Then
                            Return If(enMenor, New RectangleF(rect.X, rect.Y, lenPx, rect.Height),
                                               New RectangleF(rect.Right - lenPx, rect.Y, lenPx, rect.Height))
                        End If
                        Return If(enMenor, New RectangleF(rect.X, rect.Bottom - lenPx, rect.Width, lenPx),
                                           New RectangleF(rect.X, rect.Y, rect.Width, lenPx))
                    End Function

        Using fLetra As New Font("Segoe UI", 7.5F, FontStyle.Bold)
            For Each esI In {True, False}
                Dim ex = MurosEBPlantaService.Extremo(sec, esI)
                Dim enMenor = (esI = iMenor)

                ' Letra I / D fuera del extremo (también si no requiere: orienta la lectura).
                If largoPx > 70 Then
                    Dim letra = If(esI, "I", "D")
                    Dim sz = g.MeasureString(letra, fLetra)
                    Dim p As PointF
                    If enX Then
                        p = If(enMenor, New PointF(rect.X - sz.Width - 1, rect.Y + rect.Height / 2 - sz.Height / 2),
                                        New PointF(rect.Right + 1, rect.Y + rect.Height / 2 - sz.Height / 2))
                    Else
                        p = If(enMenor, New PointF(rect.Right + 2, rect.Bottom - sz.Height),
                                        New PointF(rect.Right + 2, rect.Y))
                    End If
                    Using br As New SolidBrush(If(ex.Requiere, ColorEstadoEB(ex.Estado), Color.FromArgb(120, 120, 120)))
                        g.DrawString(letra, fLetra, br, p)
                    End Using
                End If
                If Not ex.Requiere Then Continue For

                Dim col = ColorEstadoEB(ex.Estado)
                Dim pxCol = CSng(Math.Min(ex.LCol, lw) / lw * largoPx)
                Dim pxReq = CSng(Math.Min(ex.LReq, lw) / lw * largoPx)

                If ex.LCol > 0 Then
                    Dim rc = tramo(enMenor, pxCol)
                    If ex.Especial Then
                        Using b As New SolidBrush(Color.FromArgb(225, 25, 25, 25))
                            g.FillRectangle(b, rc)
                        End Using
                    Else
                        Using b As New Drawing2D.HatchBrush(Drawing2D.HatchStyle.WideUpwardDiagonal, Color.FromArgb(235, 25, 25, 25), Color.FromArgb(90, 255, 255, 255))
                            g.FillRectangle(b, rc)
                        End Using
                    End If
                    Using pn As New Pen(col, 2.0F)
                        g.DrawRectangle(pn, rc.X, rc.Y, rc.Width, rc.Height)
                    End Using
                End If
                If ex.LReq > ex.LCol + 0.005 OrElse ex.LCol <= 0 Then
                    ' Requerido (o, sin largo requerido calculado, una marca del ancho del muro).
                    Dim pxMarca = If(ex.LReq > 0, pxReq, CSng(Math.Max(If(enX, rect.Height, rect.Width), 4)))
                    Dim rq = tramo(enMenor, pxMarca)
                    Using pn As New Pen(col, 2.0F) With {.DashStyle = Drawing2D.DashStyle.Dash}
                        g.DrawRectangle(pn, rq.X - 1, rq.Y - 1, rq.Width + 2, rq.Height + 2)
                    End Using
                End If
            Next
        End Using
    End Sub

    Private Shared Function LineaEB(lado As String, ex As MurosEBPlantaService.ExtremoEB) As String
        If Not ex.Requiere Then Return $"EB {lado}: no requiere"
        Dim tipo = If(ex.Especial, "especial", "no especial")
        Dim lreq = If(ex.LReq > 0, $"Lreq {ex.LReq:0.00} m", "Lreq —")
        Dim lcol = If(ex.LCol > 0, $"colocado {ex.LCol:0.00} m", "sin colocar")
        Return $"EB {lado}: {tipo} · {lreq} · {lcol} · {MurosEBPlantaService.TextoEstado(ex)}"
    End Function

    Private Sub OnCanvasSeleccion(el As Object)
        Dim m = TryCast(el, Muro)
        If m IsNot Nothing Then RaiseEvent MuroSeleccionado(m)
        ActualizarAlzado()
    End Sub

    Private Sub ActualizarAlzado()
        If _lblMuroSel IsNot Nothing Then
            Dim m = Seleccionado
            _lblMuroSel.Text = If(m Is Nothing, "Alzado e índices por piso", $"Alzado e índices: {m.Label}")
        End If
        If _btnLab IsNot Nothing Then _btnLab.Enabled = (Seleccionado IsNot Nothing)
        _canvasAlzado?.Invalidate()
    End Sub

    ' =====================================================================
    ' Dibujo específico de muros
    ' =====================================================================
    Private Sub DibujarMuros(g As Graphics, t As PlantaTransform)
        Dim pisoSel = PisoSeleccionado
        If String.IsNullOrEmpty(pisoSel) Then Return

        Dim sel = TryCast(_canvas.SelectedElement, Muro)
        Dim hov = TryCast(_canvas.HoverElement, Muro)
        Dim tipo = Chequeo
        Dim soloNoCumple = (_chkSoloNoCumple IsNot Nothing AndAlso _chkSoloNoCumple.Checked)

        Using fEtiqueta As New Font("Segoe UI", 7.5F, FontStyle.Bold),
              penBorde As New Pen(Color.FromArgb(70, 70, 70), 1.2F),
              penSelec As New Pen(Color.FromArgb(20, 90, 200), 2.5F),
              penHover As New Pen(Color.FromArgb(255, 140, 0), 2.0F)

            For Each m In MurosDibujables()
                Dim sec = SeccionDelPiso(m, pisoSel)
                If sec Is Nothing OrElse sec.Lw_Planos <= 0 Then Continue For

                ' Filtro "solo no cumplen": salta muros con dato que cumplen.
                ' Los "sin calcular" (factor < 0) también se saltan — no se
                ' sabe si cumplen o no, mostrarlos ensucia la planta.
                If soloNoCumple Then
                    Dim f = FactorCD(sec, tipo)
                    If f < 0 OrElse f >= Funciones_00_Varias.UMBRAL_CD Then Continue For
                End If

                Dim anchoW As Single, altoW As Single
                DimOrientadas(sec, anchoW, altoW)
                Dim rect = t.W2SRect(m.Coor_X, m.Coor_Y, anchoW, altoW)

                ' Umbral de visibilidad: si el rect es muy chico, lo expandimos a
                ' un punto mínimo para no perder el muro en zoom bajo.
                If rect.Width < 1.5F AndAlso rect.Height < 1.5F Then
                    rect = New RectangleF(rect.X - 2, rect.Y - 2, 4, 4)
                End If

                ' Sombra sutil
                Using bSombra As New SolidBrush(Color.FromArgb(50, 0, 0, 0))
                    g.FillRectangle(bSombra, rect.X + 1.5F, rect.Y + 1.5F, rect.Width, rect.Height)
                End Using

                Using b As New SolidBrush(ColorDe(sec, tipo))
                    g.FillRectangle(b, rect)
                End Using
                g.DrawRectangle(penBorde, rect.X, rect.Y, rect.Width, rect.Height)
                If MostrarEB Then DibujarEBMuro(g, m, sec, rect)

                If ReferenceEquals(m, sel) Then
                    g.DrawRectangle(penSelec, rect.X - 2, rect.Y - 2, rect.Width + 4, rect.Height + 4)
                ElseIf ReferenceEquals(m, hov) Then
                    g.DrawRectangle(penHover, rect.X - 1, rect.Y - 1, rect.Width + 2, rect.Height + 2)
                End If

                ' Label dentro del rectángulo si cabe, abajo si no.
                If Not String.IsNullOrEmpty(m.Label) Then
                    Dim sz = g.MeasureString(m.Label, fEtiqueta)
                    If sz.Width < rect.Width - 4 AndAlso sz.Height < rect.Height - 2 Then
                        g.DrawString(m.Label, fEtiqueta, Brushes.White,
                                     rect.X + rect.Width / 2 - sz.Width / 2,
                                     rect.Y + rect.Height / 2 - sz.Height / 2)
                    ElseIf t.Zoom > 10 AndAlso sz.Width < 160 Then
                        g.DrawString(m.Label, fEtiqueta, Brushes.Black,
                                     rect.X + rect.Width / 2 - sz.Width / 2,
                                     rect.Y + rect.Height + 2)
                    End If
                End If
            Next
        End Using
    End Sub

    Private Function ColorDe(sec As SeccionMuro, tipo As TipoChequeo) As Color
        Dim factor = FactorCD(sec, tipo)
        Select Case Modo
            Case ModoColor.Estado
                If factor < 0 Then Return ColorSinCalcular
                Return If(factor >= Funciones_00_Varias.UMBRAL_CD, ColorCumple, ColorNoCumple)
            Case Else
                If factor < 0 Then Return ColorSinCalcular
                If factor < Funciones_00_Varias.UMBRAL_CD Then Return ColorNoCumple
                If factor < 1.15 Then Return ColorAmbar
                Return ColorCumple
        End Select
    End Function

    ''' <summary>
    ''' Factor C/D de una sección según el chequeo activo:
    '''   Todos:  min(flexo, cortante) — compatible con la vista histórica.
    '''   Flexo:  min(Factor_Top, Factor_Bot).
    '''   Cortante: F_Cortante.
    '''   EB: peor Ash_col / Ash_req de los 4 EB que lo requieren; si no
    '''       requiere ninguno, se devuelve 2.0 (verde con holgura).
    ''' Devuelve -1 si el chequeo activo no tiene datos. Convención consistente
    ''' con MurosResumenService (FFlexMin/FCortMin = -1 = sin cálculo).
    ''' </summary>
    Private Shared Function FactorCD(sec As SeccionMuro, tipo As TipoChequeo) As Single
        Select Case tipo
            Case TipoChequeo.Flexo
                Dim f = MurosResumenService.FlexoDefinitivoSeccion(sec)
                If Not Double.IsNaN(f) Then Return CSng(f)
                Return -1

            Case TipoChequeo.Cortante
                If sec.F_Cortante > 0 AndAlso sec.F_Cortante < 99 Then Return sec.F_Cortante
                Return -1

            Case TipoChequeo.EB
                Return FactorEB(sec)

            Case Else
                Dim valores As New List(Of Single)
                Dim fx = MurosResumenService.FlexoDefinitivoSeccion(sec)
                If Not Double.IsNaN(fx) Then valores.Add(CSng(fx))
                If sec.F_Cortante > 0 AndAlso sec.F_Cortante < 99 Then valores.Add(sec.F_Cortante)
                If valores.Count = 0 Then Return -1
                Return valores.Min()
        End Select
    End Function

    ''' <summary>C/D de EB (Ash y largo, peor extremo). 2.0 si no requiere; −1 si requiere y no hay dato.</summary>
    Private Shared Function FactorEB(sec As SeccionMuro) As Single
        If Not MurosAlturaService.RequiereEB(sec) Then Return 2.0F
        Dim v = MurosEBPlantaService.IndiceSeccion(sec)
        Return If(Double.IsNaN(v), -1.0F, CSng(v))
    End Function

    Private Shared Function SeccionDelPiso(m As Muro, piso As String) As SeccionMuro
        If m Is Nothing OrElse m.Lista_Secciones Is Nothing Then Return Nothing
        Return m.Lista_Secciones.FirstOrDefault(Function(s) s IsNot Nothing AndAlso s.Piso = piso)
    End Function

    ' =====================================================================
    ' Alzado del muro seleccionado: una fila por piso (alto proporcional a la
    ' altura del piso) con la silueta del muro coloreada por el chequeo activo
    ' y, a la derecha, BARRAS HORIZONTALES de los tres índices (flexo definitivo,
    ' cortante, EB) para ver de un vistazo los saltos y los bajos entre pisos:
    '   · color por C/D (< 0.90 rojo, 0.90–1.15 ámbar, ≥ 1.15 verde), línea en 0.90;
    '   · ▲/▼ si el índice cambia ≥ SALTO_RELATIVO respecto al piso de abajo;
    '   · contorno blanco en el mínimo de cada columna (el piso que gobierna).
    ' El piso que muestra la planta se resalta en azul; con "solo no cumplen",
    ' las filas que cumplen se atenúan.
    ' =====================================================================
    Private Const SALTO_RELATIVO As Double = MurosAlturaService.SALTO_RELATIVO
    Private Const ESCALA_MAX_CD As Single = CSng(MurosAlturaService.ESCALA_MAX_CD)

    Private Structure IndicePiso
        Public Valor As Single          ' C/D; < 0 = sin dato
        Public NoRequiere As Boolean    ' solo EB: el piso no requiere elemento de borde
        Public ReadOnly Property Valido As Boolean
            Get
                Return Valor >= 0 AndAlso Not NoRequiere
            End Get
        End Property
    End Structure

    Private Shared Function IndicesDe(sec As SeccionMuro) As IndicePiso()
        Dim eb As New IndicePiso
        Dim requiere = sec.Req_EB_I_Top_NoEsp OrElse sec.Req_EB_I_Top_Esp OrElse sec.Req_EB_I_Bot_NoEsp OrElse sec.Req_EB_I_Bot_Esp OrElse
                       sec.Req_EB_D_Top_NoEsp OrElse sec.Req_EB_D_Top_Esp OrElse sec.Req_EB_D_Bot_NoEsp OrElse sec.Req_EB_D_Bot_Esp
        If requiere Then eb.Valor = FactorEB(sec) Else eb.NoRequiere = True : eb.Valor = -1
        Return {New IndicePiso With {.Valor = FactorCD(sec, TipoChequeo.Flexo)},
                New IndicePiso With {.Valor = FactorCD(sec, TipoChequeo.Cortante)},
                eb}
    End Function

    Private Shared Function ColorIndice(v As Single) As Color
        If v < Funciones_00_Varias.UMBRAL_CD Then Return ColorNoCumple
        If v < 1.15F Then Return ColorAmbar
        Return ColorCumple
    End Function

    ''' <summary>Salto respecto al piso de abajo: +1 sube, −1 baja, 0 sin salto o sin dato.</summary>
    Private Shared Function Salto(actual As IndicePiso, abajo As IndicePiso) As Integer
        If Not actual.Valido OrElse Not abajo.Valido Then Return 0
        Return MurosAlturaService.Salto(actual.Valor, abajo.Valor)
    End Function

    Private Sub DibujarAlzado(sender As Object, e As PaintEventArgs)
        Dim g = e.Graphics
        g.SmoothingMode = SmoothingMode.AntiAlias
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit

        _rectsAlzado.Clear()

        Dim muro = Seleccionado
        If muro Is Nothing OrElse muro.Lista_Secciones Is Nothing OrElse muro.Lista_Secciones.Count = 0 Then
            Using f As New Font("Segoe UI", 10, FontStyle.Italic),
                  br As New SolidBrush(Color.FromArgb(180, 180, 180))
                Dim msg = "Seleccione un muro en la planta" & vbCrLf & "para ver su alzado y sus índices por piso."
                Dim sz = g.MeasureString(msg, f)
                g.DrawString(msg, f, br,
                             (_canvasAlzado.Width - sz.Width) / 2,
                             (_canvasAlzado.Height - sz.Height) / 2)
            End Using
            Return
        End If

        Dim secs = muro.Lista_Secciones.Where(Function(s) s IsNot Nothing).
                        OrderBy(Function(s) s.Coor_Z_Bot).ToList()
        If secs.Count = 0 Then Return

        ' Cotas de cada piso: Coor_Z si viene, si no la altura acumulada.
        Dim usoCoor As Boolean = secs.Any(Function(s) s.Coor_Z_Top > s.Coor_Z_Bot)
        Dim z1s(secs.Count - 1) As Single, z2s(secs.Count - 1) As Single
        Dim zAcum As Single = 0
        For i = 0 To secs.Count - 1
            If usoCoor Then
                z1s(i) = secs(i).Coor_Z_Bot : z2s(i) = secs(i).Coor_Z_Top
            Else
                z1s(i) = zAcum : z2s(i) = zAcum + secs(i).Altura : zAcum = z2s(i)
            End If
        Next
        Dim zMin = z1s.Min(), zMax = z2s.Max()
        Dim hwTotal As Single = Math.Max(zMax - zMin, 0.1F)

        Dim lwMax As Single = secs.Max(Function(s) s.Lw_Planos)
        If lwMax <= 0 Then lwMax = muro.Lw
        If lwMax <= 0 Then lwMax = 1

        Dim indices = secs.Select(Function(s) IndicesDe(s)).ToList()

        ' ── Geometría de columnas ──
        Const margenSup As Integer = 40, margenInf As Integer = 48
        Const anchoPiso As Integer = 52, anchoSil As Integer = 44, sep As Integer = 10
        Dim xSil As Single = anchoPiso
        Dim xBarras As Single = xSil + anchoSil + sep
        Dim anchoBarras As Single = Math.Max(_canvasAlzado.Width - xBarras - 8, 120)
        Dim anchoCol As Single = anchoBarras / 3
        Dim areaH As Single = Math.Max(_canvasAlzado.Height - margenSup - margenInf, 60)
        Dim escalaY As Single = areaH / hwTotal

        Dim pisoDePlanta = PisoSeleccionado
        Dim soloNo = (_chkSoloNoCumple IsNot Nothing AndAlso _chkSoloNoCumple.Checked)
        Dim tipo = Chequeo
        Dim colActiva = If(tipo = TipoChequeo.Flexo, 0, If(tipo = TipoChequeo.Cortante, 1, If(tipo = TipoChequeo.EB, 2, -1)))
        Dim titulos = {"Flexo", "Cortante", "EB (Ash)"}

        ' Mínimo de cada columna (el piso que gobierna).
        Dim iMin(2) As Integer
        For c = 0 To 2
            iMin(c) = -1
            For i = 0 To secs.Count - 1
                If indices(i)(c).Valido AndAlso (iMin(c) < 0 OrElse indices(i)(c).Valor < indices(iMin(c))(c).Valor) Then iMin(c) = i
            Next
        Next

        Using penBorde As New Pen(Color.FromArgb(40, 40, 40), 1.0F),
              penDestacado As New Pen(Color.FromArgb(20, 120, 220), 2.0F),
              penUmbral As New Pen(Color.FromArgb(230, 230, 230), 1.0F) With {.DashStyle = DashStyle.Dash},
              penUno As New Pen(Color.FromArgb(90, 255, 255, 255), 1.0F),
              penMin As New Pen(Color.White, 1.6F),
              penGuia As New Pen(Color.FromArgb(70, 70, 70), 1.0F),
              fontPiso As New Font("Segoe UI", 8.0F, FontStyle.Bold),
              fontTit As New Font("Segoe UI", 8.5F, FontStyle.Bold),
              fontTitAct As New Font("Segoe UI", 8.5F, FontStyle.Bold Or FontStyle.Underline),
              fontCD As New Font("Segoe UI", 7.5F),
              fontEje As New Font("Segoe UI", 7.0F),
              brTxt As New SolidBrush(Color.White),
              brTxtGris As New SolidBrush(Color.FromArgb(150, 150, 150)),
              brFondoCol As New SolidBrush(Color.FromArgb(62, 62, 62)),
              brSube As New SolidBrush(Color.FromArgb(120, 200, 255)),
              brBaja As New SolidBrush(Color.FromArgb(255, 150, 60))

            ' ── Encabezados y escala de cada columna ──
            For c = 0 To 2
                Dim x0 = xBarras + c * anchoCol
                g.FillRectangle(brFondoCol, x0 + 2, margenSup - 2, anchoCol - 6, areaH + 4)
                Dim f = If(c = colActiva, fontTitAct, fontTit)
                Dim szT = g.MeasureString(titulos(c), f)
                g.DrawString(titulos(c), f, If(c = colActiva OrElse colActiva < 0, brTxt, brTxtGris), x0 + (anchoCol - szT.Width) / 2, 6)
                ' Línea de umbral (0.90) y referencia 1.0, de arriba abajo.
                Dim xU As Single = CSng(x0 + 4 + (anchoCol - 30) * Funciones_00_Varias.UMBRAL_CD / ESCALA_MAX_CD)
                Dim x1 As Single = x0 + 4 + (anchoCol - 30) * 1.0F / ESCALA_MAX_CD
                g.DrawLine(penUno, x1, CSng(margenSup - 2), x1, margenSup + areaH + 2)
                g.DrawLine(penUmbral, xU, CSng(margenSup - 2), xU, margenSup + areaH + 2)
                Dim sU = Funciones_00_Varias.UMBRAL_CD.ToString("0.00")
                Dim szU = g.MeasureString(sU, fontEje)
                g.DrawString(sU, fontEje, brTxtGris, xU - szU.Width / 2, margenSup - 16)
            Next

            For i = 0 To secs.Count - 1
                Dim sec = secs(i)
                Dim yTop As Single = margenSup + (areaH - (z2s(i) - zMin) * escalaY)
                Dim altoPx As Single = Math.Max((z2s(i) - z1s(i)) * escalaY, 4)
                Dim yC = yTop + altoPx / 2
                Dim filaRect As New RectangleF(0, yTop, _canvasAlzado.Width, altoPx)
                _rectsAlzado.Add((filaRect, sec))

                Dim factorAct = FactorCD(sec, tipo)
                Dim atenuar = soloNo AndAlso (factorAct < 0 OrElse factorAct >= Funciones_00_Varias.UMBRAL_CD)
                Dim alfa = If(atenuar, 60, 255)

                ' Guía horizontal entre pisos.
                g.DrawLine(penGuia, xSil, yTop, CSng(_canvasAlzado.Width - 4), yTop)

                ' Nombre del piso.
                If Not String.IsNullOrEmpty(sec.Piso) Then
                    Dim sz = g.MeasureString(sec.Piso, fontPiso)
                    g.DrawString(sec.Piso, fontPiso, If(atenuar, brTxtGris, brTxt), anchoPiso - sz.Width - 4, yC - sz.Height / 2)
                End If

                ' Silueta (ancho proporcional a Lw) con el color del chequeo activo.
                Dim lwPx As Single = Math.Max(sec.Lw_Planos / lwMax * (anchoSil - 6), 8)
                Dim silRect As New RectangleF(xSil + (anchoSil - lwPx) / 2, yTop, lwPx, altoPx)
                Using b As New SolidBrush(Color.FromArgb(alfa, ColorDe(sec, tipo)))
                    g.FillRectangle(b, silRect)
                End Using
                g.DrawRectangle(penBorde, silRect.X, silRect.Y, silRect.Width, silRect.Height)
                If Not String.IsNullOrEmpty(pisoDePlanta) AndAlso sec.Piso = pisoDePlanta Then
                    g.DrawRectangle(penDestacado, 2.0F, yTop + 1, CSng(_canvasAlzado.Width - 5), altoPx - 2)
                End If

                ' Barras de los tres índices.
                Dim altoBarra As Single = Math.Max(Math.Min(altoPx - 4, 14), 3)
                For c = 0 To 2
                    Dim ix = indices(i)(c)
                    Dim x0 = xBarras + c * anchoCol + 4
                    Dim largoMax = anchoCol - 30
                    If ix.NoRequiere Then
                        g.DrawString("no req.", fontEje, brTxtGris, x0, yC - 6)
                        Continue For
                    End If
                    If ix.Valor < 0 Then
                        g.DrawString("—", fontCD, brTxtGris, x0, yC - 7)
                        Continue For
                    End If
                    Dim largo = largoMax * Math.Min(ix.Valor, ESCALA_MAX_CD) / ESCALA_MAX_CD
                    Dim rb As New RectangleF(x0, yC - altoBarra / 2, Math.Max(largo, 2), altoBarra)
                    Using b As New SolidBrush(Color.FromArgb(alfa, ColorIndice(ix.Valor)))
                        g.FillRectangle(b, rb)
                    End Using
                    If i = iMin(c) Then g.DrawRectangle(penMin, rb.X - 1, rb.Y - 1, rb.Width + 2, rb.Height + 2)
                    ' Valor (con "›" si se sale de la escala).
                    Dim txt = If(ix.Valor > ESCALA_MAX_CD, "›" & ESCALA_MAX_CD.ToString("0.0"), ix.Valor.ToString("0.00"))
                    Dim xTxt = rb.Right + 3
                    ' Salto respecto al piso de abajo.
                    If i > 0 AndAlso altoPx >= 8 Then
                        Dim sj = Salto(ix, indices(i - 1)(c))
                        If sj <> 0 Then
                            Dim tx = xTxt + 1, h = Math.Min(altoBarra, 9.0F)
                            Dim pts = If(sj > 0,
                                {New PointF(tx, yC + h / 2), New PointF(tx + h, yC + h / 2), New PointF(tx + h / 2, yC - h / 2)},
                                {New PointF(tx, yC - h / 2), New PointF(tx + h, yC - h / 2), New PointF(tx + h / 2, yC + h / 2)})
                            g.FillPolygon(If(sj > 0, brSube, brBaja), pts)
                            xTxt += h + 3
                        End If
                    End If
                    If altoPx >= 9 Then
                        Dim szV = g.MeasureString(txt, fontCD)
                        g.DrawString(txt, fontCD, If(atenuar, brTxtGris, brTxt), xTxt, yC - szV.Height / 2)
                    End If
                Next
            Next

            ' Pie: cómo leerlo.
            Using fontPie As New Font("Segoe UI", 7.5F, FontStyle.Italic)
                Dim pie1 = $"Silueta = {NombreChequeo(tipo)} · barras = C/D por piso (0–{ESCALA_MAX_CD:0.0}) · clic = ver el piso en planta"
                Dim pie2 = $"- - {Funciones_00_Varias.UMBRAL_CD:0.00} umbral   ▲▼ salto ≥ {SALTO_RELATIVO * 100:0} % vs. piso de abajo   □ mínimo"
                Dim y2 = _canvasAlzado.Height - 18
                g.DrawString(pie1, fontPie, brTxtGris, 6, y2 - 16)
                g.DrawString(pie2, fontPie, brTxtGris, 6, y2)
            End Using
        End Using
    End Sub

    ' Hit-test sobre los rects dibujados; si cambia la sección bajo el cursor,
    ' re-muestra el tooltip con el resumen completo (los dos criterios + EB).
    Private Sub AlzadoMouseMove(sender As Object, e As MouseEventArgs)
        Dim secBajo As SeccionMuro = Nothing
        For Each item In _rectsAlzado
            If item.Rect.Contains(e.Location) Then
                secBajo = item.Sec
                Exit For
            End If
        Next

        If secBajo Is _seccionHoverAlzado Then Return
        _seccionHoverAlzado = secBajo

        If secBajo Is Nothing Then
            _tooltipAlzado.Hide(_canvasAlzado)
            Return
        End If

        Dim texto = TextoTooltipSeccion(secBajo)
        _tooltipAlzado.Show(texto, _canvasAlzado, e.X + 18, e.Y + 18, 20000)
    End Sub

    ' Resumen completo por sección — dos criterios paralelos (C/D del DI y
    ' relación de aceros ρ_col/ρ_req) + cortante + estado EB. Así el usuario
    ' ve en un solo lugar las dos lecturas del cumplimiento a flexión.
    Private Shared Function TextoTooltipSeccion(sec As SeccionMuro) As String
        Dim sb As New System.Text.StringBuilder()
        sb.AppendLine($"Piso {sec.Piso}   tw = {sec.tw_Planos:F2}  Lw = {sec.Lw_Planos:F2} m")
        sb.AppendLine($"f'c = {sec.fc:F0} MPa    Vu = {sec.Vu:F1} kN")
        sb.AppendLine()

        ' --- Flexo-compresión: C/D del DI + relación de aceros
        sb.AppendLine("FLEXO-COMPRESIÓN")
        Dim fDITop = sec.Factor_Demanda_Flexo_Top
        Dim fDIBot = sec.Factor_Demanda_Flexo_Bot
        Dim fDI = If(fDITop > 0 AndAlso fDITop < 99, fDITop, Single.MaxValue)
        If fDIBot > 0 AndAlso fDIBot < 99 AndAlso fDIBot < fDI Then fDI = fDIBot
        If fDI = Single.MaxValue Then
            sb.AppendLine("  C/D (DI):            sin cálculo")
        Else
            Dim veredDI = If(fDI >= Funciones_00_Varias.UMBRAL_CD, "cumple", "no cumple")
            sb.AppendLine($"  C/D (DI):            {fDI:F2}   ({veredDI})")
            Dim comboGob = If(fDITop <= fDIBot, sec.Combinacion_Demanda_Flexo_Top, sec.Combinacion_Demanda_Flexo_Bot)
            If Not String.IsNullOrEmpty(comboGob) Then
                sb.AppendLine($"  combo gobernante:  {comboGob}")
            End If
        End If

        Dim rTop = If(sec.Cuantia_Top_Req > 0, sec.Cuantia_Top_Col / sec.Cuantia_Top_Req, Single.NaN)
        Dim rBot = If(sec.Cuantia_Bot_Req > 0, sec.Cuantia_Bot_Col / sec.Cuantia_Bot_Req, Single.NaN)
        Dim rMin = Single.MaxValue
        If Not Single.IsNaN(rTop) Then rMin = Math.Min(rMin, rTop)
        If Not Single.IsNaN(rBot) Then rMin = Math.Min(rMin, rBot)
        If rMin = Single.MaxValue Then
            sb.AppendLine("  Rel. aceros (ρcol/ρreq):  sin cálculo")
        Else
            Dim veredR = If(rMin >= Funciones_00_Varias.UMBRAL_CD, "cumple", "no cumple")
            sb.AppendLine($"  Rel. aceros (ρcol/ρreq):   {rMin:F2}   ({veredR})")
            sb.AppendLine($"     Top {If(Single.IsNaN(rTop), "—", rTop.ToString("F2"))}   Bot {If(Single.IsNaN(rBot), "—", rBot.ToString("F2"))}")
        End If
        Dim fDefSec = MurosResumenService.FlexoDefinitivoSeccion(sec)
        If Double.IsNaN(fDefSec) Then
            sb.AppendLine("  C/D definitivo:      sin dato")
        Else
            Dim veredDef = If(Math.Round(fDefSec, 2) >= Funciones_00_Varias.UMBRAL_CD, "cumple", "no cumple")
            sb.AppendLine($"  C/D definitivo:      {fDefSec:F2}   ({veredDef})  ← decide")
        End If

        sb.AppendLine()
        sb.AppendLine("CORTANTE")
        If sec.F_Cortante > 0 AndAlso sec.F_Cortante < 99 Then
            Dim v = If(sec.F_Cortante >= Funciones_00_Varias.UMBRAL_CD, "cumple", "no cumple")
            sb.AppendLine($"  C/D:   {sec.F_Cortante:F2}   ({v})")
        Else
            sb.AppendLine("  sin cálculo")
        End If

        sb.AppendLine()
        sb.AppendLine("ELEMENTOS DE BORDE")
        Dim reqI = sec.Req_EB_I_Top_NoEsp OrElse sec.Req_EB_I_Top_Esp OrElse
                   sec.Req_EB_I_Bot_NoEsp OrElse sec.Req_EB_I_Bot_Esp
        Dim reqD = sec.Req_EB_D_Top_NoEsp OrElse sec.Req_EB_D_Top_Esp OrElse
                   sec.Req_EB_D_Bot_NoEsp OrElse sec.Req_EB_D_Bot_Esp
        sb.AppendLine($"  Izq:  {If(reqI, "requiere", "no requiere")}")
        sb.AppendLine($"  Der:  {If(reqD, "requiere", "no requiere")}")

        Return sb.ToString().TrimEnd()
    End Function

End Class
