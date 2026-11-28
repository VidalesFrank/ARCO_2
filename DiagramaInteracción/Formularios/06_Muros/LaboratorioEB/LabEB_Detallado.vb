Namespace LaboratorioEB

    ''' <summary>
    ''' Extensiones normativas del elemento de borde (NSR-10 C.21.9.6.2 y C.21.9.6.4,
    ''' equivalentes a ACI 318-08 21.9.6.2(b) y 21.9.6.4(a)). La extensión vertical NO es
    ''' la longitud de plastificación Lp, y la horizontal NO se escala con C/Clim.
    ''' </summary>
    Public NotInheritable Class DetalladoEBLab
        Private Sub New()
        End Sub

        ''' <summary>LEB,h ≥ max(c − 0.1·lw, c/2) — se mide desde la fibra extrema comprimida.</summary>
        Public Shared Function LongitudHorizontal(c As Double, lw As Double) As Double
            If Double.IsNaN(c) OrElse Double.IsNaN(lw) Then Return Double.NaN
            Return Math.Max(c - 0.1 * lw, c / 2.0)
        End Function

        ''' <summary>
        ''' Extensión vertical desde la sección crítica: ≥ max(lw, Mu/(4·Vu)).
        ''' Aplica al método por desplazamientos. Vu ≈ 0 → solo lw, con aviso.
        ''' </summary>
        Public Shared Function ExtensionVertical(lw As Double, Mu As Double, Vu As Double, ByRef aviso As String) As Double
            aviso = ""
            If Double.IsNaN(lw) Then Return Double.NaN
            If Double.IsNaN(Mu) OrElse Double.IsNaN(Vu) OrElse Math.Abs(Vu) < 0.000001 Then
                aviso = "Sin Mu/Vu: la extensión vertical se toma solo como lw."
                Return lw
            End If
            Return Math.Max(lw, Math.Abs(Mu) / (4.0 * Math.Abs(Vu)))
        End Function

    End Class

End Namespace
