Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Shapes

''' <summary>
''' Pestaña "Pilote (flexo-comp)": diagrama de interacción del pilote elegido con
''' la demanda de cada combinación y la sección. El momento es la resultante
''' √(Mx² + My²), siempre positiva: la sección es circular y basta un lado.
''' </summary>
Partial Public Class DadoDetalleWindow

    Private Shared ReadOnly _azulDI As New SolidColorBrush(Color.FromRgb(64, 108, 170))
    Private Shared ReadOnly _rellenoDI As New SolidColorBrush(Color.FromArgb(30, 64, 108, 170))
    Private Shared ReadOnly _colorCD As New CDColorConverter()

    Private Shared Function BrochaCD(cd As Double) As Brush
        Return CType(_colorCD.Convert(cd, GetType(Brush), Nothing, Globalization.CultureInfo.InvariantCulture), Brush)
    End Function

    Private Sub CanvasDIPilote_SizeChanged(sender As Object, e As SizeChangedEventArgs)
        DibujarDIPilote()
    End Sub

    Private Sub CbPiloteDI_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        DibujarDIPilote()
        DibujarSeccionPilote()
    End Sub

    Private Sub GridDemandasDI_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        DibujarDIPilote()
    End Sub

    ''' <summary>Paso 1, 2, 2.5 o 5 × 10ⁿ para unas <paramref name="n"/> divisiones.</summary>
    Private Shared Function PasoRedondo(rango As Double, n As Integer) As Double
        If rango <= 0 Then Return 1
        Dim b = rango / n
        Dim p = Math.Pow(10, Math.Floor(Math.Log10(b)))
        For Each k In {1.0, 2.0, 2.5, 5.0}
            If k * p >= b Then Return k * p
        Next
        Return 10 * p
    End Function

    Private Shared Sub Rotulo(cv As Canvas, texto As String, x As Double, y As Double, tinta As Brush, tam As Double,
                              Optional ax As Double = 0, Optional ay As Double = 0, Optional negrita As Boolean = False,
                              Optional fondo As Boolean = False)
        Dim t As New TextBlock With {.Text = texto, .Foreground = tinta, .FontSize = tam, .IsHitTestVisible = False,
                                     .FontWeight = If(negrita, FontWeights.SemiBold, FontWeights.Normal)}
        If fondo Then t.Background = New SolidColorBrush(Color.FromArgb(215, 250, 250, 250)) : t.Padding = New Thickness(3, 0, 3, 0)
        t.Measure(New Size(Double.PositiveInfinity, Double.PositiveInfinity))
        Canvas.SetLeft(t, Math.Max(2, Math.Min(x - ax * t.DesiredSize.Width, cv.ActualWidth - t.DesiredSize.Width - 2)))
        Canvas.SetTop(t, Math.Max(1, Math.Min(y - ay * t.DesiredSize.Height, cv.ActualHeight - t.DesiredSize.Height - 1)))
        cv.Children.Add(t)
    End Sub

    Private Shared Sub Linea(cv As Canvas, x1 As Double, y1 As Double, x2 As Double, y2 As Double, tinta As Brush,
                             grosor As Double, Optional trazos As Boolean = False)
        Dim l As New Line With {.X1 = x1, .Y1 = y1, .X2 = x2, .Y2 = y2, .Stroke = tinta, .StrokeThickness = grosor, .IsHitTestVisible = False}
        If trazos Then l.StrokeDashArray = New DoubleCollection From {4, 3}
        cv.Children.Add(l)
    End Sub

    Private Sub DibujarDIPilote()
        If CanvasDIPilote Is Nothing OrElse _vm Is Nothing Then Return
        Dim cv = CanvasDIPilote
        cv.Children.Clear()
        Dim w = cv.ActualWidth, h = cv.ActualHeight
        If w < 160 OrElse h < 140 Then Return

        Dim gris = BuscarBrush("BrushTextoSecundario")
        Dim di = _vm.DIPilote
        If di Is Nothing OrElse di.PhiPn.Count < 2 Then
            Rotulo(cv, "Sin diagrama: define el refuerzo en Pilotes → Materiales y refuerzo.", w / 2, h / 2, gris, 13, 0.5, 0.5)
            Return
        End If
        Dim demandas = _vm.DemandasDI
        Dim sel = _vm.DemandaSeleccionada

        ' ── Escalas: diagrama nominal y todas las demandas a la vista ──
        Dim pSup = Math.Max(CDbl(di.Pn.Max()), If(demandas.Count > 0, demandas.Max(Function(q) q.Pu_kN), 0))
        Dim pInf = Math.Min(CDbl(di.Pn.Min()), If(demandas.Count > 0, demandas.Min(Function(q) q.Pu_kN), 0))
        Dim mSup = Math.Max(CDbl(di.Mn.Max()), If(demandas.Count > 0, demandas.Max(Function(q) q.Mu_kNm), 0))
        Dim dP = PasoRedondo(pSup - pInf, 8), dM = PasoRedondo(mSup, 6)
        pSup = Math.Ceiling(pSup * 1.02 / dP) * dP
        pInf = Math.Floor(pInf * 1.02 / dP) * dP
        mSup = Math.Ceiling(mSup * 1.02 / dM) * dM

        Const IZQ As Double = 62, DER As Double = 18, ARR As Double = 30, ABA As Double = 40
        Dim fx = Function(m As Double) IZQ + m / mSup * (w - IZQ - DER)
        Dim fy = Function(p As Double) ARR + (pSup - p) / (pSup - pInf) * (h - ARR - ABA)

        ' ── Cuadrícula y ejes ──
        Dim malla = BuscarBrush("BrushCanvasGrid")
        For k = 0 To CInt(Math.Round((pSup - pInf) / dP))
            Dim p = pInf + k * dP
            Linea(cv, IZQ, fy(p), w - DER, fy(p), malla, 0.7)
            Rotulo(cv, p.ToString("#,0"), IZQ - 6, fy(p), gris, 10.5, 1, 0.5)
        Next
        For k = 0 To CInt(Math.Round(mSup / dM))
            Linea(cv, fx(k * dM), ARR, fx(k * dM), h - ABA, malla, 0.7)
            Rotulo(cv, (k * dM).ToString("#,0.##"), fx(k * dM), h - ABA + 4, gris, 10.5, 0.5)
        Next
        Linea(cv, IZQ, ARR, IZQ, h - ABA, gris, 1.2)
        Linea(cv, IZQ, fy(0), w - DER, fy(0), gris, 1.2)
        Rotulo(cv, "P [kN]  (+ compresión)", 6, 8, gris, 11, negrita:=True)
        Rotulo(cv, "M [kN·m]", w - DER, h - 18, gris, 11, 1, negrita:=True)

        ' ── Curvas ──
        Dim nominal As New Polyline With {.Stroke = BuscarBrush("BrushNoAplica"), .StrokeThickness = 1.3, .IsHitTestVisible = False,
                                          .StrokeDashArray = New DoubleCollection From {5, 3}}
        Dim reducida As New System.Windows.Shapes.Polygon With {.Stroke = _azulDI, .StrokeThickness = 2.2, .Fill = _rellenoDI,
                                          .StrokeLineJoin = PenLineJoin.Round, .IsHitTestVisible = False}
        For k = 0 To di.Pn.Count - 1
            nominal.Points.Add(New Point(fx(di.Mn(k)), fy(di.Pn(k))))
            reducida.Points.Add(New Point(fx(di.PhiMn(k)), fy(di.PhiPn(k))))
        Next
        cv.Children.Add(nominal)
        cv.Children.Add(reducida)
        Rotulo(cv, $"φPn,máx = {di.PhiP0:#,0}", fx(0) + 6, fy(di.PhiP0) - 3, _azulDI, 10.5, 0, 1, fondo:=True)
        Rotulo(cv, $"φTn = {di.PhiPmin:#,0}", fx(0) + 10, fy(di.PhiPmin) + 2, _azulDI, 10.5)

        ' ── Combinación resaltada: las dos lecturas del C/D ──
        If sel IsNot Nothing AndAlso sel.CD > 0 Then
            Dim guia = BuscarBrush("BrushCentroideGrupo")
            If sel.Mu_kNm > 0.01 AndAlso sel.PhiMn_kNm > 0 Then
                Linea(cv, IZQ, fy(sel.Pu_kN), fx(sel.PhiMn_kNm), fy(sel.Pu_kN), guia, 1.4, True)
                Marca(cv, fx(sel.PhiMn_kNm), fy(sel.Pu_kN), guia)
                Rotulo(cv, $"φMn = {sel.PhiMn_kNm:#,0}", fx(sel.PhiMn_kNm) + 7, fy(sel.Pu_kN), guia, 10.5, 0, 0.5, True, True)
            End If
            If sel.CD_Diagonal > 0 Then
                Dim mc = sel.Mu_kNm * sel.CD_Diagonal, pc = sel.Pu_kN * sel.CD_Diagonal
                Linea(cv, fx(0), fy(0), fx(mc), fy(pc), guia, 1.1, True)
                Marca(cv, fx(mc), fy(pc), guia)
            End If
        End If

        ' ── Demandas: el color es el de su C/D; las críticas quedan encima ──
        For Each q In Enumerable.Reverse(demandas)
            PuntoDemanda(cv, q, fx(q.Mu_kNm), fy(q.Pu_kN), q Is sel)
        Next
        If sel IsNot Nothing Then
            PuntoDemanda(cv, sel, fx(sel.Mu_kNm), fy(sel.Pu_kN), True)
            If sel.CD > 0 Then Rotulo(cv, $"C/D {sel.CD:0.00}", fx(sel.Mu_kNm) + 9, fy(sel.Pu_kN) - 8, BrochaCD(sel.CD), 12, 0, 1, True, True)
        End If

        ' ── Leyenda ──
        Dim xl = w - DER - 250
        Linea(cv, xl, 14, xl + 20, 14, _azulDI, 2.2)
        Rotulo(cv, "Reducida φ", xl + 25, 14, gris, 10.5, 0, 0.5)
        Linea(cv, xl + 92, 14, xl + 112, 14, BuscarBrush("BrushNoAplica"), 1.3, True)
        Rotulo(cv, "Nominal", xl + 117, 14, gris, 10.5, 0, 0.5)
        Dim p0 As New Ellipse With {.Width = 8, .Height = 8, .Fill = BrochaCD(1), .IsHitTestVisible = False}
        Canvas.SetLeft(p0, xl + 172) : Canvas.SetTop(p0, 10) : cv.Children.Add(p0)
        Rotulo(cv, "Combinación", xl + 184, 14, gris, 10.5, 0, 0.5)
    End Sub

    Private Shared Sub Marca(cv As Canvas, x As Double, y As Double, tinta As Brush)
        Dim m As New Rectangle With {.Width = 7, .Height = 7, .Fill = Brushes.White, .Stroke = tinta, .StrokeThickness = 1.6, .IsHitTestVisible = False}
        Canvas.SetLeft(m, x - 3.5) : Canvas.SetTop(m, y - 3.5)
        cv.Children.Add(m)
    End Sub

    Private Sub PuntoDemanda(cv As Canvas, q As PiloteService.DemandaPMPilote, x As Double, y As Double, resaltado As Boolean)
        Dim r = If(resaltado, 7.0, 4.5)
        Dim el As New Ellipse With {
            .Width = 2 * r, .Height = 2 * r, .Fill = BrochaCD(q.CD), .Cursor = Cursors.Hand,
            .Stroke = If(resaltado, BuscarBrush("BrushTextoPrincipal"), Brushes.White), .StrokeThickness = If(resaltado, 2, 1),
            .ToolTip = $"{q.Combo}{Environment.NewLine}Pu {q.Pu_kN:#,0} kN · Mu {q.Mu_kNm:#,0.0} kN·m" &
                       If(q.CD > 0, $"{Environment.NewLine}C/D {q.CD:0.00}", "")}
        AddHandler el.MouseLeftButtonDown, Sub(s, e)
                                               e.Handled = True
                                               GridDemandasDI.SelectedItem = q
                                               GridDemandasDI.ScrollIntoView(q)
                                           End Sub
        Canvas.SetLeft(el, x - r) : Canvas.SetTop(el, y - r)
        cv.Children.Add(el)
    End Sub

    ''' <summary>Sección a escala con las barras que entran al diagrama.</summary>
    Private Sub DibujarSeccionPilote()
        If CanvasSeccionDI Is Nothing OrElse _vm Is Nothing Then Return
        Dim cv = CanvasSeccionDI
        cv.Children.Clear()
        Dim tp = _vm.TipoPiloteDI
        If tp Is Nothing OrElse tp.Diametro <= 0 Then Return
        Dim lado = Math.Min(cv.Width, cv.Height), esc = (lado - 4) / tp.Diametro
        Dim circulo = Sub(x As Double, y As Double, d As Double, relleno As Brush, borde As Brush)
                          Dim c As New Ellipse With {.Width = d, .Height = d, .Fill = relleno, .Stroke = borde, .StrokeThickness = 1.2}
                          Canvas.SetLeft(c, lado / 2 + x - d / 2) : Canvas.SetTop(c, lado / 2 - y - d / 2)
                          cv.Children.Add(c)
                      End Sub
        circulo(0, 0, tp.Diametro * esc, BuscarBrush("BrushDadoRelleno"), BuscarBrush("BrushDadoBorde"))
        If tp.RefuerzoPorDefinir Then Return
        Dim barras = PiloteService.GenerarBarrasCirculares(tp)
        If barras.Count = 0 Then Return
        circulo(0, 0, Math.Max(0, tp.Diametro - 2 * tp.Recubrimiento) * esc, Brushes.Transparent, BuscarBrush("BrushNoAplica"))
        For Each b In barras
            circulo(b.Coordenada_X * esc, b.Coordenada_Y * esc, Math.Max(4, b.Db * esc), _azulDI, _azulDI)
        Next
    End Sub

End Class
