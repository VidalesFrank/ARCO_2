Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.IO
Imports System.Windows.Forms.DataVisualization.Charting
Imports ARCO.eNumeradores

' ═══════════════════════════════════════════════════════════════════════════════
'  Gráficos del Informe de Estado del Proyecto (muros). Reciben los datos ya
'  recopilados (DatosInformeEstado) y devuelven PNG; no leen el proyecto global.
'
'  Identidad visual única (2026-12-03, revisión del informe de La Colina):
'   · TAMAÑO REAL: cada figura se dibuja al tamaño con que queda en el documento,
'     a 200 ppp, y el PNG lleva esa resolución. Antes se dibujaban grandes en
'     píxeles y Word las reducía: la letra impresa quedaba en 5–6 pt.
'   · Tipografía de la plantilla (Franklin Gothic; Segoe UI si no está instalada).
'   · X azul / Y naranja en todas las figuras; espesores con un color FIJO por
'     espesor (verdes de claro a oscuro) en planta, alzado y porcentajes.
'     Antes 0,15 m era azul en la planta y naranja en las barras.
' ═══════════════════════════════════════════════════════════════════════════════
Public NotInheritable Class InformeEstadoMurosGraficos

    ' ── Tamaños ──────────────────────────────────────────────────────────────
    Public Const DPI As Single = 200.0F
    ''' <summary>Ancho útil de las celdas de gráfico de la plantilla (columna VERIFICACIÓN).</summary>
    Public Const ANCHO_CELDA_CM As Double = 10.4
    ''' <summary>Ancho de las figuras de anexo (página completa).</summary>
    Public Const ANCHO_PAGINA_CM As Double = 17.5
    ''' <summary>MS Chart dibuja a 96 ppp: sus fuentes y trazos se escalan para el PNG de 200 ppp.</summary>
    Private Const ESC_CHART As Single = DPI / 96.0F

    ' ── Paleta ───────────────────────────────────────────────────────────────
    Public Shared ReadOnly ColX As Color = Color.FromArgb(31, 119, 180)
    Public Shared ReadOnly ColY As Color = Color.FromArgb(214, 96, 0)
    Private Shared ReadOnly ColGrav As Color = Color.FromArgb(190, 190, 190)
    Private Shared ReadOnly ColDin As Color = Color.FromArgb(87, 87, 87)          ' gris oscuro de la plantilla
    Private Shared ReadOnly ColDemas As Color = Color.FromArgb(200, 200, 200)
    Private Shared ReadOnly ColModerado As Color = GraficosResumen.ColNaranja
    Private Shared ReadOnly ColLimite As Color = GraficosResumen.ColLimite
    Private Shared ReadOnly ColTexto As Color = Color.FromArgb(64, 64, 64)
    Private Shared ReadOnly ColEje As Color = Color.FromArgb(150, 150, 150)
    Private Shared ReadOnly ColRejilla As Color = Color.FromArgb(232, 232, 232)
    ''' <summary>Espesores: verdes de claro (delgado) a oscuro (grueso).</summary>
    Private Shared ReadOnly VerdesTw As Color() = {
        Color.FromArgb(186, 228, 179), Color.FromArgb(116, 196, 118), Color.FromArgb(49, 163, 84),
        Color.FromArgb(0, 109, 44), Color.FromArgb(0, 68, 27)}

    Private Shared ReadOnly Familia As String = PrimeraInstalada("Franklin Gothic Book", "Segoe UI")
    Private Shared ReadOnly FamiliaTitulo As String = PrimeraInstalada("Franklin Gothic Medium", "Segoe UI Semibold")

    Private Shared Function PrimeraInstalada(ParamArray nombres As String()) As String
        Using fc As New Text.InstalledFontCollection()
            For Each n In nombres
                If fc.Families.Any(Function(f) f.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) Then Return n
            Next
        End Using
        Return "Arial"
    End Function

    ''' <summary>Espesores distintos del proyecto (m, a 1 cm), de menor a mayor.</summary>
    Public Shared Function EspesoresDelProyecto(d As DatosInformeEstado) As List(Of Double)
        Return d.Muros.SelectMany(Function(m) m.Tramos.Select(Function(t) t.Tw)).
                       Concat(d.Muros.Where(Function(m) Not Double.IsNaN(m.TwBase)).Select(Function(m) m.TwBase)).
                       Concat(d.EspesorPorMuro.Where(Function(m) Not Double.IsNaN(m.TwBase)).Select(Function(m) m.TwBase)).
                       Select(Function(t) Math.Round(t, 2)).Distinct().OrderBy(Function(t) t).ToList()
    End Function

    ''' <summary>Color fijo de un espesor dentro del proyecto: el mismo en todas las figuras.</summary>
    Public Shared Function ColorEspesor(tw As Double, todos As IList(Of Double)) As Color
        Dim k = todos.Count
        ' Se compara a 1 cm: 0.15 y 0.1500000001 son el mismo espesor.
        Dim i = -1
        For j = 0 To k - 1
            If Math.Abs(todos(j) - tw) < 0.005 Then i = j : Exit For
        Next
        If i < 0 OrElse k <= 1 Then Return VerdesTw(2)
        If k <= VerdesTw.Length Then
            Dim idx = CInt(Math.Round(i * (VerdesTw.Length - 1) / (k - 1)))
            Return VerdesTw(idx)
        End If
        Return VerdesTw(CInt(Math.Floor(i * VerdesTw.Length / k)))
    End Function

    Private Shared Function TextoSobre(fondo As Color) As Color
        Return If(0.299 * fondo.R + 0.587 * fondo.G + 0.114 * fondo.B < 140, Color.White, ColTexto)
    End Function

    Private Shared Function NombreTw(tw As Double) As String
        Return $"tw = {InformeEstadoMurosRedaccion.N(tw)} m"
    End Function

    ' ── Base MS Chart ────────────────────────────────────────────────────────
    Private Shared Function Px(cm As Double) As Integer
        Return CInt(Math.Round(cm / 2.54 * DPI))
    End Function

    Private Shared Function FC(pt As Single, Optional estilo As FontStyle = FontStyle.Regular, Optional titulo As Boolean = False) As Font
        Return New Font(If(titulo, FamiliaTitulo, Familia), pt * ESC_CHART, estilo, GraphicsUnit.Point)
    End Function

    Private Shared Function Trazo(px96 As Single) As Integer
        Return Math.Max(1, CInt(Math.Round(px96 * ESC_CHART)))
    End Function

    Private Shared Sub EstilarArea(a As ChartArea)
        a.BackColor = Color.White
        For Each ax In {a.AxisX, a.AxisY, a.AxisX2, a.AxisY2}
            ax.IsLabelAutoFit = False      ' si no, MS Chart encoge la letra por su cuenta (pisos a 4 pt)
            ax.LineColor = ColEje
            ax.LineWidth = Trazo(1)
            ax.MajorGrid.LineColor = ColRejilla
            ax.MajorGrid.LineWidth = Trazo(1)
            ax.MajorTickMark.LineColor = ColEje
            ax.MajorTickMark.Size = 1.2F
            ax.LabelStyle.Font = FC(7)
            ax.LabelStyle.ForeColor = ColTexto
            ax.TitleFont = FC(7.5F, titulo:=True)
            ax.TitleForeColor = ColTexto
        Next
    End Sub

    Private Shared Function NuevoChart(anchoCm As Double, altoCm As Double) As Chart
        ' Dimensiones en píxeles de salida; el PNG se rotula a 200 ppp (ver Png).
        Dim c As New Chart With {.Width = Px(anchoCm), .Height = Px(altoCm)}
        c.BackColor = Color.White
        c.AntiAliasing = AntiAliasingStyles.All
        c.TextAntiAliasingQuality = TextAntiAliasingQuality.High
        Dim a As New ChartArea("A")
        EstilarArea(a)
        c.ChartAreas.Add(a)
        c.Legends.Add(New Legend("L") With {.Docking = Docking.Bottom, .Alignment = StringAlignment.Center,
                                            .Font = FC(7), .ForeColor = ColTexto, .BackColor = Color.Transparent})
        Return c
    End Function

    Private Shared Function Png(c As Chart) As Byte()
        ' MS Chart formatea con la cultura del hilo al dibujar: el informe va con coma decimal.
        Dim cultura = Threading.Thread.CurrentThread.CurrentCulture
        Using ms As New MemoryStream()
            Try
                Threading.Thread.CurrentThread.CurrentCulture = Globalization.CultureInfo.GetCultureInfo("es-CO")
                c.SaveImage(ms, ChartImageFormat.Png)
            Finally
                Threading.Thread.CurrentThread.CurrentCulture = cultura
            End Try
            ms.Position = 0
            Using bmp As New Bitmap(ms)
                Return PngDe(bmp)
            End Using
        End Using
    End Function

    ''' <summary>PNG con resolución de 200 ppp: el informe lo inserta a su tamaño físico.</summary>
    Private Shared Function PngDe(bmp As Bitmap) As Byte()
        bmp.SetResolution(DPI, DPI)
        Using ms As New MemoryStream()
            bmp.Save(ms, Imaging.ImageFormat.Png)
            Return ms.ToArray()
        End Using
    End Function

    ''' <summary>Línea de referencia. En barras horizontales el rótulo quedaría vertical encima de la
    ''' línea: ahí se pasa Nothing como texto y la línea va en la leyenda (<see cref="LeyendaRefALR"/>).</summary>
    Private Shared Sub LineaRef(eje As Axis, valor As Double, color As Color, texto As String)
        eje.StripLines.Add(New StripLine With {.IntervalOffset = valor, .StripWidth = 0, .BorderColor = color,
                                               .BorderWidth = Trazo(1.2F), .BorderDashStyle = ChartDashStyle.Dash,
                                               .Text = If(texto, ""), .ForeColor = color, .Font = FC(6.5F, FontStyle.Bold),
                                               .TextAlignment = StringAlignment.Far})
    End Sub

    Private Shared Sub LeyendaRefALR(c As Chart, lim As MurosFichaService.LimitesALR)
        For Each par In {Tuple.Create($"Moderado {InformeEstadoMurosRedaccion.PctCorto(lim.Moderado)}", ColModerado), Tuple.Create($"Límite {InformeEstadoMurosRedaccion.PctCorto(lim.Limite)}", ColLimite)}
            c.Legends(0).CustomItems.Add(New LegendItem With {.Name = par.Item1, .ImageStyle = LegendImageStyle.Line, .Color = par.Item2,
                                                              .BorderWidth = Trazo(1.2F), .BorderDashStyle = ChartDashStyle.Dash})
        Next
    End Sub

    ' ── Base GDI+ (plantas, alzado, factor de forma) ─────────────────────────
    Private Shared Function Lienzo(anchoCm As Double, altoCm As Double) As Bitmap
        Dim bmp As New Bitmap(Px(anchoCm), Px(altoCm))
        bmp.SetResolution(DPI, DPI)
        Return bmp
    End Function

    Private Shared Function Grafico(bmp As Bitmap) As Graphics
        Dim g = Graphics.FromImage(bmp)
        g.SmoothingMode = SmoothingMode.AntiAlias
        g.TextRenderingHint = Text.TextRenderingHint.AntiAliasGridFit
        g.PageUnit = GraphicsUnit.Pixel
        g.Clear(Color.White)
        Return g
    End Function

    ''' <summary>Fuente en puntos reales: el lienzo está a 200 ppp.</summary>
    Private Shared Function FG(pt As Single, Optional estilo As FontStyle = FontStyle.Regular, Optional titulo As Boolean = False) As Font
        Return New Font(If(titulo, FamiliaTitulo, Familia), pt, estilo, GraphicsUnit.Point)
    End Function

    Private Shared Function Mm(valor As Double) As Single
        Return CSng(valor / 25.4 * DPI)
    End Function

    Private Shared Sub TextoVertical(g As Graphics, txt As String, f As Font, br As Brush, cx As Single, cy As Single)
        Dim st = g.Save()
        g.TranslateTransform(cx, cy)
        g.RotateTransform(-90)
        Dim sz = g.MeasureString(txt, f)
        g.DrawString(txt, f, br, -sz.Width / 2, -sz.Height / 2)
        g.Restore(st)
    End Sub

    Private Shared Sub Leyenda(g As Graphics, items As List(Of Tuple(Of String, Color)), centroX As Single, y As Single)
        Using f = FG(7.5F), br As New SolidBrush(ColTexto)
            Dim caja = Mm(3.2), sep = Mm(2.5), gap = Mm(1.2)
            Dim total = items.Sum(Function(it) caja + gap + g.MeasureString(it.Item1, f).Width + sep) - sep
            Dim x = centroX - total / 2
            For Each it In items
                Using b As New SolidBrush(it.Item2)
                    g.FillRectangle(b, x, y, caja, caja)
                End Using
                Dim tw = g.MeasureString(it.Item1, f)
                g.DrawString(it.Item1, f, br, x + caja + gap, y + caja / 2 - tw.Height / 2)
                x += caja + gap + tw.Width + sep
            Next
        End Using
    End Sub

    Private Shared Sub Cota(g As Graphics, x1 As Single, y1 As Single, x2 As Single, y2 As Single, txt As String, vertical As Boolean)
        Using pen As New Pen(ColTexto, Mm(0.2)), f = FG(7.5F), br As New SolidBrush(ColTexto)
            pen.CustomStartCap = New AdjustableArrowCap(3, 4)
            pen.CustomEndCap = New AdjustableArrowCap(3, 4)
            g.DrawLine(pen, x1, y1, x2, y2)
            If vertical Then
                TextoVertical(g, txt, f, br, x1 - Mm(2.6), (y1 + y2) / 2)
            Else
                Dim sz = g.MeasureString(txt, f)
                g.DrawString(txt, f, br, (x1 + x2) / 2 - sz.Width / 2, y1 + Mm(0.8))
            End If
        End Using
    End Sub

    ' ═════════════════════════════════════════════════════════════════════════
    '  DERIVAS (celda del análisis conceptual)
    ' ═════════════════════════════════════════════════════════════════════════
    ''' <summary>
    ''' Umbrales empíricos del índice de rigidez H/Tcr (confirmados por el ingeniero 2026-12-04):
    ''' flexible ≤ 20, rígido ≥ 40. Entre ambos es zona de transición.
    Public Const RIGIDEZ_FLEXIBLE As Double = 20
    Public Const RIGIDEZ_RIGIDO As Double = 40

    ''' <summary>
    ''' Imagen compuesta del análisis conceptual de rigidez y desplazamientos:
    '''  — Panel superior (opcional): Índice de rigidez H/Tcr vs sDR_max. Solo si hay T_cr y altura.
    '''  — Panel inferior: perfiles de deriva por dirección, con las series y los límites que
    '''    correspondan a los modelos marcados (d.LimDeriva: por defecto 1 % elástico, 1/0.7 ≈ 1.43 % agrietado).
    ''' La leyenda solo lleva los perfiles; lo demás se rotula en su sitio (antes tapaba el eje X).
    ''' Nothing si no hay nada que dibujar. <paramref name="ps"/> = Nothing conserva el
    ''' comportamiento previo (ambos perfiles, sin índice de rigidez).
    ''' </summary>
    Public Shared Function Derivas(d As DatosInformeEstado, Optional ps As cParametrosSismicos = Nothing) As Byte()
        Dim incE As Boolean = True, incA As Boolean = True
        Dim tcrX As Single = 0, tcrY As Single = 0, h As Single = 0
        If ps IsNot Nothing Then
            incE = ps.IncluirDerivaElastica
            incA = ps.IncluirDerivaAgrietada
            tcrX = ps.T_cr_X : tcrY = ps.T_cr_Y : h = ps.H
        End If
        Dim hayE = incE AndAlso (d.DerivasX.Count > 0 OrElse d.DerivasY.Count > 0)
        Dim hayA = incA AndAlso (d.DerivasCrX.Count > 0 OrElse d.DerivasCrY.Count > 0)
        If Not hayE AndAlso Not hayA Then Return Nothing
        Dim hayRigidez = h > 0 AndAlso (tcrX > 0 OrElse tcrY > 0)

        Using c = NuevoChart(ANCHO_CELDA_CM, If(hayRigidez, 10.5, 9.5))
            Dim aDer = c.ChartAreas(0)
            aDer.Name = "Derivas"
            If hayRigidez Then
                Dim aRig As New ChartArea("Rigidez")
                EstilarArea(aRig)
                aRig.Position = New ElementPosition(1, 1, 98, 30)
                c.ChartAreas.Add(aRig)
                DibujarIndiceRigidez(c, aRig, d, tcrX, tcrY, h)
            End If
            ' Alto fijo para la leyenda: una fila por modelo. Con posición explícita no puede montarse en el eje.
            Dim altoLey = If(hayE AndAlso hayA, 9.5F, 5.5F)
            Dim yDer = If(hayRigidez, 32.0F, 1.0F)
            aDer.Position = New ElementPosition(1, yDer, 98, 99 - altoLey - yDer)
            Dim ley = c.Legends(0)
            ley.Position = New ElementPosition(1, 99 - altoLey, 98, altoLey)
            ley.LegendStyle = LegendStyle.Table : ley.TableStyle = LegendTableStyle.Wide
            ley.TextWrapThreshold = 0 : ley.IsTextAutoFit = False
            DibujarPerfilesDeDeriva(c, aDer, d, hayE, hayA)
            Return Png(c)
        End Using
    End Function

    ''' <summary>Panel "Índice de rigidez": x = H/Tcr, y = deriva máxima (%). Un marcador por dirección con
    ''' T_cr, rotulado en el punto; las tres zonas (flexible, transición, rígido) van como bandas con nombre.</summary>
    Private Shared Sub DibujarIndiceRigidez(c As Chart, a As ChartArea, d As DatosInformeEstado,
                                             tcrX As Single, tcrY As Single, h As Single)
        a.AxisX.Title = "Índice de rigidez H/Tcr (m/s)"
        a.AxisY.Title = "Deriva máx. (%)"
        a.AxisX.LabelStyle.Format = "0"
        a.AxisY.LabelStyle.Format = "0.0"
        Dim pts As New List(Of Tuple(Of String, Double, Double, Color))
        If tcrX > 0 Then pts.Add(Tuple.Create("X", CDbl(h / tcrX), SDRMax(d.DerivasX, d.DerivasCrX) * 100, ColX))
        If tcrY > 0 Then pts.Add(Tuple.Create("Y", CDbl(h / tcrY), SDRMax(d.DerivasY, d.DerivasCrY) * 100, ColY))

        a.AxisX.Minimum = 0
        a.AxisX.Maximum = Math.Max(RIGIDEZ_RIGIDO + 20, Math.Ceiling(pts.Max(Function(p) p.Item2) * 1.12 / 10) * 10)
        a.AxisX.Interval = 10
        a.AxisX.MajorGrid.Enabled = False
        ' Un cuarto del alto libre arriba: ahí van los nombres de las zonas.
        Dim maxY = Math.Max(0.5, pts.Max(Function(p) p.Item3)) * 1.35
        Dim pasoY = If(maxY <= 1, 0.25, If(maxY <= 2.5, 0.5, 1))
        a.AxisY.Minimum = 0
        a.AxisY.Maximum = Math.Ceiling(maxY / pasoY) * pasoY
        a.AxisY.Interval = pasoY
        If pasoY = 0.25 Then a.AxisY.LabelStyle.Format = "0.00"

        Dim zona = Sub(x0 As Double, x1 As Double, nombre As String, fondo As Color)
                       a.AxisX.StripLines.Add(New StripLine With {
                           .IntervalOffset = x0, .StripWidth = x1 - x0, .BackColor = fondo, .Text = nombre, .Font = FC(6.5F, FontStyle.Italic),
                           .ForeColor = ColTexto, .TextOrientation = TextOrientation.Horizontal,
                           .TextAlignment = StringAlignment.Center, .TextLineAlignment = StringAlignment.Near})
                   End Sub
        zona(0, RIGIDEZ_FLEXIBLE, $"Flexible (< {RIGIDEZ_FLEXIBLE:0})", Color.FromArgb(252, 236, 234))
        zona(RIGIDEZ_FLEXIBLE, RIGIDEZ_RIGIDO, "Transición", Color.FromArgb(247, 247, 247))
        zona(RIGIDEZ_RIGIDO, a.AxisX.Maximum, $"Rígido (> {RIGIDEZ_RIGIDO:0})", Color.FromArgb(233, 244, 236))

        ' Con dos puntos, el de la izquierda se rotula a su izquierda: con valores parecidos no se pisan.
        Dim s As New Series("Rigidez") With {.ChartType = SeriesChartType.Point, .ChartArea = a.Name, .IsVisibleInLegend = False,
                                             .MarkerStyle = MarkerStyle.Circle, .MarkerSize = Trazo(8), .Font = FC(7, FontStyle.Bold)}
        s.SmartLabelStyle.Enabled = False
        Dim izq = If(pts.Count > 1, pts.OrderBy(Function(p) p.Item2).First(), Nothing)
        For Each p In pts
            Dim pt = s.Points(s.Points.AddXY(p.Item2, p.Item3))
            pt.Color = p.Item4 : pt.MarkerBorderColor = Color.White : pt.MarkerBorderWidth = Trazo(1)
            pt.Label = $"{p.Item1}: {InformeEstadoMurosRedaccion.N(p.Item2, 1)}" : pt.LabelForeColor = p.Item4
            pt("LabelStyle") = If(p Is izq, "Left", "Right")
        Next
        c.Series.Add(s)
    End Sub

    ''' <summary>sDR max de la dirección: max elástica si hay; si no, max agrietada × 0.7.</summary>
    Private Shared Function SDRMax(elast As List(Of DerivaInforme), agr As List(Of DerivaInforme)) As Double
        If elast IsNot Nothing AndAlso elast.Count > 0 Then
            Return elast.Max(Function(p) p.Deriva)
        End If
        If agr IsNot Nothing AndAlso agr.Count > 0 Then
            Return agr.Max(Function(p) p.Deriva) * InformeEstadoMurosRedaccion.FACTOR_FISURADO
        End If
        Return 0
    End Function

    Private Shared Sub DibujarPerfilesDeDeriva(c As Chart, a As ChartArea, d As DatosInformeEstado,
                                                 incE As Boolean, incA As Boolean)
        Dim maxV As Double = 0
        Dim agregar = Sub(nombre As String, l As List(Of DerivaInforme), col As Color, guiones As Boolean)
                          If l.Count = 0 Then Return
                          Dim s As New Series(nombre) With {.ChartType = SeriesChartType.Line, .Color = col,
                                                            .BorderWidth = Trazo(1.6F),
                                                            .MarkerStyle = If(guiones, MarkerStyle.Triangle, MarkerStyle.Circle),
                                                            .MarkerSize = Trazo(3.5F), .MarkerColor = col,
                                                            .BorderDashStyle = If(guiones, ChartDashStyle.Dash, ChartDashStyle.Solid),
                                                            .ChartArea = a.Name}
                          Dim orden = l.OrderBy(Function(p) p.Z).ToList()
                          Dim iMax = orden.IndexOf(orden.OrderByDescending(Function(p) p.Deriva).First())
                          For i = 0 To orden.Count - 1
                              Dim v = orden(i).Deriva * 100
                              Dim pt = s.Points(s.Points.AddXY(v, orden(i).Z))
                              maxV = Math.Max(maxV, v)
                              If i = iMax Then
                                  s.Name = $"{nombre}: máx. {InformeEstadoMurosRedaccion.N(v)} % ({orden(i).Piso})"
                                  pt.MarkerSize = Trazo(6)
                                  pt.MarkerBorderColor = Color.White
                                  pt.MarkerBorderWidth = Trazo(1)
                              End If
                          Next
                          c.Series.Add(s)
                      End Sub
        ' El modelo solo se nombra si hay dos; con uno, basta la dirección.
        Dim suf = Function(m As String) If(incE AndAlso incA, $" ({m})", "")
        If incE Then
            agregar("X" & suf("elástico"), d.DerivasX, ColX, False)
            agregar("Y" & suf("elástico"), d.DerivasY, ColY, False)
        End If
        If incA Then
            agregar("X" & suf("agrietado"), d.DerivasCrX, ColX, True)
            agregar("Y" & suf("agrietado"), d.DerivasCrY, ColY, True)
        End If

        Dim limE = d.LimDeriva.Elastico * 100
        Dim limA = d.LimDeriva.Fisurado * 100
        Dim limMax = If(incE AndAlso incA, Math.Max(limA, limE), If(incA, limA, limE))
        a.AxisX.Title = "Deriva (%)"
        Dim paso = If(Math.Max(maxV, limMax) <= 1.6, 0.2, 0.5)
        a.AxisX.Minimum = 0
        a.AxisX.Interval = paso
        a.AxisX.Maximum = Math.Ceiling(Math.Max(maxV, limMax) * 1.18 / paso) * paso
        a.AxisX.LabelStyle.Format = "0.0"
        a.AxisX.MajorGrid.LineDashStyle = ChartDashStyle.Dot

        ' Eje vertical por piso: un rótulo cada k pisos (siempre el último), en su cota.
        Dim puntos = {d.DerivasX, d.DerivasY, d.DerivasCrX, d.DerivasCrY}.SelectMany(Function(l) l).
                     GroupBy(Function(p) p.Piso).Select(Function(gp) gp.OrderByDescending(Function(p) p.Z).First()).
                     OrderBy(Function(p) p.Z).ToList()
        If puntos.Count = 0 Then Return
        Dim zMax = puntos.Max(Function(p) p.Z)
        a.AxisY.Minimum = 0
        a.AxisY.Maximum = zMax * 1.1      ' franja libre arriba para el rótulo de los límites
        a.AxisY.Title = "Piso"
        a.AxisY.MajorGrid.Enabled = False
        a.AxisY.MajorTickMark.Enabled = False
        Dim k = Math.Max(1, CInt(Math.Ceiling(puntos.Count / 14.0)))
        Dim tolerancia = zMax * 0.012
        For i = puntos.Count - 1 To 0 Step -1
            If (puntos.Count - 1 - i) Mod k <> 0 Then Continue For
            Dim z = puntos(i).Z
            a.AxisY.CustomLabels.Add(New CustomLabel(z - tolerancia, z + tolerancia, puntos(i).Piso, 0, LabelMarkStyle.None, GridTickTypes.Gridline))
        Next
        a.AxisY.MajorGrid.Enabled = True
        a.AxisY.MajorGrid.LineColor = ColRejilla

        ' Zona que no cumple: a la derecha del límite (con los dos modelos, del mayor).
        a.AxisX.StripLines.Add(New StripLine With {.IntervalOffset = limMax, .StripWidth = Math.Max(0.001, a.AxisX.Maximum - limMax),
                                                   .BackColor = Color.FromArgb(253, 240, 238)})
        Dim dosLimites = incE AndAlso incA
        If incE Then AgregarLimite(c, a, limE, If(dosLimites, "Elástico ", "Límite ") & InformeEstadoMurosRedaccion.PctLimite(limE / 100), ColLimite, limE > limA OrElse Not dosLimites)
        If incA Then AgregarLimite(c, a, limA, If(dosLimites, "Agrietado ", "Límite ") & InformeEstadoMurosRedaccion.PctLimite(limA / 100),
                                   If(dosLimites, ColTexto, ColLimite), limA >= limE OrElse Not dosLimites)
    End Sub

    ''' <summary>Línea vertical del límite, rotulada en su extremo superior (no en la leyenda).</summary>
    Private Shared Sub AgregarLimite(c As Chart, a As ChartArea, x As Double, rotulo As String, col As Color, aLaDerecha As Boolean)
        Dim s As New Series("Límite " & c.Series.Count) With {.ChartType = SeriesChartType.Line, .Color = col, .IsVisibleInLegend = False,
                                           .BorderWidth = Trazo(1.4F), .BorderDashStyle = ChartDashStyle.Dash,
                                           .ChartArea = a.Name, .Font = FC(7, FontStyle.Bold)}
        s.SmartLabelStyle.Enabled = False
        s.Points.AddXY(x, 0)
        Dim pt = s.Points(s.Points.AddXY(x, a.AxisY.Maximum * 0.965))
        pt.Label = rotulo : pt.LabelForeColor = col
        pt("LabelStyle") = If(aLaDerecha, "Right", "Left")
        s.Points.AddXY(x, a.AxisY.Maximum)
        c.Series.Add(s)
    End Sub

    ' ═════════════════════════════════════════════════════════════════════════
    '  ALR
    ' ═════════════════════════════════════════════════════════════════════════
    Public Const ALR_MAX_EN_RESUMEN As Integer = 15

    ''' <summary>Máximo del eje (%): que quepan el mayor ALR y el límite del proyecto.</summary>
    Private Shared Function EjeALR(d As DatosInformeEstado, holgura As Double) As Double
        Dim m = Math.Max(d.ALR.Max(Function(x) x.ALR_D) * 100 * holgura, d.LimALR.Limite * 100 + 5)
        Return Math.Ceiling(Math.Round(m, 6) / 5) * 5
    End Function

    Private Shared Function EtiquetaALR(m As MuroALRInforme) As String
        Return $"{m.Label} ({m.Direccion})"
    End Function

    ''' <summary>
    ''' Resumen para la celda del análisis conceptual: los muros protagónicos con mayor ALR
    ''' (hasta 15, con nombre), gravitacional y envolvente, y en el título cuántos muros superan
    ''' el nivel moderado y el límite del proyecto. El detalle de todos los muros va en el anexo (<see cref="ALRTodos"/>).
    ''' Antes: una barra por cada uno de los 111 muros en 10 cm, ilegible.
    ''' </summary>
    Public Shared Function ALRMuros(d As DatosInformeEstado) As Byte()
        If d.ALR.Count = 0 Then Return Nothing
        Dim prot = d.ALR.Where(Function(m) m.Protagonico).OrderByDescending(Function(m) m.ALR_D).ToList()
        Dim lista = If(prot.Count > 0, prot, d.ALR.OrderByDescending(Function(m) m.ALR_D).ToList()).Take(ALR_MAX_EN_RESUMEN).ToList()
        Dim totalGrupo = If(prot.Count > 0, prot.Count, d.ALR.Count)
        Dim alto = Math.Min(10.5, 3.2 + 0.42 * lista.Count)

        Using c = NuevoChart(ANCHO_CELDA_CM, alto)
            Dim a = c.ChartAreas(0)
            Dim sg As New Series("Gravitacional") With {.ChartType = SeriesChartType.Bar, .Color = ColGrav}
            Dim sd As New Series("Envolvente (con sismo)") With {.ChartType = SeriesChartType.Bar, .Color = ColDin,
                                                                 .IsValueShownAsLabel = True, .LabelFormat = "0.0", .Font = FC(6.5F), .LabelForeColor = ColTexto}
            sg("PointWidth") = "0.8" : sd("PointWidth") = "0.8"
            ' Barras horizontales: el primer punto queda abajo → se agregan de menor a mayor.
            For Each m In Enumerable.Reverse(lista)
                sg.Points.AddXY(EtiquetaALR(m), m.ALR_G * 100)
                Dim pt = sd.Points(sd.Points.AddXY(EtiquetaALR(m), m.ALR_D * 100))
                If m.ALR_D > d.LimALR.Limite Then pt.Color = ColLimite
            Next
            c.Series.Add(sg) : c.Series.Add(sd)
            a.AxisX.Interval = 1
            a.AxisX.MajorGrid.Enabled = False
            a.AxisX.LabelStyle.Font = FC(6.5F)
            a.AxisY.Title = "ALR = N / (f'c·Ag)  (%)"
            a.AxisY.Minimum = 0
            a.AxisY.Maximum = EjeALR(d, 1.12)
            a.AxisY.Interval = 10
            LineaRef(a.AxisY, d.LimALR.Moderado * 100, ColModerado, Nothing)
            LineaRef(a.AxisY, d.LimALR.Limite * 100, ColLimite, Nothing)
            LeyendaRefALR(c, d.LimALR)

            Dim n20 = d.ALR.Where(Function(m) m.ALR_D > d.LimALR.Moderado).Count()
            Dim n35 = d.ALR.Where(Function(m) m.ALR_D > d.LimALR.Limite).Count()
            Dim titulo = If(prot.Count > 0,
                            If(lista.Count < prot.Count, $"{lista.Count} de {prot.Count} protagónicos con mayor ALR", $"Muros protagónicos ({prot.Count})"),
                            $"{lista.Count} muros con mayor ALR")
            c.Titles.Add(New Title(titulo, Docking.Top) With {.Font = FC(7.5F, titulo:=True), .ForeColor = ColTexto})
            c.Titles.Add(New Title($"Todos los muros ({d.ALR.Count}): {n20} sobre {InformeEstadoMurosRedaccion.PctCorto(d.LimALR.Moderado)} · {n35} sobre {InformeEstadoMurosRedaccion.PctCorto(d.LimALR.Limite)} — detalle en anexos", Docking.Top) With {
                         .Font = FC(6.5F, FontStyle.Italic), .ForeColor = GraficosResumen.ColGris})
            Return Png(c)
        End Using
    End Function

    ''' <summary>
    ''' Anexo: ALR de TODOS los muros, X a la izquierda e Y a la derecha, barras horizontales de la
    ''' envolvente ordenadas de mayor a menor con la gravitacional como marca. Protagónicos en el
    ''' color de su dirección y con ★; los que superan el límite en rojo.
    ''' </summary>
    Public Shared Function ALRTodos(d As DatosInformeEstado) As Byte()
        If d.ALR.Count = 0 Then Return Nothing
        Dim porDir = {eDireccion.X, eDireccion.Y}.Select(Function(dr) d.ALR.Where(Function(m) m.Direccion = dr).
                                                     OrderByDescending(Function(m) m.ALR_D).ToList()).ToList()
        Dim nFilas = porDir.Max(Function(l) l.Count)
        Dim alto = Math.Min(23.0, 3.0 + 0.3 * nFilas)
        ' Letra según el alto de cada fila: 0.3 cm → 6 pt, entre 4.5 y 6.5 pt.
        Dim ptEtiqueta = CSng(Math.Max(4.5, Math.Min(6.5, (alto - 3.0) / Math.Max(1, nFilas) * 20)))
        Dim maxEje = EjeALR(d, 1.08)

        Using c = NuevoChart(ANCHO_PAGINA_CM, alto)
            c.ChartAreas.Clear()
            For k = 0 To 1
                Dim lista = porDir(k)
                Dim dirr = If(k = 0, eDireccion.X, eDireccion.Y)
                Dim a As New ChartArea("A" & k)
                EstilarArea(a)
                a.Position = New ElementPosition(k * 50, 6, 50, 88)
                a.AxisX.Interval = 1
                a.AxisX.MajorGrid.Enabled = False
                a.AxisX.LabelStyle.Font = FC(ptEtiqueta)
                a.AxisX.IsReversed = True    ' el mayor arriba
                a.AxisY.Minimum = 0 : a.AxisY.Maximum = maxEje : a.AxisY.Interval = 10
                a.AxisY.Title = "ALR (%)"
                LineaRef(a.AxisY, d.LimALR.Moderado * 100, ColModerado, Nothing)
                LineaRef(a.AxisY, d.LimALR.Limite * 100, ColLimite, Nothing)
                c.ChartAreas.Add(a)
                c.Titles.Add(New Title($"Dirección {dirr} ({lista.Count} muros)", Docking.Top) With {
                             .DockedToChartArea = a.Name, .IsDockedInsideChartArea = False, .Font = FC(7.5F, titulo:=True), .ForeColor = ColTexto})
                If lista.Count = 0 Then Continue For

                ' Gravitacional = barra delgada oscura DENTRO de la de la envolvente (Bar no admite Point en la misma área).
                Dim sd As New Series("Envolvente" & k) With {.ChartType = SeriesChartType.Bar, .ChartArea = a.Name, .IsVisibleInLegend = False}
                sd("PointWidth") = "0.8" : sd("DrawSideBySide") = "False"
                Dim sg As New Series("Grav" & k) With {.ChartType = SeriesChartType.Bar, .ChartArea = a.Name, .IsVisibleInLegend = False,
                                                       .Color = Color.FromArgb(40, 40, 40)}
                sg("PointWidth") = "0.25" : sg("DrawSideBySide") = "False"
                Dim colDir = If(dirr = eDireccion.X, ColX, ColY)
                For i = 0 To lista.Count - 1
                    Dim m = lista(i)
                    Dim eti = m.Label & If(m.Protagonico, " ★", "")
                    Dim pt = sd.Points(sd.Points.AddXY(i + 1, m.ALR_D * 100))
                    pt.AxisLabel = eti
                    pt.Color = If(m.ALR_D > d.LimALR.Limite, ColLimite, If(m.Protagonico, colDir, ColDemas))
                    sg.Points.AddXY(i + 1, m.ALR_G * 100)
                Next
                c.Series.Add(sd) : c.Series.Add(sg)
            Next
            ' Leyenda manual (las series son por panel).
            c.Legends(0).CustomItems.Add(New LegendItem("Protagónico X ★", ColX, ""))
            c.Legends(0).CustomItems.Add(New LegendItem("Protagónico Y ★", ColY, ""))
            c.Legends(0).CustomItems.Add(New LegendItem("Demás muros", ColDemas, ""))
            c.Legends(0).CustomItems.Add(New LegendItem($"Supera {InformeEstadoMurosRedaccion.PctCorto(d.LimALR.Limite)}", ColLimite, ""))
            c.Legends(0).CustomItems.Add(New LegendItem("Gravitacional (barra interior)", Color.FromArgb(40, 40, 40), ""))
            LeyendaRefALR(c, d.LimALR)
            Return Png(c)
        End Using
    End Function

    ''' <summary>ALR máximo por grupo (protagónicos / demás, X / Y), estático y dinámico.</summary>
    Public Shared Function ALRGrupos(d As DatosInformeEstado) As Byte()
        If d.ALR.Count = 0 Then Return Nothing
        Using c = NuevoChart(ANCHO_CELDA_CM, 7.2)
            Dim a = c.ChartAreas(0)
            Dim sg As New Series("Estático (gravitacional)") With {.ChartType = SeriesChartType.Column, .Color = ColGrav,
                .IsValueShownAsLabel = True, .LabelFormat = "0.0", .Font = FC(6.5F), .LabelForeColor = ColTexto}
            Dim sd As New Series("Dinámico (envolvente)") With {.ChartType = SeriesChartType.Column, .Color = ColDin,
                .IsValueShownAsLabel = True, .LabelFormat = "0.0", .Font = FC(6.5F), .LabelForeColor = ColTexto}
            For Each prot In {True, False}
                For Each dirr In {eDireccion.X, eDireccion.Y}
                    Dim g = d.ALR.Where(Function(x) x.Protagonico = prot AndAlso x.Direccion = dirr).ToList()
                    If g.Count = 0 Then Continue For
                    Dim cat = $"{If(prot, "Protagónicos", "Demás muros")} {dirr} ({g.Count})"
                    sg.Points.AddXY(cat, g.Max(Function(x) x.ALR_G) * 100)
                    Dim pt = sd.Points(sd.Points.AddXY(cat, g.Max(Function(x) x.ALR_D) * 100))
                    If g.Max(Function(x) x.ALR_D) > d.LimALR.Limite Then pt.Color = ColLimite
                Next
            Next
            c.Series.Add(sg) : c.Series.Add(sd)
            a.AxisX.MajorGrid.Enabled = False
            a.AxisX.Interval = 1
            a.AxisY.Title = "ALR máximo (%)"
            a.AxisY.Minimum = 0
            a.AxisY.Maximum = EjeALR(d, 1.2)
            a.AxisY.Interval = 10
            LineaRef(a.AxisY, d.LimALR.Moderado * 100, ColModerado, InformeEstadoMurosRedaccion.PctCorto(d.LimALR.Moderado))
            LineaRef(a.AxisY, d.LimALR.Limite * 100, ColLimite, InformeEstadoMurosRedaccion.PctCorto(d.LimALR.Limite))
            Return Png(c)
        End Using
    End Function

    ''' <summary>Muros por dirección que se dibujan en la figura de selección (más si hay protagónicos después).</summary>
    Private Const MUROS_EN_SELECCION As Integer = 30

    ' ═════════════════════════════════════════════════════════════════════════
    '  PROTAGÓNICOS: %Vb y acumulado, con el corte del criterio
    ' ═════════════════════════════════════════════════════════════════════════
    ''' <summary>
    ''' %Vb por muro (de mayor a menor) y %Vb acumulado, X e Y lado a lado. Protagónicos en el color
    ''' de su dirección; una línea vertical marca dónde corta el criterio y con qué acumulado.
    ''' Se rotulan los protagónicos y el primer muro después del corte.
    ''' </summary>
    Public Shared Function Protagonicos(d As DatosInformeEstado) As Byte()
        Dim porDir = {eDireccion.X, eDireccion.Y}.Select(Function(dr) d.Muros.Where(Function(m) m.Direccion = dr AndAlso m.PorcV > 0).
                                                     OrderByDescending(Function(m) m.PorcV).ToList()).ToList()
        If porDir.All(Function(l) l.Count = 0) Then Return Nothing
        Using c = NuevoChart(ANCHO_PAGINA_CM, 9.8)
            c.ChartAreas.Clear()
            For k = 0 To 1
                Dim lista = porDir(k)
                Dim dirr = If(k = 0, eDireccion.X, eDireccion.Y)
                Dim colDir = If(dirr = eDireccion.X, ColX, ColY)
                Dim a As New ChartArea("A" & k)
                EstilarArea(a)
                a.Position = New ElementPosition(k * 50, 7, 50, 77)
                a.AxisX.MajorGrid.Enabled = False
                ' Con muchos muros se dibujan los que deciden (y unos más); los demás se resumen bajo el eje.
                Dim ultimo = lista.FindLastIndex(Function(m) m.Protagonico OrElse m.AjusteManual <> 0)
                Dim nDib = Math.Min(lista.Count, Math.Max(MUROS_EN_SELECCION, ultimo + 4))
                a.AxisX.Minimum = 0.5 : a.AxisX.Maximum = Math.Max(1, nDib) + 0.5
                If nDib < lista.Count Then
                    a.AxisX.Title = $"Los otros {lista.Count - nDib} muros suman el {InformeEstadoMurosRedaccion.Pct(lista.Skip(nDib).Sum(Function(m) m.PorcV), 0)} del cortante"
                    a.AxisX.TitleFont = FC(6.5F, FontStyle.Italic)
                End If
                a.AxisX.LabelStyle.Font = FC(5.5F)
                a.AxisX.LabelStyle.Angle = -90
                a.AxisY.Title = "%Vb del muro"
                a.AxisY.Minimum = 0
                a.AxisY2.Enabled = AxisEnabled.True
                a.AxisY2.Minimum = 0 : a.AxisY2.Maximum = 100 : a.AxisY2.Interval = 20
                a.AxisY2.Title = "%Vb acumulado"
                a.AxisY2.MajorGrid.Enabled = False
                c.ChartAreas.Add(a)

                Dim nProt = lista.Where(Function(m) m.Protagonico).Count()
                Dim acumProt = lista.Where(Function(m) m.Protagonico).Sum(Function(m) m.PorcV) * 100
                c.Titles.Add(New Title($"Dirección {dirr}: {nProt} de {lista.Count} muros protagónicos ({InformeEstadoMurosRedaccion.N(acumProt, 0)} % del cortante)",
                                       Docking.Top) With {.DockedToChartArea = a.Name, .IsDockedInsideChartArea = False,
                                                          .Font = FC(7.5F, titulo:=True), .ForeColor = ColTexto})
                If lista.Count = 0 Then Continue For

                Dim sb As New Series("Barras" & k) With {.ChartType = SeriesChartType.Column, .ChartArea = a.Name, .IsVisibleInLegend = False}
                sb("PointWidth") = "0.8"
                Dim sa As New Series("Acum" & k) With {.ChartType = SeriesChartType.Line, .ChartArea = a.Name, .YAxisType = AxisType.Secondary,
                                                       .Color = ColTexto, .BorderWidth = Trazo(1.4F), .IsVisibleInLegend = False}
                Dim acum As Double = 0
                Dim rotular = Function(i As Integer) lista(i).Protagonico OrElse lista(i).AjusteManual <> 0 OrElse (i > 0 AndAlso lista(i - 1).Protagonico) OrElse nDib <= MUROS_EN_SELECCION
                ' Con muchos muros los nombres no caben (2 mm cada uno): uno de cada cadaK; los ajustados a mano, siempre.
                Dim cadaK = Math.Max(1, CInt(Math.Ceiling(2.0 * nDib / 62.0)))
                Dim ultimoRotulo = -cadaK
                sa.Points.AddXY(0.5, 0)
                For i = 0 To nDib - 1
                    Dim m = lista(i)
                    Dim pt = sb.Points(sb.Points.AddXY(i + 1, m.PorcV * 100))
                    pt.Color = If(m.Protagonico, colDir, ColDemas)
                    acum += m.PorcV * 100
                    sa.Points.AddXY(i + 1, acum)
                    Dim cabe = i - ultimoRotulo >= cadaK AndAlso
                               Not lista.Skip(i + 1).Take(cadaK - 1).Any(Function(x) x.AjusteManual <> 0)
                    If m.AjusteManual <> 0 OrElse (rotular(i) AndAlso cabe) Then ultimoRotulo = i
                    If ultimoRotulo = i Then a.AxisX.CustomLabels.Add(New CustomLabel(i + 0.5, i + 1.5, m.Label & If(m.AjusteManual > 0, " (+)", If(m.AjusteManual < 0, " (–)", "")), 0, LabelMarkStyle.None))
                Next
                c.Series.Add(sb) : c.Series.Add(sa)
                ' Umbrales del criterio sobre el eje del acumulado: como series, para que queden encima de las barras.
                For Each u In {Tuple.Create("Min" & k, d.Criterio.Minimo, ColModerado), Tuple.Create("Tope" & k, d.Criterio.Maximo, ColLimite)}
                    Dim su As New Series(u.Item1) With {.ChartType = SeriesChartType.Line, .ChartArea = a.Name, .YAxisType = AxisType.Secondary,
                                                        .Color = u.Item3, .BorderWidth = Trazo(1.2F), .BorderDashStyle = ChartDashStyle.Dash, .IsVisibleInLegend = False}
                    su.Points.AddXY(0.5, u.Item2 * 100) : su.Points.AddXY(nDib + 0.5, u.Item2 * 100)
                    c.Series.Add(su)
                Next
                ' Con ajustes a mano los protagónicos pueden no ser los primeros: ahí no hay un corte que marcar.
                Dim contiguos = lista.Take(nProt).All(Function(m) m.Protagonico)
                If nProt > 0 AndAlso nProt < nDib AndAlso contiguos Then
                    a.AxisX.StripLines.Add(New StripLine With {
                        .IntervalOffset = nProt + 0.5, .StripWidth = 0, .BorderColor = ColTexto, .BorderWidth = Trazo(1.2F),
                        .BorderDashStyle = ChartDashStyle.Dot})
                End If
            Next
            c.Legends(0).CustomItems.Add(New LegendItem("Protagónico X", ColX, ""))
            c.Legends(0).CustomItems.Add(New LegendItem("Protagónico Y", ColY, ""))
            c.Legends(0).CustomItems.Add(New LegendItem("Demás muros", ColDemas, ""))
            Dim li As New LegendItem With {.Name = "%Vb acumulado", .ImageStyle = LegendImageStyle.Line, .Color = ColTexto, .BorderWidth = Trazo(1.4F)}
            c.Legends(0).CustomItems.Add(li)
            For Each u In {Tuple.Create("Mínimo " & InformeEstadoMurosRedaccion.PctCorto(d.Criterio.Minimo), ColModerado),
                           Tuple.Create("Tope " & InformeEstadoMurosRedaccion.PctCorto(d.Criterio.Maximo), ColLimite)}
                c.Legends(0).CustomItems.Add(New LegendItem With {.Name = u.Item1, .ImageStyle = LegendImageStyle.Line, .Color = u.Item2,
                                                                  .BorderWidth = Trazo(1.2F), .BorderDashStyle = ChartDashStyle.Dash})
            Next
            If d.Muros.Any(Function(m) m.AjusteManual <> 0) Then
                c.Titles.Add(New Title("(+) incluido   (–) retirado por criterio del ingeniero", Docking.Bottom) With {
                             .Font = FC(6.5F, FontStyle.Italic), .ForeColor = ColTexto})
            End If
            Return Png(c)
        End Using
    End Function

    ' ═════════════════════════════════════════════════════════════════════════
    '  PLANTAS
    ' ═════════════════════════════════════════════════════════════════════════
    Public Enum ModoPlanta
        Protagonicos
        Espesores
    End Enum

    ''' <summary>Planta con muros protagónicos (X azul, Y naranja, demás gris) y su nomenclatura.</summary>
    Public Shared Function PlantaProtagonicos(d As DatosInformeEstado) As Byte()
        Return Planta(d, ModoPlanta.Protagonicos)
    End Function

    ''' <summary>Planta con el espesor de cada muro en la base (color fijo por espesor).</summary>
    Public Shared Function PlantaEspesores(d As DatosInformeEstado) As Byte()
        Return Planta(d, ModoPlanta.Espesores)
    End Function

    ''' <summary>
    ''' Planta a escala con el lienzo en la proporción del edificio (antes 900×650 fijo: media página
    ''' en blanco con un edificio alargado). Rótulos sin encimarse: se prueban varias posiciones
    ''' alrededor del muro y se descarta la que choca con otro rótulo o muro; los protagónicos
    ''' siempre se rotulan. Cotas fuera del dibujo.
    ''' </summary>
    Public Shared Function Planta(d As DatosInformeEstado, modo As ModoPlanta) As Byte()
        Dim muros = d.Muros.Where(Function(m) m.Planta.Width > 0 AndAlso m.Planta.Height > 0).ToList()
        If muros.Count = 0 Then Return Nothing
        Dim x0 = muros.Min(Function(m) m.Planta.Left), x1 = muros.Max(Function(m) m.Planta.Right)
        Dim y0 = muros.Min(Function(m) m.Planta.Top), y1 = muros.Max(Function(m) m.Planta.Bottom)
        Dim lx = Math.Max(0.1, x1 - x0), ly = Math.Max(0.1, y1 - y0)

        Const MARGEN_IZQ_CM As Double = 1.3, MARGEN_DER_CM As Double = 0.6, MARGEN_SUP_CM As Double = 0.6, MARGEN_INF_CM As Double = 2.0
        Dim anchoDib = ANCHO_PAGINA_CM - MARGEN_IZQ_CM - MARGEN_DER_CM
        Dim altoDib = anchoDib * ly / lx
        If altoDib > 17 Then altoDib = 17 : anchoDib = altoDib * lx / ly
        If altoDib < 3 Then altoDib = 3
        Dim anchoCm = anchoDib + MARGEN_IZQ_CM + MARGEN_DER_CM
        Dim altoCm = altoDib + MARGEN_SUP_CM + MARGEN_INF_CM
        Dim esc = Math.Min(Px(anchoDib) / lx, Px(altoDib) / ly)
        Dim ox = Px(MARGEN_IZQ_CM) + (Px(anchoDib) - lx * esc) / 2
        Dim oyTop = Px(MARGEN_SUP_CM) + (Px(altoDib) - ly * esc) / 2
        Dim aPx = Function(x As Double) CSng(ox + (x - x0) * esc)
        Dim aPy = Function(y As Double) CSng(oyTop + (y1 - y) * esc)   ' Y de ETABS hacia arriba

        Dim tws = EspesoresDelProyecto(d)
        Dim colorDe = Function(m As MuroInforme) As Color
                          If modo = ModoPlanta.Espesores Then
                              Return If(Double.IsNaN(m.TwBase), ColDemas, ColorEspesor(m.TwBase, tws))
                          End If
                          If Not m.Protagonico Then Return ColDemas
                          Return If(m.Direccion = eDireccion.X, ColX, ColY)
                      End Function

        Using bmp = Lienzo(anchoCm, altoCm), g = Grafico(bmp)
            ' Muros (grosor mínimo visible de 0.5 mm); protagónicos encima.
            Dim minimo = Mm(0.5)
            Dim rects As New List(Of RectangleF)
            Dim pares As New List(Of Tuple(Of MuroInforme, RectangleF))
            For Each m In muros.OrderBy(Function(mm) If(modo = ModoPlanta.Protagonicos AndAlso mm.Protagonico, 1, 0))
                Dim r = RectangleF.FromLTRB(aPx(m.Planta.Left), aPy(m.Planta.Bottom), aPx(m.Planta.Right), aPy(m.Planta.Top))
                If r.Width < minimo Then r = New RectangleF(r.X + r.Width / 2 - minimo / 2, r.Y, minimo, r.Height)
                If r.Height < minimo Then r = New RectangleF(r.X, r.Y + r.Height / 2 - minimo / 2, r.Width, minimo)
                Using b As New SolidBrush(colorDe(m))
                    g.FillRectangle(b, r)
                End Using
                rects.Add(r)
                pares.Add(Tuple.Create(m, r))
            Next

            ' Rótulos
            Dim ocupados As New List(Of RectangleF)(rects.Select(Function(r) RectangleF.Inflate(r, Mm(0.15), Mm(0.15))))
            Dim omitidos = 0
            Using f = FG(5.5F), fb = FG(5.5F, FontStyle.Bold), brTxt As New SolidBrush(ColTexto), halo As New SolidBrush(Color.FromArgb(215, Color.White))
                For Each t In pares.OrderByDescending(Function(x) x.Item1.Protagonico).ToList()
                    Dim m = t.Item1, r = t.Item2
                    Dim fuente = If(m.Protagonico, fb, f)
                    Dim sz = g.MeasureString(m.Label, fuente)
                    Dim w = sz.Width, h = sz.Height * 0.9F
                    Dim gap = Mm(0.3)
                    Dim candidatos As New List(Of RectangleF)
                    If r.Width >= r.Height Then   ' muro en X: arriba / abajo, centrado y a los extremos
                        For Each fx In {0.5F, 0.15F, 0.85F}
                            Dim posX = r.X + r.Width * fx - w / 2
                            candidatos.Add(New RectangleF(posX, r.Y - h - gap, w, h))
                            candidatos.Add(New RectangleF(posX, r.Bottom + gap, w, h))
                        Next
                    Else                          ' muro en Y: derecha / izquierda, centro y extremos
                        For Each fy In {0.5F, 0.2F, 0.8F}
                            Dim posY = r.Y + r.Height * fy - h / 2
                            candidatos.Add(New RectangleF(r.Right + gap, posY, w, h))
                            candidatos.Add(New RectangleF(r.X - w - gap, posY, w, h))
                        Next
                    End If
                    Dim lienzoR As New RectangleF(0, 0, bmp.Width, bmp.Height - Px(MARGEN_INF_CM) + Mm(2))
                    Dim elegido = candidatos.Cast(Of RectangleF?)().FirstOrDefault(
                        Function(cand) lienzoR.Contains(cand.Value) AndAlso Not ocupados.Any(Function(o) o.IntersectsWith(cand.Value)))
                    If Not elegido.HasValue Then
                        If Not m.Protagonico Then omitidos += 1 : Continue For
                        elegido = candidatos(0)
                    End If
                    Dim e = elegido.Value
                    g.FillRectangle(halo, e)
                    g.DrawString(m.Label, fuente, brTxt, e.X, e.Y - sz.Height * 0.05F)
                    ocupados.Add(e)
                Next
            End Using

            ' Cotas (fuera del dibujo)
            Dim bx1 = aPx(x0), bx2 = aPx(x1), by1 = aPy(y1), by2 = aPy(y0)
            Cota(g, bx1, by2 + Mm(5.5), bx2, by2 + Mm(5.5), $"{InformeEstadoMurosRedaccion.N(lx, 1)} m", False)
            Cota(g, bx1 - Mm(5.5), by1, bx1 - Mm(5.5), by2, $"{InformeEstadoMurosRedaccion.N(ly, 1)} m", True)

            ' Leyenda
            Dim items As New List(Of Tuple(Of String, Color))
            If modo = ModoPlanta.Espesores Then
                For Each tw In tws.Where(Function(t) muros.Any(Function(m) Math.Abs(m.TwBase - t) < 0.005)).OrderByDescending(Function(t) t)
                    items.Add(Tuple.Create(NombreTw(tw), ColorEspesor(tw, tws)))
                Next
            Else
                items.Add(Tuple.Create("Protagónicos X", ColX))
                items.Add(Tuple.Create("Protagónicos Y", ColY))
                items.Add(Tuple.Create("Demás muros", ColDemas))
            End If
            Dim yLey = bmp.Height - Mm(7)
            Leyenda(g, items, bmp.Width / 2.0F, yLey)
            If omitidos > 0 Then
                Using f = FG(6, FontStyle.Italic), br As New SolidBrush(GraficosResumen.ColGris)
                    Dim txt = $"{omitidos} muros sin rótulo por falta de espacio (ver figura de selección de protagónicos y anexos)."
                    Dim sz = g.MeasureString(txt, f)
                    g.DrawString(txt, f, br, bmp.Width / 2.0F - sz.Width / 2, yLey + Mm(4))
                End Using
            End If
            Return PngDe(bmp)
        End Using
    End Function

    ' ═════════════════════════════════════════════════════════════════════════
    '  ESPESORES
    ' ═════════════════════════════════════════════════════════════════════════
    ''' <summary>Porcentaje de muros por espesor de base, por dirección y tipo (barras 100 % apiladas).</summary>
    Public Shared Function EspesoresPorcentaje(d As DatosInformeEstado) As Byte()
        Dim muros = d.EspesorPorMuro.Where(Function(m) Not Double.IsNaN(m.TwBase)).ToList()
        If muros.Count = 0 Then Return Nothing
        Dim todos = EspesoresDelProyecto(d)
        If todos.Count = 0 Then todos = muros.Select(Function(m) m.TwBase).Distinct().OrderBy(Function(t) t).ToList()
        Dim tws = muros.Select(Function(m) Math.Round(m.TwBase, 2)).Distinct().OrderByDescending(Function(t) t).ToList()
        Dim grupos As New List(Of Tuple(Of String, List(Of EspesorMuroInforme)))
        For Each prot In {False, True}            ' barras horizontales: el primero queda abajo
            For Each dirr In {eDireccion.Y, eDireccion.X}
                Dim g = muros.Where(Function(m) m.Protagonico = prot AndAlso m.Direccion = dirr).ToList()
                If g.Count > 0 Then grupos.Add(Tuple.Create($"{If(prot, "Protagónicos", "Demás muros")} {dirr} ({g.Count})", g))
            Next
        Next
        Using c = NuevoChart(ANCHO_CELDA_CM, Math.Min(7.5, 2.6 + 1.1 * grupos.Count))
            Dim a = c.ChartAreas(0)
            For Each tw In tws
                Dim col = ColorEspesor(tw, todos)
                Dim s As New Series(NombreTw(tw)) With {
                    .ChartType = SeriesChartType.StackedBar100, .Color = col,
                    .IsValueShownAsLabel = True, .LabelFormat = "0'%'", .LabelForeColor = TextoSobre(col), .Font = FC(6.5F, FontStyle.Bold)}
                s("PointWidth") = "0.65"
                For Each g In grupos
                    Dim pctV = 100.0 * g.Item2.Where(Function(m) Math.Abs(m.TwBase - tw) < 0.005).Count() / g.Item2.Count
                    Dim pt = s.Points(s.Points.AddXY(g.Item1, pctV))
                    If pctV < 7 Then pt.IsValueShownAsLabel = False
                Next
                c.Series.Add(s)
            Next
            a.AxisX.MajorGrid.Enabled = False
            a.AxisX.Interval = 1
            a.AxisY.Title = "% de muros según su espesor en la base"
            a.AxisY.Interval = 20
            Return Png(c)
        End Using
    End Function

    ''' <summary>
    ''' Alzado de los muros protagónicos: una columna por muro, cada tramo a su altura REAL y del
    ''' color de su espesor; el eje vertical rotulado por piso. Muestra en qué piso cambia cada muro
    ''' (antes eran barras apiladas de "número de pisos", que no decían dónde).
    ''' </summary>
    Public Shared Function EspesorAltura(d As DatosInformeEstado) As Byte()
        Dim prot = d.Muros.Where(Function(m) m.Protagonico AndAlso m.Tramos.Count > 0).
                           OrderBy(Function(m) m.Direccion).ThenBy(Function(m) m.Label, New ComparadorNatural()).ToList()
        If prot.Count = 0 Then Return Nothing
        Dim tws = EspesoresDelProyecto(d)
        Dim zMin = prot.Min(Function(m) m.Tramos.Min(Function(t) t.ZBot))
        Dim zMax = prot.Max(Function(m) m.Tramos.Max(Function(t) t.ZTop))
        If zMax <= zMin Then Return Nothing

        Const ANCHO_CM As Double = ANCHO_PAGINA_CM, ALTO_CM As Double = 10.5
        Dim izq = Mm(14), der = Mm(3), sup = Mm(9), inf = Mm(12)
        Using bmp = Lienzo(ANCHO_CM, ALTO_CM), g = Grafico(bmp)
            Dim anchoUtil = bmp.Width - izq - der, altoUtil = bmp.Height - sup - inf
            Dim aY = Function(z As Double) CSng(sup + altoUtil * (1 - (z - zMin) / (zMax - zMin)))
            Dim paso = anchoUtil / prot.Count
            Dim anchoCol = CSng(Math.Min(paso * 0.7, Mm(9)))

            ' Pisos: rejilla y rótulos (uno cada k)
            Dim pisos = d.Pisos.Where(Function(p) p.ZTop > zMin AndAlso p.ZBot < zMax).OrderBy(Function(p) p.ZBot).ToList()
            Dim k = Math.Max(1, CInt(Math.Ceiling(pisos.Count / 16.0)))
            Using pRej As New Pen(ColRejilla, Mm(0.15)), f = FG(6.5F), br As New SolidBrush(ColTexto)
                For i = 0 To pisos.Count - 1
                    Dim y = aY(pisos(i).ZBot)
                    g.DrawLine(pRej, izq, y, bmp.Width - der, y)
                    If i Mod k = 0 OrElse i = pisos.Count - 1 Then
                        Dim ymid = (aY(pisos(i).ZBot) + aY(pisos(i).ZTop)) / 2
                        Dim sz = g.MeasureString(pisos(i).Nombre, f)
                        g.DrawString(pisos(i).Nombre, f, br, izq - sz.Width - Mm(1), ymid - sz.Height / 2)
                    End If
                Next
            End Using
            Using f = FG(7.5F, titulo:=True), br As New SolidBrush(ColTexto)
                TextoVertical(g, "Piso", f, br, Mm(3), sup + altoUtil / 2)
            End Using

            ' Columnas por muro
            Using f = FG(6), fb = FG(6, FontStyle.Bold), pBorde As New Pen(Color.White, Mm(0.12))
                For i = 0 To prot.Count - 1
                    Dim m = prot(i)
                    Dim cx = izq + paso * (i + 0.5F)
                    For Each t In m.Tramos
                        Dim yTop = aY(t.ZTop), yBot = aY(t.ZBot)
                        Using b As New SolidBrush(ColorEspesor(t.Tw, tws))
                            g.FillRectangle(b, cx - anchoCol / 2, yTop, anchoCol, yBot - yTop)
                        End Using
                        g.DrawLine(pBorde, cx - anchoCol / 2, yBot, cx + anchoCol / 2, yBot)
                    Next
                    Using br As New SolidBrush(If(m.Direccion = eDireccion.X, ColX, ColY))
                        Dim st = g.Save()
                        g.TranslateTransform(cx, sup + altoUtil + Mm(1))
                        g.RotateTransform(-90)
                        Dim sz = g.MeasureString(m.Label, fb)
                        g.DrawString(m.Label, fb, br, -sz.Width, -sz.Height / 2)
                        g.Restore(st)
                    End Using
                Next
            End Using

            ' Leyenda arriba: espesores + dirección del rótulo
            Dim items = tws.Where(Function(t) prot.Any(Function(m) m.Tramos.Any(Function(x) Math.Abs(x.Tw - t) < 0.005))).OrderByDescending(Function(t) t).
                            Select(Function(t) Tuple.Create(NombreTw(t), ColorEspesor(t, tws))).ToList()
            items.Add(Tuple.Create("rótulo X", ColX))
            items.Add(Tuple.Create("rótulo Y", ColY))
            Leyenda(g, items, bmp.Width / 2.0F, Mm(2.5))
            Return PngDe(bmp)
        End Using
    End Function

    ' ═════════════════════════════════════════════════════════════════════════
    '  FACTOR DE FORMA
    ' ═════════════════════════════════════════════════════════════════════════
    ''' <summary>
    ''' Huella de los muros con su envolvente y las cotas BL y BT y, si hay tabla de ETABS, debajo la
    ''' relación Δmáx/Δprom por piso con los límites 1.2 y 1.4 (torsión).
    ''' </summary>
    Public Shared Function FactorForma(d As DatosInformeEstado) As Byte()
        Dim planta = HuellaEnPlanta(d)
        Dim tor = TorsionPorPiso(d)
        If planta Is Nothing OrElse tor Is Nothing Then Return If(planta, tor)
        Using msA As New MemoryStream(planta), msB As New MemoryStream(tor), imA As New Bitmap(msA), imB As New Bitmap(msB)
            Using bmp As New Bitmap(Math.Max(imA.Width, imB.Width), imA.Height + imB.Height)
                bmp.SetResolution(DPI, DPI)
                Using g = Graphics.FromImage(bmp)
                    g.Clear(Color.White)
                    g.DrawImage(imA, New Rectangle(0, 0, imA.Width, imA.Height), 0, 0, imA.Width, imA.Height, GraphicsUnit.Pixel)
                    g.DrawImage(imB, New Rectangle(0, imA.Height, imB.Width, imB.Height), 0, 0, imB.Width, imB.Height, GraphicsUnit.Pixel)
                End Using
                Return PngDe(bmp)
            End Using
        End Using
    End Function

    ''' <summary>Δmáx/Δprom por piso (mayor entre los casos de sismo de la dirección). Nothing sin datos.</summary>
    Private Shared Function TorsionPorPiso(d As DatosInformeEstado) As Byte()
        If d.TorsionX.Count = 0 AndAlso d.TorsionY.Count = 0 Then Return Nothing
        Using c = NuevoChart(ANCHO_CELDA_CM, 5.2)
            Dim a = c.ChartAreas(0)
            Dim pisos = d.TorsionX.Concat(d.TorsionY).GroupBy(Function(p) p.Piso, StringComparer.OrdinalIgnoreCase).
                          Select(Function(gr) gr.First()).OrderBy(Function(p) p.Z).ToList()
            Dim maxV = Math.Max(MurosTorsionService.LIMITE_EXTREMA, d.TorsionX.Concat(d.TorsionY).Max(Function(p) p.Relacion))
            a.AxisX.Minimum = 1
            a.AxisX.Interval = If(maxV > 2.5, 0.5, 0.1)
            a.AxisX.Maximum = Math.Ceiling(Math.Round((maxV + 0.05) / a.AxisX.Interval, 6)) * a.AxisX.Interval
            a.AxisX.LabelStyle.Format = "0.0"
            a.AxisX.Title = "Deriva máxima / deriva promedio"
            a.AxisY.Minimum = 0.5 : a.AxisY.Maximum = pisos.Count + 0.5
            a.AxisY.MajorGrid.Enabled = False
            a.AxisY.MajorTickMark.Enabled = False
            a.AxisY.Title = "Piso"
            Dim k = Math.Max(1, CInt(Math.Ceiling(pisos.Count / 9.0)))
            For i = pisos.Count - 1 To 0 Step -1
                If (pisos.Count - 1 - i) Mod k <> 0 Then Continue For
                a.AxisY.CustomLabels.Add(New CustomLabel(i + 1 - k / 2.0, i + 1 + k / 2.0, pisos(i).Piso, 0, LabelMarkStyle.None))
            Next
            For Each par In {Tuple.Create("X", d.TorsionX, ColX), Tuple.Create("Y", d.TorsionY, ColY)}
                If par.Item2.Count = 0 Then Continue For
                Dim s As New Series($"{par.Item1}: máx. {InformeEstadoMurosRedaccion.N(par.Item2.Max(Function(p) p.Relacion))}") With {
                    .ChartType = SeriesChartType.Line, .Color = par.Item3, .BorderWidth = Trazo(1.6F),
                    .MarkerStyle = MarkerStyle.Circle, .MarkerSize = Trazo(3.5F)}
                For Each p In par.Item2.OrderBy(Function(x) x.Z)
                    Dim nombre = p.Piso
                    s.Points.AddXY(Math.Max(1, p.Relacion), pisos.FindIndex(Function(x) x.Piso.Equals(nombre, StringComparison.OrdinalIgnoreCase)) + 1)
                Next
                c.Series.Add(s)
            Next
            For Each lim In {Tuple.Create(MurosTorsionService.LIMITE_IRREGULAR, "irregular (1,2)", ColModerado),
                             Tuple.Create(MurosTorsionService.LIMITE_EXTREMA, "extrema (1,4)", ColLimite)}
                Dim s As New Series(lim.Item2) With {.ChartType = SeriesChartType.Line, .Color = lim.Item3,
                                                     .BorderWidth = Trazo(1.2F), .BorderDashStyle = ChartDashStyle.Dash}
                s.Points.AddXY(lim.Item1, a.AxisY.Minimum) : s.Points.AddXY(lim.Item1, a.AxisY.Maximum)
                c.Series.Add(s)
            Next
            c.Titles.Add(New Title("Torsión por piso (sismo en cada dirección)", Docking.Top) With {.Font = FC(7.5F, titulo:=True), .ForeColor = ColTexto})
            Return Png(c)
        End Using
    End Function

    Private Shared Function HuellaEnPlanta(d As DatosInformeEstado) As Byte()
        If d.Huella.Count = 0 OrElse d.LargoX <= 0 OrElse d.LargoY <= 0 Then Return Nothing
        ' Alto a la medida de la planta (una muy alargada dejaba media figura en blanco); con torsión debajo, tope 5.6 cm.
        Const ANCHO_CM As Double = ANCHO_CELDA_CM
        Dim tope = If(d.TorsionX.Count + d.TorsionY.Count > 0, 5.6, 7.0)
        Dim ALTO_CM = Math.Max(4.2, Math.Min(tope, 2.4 + (ANCHO_CM - 1.4) * d.LargoY / d.LargoX))
        Using bmp = Lienzo(ANCHO_CM, ALTO_CM), g = Grafico(bmp)
            Dim izq = Mm(10), der = Mm(4), sup = Mm(9), inf = Mm(15)
            Dim x0 = d.Huella.Min(Function(r) r.Left), y0 = d.Huella.Min(Function(r) r.Top)
            Dim esc = Math.Min((bmp.Width - izq - der) / d.LargoX, (bmp.Height - sup - inf) / d.LargoY)
            Dim ox = izq + ((bmp.Width - izq - der) - d.LargoX * esc) / 2
            Dim oy = sup + ((bmp.Height - sup - inf) - d.LargoY * esc) / 2
            Dim aPx = Function(x As Double) CSng(ox + (x - x0) * esc)
            Dim aPy = Function(y As Double) CSng(oy + (y0 + d.LargoY - y) * esc)

            Dim rx1 = aPx(x0), rx2 = aPx(x0 + d.LargoX), ry1 = aPy(y0 + d.LargoY), ry2 = aPy(y0)
            Using pen As New Pen(ColEje, Mm(0.25)) With {.DashStyle = DashStyle.Dash}, fondo As New SolidBrush(Color.FromArgb(244, 246, 248))
                g.FillRectangle(fondo, rx1, ry1, rx2 - rx1, ry2 - ry1)
                g.DrawRectangle(pen, rx1, ry1, rx2 - rx1, ry2 - ry1)
            End Using
            Dim minimo = Mm(0.45)
            Using bx As New SolidBrush(ColX), byy As New SolidBrush(ColY)
                For Each r In d.Huella
                    Dim a = aPx(r.Left), b = aPy(r.Bottom)
                    Dim w = Math.Max(minimo, CSng(r.Width * esc)), h = Math.Max(minimo, CSng(r.Height * esc))
                    g.FillRectangle(If(r.Width >= r.Height, bx, byy), a, b, w, h)
                Next
            End Using
            ' BL = dimensión mayor, BT = menor.
            Dim xEsL = d.LargoX >= d.LargoY
            Cota(g, rx1, ry2 + Mm(4), rx2, ry2 + Mm(4), $"{If(xEsL, "BL", "BT")} = {InformeEstadoMurosRedaccion.N(d.LargoX, 1)} m", False)
            Cota(g, rx1 - Mm(4), ry1, rx1 - Mm(4), ry2, $"{If(xEsL, "BT", "BL")} = {InformeEstadoMurosRedaccion.N(d.LargoY, 1)} m", True)
            Dim muyAlargada = InformeEstadoMurosRedaccion.EsMuyAlargada(d)
            Using ft = FG(9, FontStyle.Bold, titulo:=True), br As New SolidBrush(If(muyAlargada, ColLimite, ColTexto))
                Dim tit = $"BL/BT = {InformeEstadoMurosRedaccion.N(d.FactorForma)}" &
                          If(muyAlargada, $"  ≥ {InformeEstadoMurosRedaccion.N(InformeEstadoMurosRedaccion.FACTOR_FORMA_ADVERTENCIA, 1)} — planta muy alargada", "")
                Dim sz = g.MeasureString(tit, ft)
                g.DrawString(tit, ft, br, bmp.Width / 2.0F - sz.Width / 2, Mm(1.5))
            End Using
            Leyenda(g, New List(Of Tuple(Of String, Color)) From {Tuple.Create("Muros en X", ColX), Tuple.Create("Muros en Y", ColY)},
                    bmp.Width / 2.0F, bmp.Height - Mm(5))
            Return PngDe(bmp)
        End Using
    End Function

    ''' <summary>Orden natural de rótulos (M2 antes que M10).</summary>
    Private Class ComparadorNatural
        Implements IComparer(Of String)
        Public Function Compare(a As String, b As String) As Integer Implements IComparer(Of String).Compare
            Dim rx As New System.Text.RegularExpressions.Regex("\d+|\D+")
            Dim pa = rx.Matches(If(a, "")), pb = rx.Matches(If(b, ""))
            For i = 0 To Math.Min(pa.Count, pb.Count) - 1
                Dim sa = pa(i).Value, sb = pb(i).Value
                Dim na As Long, nb As Long
                Dim r As Integer
                If Long.TryParse(sa, na) AndAlso Long.TryParse(sb, nb) Then r = na.CompareTo(nb) Else r = String.Compare(sa, sb, StringComparison.OrdinalIgnoreCase)
                If r <> 0 Then Return r
            Next
            Return pa.Count.CompareTo(pb.Count)
        End Function
    End Class

End Class
