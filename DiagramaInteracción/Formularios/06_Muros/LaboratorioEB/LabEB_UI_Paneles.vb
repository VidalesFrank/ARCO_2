Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

Namespace LaboratorioEB

    ''' <summary>Base común: doble búfer, tema y escala DPI.</summary>
    Public MustInherit Class ControlLab
        Inherits Control

        Public Property Tema As TemaLab = TemaLab.Oscuro()
        Public Property Escala As Single = 1.0F

        Protected Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        End Sub

        Protected Function E(v As Single) As Single
            Return v * Escala
        End Function

        Protected Function Fuente(pt As Single, Optional estilo As FontStyle = FontStyle.Regular, Optional familia As String = "Segoe UI") As Font
            Return DibujoLab.Fuente(pt, Escala, estilo, familia)
        End Function

        Protected Sub Tarjeta(g As Graphics, r As RectangleF, Optional fondo As Color = Nothing)
            Using p = DibujoLab.Redondeado(r, E(8)), b As New SolidBrush(If(fondo.IsEmpty, Tema.Panel, fondo)), pen As New Pen(Tema.Borde, E(1))
                g.FillPath(b, p) : g.DrawPath(pen, p)
            End Using
        End Sub
    End Class

    ' ════════════════════════════════════════════════════════════════════
    '  Tarjetas KPI
    ' ════════════════════════════════════════════════════════════════════
    Public Class KpiLab
        Public Titulo As String, Valor As String, Detalle As String
        Public Color As Color
        Public Progreso As Double = Double.NaN     ' 0..1.5 → barra (1.0 = límite)
    End Class

    Public Class LabEBKpis
        Inherits ControlLab
        Public ReadOnly Items As New List(Of KpiLab)

        Protected Overrides Sub OnPaint(ev As PaintEventArgs)
            Dim g = ev.Graphics
            DibujoLab.Calidad(g)
            g.Clear(Tema.Fondo)
            If Items.Count = 0 Then Return
            Dim gap = E(10), pad = E(10)
            Dim w = (Width - 2 * pad - gap * (Items.Count - 1)) / Items.Count
            Dim x = pad
            Using fT = Fuente(7.5F, FontStyle.Bold), fV = Fuente(17.0F, FontStyle.Bold), fD = Fuente(7.8F)
                For Each k In Items
                    Dim r As New RectangleF(x, E(6), w, Height - E(12))
                    Tarjeta(g, r)
                    Using b As New SolidBrush(k.Color), p = DibujoLab.Redondeado(New RectangleF(r.X, r.Y + E(10), E(3.5F), r.Height - E(20)), E(2))
                        g.FillPath(b, p)
                    End Using
                    Using bt As New SolidBrush(Tema.TextoSec), bv As New SolidBrush(k.Color), bd As New SolidBrush(Tema.TextoTenue)
                        g.DrawString(k.Titulo, fT, bt, r.X + E(14), r.Y + E(8))
                        g.DrawString(k.Valor, fV, bv, r.X + E(12), r.Y + E(22))
                        Dim rd As New RectangleF(r.X + E(14), r.Bottom - E(22), r.Width - E(20), E(16))
                        g.DrawString(k.Detalle, fD, bd, rd, New StringFormat With {.Trimming = StringTrimming.EllipsisCharacter, .FormatFlags = StringFormatFlags.NoWrap})
                    End Using
                    If Not Double.IsNaN(k.Progreso) Then
                        Dim bw = r.Width * 0.36F, bx = r.Right - bw - E(12), by = r.Y + E(36)
                        Dim t = CSng(Math.Max(0, Math.Min(1.5, k.Progreso)) / 1.5)
                        Using p = DibujoLab.Redondeado(New RectangleF(bx, by, bw, E(6)), E(3)), b As New SolidBrush(Tema.PanelAlt)
                            g.FillPath(b, p)
                        End Using
                        If t > 0 Then
                            Using p = DibujoLab.Redondeado(New RectangleF(bx, by, Math.Max(E(6), bw * t), E(6)), E(3)), b As New SolidBrush(k.Color)
                                g.FillPath(b, p)
                            End Using
                        End If
                        Using pen As New Pen(Tema.Texto, E(1.5F))
                            Dim xl = bx + bw / 1.5F
                            g.DrawLine(pen, xl, by - E(3), xl, by + E(9))
                        End Using
                    End If
                    x += w + gap
                Next
            End Using
        End Sub
    End Class

    ' ════════════════════════════════════════════════════════════════════
    '  Sección transversal en el nivel seleccionado
    ' ════════════════════════════════════════════════════════════════════
    Public Class LabEBSeccion
        Inherits ControlLab

        Public Property Evaluacion As EvaluacionLabEB
        Public Property Seccion As SeccionMuroLab
        Public Property Nivel As Integer
        Public Property EpsLim As Double = 0.003

        Protected Overrides Sub OnPaint(ev As PaintEventArgs)
            Dim g = ev.Graphics
            DibujoLab.Calidad(g)
            g.Clear(Tema.Fondo)
            Dim rc As New RectangleF(E(4), E(4), Width - E(8), Height - E(8))
            Tarjeta(g, rc)
            If Evaluacion Is Nothing OrElse Seccion Is Nothing OrElse Nivel < 0 OrElse Nivel >= Evaluacion.Muro.Niveles.Count Then Return
            Dim i = Nivel, nv = Evaluacion.Muro.Niveles(i), rn = Evaluacion.Metodo.Niveles(i), rA = Evaluacion.Normativo.Niveles(i)
            Dim sn = Evaluacion.SeccionNom(i), sd = Evaluacion.SeccionDem(i)
            Dim lw = Seccion.Lw, tw = Seccion.Tw

            Using fT = Fuente(9.5F, FontStyle.Bold), fS = Fuente(7.8F), bt As New SolidBrush(Tema.Texto), bs As New SolidBrush(Tema.TextoSec)
                g.DrawString("SECCIÓN · " & nv.Nombre, fT, bt, rc.X + E(12), rc.Y + E(9))
                g.DrawString($"z = {nv.Z:F2} m · Pu = {Evaluacion.Pu(i):F0} kN · {tw:F2} × {lw:F2} m · comprimido ▶", fS, bs, rc.X + E(12), rc.Y + E(27))
            End Using

            ' Planta del muro (espesor amplificado para que se lean las barras)
            Dim mx = E(26)
            Dim xL = rc.X + mx, xR = rc.Right - mx
            Dim kx = (xR - xL) / CSng(lw)
            Dim hPlanta = Math.Max(E(28), Math.Min(E(42), CSng(tw) * kx * 2.2F))
            Dim yP = rc.Y + E(64)
            Dim ky = hPlanta / CSng(tw)
            Dim X = Function(y As Double) CSng(xL + (y + lw / 2) * kx)      ' coordenada a lo largo del muro (Coordenada_Y)
            Dim YdeEsp = Function(xx As Double) CSng(yP + hPlanta / 2 + xx * ky)  ' a través del espesor (Coordenada_X)

            Dim rPl As New RectangleF(xL, yP, xR - xL, hPlanta)
            Using br As New LinearGradientBrush(rPl, DibujoLab.Mezcla(Tema.Concreto, Color.White, 0.12F), DibujoLab.Mezcla(Tema.Concreto, Color.Black, 0.2F), LinearGradientMode.Vertical)
                g.FillRectangle(br, rPl)
            End Using

            ' Zonas comprimidas (desde el borde derecho)
            Dim cUsado = If(Double.IsNaN(rn.C), nv.Cnom, rn.C)
            Dim Zona = Sub(c As Double, col As Color, alfa As Integer)
                           If Double.IsNaN(c) OrElse c <= 0 Then Return
                           Dim xa = X(lw / 2 - Math.Min(c, lw))
                           Using b As New SolidBrush(DibujoLab.ConAlfa(col, alfa)) : g.FillRectangle(b, xa, yP, xR - xa, hPlanta) : End Using
                       End Sub
            Zona(nv.Cnom, Tema.CNom, 70)
            If Not Double.IsNaN(nv.Cdemanda) Then Zona(nv.Cdemanda, Tema.CDem, 80)
            ' LEB,h a ambos lados (inversión sísmica)
            If Not Double.IsNaN(Evaluacion.LEBh(i)) Then
                Dim leb = Evaluacion.LEBh(i)
                Using hb As New HatchBrush(HatchStyle.WideUpwardDiagonal, DibujoLab.ConAlfa(Tema.Rojo, 200), DibujoLab.ConAlfa(Tema.Rojo, 40))
                    g.FillRectangle(hb, xL, yP, CSng(leb) * kx, hPlanta)
                    g.FillRectangle(hb, xR - CSng(leb) * kx, yP, CSng(leb) * kx, hPlanta)
                End Using
            End If
            Using pen As New Pen(Tema.Texto, E(1.2F)) : g.DrawRectangle(pen, rPl.X, rPl.Y, rPl.Width, rPl.Height) : End Using

            ' Barras
            For Each b In Seccion.Barras
                Dim db = If(b.Db > 1, b.Db / 1000.0, b.Db)
                Dim rr = Math.Max(E(2.2F), CSng(db / 2) * kx * 1.6F)
                Dim px = X(b.Coordenada_Y), py = YdeEsp(b.Coordenada_X)
                Dim comp = (b.Coordenada_Y >= lw / 2 - cUsado)
                Dim col = If(comp, Tema.Acento, Tema.Verde)
                Using bb As New SolidBrush(col) : g.FillEllipse(bb, px - rr, py - rr, 2 * rr, 2 * rr) : End Using
                Using pen As New Pen(DibujoLab.ConAlfa(Color.Black, 120), E(0.8F)) : g.DrawEllipse(pen, px - rr, py - rr, 2 * rr, 2 * rr) : End Using
            Next

            ' Marcas de C y Clim sobre la planta
            Using f = Fuente(7.0F, FontStyle.Bold)
                Dim Marca = Sub(c As Double, col As Color, txt As String, arriba As Boolean, guiones As Boolean)
                                If Double.IsNaN(c) OrElse Double.IsInfinity(c) OrElse c <= 0 OrElse c > lw Then Return
                                Dim xx = X(lw / 2 - c)
                                Using pen As New Pen(col, E(1.6F))
                                    If guiones Then pen.DashPattern = {3.0F, 2.0F}
                                    g.DrawLine(pen, xx, yP - E(8), xx, yP + hPlanta + E(8))
                                End Using
                                DibujoLab.Pastilla(g, txt, f, New PointF(xx, If(arriba, yP - E(16), yP + hPlanta + E(16))), col, If(col.GetBrightness() > 0.6, Color.Black, Color.White), Escala)
                            End Sub
                Marca(nv.Cnom, Tema.CNom, $"Cnom {nv.Cnom:F2}", True, False)
                Marca(nv.Cdemanda, Tema.CDem, $"Cdem {nv.Cdemanda:F2}", False, False)
                Marca(rA.Clim, Tema.ClimA, $"Clim A {DibujoLab.F(rA.Clim, 2)}", False, True)
                If Evaluacion.Metodo.Id <> "A" AndAlso Not Double.IsNaN(rn.Clim) AndAlso Math.Abs(rn.Clim - rA.Clim) > 0.005 Then
                    Marca(rn.Clim, Tema.ClimM, $"Clim {Evaluacion.Metodo.Id} {DibujoLab.F(rn.Clim, 2)}", True, True)
                End If
            End Using

            ' Diagrama de deformaciones
            Dim usaDem = (sd IsNot Nothing AndAlso sd.Convergio)
            Dim cE = If(usaDem, sd.C, sn.C)
            Dim epsC = If(usaDem, sd.EpsConcreto, 0.003)
            Dim yTit = yP + hPlanta + E(30)
            Dim yD0 = yTit + E(24)
            Dim hD = rc.Bottom - E(14) - yD0
            If hD < E(26) OrElse Double.IsNaN(cE) OrElse cE <= 0 Then Return
            Dim epsT = epsC * (lw - cE) / cE
            Dim escMax = Math.Max(Math.Max(epsC, EpsLim) * 1.15, 0.0001)
            Dim escMin = Math.Min(epsT, escMax * 0.9)       ' tracción recortada para que no aplaste el gráfico
            Dim yEje = CSng(yD0 + hD * escMax / (escMax + escMin))
            Dim kE = CSng((yEje - yD0) / escMax)
            Dim Ye = Function(eps As Double) CSng(yEje - Math.Max(-escMin, Math.Min(escMax, eps)) * kE)
            Dim x0 = X(lw / 2 - cE)
            Dim poly = {New PointF(xL, yEje), New PointF(xL, Ye(-epsT)), New PointF(x0, yEje), New PointF(xR, Ye(epsC)), New PointF(xR, yEje)}
            Using bComp As New SolidBrush(DibujoLab.ConAlfa(If(usaDem, Tema.CDem, Tema.CNom), 110)), bTr As New SolidBrush(DibujoLab.ConAlfa(Tema.Verde, 70))
                g.FillPolygon(bTr, {poly(0), poly(1), poly(2)})
                g.FillPolygon(bComp, {poly(2), poly(3), poly(4)})
            End Using
            Using pen As New Pen(If(usaDem, Tema.CDem, Tema.CNom), E(1.8F)) : g.DrawLine(pen, poly(1), poly(3)) : End Using
            Using pen As New Pen(Tema.TextoTenue, E(1)) : g.DrawLine(pen, xL, yEje, xR, yEje) : End Using
            Dim yl = Ye(EpsLim)
            Using pen As New Pen(Tema.Rojo, E(1.3F)) With {.DashPattern = {4.0F, 3.0F}} : g.DrawLine(pen, x0, yl, xR, yl) : End Using
            Using f = Fuente(7.2F, FontStyle.Bold), fs = Fuente(7.0F), br As New SolidBrush(Tema.Rojo), bt As New SolidBrush(Tema.Texto), bs As New SolidBrush(Tema.TextoSec)
                Dim sL = $"εlim {EpsLim * 1000:F1}‰"
                g.DrawString(sL, fs, br, x0 - g.MeasureString(sL, fs).Width - E(4), yl - E(7))
                Dim sC = $"εc {epsC * 1000:F2}‰"
                g.DrawString(sC, f, bt, xR - g.MeasureString(sC, f).Width - E(2), Ye(epsC) - E(15))
                Dim sT = $"εs {epsT * 1000:F1}‰" & If(epsT > escMin, " (recortado)", "")
                g.DrawString(sT, fs, bs, xL + E(2), Ye(-epsT) - E(15))
                Dim tit = If(usaDem, $"ε bajo la curvatura del método {Evaluacion.Metodo.Id} (fibras)", "ε nominal (Whitney, εcu = 3‰)")
                g.DrawString(tit, fs, bs, xL, yTit)
                Dim mm = If(usaDem, sd.M, sn.M)
                Dim sM = If(usaDem, "M = ", "Mn = ") & DibujoLab.F(mm, 0) & " kN·m"
                g.DrawString(sM, f, bt, xR - g.MeasureString(sM, f).Width, yTit)
            End Using
        End Sub
    End Class

    ' ════════════════════════════════════════════════════════════════════
    '  Lectura para decidir / detalle de cálculo
    ' ════════════════════════════════════════════════════════════════════
    Public Class LabEBTexto
        Inherits ControlLab

        Public Class Linea
            Public Texto As String
            Public Color As Color
            Public Negrita As Boolean
            Public Vineta As Boolean
            Public Mono As Boolean
        End Class

        Public ReadOnly Lineas As New List(Of Linea)
        Public Property Titulo As String = ""
        Private _desplaz As Single
        Private _alto As Single

        Public Sub New()
            MyBase.New()
        End Sub

        Public Sub Limpiar()
            Lineas.Clear() : _desplaz = 0
        End Sub

        Public Sub Agregar(t As String, Optional col As Color = Nothing, Optional negrita As Boolean = False, Optional vineta As Boolean = False, Optional mono As Boolean = False)
            Lineas.Add(New Linea With {.Texto = t, .Color = col, .Negrita = negrita, .Vineta = vineta, .Mono = mono})
        End Sub

        Public Function TextoPlano() As String
            Return String.Join(Environment.NewLine, Lineas.Select(Function(l) If(l.Vineta, "• ", "") & l.Texto))
        End Function

        Protected Overrides Sub OnMouseWheel(ev As MouseEventArgs)
            MyBase.OnMouseWheel(ev)
            _desplaz = Math.Max(0, Math.Min(Math.Max(0, _alto - Height + E(20)), _desplaz - ev.Delta / 120.0F * E(40)))
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseEnter(ev As EventArgs)
            MyBase.OnMouseEnter(ev)
            Focus()
        End Sub

        Protected Overrides Sub OnPaint(ev As PaintEventArgs)
            Dim g = ev.Graphics
            DibujoLab.Calidad(g)
            g.Clear(Tema.Fondo)
            Dim rc As New RectangleF(E(4), E(4), Width - E(8), Height - E(8))
            Tarjeta(g, rc)
            Dim y = rc.Y + E(10) - _desplaz
            Dim y0 = y
            g.SetClip(rc)
            Using fN = Fuente(8.3F), fB = Fuente(8.3F, FontStyle.Bold), fM = Fuente(8.0F, FontStyle.Regular, "Consolas"), fT = Fuente(9.5F, FontStyle.Bold)
                If Titulo <> "" Then
                    Using b As New SolidBrush(Tema.Texto) : g.DrawString(Titulo, fT, b, rc.X + E(12), y) : End Using
                    y += E(24)
                End If
                For Each l In Lineas
                    If l.Texto = "" Then y += E(6) : Continue For
                    Dim f = If(l.Mono, fM, If(l.Negrita, fB, fN))
                    Dim xIni = rc.X + E(12) + If(l.Vineta, E(14), 0)
                    Dim ancho = rc.Right - xIni - E(12)
                    Dim sz = g.MeasureString(l.Texto, f, CInt(ancho))
                    If l.Vineta Then
                        Using b As New SolidBrush(If(l.Color.IsEmpty, Tema.Acento, l.Color))
                            g.FillEllipse(b, rc.X + E(14), y + E(5), E(6), E(6))
                        End Using
                    End If
                    Using b As New SolidBrush(If(l.Color.IsEmpty OrElse l.Vineta, Tema.Texto, l.Color))
                        g.DrawString(l.Texto, f, b, New RectangleF(xIni, y, ancho, sz.Height + E(2)))
                    End Using
                    y += sz.Height + E(4)
                Next
            End Using
            _alto = y - y0
            g.ResetClip()
            If _alto > Height - E(20) Then
                Dim hv = Height - E(16)
                Dim hb = Math.Max(E(20), hv * hv / _alto)
                Dim yb = E(8) + (hv - hb) * _desplaz / Math.Max(1, _alto - Height + E(20))
                Using b As New SolidBrush(DibujoLab.ConAlfa(Tema.TextoTenue, 120)), p = DibujoLab.Redondeado(New RectangleF(Width - E(10), yb, E(4), hb), E(2))
                    g.FillPath(b, p)
                End Using
            End If
        End Sub
    End Class

End Namespace
