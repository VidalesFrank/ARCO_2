Namespace LaboratorioEB

    ''' <summary>
    ''' Reconstrucción cinemática: derivas, curvaturas por diferencias finitas
    ''' (alturas variables), rotaciones seccionales por regresión y deformada de
    ''' un voladizo a partir de una distribución de curvatura. Funciones puras.
    ''' </summary>
    Public NotInheritable Class Cinematica
        Private Sub New()
        End Sub

        ''' <summary>γi = (ui − ui−1)/hi para i ≥ 1; el índice 0 queda en NaN.</summary>
        Public Shared Function Derivas(z As IList(Of Double), u As IList(Of Double)) As Double()
            Dim n = z.Count
            Dim g(n - 1) As Double
            If n > 0 Then g(0) = Double.NaN
            For i = 1 To n - 1
                g(i) = (u(i) - u(i - 1)) / (z(i) - z(i - 1))
            Next
            Return g
        End Function

        ''' <summary>
        ''' Curvatura en cada nivel por diferencias finitas NO uniformes:
        ''' φi = 2/(hi + hi+1)·[(ui+1 − ui)/hi+1 − (ui − ui−1)/hi].
        ''' Con alturas iguales se reduce a (ui+1 − 2ui + ui−1)/h².
        ''' Cubierta: NaN (no hay nivel superior; las diferencias centrales no aplican).
        ''' Base: según <paramref name="base"/>.
        ''' </summary>
        Public Shared Function Curvaturas(z As IList(Of Double), u As IList(Of Double), base As TratamientoBase) As Double()
            Dim n = z.Count
            Dim phi(n - 1) As Double
            For i = 0 To n - 1 : phi(i) = Double.NaN : Next
            If n < 3 Then Return phi
            For i = 1 To n - 2
                Dim hi = z(i) - z(i - 1), hs = z(i + 1) - z(i)
                phi(i) = 2.0 / (hi + hs) * ((u(i + 1) - u(i)) / hs - (u(i) - u(i - 1)) / hi)
            Next
            Select Case base
                Case TratamientoBase.Empotrado
                    ' Taylor con θ(0) = 0: u1 = u0 + φ0·h1²/2
                    Dim h1 = z(1) - z(0)
                    phi(0) = 2.0 * (u(1) - u(0)) / (h1 * h1)
                Case TratamientoBase.Extrapolado
                    If n >= 4 Then phi(0) = phi(1) + (phi(1) - phi(2)) * (z(1) - z(0)) / (z(2) - z(1))
            End Select
            Return phi
        End Function

        ''' <summary>
        ''' Rotación seccional por mínimos cuadrados v(x) = a + b·x; θ = b.
        ''' R² mide qué tan plana queda la sección (NaN con dos nodos: el ajuste es exacto y no informa).
        ''' Convención: θ &gt; 0 cuando sube el lado de x positivo.
        ''' </summary>
        Public Shared Function RotacionPorRegresion(nodos As IList(Of (X As Double, V As Double))) As (Theta As Double, R2 As Double, N As Integer)
            Dim n = If(nodos Is Nothing, 0, nodos.Count)
            If n < 2 Then Return (Double.NaN, Double.NaN, n)
            Dim mx = nodos.Average(Function(p) p.X), mv = nodos.Average(Function(p) p.V)
            Dim sxx = 0.0, sxv = 0.0, svv = 0.0
            For Each p In nodos
                sxx += (p.X - mx) ^ 2 : sxv += (p.X - mx) * (p.V - mv) : svv += (p.V - mv) ^ 2
            Next
            If sxx <= 0 Then Return (Double.NaN, Double.NaN, n)
            Dim b = sxv / sxx
            Dim r2 As Double
            If n = 2 Then
                r2 = Double.NaN
            ElseIf svv <= 1.0E-30 Then
                r2 = 1.0      ' todos iguales: traslación pura, plano exacto
            Else
                r2 = (sxv * sxv) / (sxx * svv)
            End If
            Return (b, r2, n)
        End Function

        ''' <summary>
        ''' Deformada de un voladizo empotrado en z = 0:
        ''' θ(z) = ∫φ ds, u(z) = ∫θ ds (equivale a u(z) = ∫φ(s)(z − s) ds).
        ''' Trapecios sobre una malla que incluye los quiebres <paramref name="quiebres"/>
        ''' para que una distribución lineal a tramos se integre sin error en θ.
        ''' </summary>
        Public Shared Function ReconstruirVoladizo(phi As Func(Of Double, Double), H As Double, nSeg As Integer,
                                                   ParamArray quiebres() As Double) As (Z As Double(), Theta As Double(), U As Double())
            Dim pts As New SortedSet(Of Double) From {0.0, H}
            For Each q In quiebres
                If q > 0 AndAlso q < H Then pts.Add(q)
            Next
            Dim nodos = pts.ToList()
            Dim zs As New List(Of Double) From {0.0}
            For k = 0 To nodos.Count - 2
                Dim a = nodos(k), b = nodos(k + 1)
                Dim m = Math.Max(1, CInt(Math.Ceiling(nSeg * (b - a) / H)))
                For j = 1 To m
                    zs.Add(a + (b - a) * j / m)
                Next
            Next
            Dim n = zs.Count
            Dim th(n - 1) As Double, uu(n - 1) As Double
            ' Extremos evaluados desde DENTRO del segmento (límites laterales): una
            ' distribución con salto en un quiebre (rótula uniforme) se integra bien.
            Dim eps = 0.000000001 * H
            For i = 1 To n - 1
                Dim dz = zs(i) - zs(i - 1)
                Dim pa = phi(zs(i - 1) + eps), pb = phi(zs(i) - eps)
                th(i) = th(i - 1) + 0.5 * (pa + pb) * dz
                ' θ es cuadrática por tramo si φ es lineal: Simpson con el punto medio
                Dim zm = 0.5 * (zs(i - 1) + zs(i))
                Dim thm = th(i - 1) + 0.5 * (pa + phi(zm)) * (dz / 2)
                uu(i) = uu(i - 1) + dz / 6.0 * (th(i - 1) + 4.0 * thm + th(i))
            Next
            Return (zs.ToArray(), th, uu)
        End Function

        ''' <summary>Interpola linealmente y(x) en una tabla ordenada por x.</summary>
        Public Shared Function Interpolar(xs As Double(), ys As Double(), x As Double) As Double
            If x <= xs(0) Then Return ys(0)
            If x >= xs(xs.Length - 1) Then Return ys(ys.Length - 1)
            Dim i = Array.BinarySearch(xs, x)
            If i >= 0 Then Return ys(i)
            i = Not i
            Dim t = (x - xs(i - 1)) / (xs(i) - xs(i - 1))
            Return ys(i - 1) + t * (ys(i) - ys(i - 1))
        End Function

    End Class

End Namespace
