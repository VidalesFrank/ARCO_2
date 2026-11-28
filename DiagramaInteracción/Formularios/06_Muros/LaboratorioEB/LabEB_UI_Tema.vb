Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Runtime.InteropServices

Namespace LaboratorioEB

    ''' <summary>Paleta del laboratorio. Oscuro = grafito neutro (familia del gris ARCO 87,87,87), sin tinte azul.</summary>
    Public Class TemaLab
        Public Nombre As String
        Public Fondo As Color, Panel As Color, PanelAlt As Color, Borde As Color, Rejilla As Color
        Public Texto As Color, TextoSec As Color, TextoTenue As Color
        Public Acento As Color            ' selección / modo experimental
        Public Verde As Color, Ambar As Color, Rojo As Color, Gris As Color
        Public CNom As Color, CDem As Color, ClimA As Color, ClimM As Color, Desplaz As Color, Curv As Color, Concreto As Color
        Public Normativo As Color, Comparativo As Color, Investigacion As Color
        Public MetodoColor As Dictionary(Of String, Color)

        Public Shared Function Oscuro() As TemaLab
            Return New TemaLab With {
                .Nombre = "Oscuro",
                .Fondo = Color.FromArgb(24, 24, 26), .Panel = Color.FromArgb(34, 34, 37), .PanelAlt = Color.FromArgb(44, 44, 48),
                .Borde = Color.FromArgb(62, 62, 68), .Rejilla = Color.FromArgb(48, 48, 53),
                .Texto = Color.FromArgb(236, 236, 238), .TextoSec = Color.FromArgb(160, 160, 168), .TextoTenue = Color.FromArgb(105, 105, 112),
                .Acento = Color.FromArgb(255, 193, 7),
                .Verde = Color.FromArgb(102, 187, 106), .Ambar = Color.FromArgb(255, 183, 77), .Rojo = Color.FromArgb(239, 83, 80), .Gris = Color.FromArgb(120, 125, 133),
                .CNom = Color.FromArgb(79, 195, 247), .CDem = Color.FromArgb(186, 140, 255), .ClimA = Color.FromArgb(240, 240, 240),
                .ClimM = Color.FromArgb(255, 138, 101), .Desplaz = Color.FromArgb(77, 208, 225), .Curv = Color.FromArgb(186, 140, 255),
                .Concreto = Color.FromArgb(92, 92, 98),
                .Normativo = Color.FromArgb(66, 165, 245), .Comparativo = Color.FromArgb(38, 166, 154), .Investigacion = Color.FromArgb(171, 71, 188),
                .MetodoColor = ColoresMetodo()}
        End Function

        Public Shared Function Claro() As TemaLab
            Return New TemaLab With {
                .Nombre = "Claro",
                .Fondo = Color.FromArgb(244, 244, 245), .Panel = Color.White, .PanelAlt = Color.FromArgb(236, 236, 238),
                .Borde = Color.FromArgb(214, 214, 218), .Rejilla = Color.FromArgb(232, 232, 235),
                .Texto = Color.FromArgb(33, 33, 36), .TextoSec = Color.FromArgb(95, 95, 102), .TextoTenue = Color.FromArgb(150, 150, 158),
                .Acento = Color.FromArgb(230, 145, 0),
                .Verde = Color.FromArgb(46, 125, 50), .Ambar = Color.FromArgb(239, 140, 0), .Rojo = Color.FromArgb(211, 47, 47), .Gris = Color.FromArgb(140, 145, 152),
                .CNom = Color.FromArgb(21, 101, 192), .CDem = Color.FromArgb(123, 31, 162), .ClimA = Color.FromArgb(33, 33, 36),
                .ClimM = Color.FromArgb(230, 81, 0), .Desplaz = Color.FromArgb(0, 131, 143), .Curv = Color.FromArgb(123, 31, 162),
                .Concreto = Color.FromArgb(200, 200, 204),
                .Normativo = Color.FromArgb(21, 101, 192), .Comparativo = Color.FromArgb(0, 121, 107), .Investigacion = Color.FromArgb(123, 31, 162),
                .MetodoColor = ColoresMetodo()}
        End Function

        Private Shared Function ColoresMetodo() As Dictionary(Of String, Color)
            Return New Dictionary(Of String, Color) From {
                {"A", Color.FromArgb(66, 165, 245)}, {"B", Color.FromArgb(38, 198, 218)}, {"C", Color.FromArgb(255, 213, 79)},
                {"D", Color.FromArgb(102, 187, 106)}, {"E", Color.FromArgb(240, 98, 146)}, {"F", Color.FromArgb(186, 140, 255)}}
        End Function

        Public Function ColorEstado(e As EstadoEval) As Color
            Select Case e
                Case EstadoEval.Cumple : Return Verde
                Case EstadoEval.Alerta : Return Ambar
                Case EstadoEval.Excede : Return Rojo
                Case Else : Return Gris
            End Select
        End Function

        Public Function ColorClase(c As ClaseMetodo) As Color
            Select Case c
                Case ClaseMetodo.Normativo : Return Normativo
                Case ClaseMetodo.Comparativo : Return Comparativo
                Case Else : Return Investigacion
            End Select
        End Function
    End Class

    ''' <summary>Utilidades de dibujo y formato compartidas por los controles del laboratorio.</summary>
    Public NotInheritable Class DibujoLab
        Private Sub New()
        End Sub

        Public Shared Function Redondeado(r As RectangleF, radio As Single) As GraphicsPath
            Dim p As New GraphicsPath()
            Dim d = Math.Max(0.1F, Math.Min(radio * 2, Math.Min(r.Width, r.Height)))
            p.AddArc(r.X, r.Y, d, d, 180, 90)
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90)
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90)
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90)
            p.CloseFigure()
            Return p
        End Function

        ''' <summary>Fuente en píxeles ya escalados: no depende del DPI que WinForms crea tener (modo mixto).</summary>
        Public Shared Function Fuente(pt As Single, esc As Single, Optional estilo As FontStyle = FontStyle.Regular, Optional familia As String = "Segoe UI") As Font
            Return New Font(familia, pt * 96.0F / 72.0F * esc, estilo, GraphicsUnit.Pixel)
        End Function

        Public Shared Sub Calidad(g As Graphics)
            g.SmoothingMode = SmoothingMode.AntiAlias
            g.PixelOffsetMode = PixelOffsetMode.HighQuality
            g.CompositingQuality = CompositingQuality.HighQuality
            g.InterpolationMode = InterpolationMode.HighQualityBicubic
            g.TextRenderingHint = Drawing.Text.TextRenderingHint.ClearTypeGridFit
        End Sub

        Public Shared Function ConAlfa(c As Color, a As Integer) As Color
            Return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c.R, c.G, c.B)
        End Function

        Public Shared Function Mezcla(a As Color, b As Color, t As Single) As Color
            Dim m = Function(x As Integer, y As Integer) Math.Max(0, Math.Min(255, CInt(Math.Round(x + (y - x) * t))))
            Return Color.FromArgb(m(a.R, b.R), m(a.G, b.G), m(a.B, b.B))
        End Function

        ''' <summary>Escala "bonita" para ejes: devuelve (mín, máx, paso).</summary>
        Public Shared Function EscalaBonita(min As Double, max As Double, Optional nTicks As Integer = 4) As (Min As Double, Max As Double, Paso As Double)
            If Double.IsNaN(min) OrElse Double.IsNaN(max) Then Return (0, 1, 0.25)
            If max - min < 1.0E-12 Then max = min + If(Math.Abs(min) > 0, Math.Abs(min) * 0.5, 1)
            Dim rango = NumBonito(max - min, False)
            Dim paso = NumBonito(rango / Math.Max(1, nTicks), True)
            Return (Math.Floor(min / paso) * paso, Math.Ceiling(max / paso) * paso, paso)
        End Function

        Private Shared Function NumBonito(x As Double, redondear As Boolean) As Double
            Dim ex = Math.Floor(Math.Log10(x))
            Dim f = x / Math.Pow(10, ex)
            Dim nf As Double
            If redondear Then
                nf = If(f < 1.5, 1, If(f < 3, 2, If(f < 7, 5, 10)))
            Else
                nf = If(f <= 1, 1, If(f <= 2, 2, If(f <= 5, 5, 10)))
            End If
            Return nf * Math.Pow(10, ex)
        End Function

        Public Shared Function F(v As Double, dec As Integer) As String
            If Double.IsNaN(v) Then Return "—"
            If Double.IsPositiveInfinity(v) Then Return "∞"
            If Double.IsNegativeInfinity(v) Then Return "−∞"
            Return v.ToString("F" & dec)
        End Function

        ''' <summary>Pinta texto con una "pastilla" de fondo.</summary>
        Public Shared Sub Pastilla(g As Graphics, texto As String, fuente As Font, centro As PointF, fondo As Color, colTexto As Color,
                                   esc As Single, Optional alinear As StringAlignment = StringAlignment.Center)
            Dim sz = g.MeasureString(texto, fuente)
            Dim w = sz.Width + 8 * esc, h = sz.Height + 1 * esc
            Dim x = If(alinear = StringAlignment.Center, centro.X - w / 2, If(alinear = StringAlignment.Near, centro.X, centro.X - w))
            Dim r As New RectangleF(x, centro.Y - h / 2, w, h)
            Using p = Redondeado(r, h / 2), b As New SolidBrush(fondo)
                g.FillPath(b, p)
            End Using
            Using b As New SolidBrush(colTexto)
                g.DrawString(texto, fuente, b, r.X + 4 * esc, r.Y + 0.5F * esc)
            End Using
        End Sub
    End Class

    ''' <summary>
    ''' DPI por ventana. ARCO es "DPI unaware" a propósito (app.manifest): sus formularios
    ''' están maquetados a 96 DPI. El laboratorio se crea en un contexto per-monitor v2
    ''' para verse nítido en pantallas escaladas sin tocar al resto (modo mixto de Windows 10).
    ''' </summary>
    Public NotInheritable Class DpiLab
        Private Sub New()
        End Sub

        <DllImport("user32.dll")> Private Shared Function SetThreadDpiAwarenessContext(ctx As IntPtr) As IntPtr
        End Function
        <DllImport("user32.dll")> Private Shared Function GetDpiForSystem() As UInteger
        End Function

        Private Shared ReadOnly PER_MONITOR_V2 As New IntPtr(-4)

        ''' <summary>Activa per-monitor v2 en el hilo y devuelve el contexto anterior (IntPtr.Zero si no se pudo).</summary>
        Public Shared Function Activar() As IntPtr
            Try
                Return SetThreadDpiAwarenessContext(PER_MONITOR_V2)
            Catch
                Return IntPtr.Zero      ' Windows anterior a 10 (1607): se queda como el resto de ARCO
            End Try
        End Function

        Public Shared Sub Restaurar(anterior As IntPtr)
            If anterior = IntPtr.Zero Then Return
            Try
                SetThreadDpiAwarenessContext(anterior)
            Catch
            End Try
        End Sub

        ''' <summary>Factor de escala del hilo actual (1.0 = 96 DPI).</summary>
        Public Shared Function EscalaActual() As Single
            Try
                Return CSng(GetDpiForSystem()) / 96.0F
            Catch
                Return 1.0F
            End Try
        End Function
    End Class

End Namespace
