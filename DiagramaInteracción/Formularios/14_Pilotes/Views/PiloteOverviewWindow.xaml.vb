Imports System.Collections.Specialized
Imports System.ComponentModel
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Shapes

''' <summary>
''' Ventana WPF principal del módulo de Pilotes. Hereda de System.Windows.Window
''' y es invocada desde Form_00_PaginaPrincipal (WinForms) como ShowDialog.
'''
''' El code-behind se limita a wiring del canvas interactivo del editor de dados
''' (zoom, pan, colocación/borrado de pilotes, redibujo). Toda la lógica de
''' negocio vive en el ViewModel y en PiloteService.
''' </summary>
Partial Public Class PiloteOverviewWindow
    Inherits Window

    Private ReadOnly _vm As PiloteOverviewVM

    ' Apoyo resaltado por selección en la tabla Top-10 (halo naranja).
    ' Se repinta en la planta por encima de los dados.
    Private _dadoResaltado As Dado

    ' Selección en la planta de cimentación: clic = uno, Ctrl+clic = agregar/
    ' quitar, clic derecho sobre un apoyo = menú (girar, agrupar…).
    Private ReadOnly _selPlanta As New HashSet(Of Dado)
    Private ReadOnly _formasPlanta As New Dictionary(Of Dado, Shape)
    Private _panMovio As Boolean
    Private _dadoBajoClicDerecho As Dado

    ' ── Zoom + pan interactivos sobre la planta ──────────────────
    ' El base scale (auto-fit a los extents de dados) se multiplica por
    ' _zoomPlanta. _panPlantaX/Y son offsets en px aplicados sobre el centro
    ' calculado. Botón "Ajustar vista" resetea a (1, 0, 0).
    Private _zoomPlanta As Double = 1.0
    Private _panPlantaX As Double = 0
    Private _panPlantaY As Double = 0
    Private _enPan As Boolean = False
    Private _panMouseInicioX As Double
    Private _panMouseInicioY As Double
    Private _panOffsetInicioX As Double
    Private _panOffsetInicioY As Double

    ' ── Transformación coordenadas del mundo (metros) → canvas (px) ──
    Private _escala As Double = 100.0              ' px por metro
    Private _offsetX As Double = 0                 ' offset en px, X positivo derecha
    Private _offsetY As Double = 0                 ' offset en px, Y positivo abajo
    Private _centroCanvasX As Double = 0
    Private _centroCanvasY As Double = 0

    ' ── Drag de vértices / pilotes ────────────────────────────────
    Private _arrastrando As Boolean = False
    Private _tipoArrastre As String = ""        ' "vertice" o "pilote"
    Private _indiceArrastre As Integer = -1
    Private Const SNAP_METROS As Double = 0.05  ' snap de drag y clic

    Public Sub New(proyecto As Proyecto)
        InitializeComponent()
        _vm = New PiloteOverviewVM(proyecto)
        DataContext = _vm

        AddHandler _vm.PropertyChanged, AddressOf OnVMPropertyChanged
        AddHandler Loaded, AddressOf OnLoaded
        AddHandler PreviewKeyDown, AddressOf OnAtajosArchivo
        AddHandler PreviewKeyDown, AddressOf OnEscapeSeleccionPlanta
        AddHandler CanvasPlanta.MouseLeftButtonDown, AddressOf CanvasPlanta_MouseLeftButtonDown
    End Sub

    ' ── Menú Archivo ─────────────────────────────────────────────
    ' La ventana no guarda ni abre por su cuenta: la página principal es la
    ' dueña del proyecto (ruta, aviso de cambios sin guardar, formato). Estas
    ' acciones las asigna Form_00_PaginaPrincipal al abrir el módulo.

    ''' <summary>Abrir otro .esm (la página principal cierra y reabre este módulo).</summary>
    Public Property AccionAbrirProyecto As Action
    ''' <summary>Guardar el proyecto en su ruta (o pedirla si es nuevo).</summary>
    Public Property AccionGuardar As Action
    ''' <summary>Guardar el proyecto en otra ruta.</summary>
    Public Property AccionGuardarComo As Action

    Private Sub BtnArchivo_Click(sender As Object, e As RoutedEventArgs)
        Dim cm = BtnArchivo.ContextMenu
        If cm Is Nothing Then Return
        cm.PlacementTarget = BtnArchivo
        cm.Placement = Primitives.PlacementMode.Bottom
        cm.IsOpen = True
    End Sub

    Private Sub MnuAbrirProyecto_Click(sender As Object, e As RoutedEventArgs)
        EjecutarAccionArchivo(AccionAbrirProyecto)
    End Sub

    Private Sub MnuGuardar_Click(sender As Object, e As RoutedEventArgs)
        EjecutarAccionArchivo(AccionGuardar)
    End Sub

    Private Sub MnuGuardarComo_Click(sender As Object, e As RoutedEventArgs)
        EjecutarAccionArchivo(AccionGuardarComo)
    End Sub

    Private Sub OnAtajosArchivo(sender As Object, e As KeyEventArgs)
        If (Keyboard.Modifiers And ModifierKeys.Control) = 0 Then Return
        Dim mayus = (Keyboard.Modifiers And ModifierKeys.Shift) <> 0
        Select Case e.Key
            Case System.Windows.Input.Key.S
                EjecutarAccionArchivo(If(mayus, AccionGuardarComo, AccionGuardar))
                e.Handled = True
            Case System.Windows.Input.Key.O
                EjecutarAccionArchivo(AccionAbrirProyecto)
                e.Handled = True
            Case System.Windows.Input.Key.Z
                ' En un cuadro de texto, Ctrl+Z es el deshacer del texto.
                If TypeOf Keyboard.FocusedElement Is System.Windows.Controls.Primitives.TextBoxBase Then Return
                DeshacerCambio()
                e.Handled = True
        End Select
    End Sub

    ' ── Deshacer (giros, posición, grupos) ──────────────────────

    Private Sub MnuDeshacer_Click(sender As Object, e As RoutedEventArgs)
        DeshacerCambio()
    End Sub

    Private Sub DeshacerCambio()
        If Not _vm.PuedeDeshacer Then
            MostrarAvisoPlanta("Nada que deshacer.")
            Return
        End If
        ConfirmarEdicionesPendientes()
        Dim desc = _vm.Deshacer()
        ' La selección puede apuntar a apoyos que el deshacer volvió a agrupar.
        _selPlanta.RemoveWhere(Function(d) Not _vm.Modelo.Dados.Contains(d))
        DibujarPlanta()
        If desc IsNot Nothing Then MostrarAvisoPlanta("Deshecho: " & desc)
    End Sub

    ''' <summary>Mensaje breve en la barra de ayuda de la planta.</summary>
    Private Sub MostrarAvisoPlanta(texto As String)
        If LblInfoPlanta Is Nothing Then Return
        LblInfoPlanta.Text = texto & Environment.NewLine & TextoAyudaPlanta()
    End Sub

    Private Sub EjecutarAccionArchivo(accion As Action)
        If accion Is Nothing Then
            MessageBox.Show("Abre el módulo desde la página principal de ARCO para poder guardar o abrir proyectos.",
                            "Archivo", MessageBoxButton.OK, MessageBoxImage.Information)
            Return
        End If
        ConfirmarEdicionesPendientes()
        accion()
    End Sub

    ''' <summary>
    ''' Lleva al modelo lo que se está escribiendo: los TextBox del catálogo
    ''' actualizan al perder el foco y la grilla de apoyos al terminar la
    ''' fila. Sin esto, Ctrl+S justo después de escribir guardaba el valor viejo.
    ''' </summary>
    Private Sub ConfirmarEdicionesPendientes()
        Dim tb = TryCast(Keyboard.FocusedElement, TextBox)
        tb?.GetBindingExpression(TextBox.TextProperty)?.UpdateSource()
        If GridApoyos IsNot Nothing Then GridApoyos.CommitEdit(DataGridEditingUnit.Row, True)
    End Sub

    Private Sub OnLoaded(sender As Object, e As RoutedEventArgs)
        ' Escucha también cambios internos del TipoDado seleccionado para repintar
        HookDadoSeleccionado()
        RedibujarCanvas()
        DibujarAlzado()
    End Sub

    Private Sub OnVMPropertyChanged(sender As Object, e As PropertyChangedEventArgs)
        Select Case e.PropertyName
            Case NameOf(PiloteOverviewVM.TipoDadoSeleccionado)
                HookDadoSeleccionado()
                RedibujarCanvas()
                DibujarAlzado()
            Case NameOf(PiloteOverviewVM.VistaActiva)
                If _vm.EsDados Then RedibujarCanvas()
                If _vm.EsResultados Then DibujarPlanta()
            Case NameOf(PiloteOverviewVM.NumApoyos),
                 NameOf(PiloteOverviewVM.Top10Criticos),
                 NameOf(PiloteOverviewVM.NumApoyosCumplen),
                 NameOf(PiloteOverviewVM.ModoColorPlanta),
                 NameOf(PiloteOverviewVM.MostrarMallaMetrica),
                 NameOf(PiloteOverviewVM.MostrarEjesETABS)
                ' Después de importar, recalcular o cambiar el modo/toggles,
                ' repintar la planta.
                DibujarPlanta()
        End Select
    End Sub

    Private _hookedDado As TipoDadoVM = Nothing
    Private Sub HookDadoSeleccionado()
        If _hookedDado IsNot Nothing Then
            RemoveHandler _hookedDado.Pilotes.CollectionChanged, AddressOf OnPilotesCollectionChanged
            RemoveHandler _hookedDado.Vertices.CollectionChanged, AddressOf OnVerticesCollectionChanged
            RemoveHandler _hookedDado.GeometriaCambiada, AddressOf OnGeometriaCambiada
        End If
        _hookedDado = _vm.TipoDadoSeleccionado
        If _hookedDado IsNot Nothing Then
            AddHandler _hookedDado.Pilotes.CollectionChanged, AddressOf OnPilotesCollectionChanged
            AddHandler _hookedDado.Vertices.CollectionChanged, AddressOf OnVerticesCollectionChanged
            AddHandler _hookedDado.GeometriaCambiada, AddressOf OnGeometriaCambiada
        End If
    End Sub

    Private Sub OnGeometriaCambiada(sender As Object, e As EventArgs)
        ' Dispara cuando el usuario edita X/Y de un vértice o pilote en la
        ' tabla, o cuando se agrega/borra desde los botones laterales.
        RedibujarCanvas()
        DibujarAlzado()
        _vm.OnPropertyChangedProxy(NameOf(PiloteOverviewVM.ErroresValidacion))
    End Sub

    ' ─────────────────────────────────────────────────────────────
    ' Alzado (corte X-X o Y-Y) del dado con refuerzo completo
    ' ─────────────────────────────────────────────────────────────

    Private _corteEsXX As Boolean = True

    Private Sub CanvasAlzado_SizeChanged(sender As Object, e As SizeChangedEventArgs)
        DibujarAlzado()
    End Sub

    Private Sub RadCorte_Checked(sender As Object, e As RoutedEventArgs)
        If RadCorteXX Is Nothing OrElse RadCorteYY Is Nothing Then Return
        _corteEsXX = (RadCorteXX.IsChecked = True)
        DibujarAlzado()
    End Sub

    ''' <summary>
    ''' Dibuja el corte (X-X o Y-Y) del dado en escala: rectángulo del dado,
    ''' capas de refuerzo sup/inf como círculos, estribos verticales
    ''' distribuidos a lo largo, barras laterales como círculos intermedios y
    ''' pilotes descolgando hacia abajo. El alzado se recalcula al cambiar
    ''' cualquier dato del refuerzo o la geometría del dado (hook en
    ''' OnGeometriaCambiada del VM).
    ''' </summary>
    Private Sub DibujarAlzado()
        If CanvasAlzado Is Nothing OrElse _vm Is Nothing Then Return
        CanvasAlzado.Children.Clear()
        Dim dadoVM = _vm.TipoDadoSeleccionado
        If dadoVM Is Nothing Then Return
        Dim td = dadoVM.Modelo
        If td.Poligono.Count = 0 Then Return
        Dim w = CanvasAlzado.ActualWidth, h = CanvasAlzado.ActualHeight
        If w < 50 OrElse h < 50 Then Return

        ' Bounding box del polígono.
        Dim xMin = td.Poligono.Min(Function(p) p.X), xMax = td.Poligono.Max(Function(p) p.X)
        Dim yMin = td.Poligono.Min(Function(p) p.Y), yMax = td.Poligono.Max(Function(p) p.Y)
        Dim coordMin = If(_corteEsXX, xMin, yMin)
        Dim coordMax = If(_corteEsXX, xMax, yMax)
        Dim anchoDado = coordMax - coordMin
        If anchoDado <= 0 Then Return
        Dim altoDado = td.Espesor
        Dim profPilote As Double = 1.5

        ' Escala y offsets
        Dim margen As Double = 40
        Dim escalaX = (w - 2 * margen) / anchoDado
        Dim escalaY = (h - 2 * margen) / (altoDado + profPilote)
        Dim esc = Math.Min(escalaX, escalaY)
        If esc <= 0 Then Return
        Dim xOff = margen + ((w - 2 * margen) - anchoDado * esc) * 0.5
        Dim zTopPx As Double = margen
        Dim zBotPx As Double = zTopPx + altoDado * esc

        ' Mundo → canvas
        Dim mX As Func(Of Double, Double) = Function(xm) xOff + (xm - coordMin) * esc
        Dim mZ As Func(Of Double, Double) = Function(zm) zBotPx - zm * esc

        ' ── Rectángulo del dado ────────────────────────────────────
        Dim rectDado As New Rectangle With {
            .Width = anchoDado * esc, .Height = altoDado * esc,
            .Stroke = BuscarBrush("BrushDadoBorde"), .StrokeThickness = 1.5,
            .Fill = BuscarBrush("BrushDadoRelleno")
        }
        Canvas.SetLeft(rectDado, xOff) : Canvas.SetTop(rectDado, zTopPx)
        CanvasAlzado.Children.Add(rectDado)

        ' ── Pilotes descolgando ────────────────────────────────────
        For Each pp In td.Pilotes
            Dim coordPp = If(_corteEsXX, pp.X_Local, pp.Y_Local)
            If coordPp < coordMin - 0.001 OrElse coordPp > coordMax + 0.001 Then Continue For
            Dim tp = _vm.Modelo?.BuscarTipoPilote(pp.NombreTipoPilote)
            Dim diam = If(tp IsNot Nothing, tp.Diametro, 0.6)
            Dim xPx = mX(coordPp)
            Dim anchoPx = diam * esc
            Dim pilote As New Rectangle With {
                .Width = anchoPx, .Height = profPilote * esc,
                .Fill = New SolidColorBrush(Color.FromRgb(&H57, &H57, &H57)),
                .Stroke = New SolidColorBrush(Color.FromRgb(&H3C, &H3C, &H3C)),
                .StrokeThickness = 1
            }
            Canvas.SetLeft(pilote, xPx - anchoPx * 0.5)
            Canvas.SetTop(pilote, zBotPx)
            CanvasAlzado.Children.Add(pilote)
        Next

        ' ── Capa INFERIOR ─────────────────────────────────────────
        ' Base en azul / gris; adicional en ámbar, intercalado entre las de base.
        Dim lado = If(_corteEsXX, "X", "Y")
        Dim brAd As New SolidColorBrush(ColorAdicional)
        For Each g In td.GruposBarras(False, lado)
            DibujarCapaBarras(g.N, g.Barra, mX, mZ, coordMin, coordMax, td.Recub_Lat, td.Recub_Inf, esc,
                              If(g.EsAdicional, brAd, New SolidColorBrush(Color.FromRgb(&H3C, &H60, &H9A))), g.EsAdicional)
        Next

        ' ── Capa SUPERIOR ─────────────────────────────────────────
        For Each g In td.GruposBarras(True, lado)
            DibujarCapaBarras(g.N, g.Barra, mX, mZ, coordMin, coordMax, td.Recub_Lat, td.Espesor - td.Recub_Sup, esc,
                              If(g.EsAdicional, brAd, New SolidColorBrush(Color.FromRgb(&H5A, &H5A, &H5A))), g.EsAdicional)
        Next

        ' ── BARRAS LATERALES (si son dado profundo) ───────────────
        Dim nLat = If(_corteEsXX, td.NumBarras_Lat_X, td.NumBarras_Lat_Y)
        If nLat > 0 Then
            Dim rLat = Math.Max(2.0, DadoChequeosService.DiametroBarraEnMm(td.Diametro_Barras_Lat) / 2.0 * esc / 1000.0)
            Dim zBotBar = td.Recub_Inf + 0.1
            Dim zTopBar = td.Espesor - td.Recub_Sup - 0.1
            Dim paso = If(nLat = 1, 0, (zTopBar - zBotBar) / (nLat + 1))
            Dim xIzq = coordMin + td.Recub_Lat
            Dim xDer = coordMax - td.Recub_Lat
            For i = 1 To nLat
                Dim z = If(nLat = 1, (zBotBar + zTopBar) * 0.5, zBotBar + i * paso)
                DibujarCirculoBarra(mX(xIzq), mZ(z), rLat, New SolidColorBrush(Color.FromRgb(&H8A, &H5A, &H5A)))
                DibujarCirculoBarra(mX(xDer), mZ(z), rLat, New SolidColorBrush(Color.FromRgb(&H8A, &H5A, &H5A)))
            Next
        End If

        ' ── ESTRIBOS verticales (rectángulos verticales interiores) ──
        If td.Separacion_Estribos > 0 Then
            Dim xi = coordMin + td.Recub_Lat
            Dim xf = coordMax - td.Recub_Lat
            Dim zTopEst = td.Espesor - td.Recub_Sup - 0.02
            Dim zBotEst = td.Recub_Inf + 0.02
            Dim n = CInt(Math.Floor((xf - xi) / td.Separacion_Estribos)) + 1
            Dim stroke = New SolidColorBrush(Color.FromRgb(&H7A, &H7A, &H7A))
            For i = 0 To n - 1
                Dim xest = xi + i * td.Separacion_Estribos
                If xest > xf + 0.001 Then Exit For
                ' Dos verticales (rama izquierda y derecha ya se muestran; aquí dibujo UN rect delgado)
                Dim lin As New Line With {
                    .X1 = mX(xest), .X2 = mX(xest),
                    .Y1 = mZ(zBotEst), .Y2 = mZ(zTopEst),
                    .Stroke = stroke, .StrokeThickness = 1
                }
                CanvasAlzado.Children.Add(lin)
            Next
            ' Dos barras horizontales superior e inferior que simulan el cierre del estribo.
            Dim horizSup As New Line With {
                .X1 = mX(xi), .X2 = mX(xf), .Y1 = mZ(zTopEst), .Y2 = mZ(zTopEst),
                .Stroke = stroke, .StrokeThickness = 1
            }
            Dim horizInf As New Line With {
                .X1 = mX(xi), .X2 = mX(xf), .Y1 = mZ(zBotEst), .Y2 = mZ(zBotEst),
                .Stroke = stroke, .StrokeThickness = 1
            }
            CanvasAlzado.Children.Add(horizSup)
            CanvasAlzado.Children.Add(horizInf)
        End If

        ' ── Línea de nivel del acero inferior y superior (referencia) ──
        Dim brushRef = BuscarBrush("BrushCanvasGrid")
        CanvasAlzado.Children.Add(New Line With {
            .X1 = mX(coordMin), .X2 = mX(coordMax),
            .Y1 = mZ(td.Recub_Inf), .Y2 = mZ(td.Recub_Inf),
            .Stroke = brushRef, .StrokeThickness = 0.5,
            .StrokeDashArray = New DoubleCollection({3, 3})
        })
        CanvasAlzado.Children.Add(New Line With {
            .X1 = mX(coordMin), .X2 = mX(coordMax),
            .Y1 = mZ(td.Espesor - td.Recub_Sup), .Y2 = mZ(td.Espesor - td.Recub_Sup),
            .Stroke = brushRef, .StrokeThickness = 0.5,
            .StrokeDashArray = New DoubleCollection({3, 3})
        })

        ' ── Etiqueta del corte ────────────────────────────────────
        Dim lbl As New TextBlock With {
            .Text = $"Corte {If(_corteEsXX, "X-X", "Y-Y")} · h={td.Espesor:0.00} m · ancho={anchoDado:0.00} m" &
                If(td.GruposBarras(False, lado).Concat(td.GruposBarras(True, lado)).Any(Function(g) g.EsAdicional),
                   " · naranja = acero adicional", ""),
            .FontSize = 11,
            .Foreground = BuscarBrush("BrushTextoSecundario")
        }
        Canvas.SetLeft(lbl, xOff) : Canvas.SetTop(lbl, zBotPx + profPilote * esc + 10)
        CanvasAlzado.Children.Add(lbl)
    End Sub

    ''' <summary>Acero adicional del dado, en la sección y en la vista 3D.</summary>
    Friend Shared ReadOnly ColorAdicional As Color = Color.FromRgb(&HD0, &H7A, &H1F)

    Private Sub DibujarCapaBarras(n As Integer, diam As String,
                                  mX As Func(Of Double, Double), mZ As Func(Of Double, Double),
                                  coordMin As Double, coordMax As Double,
                                  recLat As Double, zMundo As Double,
                                  esc As Double, br As Brush,
                                  Optional intercalar As Boolean = False)
        If n <= 0 Then Return
        Dim rPx = Math.Max(3.0, DadoChequeosService.DiametroBarraEnMm(diam) / 2.0 * esc / 1000.0)
        For Each xpos In DadoDetalleWindow.RepartirCoords(n, coordMin + recLat, coordMax - recLat, intercalar)
            DibujarCirculoBarra(mX(xpos), mZ(zMundo), rPx, br)
        Next
    End Sub

    Private Sub DibujarCirculoBarra(cx As Double, cy As Double, r As Double, br As Brush)
        Dim e As New Ellipse With {.Width = r * 2, .Height = r * 2, .Fill = br}
        Canvas.SetLeft(e, cx - r)
        Canvas.SetTop(e, cy - r)
        CanvasAlzado.Children.Add(e)
    End Sub

    Private Sub OnPilotesCollectionChanged(sender As Object, e As NotifyCollectionChangedEventArgs)
        RedibujarCanvas()
    End Sub

    Private Sub OnVerticesCollectionChanged(sender As Object, e As NotifyCollectionChangedEventArgs)
        RedibujarCanvas()
    End Sub

    ' ─────────────────────────────────────────────────────────────
    ' Dibujo del canvas
    ' ─────────────────────────────────────────────────────────────

    Private Sub RedibujarCanvas()
        If CanvasEditor Is Nothing Then Return
        CanvasEditor.Children.Clear()

        Dim dado = _vm.TipoDadoSeleccionado
        If dado Is Nothing Then Return
        If CanvasEditor.ActualWidth <= 0 OrElse CanvasEditor.ActualHeight <= 0 Then Return

        _centroCanvasX = CanvasEditor.ActualWidth * 0.5
        _centroCanvasY = CanvasEditor.ActualHeight * 0.5

        ' Auto-encuadre si es la primera vez
        If _offsetX = 0 AndAlso _offsetY = 0 Then
            AutoEncuadre(dado)
        End If

        DibujarGrilla()
        DibujarPoligono(dado)
        DibujarPilotes(dado)
        DibujarColumnaEditor(dado)
        DibujarCentroide(dado)
        DibujarEjes()
    End Sub

    Private Sub AutoEncuadre(dado As TipoDadoVM)
        If dado.Modelo.Poligono.Count = 0 Then Return
        Dim xs = dado.Modelo.Poligono.Select(Function(p) p.X)
        Dim ys = dado.Modelo.Poligono.Select(Function(p) p.Y)
        Dim minX = xs.Min(), maxX = xs.Max()
        Dim minY = ys.Min(), maxY = ys.Max()
        Dim anchoM = Math.Max(0.5, maxX - minX) * 1.4
        Dim altoM = Math.Max(0.5, maxY - minY) * 1.4
        Dim escX = CanvasEditor.ActualWidth / anchoM
        Dim escY = CanvasEditor.ActualHeight / altoM
        _escala = Math.Min(escX, escY)
    End Sub

    Private Function MundoACanvasX(xm As Double) As Double
        Return _centroCanvasX + xm * _escala + _offsetX
    End Function

    Private Function MundoACanvasY(ym As Double) As Double
        ' Y del mundo crece hacia arriba; el canvas, hacia abajo.
        Return _centroCanvasY - ym * _escala + _offsetY
    End Function

    Private Function CanvasAMundoX(xp As Double) As Double
        Return (xp - _centroCanvasX - _offsetX) / _escala
    End Function

    Private Function CanvasAMundoY(yp As Double) As Double
        Return -(yp - _centroCanvasY - _offsetY) / _escala
    End Function

    Private Function BuscarBrush(key As String) As Brush
        If Application.Current IsNot Nothing AndAlso Application.Current.Resources.Contains(key) Then
            Return CType(Application.Current.Resources(key), Brush)
        End If
        If Resources.Contains(key) Then Return CType(Resources(key), Brush)
        Return Brushes.Gray
    End Function

    Private Sub DibujarGrilla()
        Dim brushMenor = BuscarBrush("BrushCanvasGrid")
        Dim brushMayor = BuscarBrush("BrushCanvasGridMayor")
        Dim w = CanvasEditor.ActualWidth, h = CanvasEditor.ActualHeight
        Dim paso = 0.5      ' 0.5 m
        Dim pasoMayor = 1.0 ' 1 m

        Dim xMin = CanvasAMundoX(0), xMax = CanvasAMundoX(w)
        Dim yMin = CanvasAMundoY(h), yMax = CanvasAMundoY(0)

        Dim xStart = Math.Floor(xMin / paso) * paso
        Dim xEnd = Math.Ceiling(xMax / paso) * paso
        Dim yStart = Math.Floor(yMin / paso) * paso
        Dim yEnd = Math.Ceiling(yMax / paso) * paso

        Dim x = xStart
        Do While x <= xEnd
            Dim px = MundoACanvasX(x)
            Dim esMayor = Math.Abs(x / pasoMayor - Math.Round(x / pasoMayor)) < 1.0E-6
            Dim l As New Line With {
                .X1 = px, .X2 = px, .Y1 = 0, .Y2 = h,
                .Stroke = If(esMayor, brushMayor, brushMenor),
                .StrokeThickness = If(esMayor, 1.0, 0.5)
            }
            CanvasEditor.Children.Add(l)
            x += paso
        Loop

        Dim y = yStart
        Do While y <= yEnd
            Dim py = MundoACanvasY(y)
            Dim esMayor = Math.Abs(y / pasoMayor - Math.Round(y / pasoMayor)) < 1.0E-6
            Dim l As New Line With {
                .X1 = 0, .X2 = w, .Y1 = py, .Y2 = py,
                .Stroke = If(esMayor, brushMayor, brushMenor),
                .StrokeThickness = If(esMayor, 1.0, 0.5)
            }
            CanvasEditor.Children.Add(l)
            y += paso
        Loop
    End Sub

    Private Sub DibujarEjes()
        Dim brush = BuscarBrush("BrushTextoDeshabilitado")
        Dim y0 = MundoACanvasY(0)
        Dim x0 = MundoACanvasX(0)
        Dim w = CanvasEditor.ActualWidth, h = CanvasEditor.ActualHeight
        If y0 >= 0 AndAlso y0 <= h Then
            CanvasEditor.Children.Add(New Line With {
                .X1 = 0, .X2 = w, .Y1 = y0, .Y2 = y0,
                .Stroke = brush, .StrokeThickness = 1.0,
                .StrokeDashArray = New DoubleCollection({3, 3})
            })
        End If
        If x0 >= 0 AndAlso x0 <= w Then
            CanvasEditor.Children.Add(New Line With {
                .X1 = x0, .X2 = x0, .Y1 = 0, .Y2 = h,
                .Stroke = brush, .StrokeThickness = 1.0,
                .StrokeDashArray = New DoubleCollection({3, 3})
            })
        End If
    End Sub

    Private Sub DibujarPoligono(dado As TipoDadoVM)
        If dado.Modelo.Poligono.Count < 3 Then Return

        Dim pts As New PointCollection()
        For Each v In dado.Modelo.Poligono
            pts.Add(New Point(MundoACanvasX(v.X), MundoACanvasY(v.Y)))
        Next
        Dim poly As New Polygon With {
            .Fill = BuscarBrush("BrushDadoRelleno"),
            .Stroke = BuscarBrush("BrushDadoBorde"),
            .StrokeThickness = 2,
            .StrokeLineJoin = PenLineJoin.Round,
            .Points = pts,
            .Opacity = 0.9
        }
        ' Doble clic en el polígono inserta un vértice sobre la arista más
        ' cercana al punto del click. Útil para pasar de un cuadrado a una L.
        AddHandler poly.MouseLeftButtonDown, AddressOf Poligono_MouseLeftButtonDown
        CanvasEditor.Children.Add(poly)

        ' Marcadores de vértices arrastrables (Tag = índice en la lista).
        For i = 0 To dado.Modelo.Poligono.Count - 1
            Dim v = dado.Modelo.Poligono(i)
            Dim cx = MundoACanvasX(v.X), cy = MundoACanvasY(v.Y)
            Dim el As New Ellipse With {
                .Width = 10, .Height = 10,
                .Fill = BuscarBrush("BrushDadoBorde"),
                .Stroke = Brushes.White, .StrokeThickness = 2,
                .Tag = i,
                .Cursor = Cursors.SizeAll,
                .ToolTip = $"Vértice {i + 1} ({v.X:0.00}, {v.Y:0.00}) m — arrastra para mover, clic derecho para eliminar"
            }
            AddHandler el.MouseLeftButtonDown, AddressOf Vertice_MouseLeftButtonDown
            AddHandler el.MouseRightButtonDown, AddressOf Vertice_MouseRightButtonDown
            Canvas.SetLeft(el, cx - 5)
            Canvas.SetTop(el, cy - 5)
            CanvasEditor.Children.Add(el)
        Next
    End Sub

    Private Sub DibujarPilotes(dado As TipoDadoVM)
        For i = 0 To dado.Modelo.Pilotes.Count - 1
            Dim p = dado.Modelo.Pilotes(i)
            Dim tp = _vm.Modelo.BuscarTipoPilote(p.NombreTipoPilote)
            Dim radioM = If(tp IsNot Nothing, tp.Diametro * 0.5, 0.15)

            Dim cx = MundoACanvasX(p.X_Local), cy = MundoACanvasY(p.Y_Local)
            Dim radioPx = radioM * _escala

            Dim el As New Ellipse With {
                .Width = radioPx * 2, .Height = radioPx * 2,
                .Fill = BuscarBrush("BrushPiloteRelleno"),
                .Stroke = BuscarBrush("BrushPiloteBorde"),
                .StrokeThickness = 2,
                .Tag = i,
                .Cursor = Cursors.SizeAll,
                .ToolTip = $"Pilote {i + 1} ({p.X_Local:0.00}, {p.Y_Local:0.00}) m — arrastra para mover, clic derecho para eliminar"
            }
            AddHandler el.MouseLeftButtonDown, AddressOf Pilote_MouseLeftButtonDown
            AddHandler el.MouseRightButtonDown, AddressOf PiloteBorrar_MouseRightButtonDown
            Canvas.SetLeft(el, cx - radioPx)
            Canvas.SetTop(el, cy - radioPx)
            CanvasEditor.Children.Add(el)

            ' Etiqueta numerada
            Dim txt As New TextBlock With {
                .Text = (i + 1).ToString(),
                .Foreground = Brushes.White,
                .FontFamily = New FontFamily("Segoe UI Semibold"),
                .FontSize = Math.Max(10, Math.Min(14, radioPx * 0.9)),
                .IsHitTestVisible = False
            }
            txt.Measure(New Size(Double.PositiveInfinity, Double.PositiveInfinity))
            Canvas.SetLeft(txt, cx - txt.DesiredSize.Width * 0.5)
            Canvas.SetTop(txt, cy - txt.DesiredSize.Height * 0.5)
            CanvasEditor.Children.Add(txt)
        Next
    End Sub

    ''' <summary>
    ''' Huella de la columna (LadoColumna_X × LadoColumna_Y) en el punto de
    ''' inserción (ColumnaX, ColumnaY). En el catálogo se dibuja alineada al
    ''' dado: su giro real depende de cada apoyo (θ col − θ dado).
    ''' </summary>
    Private Sub DibujarColumnaEditor(dado As TipoDadoVM)
        Dim td = dado.Modelo
        If td.LadoColumna_X <= 0 OrElse td.LadoColumna_Y <= 0 Then Return
        Dim x0 = MundoACanvasX(td.ColumnaX - td.LadoColumna_X * 0.5)
        Dim y0 = MundoACanvasY(td.ColumnaY + td.LadoColumna_Y * 0.5)
        Dim rect As New Rectangle With {
            .Width = td.LadoColumna_X * _escala,
            .Height = td.LadoColumna_Y * _escala,
            .Fill = New SolidColorBrush(Color.FromArgb(70, 60, 60, 60)),
            .Stroke = New SolidColorBrush(Color.FromRgb(60, 60, 60)),
            .StrokeThickness = 1.5,
            .StrokeDashArray = New DoubleCollection({4, 2}),
            .IsHitTestVisible = False,
            .ToolTip = "Columna (punto de inserción del apoyo)"
        }
        Canvas.SetLeft(rect, x0)
        Canvas.SetTop(rect, y0)
        CanvasEditor.Children.Add(rect)
    End Sub

    Private Sub DibujarCentroide(dado As TipoDadoVM)
        If dado.Modelo.Pilotes.Count = 0 Then Return
        Dim c = DadoGeometria.CentroideGrupoPilotes(dado.Modelo.Pilotes)
        Dim cx = MundoACanvasX(c.X), cy = MundoACanvasY(c.Y)
        Dim brush = BuscarBrush("BrushCentroideGrupo")

        Dim l1 As New Line With {
            .X1 = cx - 10, .X2 = cx + 10, .Y1 = cy, .Y2 = cy,
            .Stroke = brush, .StrokeThickness = 2.5,
            .StrokeStartLineCap = PenLineCap.Round, .StrokeEndLineCap = PenLineCap.Round
        }
        Dim l2 As New Line With {
            .X1 = cx, .X2 = cx, .Y1 = cy - 10, .Y2 = cy + 10,
            .Stroke = brush, .StrokeThickness = 2.5,
            .StrokeStartLineCap = PenLineCap.Round, .StrokeEndLineCap = PenLineCap.Round
        }
        CanvasEditor.Children.Add(l1)
        CanvasEditor.Children.Add(l2)
    End Sub

    ' ─────────────────────────────────────────────────────────────
    ' Interacciones del canvas
    ' ─────────────────────────────────────────────────────────────

    Private Sub CanvasEditor_SizeChanged(sender As Object, e As SizeChangedEventArgs)
        _offsetX = 0 : _offsetY = 0
        RedibujarCanvas()
    End Sub

    Private Sub CanvasEditor_MouseMove(sender As Object, e As MouseEventArgs)
        If CanvasEditor Is Nothing OrElse LblCoords Is Nothing Then Return
        Dim p = e.GetPosition(CanvasEditor)
        Dim mx = CanvasAMundoX(p.X)
        Dim my = CanvasAMundoY(p.Y)
        LblCoords.Text = $"x: {mx:+0.000;-0.000} m    y: {my:+0.000;-0.000} m"

        If _arrastrando AndAlso _vm.TipoDadoSeleccionado IsNot Nothing AndAlso _indiceArrastre >= 0 Then
            Dim mxS = Math.Round(mx / SNAP_METROS) * SNAP_METROS
            Dim myS = Math.Round(my / SNAP_METROS) * SNAP_METROS
            If _tipoArrastre = "vertice" Then
                Dim poli = _vm.TipoDadoSeleccionado.Modelo.Poligono
                If _indiceArrastre < poli.Count Then
                    poli(_indiceArrastre).X = mxS
                    poli(_indiceArrastre).Y = myS
                    RedibujarCanvas()
                End If
            ElseIf _tipoArrastre = "pilote" Then
                Dim pilotes = _vm.TipoDadoSeleccionado.Modelo.Pilotes
                If _indiceArrastre < pilotes.Count Then
                    pilotes(_indiceArrastre).X_Local = mxS
                    pilotes(_indiceArrastre).Y_Local = myS
                    RedibujarCanvas()
                End If
            End If
        End If
    End Sub

    ''' <summary>
    ''' Click izquierdo sobre un vértice. Si es doble clic, se trata como
    ''' intención de borrar vía doble clic (redundante con clic derecho,
    ''' pero WPF no distingue bien doble clic en Ellipse). El click simple
    ''' inicia el arrastre.
    ''' </summary>
    Private Sub Vertice_MouseLeftButtonDown(sender As Object, e As MouseButtonEventArgs)
        Dim el = TryCast(sender, Ellipse)
        If el Is Nothing OrElse el.Tag Is Nothing Then Return
        Dim idx As Integer
        If Not Integer.TryParse(el.Tag.ToString(), idx) Then Return
        _arrastrando = True
        _tipoArrastre = "vertice"
        _indiceArrastre = idx
        CanvasEditor.CaptureMouse()
        e.Handled = True
    End Sub

    Private Sub Vertice_MouseRightButtonDown(sender As Object, e As MouseButtonEventArgs)
        If _vm.TipoDadoSeleccionado Is Nothing Then Return
        Dim el = TryCast(sender, Ellipse)
        If el Is Nothing OrElse el.Tag Is Nothing Then Return
        Dim idx As Integer
        If Not Integer.TryParse(el.Tag.ToString(), idx) Then Return
        Dim vertices = _vm.TipoDadoSeleccionado.Vertices
        If idx < 0 OrElse idx >= vertices.Count Then Return
        If Not _vm.TipoDadoSeleccionado.BorrarVertice(vertices(idx)) Then
            MessageBox.Show("El polígono necesita al menos 3 vértices.", "No se puede eliminar",
                            MessageBoxButton.OK, MessageBoxImage.Information)
        End If
        RedibujarCanvas()
        e.Handled = True
    End Sub

    Private Sub Pilote_MouseLeftButtonDown(sender As Object, e As MouseButtonEventArgs)
        Dim el = TryCast(sender, Ellipse)
        If el Is Nothing OrElse el.Tag Is Nothing Then Return
        Dim idx As Integer
        If Not Integer.TryParse(el.Tag.ToString(), idx) Then Return
        _arrastrando = True
        _tipoArrastre = "pilote"
        _indiceArrastre = idx
        CanvasEditor.CaptureMouse()
        e.Handled = True
    End Sub

    ''' <summary>
    ''' Click izquierdo sobre el polígono (no sobre un vértice). Un clic
    ''' simple no hace nada; el doble clic inserta un vértice nuevo sobre
    ''' la arista más cercana al punto, lo que permite pasar un cuadrado a
    ''' una L sin regenerar toda la geometría.
    ''' </summary>
    Private Sub Poligono_MouseLeftButtonDown(sender As Object, e As MouseButtonEventArgs)
        If _vm.TipoDadoSeleccionado Is Nothing Then Return
        If e.ClickCount < 2 Then Return

        Dim p = e.GetPosition(CanvasEditor)
        Dim mx = CanvasAMundoX(p.X), my = CanvasAMundoY(p.Y)
        mx = Math.Round(mx / SNAP_METROS) * SNAP_METROS
        my = Math.Round(my / SNAP_METROS) * SNAP_METROS

        Dim poli = _vm.TipoDadoSeleccionado.Modelo.Poligono
        If poli.Count < 3 Then Return

        ' Busca la arista más cercana al punto del click (segmento).
        Dim mejor As Integer = -1
        Dim mejorD As Double = Double.MaxValue
        Dim pxA As Double, pyA As Double
        For i = 0 To poli.Count - 1
            Dim a = poli(i)
            Dim b = poli((i + 1) Mod poli.Count)
            Dim pR = PuntoMasCercanoEnSegmento(mx, my, a.X, a.Y, b.X, b.Y)
            Dim dd = (pR.X - mx) * (pR.X - mx) + (pR.Y - my) * (pR.Y - my)
            If dd < mejorD Then
                mejorD = dd : mejor = i : pxA = pR.X : pyA = pR.Y
            End If
        Next
        If mejor < 0 Then Return
        _vm.TipoDadoSeleccionado.InsertarVertice(mejor, pxA, pyA)
        RedibujarCanvas()
        e.Handled = True
    End Sub

    Private Function PuntoMasCercanoEnSegmento(px As Double, py As Double,
                                               ax As Double, ay As Double,
                                               bx As Double, by As Double) As Point
        Dim dx = bx - ax, dy = by - ay
        Dim L2 = dx * dx + dy * dy
        If L2 < 1.0E-9 Then Return New Point(ax, ay)
        Dim t = ((px - ax) * dx + (py - ay) * dy) / L2
        t = Math.Max(0, Math.Min(1, t))
        Return New Point(ax + t * dx, ay + t * dy)
    End Function

    Private Sub CanvasEditor_MouseLeftButtonUp(sender As Object, e As MouseButtonEventArgs)
        If Not _arrastrando Then Return
        _arrastrando = False
        _tipoArrastre = ""
        _indiceArrastre = -1
        CanvasEditor.ReleaseMouseCapture()
        _vm.OnPropertyChangedProxy(NameOf(PiloteOverviewVM.ErroresValidacion))
    End Sub

    ' ─────────────────────────────────────────────────────────────
    ' Tablas de vértices y pilotes (panel de propiedades)
    ' ─────────────────────────────────────────────────────────────

    Private Sub BtnAgregarVertice_Click(sender As Object, e As RoutedEventArgs)
        If _vm.TipoDadoSeleccionado Is Nothing Then Return
        _vm.TipoDadoSeleccionado.AgregarVerticeAlFinal()
    End Sub

    Private Sub BtnBorrarVertice_Click(sender As Object, e As RoutedEventArgs)
        If _vm.TipoDadoSeleccionado Is Nothing Then Return
        Dim btn = TryCast(sender, Button)
        Dim vm = TryCast(btn?.DataContext, VerticeVM)
        If vm Is Nothing Then Return
        If Not _vm.TipoDadoSeleccionado.BorrarVertice(vm) Then
            MessageBox.Show("El polígono necesita al menos 3 vértices.", "No se puede eliminar",
                            MessageBoxButton.OK, MessageBoxImage.Information)
        End If
    End Sub

    Private Sub BtnAgregarPilote_Click(sender As Object, e As RoutedEventArgs)
        If _vm.TipoDadoSeleccionado Is Nothing Then Return
        Dim nombreTp = _vm.TiposPilote.FirstOrDefault()?.Nombre
        If nombreTp Is Nothing Then
            MessageBox.Show("Primero define al menos un tipo de pilote en la vista 'Pilotes'.",
                            "Sin tipo de pilote", MessageBoxButton.OK, MessageBoxImage.Information)
            Return
        End If
        _vm.TipoDadoSeleccionado.AgregarPilote(0, 0, nombreTp)
    End Sub

    Private Sub BtnBorrarPiloteFila_Click(sender As Object, e As RoutedEventArgs)
        If _vm.TipoDadoSeleccionado Is Nothing Then Return
        Dim btn = TryCast(sender, Button)
        Dim vm = TryCast(btn?.DataContext, PilotePosicionVM)
        If vm Is Nothing Then Return
        _vm.TipoDadoSeleccionado.BorrarPilote(vm)
    End Sub

    ''' <summary>
    ''' Abre el diálogo de generación paramétrica y aplica el resultado al
    ''' TipoDado seleccionado. Alternativa a los 4 generadores hardcoded que
    ''' viven como "Atajos" al lado de este botón.
    ''' </summary>
    Private Sub BtnGenerarParametrico_Click(sender As Object, e As RoutedEventArgs)
        If _vm.TipoDadoSeleccionado Is Nothing Then
            MessageBox.Show("Primero selecciona o crea un tipo de dado.",
                            "Sin dado", MessageBoxButton.OK, MessageBoxImage.Information)
            Return
        End If
        Dim nombreTp = _vm.TiposPilote.FirstOrDefault()?.Nombre
        If nombreTp Is Nothing Then
            MessageBox.Show("Primero define al menos un tipo de pilote en la vista 'Pilotes'.",
                            "Sin tipo de pilote", MessageBoxButton.OK, MessageBoxImage.Information)
            Return
        End If
        Dim dlg As New GenerarDadoDialog(nombreTp) With {.Owner = Me}
        If dlg.ShowDialog() = True Then
            _vm.TipoDadoSeleccionado.ReemplazarGeometria(
                dlg.PoligonoResultante, dlg.PilotesResultantes)
            _vm.OnPropertyChangedProxy(NameOf(PiloteOverviewVM.ErroresValidacion))
        End If
    End Sub

    Private Sub CanvasEditor_MouseLeftButtonDown(sender As Object, e As MouseButtonEventArgs)
        If _vm.TipoDadoSeleccionado Is Nothing Then Return

        Dim p = e.GetPosition(CanvasEditor)
        Dim mx = CanvasAMundoX(p.X)
        Dim my = CanvasAMundoY(p.Y)

        ' Snap a 0.05 m (5 cm)
        Dim snap = 0.05
        mx = Math.Round(mx / snap) * snap
        my = Math.Round(my / snap) * snap

        Dim nombreTp = _vm.TiposPilote.FirstOrDefault()?.Nombre
        If nombreTp Is Nothing Then
            MessageBox.Show("Primero define al menos un tipo de pilote en la vista 'Pilotes'.",
                            "Sin tipo de pilote", MessageBoxButton.OK, MessageBoxImage.Information)
            Return
        End If

        _vm.TipoDadoSeleccionado.AgregarPilote(mx, my, nombreTp)
        _vm.OnPropertyChangedProxy(NameOf(PiloteOverviewVM.ErroresValidacion))
    End Sub

    Private Sub PiloteBorrar_MouseRightButtonDown(sender As Object, e As MouseButtonEventArgs)
        If _vm.TipoDadoSeleccionado Is Nothing Then Return
        Dim el = TryCast(sender, Ellipse)
        If el Is Nothing OrElse el.Tag Is Nothing Then Return
        Dim idx As Integer
        If Not Integer.TryParse(el.Tag.ToString(), idx) Then Return
        If idx < 0 OrElse idx >= _vm.TipoDadoSeleccionado.Pilotes.Count Then Return

        Dim vm = _vm.TipoDadoSeleccionado.Pilotes(idx)
        _vm.TipoDadoSeleccionado.BorrarPilote(vm)
        _vm.OnPropertyChangedProxy(NameOf(PiloteOverviewVM.ErroresValidacion))
        e.Handled = True
    End Sub

    Private Sub CanvasEditor_MouseWheel(sender As Object, e As MouseWheelEventArgs)
        Dim factor = If(e.Delta > 0, 1.15, 1.0 / 1.15)
        Dim p = e.GetPosition(CanvasEditor)
        Dim mx = CanvasAMundoX(p.X), my = CanvasAMundoY(p.Y)
        _escala *= factor
        _escala = Math.Max(10, Math.Min(_escala, 2000))
        ' Mantener el punto bajo el cursor fijo durante el zoom
        Dim nx = MundoACanvasX(mx), ny = MundoACanvasY(my)
        _offsetX += p.X - nx
        _offsetY += p.Y - ny
        RedibujarCanvas()
    End Sub

    ' ─────────────────────────────────────────────────────────────
    ' Controles de la top bar
    ' ─────────────────────────────────────────────────────────────

    Private Sub BtnMinimizar_Click(sender As Object, e As RoutedEventArgs)
        WindowState = WindowState.Minimized
    End Sub

    Private Sub BtnMaximizar_Click(sender As Object, e As RoutedEventArgs)
        WindowState = If(WindowState = WindowState.Maximized, WindowState.Normal, WindowState.Maximized)
    End Sub

    Private Sub BtnCerrar_Click(sender As Object, e As RoutedEventArgs)
        Close()
    End Sub

    ' ─────────────────────────────────────────────────────────────
    ' Planta de cimentación (vista Resultados)
    ' ─────────────────────────────────────────────────────────────

    Private Sub CanvasPlanta_SizeChanged(sender As Object, e As SizeChangedEventArgs)
        DibujarPlanta()
    End Sub

    ''' <summary>
    ''' Zoom con rueda del mouse centrado en la posición del cursor: al ampliar
    ''' el zoom aplica un ajuste al pan para que el punto bajo el cursor se
    ''' mantenga fijo. El factor es 1.15 por paso — lo suficiente para que
    ''' algunas vueltas de rueda cubran el rango útil sin sentirse brusco.
    ''' </summary>
    Private Sub CanvasPlanta_MouseWheel(sender As Object, e As MouseWheelEventArgs)
        If CanvasPlanta Is Nothing Then Return
        Dim factor As Double = If(e.Delta > 0, 1.15, 1.0 / 1.15)
        Dim zoomNuevo = _zoomPlanta * factor
        ' Rango útil: 0.2x (vista muy alejada) a 20x (acercado a un pilote).
        zoomNuevo = Math.Max(0.2, Math.Min(20.0, zoomNuevo))
        If Math.Abs(zoomNuevo - _zoomPlanta) < 1.0E-6 Then Return

        ' Mantener fijo el punto bajo el cursor ajustando el pan. Como el
        ' resto del offset se recalcula dentro de DibujarPlanta, basta con
        ' actualizar _panPlantaX/Y según el delta de escala.
        Dim p = e.GetPosition(CanvasPlanta)
        Dim delta = zoomNuevo / _zoomPlanta - 1.0
        Dim cx = CanvasPlanta.ActualWidth * 0.5
        Dim cy = CanvasPlanta.ActualHeight * 0.5
        _panPlantaX -= (p.X - cx - _panPlantaX) * delta
        _panPlantaY -= (p.Y - cy - _panPlantaY) * delta

        _zoomPlanta = zoomNuevo
        DibujarPlanta()
        e.Handled = True
    End Sub

    Private Sub CanvasPlanta_MouseRightButtonDown(sender As Object, e As MouseButtonEventArgs)
        If CanvasPlanta Is Nothing Then Return
        ' Clic derecho sin arrastrar = menú contextual (ver MouseRightButtonUp).
        _panMovio = False
        Dim fe = TryCast(e.OriginalSource, FrameworkElement)
        _dadoBajoClicDerecho = If(fe IsNot Nothing, TryCast(fe.Tag, Dado), Nothing)
        _enPan = True
        Dim p = e.GetPosition(CanvasPlanta)
        _panMouseInicioX = p.X
        _panMouseInicioY = p.Y
        _panOffsetInicioX = _panPlantaX
        _panOffsetInicioY = _panPlantaY
        CanvasPlanta.CaptureMouse()
        CanvasPlanta.Cursor = Cursors.SizeAll
        e.Handled = True
    End Sub

    Private Sub CanvasPlanta_MouseMove(sender As Object, e As MouseEventArgs)
        If _enRecuadro Then
            ActualizarRecuadro(e.GetPosition(CanvasPlanta))
            Return
        End If
        If Not _enPan OrElse CanvasPlanta Is Nothing Then Return
        Dim p = e.GetPosition(CanvasPlanta)
        If Not _panMovio Then
            If Math.Abs(p.X - _panMouseInicioX) + Math.Abs(p.Y - _panMouseInicioY) < 4 Then Return
            _panMovio = True
        End If
        _panPlantaX = _panOffsetInicioX + (p.X - _panMouseInicioX)
        _panPlantaY = _panOffsetInicioY + (p.Y - _panMouseInicioY)
        DibujarPlanta()
    End Sub

    Private Sub CanvasPlanta_MouseRightButtonUp(sender As Object, e As MouseButtonEventArgs)
        If Not _enPan Then Return
        _enPan = False
        If CanvasPlanta IsNot Nothing Then
            CanvasPlanta.ReleaseMouseCapture()
            CanvasPlanta.Cursor = Cursors.Arrow
        End If
        e.Handled = True
        If Not _panMovio Then MostrarMenuPlanta(_dadoBajoClicDerecho)
    End Sub

    ''' <summary>
    ''' Reset de zoom y pan — vuelve al auto-fit inicial. Se dispara desde
    ''' el botón "Ajustar vista" del toolbar.
    ''' </summary>
    Private Sub BtnAjustarVista_Click(sender As Object, e As RoutedEventArgs)
        _zoomPlanta = 1.0
        _panPlantaX = 0
        _panPlantaY = 0
        DibujarPlanta()
    End Sub

    ''' <summary>
    ''' Dibuja todos los apoyos del proyecto en planta, coloreados por C/D y
    ''' diferenciados por forma (círculo = Frame, cuadrado = Pier). Auto-encuadra
    ''' para que todos quepan con margen.
    '''
    ''' Capas de abajo hacia arriba (orden de inserción en Canvas): malla métrica,
    ''' GridLines de ETABS, edificio (columnas/muros), dados con pilotes, labels.
    ''' </summary>
    Private Sub DibujarPlanta()
        If CanvasPlanta Is Nothing Then Return
        CanvasPlanta.Children.Clear()
        _formasPlanta.Clear()
        If _vm Is Nothing Then Return
        Dim dados = _vm.Modelo.Dados
        ' Apoyos que ya no existen (agrupados en otro dado) salen de la selección.
        _selPlanta.RemoveWhere(Function(x) dados Is Nothing OrElse Not dados.Contains(x))
        If dados Is Nothing OrElse dados.Count = 0 Then Return

        Dim w As Double = CanvasPlanta.ActualWidth
        Dim h As Double = CanvasPlanta.ActualHeight
        If w < 50 OrElse h < 50 Then Return

        ' Extents iniciales desde los dados. El edificio (columnas/muros) suele
        ' caer dentro de la nube de dados — si algún elemento queda fuera el
        ' Border exterior tiene ClipToBounds y se recorta sin romper la vista.
        Dim minX = dados.Min(Function(d) d.X_Global)
        Dim maxX = dados.Max(Function(d) d.X_Global)
        Dim minY = dados.Min(Function(d) d.Y_Global)
        Dim maxY = dados.Max(Function(d) d.Y_Global)
        For Each dc In dados.Where(Function(x) x.EsCombinado())
            For Each ag In dc.ApoyosAgrupados
                minX = Math.Min(minX, ag.X_Global) : maxX = Math.Max(maxX, ag.X_Global)
                minY = Math.Min(minY, ag.Y_Global) : maxY = Math.Max(maxY, ag.Y_Global)
            Next
        Next

        ' Que el dado o la campana de los apoyos del borde también quepa.
        Dim vuelo = 0.0
        For Each dc In dados
            Dim poli = PiloteService.DadoDeCalculo(dc, _vm.Modelo)?.Poligono
            If poli IsNot Nothing AndAlso poli.Count > 0 Then
                vuelo = Math.Max(vuelo, poli.Max(Function(p) Math.Sqrt(p.X * p.X + p.Y * p.Y)))
            End If
        Next
        minX -= vuelo : maxX += vuelo : minY -= vuelo : maxY += vuelo

        Dim spanX = Math.Max(1.0, maxX - minX)
        Dim spanY = Math.Max(1.0, maxY - minY)

        ' Margen de 10% a cada lado (base scale)
        Dim margen As Double = 0.1
        Dim escalaX = w / (spanX * (1 + 2 * margen))
        Dim escalaY = h / (spanY * (1 + 2 * margen))
        Dim escalaBase = Math.Min(escalaX, escalaY)

        ' Zoom del usuario (rueda del mouse) sobre el base scale
        Dim escala = escalaBase * _zoomPlanta

        ' Offsets para centrar + pan del usuario
        Dim offsetX = (w - spanX * escala) * 0.5 - minX * escala + _panPlantaX
        Dim offsetY = (h - spanY * escala) * 0.5 + maxY * escala + _panPlantaY  ' Y invertida: mundo+ = arriba

        ' Transformaciones
        Dim mundoACanvasX = Function(xm As Double) xm * escala + offsetX
        Dim mundoACanvasY = Function(ym As Double) -ym * escala + offsetY

        ' ── 1. Malla métrica dashed cada 1 m ──────────────────────────
        If _vm.MostrarMallaMetrica Then
            DibujarMallaMetrica(w, h, minX, maxX, minY, maxY, mundoACanvasX, mundoACanvasY)
        End If

        ' ── 2. GridLines de ETABS (A, B, 1, 2, …) ─────────────────────
        If _vm.MostrarEjesETABS Then
            DibujarGridLinesETABS(w, h, minX, maxX, minY, maxY, mundoACanvasX, mundoACanvasY)
        End If

        ' ── 3. Edificio: columnas y muros bajo los dados ──────────────
        DibujarContextoEdificio(escala, mundoACanvasX, mundoACanvasY)

        ' ── 4. Dados + pilotes por apoyo ─────────────────────────────────
        ' Si el apoyo tiene TipoDado asignado: se dibuja el polígono del dado
        ' trasladado a (X_Global, Y_Global) y rotado AnguloPlanta grados, con
        ' los pilotes como pequeños círculos dentro. Color del dado por C/D.
        ' Si no hay TipoDado: fallback a un marcador compacto como antes.
        Dim radioPxFallback As Double = Math.Max(8, Math.Min(18, escala * 0.3))

        For Each d As Dado In dados
            Dim cx = mundoACanvasX(d.X_Global)
            Dim cy = mundoACanvasY(d.Y_Global)
            Dim brush = ColorDePorEstado(d)
            Dim td = _vm.Modelo.BuscarTipoDado(d.NombreTipoDado)

            Dim esPier = (d.SourceType IsNot Nothing AndAlso
                          d.SourceType.Equals("Pier", StringComparison.OrdinalIgnoreCase))

            If td IsNot Nothing AndAlso td.Poligono IsNot Nothing AndAlso td.Poligono.Count >= 3 Then
                ' Polígono real del dado trasladado al apoyo y rotado
                Dim rad = d.AnguloPlanta * Math.PI / 180.0
                Dim cs = Math.Cos(rad), sn = Math.Sin(rad)

                ' El apoyo (X_Global, Y_Global) es la columna principal, que está
                ' en el punto de inserción local: el dado se gira alrededor de ella.
                Dim ins = DadoCombinadoService.PuntoInsercion(d, td)
                Dim pts As New PointCollection()
                For Each v In td.Poligono
                    Dim vx = v.X - ins.X, vy = v.Y - ins.Y
                    Dim xPoly = vx * cs - vy * sn + d.X_Global
                    Dim yPoly = vx * sn + vy * cs + d.Y_Global
                    pts.Add(New Point(mundoACanvasX(xPoly), mundoACanvasY(yPoly)))
                Next

                Dim poly As New Polygon With {
                    .Points = pts,
                    .Fill = brush,
                    .Stroke = BuscarBrush("BrushDadoBorde"),
                    .StrokeThickness = 1.3,
                    .StrokeLineJoin = PenLineJoin.Round,
                    .Opacity = 0.85,
                    .Tag = d,
                    .Cursor = Cursors.Hand
                }
                AddHandler poly.MouseEnter, AddressOf ApoyoShape_MouseEnter
                AddHandler poly.MouseLeave, AddressOf ApoyoShape_MouseLeave
                AddHandler poly.MouseLeftButtonDown, AddressOf ApoyoShape_MouseLeftButtonDown
                CanvasPlanta.Children.Add(poly)
                _formasPlanta(d) = poly

                ' Pilotes dentro: solo si caben visualmente (≥ 2 px de radio)
                Dim radioPilotePx As Double = 0
                For Each pp In td.Pilotes
                    Dim tp = _vm.Modelo.BuscarTipoPilote(pp.NombreTipoPilote)
                    Dim radioM = If(tp IsNot Nothing, tp.Diametro * 0.5, 0.15)
                    radioPilotePx = radioM * escala
                    If radioPilotePx < 1.5 Then radioPilotePx = 1.5

                    Dim px0 = pp.X_Local - ins.X, py0 = pp.Y_Local - ins.Y
                    Dim xPil = px0 * cs - py0 * sn + d.X_Global
                    Dim yPil = px0 * sn + py0 * cs + d.Y_Global
                    Dim px = mundoACanvasX(xPil)
                    Dim py = mundoACanvasY(yPil)

                    Dim el As New Ellipse With {
                        .Width = radioPilotePx * 2,
                        .Height = radioPilotePx * 2,
                        .Fill = BuscarBrush("BrushPiloteRelleno"),
                        .Stroke = Brushes.White,
                        .StrokeThickness = 0.8,
                        .IsHitTestVisible = False
                    }
                    Canvas.SetLeft(el, px - radioPilotePx)
                    Canvas.SetTop(el, py - radioPilotePx)
                    CanvasPlanta.Children.Add(el)
                Next

                ' Dado combinado: huella de cada columna sobre el dado.
                If d.EsCombinado() Then
                    Dim brCol As Brush = New SolidColorBrush(Color.FromArgb(200, 40, 40, 40))
                    For Each ag In d.ApoyosAgrupados
                        Dim lx = If(ag.LadoColumna_X > 0, ag.LadoColumna_X, td.LadoColumna_X)
                        Dim ly = If(ag.LadoColumna_Y > 0, ag.LadoColumna_Y, td.LadoColumna_Y)
                        DibujarRectanguloRotado(ag.X_Global, ag.Y_Global, lx, ly, ag.AnguloColumna,
                                                brCol, Brushes.White, mundoACanvasX, mundoACanvasY)
                    Next
                    DibujarRectanguloRotado(d.X_Global, d.Y_Global, td.LadoColumna_X, td.LadoColumna_Y,
                                            d.AnguloColumna, brCol, Brushes.White, mundoACanvasX, mundoACanvasY)
                End If

                ' Dado combinado o movido: cruz = centroide de las columnas,
                ' punto = centroide de pilotes del dado. Si coinciden, el reparto
                ' de la carga vertical es simétrico.
                If d.EsCombinado() OrElse d.ModoInsercion <> eInsercionDado.SegunTipo Then
                    Dim ga = DadoCombinadoService.CentroideApoyosGlobal(d)
                    Dim gd = DadoCombinadoService.CentroDadoGlobal(d, td)
                    Dim gx = mundoACanvasX(ga.X), gy = mundoACanvasY(ga.Y)
                    Dim brCruz As Brush = New SolidColorBrush(Color.FromRgb(40, 40, 40))
                    CanvasPlanta.Children.Add(New Line With {.X1 = gx - 6, .X2 = gx + 6, .Y1 = gy, .Y2 = gy,
                                              .Stroke = brCruz, .StrokeThickness = 1.5, .IsHitTestVisible = False})
                    CanvasPlanta.Children.Add(New Line With {.X1 = gx, .X2 = gx, .Y1 = gy - 6, .Y2 = gy + 6,
                                              .Stroke = brCruz, .StrokeThickness = 1.5, .IsHitTestVisible = False})
                    Dim punto As New Ellipse With {.Width = 7, .Height = 7, .Fill = BuscarBrush("BrushCentroideGrupo"),
                                                   .Stroke = Brushes.White, .StrokeThickness = 1, .IsHitTestVisible = False}
                    Canvas.SetLeft(punto, mundoACanvasX(gd.X) - 3.5)
                    Canvas.SetTop(punto, mundoACanvasY(gd.Y) - 3.5)
                    CanvasPlanta.Children.Add(punto)
                End If
            Else
                ' Pila directa: el fuste a escala y la campana punteada.
                ' Sin asignar: marcador compacto (gris).
                Dim shape As Shape
                Dim tpDir = If(d.EsApoyoDirecto(), _vm.Modelo.BuscarTipoPilote(d.NombreTipoPila), Nothing)
                If tpDir IsNot Nothing Then
                    Dim rp = Math.Max(6, tpDir.Diametro * 0.5 * escala)
                    If tpDir.DiametroCampana > tpDir.Diametro Then
                        Dim rc = Math.Max(rp + 3, tpDir.DiametroCampana * 0.5 * escala)
                        Dim campana As New Ellipse With {
                            .Width = rc * 2, .Height = rc * 2, .Stroke = BuscarBrush("BrushDadoBorde"), .StrokeThickness = 1,
                            .StrokeDashArray = New DoubleCollection({4, 3}), .IsHitTestVisible = False}
                        Canvas.SetLeft(campana, cx - rc)
                        Canvas.SetTop(campana, cy - rc)
                        CanvasPlanta.Children.Add(campana)
                    End If
                    shape = New Ellipse With {.Width = rp * 2, .Height = rp * 2, .Fill = brush,
                                              .Stroke = Brushes.White, .StrokeThickness = 2}
                    Canvas.SetLeft(shape, cx - rp)
                    Canvas.SetTop(shape, cy - rp)
                ElseIf esPier Then
                    shape = New Rectangle With {
                        .Width = radioPxFallback * 1.7, .Height = radioPxFallback * 1.7,
                        .Fill = brush, .Stroke = Brushes.White, .StrokeThickness = 2
                    }
                    Canvas.SetLeft(shape, cx - radioPxFallback * 0.85)
                    Canvas.SetTop(shape, cy - radioPxFallback * 0.85)
                Else
                    shape = New Ellipse With {
                        .Width = radioPxFallback * 1.8, .Height = radioPxFallback * 1.8,
                        .Fill = brush, .Stroke = Brushes.White, .StrokeThickness = 2
                    }
                    Canvas.SetLeft(shape, cx - radioPxFallback * 0.9)
                    Canvas.SetTop(shape, cy - radioPxFallback * 0.9)
                End If
                shape.Tag = d
                shape.Cursor = Cursors.Hand
                AddHandler shape.MouseEnter, AddressOf ApoyoShape_MouseEnter
                AddHandler shape.MouseLeave, AddressOf ApoyoShape_MouseLeave
                AddHandler shape.MouseLeftButtonDown, AddressOf ApoyoShape_MouseLeftButtonDown
                CanvasPlanta.Children.Add(shape)
                _formasPlanta(d) = shape
            End If

            ' Label del joint cerca del centro del apoyo
            Dim lbl As New TextBlock With {
                .Text = d.EtiquetaApoyos(),
                .FontSize = 10,
                .FontFamily = New FontFamily("Segoe UI Semibold"),
                .Foreground = BuscarBrush("BrushTextoPrincipal"),
                .IsHitTestVisible = False
            }
            lbl.Measure(New Size(Double.PositiveInfinity, Double.PositiveInfinity))
            ' Posicionar la etiqueta ligeramente arriba del apoyo para que no tape el dado
            Canvas.SetLeft(lbl, cx - lbl.DesiredSize.Width * 0.5)
            Canvas.SetTop(lbl, cy - lbl.DesiredSize.Height - 3)
            CanvasPlanta.Children.Add(lbl)
        Next

        ' Halo del apoyo resaltado (viene de selección en Top-10). Se dibuja
        ' por encima de todos los dados para que quede visible aunque el apoyo
        ' esté dentro de un cluster denso.
        If _dadoResaltado IsNot Nothing Then
            Dim hcx = mundoACanvasX(_dadoResaltado.X_Global)
            Dim hcy = mundoACanvasY(_dadoResaltado.Y_Global)
            Dim halo As New Ellipse With {
                .Width = 44, .Height = 44,
                .Stroke = New SolidColorBrush(Color.FromRgb(242, 169, 59)),
                .StrokeThickness = 3,
                .Fill = Brushes.Transparent,
                .IsHitTestVisible = False
            }
            Canvas.SetLeft(halo, hcx - 22)
            Canvas.SetTop(halo, hcy - 22)
            CanvasPlanta.Children.Add(halo)
        End If

        PintarSeleccionPlanta()

        ' ── 5. Barra de escala ───────────────────────────────────────────
        Dim escalaMetros As Double = 1.0
        If escala * escalaMetros < 40 Then escalaMetros = 5.0
        If escala * escalaMetros < 40 Then escalaMetros = 10.0
        Dim xBarra = 20.0
        Dim yBarra = h - 24.0
        Dim lenBarra = escala * escalaMetros
        CanvasPlanta.Children.Add(New Line With {
            .X1 = xBarra, .X2 = xBarra + lenBarra,
            .Y1 = yBarra, .Y2 = yBarra,
            .Stroke = BuscarBrush("BrushTextoPrincipal"),
            .StrokeThickness = 2
        })
        CanvasPlanta.Children.Add(New TextBlock With {
            .Text = $"{escalaMetros:0} m",
            .FontSize = 11, .Foreground = BuscarBrush("BrushTextoSecundario")
        })
        Dim txtEsc = TryCast(CanvasPlanta.Children(CanvasPlanta.Children.Count - 1), TextBlock)
        If txtEsc IsNot Nothing Then
            Canvas.SetLeft(txtEsc, xBarra + lenBarra / 2 - 10)
            Canvas.SetTop(txtEsc, yBarra + 4)
        End If
    End Sub

    ''' <summary>
    ''' Capa 1: malla cartesiana cada 1 m, dashed, muy tenue. Sirve de referencia
    ''' visual mientras no haya grid de ETABS importado.
    ''' </summary>
    Private Sub DibujarMallaMetrica(w As Double, h As Double,
                                    minX As Double, maxX As Double,
                                    minY As Double, maxY As Double,
                                    mundoACanvasX As Func(Of Double, Double),
                                    mundoACanvasY As Func(Of Double, Double))
        Dim brushGrid = BuscarBrush("BrushCanvasGrid")
        Dim xg = Math.Floor(minX)
        Do While xg <= Math.Ceiling(maxX)
            Dim px = mundoACanvasX(xg)
            CanvasPlanta.Children.Add(New Line With {
                .X1 = px, .X2 = px, .Y1 = 0, .Y2 = h,
                .Stroke = brushGrid, .StrokeThickness = 0.5,
                .StrokeDashArray = New DoubleCollection({2, 3})
            })
            xg += 1
        Loop
        Dim yg = Math.Floor(minY)
        Do While yg <= Math.Ceiling(maxY)
            Dim py = mundoACanvasY(yg)
            CanvasPlanta.Children.Add(New Line With {
                .X1 = 0, .X2 = w, .Y1 = py, .Y2 = py,
                .Stroke = brushGrid, .StrokeThickness = 0.5,
                .StrokeDashArray = New DoubleCollection({2, 3})
            })
            yg += 1
        Loop
    End Sub

    ''' <summary>
    ''' Capa 2: líneas de eje de ETABS (A, B, 1, 2, …) con sus bubbles en
    ''' AMBOS extremos. Tres direcciones:
    '''   "X" = X Cartesian  → línea vertical,  usa Ordinate (X constante).
    '''   "Y" = Y Cartesian  → línea horizontal, usa Ordinate (Y constante).
    '''   "G" = General      → segmento libre, usa (X1,Y1)–(X2,Y2).
    '''
    ''' Convención de un plano estructural: las ejes XY cartesianas se
    ''' etiquetan en los dos extremos para que sean legibles desde cualquier
    ''' borde de la planta (lo que `BubbleLocation` dice solo gobierna cuál es
    ''' el "preferido" en ETABS, no limita la visualización). Para los ejes
    ''' General se respeta la posición original.
    ''' </summary>
    Private Sub DibujarGridLinesETABS(w As Double, h As Double,
                                      minX As Double, maxX As Double,
                                      minY As Double, maxY As Double,
                                      mundoACanvasX As Func(Of Double, Double),
                                      mundoACanvasY As Func(Of Double, Double))
        If _vm Is Nothing OrElse _vm.Proyecto Is Nothing Then Return
        Dim grids = _vm.Proyecto.Elementos?.Grids?.GridLines
        If grids Is Nothing OrElse grids.Count = 0 Then Return

        ' Dos tonos para distinguir ejes que corren en X (verticales, típicos
        ' "1, 2, 3") de los que corren en Y (horizontales, típicos "A, B, C").
        ' El contraste visual acelera la lectura del plano.
        Dim brushLineaX As Brush = New SolidColorBrush(Color.FromArgb(220, 110, 130, 170))
        Dim brushLineaY As Brush = New SolidColorBrush(Color.FromArgb(220, 155, 115, 155))
        Dim brushBubbleFondo As Brush = New SolidColorBrush(Color.FromArgb(240, 255, 255, 255))
        Dim brushBubbleTexto As Brush = New SolidColorBrush(Color.FromRgb(45, 60, 95))

        ' Rango extendido para que la línea cruce todo el canvas aunque el
        ' Ordinate del grid caiga fuera del extents de dados.
        Dim ext As Double = 3.0
        Dim xMin = minX - ext, xMax = maxX + ext
        Dim yMin = minY - ext, yMax = maxY + ext

        For Each gl In grids
            If Not gl.Visible Then Continue For

            Dim x1Px As Double, x2Px As Double, y1Px As Double, y2Px As Double
            Dim esX As Boolean = (gl.Direction = "X")
            Dim brushLinea As Brush = If(esX, brushLineaX, brushLineaY)

            If gl.EsTipoGeneral Then
                x1Px = mundoACanvasX(gl.X1) : y1Px = mundoACanvasY(gl.Y1)
                x2Px = mundoACanvasX(gl.X2) : y2Px = mundoACanvasY(gl.Y2)
                brushLinea = brushLineaY   ' General toma la paleta Y (neutral)
            ElseIf esX Then
                ' Línea vertical en X=Ordinate
                x1Px = mundoACanvasX(gl.Ordinate) : y1Px = mundoACanvasY(yMax)
                x2Px = mundoACanvasX(gl.Ordinate) : y2Px = mundoACanvasY(yMin)
            Else
                ' Dirección Y: línea horizontal en Y=Ordinate
                x1Px = mundoACanvasX(xMin) : y1Px = mundoACanvasY(gl.Ordinate)
                x2Px = mundoACanvasX(xMax) : y2Px = mundoACanvasY(gl.Ordinate)
            End If

            Dim linea As New Line With {
                .X1 = x1Px, .Y1 = y1Px, .X2 = x2Px, .Y2 = y2Px,
                .Stroke = brushLinea, .StrokeThickness = 1.1,
                .StrokeDashArray = New DoubleCollection({5, 4})
            }
            CanvasPlanta.Children.Add(linea)

            If String.IsNullOrEmpty(gl.GridID) Then Continue For

            ' Bubbles en AMBOS extremos para ejes X/Y; solo en el extremo
            ' preferido para ejes General (donde el ángulo importa).
            DibujarBubbleEje(gl.GridID, x1Px, y1Px, brushLinea, brushBubbleFondo, brushBubbleTexto, w, h)
            If Not gl.EsTipoGeneral Then
                DibujarBubbleEje(gl.GridID, x2Px, y2Px, brushLinea, brushBubbleFondo, brushBubbleTexto, w, h)
            End If
        Next
    End Sub

    ''' <summary>
    ''' Un bubble: círculo blanco translúcido con el GridID centrado. No
    ''' dibuja si cae afuera del canvas (margen ±20 px) para no acumular
    ''' elementos invisibles que ralentizan el repintado.
    ''' </summary>
    Private Sub DibujarBubbleEje(gridID As String, cx As Double, cy As Double,
                                 brushLinea As Brush, brushFondo As Brush, brushTexto As Brush,
                                 w As Double, h As Double)
        If cx < -20 OrElse cx > w + 20 OrElse cy < -20 OrElse cy > h + 20 Then Return

        Dim radio As Double = 12
        Dim bubble As New Ellipse With {
            .Width = radio * 2, .Height = radio * 2,
            .Fill = brushFondo,
            .Stroke = brushLinea, .StrokeThickness = 1.3
        }
        Canvas.SetLeft(bubble, cx - radio)
        Canvas.SetTop(bubble, cy - radio)
        CanvasPlanta.Children.Add(bubble)

        Dim lbl As New TextBlock With {
            .Text = gridID,
            .FontSize = 11,
            .FontFamily = New FontFamily("Segoe UI Semibold"),
            .Foreground = brushTexto,
            .IsHitTestVisible = False
        }
        lbl.Measure(New Size(Double.PositiveInfinity, Double.PositiveInfinity))
        Canvas.SetLeft(lbl, cx - lbl.DesiredSize.Width * 0.5)
        Canvas.SetTop(lbl, cy - lbl.DesiredSize.Height * 0.5)
        CanvasPlanta.Children.Add(lbl)
    End Sub

    ''' <summary>
    ''' Capa 3: huella de columnas y muros del edificio, pintados en gris claro
    ''' semi-transparente ANTES de los dados. Da contexto estructural — el
    ''' ingeniero ve qué elemento vertical descansa sobre cada dado.
    '''
    ''' Columnas: rectángulo B_Plano × H_Plano rotado por AnguloOrientacion
    ''' centrado en (Coordenadas.X, Coordenadas.Y) del tramo base.
    ''' Muros: rectángulo alineado al segmento Xi,Yi → Xf,Yf con grueso tw_Planos
    ''' de la SeccionMuro con Z más bajo (piso base).
    ''' </summary>
    Private Sub DibujarContextoEdificio(escala As Double,
                                        mundoACanvasX As Func(Of Double, Double),
                                        mundoACanvasY As Func(Of Double, Double))
        If _vm Is Nothing OrElse _vm.Proyecto Is Nothing Then Return
        Dim elementos = _vm.Proyecto.Elementos
        If elementos Is Nothing Then Return

        Dim brushRelleno As Brush = New SolidColorBrush(Color.FromArgb(90, 110, 125, 145))
        Dim brushBorde As Brush = New SolidColorBrush(Color.FromArgb(180, 90, 100, 115))

        ' ── Columnas (tramo base por piso con coordenadas) ────────────
        If elementos.Columnas IsNot Nothing AndAlso elementos.Columnas.Lista_Columnas IsNot Nothing Then
            For Each col In elementos.Columnas.Lista_Columnas
                Dim coords = col.Coordenadas
                If coords Is Nothing Then Continue For
                If col.Lista_Tramos_Columnas Is Nothing OrElse col.Lista_Tramos_Columnas.Count = 0 Then Continue For

                ' Tramo base: el primero. B_Plano/H_Plano en metros; si vienen 0,
                ' se cae a un marcador mínimo de 30 cm para que la columna no
                ' desaparezca.
                Dim tramo = col.Lista_Tramos_Columnas(0)
                Dim b As Double = If(tramo.B_Plano > 0, CDbl(tramo.B_Plano), 0.3)
                Dim hCol As Double = If(tramo.H_Plano > 0, CDbl(tramo.H_Plano), 0.3)
                Dim ang As Double = CDbl(tramo.AnguloOrientacion)

                DibujarRectanguloRotado(coords.X, coords.Y, b, hCol, ang,
                                        brushRelleno, brushBorde,
                                        mundoACanvasX, mundoACanvasY)
            Next
        End If

        ' ── Muros (SeccionMuro con Z mínimo = piso base) ──────────────
        If elementos.Muros IsNot Nothing AndAlso elementos.Muros.Lista_Muros IsNot Nothing Then
            For Each muro In elementos.Muros.Lista_Muros
                If muro.Lista_Secciones Is Nothing OrElse muro.Lista_Secciones.Count = 0 Then Continue For

                ' Sección base: la de menor Zi (por si hay varios pisos). Un muro
                ' sin coordenadas no dibuja.
                Dim secBase = muro.Lista_Secciones.OrderBy(Function(s) s.Coordenadas?.Zi).FirstOrDefault()
                If secBase Is Nothing OrElse secBase.Coordenadas Is Nothing Then Continue For

                Dim tw As Double = If(secBase.tw_Planos > 0, CDbl(secBase.tw_Planos), 0.2)
                DibujarSegmentoMuro(secBase.Coordenadas.Xi, secBase.Coordenadas.Yi,
                                    secBase.Coordenadas.Xf, secBase.Coordenadas.Yf,
                                    tw, brushRelleno, brushBorde,
                                    mundoACanvasX, mundoACanvasY)
            Next
        End If
    End Sub

    ''' <summary>
    ''' Pinta un rectángulo (b×h) en coordenadas mundo (metros) centrado en
    ''' (xc, yc), rotado `anguloGrados` grados antihorarios. Se usa para la
    ''' huella de columnas rectangulares.
    ''' </summary>
    Private Sub DibujarRectanguloRotado(xc As Double, yc As Double,
                                        b As Double, h As Double,
                                        anguloGrados As Double,
                                        relleno As Brush, borde As Brush,
                                        mundoACanvasX As Func(Of Double, Double),
                                        mundoACanvasY As Func(Of Double, Double))
        Dim rad = anguloGrados * Math.PI / 180.0
        Dim cs = Math.Cos(rad), sn = Math.Sin(rad)
        Dim hb = b * 0.5, hh = h * 0.5
        Dim xs() As Double = {-hb, hb, hb, -hb}
        Dim ys() As Double = {-hh, -hh, hh, hh}

        Dim pts As New PointCollection()
        For i = 0 To 3
            Dim xm = xc + xs(i) * cs - ys(i) * sn
            Dim ym = yc + xs(i) * sn + ys(i) * cs
            pts.Add(New Point(mundoACanvasX(xm), mundoACanvasY(ym)))
        Next

        Dim poly As New Polygon With {
            .Points = pts,
            .Fill = relleno,
            .Stroke = borde,
            .StrokeThickness = 0.8,
            .IsHitTestVisible = False
        }
        CanvasPlanta.Children.Add(poly)
    End Sub

    ''' <summary>
    ''' Pinta un segmento de muro como rectángulo alineado al vector Xi,Yi→Xf,Yf
    ''' con grueso `tw` (metros) perpendicular. Si el segmento es degenerado
    ''' (longitud despreciable), no dibuja.
    ''' </summary>
    Private Sub DibujarSegmentoMuro(xi As Double, yi As Double,
                                    xf As Double, yf As Double,
                                    tw As Double,
                                    relleno As Brush, borde As Brush,
                                    mundoACanvasX As Func(Of Double, Double),
                                    mundoACanvasY As Func(Of Double, Double))
        Dim dx = xf - xi, dy = yf - yi
        Dim lw = Math.Sqrt(dx * dx + dy * dy)
        If lw < 0.05 Then Return

        ' Normal unitaria al eje del muro
        Dim nx = -dy / lw, ny = dx / lw
        Dim t2 = tw * 0.5

        Dim pts As New PointCollection()
        pts.Add(New Point(mundoACanvasX(xi + nx * t2), mundoACanvasY(yi + ny * t2)))
        pts.Add(New Point(mundoACanvasX(xf + nx * t2), mundoACanvasY(yf + ny * t2)))
        pts.Add(New Point(mundoACanvasX(xf - nx * t2), mundoACanvasY(yf - ny * t2)))
        pts.Add(New Point(mundoACanvasX(xi - nx * t2), mundoACanvasY(yi - ny * t2)))

        Dim poly As New Polygon With {
            .Points = pts,
            .Fill = relleno,
            .Stroke = borde,
            .StrokeThickness = 0.8,
            .IsHitTestVisible = False
        }
        CanvasPlanta.Children.Add(poly)
    End Sub

    ''' <summary>
    ''' Pinta cada apoyo según el modo de color activo del VM. Modos:
    '''   CDMin        (default) – peor C/D entre compresión y tracción.
    '''   CDCompresion – solo la relación en compresión.
    '''   CDTraccion   – solo la relación en tracción (muchos apoyos en N/A).
    '''   CDSTM        – peor C/D del modelo puntal-tensor (puntal/tensores/nodo).
    '''   PuMax        – gradiente azul por magnitud de Pu máximo.
    '''   TipoDado     – color categórico por NombreTipoDado (paleta cíclica).
    ''' Sin tipo asignado ⇒ gris N/A siempre, salvo en modo TipoDado donde
    ''' el gris significa "sin tipo" también.
    ''' </summary>
    Private Function ColorDePorEstado(d As Dado) As Brush
        If Not d.TieneCimentacion() Then Return BuscarBrush("BrushNoAplica")

        Dim modo As String = If(_vm IsNot Nothing, _vm.ModoColorPlanta, "CDMin")

        Select Case modo
            Case "CDCompresion"
                ' Peor entre geotécnico y estructural para el lado de compresión.
                Return ColorPorCD(MenorPositivo(d.CD_Compresion, d.CD_Compresion_Estructural))
            Case "CDTraccion"
                Return ColorPorCD(MenorPositivo(d.CD_Traccion, d.CD_Traccion_Estructural))
            Case "CDSTM"
                Return ColorPorCD(PeorCDSTM(d))
            Case "CDPilotes"
                Return ColorPorCD(PiloteVeredictoService.PeorCD(d, PiloteVeredictoService.eGrupoChequeo.Pilotes))
            Case "CDDado"
                Return ColorPorCD(PiloteVeredictoService.PeorCD(d, PiloteVeredictoService.eGrupoChequeo.Dado))
            Case "CDLateral"
                Return ColorPorCD(MenorPositivo(d.CD_Lateral, d.CD_Cortante_Pilote))
            Case "PuMax"
                Return ColorPorPuMax(d.Pu_Pilote_Max)
            Case "TipoDado"
                Return ColorPorTipoDado(d)
            Case Else
                ' Modo CDMin: peor C/D entre TODOS los chequeos, pilotes y dado
                ' (PiloteVeredictoService; ignora los = 0). Pendiente (falta
                ' información y nada falla) va en gris: verde diría "cumple".
                If PiloteVeredictoService.Pendiente(d) Then Return BuscarBrush("BrushNoAplica")
                Return ColorPorCD(PiloteVeredictoService.PeorCD(d))
        End Select
    End Function

    ''' <summary>
    ''' Peor C/D entre los cuatro chequeos STM (puntal, nodo, tensor X, tensor Y),
    ''' ignorando los que vienen con sentinela 0 = "no aplica / no evaluado".
    ''' Devuelve 0 si ninguno aplica — se interpreta como "N/A" (gris en planta).
    ''' </summary>
    Private Shared Function PeorCDSTM(d As Dado) As Double
        Dim valores As New List(Of Double)
        If d.CD_STM_Puntal > 0 Then valores.Add(d.CD_STM_Puntal)
        If d.CD_STM_Nodo > 0 Then valores.Add(d.CD_STM_Nodo)
        If d.CD_STM_Tensor_X > 0 Then valores.Add(d.CD_STM_Tensor_X)
        If d.CD_STM_Tensor_Y > 0 Then valores.Add(d.CD_STM_Tensor_Y)
        If valores.Count = 0 Then Return 0
        Return valores.Min()
    End Function

    ''' <summary>
    ''' Menor valor positivo entre dos C/D (ignora los 0 = "no aplica"). Útil
    ''' para colapsar geot y estr en un solo valor "efectivo" por dirección.
    ''' </summary>
    Private Shared Function MenorPositivo(a As Double, b As Double) As Double
        If a > 0 AndAlso b > 0 Then Return Math.Min(a, b)
        If a > 0 Then Return a
        If b > 0 Then Return b
        Return 0
    End Function

    ''' <summary>Semáforo C/D con sentinela 0 = "no aplica" (gris).</summary>
    Private Function ColorPorCD(cd As Double) As Brush
        If cd <= 0 Then Return BuscarBrush("BrushNoAplica")
        If cd < 0.9 Then Return BuscarBrush("BrushNoCumple")
        If cd < 1.0 Then Return BuscarBrush("BrushAdvertencia")
        Return BuscarBrush("BrushCumple")
    End Function

    ''' <summary>
    ''' Gradiente azul por Pu máximo. Rango [0, max] se normaliza al dominio
    ''' observado en el conjunto para que escale por proyecto en lugar de usar
    ''' un umbral absoluto que no significa nada entre edificios distintos.
    ''' </summary>
    Private Function ColorPorPuMax(pu As Double) As Brush
        If _vm Is Nothing OrElse _vm.Modelo Is Nothing Then Return BuscarBrush("BrushNoAplica")
        If pu <= 0 Then Return BuscarBrush("BrushNoAplica")

        Dim maxPu As Double = 1
        For Each d In _vm.Modelo.Dados
            If d.Pu_Pilote_Max > maxPu Then maxPu = d.Pu_Pilote_Max
        Next
        Dim t = Math.Min(1.0, Math.Max(0.0, pu / maxPu))
        ' Interpolación linear #BFD5E8 → #1F5B8C (azul claro a oscuro).
        ' VB.NET usa &H para hex, no 0x — lo mantenemos como decimales explícitos.
        Dim r = CByte(191 + (31 - 191) * t)
        Dim g = CByte(213 + (91 - 213) * t)
        Dim b = CByte(232 + (140 - 232) * t)
        Return New SolidColorBrush(Color.FromRgb(r, g, b))
    End Function

    ' Paleta cíclica para categorías (Tipo de dado). 10 colores distinguibles,
    ' evitando el rojo/verde/amarillo que están reservados para el semáforo C/D.
    Private Shared ReadOnly _paletaCategorias As Color() = {
        Color.FromRgb(50, 115, 168),
        Color.FromRgb(132, 94, 194),
        Color.FromRgb(230, 111, 47),
        Color.FromRgb(26, 141, 139),
        Color.FromRgb(192, 90, 141),
        Color.FromRgb(80, 130, 90),
        Color.FromRgb(201, 141, 56),
        Color.FromRgb(126, 123, 180),
        Color.FromRgb(70, 160, 185),
        Color.FromRgb(170, 85, 85)
    }

    Private Function ColorPorTipoDado(d As Dado) As Brush
        If _vm Is Nothing OrElse _vm.Modelo Is Nothing Then Return BuscarBrush("BrushNoAplica")
        ' Índice estable: posición del TipoDado en el catálogo del contenedor.
        Dim idx = _vm.Modelo.TiposDado.FindIndex(
            Function(t) t.Nombre.Equals(d.NombreTipoDado, StringComparison.OrdinalIgnoreCase))
        If d.EsApoyoDirecto() Then
            idx = _vm.Modelo.TiposDado.Count + _vm.Modelo.TiposPilote.FindIndex(
                Function(t) t.Nombre.Equals(d.NombreTipoPila, StringComparison.OrdinalIgnoreCase))
        End If
        If idx < 0 Then Return BuscarBrush("BrushNoAplica")
        Return New SolidColorBrush(_paletaCategorias(idx Mod _paletaCategorias.Length))
    End Function

    Private Sub ApoyoShape_MouseEnter(sender As Object, e As MouseEventArgs)
        Dim shape = TryCast(sender, Shape)
        If shape Is Nothing OrElse LblInfoPlanta Is Nothing Then Return
        Dim d = TryCast(shape.Tag, Dado)
        If d Is Nothing Then Return

        Dim tipo = If(String.IsNullOrEmpty(d.SourceType), "—", d.SourceType)
        Dim dado = If(d.TieneCimentacion(), d.EtiquetaCimentacion(), "sin asignar")
        Dim fmt = Function(v As Double) If(v > 0, v.ToString("0.00"), "—")

        Dim giro = If(d.AnguloPlanta <> 0 OrElse d.AnguloColumna <> 0,
                      $"   θ dado {d.AnguloPlanta:0.#}° · θ col {d.AnguloColumna:0.#}°", "")
        Dim linea1 = $"{d.EtiquetaApoyos()} ({tipo})   {dado}{giro}   {PiloteVeredictoService.Estado(d)}" &
                     If(String.IsNullOrEmpty(d.MotivoPendiente), "", $" · falta: {d.MotivoPendiente}")
        Dim linea2 = $"Geot: comp {fmt(d.CD_Compresion)} · tracc {fmt(d.CD_Traccion)}      " &
                     $"Estr: comp {fmt(d.CD_Compresion_Estructural)} · tracc {fmt(d.CD_Traccion_Estructural)}" &
                     Environment.NewLine &
                     $"Lateral: V/pilote {d.Vu_Pilote_Max:0.0} kN · geot {fmt(d.CD_Lateral)} · φVn {fmt(d.CD_Cortante_Pilote)} · flexo {fmt(d.CD_FlexoCompresion)}      " &
                     If(d.Pilas IsNot Nothing AndAlso d.Pilas.Count > 0,
                        $"Pila: esf {fmt(d.CD_Pila_Esfuerzos)} · suelo {fmt(d.CD_Pila_Suelo)} · V {fmt(d.CD_Pila_Cortante)} · flexo {fmt(d.CD_Pila_Flexo)}      ", "") &
                     $"Mín. de todos {fmt(PiloteVeredictoService.PeorCD(d))} ({PiloteVeredictoService.Gobernante(d)})"

        ' Tercera línea opcional: distribución P_i para la combinación que
        ' gobierna compresión (muestra el análisis biaxial con tensor 2x2).
        Dim linea3 = ""
        Dim td = _vm.Modelo.BuscarTipoDado(d.NombreTipoDado)
        If td IsNot Nothing AndAlso td.Pilotes.Count > 0 AndAlso Not String.IsNullOrEmpty(d.Combo_Gob_Compresion) Then
            Dim combo = d.Combinaciones.FirstOrDefault(
                Function(c) c.LoadCase.Equals(d.Combo_Gob_Compresion, StringComparison.OrdinalIgnoreCase))
            If combo IsNot Nothing Then
                Dim fuerzas = PiloteService.FuerzasPilotesCombinacion(
                    d, td, combo, PiloteService.PesoEstabilizante(td, _vm.Modelo))
                If fuerzas.Length > 0 Then
                    Dim detalle = String.Join(" | ",
                        fuerzas.Select(Function(f, i) $"P{i + 1}={f:0} kN"))
                    linea3 = Environment.NewLine &
                             $"Combo {d.Combo_Gob_Compresion}: {detalle}"
                End If
            End If
        End If

        LblInfoPlanta.Text = linea1 & Environment.NewLine & linea2 & linea3
    End Sub

    ' ── Rotación de dados (menú contextual de la grilla de Apoyos) ──

    Private Function ApoyoSeleccionadoParaGiro() As DadoVM
        If GridApoyos IsNot Nothing Then GridApoyos.CommitEdit(DataGridEditingUnit.Row, True)
        Dim dvm = _vm.DadoSeleccionado
        If dvm Is Nothing Then
            MessageBox.Show("Selecciona primero un apoyo en la tabla.", "Rotación de dados",
                            MessageBoxButton.OK, MessageBoxImage.Information)
        End If
        Return dvm
    End Function

    Private Sub MnuGirarDado_Click(sender As Object, e As RoutedEventArgs)
        Dim dvm = ApoyoSeleccionadoParaGiro()
        If dvm Is Nothing Then Return
        Dim delta As Double
        If Double.TryParse(CStr(CType(sender, MenuItem).Tag), Globalization.NumberStyles.Any,
                           Globalization.CultureInfo.InvariantCulture, delta) Then
            _vm.GirarDado(dvm, delta)
        End If
    End Sub

    Private Sub MnuAlinearDado_Click(sender As Object, e As RoutedEventArgs)
        Dim dvm = ApoyoSeleccionadoParaGiro()
        If dvm Is Nothing Then Return
        _vm.AlinearDadoConColumna(dvm)
    End Sub

    Private Sub MnuAplicarGiroMismoTipo_Click(sender As Object, e As RoutedEventArgs)
        Dim dvm = ApoyoSeleccionadoParaGiro()
        If dvm Is Nothing Then Return
        If String.IsNullOrEmpty(dvm.NombreTipoDado) Then
            MessageBox.Show("El apoyo no tiene tipo de dado asignado.", "Rotación de dados",
                            MessageBoxButton.OK, MessageBoxImage.Information)
            Return
        End If
        Dim n = _vm.AplicarAnguloAMismoTipo(dvm)
        MessageBox.Show($"Se aplicó θ = {dvm.AnguloPlanta:0.#}° a {n} apoyo(s) con el dado '{dvm.NombreTipoDado}'.",
                        "Rotación de dados", MessageBoxButton.OK, MessageBoxImage.Information)
    End Sub

    Private Sub MnuLeerOrientacionColumnas_Click(sender As Object, e As RoutedEventArgs)
        Dim r = MessageBox.Show(
            "¿Reemplazar también los ángulos de columna escritos a mano?" & vbCrLf & vbCrLf &
            "Sí: todos se toman del módulo de Columnas." & vbCrLf &
            "No: solo se llenan los que están en 0°.",
            "Orientación de columnas", MessageBoxButton.YesNoCancel, MessageBoxImage.Question)
        If r = MessageBoxResult.Cancel Then Return
        Dim n = _vm.LeerOrientacionColumnas(soloVacios:=(r = MessageBoxResult.No))
        MessageBox.Show(If(n > 0,
                           $"Se actualizó la orientación de {n} columna(s).",
                           "No se encontraron columnas del módulo de Columnas en las coordenadas de los apoyos (o ya tenían ese ángulo)."),
                        "Orientación de columnas", MessageBoxButton.OK, MessageBoxImage.Information)
    End Sub

    ' ── Dado combinado (menú contextual de la grilla de Apoyos) ──

    Private Sub MnuAgruparApoyos_Click(sender As Object, e As RoutedEventArgs)
        If GridApoyos Is Nothing Then Return
        GridApoyos.CommitEdit(DataGridEditingUnit.Row, True)
        Dim sel = GridApoyos.SelectedItems.OfType(Of DadoVM)().ToList()
        If sel.Count < 2 Then
            MessageBox.Show("Selecciona dos o más apoyos (Ctrl+clic o Mayús+clic en la tabla).",
                            "Dado combinado", MessageBoxButton.OK, MessageBoxImage.Information)
            Return
        End If
        Dim principal = If(_vm.DadoSeleccionado IsNot Nothing AndAlso sel.Contains(_vm.DadoSeleccionado),
                           _vm.DadoSeleccionado, sel(0))
        AgruparConConfirmacion(principal, sel.Where(Function(x) x IsNot principal).ToList())
    End Sub

    ''' <summary>Confirma y agrupa (la usan la tabla de Apoyos y la planta).</summary>
    Private Function AgruparConConfirmacion(principal As DadoVM, otros As List(Of DadoVM)) As Boolean
        If principal Is Nothing OrElse otros Is Nothing OrElse otros.Count = 0 Then Return False
        Dim txt = $"Se agrupan en el dado de {principal.JointLabel}:" & vbCrLf &
                  String.Join(", ", otros.Select(Function(x) x.JointLabel)) & vbCrLf & vbCrLf &
                  $"El dado conserva el tipo ('{If(principal.Modelo.TieneCimentacion(), principal.Modelo.EtiquetaCimentacion(), "sin asignar")}'), " &
                  $"el giro y el punto de inserción de {principal.JointLabel}. La posición de los demás sale de sus coordenadas." & vbCrLf &
                  "Revisa que el polígono y los pilotes del tipo de dado cubran todas las columnas."
        If MessageBox.Show(txt, "Dado combinado", MessageBoxButton.OKCancel, MessageBoxImage.Question) <> MessageBoxResult.OK Then Return False
        _vm.AgruparApoyos(principal, otros)
        Return True
    End Function

    Private Sub MnuDesagruparApoyos_Click(sender As Object, e As RoutedEventArgs)
        Dim dvm = ApoyoSeleccionadoParaGiro()
        If dvm Is Nothing Then Return
        If Not dvm.EsCombinado Then
            MessageBox.Show("Este dado tiene un solo apoyo.", "Dado combinado",
                            MessageBoxButton.OK, MessageBoxImage.Information)
            Return
        End If
        _vm.DesagruparApoyos(dvm)
    End Sub

    Private Sub MnuSugerirGrupos_Click(sender As Object, e As RoutedEventArgs)
        Dim grupos = DadoCombinadoService.SugerirGrupos(_vm.Modelo)
        If grupos.Count = 0 Then
            MessageBox.Show("No se encontraron apoyos cuyos dados se toquen ni columnas a menos de 2 m.",
                            "Sugerir dados combinados", MessageBoxButton.OK, MessageBoxImage.Information)
            Return
        End If
        Dim lineas = grupos.Select(Function(g, i) $"{i + 1}. " & String.Join(" + ", g.Select(Function(d) d.EtiquetaApoyos())))
        Dim txt = $"Se encontraron {grupos.Count} posible(s) dado(s) combinado(s):" & vbCrLf & vbCrLf &
                  String.Join(vbCrLf, lineas.Take(25)) &
                  If(grupos.Count > 25, vbCrLf & $"… y {grupos.Count - 25} más", "") & vbCrLf & vbCrLf &
                  "¿Agruparlos todos? El primero de cada grupo queda como apoyo principal." & vbCrLf &
                  "(También puedes agruparlos uno a uno seleccionando las filas.)"
        If MessageBox.Show(txt, "Sugerir dados combinados", MessageBoxButton.YesNo, MessageBoxImage.Question) <> MessageBoxResult.Yes Then Return
        _vm.AplicarGrupos(grupos)
    End Sub

    ' ── Posición del dado respecto a sus apoyos ──────────────────

    Private Sub MnuCentrarDado_Click(sender As Object, e As RoutedEventArgs)
        Dim dvm = ApoyoSeleccionadoParaGiro()
        If dvm Is Nothing Then Return
        _vm.CentrarDadosEnApoyos({dvm.Modelo})
    End Sub

    Private Sub MnuPosicionTipo_Click(sender As Object, e As RoutedEventArgs)
        Dim dvm = ApoyoSeleccionadoParaGiro()
        If dvm Is Nothing Then Return
        _vm.UsarPosicionDelTipo({dvm.Modelo})
    End Sub

    Private Sub MnuPosicionDado_Click(sender As Object, e As RoutedEventArgs)
        Dim dvm = ApoyoSeleccionadoParaGiro()
        If dvm Is Nothing Then Return
        PedirPosicionDado(dvm.Modelo)
    End Sub

    ''' <summary>
    ''' Diálogo de posición exacta: el centroide de pilotes del dado en
    ''' coordenadas globales, o desplazado respecto al centroide de las columnas.
    ''' </summary>
    Private Sub PedirPosicionDado(d As Dado)
        If d Is Nothing Then Return
        Dim td = _vm.Modelo.BuscarTipoDado(d.NombreTipoDado)
        If td Is Nothing Then
            MessageBox.Show("El apoyo no tiene tipo de dado asignado.", "Posición del dado",
                            MessageBoxButton.OK, MessageBoxImage.Information)
            Return
        End If
        Dim ga = DadoCombinadoService.CentroideApoyosGlobal(d)
        Dim gd = DadoCombinadoService.CentroDadoGlobal(d, td)
        Dim inv = Globalization.CultureInfo.InvariantCulture
        Dim f = Function(v As Double) v.ToString("0.000", inv)

        Dim win As New Window With {
            .Title = $"Posición del dado — {d.EtiquetaApoyos()}", .Owner = Me,
            .SizeToContent = SizeToContent.WidthAndHeight, .ResizeMode = ResizeMode.NoResize,
            .WindowStartupLocation = WindowStartupLocation.CenterOwner, .ShowInTaskbar = False}
        Dim panel As New StackPanel With {.Margin = New Thickness(16)}
        panel.Children.Add(New TextBlock With {
            .TextWrapping = TextWrapping.Wrap, .MaxWidth = 420, .Margin = New Thickness(0, 0, 0, 10),
            .Text = "Ubicación del CENTROIDE DE PILOTES del dado, en coordenadas globales del modelo [m]. " &
                    "El giro se conserva y el dado gira alrededor de ese punto." & vbCrLf & vbCrLf &
                    $"Centroide de las columnas: X = {f(ga.X)}, Y = {f(ga.Y)}" & vbCrLf &
                    $"Posición actual del dado:  X = {f(gd.X)}, Y = {f(gd.Y)}"})
        Dim fila = Function(etq As String, valor As String) As TextBox
                       Dim g As New Grid With {.Margin = New Thickness(0, 3, 0, 3)}
                       g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(220)})
                       g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(120)})
                       g.Children.Add(New TextBlock With {.Text = etq, .VerticalAlignment = VerticalAlignment.Center})
                       Dim tb As New TextBox With {.Text = valor, .Padding = New Thickness(4, 2, 4, 2)}
                       Grid.SetColumn(tb, 1)
                       g.Children.Add(tb)
                       panel.Children.Add(g)
                       Return tb
                   End Function
        Dim tbX = fila("X del centroide de pilotes [m]", f(gd.X))
        Dim tbY = fila("Y del centroide de pilotes [m]", f(gd.Y))
        Dim tbDX = fila("ó desplazamiento ΔX desde las columnas [m]", f(gd.X - ga.X))
        Dim tbDY = fila("ó desplazamiento ΔY desde las columnas [m]", f(gd.Y - ga.Y))

        ' X/Y y ΔX/ΔY son la misma información: editar uno actualiza el otro.
        Dim sincronizando = False
        Dim enlazar = Sub(origen As TextBox, destino As TextBox, base As Double, signo As Double)
                          AddHandler origen.TextChanged,
                              Sub()
                                  If sincronizando Then Return
                                  Dim v As Double
                                  If Not LeerNumeroCaja(origen, v) Then Return
                                  sincronizando = True
                                  destino.Text = f(v + signo * base)
                                  sincronizando = False
                              End Sub
                      End Sub
        enlazar(tbX, tbDX, ga.X, -1) : enlazar(tbDX, tbX, ga.X, 1)
        enlazar(tbY, tbDY, ga.Y, -1) : enlazar(tbDY, tbY, ga.Y, 1)

        Dim botones As New StackPanel With {.Orientation = Orientation.Horizontal,
            .HorizontalAlignment = HorizontalAlignment.Right, .Margin = New Thickness(0, 12, 0, 0)}
        Dim bCentrar As New Button With {.Content = "Centrar en las columnas", .Padding = New Thickness(10, 4, 10, 4), .Margin = New Thickness(0, 0, 8, 0)}
        Dim bOk As New Button With {.Content = "Aceptar", .IsDefault = True, .Padding = New Thickness(14, 4, 14, 4), .Margin = New Thickness(0, 0, 8, 0)}
        Dim bCancel As New Button With {.Content = "Cancelar", .IsCancel = True, .Padding = New Thickness(14, 4, 14, 4)}
        AddHandler bCentrar.Click, Sub()
                                       tbX.Text = f(ga.X)
                                       tbY.Text = f(ga.Y)
                                   End Sub
        AddHandler bOk.Click, Sub() win.DialogResult = True
        botones.Children.Add(bCentrar) : botones.Children.Add(bOk) : botones.Children.Add(bCancel)
        panel.Children.Add(botones)
        win.Content = panel
        If win.ShowDialog() <> True Then Return

        Dim x As Double, y As Double
        If Not LeerNumeroCaja(tbX, x) OrElse Not LeerNumeroCaja(tbY, y) Then
            MessageBox.Show("Las coordenadas no son números válidos.", "Posición del dado",
                            MessageBoxButton.OK, MessageBoxImage.Warning)
            Return
        End If
        If Math.Abs(x - ga.X) < 0.0005 AndAlso Math.Abs(y - ga.Y) < 0.0005 Then
            _vm.CentrarDadosEnApoyos({d})
        Else
            _vm.PosicionarDado(d, x, y)
        End If
    End Sub

    ''' <summary>Número de una caja de texto (acepta coma o punto decimal).</summary>
    Private Shared Function LeerNumeroCaja(tb As TextBox, ByRef v As Double) As Boolean
        Return Double.TryParse(tb.Text.Replace(","c, "."c), Globalization.NumberStyles.Float,
                               Globalization.CultureInfo.InvariantCulture, v)
    End Function

    ' ── Planta: selección y menú contextual ──────────────────────

    Private Function TextoAyudaPlanta() As String
        Dim ayuda = "Clic: seleccionar · Ctrl+clic: varios · Arrastrar: recuadro (→ dentro, ← tocados) · Doble clic: detalle" & Environment.NewLine &
                    "Clic derecho en apoyo: girar / agrupar · Clic derecho + arrastrar: mover · Rueda: zoom · Ctrl+Z: deshacer"
        If _selPlanta.Count = 0 Then Return ayuda
        Return $"{_selPlanta.Count} apoyo(s) seleccionado(s): " &
               String.Join(", ", _selPlanta.Take(6).Select(Function(d) d.EtiquetaApoyos())) &
               If(_selPlanta.Count > 6, "…", "") & " · Esc: quitar selección" & Environment.NewLine & ayuda
    End Function

    ''' <summary>Resalta en la planta los apoyos seleccionados (sin redibujar todo).</summary>
    Private Sub PintarSeleccionPlanta()
        Dim brSel = BuscarBrush("BrushPiloteSelec")
        For Each kv In _formasPlanta
            Dim sh = kv.Value
            If _selPlanta.Contains(kv.Key) Then
                sh.Stroke = brSel
                sh.StrokeThickness = 3.5
            ElseIf TypeOf sh Is Polygon Then
                sh.Stroke = BuscarBrush("BrushDadoBorde")
                sh.StrokeThickness = 1.3
            Else
                sh.Stroke = Brushes.White
                sh.StrokeThickness = 2
            End If
        Next
        If LblInfoPlanta IsNot Nothing Then LblInfoPlanta.Text = TextoAyudaPlanta()
    End Sub

    Private Sub LimpiarSeleccionPlanta()
        If _selPlanta.Count = 0 Then Return
        _selPlanta.Clear()
        PintarSeleccionPlanta()
    End Sub

    ' ── Selección por recuadro (convención de CAD) ──────────────
    ' Arrastrar con el botón izquierdo desde el fondo:
    '   hacia la DERECHA  → ventana: solo los apoyos completamente dentro
    '   hacia la IZQUIERDA → captura: los que el recuadro toque
    ' Ctrl agrega a la selección. Un clic sin arrastrar en el fondo la quita.

    Private _enRecuadro As Boolean
    Private _recuadroMovio As Boolean
    Private _recuadroInicio As Point
    Private _recuadro As Rectangle

    ''' <summary>Clic en el fondo de la planta (no en un apoyo): empieza el recuadro.</summary>
    Private Sub CanvasPlanta_MouseLeftButtonDown(sender As Object, e As MouseButtonEventArgs)
        If e.Handled OrElse CanvasPlanta Is Nothing Then Return
        _enRecuadro = True
        _recuadroMovio = False
        _recuadroInicio = e.GetPosition(CanvasPlanta)
        CanvasPlanta.CaptureMouse()
    End Sub

    Private Sub ActualizarRecuadro(p As Point)
        If Not _recuadroMovio Then
            If Math.Abs(p.X - _recuadroInicio.X) + Math.Abs(p.Y - _recuadroInicio.Y) < 4 Then Return
            _recuadroMovio = True
            _recuadro = New Rectangle With {.StrokeThickness = 1, .IsHitTestVisible = False}
            CanvasPlanta.Children.Add(_recuadro)
        End If
        Dim haciaDerecha = p.X >= _recuadroInicio.X
        Dim br = BuscarBrush("BrushPiloteSelec")
        Dim colorBase = If(TypeOf br Is SolidColorBrush, DirectCast(br, SolidColorBrush).Color, Colors.DodgerBlue)
        _recuadro.Stroke = br
        _recuadro.StrokeDashArray = If(haciaDerecha, Nothing, New DoubleCollection({4, 3}))
        _recuadro.Fill = New SolidColorBrush(Color.FromArgb(If(haciaDerecha, CByte(40), CByte(25)),
                                                            colorBase.R, colorBase.G, colorBase.B))
        Canvas.SetLeft(_recuadro, Math.Min(p.X, _recuadroInicio.X))
        Canvas.SetTop(_recuadro, Math.Min(p.Y, _recuadroInicio.Y))
        _recuadro.Width = Math.Abs(p.X - _recuadroInicio.X)
        _recuadro.Height = Math.Abs(p.Y - _recuadroInicio.Y)
    End Sub

    Private Sub CanvasPlanta_MouseLeftButtonUp(sender As Object, e As MouseButtonEventArgs)
        If Not _enRecuadro Then Return
        _enRecuadro = False
        CanvasPlanta.ReleaseMouseCapture()
        Dim ctrl = (Keyboard.Modifiers And ModifierKeys.Control) <> 0
        If Not _recuadroMovio Then
            If Not ctrl Then LimpiarSeleccionPlanta()
            Return
        End If
        Dim p = e.GetPosition(CanvasPlanta)
        CanvasPlanta.Children.Remove(_recuadro)
        _recuadro = Nothing
        SeleccionarEnRecuadro(_recuadroInicio, p, ctrl)
        e.Handled = True
    End Sub

    ''' <summary>
    ''' Selecciona los apoyos de la planta dentro del recuadro a–b (coordenadas
    ''' del canvas). Ventana (b a la derecha de a): contenidos; captura: tocados.
    ''' </summary>
    Friend Sub SeleccionarEnRecuadro(a As Point, b As Point, agregar As Boolean)
        Dim r As New Rect(a, b)
        Dim ventana = b.X >= a.X
        If Not agregar Then _selPlanta.Clear()
        For Each kv In _formasPlanta
            Dim sh = kv.Value
            If sh.RenderSize.Width <= 0 AndAlso TypeOf sh IsNot Polygon Then Continue For
            Dim bounds As Rect
            Try
                bounds = sh.TransformToAncestor(CanvasPlanta).TransformBounds(VisualTreeHelper.GetDescendantBounds(sh))
            Catch ex As InvalidOperationException
                Continue For
            End Try
            If bounds.IsEmpty Then Continue For
            Dim dentro = If(ventana, r.Contains(bounds), r.IntersectsWith(bounds))
            If dentro Then _selPlanta.Add(kv.Key)
        Next
        PintarSeleccionPlanta()
    End Sub

    Private Sub OnEscapeSeleccionPlanta(sender As Object, e As KeyEventArgs)
        If e.Key <> System.Windows.Input.Key.Escape OrElse _selPlanta.Count = 0 Then Return
        If Not _vm.EsResultados Then Return
        LimpiarSeleccionPlanta()
        e.Handled = True
    End Sub

    ''' <summary>
    ''' Menú del clic derecho en la planta. Sobre un apoyo que no está en la
    ''' selección, la selección pasa a ser ese apoyo; sobre uno seleccionado,
    ''' actúa sobre toda la selección.
    ''' </summary>
    Private Sub MostrarMenuPlanta(dadoClic As Dado)
        If dadoClic IsNot Nothing AndAlso Not _selPlanta.Contains(dadoClic) Then
            _selPlanta.Clear()
            _selPlanta.Add(dadoClic)
            PintarSeleccionPlanta()
        End If
        Dim sel = _vm.Modelo.Dados.Where(Function(d) _selPlanta.Contains(d)).ToList()
        Dim n = sel.Count
        Dim cm As New ContextMenu With {.PlacementTarget = CanvasPlanta}
        Dim agregar = Sub(texto As String, accion As Action, habilitado As Boolean)
                          Dim mi As New MenuItem With {.Header = texto, .IsEnabled = habilitado}
                          AddHandler mi.Click, Sub(s2, e2) accion()
                          cm.Items.Add(mi)
                      End Sub

        If _vm.PuedeDeshacer Then
            agregar(_vm.TextoDeshacer & "   (Ctrl+Z)", Sub() DeshacerCambio(), True)
            cm.Items.Add(New Separator())
        End If
        If n = 0 Then
            agregar("Sugerir dados combinados…", Sub() MnuSugerirGrupos_Click(Nothing, Nothing), True)
            agregar("Ajustar vista", Sub() BtnAjustarVista_Click(Nothing, Nothing), True)
            cm.IsOpen = True
            Return
        End If

        Dim sufijo = If(n > 1, $"  ({n} apoyos)", "")
        Dim uno = If(n = 1, sel(0), Nothing)
        If uno IsNot Nothing Then
            agregar($"Ver detalle de {uno.EtiquetaApoyos()}", Sub() AbrirDetalleApoyo(uno), True)
            cm.Items.Add(New Separator())
        End If
        ' Cimentación: tipo de dado o pila directa, para toda la selección.
        Dim mCim As New MenuItem With {.Header = "Asignar cimentación" & sufijo}
        For Each opcion In _vm.OpcionesCimentacion
            Dim op = opcion
            Dim mi As New MenuItem With {.Header = New TextBlock With {.Text = op}}
            AddHandler mi.Click, Sub(s2, e2) _vm.AsignarCimentacion(sel, op)
            mCim.Items.Add(mi)
        Next
        mCim.IsEnabled = mCim.Items.Count > 0
        cm.Items.Add(mCim)
        cm.Items.Add(New Separator())
        agregar("Girar +90°" & sufijo, Sub() _vm.GirarDados(sel, 90), True)
        agregar("Girar −90°" & sufijo, Sub() _vm.GirarDados(sel, -90), True)
        agregar("Girar +15°" & sufijo, Sub() _vm.GirarDados(sel, 15), True)
        agregar("Girar −15°" & sufijo, Sub() _vm.GirarDados(sel, -15), True)
        agregar("Fijar ángulo del dado…" & sufijo, Sub() FijarAnguloPlanta(sel), True)
        agregar("Alinear dado con la columna" & sufijo, Sub() _vm.AlinearDadosConColumna(sel), True)
        cm.Items.Add(New Separator())
        agregar("Centrar dado en los apoyos" & sufijo, Sub() _vm.CentrarDadosEnApoyos(sel), True)
        agregar("Posición exacta del dado…", Sub() PedirPosicionDado(uno), uno IsNot Nothing)
        agregar("Usar la posición del tipo de dado" & sufijo, Sub() _vm.UsarPosicionDelTipo(sel), True)
        If uno IsNot Nothing Then
            agregar("Aplicar este giro a los apoyos con el mismo tipo de dado",
                    Sub()
                        Dim dvm = _vm.VMDe(uno)
                        If dvm Is Nothing Then Return
                        _vm.DadoSeleccionado = dvm
                        MnuAplicarGiroMismoTipo_Click(Nothing, Nothing)
                    End Sub, Not String.IsNullOrEmpty(uno.NombreTipoDado))
        End If

        cm.Items.Add(New Separator())
        Dim principal = If(dadoClic IsNot Nothing AndAlso sel.Contains(dadoClic), dadoClic, If(n > 0, sel(0), Nothing))
        agregar(If(n >= 2, $"Agrupar en un dado ({n} apoyos, principal {principal.JointLabel})",
                   "Agrupar en un dado (Ctrl+clic para elegir varios)"),
                Sub()
                    Dim pvm = _vm.VMDe(principal)
                    Dim otros = sel.Where(Function(d) d IsNot principal).Select(Function(d) _vm.VMDe(d)).
                                    Where(Function(x) x IsNot Nothing).ToList()
                    If AgruparConConfirmacion(pvm, otros) Then
                        _selPlanta.Clear()
                        _selPlanta.Add(principal)
                        DibujarPlanta()
                    End If
                End Sub, n >= 2)
        agregar("Desagrupar este dado",
                Sub()
                    _vm.DesagruparApoyos(_vm.VMDe(uno))
                    DibujarPlanta()
                End Sub, uno IsNot Nothing AndAlso uno.EsCombinado())
        agregar("Sugerir dados combinados…", Sub() MnuSugerirGrupos_Click(Nothing, Nothing), True)
        cm.Items.Add(New Separator())
        agregar("Quitar selección", Sub() LimpiarSeleccionPlanta(), True)
        cm.IsOpen = True
    End Sub

    Private Sub FijarAnguloPlanta(sel As List(Of Dado))
        If sel Is Nothing OrElse sel.Count = 0 Then Return
        Dim actual = sel(0).AnguloPlanta.ToString("0.##", Globalization.CultureInfo.InvariantCulture)
        Dim txt = Microsoft.VisualBasic.Interaction.InputBox(
            $"Ángulo del dado en planta [°], antihorario desde X global ({sel.Count} apoyo(s)):",
            "Fijar ángulo del dado", actual)
        If String.IsNullOrWhiteSpace(txt) Then Return
        Dim ang As Double
        If Not Double.TryParse(txt.Replace(","c, "."c), Globalization.NumberStyles.Float,
                               Globalization.CultureInfo.InvariantCulture, ang) Then
            MessageBox.Show($"'{txt}' no es un ángulo válido.", "Fijar ángulo del dado",
                            MessageBoxButton.OK, MessageBoxImage.Warning)
            Return
        End If
        _vm.FijarAnguloDados(sel, ang)
    End Sub

    Private Sub ApoyoShape_MouseLeave(sender As Object, e As MouseEventArgs)
        If LblInfoPlanta IsNot Nothing Then
            LblInfoPlanta.Text = TextoAyudaPlanta()
        End If
    End Sub

    Private Sub ApoyoShape_MouseLeftButtonDown(sender As Object, e As MouseButtonEventArgs)
        Dim shape = TryCast(sender, Shape)
        If shape Is Nothing Then Return
        Dim d = TryCast(shape.Tag, Dado)
        If d Is Nothing Then Return
        e.Handled = True
        If e.ClickCount >= 2 Then
            AbrirDetalleApoyo(d)
            Return
        End If
        If (Keyboard.Modifiers And ModifierKeys.Control) <> 0 Then
            If Not _selPlanta.Remove(d) Then _selPlanta.Add(d)
        Else
            _selPlanta.Clear()
            _selPlanta.Add(d)
        End If
        PintarSeleccionPlanta()
    End Sub

    ''' <summary>
    ''' Selección en la tabla Top-10: pinta un halo naranja alrededor del
    ''' apoyo correspondiente en la planta. Doble clic sobre la fila abre el
    ''' detalle, igual que clicar el apoyo directamente.
    ''' </summary>
    Private Sub GridTop10_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        Dim grid = TryCast(sender, DataGrid)
        If grid Is Nothing Then Return
        Dim dvm = TryCast(grid.SelectedItem, DadoVM)
        If dvm Is Nothing Then
            _dadoResaltado = Nothing
        Else
            _dadoResaltado = dvm.Modelo
        End If
        DibujarPlanta()
    End Sub

    Private Sub GridTop10_MouseDoubleClick(sender As Object, e As MouseButtonEventArgs)
        Dim grid = TryCast(sender, DataGrid)
        If grid Is Nothing Then Return
        Dim dvm = TryCast(grid.SelectedItem, DadoVM)
        If dvm Is Nothing OrElse dvm.Modelo Is Nothing Then Return
        AbrirDetalleApoyo(dvm.Modelo)
        e.Handled = True
    End Sub

    Private Sub AbrirDetalleApoyo(d As Dado)
        Try
            Dim detalle As New DadoDetalleWindow(d, _vm.Modelo)
            detalle.Owner = Me
            detalle.ShowDialog()
        Catch ex As Exception
            System.Windows.MessageBox.Show(
                "No se pudo abrir el detalle: " & ex.Message,
                "Detalle de apoyo", System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error)
        End Try
    End Sub

End Class
