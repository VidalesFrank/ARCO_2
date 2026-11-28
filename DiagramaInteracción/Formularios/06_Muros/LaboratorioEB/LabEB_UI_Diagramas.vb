Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

Namespace LaboratorioEB

    Public Class ColumnaDiagrama
        Public Id As String, Titulo As String, Unidad As String
        Public Peso As Single = 1
        Public Visible As Boolean = True
        Public Rect As RectangleF          ' área de trazado (se recalcula al pintar)
        Public XMin As Double, XMax As Double, Paso As Double
    End Class

    ''' <summary>
    ''' Diagramas verticales sincronizados del laboratorio (GDI+ propio, antialias, DPI real).
    ''' Todas las columnas comparten el eje z. Al pasar el cursor: línea guía en todas las
    ''' columnas, valor en cada una y una tarjeta con la información del nivel.
    ''' </summary>
    Public Class LabEBDiagramas
        Inherits Control

        Public Property Tema As TemaLab = TemaLab.Oscuro()
        Public Property Escala As Single = 1.0F
        Public Property Evaluacion As EvaluacionLabEB
        Public Property Todos As Dictionary(Of String, EvaluacionLabEB)
        Public Property Comparar As Boolean
        Public Property Parametros As ParametrosLabEB
        Public Property NivelSeleccionado As Integer
        Public Event NivelClic(i As Integer)
        Public Event NivelHover(i As Integer)     ' -1 al salir

        Public ReadOnly Columnas As New List(Of ColumnaDiagrama) From {
            New ColumnaDiagrama With {.Id = "ALZ", .Titulo = "Alzado", .Unidad = "deformada amplificada", .Peso = 0.95F},
            New ColumnaDiagrama With {.Id = "U", .Titulo = "Desplazamiento", .Unidad = "u [mm]", .Peso = 1.05F},
            New ColumnaDiagrama With {.Id = "PHI", .Titulo = "Curvatura", .Unidad = "φ [10⁻³ / m]", .Peso = 1.1F},
            New ColumnaDiagrama With {.Id = "C", .Titulo = "Eje neutro", .Unidad = "C · Clim [m]", .Peso = 1.3F},
            New ColumnaDiagrama With {.Id = "R", .Titulo = "Índice de demanda", .Unidad = "C / Clim", .Peso = 1.35F},
            New ColumnaDiagrama With {.Id = "EPS", .Titulo = "Deformación", .Unidad = "εc [‰]", .Peso = 0.95F},
            New ColumnaDiagrama With {.Id = "EB", .Titulo = "Borde (EB)", .Unidad = "izq. · der.", .Peso = 0.85F}}

        Private _mouse As Point = New Point(-1, -1)
        Private _hoverNivel As Integer = -1
        Private _y0 As Single, _y1 As Single, _zMin As Double, _zMax As Double

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
            Cursor = Cursors.Cross
        End Sub

        Private Function E(v As Single) As Single
            Return v * Escala
        End Function

        Private Function Fuente(pt As Single, Optional estilo As FontStyle = FontStyle.Regular, Optional familia As String = "Segoe UI") As Font
            Return DibujoLab.Fuente(pt, Escala, estilo, familia)
        End Function

        ' ── Interacción ──────────────────────────────────────────────────
        Protected Overrides Sub OnMouseMove(ev As MouseEventArgs)
            MyBase.OnMouseMove(ev)
            _mouse = ev.Location
            Dim n = NivelEnY(ev.Y)
            If n <> _hoverNivel Then _hoverNivel = n : RaiseEvent NivelHover(n)
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseLeave(ev As EventArgs)
            MyBase.OnMouseLeave(ev)
            _mouse = New Point(-1, -1) : _hoverNivel = -1
            RaiseEvent NivelHover(-1)
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseClick(ev As MouseEventArgs)
            MyBase.OnMouseClick(ev)
            Dim n = NivelEnY(ev.Y)
            If n >= 0 Then RaiseEvent NivelClic(n)
        End Sub

        Private Function NivelEnY(y As Integer) As Integer
            If Evaluacion Is Nothing OrElse _y1 <= _y0 Then Return -1
            If y < _y0 - E(6) OrElse y > _y1 + E(6) Then Return -1
            Dim z = _zMin + (_y1 - y) / (_y1 - _y0) * (_zMax - _zMin)
            Dim mejor = -1, dmin = Double.MaxValue
            For i = 0 To Evaluacion.Muro.Niveles.Count - 1
                Dim d = Math.Abs(Evaluacion.Muro.Niveles(i).Z - z)
                If d < dmin Then dmin = d : mejor = i
            Next
            Return mejor
        End Function

        Private Function YdeZ(z As Double) As Single
            Return CSng(_y1 - (z - _zMin) / (_zMax - _zMin) * (_y1 - _y0))
        End Function

        Private Shared Function XdeV(c As ColumnaDiagrama, v As Double) As Single
            Dim t = (v - c.XMin) / (c.XMax - c.XMin)
            Return CSng(c.Rect.Left + t * c.Rect.Width)
        End Function

        ' ── Pintado ──────────────────────────────────────────────────────
        Protected Overrides Sub OnPaint(ev As PaintEventArgs)
            Pintar(ev.Graphics, Width, Height, True)
        End Sub

        ''' <summary>Imagen a 'factor' veces la resolución de pantalla, sin cursor.</summary>
        Public Function Renderizar(factor As Single) As Bitmap
            Dim bmp As New Bitmap(CInt(Width * factor), CInt(Height * factor))
            bmp.SetResolution(96 * factor, 96 * factor)
            Using g = Graphics.FromImage(bmp)
                g.ScaleTransform(factor, factor)
                Pintar(g, Width, Height, False)
            End Using
            Return bmp
        End Function

        Private Sub Pintar(g As Graphics, Wc As Integer, Hc As Integer, conCursor As Boolean)
            DibujoLab.Calidad(g)
            g.Clear(Tema.Fondo)
            If Evaluacion Is Nothing Then Return
            Dim m = Evaluacion.Muro
            Dim visibles = Columnas.Where(Function(c) c.Visible).ToList()
            If visibles.Count = 0 Then Return

            Dim gl = E(48), hh = E(70), fb = E(34), gap = E(10)
            _y0 = hh + E(10) : _y1 = Hc - fb - E(6)
            _zMin = -0.7 : _zMax = m.H + 1.1
            Dim anchoUtil = Wc - gl - E(10) - gap * (visibles.Count - 1)
            Dim sumaPeso = visibles.Sum(Function(c) c.Peso)
            Dim x = gl
            For Each c In visibles
                Dim w = CSng(anchoUtil * c.Peso / sumaPeso)
                c.Rect = New RectangleF(x + E(10), _y0, w - E(20), _y1 - _y0)
                ' tarjeta de la columna
                Using p = DibujoLab.Redondeado(New RectangleF(x, E(6), w, Hc - E(10)), E(8)), b As New SolidBrush(Tema.Panel), pen As New Pen(Tema.Borde, E(1))
                    g.FillPath(b, p) : g.DrawPath(pen, p)
                End Using
                x += w + gap
            Next

            ' Eje z (izquierda) y líneas de piso
            Using f = Fuente(7.5F), bt As New SolidBrush(Tema.TextoSec), bt2 As New SolidBrush(Tema.TextoTenue)
                For Each nv In m.Niveles
                    Dim y = YdeZ(nv.Z)
                    Dim s = nv.Z.ToString("0.#")
                    Dim sz = g.MeasureString(s, f)
                    g.DrawString(s, f, bt, gl - sz.Width - E(4), y - sz.Height / 2)
                Next
                Dim t = "z [m]"
                g.DrawString(t, f, bt2, E(6), E(14))
            End Using
            For Each c In visibles
                Using pen As New Pen(Tema.Rejilla, E(1))
                    For Each nv In m.Niveles
                        Dim y = YdeZ(nv.Z)
                        g.DrawLine(pen, c.Rect.Left - E(6), y, c.Rect.Right + E(6), y)
                    Next
                End Using
            Next

            ' Nivel seleccionado
            If NivelSeleccionado >= 0 AndAlso NivelSeleccionado < m.Niveles.Count Then
                Dim ys = YdeZ(m.Niveles(NivelSeleccionado).Z)
                For Each c In visibles
                    Dim r As New RectangleF(c.Rect.Left - E(8), ys - E(9), c.Rect.Width + E(16), E(18))
                    Using br As New LinearGradientBrush(r, DibujoLab.ConAlfa(Tema.Acento, 10), DibujoLab.ConAlfa(Tema.Acento, 60), LinearGradientMode.Vertical)
                        Dim bl As New ColorBlend(3)
                        bl.Colors = {DibujoLab.ConAlfa(Tema.Acento, 0), DibujoLab.ConAlfa(Tema.Acento, 45), DibujoLab.ConAlfa(Tema.Acento, 0)}
                        bl.Positions = {0F, 0.5F, 1.0F}
                        br.InterpolationColors = bl
                        g.FillRectangle(br, r)
                    End Using
                Next
            End If

            For Each c In visibles
                PintarEncabezado(g, c)
                Dim clip = g.Clip
                g.SetClip(New RectangleF(c.Rect.Left - E(8), c.Rect.Top - E(10), c.Rect.Width + E(16), c.Rect.Height + E(44)))
                Select Case c.Id
                    Case "ALZ" : PintarAlzado(g, c)
                    Case "U" : PintarU(g, c)
                    Case "PHI" : PintarPhi(g, c)
                    Case "C" : PintarC(g, c)
                    Case "R" : PintarR(g, c)
                    Case "EPS" : PintarEps(g, c)
                    Case "EB" : PintarEB(g, c)
                End Select
                g.Clip = clip
                PintarEjeX(g, c)
            Next

            If conCursor AndAlso _hoverNivel >= 0 Then PintarCursor(g, visibles, Wc, Hc)
        End Sub

        Private Sub PintarEncabezado(g As Graphics, c As ColumnaDiagrama)
            Dim x = c.Rect.Left - E(4), y = E(14)
            Using f1 = Fuente(9.5F, FontStyle.Bold), f2 = Fuente(8.0F), b1 As New SolidBrush(Tema.Texto), b2 As New SolidBrush(Tema.TextoSec)
                g.DrawString(c.Titulo.ToUpperInvariant(), f1, b1, x, y)
                g.DrawString(c.Unidad, f2, b2, x, y + E(17))
            End Using
            ' leyenda compacta
            Dim items = Leyenda(c.Id)
            Dim lx = x, ly = y + E(36)
            Using f = Fuente(7.0F), bt As New SolidBrush(Tema.TextoSec)
                For Each it In items
                    Dim tw = g.MeasureString(it.Item1, f).Width
                    If lx + E(16) + tw > c.Rect.Right + E(6) Then lx = x : ly += E(12)
                    Using pen As New Pen(it.Item2, E(2.2F))
                        If it.Item3 Then pen.DashStyle = DashStyle.Dash
                        g.DrawLine(pen, lx, ly + E(6), lx + E(12), ly + E(6))
                    End Using
                    g.DrawString(it.Item1, f, bt, lx + E(14), ly)
                    lx += E(18) + tw
                Next
            End Using
        End Sub

        Private Function Leyenda(id As String) As List(Of Tuple(Of String, Color, Boolean))
            Dim L As New List(Of Tuple(Of String, Color, Boolean))
            Dim met = Evaluacion.Metodo
            Select Case id
                Case "ALZ" : L.Add(Tuple.Create("deformada", Tema.Desplaz, False))
                Case "U" : L.Add(Tuple.Create("niveles", Tema.Desplaz, False)) : L.Add(Tuple.Create("F", Tema.Curv, True))
                Case "PHI" : L.Add(Tuple.Create("D", Tema.MetodoColor("D"), False)) : L.Add(Tuple.Create("F", Tema.Curv, False))
                Case "C"
                    L.Add(Tuple.Create("Cnom", Tema.CNom, False))
                    If Evaluacion.Muro.Niveles.Any(Function(n) Not Double.IsNaN(n.Cdemanda)) Then L.Add(Tuple.Create("Cdem", Tema.CDem, False))
                    L.Add(Tuple.Create("Clim A", Tema.ClimA, False))
                    If met.Id <> "A" Then L.Add(Tuple.Create("Clim " & met.Id, Tema.ClimM, True))
                Case "R"
                    If Comparar AndAlso Todos IsNot Nothing Then
                        For Each k In Todos.Keys : L.Add(Tuple.Create(k, Tema.MetodoColor(k), False)) : Next
                    Else
                        L.Add(Tuple.Create("método " & met.Id, Tema.ColorClase(met.Clase), met.Clase <> ClaseMetodo.Normativo))
                    End If
                Case "EPS" : L.Add(Tuple.Create("εc demanda", Tema.CDem, False)) : L.Add(Tuple.Create("εlim", Tema.Rojo, True))
                Case "EB" : L.Add(Tuple.Create("norma", Tema.Rojo, False)) : L.Add(Tuple.Create("sugerido", Tema.Ambar, True))
            End Select
            Return L
        End Function

        Private Sub PintarEjeX(g As Graphics, c As ColumnaDiagrama)
            If c.Id = "ALZ" OrElse c.Id = "EB" OrElse c.Paso <= 0 Then Return
            Using f = Fuente(7.0F), b As New SolidBrush(Tema.TextoTenue), pen As New Pen(DibujoLab.ConAlfa(Tema.Rejilla, 200), E(1))
                pen.DashStyle = DashStyle.Dot
                Dim v = c.XMin
                Dim k = 0
                While v <= c.XMax + c.Paso * 0.001 AndAlso k < 30
                    Dim xx = XdeV(c, v)
                    g.DrawLine(pen, xx, c.Rect.Top, xx, c.Rect.Bottom)
                    Dim s = FormatoEje(v, c.Paso)
                    Dim sz = g.MeasureString(s, f)
                    g.DrawString(s, f, b, xx - sz.Width / 2, c.Rect.Bottom + E(10))
                    v += c.Paso : k += 1
                End While
            End Using
        End Sub

        Private Shared Function FormatoEje(v As Double, paso As Double) As String
            Dim dec = Math.Max(0, CInt(Math.Ceiling(-Math.Log10(paso) + 0.0001)))
            Return v.ToString("F" & Math.Min(dec, 3))
        End Function

        Private Sub FijarEscala(c As ColumnaDiagrama, min As Double, max As Double, Optional n As Integer = 4)
            Dim s = DibujoLab.EscalaBonita(min, max, n)
            c.XMin = s.Min : c.XMax = s.Max : c.Paso = s.Paso
        End Sub

        Private Function Linea(g As Graphics, pts As List(Of PointF), col As Color, ancho As Single, Optional guiones As Boolean = False) As Boolean
            If pts.Count < 2 Then Return False
            Using pen As New Pen(col, E(ancho)) With {.LineJoin = LineJoin.Round, .StartCap = LineCap.Round, .EndCap = LineCap.Round}
                If guiones Then pen.DashPattern = {4.0F, 3.0F}
                g.DrawLines(pen, pts.ToArray())
            End Using
            Return True
        End Function

        Private Sub Marcadores(g As Graphics, pts As List(Of PointF), col As Color, Optional forma As String = "o", Optional r As Single = 3.6F)
            Using bf As New SolidBrush(Tema.Panel), pen As New Pen(col, E(1.8F))
                For Each p In pts
                    Dim rr = E(r)
                    Select Case forma
                        Case "d"
                            Dim d = {New PointF(p.X, p.Y - rr * 1.2F), New PointF(p.X + rr * 1.2F, p.Y), New PointF(p.X, p.Y + rr * 1.2F), New PointF(p.X - rr * 1.2F, p.Y)}
                            Using b As New SolidBrush(col) : g.FillPolygon(b, d) : End Using
                        Case "s"
                            g.FillRectangle(bf, p.X - rr, p.Y - rr, 2 * rr, 2 * rr) : g.DrawRectangle(pen, p.X - rr, p.Y - rr, 2 * rr, 2 * rr)
                        Case Else
                            g.FillEllipse(bf, p.X - rr, p.Y - rr, 2 * rr, 2 * rr) : g.DrawEllipse(pen, p.X - rr, p.Y - rr, 2 * rr, 2 * rr)
                    End Select
                Next
            End Using
        End Sub

        Private Sub Area(g As Graphics, c As ColumnaDiagrama, pts As List(Of PointF), col As Color)
            If pts.Count < 2 Then Return
            Dim x0 = XdeV(c, Math.Max(c.XMin, Math.Min(c.XMax, 0)))
            Dim poly As New List(Of PointF)(pts)
            poly.Add(New PointF(x0, pts.Last().Y)) : poly.Add(New PointF(x0, pts.First().Y))
            Dim r = c.Rect
            Using br As New LinearGradientBrush(New RectangleF(r.Left, r.Top, r.Width + 1, r.Height), DibujoLab.ConAlfa(col, 10), DibujoLab.ConAlfa(col, 85), LinearGradientMode.Horizontal)
                g.FillPolygon(br, poly.ToArray())
            End Using
        End Sub

        ' ── Columnas ─────────────────────────────────────────────────────
        Private Sub PintarAlzado(g As Graphics, c As ColumnaDiagrama)
            Dim m = Evaluacion.Muro, r = c.Rect
            Dim cx = r.Left + r.Width * 0.42F
            Dim ww = Math.Min(r.Width * 0.24F, E(34))
            Dim yTop = YdeZ(m.H), yBot = YdeZ(0)
            ' losas
            Using pen As New Pen(Tema.Borde, E(3))
                For Each nv In m.Niveles
                    Dim y = YdeZ(nv.Z)
                    g.DrawLine(pen, cx - ww * 1.6F, y, cx + ww * 1.6F, y)
                Next
            End Using
            ' muro
            Dim rm As New RectangleF(cx - ww / 2, yTop, ww, yBot - yTop)
            Using br As New LinearGradientBrush(rm, DibujoLab.Mezcla(Tema.Concreto, Color.White, 0.18F), DibujoLab.Mezcla(Tema.Concreto, Color.Black, 0.25F), LinearGradientMode.Horizontal)
                g.FillRectangle(br, rm)
            End Using
            ' zonas de borde normativas
            If Evaluacion.RequiereNormativo AndAlso Not Double.IsNaN(Evaluacion.ExtensionVerticalNormativa) Then
                Dim ye = YdeZ(Math.Min(m.H, Evaluacion.ExtensionVerticalNormativa))
                Using b As New SolidBrush(DibujoLab.ConAlfa(Tema.Rojo, 200))
                    g.FillRectangle(b, rm.Left, ye, ww * 0.22F, yBot - ye)
                    g.FillRectangle(b, rm.Right - ww * 0.22F, ye, ww * 0.22F, yBot - ye)
                End Using
            End If
            ' base empotrada
            Using b As New HatchBrush(HatchStyle.BackwardDiagonal, Tema.TextoTenue, Color.Transparent)
                g.FillRectangle(b, cx - ww * 1.6F, yBot, ww * 3.2F, E(7))
            End Using
            ' deformada
            Dim uMax = Math.Max(0.000000001, m.Niveles.Max(Function(n) Math.Abs(n.U)))
            Dim amp = r.Width * 0.4F
            Dim pts = m.Niveles.Where(Function(n) Not Double.IsNaN(n.U)).Select(Function(n) New PointF(CSng(cx + n.U / uMax * amp), YdeZ(n.Z))).ToList()
            If pts.Count >= 2 Then
                Using pen As New Pen(DibujoLab.ConAlfa(Tema.Desplaz, 60), E(7)) With {.LineJoin = LineJoin.Round}
                    g.DrawCurve(pen, pts.ToArray(), 0.35F)
                End Using
                Using pen As New Pen(Tema.Desplaz, E(2.2F)) With {.LineJoin = LineJoin.Round}
                    g.DrawCurve(pen, pts.ToArray(), 0.35F)
                End Using
                Marcadores(g, pts, Tema.Desplaz, "o", 2.8F)
                Using f = Fuente(7.5F, FontStyle.Bold), b As New SolidBrush(Tema.Desplaz)
                    Dim s = $"δ = {m.Niveles.Last().U * 1000:F0} mm"
                    g.DrawString(s, f, b, Math.Min(pts.Last().X - E(20), r.Right - g.MeasureString(s, f).Width), pts.Last().Y - E(18))
                End Using
            End If
            ' nombres de nivel
            Using f = Fuente(6.8F), b As New SolidBrush(Tema.TextoTenue)
                For Each nv In m.Niveles
                    g.DrawString(nv.Nombre, f, b, r.Left - E(6), YdeZ(nv.Z) - E(12))
                Next
            End Using
        End Sub

        Private Sub PintarU(g As Graphics, c As ColumnaDiagrama)
            Dim m = Evaluacion.Muro
            Dim us = m.Niveles.Where(Function(n) Not Double.IsNaN(n.U)).Select(Function(n) n.U * 1000).ToList()
            If us.Count = 0 Then Vacio(g, c, "Sin desplazamientos") : Return
            FijarEscala(c, Math.Min(0, us.Min()), Math.Max(us.Max(), 1) * 1.05)
            Dim pts = m.Niveles.Where(Function(n) Not Double.IsNaN(n.U)).Select(Function(n) New PointF(XdeV(c, n.U * 1000), YdeZ(n.Z))).ToList()
            Area(g, c, pts, Tema.Desplaz)
            If Evaluacion.CurvaReconstruida.U IsNot Nothing Then
                Dim cr = Evaluacion.CurvaReconstruida
                Dim pr As New List(Of PointF)
                For k = 0 To cr.Z.Length - 1 : pr.Add(New PointF(XdeV(c, cr.U(k) * 1000), YdeZ(cr.Z(k)))) : Next
                Linea(g, pr, Tema.Curv, 1.4F, True)
            End If
            Linea(g, pts, Tema.Desplaz, 2.4F)
            Marcadores(g, pts, Tema.Desplaz)
        End Sub

        Private Sub PintarPhi(g As Graphics, c As ColumnaDiagrama)
            Dim vals As New List(Of Double)
            Dim pd = Evaluacion.PhiDesplazamientos
            If pd IsNot Nothing Then vals.AddRange(pd.Where(Function(v) Not Double.IsNaN(v)).Select(Function(v) v * 1000))
            Dim cr = Evaluacion.CurvaReconstruida
            If cr.Phi IsNot Nothing Then vals.AddRange(cr.Phi.Select(Function(v) v * 1000))
            If vals.Count = 0 Then Vacio(g, c, "Sin curvaturas") : Return
            FijarEscala(c, Math.Min(0, vals.Min()), vals.Max() * 1.05)
            If cr.Phi IsNot Nothing Then
                Dim pr As New List(Of PointF)
                For k = 0 To cr.Z.Length - 1 : pr.Add(New PointF(XdeV(c, cr.Phi(k) * 1000), YdeZ(cr.Z(k)))) : Next
                Area(g, c, pr, Tema.Curv)
                Linea(g, pr, Tema.Curv, 2.2F)
                ' Lp
                If Parametros IsNot Nothing Then
                    Dim lp = If(Double.IsNaN(Parametros.Lp), Parametros.FactorLpLw * Evaluacion.Muro.Niveles(0).Lw, Parametros.Lp)
                    Dim y = YdeZ(lp)
                    Using pen As New Pen(DibujoLab.ConAlfa(Tema.Curv, 170), E(1)) With {.DashPattern = {3.0F, 3.0F}}
                        g.DrawLine(pen, c.Rect.Left, y, c.Rect.Right, y)
                    End Using
                    Using f = Fuente(7.0F), b As New SolidBrush(Tema.Curv)
                        g.DrawString($"Lp = {lp:F2} m", f, b, c.Rect.Right - g.MeasureString($"Lp = {lp:F2} m", f).Width, y - E(13))
                    End Using
                End If
            End If
            If pd IsNot Nothing Then
                Dim p As New List(Of PointF)
                For i = 0 To pd.Length - 1
                    If Not Double.IsNaN(pd(i)) Then p.Add(New PointF(XdeV(c, pd(i) * 1000), YdeZ(Evaluacion.Muro.Niveles(i).Z)))
                Next
                Marcadores(g, p, Tema.MetodoColor("D"), "d", 3.4F)
            End If
        End Sub

        Private Sub PintarC(g As Graphics, c As ColumnaDiagrama)
            Dim m = Evaluacion.Muro, met = Evaluacion.Metodo
            Dim lw = m.Niveles(0).Lw
            Dim finitos As New List(Of Double)
            For Each nv In m.Niveles
                If Not Double.IsNaN(nv.Cnom) Then finitos.Add(nv.Cnom)
                If Not Double.IsNaN(nv.Cdemanda) Then finitos.Add(nv.Cdemanda)
            Next
            For Each rn In Evaluacion.Normativo.Niveles.Concat(met.Niveles)
                If Not Double.IsNaN(rn.Clim) AndAlso Not Double.IsInfinity(rn.Clim) Then finitos.Add(rn.Clim)
            Next
            Dim tope = Math.Min(If(finitos.Count = 0, lw, finitos.Max() * 1.08), 1.25 * lw)
            FijarEscala(c, 0, Math.Max(0.5, tope))
            ' bandas de exceso
            For i = 0 To met.Niveles.Count - 1
                Dim rn = met.Niveles(i)
                If rn.Estado <> EstadoEval.Excede OrElse Double.IsNaN(rn.Clim) Then Continue For
                Dim cc = If(Double.IsNaN(rn.C), c.XMax, rn.C)
                Dim xa = XdeV(c, Math.Min(rn.Clim, c.XMax)), xb = XdeV(c, Math.Min(cc, c.XMax))
                Dim y = YdeZ(rn.Z)
                Using b As New SolidBrush(DibujoLab.ConAlfa(Tema.Rojo, 70))
                    g.FillRectangle(b, Math.Min(xa, xb), y - E(5), Math.Abs(xb - xa), E(10))
                End Using
            Next
            SerieClim(g, c, Evaluacion.Normativo, Tema.ClimA, False)
            If met.Id <> "A" Then SerieClim(g, c, met, Tema.ClimM, True)
            Dim pn = m.Niveles.Where(Function(n) Not Double.IsNaN(n.Cnom)).Select(Function(n) New PointF(XdeV(c, Math.Min(n.Cnom, c.XMax)), YdeZ(n.Z))).ToList()
            Linea(g, pn, Tema.CNom, 2.2F) : Marcadores(g, pn, Tema.CNom)
            Dim pdm = m.Niveles.Where(Function(n) Not Double.IsNaN(n.Cdemanda)).Select(Function(n) New PointF(XdeV(c, Math.Min(n.Cdemanda, c.XMax)), YdeZ(n.Z))).ToList()
            Linea(g, pdm, Tema.CDem, 2.2F) : Marcadores(g, pdm, Tema.CDem, "s", 3.2F)
        End Sub

        Private Sub SerieClim(g As Graphics, c As ColumnaDiagrama, res As ResultadoMetodoLab, col As Color, guiones As Boolean)
            Dim seg As New List(Of PointF)
            For Each rn In res.Niveles
                If Double.IsNaN(rn.Clim) Then
                    Linea(g, seg, col, 2.0F, guiones) : seg.Clear() : Continue For
                End If
                Dim fuera = Double.IsPositiveInfinity(rn.Clim) OrElse rn.Clim > c.XMax
                Dim p As New PointF(XdeV(c, Math.Min(If(Double.IsInfinity(rn.Clim), c.XMax, rn.Clim), c.XMax)), YdeZ(rn.Z))
                seg.Add(p)
                If fuera Then
                    Dim tri = {New PointF(p.X - E(7), p.Y - E(4.5F)), New PointF(p.X, p.Y), New PointF(p.X - E(7), p.Y + E(4.5F))}
                    Using b As New SolidBrush(col) : g.FillPolygon(b, tri) : End Using
                End If
            Next
            Linea(g, seg, col, 2.0F, guiones)
        End Sub

        Private Sub PintarR(g As Graphics, c As ColumnaDiagrama)
            Dim m = Evaluacion.Muro, met = Evaluacion.Metodo
            Dim fuentes As New List(Of ResultadoMetodoLab)
            If Comparar AndAlso Todos IsNot Nothing Then
                fuentes.AddRange(Todos.Values.Select(Function(ev) ev.Metodo))
            Else
                fuentes.Add(met)
            End If
            Dim maxIdx = fuentes.SelectMany(Function(f) f.Niveles).Where(Function(n) Not Double.IsNaN(n.Indice) AndAlso Not Double.IsInfinity(n.Indice)).Select(Function(n) n.Indice).DefaultIfEmpty(1).Max()
            FijarEscala(c, 0, Math.Min(3.0, Math.Max(1.3, maxIdx * 1.12)), 4)
            Dim umbral = If(Parametros Is Nothing, 0.9, Parametros.UmbralAlerta)
            ' zonas de fondo
            Dim x1 = XdeV(c, 1.0), xu = XdeV(c, umbral)
            Using b As New SolidBrush(DibujoLab.ConAlfa(Tema.Rojo, 22)) : g.FillRectangle(b, x1, c.Rect.Top, c.Rect.Right - x1, c.Rect.Height) : End Using
            Using b As New SolidBrush(DibujoLab.ConAlfa(Tema.Ambar, 18)) : g.FillRectangle(b, xu, c.Rect.Top, x1 - xu, c.Rect.Height) : End Using
            Using pen As New Pen(Tema.Rojo, E(1.6F)) : g.DrawLine(pen, x1, c.Rect.Top - E(4), x1, c.Rect.Bottom) : End Using
            Using pen As New Pen(Tema.Ambar, E(1.2F)) With {.DashPattern = {4.0F, 3.0F}} : g.DrawLine(pen, xu, c.Rect.Top - E(4), xu, c.Rect.Bottom) : End Using
            Using f = Fuente(7.0F, FontStyle.Bold)
                DibujoLab.Pastilla(g, "1.00", f, New PointF(x1, c.Rect.Top - E(4)), Tema.Rojo, Color.White, Escala)
            End Using

            Dim alturaPiso = If(m.Niveles.Count > 1, Math.Abs(YdeZ(m.Niveles(1).Z) - YdeZ(m.Niveles(0).Z)), E(30))
            Dim banda = Math.Min(E(18), alturaPiso * 0.62F)
            Dim nF = fuentes.Count
            For i = 0 To m.Niveles.Count - 1
                Dim yc = YdeZ(m.Niveles(i).Z)
                For k = 0 To nF - 1
                    Dim rn = fuentes(k).Niveles(i)
                    Dim h = If(nF = 1, banda * 0.72F, banda / nF * 0.8F)
                    Dim y = If(nF = 1, yc - h / 2, yc - banda / 2 + k * (banda / nF))
                    Dim col = If(nF = 1, Tema.ColorEstado(rn.Estado), Tema.MetodoColor(fuentes(k).Id))
                    If rn.Estado = EstadoEval.NoEvaluable Then
                        If nF = 1 Then
                            Using pen As New Pen(Tema.Gris, E(1)) With {.DashPattern = {2.0F, 2.0F}}, p = DibujoLab.Redondeado(New RectangleF(c.Rect.Left, y, E(34), h), h / 2)
                                g.DrawPath(pen, p)
                            End Using
                            Using f = Fuente(6.5F), b As New SolidBrush(Tema.TextoTenue)
                                g.DrawString("n/e", f, b, c.Rect.Left + E(38), y - E(1))
                            End Using
                        End If
                        Continue For
                    End If
                    Dim v = If(Double.IsPositiveInfinity(rn.Indice), c.XMax, Math.Min(rn.Indice, c.XMax))
                    Dim xe = XdeV(c, v)
                    Dim rb As New RectangleF(c.Rect.Left, y, Math.Max(E(3), xe - c.Rect.Left), h)
                    Using p = DibujoLab.Redondeado(rb, Math.Min(h / 2, E(4))),
                          br As New LinearGradientBrush(New RectangleF(rb.X, rb.Y, rb.Width + 1, rb.Height + 1), DibujoLab.ConAlfa(col, 120), col, LinearGradientMode.Horizontal)
                        g.FillPath(br, p)
                        Dim noNorm = (fuentes(k).Clase <> ClaseMetodo.Normativo) OrElse Not (rn.EsSeccionCritica OrElse fuentes(k).Id <> "A")
                        If nF = 1 AndAlso noNorm Then
                            Using hb As New HatchBrush(HatchStyle.WideUpwardDiagonal, DibujoLab.ConAlfa(Color.Black, 50), Color.Transparent)
                                g.FillPath(hb, p)
                            End Using
                        End If
                    End Using
                    If nF = 1 Then
                        Using f = Fuente(7.5F, FontStyle.Bold), b As New SolidBrush(Tema.Texto)
                            Dim s = If(Double.IsPositiveInfinity(rn.Indice), "aplast.", rn.Indice.ToString("F2"))
                            Dim sw = g.MeasureString(s, f).Width
                            Dim tx = If(xe + E(4) + sw > c.Rect.Right + E(6), xe - sw - E(4), xe + E(3))
                            g.DrawString(s, f, b, tx, yc - E(7))
                        End Using
                    End If
                Next
            Next
        End Sub

        Private Sub PintarEps(g As Graphics, c As ColumnaDiagrama)
            Dim lim = If(Parametros Is Nothing, 0.003, Parametros.EpsLim) * 1000
            Dim fuentes As New List(Of Tuple(Of String, EvaluacionLabEB))
            If Comparar AndAlso Todos IsNot Nothing Then
                For Each kv In Todos : fuentes.Add(Tuple.Create(kv.Key, kv.Value)) : Next
            Else
                fuentes.Add(Tuple.Create(Evaluacion.Metodo.Id, Evaluacion))
            End If
            Dim vals = fuentes.SelectMany(Function(t) t.Item2.SeccionDem).Where(Function(s) s IsNot Nothing AndAlso s.Convergio).Select(Function(s) s.EpsConcreto * 1000).ToList()
            FijarEscala(c, 0, Math.Max(lim * 1.25, If(vals.Count = 0, 0, vals.Max() * 1.1)))
            Dim xl = XdeV(c, lim)
            Using b As New SolidBrush(DibujoLab.ConAlfa(Tema.Rojo, 22)) : g.FillRectangle(b, xl, c.Rect.Top, c.Rect.Right - xl, c.Rect.Height) : End Using
            Using pen As New Pen(Tema.Rojo, E(1.4F)) With {.DashPattern = {4.0F, 3.0F}} : g.DrawLine(pen, xl, c.Rect.Top - E(4), xl, c.Rect.Bottom) : End Using
            Using f = Fuente(7.0F, FontStyle.Bold)
                DibujoLab.Pastilla(g, $"εlim {lim:F1}", f, New PointF(xl, c.Rect.Top - E(4)), Tema.Rojo, Color.White, Escala)
            End Using
            If vals.Count = 0 Then
                Vacio(g, c, "Disponible con métodos de curvatura (D · E · F)")
                Return
            End If
            For Each t In fuentes
                Dim ev = t.Item2
                Dim col = If(fuentes.Count = 1, Tema.CDem, Tema.MetodoColor(t.Item1))
                Dim pts As New List(Of PointF)
                For i = 0 To ev.Muro.Niveles.Count - 1
                    Dim s = ev.SeccionDem(i)
                    If s IsNot Nothing AndAlso s.Convergio Then pts.Add(New PointF(XdeV(c, Math.Min(s.EpsConcreto * 1000, c.XMax)), YdeZ(ev.Muro.Niveles(i).Z)))
                Next
                If fuentes.Count = 1 Then Area(g, c, pts, col)
                Linea(g, pts, col, 2.2F) : Marcadores(g, pts, col, "s", 3.0F)
            Next
        End Sub

        Private Sub PintarEB(g As Graphics, c As ColumnaDiagrama)
            Dim m = Evaluacion.Muro, met = Evaluacion.Metodo
            Dim yTop = YdeZ(m.H), yBot = YdeZ(0)
            Dim ancho = Math.Min(E(22), c.Rect.Width * 0.18F)
            Dim xs = {c.Rect.Left + c.Rect.Width * 0.28F, c.Rect.Left + c.Rect.Width * 0.72F}
            Dim etiquetas = {"IZQ", "DER"}
            For k = 0 To 1
                Dim xc = xs(k)
                Using p = DibujoLab.Redondeado(New RectangleF(xc - ancho / 2, yTop, ancho, yBot - yTop), ancho / 2), b As New SolidBrush(Tema.PanelAlt)
                    g.FillPath(b, p)
                End Using
                If Evaluacion.RequiereNormativo AndAlso Not Double.IsNaN(Evaluacion.ExtensionVerticalNormativa) Then
                    Dim ye = YdeZ(Math.Min(m.H, Evaluacion.ExtensionVerticalNormativa))
                    Dim rr As New RectangleF(xc - ancho / 2, ye, ancho, yBot - ye)
                    Using glow As New SolidBrush(DibujoLab.ConAlfa(Tema.Rojo, 45)), p0 = DibujoLab.Redondeado(RectangleF.Inflate(rr, E(4), E(4)), ancho / 2 + E(4))
                        g.FillPath(glow, p0)
                    End Using
                    Using p = DibujoLab.Redondeado(rr, ancho / 2), br As New LinearGradientBrush(rr, DibujoLab.Mezcla(Tema.Rojo, Color.White, 0.15F), DibujoLab.Mezcla(Tema.Rojo, Color.Black, 0.2F), LinearGradientMode.Horizontal)
                        g.FillPath(br, p)
                    End Using
                    If k = 0 Then
                        Using f = Fuente(7.0F, FontStyle.Bold), b As New SolidBrush(Tema.Rojo)
                            Dim sx = $"≥ {Evaluacion.ExtensionVerticalNormativa:F2} m"
                            g.DrawString(sx, f, b, (xs(0) + xs(1)) / 2 - g.MeasureString(sx, f).Width / 2, ye - E(16))
                        End Using
                    End If
                End If
                If met.Clase <> ClaseMetodo.Normativo Then
                    For i = 0 To m.Niveles.Count - 2
                        If met.Niveles(i).Estado <> EstadoEval.Excede Then Continue For
                        Dim ya = YdeZ(m.Niveles(i + 1).Z), yb = YdeZ(m.Niveles(i).Z)
                        Dim rs As New RectangleF(xc + ancho / 2 + E(3), ya + E(1), E(6), yb - ya - E(2))
                        Using hb As New HatchBrush(HatchStyle.WideUpwardDiagonal, Tema.Ambar, DibujoLab.ConAlfa(Tema.Ambar, 60))
                            g.FillRectangle(hb, rs)
                        End Using
                    Next
                End If
                Using f = Fuente(7.5F, FontStyle.Bold), b As New SolidBrush(Tema.TextoSec)
                    Dim sw = g.MeasureString(etiquetas(k), f).Width
                    g.DrawString(etiquetas(k), f, b, xc - sw / 2, c.Rect.Bottom + E(4))
                End Using
            Next
            If Not Double.IsNaN(Evaluacion.LEBh(0)) Then
                Using f = Fuente(7.0F), b As New SolidBrush(Tema.TextoSec)
                    Dim s = $"LEB,h {Evaluacion.LEBh(0):F2} m"
                    g.DrawString(s, f, b, c.Rect.Left + c.Rect.Width / 2 - g.MeasureString(s, f).Width / 2, c.Rect.Bottom + E(20))
                End Using
            End If
        End Sub

        Private Sub Vacio(g As Graphics, c As ColumnaDiagrama, texto As String)
            Using f = Fuente(8.0F, FontStyle.Italic), b As New SolidBrush(Tema.TextoTenue)
                Dim sf As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center}
                g.DrawString(texto, f, b, c.Rect, sf)
            End Using
        End Sub

        ' ── Cursor y tarjeta ─────────────────────────────────────────────
        Private Sub PintarCursor(g As Graphics, visibles As List(Of ColumnaDiagrama), Wc As Integer, Hc As Integer)
            Dim m = Evaluacion.Muro, i = _hoverNivel
            Dim nv = m.Niveles(i)
            Dim y = YdeZ(nv.Z)
            Using pen As New Pen(DibujoLab.ConAlfa(Tema.Acento, 200), E(1.2F)) With {.DashPattern = {5.0F, 3.0F}}
                g.DrawLine(pen, E(40), y, Wc - E(8), y)
            End Using
            Using f = Fuente(7.0F, FontStyle.Bold)
                DibujoLab.Pastilla(g, nv.Z.ToString("0.0#"), f, New PointF(E(4), y), Tema.Acento, Color.Black, Escala, StringAlignment.Near)
                For Each c In visibles
                    Dim v = ValorColumna(c, i)
                    If v Is Nothing Then Continue For
                    DibujoLab.Pastilla(g, v.Item1, f, New PointF(Math.Max(c.Rect.Left + E(20), Math.Min(c.Rect.Right - E(20), v.Item2)), y - E(11)), DibujoLab.ConAlfa(Tema.PanelAlt, 235), Tema.Texto, Escala)
                Next
            End Using
            PintarTarjeta(g, i, Wc, Hc)
        End Sub

        ''' <summary>Texto y posición x del valor de una columna en el nivel i (Nothing si no aplica).</summary>
        Private Function ValorColumna(c As ColumnaDiagrama, i As Integer) As Tuple(Of String, Single)
            Dim nv = Evaluacion.Muro.Niveles(i), rn = Evaluacion.Metodo.Niveles(i)
            Select Case c.Id
                Case "U" : If Double.IsNaN(nv.U) Then Return Nothing
                    Return Tuple.Create($"{nv.U * 1000:F1}", XdeV(c, nv.U * 1000))
                Case "PHI"
                    Dim pd = Evaluacion.PhiDesplazamientos
                    If pd Is Nothing OrElse Double.IsNaN(pd(i)) Then Return Nothing
                    Return Tuple.Create($"{pd(i) * 1000:F3}", XdeV(c, pd(i) * 1000))
                Case "C" : If Double.IsNaN(nv.Cnom) Then Return Nothing
                    Return Tuple.Create($"{nv.Cnom:F2}", XdeV(c, Math.Min(nv.Cnom, c.XMax)))
                Case "R" : If Double.IsNaN(rn.Indice) Then Return Nothing
                    Return Tuple.Create(DibujoLab.F(rn.Indice, 2), XdeV(c, Math.Min(If(Double.IsInfinity(rn.Indice), c.XMax, rn.Indice), c.XMax)))
                Case "EPS"
                    Dim s = Evaluacion.SeccionDem(i)
                    If s Is Nothing OrElse Not s.Convergio Then Return Nothing
                    Return Tuple.Create($"{s.EpsConcreto * 1000:F2}", XdeV(c, Math.Min(s.EpsConcreto * 1000, c.XMax)))
            End Select
            Return Nothing
        End Function

        Private Sub PintarTarjeta(g As Graphics, i As Integer, Wc As Integer, Hc As Integer)
            Dim m = Evaluacion.Muro, nv = m.Niveles(i), rn = Evaluacion.Metodo.Niveles(i), rA = Evaluacion.Normativo.Niveles(i)
            Dim filas As New List(Of Tuple(Of String, String, Color))
            Dim pd = Evaluacion.PhiDesplazamientos
            filas.Add(Tuple.Create("Pu", DibujoLab.F(Evaluacion.Pu(i), 0) & " kN", Tema.TextoSec))
            filas.Add(Tuple.Create("u", If(Double.IsNaN(nv.U), "sin dato", $"{nv.U * 1000:F1} mm"), Tema.Desplaz))
            If pd IsNot Nothing AndAlso Not Double.IsNaN(pd(i)) Then filas.Add(Tuple.Create("φ (D)", $"{pd(i) * 1000:F3} ×10⁻³/m", Tema.MetodoColor("D")))
            If rn.NombreMagnitud <> "" AndAlso Not Double.IsNaN(rn.Magnitud) Then filas.Add(Tuple.Create(rn.NombreMagnitud & " (" & Evaluacion.Metodo.Id & ")", Magnitud(rn), Tema.Curv))
            filas.Add(Tuple.Create("Cnom", $"{DibujoLab.F(nv.Cnom, 3)} m", Tema.CNom))
            If Not Double.IsNaN(nv.Cdemanda) Then filas.Add(Tuple.Create("Cdem", $"{nv.Cdemanda:F3} m", Tema.CDem))
            filas.Add(Tuple.Create("Clim A", $"{DibujoLab.F(rA.Clim, 3)} m", Tema.ClimA))
            If Evaluacion.Metodo.Id <> "A" Then filas.Add(Tuple.Create("Clim " & Evaluacion.Metodo.Id, $"{DibujoLab.F(rn.Clim, 3)} m", Tema.ClimM))
            Dim sd = Evaluacion.SeccionDem(i)
            If sd IsNot Nothing AndAlso sd.Convergio Then filas.Add(Tuple.Create("εc", $"{sd.EpsConcreto * 1000:F2} ‰", Tema.CDem))
            If Not Double.IsNaN(Evaluacion.LEBh(i)) Then filas.Add(Tuple.Create("LEB,h", $"{Evaluacion.LEBh(i):F3} m", Tema.Rojo))
            If Comparar AndAlso Todos IsNot Nothing Then
                For Each kv In Todos
                    Dim r = kv.Value.Metodo.Niveles(i)
                    filas.Add(Tuple.Create("C/Clim " & kv.Key, If(r.Estado = EstadoEval.NoEvaluable, "n/e", DibujoLab.F(r.Indice, 2)), Tema.MetodoColor(kv.Key)))
                Next
            End If

            Using fT = Fuente(9.0F, FontStyle.Bold), fLab = Fuente(8.0F), fV = Fuente(8.0F, FontStyle.Bold), fE = Fuente(8.5F, FontStyle.Bold)
                Dim filaH = E(17)
                Dim w = E(250), h = E(64) + filas.Count * filaH + E(8)
                Dim x = _mouse.X + E(18), y = _mouse.Y + E(14)
                If x + w > Wc - E(6) Then x = _mouse.X - w - E(18)
                If y + h > Hc - E(6) Then y = Hc - h - E(6)
                If y < E(6) Then y = E(6)
                Dim r As New RectangleF(x, y, w, h)
                Using sh = DibujoLab.Redondeado(New RectangleF(r.X + E(3), r.Y + E(5), r.Width, r.Height), E(10)), bs As New SolidBrush(Color.FromArgb(70, 0, 0, 0))
                    g.FillPath(bs, sh)
                End Using
                Using p = DibujoLab.Redondeado(r, E(10)), b As New SolidBrush(DibujoLab.ConAlfa(Tema.PanelAlt, 248)), pen As New Pen(Tema.Borde, E(1))
                    g.FillPath(b, p) : g.DrawPath(pen, p)
                End Using
                Dim colE = Tema.ColorEstado(rn.Estado)
                Using b As New SolidBrush(colE), p = DibujoLab.Redondeado(New RectangleF(r.X, r.Y, E(5), r.Height), E(3))
                    g.FillPath(b, p)
                End Using
                Using bt As New SolidBrush(Tema.Texto), bs As New SolidBrush(Tema.TextoSec)
                    g.DrawString($"{nv.Nombre}   ·   z = {nv.Z:F2} m", fT, bt, r.X + E(14), r.Y + E(9))
                    Dim est = If(rn.Estado = EstadoEval.NoEvaluable, "NO EVALUABLE", rn.Estado.ToString().ToUpperInvariant())
                    Dim idx = If(rn.Estado = EstadoEval.NoEvaluable, "", "  " & DibujoLab.F(rn.Indice, 2))
                    DibujoLab.Pastilla(g, $"{Evaluacion.Metodo.Id} · {est}{idx}", fE, New PointF(r.X + E(14), r.Y + E(40)), colE, Color.White, Escala, StringAlignment.Near)
                    Dim yy = r.Y + E(58)
                    For Each fl In filas
                        Using bd As New SolidBrush(fl.Item3)
                            g.FillEllipse(bd, r.X + E(14), yy + E(5), E(6), E(6))
                        End Using
                        g.DrawString(fl.Item1, fLab, bs, r.X + E(26), yy)
                        Dim vw = g.MeasureString(fl.Item2, fV).Width
                        g.DrawString(fl.Item2, fV, bt, r.Right - vw - E(12), yy)
                        yy += filaH
                    Next
                End Using
            End Using
        End Sub

        Private Shared Function Magnitud(rn As ResultadoNivelLab) As String
            If rn.NombreMagnitud.StartsWith("φ") Then Return $"{rn.Magnitud * 1000:F3} ×10⁻³/m"
            Return rn.Magnitud.ToString("F5")
        End Function

    End Class

End Namespace
