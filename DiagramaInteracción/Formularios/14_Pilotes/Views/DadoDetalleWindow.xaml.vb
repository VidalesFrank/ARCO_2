Imports System.Data
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Media3D
Imports System.Windows.Shapes
Imports HelixToolkit.Wpf

''' <summary>
''' Ventana modal de detalle de un apoyo. Muestra mini-planta del dado con
''' pilotes numerados y coloreados por su propio C/D, matriz de fuerzas
''' pilote×combinación, y resumen por pilote individual.
''' </summary>
Partial Public Class DadoDetalleWindow
    Inherits Window

    Private ReadOnly _vm As DadoDetalleVM

    Public Sub New(dado As Dado, contenedor As cPilotes)
        InitializeComponent()
        _vm = New DadoDetalleVM(dado, contenedor)
        DataContext = _vm

        ' La matriz es un DataTable con columnas dinámicas. Binding manual.
        GridMatriz.ItemsSource = _vm.MatrizCombinaciones.DefaultView

        ' Grid de flexo-compresión por pilote (solo si el dado es flexible).
        If GridFlexoComp IsNot Nothing Then
            GridFlexoComp.ItemsSource = ConstruirFilasFlexoComp()
        End If

        AddHandler Loaded, Sub(s, e)
                               DibujarDado()
                               DibujarSTM()
                               DibujarDIPilote()
                               DibujarEscena3D()
                           End Sub
    End Sub

    Private Sub CanvasDIPilote_SizeChanged(sender As Object, e As SizeChangedEventArgs)
        DibujarDIPilote()
    End Sub

    Private Sub CbPiloteDI_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        ' El VM ya invalidó DIPilote/DemandasDI; redibujamos.
        DibujarDIPilote()
    End Sub

    ''' <summary>
    ''' Dibuja el diagrama de interacción nominal φPn-φMn del pilote circular
    ''' (polilínea cerrada de un lado del eje M, espejado al otro lado porque
    ''' la sección circular es simétrica), con los puntos (Pu, |M|) por
    ''' combinación encima. Diagnóstico visual del "¿trabaja por P o también
    ''' flexiona?": dado rígido → puntos sobre el eje P; flexible → separados.
    ''' </summary>
    Private Sub DibujarDIPilote()
        If CanvasDIPilote Is Nothing OrElse _vm Is Nothing Then Return
        CanvasDIPilote.Children.Clear()

        Dim di = _vm.DIPilote
        Dim demandas = _vm.DemandasDI
        Dim w = CanvasDIPilote.ActualWidth, h = CanvasDIPilote.ActualHeight
        If w < 80 OrElse h < 80 Then Return

        If di Is Nothing OrElse di.PhiMn.Count = 0 OrElse di.PhiPn.Count = 0 Then
            Dim lbl As New TextBlock With {
                .Text = "Diagrama no disponible (TipoPilote sin fc/fy/barras).",
                .Foreground = BuscarBrush("BrushTextoSecundario"),
                .FontSize = 13
            }
            lbl.Measure(New Size(Double.PositiveInfinity, Double.PositiveInfinity))
            Canvas.SetLeft(lbl, (w - lbl.DesiredSize.Width) * 0.5)
            Canvas.SetTop(lbl, (h - lbl.DesiredSize.Height) * 0.5)
            CanvasDIPilote.Children.Add(lbl)
            Return
        End If

        ' Extents. El DI está en unidades (kN, kN·m). El M siempre positivo
        ' (lo espejamos al dibujar), P puede ir de Pmin (−) a P0 (+).
        Dim pMax As Double = di.PhiPn.DefaultIfEmpty(CSng(0)).Max()
        Dim pMin As Double = Math.Min(0, di.PhiPn.DefaultIfEmpty(CSng(0)).Min())
        Dim mMax As Double = di.PhiMn.DefaultIfEmpty(CSng(0)).Max()
        If demandas IsNot Nothing Then
            For Each d In demandas
                If d.Pu_kN > pMax Then pMax = d.Pu_kN
                If d.Pu_kN < pMin Then pMin = d.Pu_kN
                If d.Mu_kNm > mMax Then mMax = d.Mu_kNm
            Next
        End If
        If mMax <= 0 Then mMax = 1
        Dim mMin = -mMax * 0.05
        Dim mFull = mMax * 1.1
        Dim pFull_hi = pMax * 1.1
        Dim pFull_lo = pMin - Math.Abs(pMax) * 0.05

        Dim margen As Double = 60
        Dim escM = (w - 2 * margen) / (mFull - mMin)
        Dim escP = (h - 2 * margen) / (pFull_hi - pFull_lo)
        Dim mX = Function(m As Double) margen + (m - mMin) * escM
        Dim mY = Function(p As Double) h - margen - (p - pFull_lo) * escP

        Dim brushEje = BuscarBrush("BrushTextoSecundario")
        Dim brushDI = New SolidColorBrush(Color.FromRgb(64, 108, 170))
        Dim brushPuntoOK = New SolidColorBrush(Color.FromRgb(45, 155, 85))
        Dim brushPuntoNo = New SolidColorBrush(Color.FromRgb(200, 60, 60))

        ' Ejes
        CanvasDIPilote.Children.Add(New Line With {
            .X1 = mX(0), .Y1 = margen * 0.5, .X2 = mX(0), .Y2 = h - margen * 0.5,
            .Stroke = brushEje, .StrokeThickness = 1
        })
        CanvasDIPilote.Children.Add(New Line With {
            .X1 = margen * 0.5, .Y1 = mY(0), .X2 = w - margen * 0.5, .Y2 = mY(0),
            .Stroke = brushEje, .StrokeThickness = 1
        })

        ' Polilínea φPn-φMn: lado M ≥ 0 y su espejo en M ≤ 0 (la sección
        ' circular es simétrica por rotación → mismo diagrama en ambos sentidos
        ' de M). Cerramos la polilínea como polígono para rellenar la envolvente.
        Dim ptsPos As New PointCollection()
        Dim ptsNeg As New PointCollection()
        For i = 0 To di.PhiMn.Count - 1
            ptsPos.Add(New Point(mX(di.PhiMn(i)), mY(di.PhiPn(i))))
            ptsNeg.Add(New Point(mX(-di.PhiMn(i)), mY(di.PhiPn(i))))
        Next
        ' Polígono cerrado: sube por el lado + y baja por el espejo invertido.
        Dim ptsEnvolvente As New PointCollection()
        For Each p In ptsPos
            ptsEnvolvente.Add(p)
        Next
        For i = ptsNeg.Count - 1 To 0 Step -1
            ptsEnvolvente.Add(ptsNeg(i))
        Next
        CanvasDIPilote.Children.Add(New System.Windows.Shapes.Polygon With {
            .Points = ptsEnvolvente,
            .Stroke = brushDI,
            .StrokeThickness = 2,
            .StrokeLineJoin = PenLineJoin.Round,
            .Fill = New SolidColorBrush(Color.FromArgb(28, 64, 108, 170))
        })

        ' Puntos de demanda. Verde si |M| ≤ φMn(Pu) interpolado; rojo en caso contrario.
        If demandas IsNot Nothing Then
            For Each d In demandas
                ' Interpolación φMn(Pu)
                Dim phiMnPu As Double = 0
                Dim p = d.Pu_kN
                If di.PhiPn.Count >= 2 Then
                    For k = 0 To di.PhiPn.Count - 2
                        Dim p1 = di.PhiPn(k), p2 = di.PhiPn(k + 1)
                        If (p1 - p) * (p2 - p) <= 0 Then
                            Dim dp = p2 - p1
                            Dim t = If(Math.Abs(dp) < 1.0E-6, 0.0, (p - p1) / dp)
                            phiMnPu = di.PhiMn(k) + t * (di.PhiMn(k + 1) - di.PhiMn(k))
                            Exit For
                        End If
                    Next
                End If
                Dim dentro = (phiMnPu > 0 AndAlso d.Mu_kNm <= phiMnPu * 1.001)
                Dim col = If(dentro, brushPuntoOK, brushPuntoNo)
                Dim el As New Ellipse With {
                    .Width = 9, .Height = 9,
                    .Fill = col, .Stroke = Brushes.White, .StrokeThickness = 1.5,
                    .ToolTip = $"{d.Combo} · Pu {d.Pu_kN:0.#} kN · |M| {d.Mu_kNm:0.0} kN·m"
                }
                Canvas.SetLeft(el, mX(d.Mu_kNm) - 4.5)
                Canvas.SetTop(el, mY(d.Pu_kN) - 4.5)
                CanvasDIPilote.Children.Add(el)
            Next
        End If

        ' Etiquetas de ejes
        Dim lblM As New TextBlock With {
            .Text = "φMn [kN·m]", .Foreground = brushEje, .FontSize = 11
        }
        lblM.Measure(New Size(Double.PositiveInfinity, Double.PositiveInfinity))
        Canvas.SetLeft(lblM, w - lblM.DesiredSize.Width - margen * 0.5)
        Canvas.SetTop(lblM, mY(0) + 4)
        CanvasDIPilote.Children.Add(lblM)

        Dim lblP As New TextBlock With {
            .Text = "φPn [kN]", .Foreground = brushEje, .FontSize = 11
        }
        Canvas.SetLeft(lblP, mX(0) + 6)
        Canvas.SetTop(lblP, margen * 0.3)
        CanvasDIPilote.Children.Add(lblP)

        ' Marca P0 y Pmin
        Dim tickP0 As New TextBlock With {
            .Text = $"φP0 = {di.PhiP0:0.#} kN",
            .Foreground = brushDI, .FontSize = 10
        }
        Canvas.SetLeft(tickP0, mX(0) + 8)
        Canvas.SetTop(tickP0, mY(di.PhiP0) - 14)
        CanvasDIPilote.Children.Add(tickP0)
    End Sub

    ''' <summary>
    ''' Combina ResumenPilote (Pu_max por pilote) con PilotePosicion
    ''' (M_Residual_X/Y, CD_FlexoCompresion) para la tabla del tab de chequeos.
    ''' </summary>
    Private Function ConstruirFilasFlexoComp() As List(Of Object)
        Dim filas As New List(Of Object)
        If _vm?.TipoDado Is Nothing Then Return filas
        Dim td = _vm.TipoDado
        ' Se recalcula para ESTE dado (antes se leía del tipo, compartido).
        Dim rF = DadoChequeosService.EvaluarFlexoPilotes(_vm.Modelo, td, _vm.Resultado, _vm.Contenedor)
        For i = 0 To td.Pilotes.Count - 1
            Dim pp = td.Pilotes(i)
            Dim rp = If(i < _vm.ResumenPorPilote.Count, _vm.ResumenPorPilote(i), Nothing)
            Dim puMax As Double = If(rp IsNot Nothing, rp.Pu_Max, 0)
            filas.Add(New With {
                .Numero = i + 1,
                .X_Local = pp.X_Local,
                .Y_Local = pp.Y_Local,
                .Pu_Max = puMax,
                .M_Residual_X_Pilote = rF.M_X_Pilote,
                .M_Residual_Y_Pilote = rF.M_Y_Pilote,
                .CD_FlexoCompresion_Pilote = If(i < rF.CD_Pilote.Length, rF.CD_Pilote(i), 0)
            })
        Next
        Return filas
    End Function

    ''' <summary>
    ''' Handler del botón "Ver flexo-compresión por pilote" en la pestaña Chequeos.
    ''' Hace scroll a la tabla de C/D por pilote (que está más abajo en la misma pestaña).
    ''' </summary>
    Private Sub BtnVerFlexoComp_Click(sender As Object, e As RoutedEventArgs)
        If GridFlexoComp IsNot Nothing Then
            GridFlexoComp.Focus()
            GridFlexoComp.BringIntoView()
        End If
    End Sub

    Private Sub Chk3D_Toggle(sender As Object, e As RoutedEventArgs)
        DibujarEscena3D()
    End Sub

    Private Sub Btn3D_AjustarVista_Click(sender As Object, e As RoutedEventArgs)
        If Viewport3D IsNot Nothing Then Viewport3D.ZoomExtents(500)
    End Sub

    Private Sub BtnCerrar_Click(sender As Object, e As RoutedEventArgs)
        Close()
    End Sub

    Private Sub CanvasDado_SizeChanged(sender As Object, e As SizeChangedEventArgs)
        DibujarDado()
    End Sub

    Private Sub CanvasSTM_SizeChanged(sender As Object, e As SizeChangedEventArgs)
        DibujarSTM()
    End Sub

    ''' <summary>
    ''' Dibuja el polígono del dado con los pilotes numerados dentro. Cada
    ''' pilote se colorea por su propio C/D (peor entre comp y tracc) para
    ''' que el usuario identifique visualmente los pilotes gobernantes.
    ''' Se centra y escala automáticamente al tamaño del canvas.
    ''' </summary>
    Private Sub DibujarDado()
        If CanvasDado Is Nothing OrElse _vm Is Nothing Then Return
        CanvasDado.Children.Clear()

        Dim td = _vm.TipoDado
        If td Is Nothing Then
            Dim lbl As New TextBlock With {
                .Text = "El apoyo no tiene dado asignado.",
                .Foreground = BuscarBrush("BrushTextoSecundario"),
                .FontSize = 13
            }
            lbl.Measure(New Size(Double.PositiveInfinity, Double.PositiveInfinity))
            Canvas.SetLeft(lbl, (CanvasDado.ActualWidth - lbl.DesiredSize.Width) * 0.5)
            Canvas.SetTop(lbl, (CanvasDado.ActualHeight - lbl.DesiredSize.Height) * 0.5)
            CanvasDado.Children.Add(lbl)
            Return
        End If

        Dim w = CanvasDado.ActualWidth, h = CanvasDado.ActualHeight
        If w < 50 OrElse h < 50 Then Return

        ' Extents en coords locales del dado
        Dim poli = td.Poligono
        If poli Is Nothing OrElse poli.Count < 3 Then Return
        Dim xs = poli.Select(Function(p) p.X)
        Dim ys = poli.Select(Function(p) p.Y)
        Dim minX = xs.Min(), maxX = xs.Max()
        Dim minY = ys.Min(), maxY = ys.Max()
        Dim spanX = Math.Max(0.1, maxX - minX)
        Dim spanY = Math.Max(0.1, maxY - minY)

        Dim margen As Double = 0.15
        Dim escX = w / (spanX * (1 + 2 * margen))
        Dim escY = h / (spanY * (1 + 2 * margen))
        Dim escala = Math.Min(escX, escY)
        Dim midX = (minX + maxX) * 0.5
        Dim midY = (minY + maxY) * 0.5

        Dim mX = Function(xm As Double) (xm - midX) * escala + w * 0.5
        Dim mY = Function(ym As Double) -(ym - midY) * escala + h * 0.5

        ' Grid cada 0.5 m
        Dim brushGrid = BuscarBrush("BrushCanvasGrid")
        Dim xs0 = Math.Floor(minX * 2) / 2
        Dim xs1 = Math.Ceiling(maxX * 2) / 2
        Dim ys0 = Math.Floor(minY * 2) / 2
        Dim ys1 = Math.Ceiling(maxY * 2) / 2
        Dim g = xs0
        Do While g <= xs1
            Dim px = mX(g)
            CanvasDado.Children.Add(New Line With {
                .X1 = px, .X2 = px, .Y1 = 0, .Y2 = h,
                .Stroke = brushGrid, .StrokeThickness = 0.5,
                .StrokeDashArray = New DoubleCollection({2, 3})
            })
            g += 0.5
        Loop
        g = ys0
        Do While g <= ys1
            Dim py = mY(g)
            CanvasDado.Children.Add(New Line With {
                .X1 = 0, .X2 = w, .Y1 = py, .Y2 = py,
                .Stroke = brushGrid, .StrokeThickness = 0.5,
                .StrokeDashArray = New DoubleCollection({2, 3})
            })
            g += 0.5
        Loop

        ' Polígono del dado
        Dim pts As New PointCollection()
        For Each v In poli
            pts.Add(New Point(mX(v.X), mY(v.Y)))
        Next
        CanvasDado.Children.Add(New System.Windows.Shapes.Polygon With {
            .Points = pts,
            .Fill = BuscarBrush("BrushDadoRelleno"),
            .Stroke = BuscarBrush("BrushDadoBorde"),
            .StrokeThickness = 2,
            .StrokeLineJoin = PenLineJoin.Round,
            .Opacity = 0.9
        })

        ' Columnas: cada una en su posición, girada θcol − θdado respecto al
        ' dado (en el dado combinado, todas las que cargan el dado).
        For Each pc In DadoCombinadoService.PuntosDeCarga(_vm.Modelo, td)
            If pc.LadoX <= 0 OrElse pc.LadoY <= 0 Then Continue For
            Dim angRel = pc.AnguloRel * Math.PI / 180.0
            Dim csC = Math.Cos(angRel), snC = Math.Sin(angRel)
            Dim hx = pc.LadoX * 0.5, hy = pc.LadoY * 0.5
            Dim esq = {New Point(-hx, -hy), New Point(hx, -hy), New Point(hx, hy), New Point(-hx, hy)}
            Dim ptsCol As New PointCollection()
            For Each q In esq
                ptsCol.Add(New Point(mX(pc.X + q.X * csC - q.Y * snC),
                                     mY(pc.Y + q.X * snC + q.Y * csC)))
            Next
            CanvasDado.Children.Add(New System.Windows.Shapes.Polygon With {
                .Points = ptsCol,
                .Fill = New SolidColorBrush(Color.FromArgb(90, 60, 60, 60)),
                .Stroke = New SolidColorBrush(Color.FromRgb(60, 60, 60)),
                .StrokeThickness = 1.8,
                .IsHitTestVisible = False
            })
            If _vm.Modelo.EsCombinado() Then
                Dim lblCol As New TextBlock With {
                    .Text = pc.Etiqueta, .FontSize = 10.5, .FontWeight = FontWeights.SemiBold,
                    .Foreground = BuscarBrush("BrushTextoPrincipal"), .IsHitTestVisible = False}
                lblCol.Measure(New Size(Double.PositiveInfinity, Double.PositiveInfinity))
                Canvas.SetLeft(lblCol, mX(pc.X) - lblCol.DesiredSize.Width * 0.5)
                Canvas.SetTop(lblCol, mY(pc.Y) - lblCol.DesiredSize.Height * 0.5)
                CanvasDado.Children.Add(lblCol)
            End If
        Next

        ' Rótulo de giro + ejes locales (abajo a la izquierda)
        Dim ax0 = 18.0, ay0 = h - 18.0, largoEje = 34.0
        Dim brEje = BuscarBrush("BrushTextoSecundario")
        CanvasDado.Children.Add(New Line With {.X1 = ax0, .Y1 = ay0, .X2 = ax0 + largoEje, .Y2 = ay0,
                                               .Stroke = brEje, .StrokeThickness = 1.5})
        CanvasDado.Children.Add(New Line With {.X1 = ax0, .Y1 = ay0, .X2 = ax0, .Y2 = ay0 - largoEje,
                                               .Stroke = brEje, .StrokeThickness = 1.5})
        Dim lblEjes As New TextBlock With {
            .Text = $"x'   (ejes del dado)   θ dado = {_vm.Modelo.AnguloPlanta:0.#}° · θ col = {_vm.Modelo.AnguloColumna:0.#}°",
            .FontSize = 11, .Foreground = brEje, .IsHitTestVisible = False
        }
        Canvas.SetLeft(lblEjes, ax0 + largoEje + 4)
        Canvas.SetTop(lblEjes, ay0 - 8)
        CanvasDado.Children.Add(lblEjes)
        Dim lblY As New TextBlock With {.Text = "y'", .FontSize = 11, .Foreground = brEje, .IsHitTestVisible = False}
        Canvas.SetLeft(lblY, ax0 - 4)
        Canvas.SetTop(lblY, ay0 - largoEje - 16)
        CanvasDado.Children.Add(lblY)

        ' Índice por número → resultado de punzonamiento (0 si no aplica).
        ' Halo coloreado alrededor de los pilotes con punzonamiento independiente
        ' (perímetro no solapa con la columna). El pilote crítico lleva doble halo.
        Dim punzPorIndice As New Dictionary(Of Integer, DadoChequeosService.ResultadoPunzonamientoPilote)
        If _vm.PunzPilotes IsNot Nothing Then
            For Each pr In _vm.PunzPilotes.PorPilote
                punzPorIndice(pr.Numero - 1) = pr
            Next
        End If
        Dim idxCriticoPunz As Integer = If(_vm.PunzPilotes Is Nothing, 0,
                                           _vm.PunzPilotes.Pilote_Critico) - 1

        ' Pilotes numerados, coloreados por peor C/D individual
        For i = 0 To td.Pilotes.Count - 1
            Dim pp = td.Pilotes(i)
            Dim tp = _vm.Contenedor?.BuscarTipoPilote(pp.NombreTipoPilote)
            Dim radioM = If(tp IsNot Nothing, tp.Diametro * 0.5, 0.15)
            Dim radioPx = Math.Max(10, radioM * escala)

            Dim colorPilote = BuscarBrush("BrushPiloteRelleno")
            If _vm.Resultado.PorPilote.Count > i Then
                colorPilote = ColorPorCD(_vm.Resultado.PorPilote(i))
            End If

            Dim px = mX(pp.X_Local), py = mY(pp.Y_Local)

            ' Halo de punzonamiento: anillo externo si el chequeo aplica (CD > 0).
            ' Color por nivel; el pilote crítico se dobla el grosor.
            If punzPorIndice.ContainsKey(i) AndAlso punzPorIndice(i).CD > 0 Then
                Dim prPunz = punzPorIndice(i)
                Dim radioHaloPx = radioPx + Math.Max(6, radioPx * 0.5)
                Dim grosorHalo = If(i = idxCriticoPunz, 5.0, 3.0)
                Dim colorHalo = ColorPorCDPunz(prPunz.CD)
                Dim halo As New Ellipse With {
                    .Width = radioHaloPx * 2, .Height = radioHaloPx * 2,
                    .Fill = Brushes.Transparent,
                    .Stroke = colorHalo, .StrokeThickness = grosorHalo,
                    .IsHitTestVisible = True,
                    .ToolTip = $"Punzonamiento P{prPunz.Numero}: φVc = {prPunz.PhiVc_kN:0} kN · " &
                               $"Pu = {prPunz.Pu_Max_kN:0} kN · C/D = {prPunz.CD:0.00}"
                }
                Canvas.SetLeft(halo, px - radioHaloPx)
                Canvas.SetTop(halo, py - radioHaloPx)
                CanvasDado.Children.Add(halo)
            End If

            Dim el As New Ellipse With {
                .Width = radioPx * 2, .Height = radioPx * 2,
                .Fill = colorPilote,
                .Stroke = Brushes.White, .StrokeThickness = 2.5
            }
            Canvas.SetLeft(el, px - radioPx)
            Canvas.SetTop(el, py - radioPx)
            CanvasDado.Children.Add(el)

            Dim lbl As New TextBlock With {
                .Text = $"P{i + 1}",
                .FontSize = Math.Max(11, Math.Min(16, radioPx * 0.9)),
                .FontFamily = New FontFamily("Segoe UI Semibold"),
                .Foreground = Brushes.White,
                .IsHitTestVisible = False
            }
            lbl.Measure(New Size(Double.PositiveInfinity, Double.PositiveInfinity))
            Canvas.SetLeft(lbl, px - lbl.DesiredSize.Width * 0.5)
            Canvas.SetTop(lbl, py - lbl.DesiredSize.Height * 0.5)
            CanvasDado.Children.Add(lbl)
        Next

        ' Centroide del grupo
        If td.Pilotes.Count > 0 Then
            Dim cx = td.Pilotes.Average(Function(p) p.X_Local)
            Dim cy = td.Pilotes.Average(Function(p) p.Y_Local)
            Dim px = mX(cx), py = mY(cy)
            Dim brush = BuscarBrush("BrushCentroideGrupo")
            CanvasDado.Children.Add(New Line With {
                .X1 = px - 10, .X2 = px + 10, .Y1 = py, .Y2 = py,
                .Stroke = brush, .StrokeThickness = 2.5
            })
            CanvasDado.Children.Add(New Line With {
                .X1 = px, .X2 = px, .Y1 = py - 10, .Y2 = py + 10,
                .Stroke = brush, .StrokeThickness = 2.5
            })
        End If
    End Sub

    Private Function ColorPorCD(rp As PiloteService.ResumenPilote) As Brush
        Dim umbral = 0.9
        If String.IsNullOrEmpty(rp.Combo_Max) AndAlso rp.CD_Compresion <= 0 AndAlso rp.CD_Traccion <= 0 Then
            Return BuscarBrush("BrushNoAplica")
        End If
        If (rp.CD_Compresion > 0 AndAlso rp.CD_Compresion < umbral) OrElse
           (rp.CD_Traccion > 0 AndAlso rp.CD_Traccion < umbral) Then
            Return BuscarBrush("BrushNoCumple")
        End If
        If (rp.CD_Compresion > 0 AndAlso rp.CD_Compresion < 1.0) OrElse
           (rp.CD_Traccion > 0 AndAlso rp.CD_Traccion < 1.0) Then
            Return BuscarBrush("BrushAdvertencia")
        End If
        Return BuscarBrush("BrushCumple")
    End Function

    ''' <summary>Color del halo de punzonamiento (semáforo mismo umbral C/D 0.9).</summary>
    Private Function ColorPorCDPunz(cd As Double) As Brush
        If cd <= 0 Then Return BuscarBrush("BrushNoAplica")
        If cd < 0.9 Then Return BuscarBrush("BrushNoCumple")
        If cd < 1.0 Then Return BuscarBrush("BrushAdvertencia")
        Return BuscarBrush("BrushCumple")
    End Function

    Private Function BuscarBrush(key As String) As Brush
        If Application.Current IsNot Nothing AndAlso Application.Current.Resources.Contains(key) Then
            Return CType(Application.Current.Resources(key), Brush)
        End If
        If Resources.Contains(key) Then Return CType(Resources(key), Brush)
        Return Brushes.Gray
    End Function

    ''' <summary>
    ''' Dibuja la elevación del modelo STM: silueta del dado + columna arriba,
    ''' puntales desde el nodo superior hasta cada pilote (líneas rojas con
    ''' grosor proporcional a la fuerza y coloreadas por C/D cuando no cumple),
    ''' tensores horizontales inferiores (líneas azules), nodos como esferas
    ''' y etiquetas con la fuerza de cada puntal y el ángulo.
    '''
    ''' Proyección: pilotes al eje X local (los que están "detrás" se solapan).
    ''' Para dados con pilotes en 2D se ve igual que si estuvieran en línea —
    ''' la vista 3D real llega en la Fase 7.
    ''' </summary>
    Private Sub DibujarSTM()
        If CanvasSTM Is Nothing OrElse _vm Is Nothing Then Return
        CanvasSTM.Children.Clear()

        Dim td = _vm.TipoDado
        Dim stm = _vm.STM
        If td Is Nothing OrElse stm Is Nothing OrElse stm.Modelo Is Nothing OrElse
           stm.Modelo.NodoSuperior Is Nothing Then
            Dim lbl As New TextBlock With {
                .Text = "Sin modelo STM disponible.",
                .Foreground = BuscarBrush("BrushTextoSecundario"),
                .FontSize = 13
            }
            lbl.Measure(New Size(Double.PositiveInfinity, Double.PositiveInfinity))
            Canvas.SetLeft(lbl, (CanvasSTM.ActualWidth - lbl.DesiredSize.Width) * 0.5)
            Canvas.SetTop(lbl, (CanvasSTM.ActualHeight - lbl.DesiredSize.Height) * 0.5)
            CanvasSTM.Children.Add(lbl)
            Return
        End If

        Dim w = CanvasSTM.ActualWidth, h = CanvasSTM.ActualHeight
        If w < 50 OrElse h < 50 Then Return

        ' Extents en el plano XZ.
        Dim xs = td.Poligono.Select(Function(p) p.X)
        Dim minX = xs.Min(), maxX = xs.Max()
        Dim minZ = 0.0
        Dim maxZ = td.Espesor + Math.Max(0.6, td.Espesor * 0.6)   ' columna arriba
        Dim spanX = Math.Max(0.1, maxX - minX)
        Dim spanZ = Math.Max(0.1, maxZ - minZ)
        Dim margen As Double = 0.18
        Dim escX = w / (spanX * (1 + 2 * margen))
        Dim escZ = h / (spanZ * (1 + 2 * margen))
        Dim escala = Math.Min(escX, escZ)
        Dim midX = (minX + maxX) * 0.5
        Dim midZ = (minZ + maxZ) * 0.5
        Dim mX = Function(xm As Double) (xm - midX) * escala + w * 0.5
        Dim mZ = Function(zm As Double) -(zm - midZ) * escala + h * 0.5

        ' Silueta del dado (rectángulo en elevación: minX..maxX, 0..Espesor)
        Dim dado As New Rectangle With {
            .Width = (maxX - minX) * escala,
            .Height = td.Espesor * escala,
            .Fill = BuscarBrush("BrushDadoRelleno"),
            .Stroke = BuscarBrush("BrushDadoBorde"),
            .StrokeThickness = 2,
            .Opacity = 0.45
        }
        Canvas.SetLeft(dado, mX(minX))
        Canvas.SetTop(dado, mZ(td.Espesor))
        CanvasSTM.Children.Add(dado)

        ' Columna arriba, en su posición x' (ColumnaX), LadoColumna_X ancho
        Dim colAlto As Double = Math.Min(spanZ - td.Espesor, 0.6)
        Dim col As New Rectangle With {
            .Width = td.LadoColumna_X * escala,
            .Height = colAlto * escala,
            .Fill = BuscarBrush("BrushDadoBorde"),
            .Stroke = BuscarBrush("BrushDadoBorde"),
            .Opacity = 0.65
        }
        ' x' de la columna del modelo STM que se muestra (en el dado combinado,
        ' la que gobierna); si no hay modelo, el punto de inserción del dado.
        Dim xColElev = If(_vm.STM IsNot Nothing AndAlso _vm.STM.Modelo IsNot Nothing AndAlso _vm.STM.Modelo.NodoSuperior IsNot Nothing,
                          _vm.STM.Modelo.NodoSuperior.X,
                          DadoCombinadoService.PuntoInsercion(_vm.Modelo, td).X)
        Canvas.SetLeft(col, mX(xColElev - td.LadoColumna_X * 0.5))
        Canvas.SetTop(col, mZ(td.Espesor + colAlto))
        CanvasSTM.Children.Add(col)

        ' Línea del nivel del acero inferior (tensores)
        CanvasSTM.Children.Add(New Line With {
            .X1 = mX(minX), .X2 = mX(maxX),
            .Y1 = mZ(td.Recub_Inf), .Y2 = mZ(td.Recub_Inf),
            .Stroke = BuscarBrush("BrushCanvasGrid"),
            .StrokeThickness = 0.8,
            .StrokeDashArray = New DoubleCollection({3, 3})
        })

        ' Puntales (de nodo superior a cada nodo inferior).
        Dim maxF = If(stm.Modelo.Puntales.Count > 0, stm.Modelo.Puntales.Max(Function(p) p.Fuerza), 1)
        Dim brushPuntalOK = BuscarBrush("BrushAzulPrincipal")
        For Each p In stm.Modelo.Puntales
            Dim grosor = 2 + 4 * (p.Fuerza / Math.Max(1.0, maxF))
            Dim stroke As Brush
            Select Case True
                Case p.CD >= 1.0   : stroke = BuscarBrush("BrushCumple")
                Case p.CD >= 0.9   : stroke = BuscarBrush("BrushAdvertencia")
                Case p.CD > 0      : stroke = BuscarBrush("BrushNoCumple")
                Case Else          : stroke = brushPuntalOK
            End Select
            CanvasSTM.Children.Add(New Line With {
                .X1 = mX(p.NodoSup.X), .Y1 = mZ(p.NodoSup.Z),
                .X2 = mX(p.NodoInf.X), .Y2 = mZ(p.NodoInf.Z),
                .Stroke = stroke, .StrokeThickness = grosor,
                .StrokeStartLineCap = PenLineCap.Round,
                .StrokeEndLineCap = PenLineCap.Round
            })
        Next

        ' Tensores X (en elevación se ven como líneas horizontales en Z=rec).
        Dim brushTensor = BuscarBrush("BrushAdvertencia")
        For Each t In stm.Modelo.TensoresX
            CanvasSTM.Children.Add(New Line With {
                .X1 = mX(t.NodoInfA.X), .Y1 = mZ(t.NodoInfA.Z),
                .X2 = mX(t.NodoInfB.X), .Y2 = mZ(t.NodoInfB.Z),
                .Stroke = brushTensor, .StrokeThickness = 3.5,
                .StrokeDashArray = New DoubleCollection({6, 3}),
                .StrokeStartLineCap = PenLineCap.Round,
                .StrokeEndLineCap = PenLineCap.Round
            })
        Next

        ' Nodo superior
        DibujarNodo(mX(stm.Modelo.NodoSuperior.X), mZ(stm.Modelo.NodoSuperior.Z),
                    "CCC", BuscarBrush("BrushTextoPrincipal"))

        ' Nodos inferiores
        For Each n In stm.Modelo.NodosInferiores
            DibujarNodo(mX(n.X), mZ(n.Z), "CCT", BuscarBrush("BrushAzulPrincipal"))
        Next

        ' Etiquetas de fuerza en el centro de cada puntal.
        For Each p In stm.Modelo.Puntales
            Dim cxLbl = (mX(p.NodoSup.X) + mX(p.NodoInf.X)) * 0.5
            Dim cyLbl = (mZ(p.NodoSup.Z) + mZ(p.NodoInf.Z)) * 0.5
            Dim lbl As New TextBlock With {
                .Text = $"{p.Fuerza:0} kN · θ{p.Angulo:0}°",
                .FontSize = 10,
                .FontFamily = New FontFamily("Segoe UI"),
                .Foreground = BuscarBrush("BrushTextoPrincipal"),
                .Background = New SolidColorBrush(Color.FromArgb(200, 255, 255, 255)),
                .Padding = New Thickness(3, 1, 3, 1)
            }
            lbl.Measure(New Size(Double.PositiveInfinity, Double.PositiveInfinity))
            Canvas.SetLeft(lbl, cxLbl - lbl.DesiredSize.Width * 0.5)
            Canvas.SetTop(lbl, cyLbl - lbl.DesiredSize.Height * 0.5)
            CanvasSTM.Children.Add(lbl)
        Next
    End Sub

    ''' <summary>
    ''' Construye la escena 3D con HelixToolkit: polígono extruido del dado +
    ''' pilotes como cilindros + columna arriba + modelo STM superpuesto
    ''' (puntales como líneas gruesas, tensores inferiores, nodos como esferas).
    '''
    ''' Convención HelixToolkit coincide con nuestra convención local: X e Y
    ''' horizontales, Z vertical hacia arriba. El polígono del dado queda en
    ''' Z ∈ [0, Espesor], los pilotes bajan desde Z=0 hacia Z negativo.
    ''' </summary>
    Private Sub DibujarEscena3D()
        If Viewport3D Is Nothing OrElse _vm Is Nothing Then Return

        ' Limpiar solo los visuals de contenido, no DefaultLights ni ViewCube.
        Dim aEliminar As New List(Of Visual3D)
        For Each v In Viewport3D.Children
            If TypeOf v Is ModelVisual3D AndAlso Not (TypeOf v Is DefaultLights) Then
                aEliminar.Add(v)
            End If
            If TypeOf v Is LinesVisual3D OrElse TypeOf v Is SphereVisual3D OrElse
               TypeOf v Is BoxVisual3D OrElse TypeOf v Is TruncatedConeVisual3D OrElse
               TypeOf v Is MeshVisual3D Then
                aEliminar.Add(v)
            End If
        Next
        For Each v In aEliminar : Viewport3D.Children.Remove(v) : Next

        Dim td = _vm.TipoDado
        If td Is Nothing OrElse td.Poligono.Count < 3 Then Return

        ' ── Dado: polígono extruido en Z [0, Espesor] ─────────────
        If Chk3D_Dado IsNot Nothing AndAlso Chk3D_Dado.IsChecked = True Then
            Dim mb As New MeshBuilder(False, False)
            Dim pts As New List(Of Point)
            For Each v In td.Poligono
                pts.Add(New Point(v.X, v.Y))
            Next
            mb.AddExtrudedGeometry(pts,
                                   New Vector3D(0, 1, 0),
                                   New Point3D(0, 0, 0),
                                   New Point3D(0, 0, td.Espesor))
            Dim mesh As New MeshVisual3D With {
                .Content = New GeometryModel3D(mb.ToMesh(), MaterialFromGris(&H9C, 0.85)),
                .EdgeDiameter = 0.015,
                .VertexRadius = 0.0,
                .EdgeMaterial = MaterialFromGris(&H3C)
            }
            Viewport3D.Children.Add(mesh)
        End If

        ' ── Pilotes como cilindros hacia abajo ────────────────────
        If Chk3D_Pilotes IsNot Nothing AndAlso Chk3D_Pilotes.IsChecked = True Then
            For Each pp In td.Pilotes
                Dim tp = _vm.Contenedor?.BuscarTipoPilote(pp.NombreTipoPilote)
                Dim diam = If(tp IsNot Nothing, tp.Diametro, 0.6)
                Dim largo = If(tp IsNot Nothing, Math.Min(tp.Longitud, 4.0), 2.0)
                Dim cil As New TruncatedConeVisual3D With {
                    .Origin = New Point3D(pp.X_Local, pp.Y_Local, 0),
                    .Normal = New Vector3D(0, 0, -1),
                    .Height = largo,
                    .BaseRadius = diam * 0.5,
                    .TopRadius = diam * 0.5,
                    .Fill = New SolidColorBrush(Color.FromRgb(&H57, &H57, &H57))
                }
                Viewport3D.Children.Add(cil)
            Next
        End If

        ' ── Columna arriba del dado ───────────────────────────────
        If Chk3D_Columna IsNot Nothing AndAlso Chk3D_Columna.IsChecked = True Then
            Dim colAlto As Double = 0.6
            ' Todas las columnas del dado (una, o varias en el combinado).
            For Each pc In DadoCombinadoService.PuntosDeCarga(_vm.Modelo, td)
                Dim col As New BoxVisual3D With {
                    .Center = New Point3D(pc.X, pc.Y, td.Espesor + colAlto * 0.5),
                    .Length = pc.LadoX,
                    .Width = pc.LadoY,
                    .Height = colAlto,
                    .Fill = New SolidColorBrush(Color.FromRgb(&H3C, &H3C, &H3C))
                }
                ' Giro de la columna respecto al dado, alrededor de su propio eje.
                If Math.Abs(pc.AnguloRel) > 0.001 Then
                    col.Transform = New RotateTransform3D(
                        New AxisAngleRotation3D(New Vector3D(0, 0, 1), pc.AnguloRel),
                        New Point3D(pc.X, pc.Y, 0))
                End If
                Viewport3D.Children.Add(col)
            Next
        End If

        ' ── Modelo STM encima ─────────────────────────────────────
        Dim stm = _vm.STM
        If Chk3D_STM IsNot Nothing AndAlso Chk3D_STM.IsChecked = True AndAlso
           stm IsNot Nothing AndAlso stm.Modelo IsNot Nothing AndAlso
           stm.Modelo.NodoSuperior IsNot Nothing Then

            Dim rec = td.Recub_Inf
            Dim zSup = td.Espesor
            Dim zInf = rec

            Dim maxF = If(stm.Modelo.Puntales.Count > 0,
                          stm.Modelo.Puntales.Max(Function(p) p.Fuerza), 1.0)

            ' Puntales: líneas de compresión, color por C/D, grosor por fuerza.
            For Each p In stm.Modelo.Puntales
                Dim stroke As Color
                Select Case True
                    Case p.CD >= 1.0 : stroke = Color.FromRgb(&H2A, &H9D, &H5F)
                    Case p.CD >= 0.9 : stroke = Color.FromRgb(&HD7, &HAF, &H5F)
                    Case p.CD > 0    : stroke = Color.FromRgb(&HC5, &H3E, &H3E)
                    Case Else        : stroke = Color.FromRgb(&HCF, &HCF, &HCF)
                End Select
                Dim gr = 2.0 + 4.0 * (p.Fuerza / Math.Max(1.0, maxF))
                Viewport3D.Children.Add(New LinesVisual3D With {
                    .Color = stroke, .Thickness = gr,
                    .Points = New Point3DCollection From {
                        New Point3D(p.NodoSup.X, p.NodoSup.Y, zSup),
                        New Point3D(p.NodoInf.X, p.NodoInf.Y, zInf)
                    }
                })
            Next

            ' Tensores inferiores en ámbar (acero traccionado).
            Dim tensoresTodos As New List(Of TensorSTM)
            tensoresTodos.AddRange(stm.Modelo.TensoresX)
            tensoresTodos.AddRange(stm.Modelo.TensoresY)
            For Each t In tensoresTodos
                Viewport3D.Children.Add(New LinesVisual3D With {
                    .Color = Color.FromRgb(&HE2, &H6F, &H2F), .Thickness = 4,
                    .Points = New Point3DCollection From {
                        New Point3D(t.NodoInfA.X, t.NodoInfA.Y, zInf),
                        New Point3D(t.NodoInfB.X, t.NodoInfB.Y, zInf)
                    }
                })
            Next

            ' Nodos como esferas
            AgregarNodo3D(stm.Modelo.NodoSuperior.X, stm.Modelo.NodoSuperior.Y, zSup,
                          Color.FromRgb(&H1F, &H1F, &H1F), 0.08)
            For Each n In stm.Modelo.NodosInferiores
                AgregarNodo3D(n.X, n.Y, zInf, Color.FromRgb(&H3C, &H3C, &H3C), 0.07)
            Next
        End If

        ' ── Refuerzo del dado (longitudinal inf + sup + estribos + laterales) ──
        If Chk3D_Refuerzo IsNot Nothing AndAlso Chk3D_Refuerzo.IsChecked = True Then
            DibujarRefuerzo3D(td)
        End If

        Viewport3D.ZoomExtents(400)
    End Sub

    ''' <summary>
    ''' Dibuja longitudinales inferiores/superiores como pipes, laterales
    ''' idem, y estribos como polylines cerrados a lo largo del dado. Colores
    ''' convencionales: inf azul-grafito, sup gris oscuro, estribos gris medio.
    ''' </summary>
    Private Sub DibujarRefuerzo3D(td As TipoDado)
        ' Bounding box del polígono — asume rectangular-dominante para simplificar.
        Dim xMin As Double = Double.PositiveInfinity, xMax As Double = Double.NegativeInfinity
        Dim yMin As Double = Double.PositiveInfinity, yMax As Double = Double.NegativeInfinity
        For Each v In td.Poligono
            If v.X < xMin Then xMin = v.X
            If v.X > xMax Then xMax = v.X
            If v.Y < yMin Then yMin = v.Y
            If v.Y > yMax Then yMax = v.Y
        Next
        Dim rec = td.Recub_Inf, recSup = td.Recub_Sup, recLat = td.Recub_Lat
        Dim zInf = rec                        ' centroide barras inferiores
        Dim zSup = td.Espesor - recSup        ' centroide barras superiores
        Dim colorInf = Color.FromRgb(&H3C, &H60, &H9A)   ' azul grafito
        Dim colorSup = Color.FromRgb(&H5A, &H5A, &H5A)
        Dim colorEstribo = Color.FromRgb(&H7A, &H7A, &H7A)
        Dim colorLat = Color.FromRgb(&H8A, &H5A, &H5A)

        ' Barras inferiores en X: NumBarras_Inf_X repartidas en Y, van de xMin+rec a xMax-rec.
        DibujarBarrasEnDireccion(td.NumBarras_Inf_X, "X",
                                 xMin + recLat, xMax - recLat,
                                 yMin + recLat, yMax - recLat,
                                 zInf, colorInf, td.Diametro_Barras_Inf_X)
        ' Barras inferiores en Y: NumBarras_Inf_Y repartidas en X, van de yMin+rec a yMax-rec.
        DibujarBarrasEnDireccion(td.NumBarras_Inf_Y, "Y",
                                 xMin + recLat, xMax - recLat,
                                 yMin + recLat, yMax - recLat,
                                 zInf, colorInf, td.Diametro_Barras_Inf_Y)
        ' Barras superiores.
        DibujarBarrasEnDireccion(td.NumBarras_Sup_X, "X",
                                 xMin + recLat, xMax - recLat,
                                 yMin + recLat, yMax - recLat,
                                 zSup, colorSup, td.Diametro_Barras_Sup_X)
        DibujarBarrasEnDireccion(td.NumBarras_Sup_Y, "Y",
                                 xMin + recLat, xMax - recLat,
                                 yMin + recLat, yMax - recLat,
                                 zSup, colorSup, td.Diametro_Barras_Sup_Y)

        ' Estribos: rectángulos cerrados en el plano (X,Y) × Z recorrido vertical.
        If td.Separacion_Estribos > 0 Then
            Dim xi = xMin + recLat, xf = xMax - recLat
            Dim yi = yMin + recLat, yf = yMax - recLat
            Dim ne = CInt(Math.Floor((xf - xi) / td.Separacion_Estribos)) + 1
            Dim z0 = zInf + 0.02, z1 = zSup - 0.02
            ' Estribos verticales en planos X = cte (el estribo abraza el ancho Y, alto Z).
            For i = 0 To ne - 1
                Dim xpos = xi + i * td.Separacion_Estribos
                If xpos > xf Then Exit For
                Viewport3D.Children.Add(New LinesVisual3D With {
                    .Color = colorEstribo, .Thickness = 1.5,
                    .Points = New Point3DCollection From {
                        New Point3D(xpos, yi, z0), New Point3D(xpos, yf, z0),
                        New Point3D(xpos, yf, z0), New Point3D(xpos, yf, z1),
                        New Point3D(xpos, yf, z1), New Point3D(xpos, yi, z1),
                        New Point3D(xpos, yi, z1), New Point3D(xpos, yi, z0)
                    }
                })
            Next
        End If

        ' Laterales (dado profundo): barras horizontales en caras verticales.
        If td.NumBarras_Lat_X > 0 Then
            Dim zs = ReparteZ(td.NumBarras_Lat_X, zInf + 0.1, zSup - 0.1)
            For Each z In zs
                ' Cara perpendicular a X: dos barras (una en xMin+rec, otra en xMax-rec), a lo largo de Y.
                DibujarCilindro3D(xMin + recLat, (yMin + yMax) * 0.5, z, "Y", (yMax - yMin) - 2 * recLat, colorLat, 0.008)
                DibujarCilindro3D(xMax - recLat, (yMin + yMax) * 0.5, z, "Y", (yMax - yMin) - 2 * recLat, colorLat, 0.008)
            Next
        End If
        If td.NumBarras_Lat_Y > 0 Then
            Dim zs = ReparteZ(td.NumBarras_Lat_Y, zInf + 0.1, zSup - 0.1)
            For Each z In zs
                DibujarCilindro3D((xMin + xMax) * 0.5, yMin + recLat, z, "X", (xMax - xMin) - 2 * recLat, colorLat, 0.008)
                DibujarCilindro3D((xMin + xMax) * 0.5, yMax - recLat, z, "X", (xMax - xMin) - 2 * recLat, colorLat, 0.008)
            Next
        End If
    End Sub

    Private Sub DibujarBarrasEnDireccion(n As Integer, dir As String,
                                         xMin As Double, xMax As Double,
                                         yMin As Double, yMax As Double,
                                         z As Double, c As Color, diamBarra As String)
        If n <= 0 Then Return
        Dim db As Double = DadoChequeosService.DiametroBarraEnMm(diamBarra) / 1000.0
        If db <= 0 Then db = 0.016
        If dir = "X" Then
            ' Barras a lo largo de X, repartidas en Y.
            Dim ys = RepartirCoords(n, yMin, yMax)
            For Each y In ys
                DibujarCilindro3D((xMin + xMax) * 0.5, y, z, "X", xMax - xMin, c, db * 0.5)
            Next
        Else
            Dim xs = RepartirCoords(n, xMin, xMax)
            For Each x In xs
                DibujarCilindro3D(x, (yMin + yMax) * 0.5, z, "Y", yMax - yMin, c, db * 0.5)
            Next
        End If
    End Sub

    Private Function RepartirCoords(n As Integer, cMin As Double, cMax As Double) As Double()
        If n = 1 Then Return New Double() {(cMin + cMax) * 0.5}
        Dim ds(n - 1) As Double
        Dim paso = (cMax - cMin) / (n - 1)
        For i = 0 To n - 1 : ds(i) = cMin + i * paso : Next
        Return ds
    End Function

    Private Function ReparteZ(n As Integer, zMin As Double, zMax As Double) As Double()
        Return RepartirCoords(n, zMin, zMax)
    End Function

    Private Sub DibujarCilindro3D(cx As Double, cy As Double, cz As Double,
                                  ejeDir As String, longitud As Double,
                                  c As Color, radio As Double)
        Dim normal As Vector3D
        Dim origin As Point3D
        Select Case ejeDir
            Case "X"
                normal = New Vector3D(1, 0, 0) : origin = New Point3D(cx - longitud * 0.5, cy, cz)
            Case "Y"
                normal = New Vector3D(0, 1, 0) : origin = New Point3D(cx, cy - longitud * 0.5, cz)
            Case Else
                normal = New Vector3D(0, 0, 1) : origin = New Point3D(cx, cy, cz - longitud * 0.5)
        End Select
        Viewport3D.Children.Add(New TruncatedConeVisual3D With {
            .Origin = origin, .Normal = normal, .Height = longitud,
            .BaseRadius = radio, .TopRadius = radio,
            .Fill = New SolidColorBrush(c)
        })
    End Sub

    Private Function MaterialFromGris(valor As Byte, Optional opacidad As Double = 1.0) As Material
        Dim b As New SolidColorBrush(Color.FromArgb(CByte(opacidad * 255), valor, valor, valor))
        Return MaterialHelper.CreateMaterial(b)
    End Function

    Private Sub AgregarNodo3D(x As Double, y As Double, z As Double, c As Color, r As Double)
        Viewport3D.Children.Add(New SphereVisual3D With {
            .Center = New Point3D(x, y, z),
            .Radius = r,
            .Fill = New SolidColorBrush(c)
        })
    End Sub

    Private Sub DibujarNodo(cx As Double, cy As Double, texto As String, color As Brush)
        Const r As Double = 9
        Dim el As New Ellipse With {
            .Width = r * 2, .Height = r * 2,
            .Fill = color,
            .Stroke = Brushes.White, .StrokeThickness = 2
        }
        Canvas.SetLeft(el, cx - r)
        Canvas.SetTop(el, cy - r)
        CanvasSTM.Children.Add(el)

        Dim lbl As New TextBlock With {
            .Text = texto, .FontSize = 9,
            .FontFamily = New FontFamily("Segoe UI Semibold"),
            .Foreground = Brushes.White,
            .IsHitTestVisible = False
        }
        lbl.Measure(New Size(Double.PositiveInfinity, Double.PositiveInfinity))
        Canvas.SetLeft(lbl, cx - lbl.DesiredSize.Width * 0.5)
        Canvas.SetTop(lbl, cy - lbl.DesiredSize.Height * 0.5)
        CanvasSTM.Children.Add(lbl)
    End Sub

End Class
